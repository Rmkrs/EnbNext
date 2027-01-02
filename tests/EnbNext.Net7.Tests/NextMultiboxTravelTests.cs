using System.Collections.Immutable;
using System.Numerics;
using EnbNext.App;
using EnbNext.Net7.Retail;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>The player's own clients travel together: where the route may go, who opens the wormhole and who goes through it, the wait behind it, the formation made again, and one that the server left out of it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextMultiboxTravelTests
{
    private const uint Me = NextOwnWorld.Player, Ann = 21, Bo = 22;

    private sealed class Crew : IEnbNextCrew
    {
        public readonly List<EnbNextCrewMember> Members = [];
        public int Count => Members.Count;
        public EnbNextCrewMember this[int place] => Members[place];
        public bool Leads { get; set; }
        public bool Waits { get; set; }
        public bool Open(EnbRouteWormhole hole, EnbNextWormholes wormholes) => false;
    }

    /// <summary>SdlApplication.UpdateRouteTravel, over thousands of made-up groups.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhereTheRouteMayGoIsTodays() => Rig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        world.SetPilot((1, 2));
        int create, extended;
        fixed (byte* a = "Create Wormhole\0"u8, b = "Extended Wormhole\0"u8) (create, extended) = (EnbSkillNames.Find(a), EnbSkillNames.Find(b));
        var play = new EnbNextPlay(world.Client);
        var crew = new Crew();
        play.Crew = crew;
        var random = new Random(293);
        int shared = 0, refused = 0;
        for (int round = 0; round < 2000; round++)
        {
            var (own, ownMore) = (random.Next(10), random.Next(10));
            world.SetSkill(create, own);
            world.SetSkill(extended, ownMore);
            play.UsesWormholes = random.Next(4) > 0;
            crew.Leads = random.Next(4) > 0;
            crew.Members.Clear();
            for (int i = random.Next(4); i > 0; i--) crew.Members.Add(new("Pilot " + i, random.Next(2) == 0, random.Next(10), random.Next(10), random.Next(5) > 0));
            world.Client.FrameTime += 1000;
            play.Step();

            // The own standing is not known here, so it is no for the Run whatever the others have.
            var holes = ImmutableArray.CreateBuilder<EnbRouteWormhole>();
            bool follow = true;
            foreach (var p in crew.Members) follow &= p.Follows;
            if (play.UsesWormholes && (crew.Members.Count == 0 || crew.Leads && follow))
            {
                EnbNextRouteTravel.AddWormholes(holes, (own, ownMore), "");
                foreach (var p in crew.Members) EnbNextRouteTravel.AddWormholes(holes, (p.Create, p.Extended), p.Name);
            }
            Assert.False(play.Routes.Travel.SmugglersRun);
            Assert.Equal(holes, play.Routes.Travel.Wormholes);
            if (crew.Members.Count > 0 && holes.Any(static h => h.Caster.Length > 0)) shared++;
            else if (crew.Members.Count > 0 && play.UsesWormholes) refused++;
        }
        Assert.True(shared > 200 && refused > 200, $"{shared} {refused}");
        // How far it reaches stands in the table of the skills, for each of them.
        var all = ImmutableArray.CreateBuilder<EnbRouteWormhole>();
        EnbNextRouteTravel.AddWormholes(all, (9, 9), "");
        Assert.True(all.Count > 5);
        Assert.All(all, static h => Assert.True(EnbNextRouteTravel.RangeOf(h.AbilityId) is > 100f and < 20000f, h.Destination));

        // The option alone, when only another one can open them.
        world.SetSkill(create, 0);
        world.SetSkill(extended, 0);
        crew.Leads = true;
        crew.Members.Clear();
        crew.Members.Add(new("Ann", true, 3, 3, true));
        foreach (bool uses in (bool[])[false, true, false, true])
        {
            play.UsesWormholes = uses;
            world.Client.FrameTime += 1000;
            play.Step();
            Assert.Equal(uses, play.Routes.Travel.Wormholes.Length > 0);
        }

        // The same answer stays the same object, and makes nothing.
        var travel = play.Routes.Travel;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            world.Client.FrameTime += 1000;
            play.Step();
        }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Same(travel, play.Routes.Travel);
        play.Leave();
    });

    /// <summary>Somebody can mine: the player himself, or one of his own in the group, wherever that one is. While his skills are not known nothing is hidden.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoCanMineIsKnown() => Rig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        var play = new EnbNextPlay(world.Client);
        var crew = new Crew();
        bool Mines()
        {
            world.Client.FrameTime += 1000;
            play.Step();
            return play.Labels.CanMine;
        }

        world.SetPilot(null);
        Assert.True(EnbNextRouteTravel.Mines(world.Client) is null && Mines());
        world.SetPilot((1, 2));
        Assert.Equal(NextMultibox.ProspectSkill, Skill("Prospect\0"u8));
        world.SetSkill(NextMultibox.ProspectSkill, 0);
        Assert.True(EnbNextRouteTravel.Mines(world.Client) is null && Mines()); // not one of them is told yet
        world.SetSkill(0, 1);
        Assert.False(Mines());
        world.SetSkill(NextMultibox.ProspectSkill, 1);
        Assert.True(Mines());
        world.SetSkill(NextMultibox.ProspectSkill, 0);
        play.Crew = crew;
        Assert.False(Mines());
        crew.Members.Add(new("Ann", false, 0, 0, false));
        Assert.False(Mines());
        crew.Members.Add(new("Bo", false, 0, 0, false, false, true));
        Assert.True(Mines());
        crew.Members.RemoveAt(1);
        Assert.False(Mines());
        play.Leave();

        // Each tells the others of it.
        var box = new NextMultibox(world.Client, NextMultiboxPilot.Of("Sunrise", "somebody", 7, "Jenna"), Guid.NewGuid());
        Assert.False(box.Capture()!.Mines);
        world.SetSkill(NextMultibox.ProspectSkill, 1);
        var now = box.Capture()!;
        Assert.True(now.Mines);
        Assert.Same(now, box.Capture());

        static int Skill(ReadOnlySpan<byte> name)
        {
            fixed (byte* p = name) return EnbSkillNames.Find(p);
        }
    });

    /// <summary>Into Smuggler's Run only when all of the player's own have the standing; other players do not count.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SmugglersRunIsForAllOrNone() => Rig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        var play = new EnbNextPlay(world.Client);
        var crew = new Crew();
        string key = NextRoutesTests.RedDragonKey(Path.Combine(EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientIniDirectory, "cfaction_t.ini"));
        bool Run(float standing, params bool[] others)
        {
            world.SetFaction(7, key, standing);
            crew.Members.Clear();
            foreach (bool one in others) crew.Members.Add(new("one", one, 0, 0, false));
            world.Client.FrameTime += 1000;
            play.Step();
            return play.Routes.Travel.SmugglersRun;
        }
        Assert.True(Run(2000f));
        play.Crew = crew;
        Assert.True(Run(2000f));
        Assert.True(Run(2000f, true, true));
        Assert.False(Run(2000f, true, false));
        Assert.False(Run(2000f, false, true));
        Assert.True(Run(2000f, true));
        Assert.False(Run(1999.9f, true));
        play.Leave();
    });

    /// <summary>The packet 0xBC about the group: who asks, about nobody, and what (4, 5, 6, 9 of the leader; 7 and 8 of the others).</summary>
    private static string Ask(uint pilot, int what) => "BC " + Convert.ToHexString([.. BitConverter.GetBytes(pilot), .. BitConverter.GetBytes(0), .. BitConverter.GetBytes(what)]);

    private static void Enter(Seat seat, int sector, int formation)
    {
        seat.World.SetSector(sector);
        uint[] ids = [Me, Ann, Bo];
        seat.Group(seat.World.Client.PlayerObjectId == Me, formation, [.. ids.Where(id => id != seat.World.Client.PlayerObjectId)]);
    }

    // Their ships as the leader sees them in a new sector, and one that the server puts in his place under the leader's.
    private static void See(Seat leader)
    {
        foreach (uint id in (uint[])[Ann, Bo])
        {
            leader.World.Remove(id);
            leader.World.AddObject(id, 1, new Vector3(100f, 0f, 0f));
        }
    }

    private static void Put(Seat leader, uint who)
    {
        var packet = new EnbPacketTestFrame().Int((int)who, (int)Me).Float(1, 2, 3).Make(0x41);
        Assert.True(packet->Vt->ProcessPacket(packet, leader.World.Client));
        EnbPacket.Delete(packet);
    }

    /// <summary>The leader's autopilot flies from sector 3 through a wormhole of <paramref name="caster"/> to 4 and on to 6.</summary>
    private static Table Fly(string caster, int formation = 6, bool follows = true, int mode = 0)
    {
        var t = new Table();
        foreach (var seat in t.Seats)
        {
            seat.Box.Play = new(seat.World.Client);
            seat.Box.Options = new(true, FollowLeaderWormhole: follows);
            Enter(seat, 3, formation);
            seat.World.Client.PutMode(mode);
        }
        See(t.Leader);
        if (formation != 0) foreach (uint id in (uint[])[Ann, Bo]) Put(t.Leader, id);
        t.Publish(() => t.Seats.All(s => s.Box.Bus!.Peers.All(p => p.FollowWormhole == follows && p.InFormation == (formation != 0))));
        t.Leader.World.Client.FrameTime += 1000;
        t.Until(() => t.Leader.Box.Own.Count == 2);
        var world = t.Leader.World;
        world.SetPlace("", "");
        world.AddSystem(100, "Far");
        world.AddSector(3, 100, "Alpha");
        world.AddSector(4, 100, "Beta");
        world.AddSector(6, 100, "Gamma");
        world.AddWay(4, 6);
        world.SetPilot((0, 0));
        var play = t.Leader.Box.Play!;
        t.Leader.World.Client.FrameTime += 1000;
        t.Step(1);
        play.Autopilot.IsAllowed = true;
        play.Routes.Choose(6);
        play.Routes.Travel = new(false, [new("Beta", 77, caster)]);
        play.Routes.Step();
        Assert.Equal("Beta", play.Routes.NextWormhole?.Destination);
        foreach (var seat in t.Seats) seat.World.TakeSent();
        Assert.True(play.Autopilot.Start());
        return t;
    }

    private static string AbilityPacket(NextOwnWorld world)
    {
        string[] before = world.TakeSent();
        ((IEnbInterfaceClient)world.Client).SendAbility(77);
        string packet = Assert.Single(world.TakeSent());
        world.Sent.AddRange(before);
        return packet;
    }

    [Theory]
    [InlineData("", 6, 6), InlineData("ann", 4, 4), InlineData("Bo", 5, 5), InlineData("Ann", 0, 6)]
    public void ThroughTheWormholeAndTogetherAgain(string caster, int formation, int again)
    {
        using var t = Fly(caster, 6);
        var (leader, play) = (t.Leader, t.Leader.Box.Play!);
        // Its formation is what counts, or without one the option for the launch.
        if (formation != 6) leader.Group(true, formation, Ann, Bo);
        t.Until(() => t.Seats.All(static s => s.Box.Play!.Wormholes.Expects));
        foreach (var seat in t.Seats)
        {
            bool opens = seat.Box.Pilot.Name.Equals(caster, StringComparison.OrdinalIgnoreCase) || caster.Length == 0 && seat == leader;
            string packet = AbilityPacket(seat.World);
            Assert.Equal(opens ? [packet] : [], seat.World.TakeSent());
        }

        // The leader is there first: he waits, and asks for nothing while one is still on the way.
        Enter(leader, 4, 0);
        See(leader);
        leader.World.AddGate(84, "Gate to Gamma", new Vector3(1000f, 0f, 0f));
        t.Publish(() => t.Seats[1..].All(static s => s.Box.Bus!.Peers.Any(static p => p.Avatar == Me && p.Context?.Sector == 4)));
        Enter(t.Seats[1], 4, 0);
        t.Publish(() => leader.Box.Bus!.Peers.Any(static p => p.Avatar == Ann && p.Context?.Sector == 4));
        for (int i = 0; i < 20; i++) t.Step(1000);
        Assert.True(play.Autopilot.IsOn && ((IEnbNextCrew)leader.Box).Waits);
        Assert.Empty(leader.World.TakeSent());

        // All are there: the formation, asked for again after ten seconds.
        Enter(t.Seats[2], 4, 0);
        t.Publish(() => leader.Box.Bus!.Peers.All(static p => p.Context?.Sector == 4));
        t.Until(() => leader.World.Sent.Count > 0);
        Assert.Equal([Ask(Me, again)], leader.World.TakeSent());
        Enter(leader, 4, again);
        Enter(t.Seats[2], 4, again);
        Put(leader, Bo);
        t.Publish(() => leader.Box.Bus!.Peers.Any(static p => p.Avatar == Bo && p.InFormation));

        // Bo flies in it; Ann is asked, and joins.
        t.Step(4000);
        Assert.Empty(t.Seats[1].World.TakeSent());
        t.Step(1100);
        t.Until(() => t.Seats[1].World.Sent.Count > 0);
        Assert.Equal([Ask(Ann, 7)], t.Seats[1].World.TakeSent());
        Assert.Empty(t.Seats[2].World.TakeSent());
        Assert.Empty(leader.World.TakeSent());
        Assert.True(((IEnbNextCrew)leader.Box).Waits);
        Enter(t.Seats[1], 4, again);
        t.Publish(() => leader.Box.Bus!.Peers.All(static p => p.InFormation));

        // She says so, but the server has not put her in her place yet.
        for (int i = 0; i < 20; i++) t.Step(100);
        Assert.True(((IEnbNextCrew)leader.Box).Waits);
        Assert.Empty(leader.World.TakeSent());
        Put(leader, Ann);

        // And on.
        t.Until(() => leader.World.Sent.Count > 0);
        Assert.False(((IEnbNextCrew)leader.Box).Waits);
        Assert.Equal((84u, true), (play.Routes.Gate, play.Autopilot.IsOn));
        Assert.StartsWith("17 ", leader.World.TakeSent()[0]);
    }

    private static readonly Vector3[] s_places = [new(30000, 40000, 0), new(60000, 45000, 0), new(90000, 40000, 0)];

    private static void TourNav(Seat seat, uint id, Vector3 at) => NextOwnWorld.Navigate(seat.World.AddObject(id, 0x25, at, "Nav " + id));

    private static void TourShip(Seat leader, int state)
    {
        var ship = (EnbShipAuxData*)leader.World.Client.GetPlayerObject()!.AuxDataTree;
        NextOwnWorld.Set(&ship->PrivateWarpState, state);
        NextOwnWorld.Set(&ship->WarpAvailable, 2);
        NextOwnWorld.Set(&ship->MaxSpeed, 100f);
    }

    private static void TourAnswer(Seat leader, uint id)
    {
        Table.Answer(leader, id);
        leader.World.Radar.SetTarget(leader.World.Client.FindClientObjectByObjectId(id));
    }

    /// <summary>A leader and two others in his formation in sector 3; he knows three navs, they know none, and the gate 83 leads to 4.</summary>
    private static EnbNextPlay Tour(Table t, bool saved)
    {
        var (leader, world) = (t.Leader, t.Leader.World);
        foreach (var seat in t.Seats)
        {
            seat.Box.Play = new(seat.World.Client);
            seat.Box.Options = new(true, FollowLeaderTarget: true, FollowLeaderFire: true, FollowLeaderDock: true, FollowLeaderWormhole: true);
            Enter(seat, 3, 6);
            seat.World.Client.PutMode(0);
            seat.World.AddGate(83, "Gate to Beta", new(120000, 0, 0));
            seat.World.AddGate(84, "Gate to Gamma", new(2000, 0, 0));
        }

        for (uint i = 0; i < 3; i++) TourNav(leader, 31 + i, s_places[i]);
        See(leader);
        foreach (uint id in (uint[])[Ann, Bo]) Put(leader, id);
        t.Publish(() => t.Seats.All(static s => s.Box.Bus!.Peers.All(static p => p.InFormation)));
        world.Client.FrameTime += 1000;
        t.Until(() => leader.Box.Own.Count == 2);
        world.SetPlace("", "");
        world.AddSystem(100, "Far");
        world.AddSector(3, 100, "Alpha");
        world.AddSector(4, 100, "Beta");
        world.AddWay(3, 4);
        world.SetPilot((0, 0));
        TourShip(leader, 0);
        var play = leader.Box.Play!;
        // All of them have the same file.
        if (saved && play.SavedRoutes.Make(3, [31, 32, 33], "Tour") is { } route) foreach (var seat in t.Seats) seat.Box.Play!.SavedRoutes.Book.Add(route);
        play.Autopilot.IsAllowed = true;
        play.Routes.Choose(4);
        play.Routes.Step();
        foreach (var seat in t.Seats) seat.World.TakeSent();
        return play;
    }

    private static bool HasWarped(Table t) => t.Leader.World.Sent.Any(static s => s.StartsWith("9B "));

    private static void StartTour(Table t)
    {
        Assert.True(t.Leader.Box.Play!.Autopilot.Start());
        GoOn(t);
    }

    // First all have their places in the formation, as ever.
    private static void GoOn(Table t)
    {
        for (int i = 0; i < 100 && !HasWarped(t) && t.Leader.Box.Play!.Autopilot.IsOn; i++)
        {
            TourAnswer(t.Leader, 83);
            t.Step(100);
        }
    }

    /// <summary>One who flies along has not the energy for a warp: the leader waits for him with a word, and not for ever. Who leaves the formation is not waited for.</summary>
    [Theory]
    [InlineData("gets it"), InlineData("does not"), InlineData("leaves")]
    public void OneWithoutEnergyIsWaitedFor(string what)
    {
        using var t = new Table();
        var play = Tour(t, false);
        var ann = t.Seats[1];
        void Energy(float part)
        {
            NextAutopilotRouteTests.SetEnergy(ann.World.Client.GetShipObject()!, part);
            t.Step(600);
            t.Until(() => t.Leader.Box.Bus!.Peers.Any(p => p.Avatar == Ann && p.ShortOfEnergy == part < .3f));
        }

        NextAutopilotRouteTests.SetEnergy(t.Leader.World.Client.GetShipObject()!, .1f); // his own is enough as long as the server takes the warp
        Energy(.1f);
        StartTour(t);
        string[] Lines() => [.. t.Leader.World.Client.Lines];
        Assert.False(HasWarped(t));
        Assert.Equal(["19 Autopilot waits: Ann has not enough energy for the warp yet."], Lines());
        if (what == "does not")
        {
            for (int i = 0; i < 60; i++) t.Step(1000);
            Assert.Equal((false, "Out of energy"), (play.Autopilot.IsOn, play.Autopilot.StopReason));
            Assert.Equal("19 Autopilot stopped: Ann does not get enough energy for the warp.", Lines()[^1]);
            Assert.False(HasWarped(t));
            return;
        }

        if (what == "gets it") Energy(.5f);
        else
        {
            Enter(ann, 3, 0);
            t.Publish(() => t.Leader.Box.Bus!.Peers.Any(static p => p.Avatar == Ann && !p.InFormation));
        }

        GoOn(t);
        Assert.True(HasWarped(t));
        Assert.Single(Lines());
    }

    /// <summary>The leader knows the way and takes others along in his formation who know none of its navs: nobody asks what they know. He flies his saved route, or the client's own way, and nobody waits for a nav or says a word of it; the navs they discover on the way change nothing, and none of their clients sends a warp or ends anything.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void WhoFliesAlongNeedsToKnowNoNav(bool saved)
    {
        using var t = new Table();
        var (leader, world) = (t.Leader, t.Leader.World);
        var play = Tour(t, saved);
        void Ship(int state) => TourShip(leader, state);
        void Answer(uint id) => TourAnswer(leader, id);
        StartTour(t);
        string warp = Assert.Single(world.TakeSent(), static s => s.StartsWith("9B "));
        Assert.Equal(saved, warp.EndsWith("1F000000" + "20000000" + "21000000" + "53000000"));
        string[] lines = [.. world.Client.Lines];
        Assert.Equal(saved ? 1 : 0, lines.Length);
        for (int i = 0; i < 30; i++) { t.Step(1); Thread.Sleep(2); } // what goes to the others is there
        foreach (var seat in t.Seats[1..]) Assert.DoesNotContain(seat.World.TakeSent(), static s => s.StartsWith("9B "));

        Ship(2);
        for (uint i = 0; i < 3; i++)
        {
            Answer(31 + i);
            world.Radar.PassWarpPoint(i);
            foreach (var seat in t.Seats[1..]) TourNav(seat, 31 + i, s_places[i]);
            TourNav(leader, 200 + i, new(i * 1000, 50000, 0));
            for (int k = 0; k < 20; k++) t.Step(300);
            Assert.True(play.Autopilot.IsOn && !((IEnbNextCrew)leader.Box).Waits);
            Assert.All(t.Seats, static s => Assert.DoesNotContain(s.World.TakeSent(), static p => p.StartsWith("9B ") || p.StartsWith("BC ")));
        }

        Assert.Equal(lines, world.Client.Lines);
        Assert.All(t.Seats[1..], static s => Assert.Empty(s.World.Client.Lines));
        Assert.All(t.Seats[1..], static s => Assert.False(s.Box.Play!.Autopilot.IsOn));
    }

    /// <summary>At the gate of the route the others go first, each by its own button, and the autopilot last. They come out before him, and behind the gate the formation is made once more.</summary>
    [Fact]
    public void ThroughTheGateTogether()
    {
        using var t = new Table();
        var (leader, world) = (t.Leader, t.Leader.World);
        var play = Tour(t, false);
        foreach (var seat in t.Seats) seat.Box.Options = new(true);
        t.Publish(() => leader.Box.Bus!.Peers.All(static p => !p.FollowDock));
        // As the real button: the player's and the autopilot's press is asked about first.
        var pressed = world.Client.Pressed!;
        world.Client.Pressed = verb =>
        {
            if (world.Client.PlayersDeeds?.Holds(83, verb) != true) pressed(verb);
        };
        StartTour(t);
        foreach (var seat in t.Seats) seat.World.Client.VerbsNow = [EnbVerbs.Gate];
        TourShip(leader, 2);
        t.Step(1);
        TourShip(leader, 0); // the warp is over, and he is at the gate
        for (int i = 0; i < 400 && t.Pressed.Count < 3; i++)
        {
            TourAnswer(leader, 83);
            t.Step(50);
            Thread.Sleep(5);
            foreach (var seat in t.Seats[1..])
            {
                if (seat.World.Client.Targeting12A4!.IsPending10) Table.Answer(seat, 83);
                if (t.Pressed.Any(p => p.StartsWith(seat.Box.Pilot.Name, StringComparison.Ordinal))) Lock(seat);
            }
        }

        string press = " " + EnbVerbs.Gate.ToString("X");
        Assert.Equal(["Ann" + press, "Bo" + press], t.Pressed.Take(2).Order());
        Assert.Equal("Jenna" + press, Assert.Single(t.Pressed.Skip(2)));
        Assert.True(play.Autopilot.IsOn && play.Autopilot.IsLeaving);
        foreach (var seat in t.Seats[1..]) Enter(seat, 4, 0);
        t.Publish(() => leader.Box.Bus!.Peers.All(static p => p.Context?.Sector == 4));
        for (int i = 0; i < 10; i++) t.Step(200);
        Assert.True(play.Autopilot.IsOn);
        world.TakeSent();
        Enter(leader, 4, 0);
        See(leader);
        for (int i = 0; i < 20; i++) t.Step(200);
        Assert.Equal("Destination reached", play.Autopilot.StopReason);
        Assert.Equal([Ask(Me, 6)], world.TakeSent());
        Assert.Equal(3, t.Pressed.Count);
    }

    private static void Lock(Seat seat) => NextOwnWorld.Set(&((EnbShipAuxData*)seat.World.Client.GetPlayerObject()!.AuxDataTree)->LockSpeed, (byte)1);

    /// <summary>From a planet too, by the leader himself or by one of his own: that one opens it, all expect it, and the leader waits behind it.</summary>
    [Theory]
    [InlineData(""), InlineData("Ann")]
    public void FromAPlanetToo(string caster)
    {
        using var t = Fly(caster, 6, mode: 1);
        t.Until(() => t.Seats.All(static s => s.Box.Play!.Wormholes.Expects));
        foreach (var seat in t.Seats)
        {
            bool opens = caster.Length == 0 ? seat == t.Leader : seat.Box.Pilot.Name == caster;
            string packet = AbilityPacket(seat.World);
            Assert.Equal(opens ? [packet] : [], seat.World.TakeSent());
        }

        t.Leader.World.Client.PutMode(0);
        Enter(t.Leader, 4, 0);
        t.Step(1);
        Assert.True(t.Leader.Box.Play!.Autopilot.IsOn && ((IEnbNextCrew)t.Leader.Box).Waits);
    }

    [Fact]
    public void TenSecondsWhenAllAreThere()
    {
        using var t = Fly("");
        t.Until(() => t.Seats.All(static s => s.Box.Play!.Wormholes.Expects));
        Enter(t.Leader, 4, 0);
        See(t.Leader);
        t.Leader.World.TakeSent();
        for (int i = 0; i < 200; i++) t.Step(1000);
        Assert.True(t.Leader.Box.Play!.Autopilot.IsOn);         // the others are on the way
        Assert.Empty(t.Leader.World.TakeSent());
        foreach (var seat in t.Seats[1..]) Enter(seat, 4, 0);
        t.Publish(() => t.Leader.Box.Bus!.Peers.All(static p => p.Context?.Sector == 4));
        for (int i = 0; i < 95; i++) t.Step(100);
        Assert.True(t.Leader.Box.Play.Autopilot.IsOn);
        for (int i = 0; i < 10; i++) t.Step(100);
        Assert.Equal((false, "The group did not form up"), (t.Leader.Box.Play.Autopilot.IsOn, t.Leader.Box.Play.Autopilot.StopReason));
        Assert.False(((IEnbNextCrew)t.Leader.Box).Waits);
        Assert.Single(t.Leader.World.TakeSent());
    }

    /// <summary>The client of the one who can open it is not to be reached: gone, too busy to answer in two seconds, or it ends while the request waits for its turn. The autopilot stops, as the earlier client's (OpenRouteWormholeAsync), and nobody waits for anything.</summary>
    [Theory]
    [InlineData("gone"), InlineData("busy"), InlineData("ends")]
    public void WhoCannotBeAskedDoesNotOpenIt(string how)
    {
        using var t = Fly("Ann");
        var (leader, ann) = (t.Leader, t.Seats[1]);
        var id = ann.Box.Instance;
        void End()
        {
            ann.Box.Bus!.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
            ann.Box.Bus = null;
        }
        if (how == "ends") leader.Box.Play!.Step(); // the request waits
        End();
        if (how == "ends") Assert.True(SpinWait.SpinUntil(() => leader.Box.Bus!.Peers.Length == 1, TimeSpan.FromSeconds(60))); // it is not among the others any more when the turn comes
        using var pipe = how != "busy" ? null : InItsPlace("EnbNext-multibox-" + id.ToString("N"));
        using var somebody = how != "busy" ? null : new System.IO.Pipes.NamedPipeClientStream(".", "EnbNext-multibox-" + id.ToString("N"), System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.CurrentUserOnly);
        if (pipe is not null) Take(pipe, somebody!);
        var pilot = leader.Box.Play!.Autopilot;
        t.Until(() => !pilot.IsOn);
        Assert.Equal("Command refused", pilot.StopReason);
        Assert.False(leader.Box.Play.Wormholes.Expects || ((IEnbNextCrew)leader.Box).Waits);
        for (int i = 0; i < 20; i++) t.Step(1000);
        Assert.False(leader.Box.Play.Wormholes.Expects || ((IEnbNextCrew)leader.Box).Waits || pilot.IsOn);
        Assert.Empty(leader.World.TakeSent());
    }

    // Whoever has it then, this one or the leader's own last question: nobody reads what comes.
    private static void Take(System.IO.Pipes.NamedPipeServerStream pipe, System.IO.Pipes.NamedPipeClientStream somebody)
    {
        var taken = pipe.WaitForConnectionAsync();
        using var enough = new CancellationTokenSource();
        var asks = somebody.ConnectAsync(enough.Token);
        Assert.True(taken.Wait(TimeSpan.FromSeconds(60)), "nobody took the pipe");
        enough.Cancel();
        try { asks.Wait(); }
        catch (AggregateException) { }
    }

    // The name is free when the last one who talked to the pipe before has let go of it too.
    private static System.IO.Pipes.NamedPipeServerStream InItsPlace(string name)
    {
        System.IO.Pipes.NamedPipeServerStream? pipe = null;
        bool Make()
        {
            try { pipe = new(name, System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly); }
            catch (Exception fault) when (fault is UnauthorizedAccessException or IOException) { }
            return pipe is not null;
        }

        Assert.True(SpinWait.SpinUntil(Make, TimeSpan.FromSeconds(60)), "the name of the pipe is still taken");
        return pipe!;
    }

    /// <summary>On this side of the wormhole nobody waits: when it does not open the autopilot stops after its minute.</summary>
    [Fact]
    public void AWormholeThatDoesNotOpenEndsItHereToo()
    {
        using var t = Fly("");
        t.Until(() => t.Seats.All(static s => s.Box.Play!.Wormholes.Expects));
        Assert.False(((IEnbNextCrew)t.Leader.Box).Waits);
        t.Step(EnbNextAutopilot.WormholeTime);
        t.Step(1);
        Assert.Equal((false, "The wormhole did not open"), (t.Leader.Box.Play!.Autopilot.IsOn, t.Leader.Box.Play.Autopilot.StopReason));
    }

    [Fact]
    public void WhoDoesNotFollowIsLeftAloneAndTheWaitEndsWithTheFlight()
    {
        // Nobody follows: the leader opens his own and goes, without waiting.
        using (var t = Fly("", 6, false))
        {
            t.Step(1);
            Assert.Equal([AbilityPacket(t.Leader.World)], t.Leader.World.TakeSent());
            Enter(t.Leader, 4, 6);
            t.Step(1);
            Assert.False(((IEnbNextCrew)t.Leader.Box).Waits);
            for (int i = 0; i < 20; i++) { t.Step(16); Thread.Sleep(5); }
            Assert.All(t.Seats[1..], static s => Assert.False(s.Box.Play!.Wormholes.Expects));
        }
        // The player stops the autopilot: nothing is asked for any more.
        using (var t = Fly(""))
        {
            t.Until(() => t.Seats.All(static s => s.Box.Play!.Wormholes.Expects));
            foreach (var seat in t.Seats) Enter(seat, 4, 0);
            t.Leader.Box.Play!.Autopilot.Stop();
            t.Leader.World.TakeSent();
            t.Publish(() => t.Leader.Box.Bus!.Peers.All(static p => p.Context?.Sector == 4));
            for (int i = 0; i < 5; i++) t.Step(5000);
            Assert.False(((IEnbNextCrew)t.Leader.Box).Waits);
            Assert.Empty(t.Leader.World.TakeSent());
        }
    }

    /// <summary>The leader is in space first: his formation waits for the last one in the station, and one who comes later is offered it again.</summary>
    [Fact]
    public void TheFormationAfterTheLaunch()
    {
        using var t = new Table();
        uint[] ids = [Me, Ann, Bo];
        void Dock(Seat seat, int station, int formation)
        {
            seat.Station(station);
            seat.Group(seat == t.Leader, formation, [.. ids.Where(id => id != seat.World.Client.PlayerObjectId)]);
        }
        bool InSpace(uint who, bool space) => t.Leader.Box.Bus!.Peers.Any(p => p.Avatar == who && (space ? p.Context : p.StationContext) is not null);
        foreach (var seat in t.Seats)
        {
            seat.Box.Play = new(seat.World.Client);
            seat.Box.Options = new(true) { AutoFormation = 2 };
            Dock(seat, 5, 0);
        }
        t.Publish(() => InSpace(Ann, false) && InSpace(Bo, false));
        t.Step(1000);
        Dock(t.Leader, 0, 0);
        Dock(t.Seats[2], 0, 0);
        t.Publish(() => InSpace(Bo, true));
        t.Leader.World.TakeSent();
        for (int i = 0; i < 10; i++) t.Step(1000);
        Assert.Empty(t.Leader.World.TakeSent());
        Dock(t.Seats[1], 0, 0);
        t.Publish(() => InSpace(Ann, true));
        t.Step(1000);
        t.Step(1);
        Assert.Equal([Ask(Me, 4)], t.Leader.World.TakeSent());
        t.Leader.Group(true, 4, Ann, Bo);
        for (int i = 0; i < 10; i++) t.Step(1000);
        Assert.Empty(t.Leader.World.TakeSent());

        Dock(t.Seats[1], 5, 0);
        t.Publish(() => InSpace(Ann, false));
        t.Step(1000);
        t.Seats[1].World.Client.IsLoading = true;       // she leaves the station, and is not there yet
        t.Publish(() => t.Leader.Box.Bus!.Peers.Any(static p => p.Avatar == Ann && p.Context is null && p.StationContext is null));
        for (int i = 0; i < 3; i++) t.Step(1000);
        Assert.Empty(t.Leader.World.TakeSent());
        t.Seats[1].World.Client.IsLoading = false;
        Dock(t.Seats[1], 0, 0);
        t.Publish(() => InSpace(Ann, true));
        t.Step(1000);
        t.Step(1);
        Assert.Equal([Ask(Me, 9)], t.Leader.World.TakeSent());
        t.Step(1000);
        Assert.Empty(t.Leader.World.TakeSent());
        t.Leader.Group(true, 0, Ann, Bo);
        t.Step(1);
        Assert.Equal([Ask(Me, 4)], t.Leader.World.TakeSent());

        // Switched off, nothing of it is left.
        t.Leader.Box.Options = new(false) { AutoFormation = 2 };
        t.Step(1);
        Assert.Equal((0, false), (t.Leader.Box.Play!.Formation.AfterLaunch, t.Leader.Box.Play.Formation.MembersAreDocked));
    }

    /// <summary>Ann says she flies in the formation; in the leader's client her ship does not keep a place under his.</summary>
    [Fact]
    public void OneOfHisOwnThatIsLeftOutIsMended()
    {
        using var t = new Table();
        foreach (var seat in t.Seats) seat.Box.Play = new(seat.World.Client);
        var world = t.Leader.World;
        var ann = world.AddObject(Ann, 1, new Vector3(100f, 0f, 0f));
        t.Leader.World.Client.FrameTime += 1000;
        t.Until(() => t.Leader.Box.Own.Count == 2);
        world.TakeSent();
        // As long as she does not say that she flies in it, she may fly where she likes.
        t.Seats[1].Group(false, 0, Me, Bo);
        t.Publish(() => t.Leader.Box.Bus!.Peers.Any(static p => p.Avatar == Ann && !p.InFormation));
        t.Step(1000);
        t.Step(1);
        for (int i = 0; i < 100; i++) t.Step(100);
        Assert.Empty(world.TakeSent());
        t.Seats[1].Group(false, 6, Me, Bo);
        t.Publish(() => t.Leader.Box.Bus!.Peers.All(static p => p.InFormation));
        t.Step(1000);
        for (int i = 0; i < 70; i++) t.Step(100);
        Assert.Equal([Ask(Me, 4)], world.TakeSent());
        t.Leader.Group(true, 4, Ann, Bo);
        t.Step(100);
        Assert.Equal([Ask(Me, 6)], world.TakeSent());
        t.Leader.Group(true, 6, Ann, Bo);
        void Tell(uint leader)
        {
            var packet = new EnbPacketTestFrame().Int((int)Ann, (int)leader).Float(1, 2, 3).Make(0x41);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            EnbPacket.Delete(packet);
            Assert.Equal(leader, EnbNextFormation.LeaderOf(ann));
        }
        Tell(Me);
        for (int i = 0; i < 400; i++) t.Step(100);
        Assert.Empty(world.TakeSent());
        Assert.False(t.Leader.Box.Play!.Formation.IsMending);

        // Under somebody else's ship she is not in his formation either.
        world.AddObject(40, 1, new Vector3(500f, 0f, 0f));
        Tell(40);
        for (int i = 0; i < 70; i++) t.Step(100);
        Assert.Equal([Ask(Me, 4)], world.TakeSent());
        t.Leader.Group(true, 4, Ann, Bo);
        t.Step(100);
        Assert.Equal([Ask(Me, 6)], world.TakeSent());
        t.Leader.Group(true, 6, Ann, Bo);
        Tell(Me);
        t.Step(100);
        world.TakeSent();

        // Another player of the group who is left out is not this client's to mend: only his own say that they fly in it.
        world.AddObject(Bo, 1, new Vector3(100f, 0f, 0f));
        t.Leader.Box.Options = new(false);
        for (int i = 0; i < 100; i++) t.Step(100);
        Assert.Empty(world.TakeSent());
        t.Leader.Box.Play = null;
    }
}
