using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Where this client stands among the player's own on the way (<see cref="NextMultibox.Together"/>).</summary>
internal enum NextTogether
{
    /// <summary>Nobody flies along, or no autopilot flies here.</summary>
    Alone,
    /// <summary>In the formation of another one.</summary>
    Following,
    /// <summary>The autopilot flies, and everybody is in his place.</summary>
    Flying,
    /// <summary>Behind a jump: one is still on his way.</summary>
    Arriving,
    /// <summary>All are there, and the formation is asked for.</summary>
    Forming,
    /// <summary>It is there, and the server has not put everybody in his place yet.</summary>
    Placing,
}

/// <summary>Travelling together: a route goes where all of the player's own clients in the group can go; the one that can opens the wormhole and every other goes through it. Behind each jump, gate or wormhole, the client whose autopilot flies the route
/// waits until all are there, makes the formation when it is gone, and sets off when each is in his place. Which of the clients is in front is asked nowhere.</summary>
internal sealed unsafe partial class NextMultibox : IEnbNextCrew
{
    /// <summary>So long everybody has to be in his place when all are in the sector, then the autopilot stops; between two questions to those that are not in the formation; and so long a formation that stood before a gate may take to be told again
    /// behind it (milliseconds).</summary>
    public const uint PlaceTime = 10000, JoinAgain = 5000, ToldAgain = 2000;
    /// <summary>The server puts everybody who is in a formation in his place once more 3 to 4 seconds after he has come into a sector, and refuses that when the leader warps by then: "Unable to join formation while group is warping". The first 0x41 can
    /// not be told from that one, so nobody counts as placed before this time.</summary>
    public const uint Settle = 5000;
    private const string WarpStop = "warpStop", RouteEnd = "routeEnd";

    // Those who fly along, since when each is in this sector, the sector itself, and the formation they fly in.
    private Guid[] _crew = [];
    private readonly Dictionary<Guid, uint> _cameAt = [];
    private uint _crewSector, _since, _askedForm, _outSince;
    // The formation stood when the ship went into the gate; and whom the player has been told of.
    private bool _stood;
    private string? _saidOf;
    private int _formation;
    private bool _wasOn, _hasMade, _isOut;

    /// <summary>Where this client stands now, and why.</summary>
    public NextTogether Together { get; private set; }
    public string TogetherWhy { get; private set; } = "";
    public Action<string>? Log { get; init; }

    private void Go(NextTogether to, string why)
    {
        if (to == Together) return;
        if (Together is NextTogether.Alone or NextTogether.Following or NextTogether.Flying && to is NextTogether.Arriving or NextTogether.Forming or NextTogether.Placing) (_since, _hasMade) = (client.FrameTime, false);
        (Together, TogetherWhy, _isOut) = (to, why, false);
    }

    // The request to him who opens the wormhole, while nobody knows yet whether it reached him, and whether it is the one that is on its way.
    private Guid? _opener;
    private bool _asksOpener;

    private EnbNextPlay? _play;

    /// <summary>The routes, the autopilot and the formation of this client, which look after the others from now on.</summary>
    public EnbNextPlay? Play
    {
        get => _play;
        set
        {
            if (_play is { } last)
            {
                (last.Crew, last.Formation.IsOneLeftOut, last.Walk.SharedSpawn, last.Walk.Leader) = (null, null, null, null);
                (last.Formation.LeaderWarps, last.Formation.MayMend, last.Autopilot.PressedOnTheWay, last.Autopilot.LeadsOthers) = (null, null, null, null);
            }
            _play = value;
            (_makes, _known, _knownFor) = (value != null, 0, 0);
            if (value == null) return;
            value.Crew = this;
            value.Formation.IsOneLeftOut = IsOneLeftOut;
            value.Formation.LeaderWarps = () => FindLeader()?.Warps == true;
            value.Formation.MayMend = () => !value.Autopilot.IsOn || Together == NextTogether.Placing;
            value.Autopilot.PressedOnTheWay = PressOnTheWay;
            value.Autopilot.LeadsOthers = () => _crew.Length > 0;
            value.Walk.SharedSpawn = FindSharedSpawn;
        }
    }

