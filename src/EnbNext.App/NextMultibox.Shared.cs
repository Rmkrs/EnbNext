using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Shared harvesting and shared reactors, each an option that is off at first. A client that can prospect tells the others what it knows of the asteroid it looks at, and what lies in its window; the leader's client shows it, and asks that client
/// to press its own button, to take a thing or to close the window. What the server answers there within <see cref="NotesLast"/> comes into the leader's chat.</summary>
internal sealed unsafe partial class NextMultibox : IEnbOwnEars
{
    /// <summary>How often it looks, and how often the others hear of the reactor at most; milliseconds.</summary>
    public const uint HarvestEvery = 200, ReactorEvery = 250, ReactorPause = 500, NotesLast = 15000;
    /// <summary>"Prospect" in the list of the skills.</summary>
    public const int ProspectSkill = EnbNextRouteTravel.Prospect;
    private const int LongestNote = 512;
    private const string Computer = "COMPUTER: ";

    // What lies in an asteroid, as it was at the last look.
    private sealed class Lode
    {
        private static readonly byte* s_list = EnbInternedText.Intern("HarvestableResources"u8);
        private uint _object;
        public bool IsScanned;
        public readonly List<(int Slot, int Id, int Count, EnbItemDefinition? Kind)> Things = [];

        public static void Open(ref EnbInventoryPeek peek, EnbSClient client, EnbClientGameObject of)
        {
            peek.Construct(client, s_list, false);
            peek.Bind(of.AuxDataTree);
        }

        public static bool Has(ref EnbInventoryPeek peek, int slot) => peek.GetItemId(slot) is not (-1 or -2) && peek.GetStackCount(slot) > 0;

        /// <summary>True: something is not as it was.</summary>
        public bool Look(EnbSClient client, EnbClientGameObject? of)
        {
            bool another = (of?.ObjectId ?? 0) != _object, scanned = false;
            _object = of?.ObjectId ?? 0;
            int used = 0;
            if (of != null)
            {
                EnbInventoryPeek peek = default;
                Open(ref peek, client, of);
                scanned = peek.List38 != null && peek.List38->Property.State != 0;
                for (int slot = 0; slot < peek.Count44; slot++)
                {
                    if (!Has(ref peek, slot)) continue;
                    int id = peek.GetItemId(slot);
                    var now = (slot, id, peek.GetStackCount(slot), ((IEnbInterfaceClient)client).FindItem((uint)id));
                    if (used == Things.Count) Things.Add(now);
                    else if (Things[used] != now) Things[used] = now;
                    else
                    {
                        used++;
                        continue;
                    }
                    used++;
                    another = true;
                }
                peek.Destruct();
            }
            if (used < Things.Count)
            {
                Things.RemoveRange(used, Things.Count - used);
                another = true;
            }
            another |= scanned != IsScanned;
            IsScanned = scanned;
            return another;
        }
    }

    private readonly Lode _shown = new(), _mined = new();
    private readonly List<MultiboxState> _harvests = [];
    private readonly Queue<(EnbMultiboxInput Note, Guid To)> _notes = [];
    private MultiboxState[]? _peers;
    private readonly EnbNextHoldRoom _hold = new();
    private ulong _fits;
    private uint? _holds;
    private MultiboxHarvest? _harvest;
    private int? _reactor;
    private bool _isShort;
    private uint _harvestAt, _reactorAt, _announcedAt, _commandAt;
    private bool _tellsHarvest, _tellsReactor;
    private Task _announcing = Task.CompletedTask;
    private Guid? _harvestLeader;

    private static bool IsHarvest(string action) => action is "harvest" or "harvestItem" or "harvestClose";

    // ---- what this client tells

    private void StepShared(MultiboxPeer bus)
    {
        if (!ReferenceEquals(_peers, bus.Peers)) LookAt(_peers = bus.Peers); // what one tells comes in between two looks
        uint now = client.FrameTime;
        bool another = false;
        if (now - _harvestAt >= HarvestEvery)
        {
            _harvestAt = now;
            var harvest = LookAtHarvest();
            if (!ReferenceEquals(harvest, _harvest)) (_harvest, _tellsHarvest, another) = (harvest, true, true);
        }
        if (now - _reactorAt >= ReactorEvery)
        {
            _reactorAt = now;
            int? energy = FindReactor(), reactor = Options.SharedReactor ? energy : null;
            bool isShort = energy < EnbNextAutopilot.WarpEnergy * 100f;
            if (reactor != _reactor || isShort != _isShort) (_reactor, _isShort, _tellsReactor, another) = (reactor, isShort, true, true);
        }
        if (another) TellOfItself(bus);
        if (!_tellsHarvest && !(_tellsReactor && now - _announcedAt >= ReactorPause) || !_announcing.IsCompleted) return;
        (_tellsHarvest, _tellsReactor, _announcedAt) = (false, false, now);
        _announcing = bus.AnnounceAsync();
    }

