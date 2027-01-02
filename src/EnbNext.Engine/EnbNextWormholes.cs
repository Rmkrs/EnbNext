using System.Collections.Immutable;
using System.Text;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>The player still sees that question of the server (0xBE), in front of the view or on the chat's button.</summary>
    internal bool IsAskedAction(uint id) => _asked11AC.Entries.Contains(id) || _asked11DC.Entries.Contains(id);
}

/// <summary>The wormholes of a route (Next's own): one is opened with the ability's own command, as its shortcut does, and the server's question whether to go through is answered with yes by the client itself, once, when it came within a minute of that.
/// Every other question is the player's.</summary>
public sealed class EnbNextWormholes(EnbSClient client) : IEnbQuestionListener
{
    /// <summary>So long a question is expected (milliseconds).</summary>
    public const uint ExpectedTime = 60000;

    private readonly List<(uint Id, int Type)> _shown = [];
    private uint _since;

    public bool Expects { get; private set; }

    /// <summary>Opens the wormhole of that ability; false: not now.</summary>
    public bool Open(int ability)
    {
        if (ability < 0 || client.IsLoading || client.IsConnectionLost || client.IsInAvatarPresentation) return false;
        Expect();
        ((IEnbInterfaceClient)client).SendAbility(ability);
        return true;
    }

    /// <summary>A wormhole is on its way: this client opens it, or another one of the player's. One that the server has asked about already is taken now.</summary>
    public void Expect()
    {
        (Expects, _since) = (true, client.FrameTime);
        _shown.RemoveAll(q => !client.IsAskedAction(q.Id));
        if (_shown.Count == 0) return;
        var (id, type) = _shown[0];
        _shown.RemoveAt(0);
        Expects = false;
        ((IEnbInterfaceClient)client).SendActionAnswer(id, true);
        client.EndAction(type, id);
    }

    public bool? Answer(uint id, int type, ReadOnlySpan<byte> text)
    {
        if (!IsWormhole(text)) return null;
        if (Expects && client.FrameTime - _since < ExpectedTime)
        {
            Expects = false;
            return true;
        }
        _shown.Add((id, type));
        return null;
    }

    public void Over(uint id, int type) => _shown.RemoveAll(q => q.Id == id);

    private static bool IsWormhole(ReadOnlySpan<byte> text)
    {
        for (; text.Length >= 8; text = text[1..])
            if (Ascii.EqualsIgnoreCase(text[..8], "wormhole"u8)) return true;
        return false;
    }
}

/// <summary>What of Next's own flies along: the route, the autopilot and the wormholes of the ported client. The host makes one for each client, gives it to the client, and calls <see cref="Step"/> once a frame behind <see
/// cref="EnbSClient.RunFrame"/>.</summary>
public sealed class EnbNextPlay
{
    private readonly EnbSClient _client;
    private readonly ImmutableArray<EnbRouteWormhole>.Builder _holes = ImmutableArray.CreateBuilder<EnbRouteWormhole>();
    private (bool Run, int Create, int Extended) _own;
    private readonly List<EnbNextCrewMember> _crew = [];
    private bool _crewHelps, _modern;
    private uint _lookedAt;
    private bool _looked;

    public EnbNextRoutes Routes { get; }
    public EnbNextAutopilot Autopilot { get; }
    public EnbNextWormholes Wormholes { get; }
    public EnbNextFormation Formation { get; }

    /// <summary>What is answered for the player.</summary>
    public EnbNextAnswers Answers { get; } = new();

    /// <summary>What the keys of Next's own actions do.</summary>
    internal EnbNextKeys Keys { get; }

    /// <summary>What the player changed of the labels in space.</summary>
    public EnbNextLabels Labels { get; } = new();

    /// <summary>In a station.</summary>
    public EnbNextStationWalk Walk { get; }

    /// <summary>The player's own other clients; null: he plays with one.</summary>
    public IEnbNextCrew? Crew { get; set; }