    private MultiboxState? _told;
    private uint _lookedAt;
    private bool _hasLooked;
    // Which of his own were in a station, by the number of the client.
    private readonly Dictionary<Guid, bool> _docked = [];

    // Once a second: who of his own is there, and to them what is another here. They ask for it themselves.
    private void Look(MultiboxPeer bus)
    {
        if (_hasLooked && client.FrameTime - _lookedAt < 1000) return;
        (_hasLooked, _lookedAt) = (true, client.FrameTime);
        LookAt(bus.Peers);
        LookAtDocks();
        MakeAfterLogin();
        LookAtOffer();
        if (Context is { } context) NoteArrivals(bus, context);
        TellOfItself(bus);
    }

    private void TellOfItself(MultiboxPeer bus)
    {
        if (Capture() is not { } now || ReferenceEquals(now, _told)) return;
        _told = now;
        bus.Publish(now with { Focus = bus.Current.Focus, Shortcuts = bus.Current.Shortcuts, ShortcutRevision = bus.Current.ShortcutRevision }); // the layout of focus mode is NextMultiboxFocus's, and the shortcuts go out by themselves
    }

    // The session has begun in space, and the formation of the option "Formation after launch" has not been made yet; how many of his own are in the group, and for how many looks it has been so many.
    private bool _makes;
    private int _known, _knownFor;

    // Once for each login: as soon as the group stands and those of his own who are in it have loaded. Who is in another sector is not waited for. A session that begins in a station has its formation after leaving it (EnbNextFormation).
    private void MakeAfterLogin()
    {
        if (!_makes) return;
        if (client.IsInAvatarPresentation)
        {
            _makes = false;
            return;
        }
        if (Context is not { } context || _play is not { } play || client.FindGroup() is var group && group == null || !client.IsInGroup() || _own.Count == 0) return;
        if (!client.IsGroupLeader() || group->Formation.Value != 0 || play.Autopilot.IsOn)
        {
            _makes = false;
            return;
        }
        // They come into the group one after the other.
        _knownFor = _known == _own.Count ? _knownFor + 1 : 0;
        _known = _own.Count;
        if (_knownFor < 2 || play.Autopilot.IsInWarp) return;
        bool here = false;
        foreach (var peer in _own)
        {
            if (peer.Context is not { } its)
            {
                if (peer.StationContext is null) return; // it loads
                continue;
            }
            if (its.Sector != context.Sector) continue;
            if (peer.Warps) return;
            here = true;
        }
        _makes = false;
        if (here && Options.AutoFormation != 0) play.Formation.Ask(DefaultFormation);
    }

    // The server offers a formation only to those in space: the leader waits with his after the launch, and offers it again when one of his own comes later.
    private void LookAtDocks()
    {
        if (_play is not { Formation: var formation }) return;
        bool any = false;
        foreach (var peer in _own)
        {
            bool docked = peer.StationContext is not null;
            any |= docked;
            if (!docked && peer.Context is null) continue; // it loads
            if (_docked.TryGetValue(peer.Instance, out bool was) && was && !docked && client.IsGroupLeader()) formation.OfferAgain();
            _docked[peer.Instance] = docked;
        }
        if (_docked.Count > _own.Count)
            foreach (var instance in _docked.Keys)
                if (!IsOwn(instance)) _docked.Remove(instance);
        (formation.AfterLaunch, formation.MembersAreDocked) = (Options.AutoFormation, any);
    }

    private bool IsOwn(Guid instance)
    {
        foreach (var peer in _own) if (peer.Instance == instance) return true;
        return false;
    }

    // Switched off: he plays as with one client.
    private void StopTravel()
    {
        (_crew, _wasOn) = ([], false);
        Go(NextTogether.Alone, "switched off");
        (_opener, _asksOpener) = (null, false);
        _last = [];
        _words.Clear();
        _offer = default;
        _docked.Clear();
        if (_play is { Formation: var formation }) (formation.AfterLaunch, formation.MembersAreDocked) = (0, false);
    }