    private void StopSharing()
    {
        _notes.Clear();
        (_harvest, _reactor, _isShort, _harvestLeader, _peers) = (null, null, false, null, null);
    }

    // The reactor in whole percent, as the gauge shows it; null out of space or while the server has not told it.
    private int? FindReactor()
    {
        if (Context == null || client.GetShipObject() is not { } ship || !EnbShipHealthGauges.TryGetFraction(ship.AuxDataTree, EnbAuxDataNames.EnergyPercent, ship.Client!.Time10BC, out float part) || !float.IsFinite(part)) return null;
        return (int)MathF.Round(Math.Clamp(part, 0f, 1f) * 100f);
    }

    // The same object as before while nothing of it is another.
    private MultiboxHarvest? LookAtHarvest()
    {
        if (!Options.SharedHarvest || Context == null || EnbNextRouteTravel.FindLevel(client, ProspectSkill) is not (> 0 and var skill)) return null;
        var target = client.GetMainViewTarget() is { } shown && shown.IsHarvestable() ? shown : null;
        var mined = client.Mined;
        _holds = mined?.ObjectId ?? (client.HoldsMined ? _holds : null);
        if ((target ?? mined) is not { } of) return null;
        bool another = _shown.Look(client, target) | _mined.Look(client, mined);
        uint verb = target == null ? 0 : client.FindVerb(target.ObjectId, EnbVerbs.Prospect) ?? 0;
        int level = target == null ? 0 : Math.Max(0, ((EnbHarvestableAuxData*)target.AuxDataTree)->TechLevel.Value);
        _hold.Look(client);
        bool? room = _hold.HasRoomFor(client, of);
        ulong fits = 0;
        for (int i = 0; i < _mined.Things.Count; i++) if (_hold.Takes(client, _mined.Things[i].Id, _mined.Things[i].Count)) fits |= 1ul << i;
        another |= fits != _fits;
        _fits = fits;
        if (!another && _harvest is { } last && last.Target == of.ObjectId && last.Verb == verb && last.Open == mined?.ObjectId && last.TechLevel == level && last.Skill == skill && last.HasRoom == room && last.Holds == _holds) return last;
        return new(of.ObjectId, target == null ? [] : LinesOf(_shown), verb, mined?.ObjectId, ThingsOf(_mined, fits), level, skill, room, _holds);
    }

    // As the scanner lists them.
    private static string[] LinesOf(Lode lode)
    {
        if (!lode.IsScanned) return ["Contents not yet scanned."];
        if (lode.Things.Count == 0) return ["Empty"];
        var lines = new string[lode.Things.Count];
        for (int i = 0; i < lines.Length; i++) lines[i] = $"{NameOf(lode.Things[i].Kind)} ({lode.Things[i].Count})";
        return lines;
    }

    private static string NameOf(EnbItemDefinition? kind) => kind == null ? "Null Item" : EnbNextGalaxy.TextOf(kind.Name14.CStr());

    private static MultiboxHarvestItem[] ThingsOf(Lode lode, ulong fits)
    {
        var things = new MultiboxHarvestItem[lode.Things.Count];
        for (int i = 0; i < things.Length; i++)
        {
            var (slot, id, count, kind) = lode.Things[i];
            things[i] = kind == null
                ? new(slot, id, NameOf(null), 0, 0, 0, 0, -1, count, "", (fits >> i & 1) != 0)
                : new(slot, id, NameOf(kind), (uint)kind.Category04, (uint)kind.Subcategory08, (uint)kind.ItemType0C, kind.TechLevel48, kind.IconAsset, count, EnbNextGalaxy.TextOf(kind.Text24.CStr()), (fits >> i & 1) != 0);
        }
        return things;
    }

    // ---- what the leader's client shows, and asks for

    private bool Shares(MultiboxState peer) => Options.Enabled && Options.SharedHarvest && Bus != null && client.IsGroupLeader() && peer.Harvest != null && Context is { } context && peer.Context?.Sector == context.Sector;

    /// <summary>His own that know something of that asteroid or have the button for it: who has room in his hold before who has none, then the higher level of Prospect, then by name. The list is the same one each time.</summary>
    public IReadOnlyList<MultiboxState> HarvestsAt(uint target)
    {
        _harvests.Clear();
        foreach (var peer in _own)
            if (Shares(peer) && peer.Harvest is { } harvest && harvest.Target == target && (harvest.Verb != 0 || harvest.Contents.Length > 0))
            {
                // _own is by name already.
                int at = _harvests.Count;
                while (at > 0 && IsBetter(harvest, _harvests[at - 1].Harvest!)) at--;
                _harvests.Insert(at, peer);
            }
        return _harvests;
    }

