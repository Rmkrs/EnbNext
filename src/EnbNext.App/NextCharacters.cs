using System.Text.Json;
using EnbNext.Client.Models;

namespace EnbNext.App;

/// <summary>The launch of a group in this client, as the panel of the characters wants it.</summary>
internal interface INextGroupLaunch
{
    /// <summary>Who of the group is where; null: this client has started none.</summary>
    GroupLaunchSession? Launch { get; }
    /// <summary>The group and the member that this client is; null: it logged in by itself.</summary>
    (Guid Group, Guid Member)? Launched { get; }
    /// <summary>One of the others, for the first time or again; one that still runs is left alone.</summary>
    void StartOther(int index);
    /// <summary>This client logged in by itself and takes the group up as its own launch, with <paramref name="own"/> as the one it is; nobody is started yet. What it says is why it cannot.</summary>
    string? Adopt(SavedLoginGroup group, SavedGroupMember own);
}

/// <summary>Not in the original client: the player's characters in the game and his saved groups: who stands in the panel and how, which of the clients shows it, who is asked into the group, and what "Launch" does. One for the program: the group that was chosen stays with another
/// character.</summary> <param name="groups">The saved groups (groups.json).</param> <param name="tell">A line of the chat for the player.</param>
internal sealed class NextCharacters(string groups, Action<string> log, Action<string> tell, Action<string> sound) : IEnbOwnCharacters
{
    private const string Did = "SR_scifielectronic40.wav", Refused = "SR_scifielectronic42.wav";

    private readonly List<MultiboxState> _peers = [];
    private readonly List<MultiboxState?> _who = [];
    private readonly List<EnbOwnCharacterRow> _next = [];
    private readonly HashSet<Guid> _invited = [];
    private EnbOwnCharacterRow[] _rows = [];
    private SavedLoginGroup[] _saved = [];
    private string[] _names = [];
    private SavedLoginGroup? _chosen, _own;
    private Guid? _ownId, _invitedLaunch;
    private bool _hasChosen, _adopted;
    private NextMultibox? _box;
    private long _claim, _nextLook;
    private int _revision = -1;

    /// <summary>The launch of this client; null: it can start nobody.</summary>
    public INextGroupLaunch? Launcher { get; set; }

    public bool IsShown { get; private set; }
    public string Title { get; private set; } = "";
    public IReadOnlyList<EnbOwnCharacterRow> Rows => _rows;
    public int Version { get; private set; }
    public IReadOnlyList<string> Groups => _names;

    private GroupLaunchSession? Launch => Launcher?.Launch;

    /// <summary>The group this client plays with: the one chosen here, or the one it was started for.</summary>
    internal SavedLoginGroup? Current => _hasChosen ? _chosen : _own;

    public int Chosen => Current is { } now ? Array.FindIndex(_saved, g => g.Id == now.Id) + 1 : 0;

    /// <summary>The player has chosen the panel here; the one that was chosen last shows it, and the others go by that.</summary>
    public void Claim()
    {
        _claim = DateTime.UtcNow.Ticks;
        _nextLook = 0;
    }

    public void LookForGroups()
    {
        Load();
        _names = [.. _saved.Select(static g => g.Name)];
    }

    private void Load()
    {
        string server = _box?.Pilot.Server ?? "";
        var store = new SavedGroupStore(groups);
        try { store.Load(); }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            log("The saved groups: " + fault.Message);
            return; // what was read before
        }

