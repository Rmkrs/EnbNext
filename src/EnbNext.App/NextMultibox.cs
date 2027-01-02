using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Who plays with this client, as the login knows it: the server, the account (<see cref="Of"/>), the character's number in the list of the account and its whole name.</summary>
internal sealed record NextMultiboxPilot(string Server, Guid Account, uint Character, string Name)
{
    /// <summary>The account by its server and its name, as all of the player's clients work it out; the name itself is told to nobody.</summary>
    public static NextMultiboxPilot Of(string server, string login, uint character, string name)
        => new(server, new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((server + "/" + login).ToUpperInvariant())).AsSpan(0, 16)), character, name);
}

/// <summary>Several clients of one player (Next's own), on the ported client: what this client says of itself to the others over the pipe (<see cref="MultiboxPeer"/>), and which of them fly in its group. Looked at once a second on the frame's thread;
/// the same state stays the same object, so nothing is made and nothing is sent while nothing changes.</summary>
internal sealed unsafe partial class NextMultibox(EnbSClient client, NextMultiboxPilot pilot, Guid instance)
{
    // One for each session, so that a command from before a new login finds nobody.
    private readonly Guid _session = Guid.NewGuid();
    private readonly List<MultiboxState> _own = [];
    private EnbMultiboxContext? _context, _station;
    private uint[] _members = [];
    private (int Place, bool Known) _placeRead;
    private string _sector = "";
    private MultiboxState? _state;
    private EnbMultiboxOptions? _options;

    public NextMultiboxPilot Pilot { get; } = pilot;
    public Guid Instance { get; } = instance;

    /// <summary>What the player has switched on for this character. All of it is off at first.</summary>
    public EnbMultiboxOptions Options { get; set; } = new();

    /// <summary>The group launch this client was started by, and whether it is the one that starts the others.</summary>
    public Guid? LaunchGroup { get; set; }
    public bool IsHost { get; set; }

    /// <summary>When the player chose the panel of his characters in this client last (<see cref="NextCharacters"/>).</summary>
    public long PanelClaim { get; set; }

    /// <summary>He is in the world, and not on his way from one sector to another.</summary>
    public bool IsThere => !client.IsLoading && !client.IsConnectionLost && client.PlayerObjectId != 0;

    /// <summary>One of the player's own is asked into the group (EnbClient.InviteOwnCharacterAsync). False: not now, or he is in it.</summary>
    public bool Invite(uint avatar)
    {
        if (!IsThere || avatar == 0 || avatar == client.PlayerObjectId || client.IsInGroup() && !client.IsGroupLeader() || Array.IndexOf(Members(), avatar) >= 0) return false;
        ((IEnbInterfaceClient)client).SendPlayerAction(0xA, avatar, 0);
        return true;
    }

    /// <summary>Who and where this client is in space; null while it loads, is in a station or has no ship yet.</summary>
    public EnbMultiboxContext? Context
    {
        get
        {
            if (client.IsLoading || client.IsConnectionLost || client.IsInAvatarPresentation || client.PlayerObjectId == 0 || client.MainView1354 is not { } view || client.GetShipObject() is not { } ship) return null;
            uint sector = (uint)view.OrbitalSector;
            if (_context is { } kept && kept.Avatar == client.PlayerObjectId && kept.Ship == ship.ObjectId && kept.Owner == ship.Address && kept.Sector == sector) return kept;
            return _context = new(Pilot.Character, client.PlayerObjectId, ship.ObjectId, ship.Address, sector, _session);
        }
    }

    /// <summary>The same in a station: no ship, and the station's number for the sector.</summary>
    public EnbMultiboxContext? StationContext
    {
        get
        {
            if (client.IsLoading || client.IsConnectionLost || !client.IsInAvatarPresentation || client.PlayerObjectId == 0 || client.StationId1324 == 0) return null;
            uint station = (uint)client.StationId1324;
            if (_station is { } kept && kept.Avatar == client.PlayerObjectId && kept.Sector == station) return kept;
            return _station = new(Pilot.Character, client.PlayerObjectId, 0, 0, station, _session);
        }
    }

    /// <summary>The player's own other clients in the group, on the same server, by name; as of the last <see cref="LookAt"/>.</summary>
    public IReadOnlyList<MultiboxState> Own => _own;