    /// <summary>The player's option "Use wormholes in routes"; off at first.</summary>
    public bool UsesWormholes { get; set; }

    /// <summary>His markers, his waypoint and the arrow to it.</summary>
    public EnbNextWaypoints Waypoints { get; }

    /// <summary>The missions he follows.</summary>
    public EnbNextMissions Missions { get; }

    /// <summary>The damage meter.</summary>
    public EnbNextDamage Damage { get; }

    /// <summary>The music player.</summary>
    internal EnbNextMusic Music { get; }

    /// <summary>All items there are; read when its window begins it (<see cref="EnbNextCatalogue.Begin"/>), a little in each frame.</summary>
    internal EnbNextCatalogue Catalogue { get; }

    /// <param name="book">The player's markers, which are the same in each session; none: his are not known.</param>
    /// <param name="tracked">The missions he follows, likewise.</param>
    /// <param name="routes">His saved warp routes, likewise.</param>
    /// <param name="avoided">The navs he avoids, likewise.</param>
    public EnbNextPlay(EnbSClient client, EnbWaypointBook? book = null, EnbTrackedBook? tracked = null, EnbRouteBook? routes = null, EnbAvoidedBook? avoided = null)
    {
        _client = client;
        Routes = new(client);
        Waypoints = new(client, Routes, book ?? new());
        Wormholes = new(client);
        Keys = new(client);
        Catalogue = new(client);
        Music = new(client);
        Damage = new(client, Routes);
        Missions = new(client, Waypoints, tracked ?? new());
        Formation = new(client);
        SavedRoutes = new(client, routes ?? new());
        Autopilot = new(client, Routes)
        {
            SavedRoutes = SavedRoutes,
            OpenWormhole = hole => Crew is { } crew ? crew.Open(hole, Wormholes) : hole.Caster.Length == 0 && Wormholes.Open(hole.AbilityId),
            Waits = () => Crew?.Waits == true || Formation.IsMending,
            ShortOfEnergy = () => Crew?.ShortOfEnergy,
        };
        Walk = new(client);
        client.OwnWalk = Walk;
        client.OwnPilot = Autopilot;
        client.OwnMeter = Damage;
        client.OwnMarks = Waypoints.Marks;
        client.OwnMissions = Missions;
        client.OwnWarpRoute = WarpRoute = new(client);
        client.OwnWarpPlan = WarpPlan = new(client, avoided ?? new(), Routes.CurrentSector);
        client.QuestionListener = Wormholes;
        client.OwnLabels = Labels;
        client.OwnAnswers = Answers;
    }

    /// <summary>The warp routes the player has saved.</summary>
    public EnbNextSavedRoutes SavedRoutes { get; }

    /// <summary>The kind of way the client picks to his target, and the navs he avoids.</summary>
    internal EnbNextWarpPlan WarpPlan { get; }

    /// <summary>The way of the warp that the player puts together on the map.</summary>
    internal EnbNextWarpRoute WarpRoute { get; }

    /// <summary>The client ends, or another one plays.</summary>
    public void Leave()
    {
        Autopilot.Stop("Session ended");
        Keys.Leave();
        Walk.End();
        Waypoints.Leave();
        Catalogue.Dispose();
        Music.Leave();
        Damage.Leave();
        Missions.Leave();
        WarpRoute.Leave();
        if (ReferenceEquals(_client.OwnWarpRoute, WarpRoute)) _client.OwnWarpRoute = null;
        if (ReferenceEquals(_client.OwnMissions, Missions)) _client.OwnMissions = null;
        if (ReferenceEquals(_client.OwnWalk, Walk)) _client.OwnWalk = null;
        if (ReferenceEquals(_client.OwnPilot, Autopilot)) _client.OwnPilot = null;
        if (ReferenceEquals(_client.OwnMeter, Damage)) _client.OwnMeter = null;
        if (ReferenceEquals(_client.QuestionListener, Wormholes)) _client.QuestionListener = null;
        if (ReferenceEquals(_client.OwnLabels, Labels)) _client.OwnLabels = null;
        if (ReferenceEquals(_client.OwnAnswers, Answers)) _client.OwnAnswers = null;
        if (ReferenceEquals(_client.OwnMarks, Waypoints.Marks)) _client.OwnMarks = null;
    }