        _saved = [.. store.Groups.Where(g => SavedAccountStore.Same(g.Server, server))];
    }

    public void Choose(int group)
    {
        if (group < 0 || group > _saved.Length) return;
        (_chosen, _hasChosen) = (group == 0 ? null : _saved[group - 1], true);
        Claim();
    }

    // The launch's own group, by its launch or, in a client that was started for one of its members, by the number it was given.
    private void FindOwn()
    {
        if (Launch is { } launch) (_own, _ownId) = (launch.Group, launch.Group.Id);
        else if (Launcher?.Launched?.Group is not { } id) (_own, _ownId) = (null, null);
        else if (_ownId != id) ReadOwn(id);
    }

    // By itself: what the search takes along would else be made at each look, also when nothing is searched.
    private void ReadOwn(Guid id)
    {
        Load();
        (_own, _ownId) = (_saved.FirstOrDefault(g => g.Id == id), id);
    }

    /// <summary>A session has begun, or it is over (null).</summary>
    public void Take(NextMultibox? box)
    {
        _box = box;
        if (box is not null) box.TellPlayer = tell;
        _nextLook = 0;
        _ownId = null; // its group is read anew
        if (Launch is null) (_adopted, _invitedLaunch) = (false, null);
        if (box is null) Hide();
    }

    private void Hide() => IsShown = false;

    /// <summary>Once a frame; it looks once a second, and at once when the launch says something.</summary>
    public void Step()
    {
        if (_box is not { } box) return;
        long now = Environment.TickCount64;
        int revision = Launch?.Revision ?? -1;
        if (now < _nextLook && revision == _revision) return;
        (_nextLook, _revision) = (now + 1000, revision);
        FindOwn();
        (box.LaunchGroup, box.IsHost, box.PanelClaim) = (Current?.Id, Launch is not null, _claim);
        var bus = box.Options.Enabled ? box.Bus : null;
        var self = bus is null ? null : box.Capture();
        if (self is null)
        {
            // Without the others there is only what the launch says.
            IsShown = Launch is not null && box.Options.ShowCharacterPanel && IsLaunchShown;
            if (IsShown) Lay(null, []);
            return;
        }

        var peers = bus!.Peers;
        Lay(self, peers);
        if (_adopted) LookAtAdopted(peers);
        InviteAfterLaunch(box, self, peers);
    }

    // The panel lists the running launch while this client still plays with its group.
    private bool IsLaunchShown => Launch is { } launch && (!_hasChosen || _chosen?.Id == launch.Group.Id);

    // ---- who shows it

    /// <summary>The client where the player last chose the panel; before any choice the one that started the others, else the oldest of those that nobody started.</summary>
    internal static bool Owns(Guid instance, string server, long mine, bool isHost, bool isMember, MultiboxState[] peers)
    {
        long latest = long.MinValue;
        int count = 0;
        bool anyHost = false, isFirst = true;
        foreach (var peer in peers)
        {
            if (peer.Server != server) continue;
            count++;
            latest = Math.Max(latest, peer.PanelClaim);
            anyHost |= peer.Host;
            isFirst &= peer.Instance.CompareTo(instance) > 0;
        }

        if (count == 0) latest = 0;
        if (mine == 0 && latest == 0) return isHost || !isMember && !anyHost && isFirst;
        if (mine != latest) return mine > latest;
        foreach (var peer in peers) if (peer.Server == server && peer.PanelClaim == latest && peer.Instance.CompareTo(instance) <= 0) return false;
        return true;
    }

    // ---- who is in it

    private void Lay(MultiboxState? self, MultiboxState[] all)
    {
        var box = _box!;
        var group = Current;
        _peers.Clear();
        if (self is not null)
        {
            foreach (var peer in all)
            {
                if (peer.Server != self.Server || peer.Instance == self.Instance) continue;
                int at = _peers.Count;
                while (at > 0 && StringComparer.OrdinalIgnoreCase.Compare(_peers[at - 1].Name, peer.Name) > 0) at--;
                _peers.Insert(at, peer);
            }

            IsShown = box.Options.ShowCharacterPanel && (group is not null || Launch is not null || _peers.Count > 0) && Owns(self.Instance, self.Server, _claim, Launch is not null, Launcher?.Launched is not null && Launch is null, all);
            if (!IsShown) return;
        }

        _next.Clear();
        _who.Clear();
        if (IsLaunchShown)
            foreach (var member in Launch!.Members)
            {
                string name = member.Definition.Character;
                var who = self is null ? null : name == self.Name ? self : _peers.Find(p => p.Name == name && p.LaunchGroup == self.LaunchGroup) ?? (_adopted ? _peers.Find(p => SavedAccountStore.Same(p.Name, name)) : null);
                Add(name, member.State, member.Error, who, self, member.State is "Offline" or "Failed" || member.State == "Waiting" && (Launch.Paused || Launch.Stopped));
            }
        else if (group is not null)
        {
            // A group chosen in the game: its members as they are; nobody is started by that.
            if (!group.Members.Any(m => SavedAccountStore.Same(m.Character, self!.Name))) Add(self!.Name, "Online", "", self, self, false);
            foreach (var member in group.Members)
            {
                var who = SavedAccountStore.Same(member.Character, self!.Name) ? self : _peers.Find(p => SavedAccountStore.Same(p.Name, member.Character));
                Add(member.Character, who is null ? "Offline" : "Online", "", who, self, who is null && Launcher is not null);
            }
        }
        else Add(self!.Name, "Online", "", self, self, false);

        foreach (var peer in _peers)
            if (!_who.Exists(w => w?.Instance == peer.Instance)) Add(peer.Name, "Online", "", peer, self, false);
        string title = IsLaunchShown && group is null ? Launch!.Group.Name : group?.Name ?? "My characters";
        if (title == Title && _next.SequenceEqual(_rows)) return;
        (Title, _rows) = (title, [.. _next]);
        Version++;
    }

    private void Add(string name, string state, string error, MultiboxState? who, MultiboxState? self, bool canStart)
    {
        _who.Add(who);
        _next.Add(new(name, state, error, who is null ? "" : WhereIs(who, self!), canStart, who is not null && self is not null && MayInvite(who, self), who is not null && self is not null && MayQuit(who, self)));
    }

    private static bool MayInvite(MultiboxState who, MultiboxState self)
        => who.Instance != self.Instance && who.Avatar != 0 && (self.GroupMembers.Length == 0 || self.Leader) && !self.GroupMembers.Contains(who.Avatar);

    // Not this client itself, and none that is between two places.
    private bool MayQuit(MultiboxState who, MultiboxState self) => who.Instance != self.Instance && (who.Context ?? who.StationContext) is not null && !_box!.IsLeaving(who.Instance);

    private static string WhereIs(MultiboxState who, MultiboxState self)
        => (who.Sector.Length > 0 ? who.Sector : "Unknown location") + "\n" + (who.StationContext is not null ? "Docked" : "In space") + " - "
            + (who.Leader ? "Group leader" : who.GroupMembers.Length == 0 ? "Not grouped" : who.GroupMembers.Contains(self.Avatar) ? "In your group" : "In another group");

    // ---- what is done there

    public void Invite(int row)
    {
        if (_box is not { } box) return;
        for (int i = 0; i < _who.Count && i < _rows.Length; i++)
            if ((row < 0 || i == row) && _rows[i].CanInvite && _who[i] is { } who) Ask(box, who);
    }

    public void Quit(int row)
    {
        if (_box is not { } box || (uint)row >= (uint)_rows.Length || row >= _who.Count || !_rows[row].CanQuit || _who[row] is not { } who) return;
        sound(box.AskToLeave(who) ? Did : Refused);
        _nextLook = 0;
    }

    // Only while his client is still there, and the same.
    private bool Ask(NextMultibox box, MultiboxState who)
    {
        if (box.Bus?.Peers.Any(p => p.Instance == who.Instance && p.Character == who.Character && p.Avatar == who.Avatar && p.Server == who.Server) != true || !box.Invite(who.Avatar)) return false;
        sound(Did);
        return true;
    }

    public void Start(int row)
    {
        if ((uint)row >= (uint)_rows.Length || !_rows[row].CanStart || Launcher is not { } launcher) return;
        string name = _rows[row].Name;
        if (!IsLaunchShown && !TakeUp(launcher, name)) return;
        int index = Array.FindIndex(Launch!.Members, m => SavedAccountStore.Same(m.Definition.Character, name));
        if (index <= 0) return; // the first one is this client
        launcher.StartOther(index);
        if (Launch!.Members[index].State is "Starting" or "Online") Launch.Continue();
        _nextLook = 0;
    }

    // This client logged in by itself; the group that was chosen in the game becomes its launch, as if it had been started with this character from the login.
    private bool TakeUp(INextGroupLaunch launcher, string name)
    {
        if (Current is not { } group || _box is not { } box) return false;
        var own = group.Members.FirstOrDefault(m => SavedAccountStore.Same(m.Character, box.Pilot.Name));
        string? why = own is null ? box.Pilot.Name + " is not in " + group.Name + ", so this client cannot launch its members." : launcher.Adopt(group, own);
        if (why is not null)
        {
            sound(Refused);
            tell("Group launch: " + why);
            return false;
        }

        (_chosen, _hasChosen, _adopted, _invitedLaunch) = (null, false, true, group.Id);
        _invited.Clear();
        FindOwn();
        if (box.Bus is { } bus) LookAtAdopted(bus.Peers);
        return true;
    }

    // Whom this client never started is where his own client is.
    private void LookAtAdopted(MultiboxState[] peers)
    {
        if (Launch is not { } launch) return;
        for (int i = 1; i < launch.Members.Length; i++)
            if (launch.Members[i] is { Attempt: 0 } member) launch.Report(i, peers.Any(p => SavedAccountStore.Same(p.Name, member.Definition.Character)) ? "Online" : "Offline");
    }

    // The player's option: when all of the group are in the game they are asked into it, and one that was started again when he is back. Each once, as soon as both he and this client are in the world and this one may ask;
    // never again who was asked or has been in the group: he said no, or left by himself.
    private void InviteAfterLaunch(NextMultibox box, MultiboxState self, MultiboxState[] peers)
    {
        if (!box.Options.InviteAfterLaunch || !box.IsThere || Launch is not { } launch || !_adopted && !launch.Members.All(static m => m.State == "Online")) return;
        var group = launch.Group;
        MultiboxState[] ready = [.. peers.Where(p => p.Server == self.Server && p.Instance != self.Instance && (p.LaunchGroup == group.Id || _adopted && group.Members.Any(m => SavedAccountStore.Same(m.Character, p.Name))))];
        if (_invitedLaunch != group.Id)
        {
            if (ready.Length != group.Members.Length - 1) return;
            _invitedLaunch = group.Id;
            _invited.Clear();
        }

        foreach (var who in ready)
            if (!_invited.Contains(who.Instance) && (self.GroupMembers.Contains(who.Avatar) || (who.Context ?? who.StationContext) is not null && Ask(box, who))) _invited.Add(who.Instance);
    }
}