    // ---- the route

    int IEnbNextCrew.Count => Options.Enabled ? _own.Count : 0;
    bool IEnbNextCrew.Leads => client.IsGroupLeader();
    EnbNextCrewMember IEnbNextCrew.this[int place] => _own[place] is var p ? new(p.Name, p.RedDragon >= EnbNextRouteTravel.Standing, p.CreateWormhole, p.ExtendedWormhole, p.FollowWormhole, IsHere(p), p.Mines) : default;

    // Who flies along is here, on his way too. While this one loads nobody else is.
    private bool IsHere(MultiboxState peer) => Array.IndexOf(_crew, peer.Instance) >= 0 || Context is { } context && peer.Context?.Sector == context.Sector;

    /// <summary>The leader waits here for the others. The autopilot asks before it has been looked at here in this frame: it begins, or it comes into a sector.</summary>
    bool IEnbNextCrew.Waits
    {
        get
        {
            if (Bus is { } bus && Options.Enabled && (!_wasOn || _crew.Length > 0 && Context is { } context && context.Sector != _crewSector)) StepTogether(bus);
            return Together is NextTogether.Arriving or NextTogether.Forming or NextTogether.Placing;
        }
    }

    string? IEnbNextCrew.ShortOfEnergy
    {
        get
        {
            if (_crew.Length == 0 || Bus is not { } bus || Context is not { } context) return null;
            foreach (var peer in bus.Peers)
                if (peer.ShortOfEnergy && peer.InFormation && Array.IndexOf(_crew, peer.Instance) >= 0 && IsWithUs(peer, context)) return peer.Name;
            return null;
        }
    }

    /// <summary>The wormhole of the route: he whose skill it is opens it, and all others of the player's own that follow go through. When his client can not be reached the autopilot stops, as soon as that is known.</summary>
    bool IEnbNextCrew.Open(EnbRouteWormhole hole, EnbNextWormholes wormholes)
    {
        var context = Context;
        MultiboxState[] followers = Bus is { } bus && context is not null && Options.Enabled
            ? [.. bus.Peers.Where(p => p.FollowWormhole && p.Server == Pilot.Server && p.Context?.Sector == context.Sector && p.GroupMembers.Contains(context.Avatar) && CanLead(context, p.Avatar, false))] : []; // a wormhole needs no formation, only that they are near
        bool his = hole.Caster.Length > 0;
        if (his && !followers.Any(p => IsNamed(p, hole.Caster)))
        {
            MultiboxState? caster = null;
            foreach (var peer in _own) if (IsNamed(peer, hole.Caster)) caster = peer;
            Play?.Autopilot.Stop("Command refused", hole.Caster + (caster is null ? " is not in your group." : caster.Context?.Sector != context?.Sector ? " is not in this sector." : !caster.FollowWormhole ? " does not follow into wormholes (an option of multibox)." : " cannot be reached."));
            return false;
        }
        _crew = [.. followers.Select(static p => p.Instance)]; // who does not go through stays
        if (followers.Length > 0)
        {
            var group = client.FindGroup();
            int now = group == null ? 0 : (int)group->Formation.Value;
            _crewSector = context!.Sector;
            _formation = now is EnbNextFormation.Slot or EnbNextFormation.Block or EnbNextFormation.Pipe ? now : DefaultFormation;
        }
        (_opener, _asksOpener) = (null, false);
        foreach (var peer in followers)
        {
            bool opens = his && IsNamed(peer, hole.Caster);
            var input = new EnbMultiboxInput(Guid.NewGuid(), "wormhole", opens ? (uint)hole.AbilityId : uint.MaxValue, context!);
            if (opens) _opener = input.Id;
            _telling.Enqueue((input, peer));
        }
        return his || wormholes.Open(hole.AbilityId);
    }