    public void Step()
    {
        if (!_looked || _client.FrameTime - _lookedAt >= 1000)
        {
            (_looked, _lookedAt) = (true, _client.FrameTime);
            FindTravel();
        }
        Routes.Step();
        Formation.Step();
        Autopilot.Step();
        Walk.Step();
        Waypoints.Step();
        Keys.Step(_modern);
        Catalogue.Step();
        Music.Step();
        Damage.Step();
        Missions.Step();
        WarpRoute.Step();
        WarpPlan.Step();
    }

    /// <summary>What of the player's options is for this.</summary>
    public void Take(EnbNext.Presentation.EnbQualityOfLifeOptions options)
    {
        UsesWormholes = options.RouteWormholes;
        Autopilot.PrefersSavedRoutes = options.PreferSavedRoutes;
        WarpPlan.Kind = (EnbWarpKind)options.WarpRoute;
        _modern = options.ModernUi;
        Waypoints.Take(options);
        (Labels.AlwaysShown, Labels.Kinds, Labels.HidesStrip, Labels.HiddenIcons, Labels.HidesCorpses, Labels.HidesHarvestables, Labels.AttackerNames) = (options.AlwaysShowLabels, options.LabelKinds, options.HideGutterRail, options.HiddenIconKinds, options.HideCorpses, options.HideHarvestables, options.AttackerNames);
        (Answers.TakesInvitations, Answers.TakesTrades, Formation.JoinsByItself) = (options.AutoAcceptGroupInvites, options.AutoAcceptTrade, options.AutoFormUp);
        Damage.IsModern = options.ModernUi;
        Missions.Take(options);
        (Walk.FreeMovement, Walk.LetterKeys, Walk.LookSpeed) = (options.StationFreeMovement, options.StationLetterKeys, options.LookSpeedPercent / 100f);
        _client.CameraTurnSpeed = options.TurnSpeedPercent / 100f;
    }

    // Once a second; another value only when something of it is another. Into Smuggler's Run go all of the player's own, or none; a wormhole needs one who can, and all others that follow him who leads.
    private void FindTravel()
    {
        int count = Crew?.Count ?? 0;
        bool mines = EnbNextRouteTravel.Mines(_client) != false;
        bool run = EnbNextRouteTravel.FindRedDragon(_client) >= EnbNextRouteTravel.Standing, follow = true, same = _crew.Count == count;
        for (int i = 0; i < count; i++)
        {
            var member = Crew![i];
            mines |= member.Mines;
            run &= member.SmugglersRun;
            follow &= member.Follows || !member.IsHere;
            same = same && _crew[i] == member;
        }
        Labels.CanMine = mines;
        bool opens = UsesWormholes && (count == 0 || Crew!.Leads && follow);
        var (create, extended) = opens ? EnbNextRouteTravel.FindRanks(_client) : (0, 0);
        var own = (run, create, extended);
        if (same && own == _own && opens == _crewHelps) return;
        (_own, _crewHelps) = (own, opens);
        _crew.Clear();
        _holes.Clear();
        EnbNextRouteTravel.AddWormholes(_holes, (create, extended), "");
        for (int i = 0; i < count; i++)
        {
            var member = Crew![i];
            _crew.Add(member);
            if (opens && member.IsHere) EnbNextRouteTravel.AddWormholes(_holes, (member.Create, member.Extended), member.Name);
        }
        Routes.Travel = new(run, _holes.ToImmutable());
    }
}