    internal static bool IsBetter(MultiboxHarvest one, MultiboxHarvest other)
        => (one.HasRoom == false) != (other.HasRoom == false) ? other.HasRoom == false : one.Skill > other.Skill;

    /// <summary>The first of his own that has the window of the leader's target open; null: none.</summary>
    public MultiboxState? HarvestWindow
    {
        get
        {
            if (client.GetMainViewTarget() is not { } target) return null;
            foreach (var peer in _own)
                if (Shares(peer) && peer.Harvest!.Open == target.ObjectId) return peer;
            return null;
        }
    }

    /// <summary>The reactor of that member of the group in whole percent; null when it is none of his own or does not share it.</summary>
    public int? ReactorOf(uint avatar)
    {
        if (!Options.Enabled || !Options.SharedReactor || Bus == null) return null;
        foreach (var peer in _own)
            if (peer.Avatar == avatar) return peer.Reactor;
        return null;
    }

    /// <summary>That client presses its button "Prospect" for this asteroid, takes what lies in that slot of its window, or closes it. False: it does not share it, or has no such thing.</summary>
    public bool AskToProspect(Guid pilot, uint target) => Ask("harvest", pilot, target, 0);
    /// <summary>The same, and a window that is open there by now stays.</summary>
    public bool AskToProspectAgain(Guid pilot, uint target) => Ask("harvest", pilot, target, OnlyOpens);
    private const int OnlyOpens = 1;
    public bool AskToTake(Guid pilot, uint target, int slot) => Ask("harvestItem", pilot, target, slot);
    public bool AskToClose(Guid pilot, uint target) => Ask("harvestClose", pilot, target, 0);

    private bool Ask(string action, Guid pilot, uint target, int slot)
    {
        if (Context is not { } context || _telling.Count >= MostWaiting) return false;
        foreach (var peer in _own)
        {
            if (peer.Instance != pilot || !Shares(peer) || peer.Harvest is not { } harvest) continue;
            if (action == "harvest" ? harvest.Target != target || harvest.Verb == 0 : harvest.Open != target) return false;
            _telling.Enqueue((new(Guid.NewGuid(), action, target, context) { Slot = slot }, peer));
            return true;
        }
        return false;
    }

    // ---- what the other does then

    private void Harvest(EnbMultiboxInput input, Guid leader)
    {
        (_harvestLeader, _commandAt) = (leader, client.FrameTime);
        uint target = input.Target;
        bool mines = client.Mined?.ObjectId == target;
        switch (input.Action)
        {
            case "harvest" when mines && input.Slot == OnlyOpens: break;
            case "harvest" when mines:
            case "harvestClose" when mines:
                client.EndMining();
                break;
            case "harvest":
                if (client.FindClientObjectByObjectId(target) is not { } obj || !obj.IsHarvestable()) return;
                if (Target != target)
                {
                    client.SelectQuietly(obj);
                    _asked = target;
                }
                client.Prospect(target);
                break;
            case "harvestItem" when mines && Target == target:
                EnbInventoryPeek peek = default;
                Lode.Open(ref peek, client, client.Mined!);
                if (Lode.Has(ref peek, input.Slot)) client.TakeMined(input.Slot);
                peek.Destruct();
                break;
        }
    }

    // Only the game's own warnings, not what players say; that does not come with this packet.
    void IEnbOwnEars.ServerSaid(int kind, ReadOnlySpan<byte> text)
    {
        NoteRefusal(kind, text);
        if (_harvestLeader is not { } leader || !Options.SharedHarvest || kind is not (9 or 17 or 19 or 21) || text.Length is 0 or > LongestNote || _notes.Count >= MostWaiting) return;
        if (client.FrameTime - _commandAt >= NotesLast) _harvestLeader = null;
        else if (Context is { } context) _notes.Enqueue((new(Guid.NewGuid(), "harvestNote", (uint)kind, context) { Text = Encoding.Latin1.GetString(text) }, leader));
    }

    private void ShowNote(MultiboxState? from, EnbMultiboxInput? note)
    {
        if (!Options.SharedHarvest || from == null || !IsOwn(from.Instance) || note is not { Text: { Length: > 0 and <= LongestNote } text }) return;
        if (text.StartsWith(Computer, StringComparison.Ordinal)) text = text[Computer.Length..];
        client.SayPlain((int)Math.Min(note.Target, 255u), from.Name + ": " + text);
    }
}