    // The request to him has come to its end: he has it, and the wormhole is expected here too; or he is not to be reached.
    private void HearOfOpener()
    {
        if (!_asksOpener) return;
        _asksOpener = false;
        if (_sending is not { IsCompletedSuccessfully: true, Result: true })
        {
            LoseOpener();
            return;
        }
        _opener = null;
        Play?.Wormholes.Expect();
    }

    // Without the autopilot nobody waits for the others either (StepTogether).
    private void LoseOpener()
    {
        _opener = null;
        Play?.Autopilot.Stop("Command refused", "the one who opens the wormhole does not answer.");
    }

    private static bool IsNamed(MultiboxState peer, string name) => SavedAccountStore.Same(peer.Name, name);

    // Who leads is who has the autopilot on: he began the route, and he goes on until it ends or he is stopped.
    private void StepTogether(MultiboxPeer bus)
    {
        var group = client.FindGroup();
        int formation = group == null ? 0 : (int)group->Formation.Value;
        if (Play is not { Autopilot: { IsOn: true } autopilot } play)
        {
            if (_wasOn && _crew.Length > 0 && Play?.Autopilot.StopReason == "Destination reached" && Context is { } there && there.Sector != _crewSector) (_last, _lastSector, _lastSince) = (_crew, there.Sector, client.FrameTime);
            (_crew, _wasOn) = ([], false);
            FormAtTheEnd(bus, group);
            if (formation != 0 && !client.IsGroupLeader()) Go(NextTogether.Following, "in the leader's formation");
            else Go(NextTogether.Alone, "no autopilot");
            return;
        }
        _last = [];
        if (Context is not { } context) return; // it loads
        uint now = client.FrameTime;
        if (!_wasOn)
        {
            (_wasOn, _crewSector, _formation) = (true, context.Sector, 0);
            Go(NextTogether.Alone, "the route begins");
            // The group flies together: all of the player's own that are here, in a formation or not yet.
            if (client.IsGroupLeader()) _crew = [.. WithUs(bus, context)];
            if (_crew.Length > 0) Go(NextTogether.Placing, "the route begins");
            (_saidOf, _stood) = (null, false);
        }
        else if (context.Sector != _crewSector)
        {
            _crewSector = context.Sector;
            _saidOf = null;
            if (_crew.Length > 0)
            {
                Go(NextTogether.Flying, "a jump");
                Go(NextTogether.Arriving, "a jump");
            }
        }
        if (Together is NextTogether.Alone or NextTogether.Following or NextTogether.Flying) Fly(bus, context, play, formation);
        else Gather(bus, context, play, group == null || !client.IsInGroup(), formation, now);
    }

    // Those who came along with the last jump of the route, the sector, and since when the leader is there.
    private Guid[] _last = [];
    private uint _lastSector, _lastSince;

    // The route is over where the last jump led, and the ship is the player's. A formation that has gone with the jump is made once more when all are there; nothing waits for it, and as soon as he warps it is off.
    private void FormAtTheEnd(MultiboxPeer bus, Net7.Retail.EnbGroupInfoAuxData* group)
    {
        if (_last.Length == 0 || client.IsLoading) return;
        if (Context is not { } context || context.Sector != _lastSector || WarpsItself || group != null && (!client.IsGroupLeader() || group->Formation.Value != 0))
        {
            _last = [];
            return;
        }
        if (group == null || !client.IsInGroup() || _stood && client.FrameTime - _lastSince < ToldAgain) return;
        bool here = false;
        foreach (var peer in bus.Peers)
        {
            if (Array.IndexOf(_last, peer.Instance) < 0) continue;
            if (peer.Context?.Sector != context.Sector || peer.Warps) return;
            here = true;
        }
        _last = [];
        if (here) Play?.Formation.Ask(_formation is 0 ? DefaultFormation : _formation);
    }

    // The player's own who say that they fly in the formation here.
    private IEnumerable<Guid> Flyers(MultiboxPeer bus, EnbMultiboxContext context)
        => bus.Peers.Where(p => p.InFormation && IsWithUs(p, context)).Select(static p => p.Instance);