    public void LookAt(MultiboxState[] peers)
    {
        _own.Clear();
        uint[] members = Members();
        foreach (var peer in peers)
            if (peer.Instance != Instance && peer.Server == Pilot.Server && peer.Avatar != client.PlayerObjectId && Array.IndexOf(members, peer.Avatar) >= 0) _own.Add(peer);
        if (_own.Count > 1) _own.Sort(static (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
    }

    // Everybody in the group that has a number, this pilot too when the server names him.
    internal uint[] Members()
    {
        var group = client.FindGroup();
        Span<uint> now = stackalloc uint[16];
        int count = 0;
        if (group != null)
            for (var member = group->Members.Begin; member < group->Members.End && count < now.Length; member++)
                if (((EnbGroupMemberAuxData*)*member)->GameID.Value is var id and not 0) now[count++] = (uint)id;
        return _members.AsSpan().SequenceEqual(now[..count]) ? _members : _members = now[..count].ToArray();
    }

    // The name of the place, as the server gave it last.
    private string Sector()
    {
        var galaxy = client.Galaxy12A0;
        var now = galaxy == null ? default : (galaxy->Place7C, true);
        if (now == _placeRead) return _sector;
        _placeRead = now;
        return _sector = galaxy == null ? "" : EnbNextGalaxy.TextOf(galaxy->SectorAC.CStr());
    }

    /// <summary>What it would show on Discord alone.</summary>
    public DiscordPresenceActivity? Presence { get; set; }

    /// <summary>What this client says of itself; null while it has no pilot. The same object as the last time when nothing of it is another.</summary>
    public MultiboxState? Capture()
    {
        if (client.PlayerObjectId == 0) return null;
        var group = client.FindGroup();
        bool leads = client.IsGroupLeader(), formed = client.IsInGroup() && group != null && group->Formation.Value != 0;
        bool onRoute = _play?.Autopilot.IsOn == true, warps = _play?.Autopilot.IsInWarp == true;
        var (create, extended) = EnbNextRouteTravel.FindRanks(client);
        float? dragon = EnbNextRouteTravel.FindRedDragon(client);
        bool mines = EnbNextRouteTravel.Mines(client) == true;
        uint[] members = Members();
        string sector = Sector();
        var (space, station) = (Context, StationContext);
        LookAtStation();
        if (_state is { } last && ReferenceEquals(_options, Options) && last.Avatar == client.PlayerObjectId && last.Leader == leads && ReferenceEquals(last.GroupMembers, members) && ReferenceEquals(last.Sector, sector) &&
            last.InFormation == formed && last.OnRoute == onRoute && last.Warps == warps && last.CreateWormhole == create && last.ExtendedWormhole == extended && last.RedDragon == dragon && last.Mines == mines && ReferenceEquals(last.Context, space) && ReferenceEquals(last.StationContext, station) &&
            ReferenceEquals(last.Presence, Presence) && last.LaunchGroup == LaunchGroup && last.Host == IsHost && last.PanelClaim == PanelClaim && ReferenceEquals(last.Harvest, _harvest) && last.Reactor == _reactor && last.ShortOfEnergy == _isShort && ReferenceEquals(last.StationPose, _pose) && ReferenceEquals(last.StationSpawn, _spawn)) return last;
        _options = Options;
        return _state = new(Instance, Pilot.Server, Pilot.Account, Pilot.Character, Pilot.Name, client.PlayerObjectId, LaunchGroup, IsHost, leads, members, sector, Presence, Options.CombinePresence)
        {
            Context = space, StationContext = station, PanelClaim = PanelClaim,
            FollowTarget = Options.FollowLeaderTarget, FollowFire = Options.FollowLeaderFire, FollowDock = Options.FollowLeaderDock, FollowLaunch = Options.FollowLeaderLaunch, FollowWormhole = Options.FollowLeaderWormhole,
            RedDragon = dragon, Mines = mines, CreateWormhole = create, ExtendedWormhole = extended, InFormation = formed, OnRoute = onRoute, Warps = warps, Harvest = _harvest, Reactor = _reactor, ShortOfEnergy = _isShort, StationPose = _pose, StationSpawn = _spawn,
        };
    }

    /// <summary>This client leads that member of its group (EnbClient.CanLeadMultibox): it is the leader, both are in the group, and in space they fly in a formation unless <paramref name="formation"/> is false.</summary>
    public bool CanLead(EnbMultiboxContext context, uint member, bool formation = true)
    {
        bool station = context.Ship == 0;
        if ((station ? StationContext : Context) != context || member == context.Avatar || !client.IsGroupLeader() || !client.IsInGroup() || Array.IndexOf(Members(), member) < 0) return false;
        return station || client.Mode is 0 or 1 or 5 && (!formation || client.FindGroup()->Formation.Value != 0);
    }

    /// <summary>This client follows that leader's deed (EnbClient.ApplyMultiboxInputAsync, CanFollowMultiboxLaunch): he is in its group, which it does not lead, in the same place, and in space in a formation.</summary>
    public bool CanFollow(EnbMultiboxInput input, EnbMultiboxContext expected)
    {
        bool station = expected.Ship == 0;
        if (input.Id == Guid.Empty || (station ? StationContext : Context) != expected || input.Context.Sector != expected.Sector || input.Context.Avatar == expected.Avatar) return false;
        if (!client.IsInGroup() || client.IsGroupLeader() || Array.IndexOf(Members(), input.Context.Avatar) < 0) return false;
        return station ? input.Action == "launch" && input.Context.Ship == 0 && input.Target == expected.Sector : client.FindGroup()->Formation.Value != 0 && client.Mode is 0 or 1 or 5;
    }
}
