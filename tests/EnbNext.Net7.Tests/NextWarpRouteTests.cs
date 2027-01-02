using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The way of the warp that the player puts together on the map of the sector, with Ctrl held: what each click does, what the map shows, what the button of the warp sends, and what is left of it after a stop.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe partial class NextWarpRouteTests
{
    private const uint Alpha = 24, Beta = 25, Station = 21, Gate = 22, Glenn = 26;

    private sealed class Keys : EnbKeyboardHandler
    {
        public bool Control;
        public override bool Query(int key, int withModifiers) => key == 0x11 && Control;
    }

    private sealed class Table(Pair pair, Keys keys)
    {
        public readonly Pair Pair = pair;
        public EnbSClient Client => Pair.World.Client;
        public EnbRadarSystem Radar => Pair.World.Radar;
        public EnbNextWarpRoute Way => Pair.Play.WarpRoute;
        public uint[] Points => [.. Way.Points];
        public uint[] Sends => [.. Radar.Warp40.List.Ids.Entries];

        public void Frame()
        {
            Pair.Play.Step();
            Pair.Pass();
        }

        public void Click(uint id, bool control)
        {
            Pair.Point(Pair.PlaceOf(id));
            keys.Control = control;
            Pair.Press();
            keys.Control = false;
            Frame();
        }

        public bool Control { set => keys.Control = value; }

        /// <summary>The right button with Ctrl.</summary>
        public void Avoid(uint id)
        {
            Pair.Point(Pair.PlaceOf(id));
            keys.Control = true;
            Pair.Press(right: true);
            keys.Control = false;
            Frame();
        }

        public void Plan(params uint[] ids)
        {
            Way.Clear();
            foreach (uint id in ids) Click(id, true);
            Assert.Equal(ids, Points);
        }

        /// <summary>The server has named that target.</summary>
        public void Target(uint id)
        {
            Client.Targeting12A4 = new(Client);
            Pair.Target(id);
        }

        /// <summary>The warp of the player's ship: 1 it charges, 2 it flies, 3 it ends, 0 nothing.</summary>
        public void State(int state)
        {
            NextOwnWorld.Set(&((EnbShipAuxData*)Client.GetShipObject()!.AuxDataTree)->PrivateWarpState, state);
            Frame();
        }

        public bool Press()
        {
            bool ready = Radar.PrepareWarp(true);
            if (ready) ((IEnbInterfaceClient)Client).SendWarp();
            return ready;
        }

        public string[] Numbers => [.. Pair.Pip.OwnDrawing!.Texts.Select(static t => Rig.TextOf(t).TrimEnd()).Order(StringComparer.Ordinal)];
        public int Lines => Pair.Pip.OwnRouteLine is { From04: not null } line ? line.Lines0C.Count : 0;
        public bool HasButton => Pair.Map.Hits.Any(static h => h.Part == EnbOwnSectorMap.ClearWarp);
    }

    private static void With(Action<Table> body)
    {
        using var around = new NextModernMapTests();
        var keys = new Keys();
        EnbInputHandlers.Keyboard = keys;
        Rig.With(rig =>
        {
            using var pair = new Pair(rig, 1, NextModernMapTests.Sector);
            EnbInputHandlers.Keyboard = keys;
            if (pair.World.Client.GetShipObject() is null) pair.World.Client.ShipObjectId = pair.World.Client.PlayerObjectId;
            typeof(EnbSClient).GetProperty(nameof(EnbSClient.Mode))!.SetValue(pair.World.Client, 0); // in space; SetMode wants a whole renderer
            pair.Open();
            body(new(pair, keys));
        });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachClickWithCtrlIsAPointMore() => With(t =>
    {
        Assert.Equal((0, 0, false), (t.Way.Count, t.Lines, t.HasButton));
        t.Click(Alpha, true);
        t.Click(Beta, true);
        Assert.Equal([Alpha, Beta], t.Points);
        Assert.Equal((2, true), (t.Lines, t.HasButton));
        Assert.Equal(["1", "2"], t.Numbers);
        Assert.True(t.Client.Targeting12A4!.IsPending10); // the end of it is asked for as the target

        // There and back: one has two numbers.
        t.Click(Alpha, true);
        Assert.Equal([Alpha, Beta, Alpha], t.Points);
        Assert.Equal(["1, 3", "2"], t.Numbers);
        t.Click(Alpha, true); // the last one again: it goes
        Assert.Equal([Alpha, Beta], t.Points);

        // A ship can only be the end.
        t.Click(Glenn, true);
        Assert.Equal([Alpha, Beta, Glenn], t.Points);
        t.Click(Station, true);
        Assert.Equal([Alpha, Beta, Glenn], t.Points);
        t.Click(Glenn, true);
        t.Click(Station, true);
        Assert.Equal([Alpha, Beta, Station], t.Points);

        // A click without Ctrl ends it, and is the map's own.
        t.Client.Targeting12A4 = new(t.Client);
        t.Click(Gate, false);
        Assert.Equal((0, 0, false), (t.Way.Count, t.Lines, t.HasButton));
        Assert.Empty(t.Numbers);
        Assert.True(t.Client.Targeting12A4.IsPending10);

        t.Plan(Beta, Alpha);
        t.Pair.Click(EnbOwnSectorMap.ClearWarp);
        t.Frame();
        Assert.Equal((0, 0, false), (t.Way.Count, t.Lines, t.HasButton));

        // Another sector.
        t.Plan(Beta, Alpha);
        t.Client.IsLoading = true;
        t.Pair.Play.Step();
        t.Client.IsLoading = false;
        Assert.Equal(0, t.Way.Count);
        EnbNext.RetailRender.Tests.EnbAllocations.None(50, () => t.Pair.Play.Step());
    });

    /// <summary>The client never finds its target under the mouse; for the route it can be clicked like any other, so the last point, which is the target as soon as the server has answered, can go again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTargetCanBeClickedToo() => With(t =>
    {
        t.Plan(Alpha, Beta);
        t.Target(Beta);
        t.Click(Beta, true);
        Assert.Equal([Alpha], t.Points);
        t.Target(Gate);
        t.Click(Gate, true);
        t.Click(Beta, true); // another thing than the target is found as before
        Assert.Equal([Alpha, Gate, Beta], t.Points);
        t.Target(Beta);
        t.Pair.Point(t.Pair.In(.02, .02)); // nothing is there
        t.Pair.Press();
        t.Frame();
        Assert.Equal([Alpha, Gate, Beta], t.Points);
        t.Click(Beta, false);
        Assert.Empty(t.Points);
    });

    /// <summary>What is saved of it is the whole of it: where the player was when he began, and what he has flown already, also when he has arrived.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWholeOfItIsKept() => With(t =>
    {
        var ship = t.Client.GetShipObject()!;
        void Fly(float x, float y) => NextOwnWorld.Place(ship, new System.Numerics.Vector3(x, y, 0));
        var gate = t.Client.FindClientObjectByObjectId(Gate)!.GetPosition();
        Fly(gate.X, gate.Y);
        t.Frame();
        t.Plan(Beta, Alpha, Station);
        Assert.Equal(Gate, t.Way.Start?.Id);
        Assert.Equal([Beta, Alpha, Station], t.Way.Whole);
        t.Target(Station);
        Assert.True(t.Press());
        t.State(2);
        t.Radar.PassWarpPoint(1);
        Fly(0, 0);
        t.Frame();
        Assert.Equal([Alpha, Station], t.Points);
        Assert.Equal([Beta, Alpha, Station], t.Way.Whole);
        t.Radar.PassWarpPoint(2);
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        Assert.Equal(0, t.Way.Count);
        Assert.Equal([Beta, Alpha, Station], t.Way.Whole);
        Assert.Equal(Gate, t.Way.Start?.Id);

        // Another one begins anew; what is cleared is gone.
        t.Plan(Alpha, Beta);
        Assert.Equal([Alpha, Beta], t.Way.Whole);
        t.Way.Clear();
        Assert.Empty(t.Way.Whole);

        // Planned out in the sector, and flown from a gate.
        Fly(1000000, 1000000);
        t.Frame();
        t.Plan(Beta, Alpha);
        Assert.Null(t.Way.Start);
        Fly(gate.X, gate.Y);
        t.Target(Alpha);
        Assert.True(t.Press());
        Assert.Equal(Gate, t.Way.Start?.Id);
    });

    /// <summary>A flown route can still be saved after a click on something else of the map, until another is begun or the sector is left. Of one that ends on the way the flown part stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickDoesNotForgetWhatWasFlown() => With(t =>
    {
        void Fly(params uint[] ids)
        {
            t.Plan(ids);
            t.Target(ids[^1]);
            Assert.True(t.Press());
            t.State(2);
        }

        void End()
        {
            t.Radar.PassWarpPoint(uint.MaxValue);
            t.State(0);
        }

        Fly(Alpha, Beta);
        t.Radar.PassWarpPoint(1);
        End();
        Assert.Empty(t.Points);
        t.Click(Gate, false);
        Assert.Equal([Alpha, Beta], t.Way.Whole);

        // Stopped on the last leg: the last point goes again, and another end comes.
        Fly(Alpha, Beta);
        t.Radar.PassWarpPoint(1);
        Assert.True(t.Press());
        End();
        Assert.Equal([Beta], t.Points);
        t.Click(Beta, true);
        t.Click(Station, true);
        Assert.Equal([Alpha, Station], t.Way.Whole);
        t.Click(Gate, false);
        Assert.Empty(t.Points);
        Assert.Equal([Alpha], t.Way.Whole);

        t.Plan(Beta);
        Assert.Equal([Beta], t.Way.Whole);
        t.Click(Gate, false);
        Assert.Empty(t.Way.Whole);

        Fly(Alpha);
        End();
        Assert.Equal([Alpha], t.Way.Whole);
        t.Client.IsLoading = true;
        t.Frame();
        Assert.Empty(t.Way.Whole);
    });

    /// <summary>A route that ends on the target leaves the client's own way to it, which was not shown while the route was there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWayToTheTargetIsShownWhenTheRouteEnds() => With(t =>
    {
        uint[] Shown() => [.. t.Radar.Shown3C.List.Ids.Entries];
        foreach (string end in new[] { "the button", "a click", "the last one back" })
        {
            t.Target(0);
            t.Plan(end == "the last one back" ? [Beta] : [Alpha, Beta]);
            t.Target(Beta);
            Assert.Empty(Shown());
            if (end == "the button") t.Pair.Click(EnbOwnSectorMap.ClearWarp);
            else t.Click(Beta, end != "a click");
            Assert.Equal((end, 0), (end, t.Way.Count));
            Assert.Equal((end, Beta), (end, Shown().LastOrDefault()));
        }
    });

    /// <summary>The mouse was on the last target when the server named another one: until the next frame nobody knows whether it is on that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherTargetIsNotUnderTheMouseYet() => With(t =>
    {
        t.Target(Beta);
        t.Pair.Point(t.Pair.PlaceOf(Beta));
        t.Frame();
        Assert.Equal(Beta, t.Radar.FindOnMap()?.ObjectId);
        t.Target(Alpha);
        Assert.NotEqual(Alpha, t.Radar.FindOnMap()?.ObjectId ?? 0);
        t.Frame();
        Assert.Equal(Beta, t.Radar.FindOnMap()?.ObjectId);
    });

    /// <summary>The map of the original interface: the same clicks, on the target too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOriginalMapTakesTheClicksToo()
    {
        var saved = EnbInputHandlers.Keyboard;
        var keys = new Keys();
        try
        {
            Rig.With(rig =>
            {
                using var world = new EnbStarMapInterfaceTests.World(rig, EnbStarMapPipTests.Options(), open: false);
                EnbInputHandlers.Keyboard = keys;
                var client = world.Client;
                client.IsLoading = false;
                client.MainView1354!.OrbitalSector = 1;
                typeof(EnbSClient).GetProperty(nameof(EnbSClient.Mode))!.SetValue(client, 0);
                world.Add(3, 60000f, 40000f);
                world.Add(4, 20000f, 10000f);
                world.Add(5, -20000f, -10000f);
                var play = new EnbNextPlay(client);
                world.Window.Open();
                for (int i = 0; i < 3; i++) world.Pass();
                var pip = world.Window.StarMapA0;
                var gadget = (EnbStarMapGadget)pip.Gadget38!;
                gadget.Inside49 = true;
                void Click(uint id, bool control)
                {
                    var at = EnbStarMapObjectPresentation.FindOrCreate(client.FindClientObjectByObjectId(id)!, false)!;
                    gadget.Mouse38 = new(at.MapPositionX, at.MapPositionY);
                    world.Pass();
                    gadget.Press(true);
                    keys.Control = control;
                    gadget.LetGo(true);
                    keys.Control = false;
                    world.Pass();
                    rig.Said.Clear(); // the tests have no cursor
                }

                void Target(uint id)
                {
                    client.Targeting12A4 = new(client);
                    world.Radar.SetTarget(client.FindClientObjectByObjectId(id));
                }

                Target(4);
                Click(4, true);
                Click(5, true);
                Assert.Equal([4u, 5u], play.WarpRoute.Points);
                Target(5);
                Click(5, true);
                Assert.Equal([4u], play.WarpRoute.Points);
                Click(4, false);
                Assert.Empty(play.WarpRoute.Points);
                client.Targeting12A4 = null;
                play.Leave();
            });
        }
        finally
        {
            EnbInputHandlers.Keyboard = saved;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonSendsItAsItWasClicked() => With(t =>
    {
        t.Plan(Gate, Beta, Alpha, Beta);
        t.Target(Beta);
        Assert.Empty(t.Radar.Shown3C.List.Ids.Entries.ToArray()); // the client's own way to the target is not shown beside it
        Assert.True(t.Radar.PrepareWarp());
        Assert.NotEqual([Gate, Beta, Alpha, Beta], t.Sends); // not by the button: the client's own
        Assert.True(t.Radar.PrepareWarp(true));
        Assert.True(t.Radar.PrepareWarp());
        ((IEnbInterfaceClient)t.Client).SendWarp();
        Assert.False(t.Way.IsFlying); // what was sent is not his
        Assert.True(t.Radar.PrepareWarp(true));
        Assert.Equal([Gate, Beta, Alpha, Beta], t.Sends);

        // What fights with him does not end it; another point as the target does.
        t.Target(Glenn);
        Assert.True(t.Radar.PrepareWarp(true));
        Assert.Equal([Gate, Beta, Alpha, Beta], t.Sends);
        t.Target(Station);
        Assert.True(t.Radar.PrepareWarp(true));
        Assert.Equal(0, t.Way.Count);
        Assert.Equal(Station, t.Sends[^1]);

        // One that is gone is left out, and its neighbours are not flown to twice.
        t.Plan(Alpha, Beta, Alpha, Gate);
        t.Target(Gate);
        t.Client.RemoveGameObject(Beta)?.Destroy();
        Assert.True(t.Radar.PrepareWarp(true));
        Assert.Equal([Alpha, Gate], t.Sends);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AfterAStopTheRestIsFlown() => With(t =>
    {
        List<string> log = [];
        t.Way.Log = log.Add;
        t.Plan(Gate, Beta, Alpha, Station);
        t.Target(Station);
        Assert.True(t.Press());
        t.State(1);
        t.State(2);
        Assert.True(t.Way.IsFlying);
        t.Target(Gate); // the server names the one the ship heads for
        t.Radar.PassWarpPoint(1);
        t.Frame();
        Assert.Equal([Beta, Alpha, Station], t.Points);
        Assert.Equal(["1", "2", "3"], t.Numbers);
        t.Click(Gate, true); // not while it flies
        Assert.Equal([Beta, Alpha, Station], t.Points);

        // The player stops it: the rest stays, and is what the next press sends.
        t.Target(Beta);
        Assert.True(t.Press());
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(3);
        t.State(0);
        Assert.Equal((false, 3), (t.Way.IsFlying, t.Way.Count));
        Assert.Empty(t.Radar.Shown3C.List.Ids.Entries.ToArray()); // the client's own line of the rest would stay when the player clears the route
        Assert.True(t.Press());
        Assert.Equal([Beta, Alpha, Station], t.Sends);
        t.State(2);
        t.Radar.PassWarpPoint(2);
        Assert.Equal([Station], t.Points);

        // Stopped while it heads for the last one: it is not there yet.
        Assert.True(t.Press());
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        Assert.Equal([Station], t.Points);
        t.Target(Station);
        Assert.True(t.Press());
        t.State(2);
        t.Radar.PassWarpPoint(uint.MaxValue);
        Assert.Equal(0, t.Way.Count); // the end of it
        Assert.Equal(["Warp route: 4 points sent", "Warp route: place 1 of 4", "Warp route: place -1 of 4", "Warp route: 3 points sent", "Warp route: place 2 of 3", "Warp route: place -1 of 3", "Warp route: 1 points sent", "Warp route: place -1 of 1"], log);

        // It falls out of the warp and nobody says so, and a warp that never begins.
        t.Plan(Gate, Beta);
        t.Target(Beta);
        foreach (bool flies in new[] { true, false })
        {
            Assert.True(t.Press());
            if (flies) t.State(2);
            t.State(0);
            Assert.True(t.Way.IsFlying);
            t.Client.FrameTime += (flies ? EnbNextWarpRoute.EndTime : EnbNextWarpRoute.StartTime) + 2;
            t.Frame();
            Assert.Equal((false, 2), (t.Way.IsFlying, t.Way.Count));
        }
    });
}