    private IEnumerable<Guid> WithUs(MultiboxPeer bus, EnbMultiboxContext context) => bus.Peers.Where(p => IsWithUs(p, context)).Select(static p => p.Instance);

    private bool IsWithUs(MultiboxState peer, EnbMultiboxContext context) => peer.Server == Pilot.Server && peer.Context?.Sector == context.Sector && peer.GroupMembers.Contains(context.Avatar);

    // Once for each: that the others wait for him.
    private void SayWaits(string name, string why)
    {
        if (_saidOf == name) return;
        _saidOf = name;
        client.SayPlain(0x13, "Autopilot waits: " + name + why);
    }

    private uint _cameSector;

    // Since when each is in this sector, whether a route is flown or not.
    private void NoteArrivals(MultiboxPeer bus, EnbMultiboxContext context)
    {
        if (_cameSector != context.Sector) _cameAt.Clear();
        _cameSector = context.Sector;
        foreach (var peer in bus.Peers)
            if (peer.Context?.Sector == context.Sector) _cameAt.TryAdd(peer.Instance, client.FrameTime);
            else _cameAt.Remove(peer.Instance);
    }

    // Who has joined on the way comes along, and who has left stays. At a gate and at a wormhole the server ends formations by itself: it stays as it was before.
    private void Fly(MultiboxPeer bus, EnbMultiboxContext context, EnbNextPlay play, int formation)
    {
        var autopilot = play.Autopilot;
        if (autopilot.IsLeaving)
        {
            _stood = formation != 0;
            return;
        }
        if (!client.IsGroupLeader() || formation == 0)
        {
            _crew = [];
            Go(NextTogether.Alone, "no formation");
            return;
        }
        if (formation is EnbNextFormation.Slot or EnbNextFormation.Block or EnbNextFormation.Pipe) _formation = formation;
        bool same = true, isOut = false;
        int count = 0;
        foreach (var peer in bus.Peers)
        {
            if (!peer.InFormation || peer.Server != Pilot.Server || peer.Context is not { } its || its.Sector != context.Sector || !peer.GroupMembers.Contains(context.Avatar)) continue;
            count++;
            same &= Array.IndexOf(_crew, peer.Instance) >= 0;
            isOut |= !IsPlaced(its, context);
        }
        if (!same || count != _crew.Length) _crew = [.. Flyers(bus, context)];
        Go(_crew.Length > 0 ? NextTogether.Flying : NextTogether.Alone, _crew.Length > 0 ? "all are in their places" : "nobody flies along");
        if (!isOut || autopilot.IsInWarp || client.Mode != 0 || play.Routes.NextWormhole != null) _isOut = false;
        else if (!_isOut) (_isOut, _outSince) = (true, client.FrameTime);
        else if (client.FrameTime - _outSince >= EnbNextFormation.Grace) Go(NextTogether.Placing, "one is not in his place");
    }

    private bool IsPlaced(EnbMultiboxContext its, EnbMultiboxContext context) => client.FindClientObjectByObjectId(its.Ship) is { } ship && EnbNextFormation.LeaderOf(ship) == context.Ship;

    private void Gather(MultiboxPeer bus, EnbMultiboxContext context, EnbNextPlay play, bool isUnknown, int formation, uint now)
    {
        NoteArrivals(bus, context);
        int here = 0;
        string? gone = null;
        uint last = 0;
        foreach (var peer in bus.Peers)
        {
            if (Array.IndexOf(_crew, peer.Instance) < 0) continue;
            here++;
            if (peer.Context?.Sector != context.Sector) gone ??= peer.Name;
            else
            {
                uint at = _cameAt.GetValueOrDefault(peer.Instance, now);
                if (last == 0 || now - at < now - last) last = Math.Max(1, at);
            }
        }
        if (here == 0)
        {
            _crew = [];
            Go(NextTogether.Alone, "the others have gone");
            return;
        }
        if (gone is not null)
        {
            Go(NextTogether.Arriving, "one is still on his way");
            SayWaits(gone, " is still on the way.");
            return;
        }
        uint together = Math.Min(now - _since, now - last);
        if (together > PlaceTime && play.Routes.NextWormhole == null && client.Mode == 0)
        {
            string? late = null;
            foreach (var peer in bus.Peers) if (Array.IndexOf(_crew, peer.Instance) >= 0 && !IsPlaced(peer.Context!, context)) late ??= peer.Name;
            play.Autopilot.Stop("The group did not form up", formation == 0 || late is null ? "there is no formation." : late + " did not take a place in the formation.");
            _crew = [];
            Go(NextTogether.Alone, "it took too long");
            return;
        }
        if (isUnknown) return; // the server has not told of the group yet
        if (!client.IsGroupLeader())
        {
            _crew = [];
            Go(NextTogether.Alone, "somebody else leads");
            return;
        }
        if (play.Autopilot.IsInWarp) return; // the player's own
        // A wormhole, which is only ever the first step, needs no formation, only that they are near him who opens it; one that stands is left alone.
        if (play.Routes.NextWormhole is { } hole)
        {
            if (FindFar(bus, hole) is not { } far) Go(NextTogether.Flying, "all are near");
            else SayWaits(far, " is too far away.");
            return;
        }
        if (client.Mode != 0)
        {
            Go(NextTogether.Flying, "nothing to wait for on a planet");
            return;
        }
        if (formation == 0)
        {
            Go(NextTogether.Forming, "there is no formation");
            // Through a gate it comes along, and the server tells it again.
            if (_hasMade || _stood && together < ToldAgain) return;
            (_hasMade, _askedForm) = (true, now);
            play.Formation.Ask(_formation is 0 ? DefaultFormation : _formation);
            return;
        }
        Go(NextTogether.Placing, "one is not in his place");
        bool all = true, asks = !_hasMade || now - _askedForm >= JoinAgain;
        foreach (var peer in bus.Peers)
        {
            if (Array.IndexOf(_crew, peer.Instance) < 0 || IsPlaced(peer.Context!, context)) continue;
            all = false;
            if (peer.InFormation || !asks) continue;
            (_hasMade, _askedForm) = (true, now);
            _telling.Enqueue((new(Guid.NewGuid(), "form", 0, context), peer));
        }
        if (all && now - last >= Settle && !play.Formation.IsMending) Go(NextTogether.Flying, "all are in their places");
    }

    /// <summary>How far a wormhole reaches those who go through it.</summary>
    public Func<int, float?> WormholeRange { get; set; } = EnbNextRouteTravel.RangeOf;

    // Who is too far from him who opens it: he himself from this ship first. (That the "Range" of the skill, 1000 at each level, is this distance is an assumption: the server has not told.)
    private string? FindFar(MultiboxPeer bus, EnbRouteWormhole hole)
    {
        float range = WormholeRange(hole.AbilityId) ?? 1000f;
        EnbClientGameObject? center = client.GetShipObject();
        foreach (var peer in bus.Peers)
        {
            if (hole.Caster.Length == 0 || !IsNamed(peer, hole.Caster) || Array.IndexOf(_crew, peer.Instance) < 0) continue;
            var his = peer.Context is { } its ? client.FindClientObjectByObjectId(its.Ship) : null;
            if (!IsWithin(center, his, range)) return peer.Name;
            center = his;
        }
        foreach (var peer in bus.Peers)
            if (Array.IndexOf(_crew, peer.Instance) >= 0 && !IsWithin(center, peer.Context is { } its ? client.FindClientObjectByObjectId(its.Ship) : null, range)) return peer.Name;
        return null;
    }

    private bool IsWithin(EnbClientGameObject? one, EnbClientGameObject? other, float range) => one is not null && other is not null && Distance(one, other) is { } away && away <= range;

    private int DefaultFormation => Options.AutoFormation switch { 2 => EnbNextFormation.Slot, 3 => EnbNextFormation.Block, _ => EnbNextFormation.Pipe };

    // ---- the warp that a follower stops

    private readonly Queue<(EnbMultiboxInput Note, Guid To)> _words = [];

    // As pressed in the leader's client: asked, and the time of it; null: nothing is asked.
    private uint? _pressedAt;
    private bool _pressedStop;
    private Task<bool> _press = Task.FromResult(true);

    // In Retail the button stops the one ship, and the leader flies on. While the group flies by the autopilot it stops all: this client sends nothing to the server, and the leader's ends his warp, with which the formation stops.
    private bool PressOnTheWay(bool stop)
    {
        if (Bus is not { } bus || !Options.Enabled || Context is not { } context || client.IsGroupLeader() || !client.IsInGroup() || client.FindGroup()->Formation.Value == 0) return false;
        if (FindLeader() is not { OnRoute: true } leader || leader.Context?.Sector != context.Sector) return false;
        if (_pressedAt is not null) return true;
        (_pressedAt, _pressedStop) = (client.FrameTime, stop);
        _press = SendNote(bus, leader.Instance, new(Guid.NewGuid(), WarpStop, stop ? 1u : 0u, context));
        return true;
    }

    private bool WarpsItself => EnbNextFormation.IsWarping(client.GetPlayerObject());

    // The leader's client is not to be reached, or has nothing to end: then this ship stops by itself, as in Retail.
    private void LookAtPress()
    {
        if (_pressedAt is not { } at) return;
        bool failed = _press.IsCompleted && !(_press.IsCompletedSuccessfully && _press.Result);
        if (!failed && client.FrameTime - at < PressTime) return;
        _pressedAt = null;
        if (WarpsItself) client.StopWarp();
    }

    /// <summary>So long the leader's client may take to answer (milliseconds).</summary>
    public const uint PressTime = 2000;

    private void HearOfWarp(MultiboxState? from, string action, EnbMultiboxInput? input)
    {
        if (!Options.Enabled || from is null || !IsOwn(from.Instance) || input is null || Context is not { } context || input.Context.Sector != context.Sector) return;
        if (action == WarpStop)
        {
            bool ends = client.IsGroupLeader() && Play?.Autopilot.PressedByAnother(input.Target != 0) == true;
            _words.Enqueue((new(Guid.NewGuid(), RouteEnd, ends ? 1u : 0u, context), from.Instance));
        }
        else if (_pressedAt is not null && from.Leader)
        {
            if (input.Target == 0)
            {
                // The route was over already: the press is this ship's own, as the button would have done it.
                _pressedAt = null;
                if (!_pressedStop || WarpsItself) client.StopWarp();
            }
            else
            {
                _pressedAt = null;
                client.SayPlain(0x13, "Autopilot stopped.");
            }
        }
    }

    // ---- the offer to join

    // The server offers a formation to those who are there when it is made (EnbSClient.FormationOffers); who comes later is told by the leader's client that he flies in one.
    private (Guid Leader, uint Sector) _offer;

    private void LookAtOffer()
    {
        if (_play is not { Formation: var own }) return;
        if (client.IsGroupLeader() || Context is not { } context || FindLeader() is not { InFormation: true } leader || leader.Context?.Sector != context.Sector)
        {
            if (_offer != default) own.Withdrawn();
            _offer = default;
            return;
        }
        var now = (leader.Instance, context.Sector);
        if (now == _offer) return;
        _offer = now;
        own.OfferedLate();
    }

    private EnbClientGameObject? LeaderShip() => FindLeader()?.Context is { } its && Context is { } context && its.Sector == context.Sector ? client.FindClientObjectByObjectId(its.Ship) : null;

    private float? LeaderDistance() => FindLeader()?.Context is { } its && Context is { } context && its.Sector == context.Sector ? DistanceTo(its) : null;

    private float? DistanceTo(EnbMultiboxContext its) => client.FindClientObjectByObjectId(its.Ship) is { } his && client.GetShipObject() is { } ship ? Distance(his, ship) : null;

    private float? Distance(EnbClientGameObject one, EnbClientGameObject other)
    {
        if (one.PositionState == null || other.PositionState == null) return null;
        System.Numerics.Vector3 a = default, b = default;
        one.PositionState->Vt->GetPosition(one.PositionState, &a, client.FrameTime);
        other.PositionState->Vt->GetPosition(other.PositionState, &b, client.FrameTime);
        return System.Numerics.Vector3.Distance(a, b);
    }

    private int _offers;
    private uint? _offeredAt;

    // One second after an offer: what "Form up" goes by (00597E40), the name and the own formation, and whether the name came with the data of the group. No names.
    private void NoteOffer()
    {
        if (Log is null) return;
        if (_offers != client.FormationOffers) (_offers, _offeredAt) = (client.FormationOffers, client.FrameTime);
        if (_offeredAt is not { } at || client.FrameTime - at < 1000) return;
        _offeredAt = null;
        var group = client.FindGroup();
        if (group == null)
        {
            Log("Formation: offered; the data of the group are not valid.");
            return;
        }
        Log($"Formation: offered; its name {(client.IsFormationNamedByTheLine ? "did NOT come with the group (taken from the line)" : "came with the group: " + System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(group->FormationName.Value)))}, own formation {(int)group->Formation.Value}, place {group->Position.Value}, state {group->Object.Property.State}, mode {client.Mode}, distance {(LeaderDistance() is { } far ? (int)far : -1)}");
    }

    // What the server says to a question to join, and to the leader while he waits, goes into the log, without the names of the group.
    private void NoteRefusal(int kind, ReadOnlySpan<byte> text)
    {
        if (Log is null || text.Length is 0 or > LongestNote || text.IndexOf("formation"u8) < 0) return;
        uint? asked = _play?.Formation.AskedToJoin;
        bool waits = Together is NextTogether.Arriving or NextTogether.Forming or NextTogether.Placing, joins = asked is { } at && client.FrameTime - at <= JoinAgain;
        if (!waits && !joins) return;
        string line = System.Text.Encoding.Latin1.GetString(text).Replace(Pilot.Name, "(this pilot)", StringComparison.OrdinalIgnoreCase);
        var group = client.FindGroup();
        if (group != null)
            for (var member = group->Members.Begin; member < group->Members.End; member++)
                if (EnbNextGalaxy.TextOf(((Net7.Retail.EnbGroupMemberAuxData*)*member)->Name.Value) is { Length: > 0 } name) line = line.Replace(name, "(a member)", StringComparison.OrdinalIgnoreCase);
        Log((joins ? $"Formation: asked to join {client.FrameTime - asked} ms ago, distance {(LeaderDistance() is { } far ? (int)far : -1)}" : "Autopilot: waits, " + TogetherWhy) + $"; the server says ({kind}) {line}");
    }

    // What the leader's client asks of this one on the way; whether it may was looked at before.
    private void Travel(EnbMultiboxInput input)
    {
        if (Play is not { } play) return;
        if (input.Action == "form")
        {
            if (client.FindGroup() is var group && group != null && !client.IsGroupLeader() && group->Formation.Value == 0 && !EnbNextFormation.IsWarping(client.GetPlayerObject())) play.Formation.Ask(EnbNextFormation.Join);
            return;
        }
        play.Wormholes.Expect();
        if (input.Target < int.MaxValue) play.Wormholes.Open((int)input.Target);
    }

    // ---- the formation

    // Its own client says it flies in the formation of this one's ship, and here its ship keeps another place.
    private bool IsOneLeftOut()
    {
        if (Bus == null || !Options.Enabled || Context is not { } context) return false;
        foreach (var peer in _own)
            if (peer.InFormation && peer.Context is { } member && member.Sector == context.Sector && client.FindClientObjectByObjectId(member.Ship) is { } ship && EnbNextFormation.LeaderOf(ship) != context.Ship) return true;
        return false;
    }
}
