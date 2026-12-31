using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The autopilot on the ported client against the earlier client's (EnbSectorAutopilot): the same made-up flight gives the same orders in the same frames, and the same reasons to stop.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextAutopilotTests
{
    private const uint Alpha = 1, Beta = 2, Gamma = 3, Delta = 4;

    /// <summary>The ported pilot over a ported client, and the earlier client's beside it, which hears of the same and is told the same way by the same planner.</summary>
    private sealed class Flight : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbNextRoutes Routes;
        public readonly EnbNextAutopilot Pilot;
        public readonly List<string> Orders = [];
        public bool Waits, Opens = true;
        public int State, Available = 2;
        public bool Out, Locked;
        public float Speed = 100f;

        public Flight()
        {
            Routes = new(World.Client);
            Pilot = new(World.Client, Routes) { IsAllowed = true, Waits = () => Waits };
            World.Client.OwnPilot = Pilot;
            World.Client.Pressed = verb => Orders.Add($"verb {verb:X}");
            SetOpener(true);
            World.SetPlace("", "");
            World.AddSystem(100, "Far");
            World.AddSector(Alpha, 100, "Alpha");
            World.AddSector(Beta, 100, "Beta");
            World.AddSector(Gamma, 100, "Gamma");
            World.AddSector(Delta, 100, "Delta");
            World.AddWay(Alpha, Beta);
            World.AddWay(Beta, Gamma);
            World.AddWay(Gamma, Delta);
            World.AddWay(Delta, Alpha);
            World.SetPilot((0, 0));
            Enter(Alpha);
            Tell();
        }

        public void Dispose() => World.Dispose();

        public void SetOpener(bool has)
        {
            Pilot.OpenWormhole = !has ? null : hole => { Orders.Add("open " + hole.AbilityId + hole.Caster); return Opens; };
        }

        /// <summary>The ship is in that sector, with the gate that leads on.</summary>
        public void Enter(uint sector, bool gate = true)
        {
            World.Remove(80 + World.Sector);
            World.SetSector((int)sector);
            if (gate) AddGate();
            Target(0);
            SetVerbs();
        }

        public void AddGate() => World.AddGate(80 + World.Sector, "Gate to " + World.Sector switch { Alpha => "Beta", Beta => "Gamma", Gamma => "Delta", _ => "Alpha" }, new Vector3(1000f, 0f, 0f));

        /// <summary>The server has named that target.</summary>
        public void Target(uint id)
        {
            World.Shown.ShownTarget = id == 0 ? null : World.Client.FindClientObjectByObjectId(id);
            World.Radar.SetTarget(World.Shown.ShownTarget);
            World.Client.Targeting12A4!.IsPending10 = false;
        }

        public void SetVerbs(params uint[] verbs)
        {
            World.Client.VerbsNow = verbs;
        }

        /// <summary>What the server tells of the ship.</summary>
        public void Tell()
        {
            var ship = (EnbShipAuxData*)World.Client.GetPlayerObject()!.AuxDataTree;
            NextOwnWorld.Set(&ship->PrivateWarpState, State);
            NextOwnWorld.Set(&ship->WarpAvailable, Available);
            NextOwnWorld.Set(&ship->IsIncapacitated, Out ? (byte)1 : (byte)0);
            NextOwnWorld.Set(&ship->LockSpeed, Locked ? (byte)1 : (byte)0);
            NextOwnWorld.Set(&ship->MaxSpeed, Speed);
        }

        public bool Start()
        {
            Routes.Step();
            NextFixed.Is(Pilot.CanStart);
            bool started = Pilot.Start();
            NextFixed.Is(Pilot.IsAllowed, Routes.Destination, Routes.Gate, started);
            return started;
        }

        /// <summary>A frame for both; both are the same behind it.</summary>
        public void Frame(uint milliseconds = 16)
        {
            World.Client.FrameTime += milliseconds;
            Routes.Step();
            World.Sent.Clear();
            Pilot.Step();
            foreach (string sent in World.TakeSent())
                Orders.Add(sent.StartsWith("9B ") ? "warp" : sent.StartsWith("17 ") ? "target " + BitConverter.ToUInt32(Convert.FromHexString(sent[11..19])) : sent);
            Compare();
        }

        public void Compare()
        {
            NextFixed.Is(string.Join(", ", Orders));
            NextFixed.Is((Pilot.IsOn, Pilot.StopReason));
        }

        public void Say(int kind, string text)
        {
            fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) ((IEnbOwnPilot)Pilot).ServerSaid(kind, EnbGadget.TextOf(bytes));
            Compare();
        }
    }

    [Fact]
    public void AFlightOverTwoGates()
    {
        using var f = new Flight();
        Assert.False(f.Start());        // no destination
        f.Routes.Choose(Gamma);
        Assert.True(f.Start());
        Assert.False(f.Start());        // it flies
        f.Frame();
        f.Frame();
        Assert.Equal(["target 81"], f.Orders);
        f.Target(81);
        f.Frame();
        Assert.Equal(["target 81", "warp"], f.Orders);
        foreach (int state in new[] { 1, 2 })
        {
            f.State = state;
            f.Tell();
            f.Frame();
        }
        f.Target(0);                    // a point of the way
        f.Frame();
        f.State = 3;
        f.Tell();
        f.Frame();                      // the warp is over: the gate again
        Assert.Equal(["target 81", "warp", "target 81"], f.Orders);
        f.Target(81);
        f.State = 0;
        f.Tell();
        f.Frame();
        f.SetVerbs(0x10000, 0xA0003);   // too far away still
        f.Frame();
        Assert.Equal(3, f.Orders.Count);
        f.SetVerbs(0x10000, 0xA0000);
        f.Frame();
        f.Frame();
        Assert.Equal(["target 81", "warp", "target 81", "verb A0000"], f.Orders);
        f.World.Client.IsLoading = true;
        f.Frame();
        f.Enter(Beta);
        f.Frame();
        f.World.Client.IsLoading = false;
        f.Waits = true;
        f.Frame();
        f.Waits = false;
        f.Frame();
        f.Target(82);
        f.SetVerbs(0xA0000);            // it stands at the gate already
        f.Frame();
        Assert.Equal(["target 82", "verb A0000"], f.Orders[4..]);
        f.Enter(Gamma);
        f.Frame();
        Assert.Equal((false, "Destination reached"), (f.Pilot.IsOn, f.Pilot.StopReason));
    }

    [Fact]
    public void ThousandsOfFramesOfMadeUpFlights()
    {
        var random = new Random(294);
        var reasons = new Dictionary<string, int>();
        int starts = 0, warps = 0, verbs = 0, opened = 0;
        for (int round = 0; round < 300; round++)
        {
            using var f = new Flight();
            for (int step = 0; step < 120; step++)
            {
                if (!f.Pilot.IsOn)
                {
                    if (random.Next(3) == 0) f.Routes.Choose(random.Next(8) == 0 ? null : (uint)random.Next(1, 5));
                    f.State = random.Next(6) == 0 ? random.Next(0, 12) : 0;
                    f.Out = random.Next(10) == 0;
                    f.Tell();
                    f.World.Client.IsLoading = random.Next(12) == 0;
                    f.Pilot.IsAllowed = random.Next(12) != 0;
                    f.Routes.Travel = random.Next(4) == 0 ? new(false, [new("Delta", 7, random.Next(2) == 0 ? "" : "Ann"), new("Gamma", 8, "")]) : EnbRouteTravel.None;
                    f.SetOpener(random.Next(6) != 0);
                    f.Opens = random.Next(5) != 0;
                    if (f.Start()) starts++;
                }
                bool was = f.Pilot.IsOn;
                switch (random.Next(26))
                {
                    case < 5: f.Target(80 + f.World.Sector); break;
                    case 5: f.Target(0); break;
                    case 6 or 7 or 8: f.State = new[] { 0, 0, 1, 2, 2, 3, 8 }[random.Next(7)]; f.Tell(); break;
                    case 9 when random.Next(3) == 0: f.State = random.Next(0, 12); f.Tell(); break;
                    case 10 or 11 or 12: f.SetVerbs(0x10000, 0xA0000); break;
                    case 13: f.SetVerbs(0xA0001); break;
                    case 14 or 15: f.World.Client.IsLoading = false; f.Enter(f.World.Sector % 4 + 1); break;
                    case 16: f.World.Client.IsLoading = !f.World.Client.IsLoading; break;
                    case 17: f.Waits = !f.Waits; break;
                    case 18 when random.Next(3) == 0: f.Say(random.Next(15, 23), "Something " + step); break;
                    case 19 when random.Next(4) == 0: f.Out = true; f.Tell(); break;
                    case 20 when random.Next(4) == 0: f.Pilot.IsAllowed = false; break;
                    case 21 when random.Next(4) == 0: f.Routes.Choose((uint)random.Next(1, 5)); break;
                    case 22: f.Available = random.Next(3); f.Locked = random.Next(3) == 0; f.Speed = random.Next(4) == 0 ? 0f : 100f; f.Tell(); break;
                    case 23: (f.Available, f.Locked, f.Speed) = (2, false, 100f); f.Tell(); break;
                    case 24 when random.Next(6) == 0:
                        f.World.SetDocked(true);
                        f.Frame();
                        f.World.SetDocked(false);
                        break;
                }
                bool flew = f.Pilot.IsOn;
                f.Frame();
                // It never ends without a word, except where it was to go.
                Assert.Equal(was && !f.Pilot.IsOn && f.Pilot.StopReason != "Destination reached" ? 1 : 0, f.World.Client.Lines.Count(static l => l.Contains("Autopilot stopped: ")));
                f.World.Client.Lines.Clear();
                if (flew && !f.Pilot.IsOn) reasons[f.Pilot.StopReason!] = reasons.GetValueOrDefault(f.Pilot.StopReason!) + 1;
            }
            warps += f.Orders.Count(static o => o == "warp");
            verbs += f.Orders.Count(static o => o == "verb A0000");
            opened += f.Orders.Count(static o => o.StartsWith("open"));
        }
        string all = $"{starts} {warps} {verbs} {opened} " + string.Join(", ", reasons);
        Assert.True(starts > 500 && warps > 50 && verbs > 50 && opened > 30, all);
        foreach (string reason in new[] { "Route or character changed", "Flight unavailable", "Destination reached", "Wormhole unavailable", "Command refused", "Warp interrupted" }) Assert.True(reasons.GetValueOrDefault(reason) > 3, all);
    }

    /// <summary>Not, where the picture of the new sector is waited for: the objects of a sector come one by one, and it waits for its gate, but not for ever.</summary>
    [Fact]
    public void ANewSectorHasTimeToShowItsGates()
    {
        foreach (bool comes in new[] { true, false })
        {
            using var f = new Flight();
            f.Routes.Choose(Delta);
            Assert.True(f.Start());
            f.Frame();
            f.Enter(Beta, false);
            void Pass(uint time)
            {
                f.World.Client.FrameTime += time;
                f.Routes.Step();
                f.Pilot.Step();
            }
            Pass(16);
            Pass(EnbNextAutopilot.GateTime);
            Assert.True(f.Pilot.IsOn);
            f.World.Sent.Clear();
            if (comes) f.AddGate();
            Pass(1);
            Assert.Equal((comes, comes ? null : "Gate not recognised", comes ? 1 : 0), (f.Pilot.IsOn, f.Pilot.StopReason, f.World.Sent.Count));
        }
    }

    /// <summary>The server neither moves the ship nor says why not: the player is told once after twenty seconds, and the autopilot waits on.</summary>
    [Fact]
    public void AShipThatDoesNotMoveIsSaidOnce()
    {
        using var f = new Flight();
        var lines = f.World.Client.Lines;
        var ship = f.World.Client.GetShipObject()!;
        void Pass(uint time)
        {
            f.World.Client.FrameTime += time;
            f.Routes.Step();
            f.Pilot.Step();
        }
        f.Routes.Choose(Gamma);
        Pass(60000);                                                // it is off: nobody is told
        Assert.True(f.Start());
        Pass(0);                                                    // the target is asked for, and the server never names it
        Pass(EnbNextAutopilot.StillTime - 1);
        Assert.Empty(lines);
        Pass(1);
        string said = Assert.Single(lines);
        Assert.StartsWith("19 Autopilot: ", said);
        for (int i = 0; i < 10; i++) Pass(10000);
        Assert.Single(lines);
        Assert.True(f.Pilot.IsOn);

        // It moves, and stands again: another time. A place that differs by less than a unit is none.
        NextOwnWorld.Place(ship, new Vector3(0f, 5f, 0f));
        Pass(16);
        NextOwnWorld.Place(ship, new Vector3(0f, 5.9f, 0f));
        Pass(EnbNextAutopilot.StillTime - 1);
        Assert.Single(lines);
        Pass(1);
        Assert.Equal([said, said], lines);

        // The gate that does nothing.
        lines.Clear();
        uint gate = f.Routes.Gate!.Value;
        f.Target(gate);
        f.World.Client.VerbsNow = [EnbVerbs.Gate];
        Pass(16);
        Assert.Contains("verb " + EnbVerbs.Gate.ToString("X"), f.Orders);
        Pass(EnbNextAutopilot.StillTime);
        Assert.Equal([said], lines);
        Assert.True(f.Pilot.IsOn);

        // While it waits for the player's other clients or loads, nobody is told; and the time begins behind it.
        f.Pilot.Stop("test");
        Assert.EndsWith("Autopilot stopped: test", lines[^1]);
        lines.Clear();
        Assert.True(f.Pilot.Start());
        Pass(0);
        foreach (bool loads in (bool[])[true, false])
        {
            if (loads) f.World.Client.IsLoading = true;
            else f.Waits = true;
            Pass(EnbNextAutopilot.StillTime * 3);
            (f.World.Client.IsLoading, f.Waits) = (false, false);
            Pass(EnbNextAutopilot.StillTime - 1);
            Assert.Empty(lines);
        }
        Pass(1);
        Assert.Single(lines);

        // A quiet frame makes nothing.
        Pass(16);
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Pass(16));
    }

    [Fact]
    public void AnotherGateOnTheWayEndsIt()
    {
        using var f = new Flight();
        f.Routes.Choose(Gamma);
        Assert.True(f.Start());
        f.Pilot.Step();
        Assert.Single(f.World.TakeSent());
        f.World.Remove(80 + f.World.Sector);
        f.World.AddGate(99, "Gate to Beta", new Vector3(2000f, 0f, 0f));
        f.Routes.Step();
        Assert.Equal(99u, f.Routes.Gate);
        f.Pilot.Step();
        Assert.Equal((false, "Gate not recognised"), (f.Pilot.IsOn, f.Pilot.StopReason));
        Assert.Empty(f.World.TakeSent());
    }

    [Fact]
    public void AnotherSessionIsNoFlight()
    {
        foreach (var (what, reason) in new (Action<Flight>, string)[] { (static f => f.World.Client.Lose(), "Session ended"), (static f => f.World.Client.AvatarId++, "Route or character changed") })
        {
            using var f = new Flight();
            f.Routes.Choose(Gamma);
            Assert.True(f.Start());
            what(f);
            f.Pilot.Step();
            Assert.Equal((false, reason), (f.Pilot.IsOn, f.Pilot.StopReason));
            Assert.Empty(f.World.TakeSent());
        }
    }

    /// <summary>On a planet it goes when the first step is a wormhole; to a gate no ship warps there.</summary>
    [Theory]
    [InlineData(1, "")]
    [InlineData(1, "Ann")]
    [InlineData(5, "Ann")]
    public void OnAPlanetAWormholeIsAWayOut(int mode, string caster)
    {
        using var f = new Flight();
        f.World.Client.PutMode(mode);
        f.Routes.Choose(Gamma);
        Assert.False(f.Start());
        f.Routes.Travel = new(false, [new("Gamma", 8, caster)]);
        Assert.True(f.Start());
        f.Frame();
        Assert.Equal(["open 8" + caster], f.Orders);
        f.World.Client.PutMode(0);
        f.Enter(Gamma);
        f.Frame();
        Assert.Equal((false, "Destination reached"), (f.Pilot.IsOn, f.Pilot.StopReason));
    }

    [Fact]
    public void AWormholeHasItsTime()
    {
        using var f = new Flight();
        f.Routes.Choose(Gamma);
        f.Routes.Travel = new(false, [new("Gamma", 8, "Ann")]);
        Assert.True(f.Start());
        f.Frame();
        Assert.Equal(["open 8Ann"], f.Orders);
        void Pass(uint time)
        {
            f.World.Client.FrameTime += time;
            f.Routes.Step();
            f.Pilot.Step();
        }
        Pass(EnbNextAutopilot.WormholeTime);
        Assert.True(f.Pilot.IsOn);
        Assert.Empty(f.World.Client.Lines); // it has a time of its own
        Pass(1);
        Assert.Equal((false, "The wormhole did not open"), (f.Pilot.IsOn, f.Pilot.StopReason));
    }

    /// <summary>The player takes the ship: his button of the warp while it warps (SdlWorldHost), his key "Stop" (EnbWorldKeyboard) and the button of the autopilot end the flight; the last two the warp too.</summary>
    [Fact]
    public void ThePlayerTakesTheShip()
    {
        foreach (var (press, warping, reason, warps) in new[] { ("warp", true, "Manual warp stop", 0), ("warp", false, null, 0), ("stop", true, "Manual engine stop", 1), ("stop", false, "Manual engine stop", 0), ("button", true, "Autopilot button", 1), ("button", false, "Autopilot button", 0) })
        {
            using var f = new Flight();
            f.Routes.Choose(Gamma);
            Assert.True(f.Start());
            f.Frame();
            f.Target(81);
            f.Frame();
            f.State = warping ? 2 : 0;
            f.Tell();
            f.World.Sent.Clear();
            IEnbOwnPilot pilot = f.Pilot;
            switch (press)
            {
                case "warp": pilot.WarpPressed(); break;
                case "stop": Assert.Equal(warping, pilot.StopPressed()); break;
                default: f.Pilot.Stop(); break;
            }
            Assert.Equal((press, warping, reason, warps), (press, warping, f.Pilot.StopReason, f.World.TakeSent().Count(static s => s.StartsWith("9B "))));
            Assert.Equal(reason == null, f.Pilot.IsOn);
            if (f.Pilot.IsOn) continue;
            pilot.WarpPressed();
            Assert.False(pilot.StopPressed());
            f.Pilot.Stop();
            Assert.Empty(f.World.TakeSent()); // it is the player's
        }
    }

    private sealed class Hears : IEnbOwnPilot
    {
        public bool Takes;
        public readonly List<string> Heard = [];
        public bool WarpPressed() { Heard.Add("warp"); return false; }
        public bool StopPressed() { Heard.Add("stop"); return Takes; }
        public void ServerSaid(int kind, ReadOnlySpan<byte> text) => Heard.Add(kind + " " + Encoding.Latin1.GetString(text));
    }

    /// <summary>The whole ported client with its cockpit and its scanner: what the pilot does is, packet for packet, what the player does with the buttons; and the buttons, the key "Stop" and the lines of the server tell the pilot.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItDoesWhatTheButtonsDo()
    {
        using var rig = new EnbChatCommandTests();
        rig.With(client =>
        {
            var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
            var gate = EnbClientGameObject.Create(client, 0xB, 81);
            NextOwnWorld.Place(gate, new Vector3(5000f, 0f, 0f));
            NextOwnWorld.Name(gate, "Gate to Beta");
            client.AddGameObject(gate);
            NextOwnWorld.Navigate(gate);
            var ship = client.GetPlayerObject()!;
            NextOwnWorld.Place(ship, Vector3.Zero);
            var tree = (EnbShipAuxData*)ship.AuxDataTree;
            NextOwnWorld.Set(&tree->PrivateWarpState, 0);
            NextOwnWorld.Set(&tree->WarpAvailable, 2);
            NextOwnWorld.Set(&tree->MaxSpeed, 100f);
            var hears = new Hears();
            string[] Take()
            {
                string[] sent = [.. EnbChatCommandTests.s_sent];
                EnbChatCommandTests.s_sent.Clear();
                return sent;
            }

            // The server names the target, and what can be done with it.
            Assert.False(client.CanUseVerb(81, EnbVerbs.Gate));
            Assert.False(client.UseVerb(EnbVerbs.Gate));
            client.Targeting12A4!.Select(gate);
            Assert.Null(client.StartWarp());        // not yet
            client.Targeting12A4.IsPending10 = false;
            ((EnbRadarSystem)client.MainView1354.Radar80!).SetTarget(gate);
            cockpit.ScannerD4!.SetTarget(gate);
            EnbChatCommandTests.Frame(client);
            Assert.False(client.CanUseVerb(81, EnbVerbs.Gate));
            var packet = new EnbPacketTestFrame().Net(81, 2).Int(unchecked((int)EnbVerbs.Scan), unchecked((int)EnbVerbs.Gate)).Make(0x5B);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbPacket.Delete(packet);
            Assert.True(client.CanUseVerb(81, EnbVerbs.Gate));
            Assert.False(client.CanUseVerb(80, EnbVerbs.Gate) || client.CanUseVerb(81, EnbVerbs.Dock) || client.CanUseVerb(81, EnbVerbs.Gate | 3));

            // The button of the warp, then the pilot.
            for (int i = 0; i < 3; i++) EnbChatCommandTests.Frame(client);
            Take();
            client.OwnPilot = hears;
            cockpit.WarpB4!.Pressed64 = true;
            EnbChatCommandTests.Frame(client);
            string[] pressed = Take();
            Assert.Contains(pressed, static p => p.StartsWith("9B "));
            Assert.Equal(["warp"], hears.Heard);
            typeof(EnbCockpitWindow).GetProperty(nameof(cockpit.Way144))!.SetValue(cockpit, EnbCockpitWindow.AheadLocked);
            Assert.True(client.StartWarp());
            Assert.Equal(EnbCockpitWindow.Still, cockpit.Way144); // the button "ahead" lets go too
            EnbChatCommandTests.Frame(client);
            Assert.Equal(pressed, Take());
            client.StopWarp();
            EnbChatCommandTests.Frame(client);
            Assert.Equal(pressed, Take());
            Assert.Equal(["warp"], hears.Heard);    // its own does not come back to it

            // Without a target there is no way, and nothing is pressed.
            var radar = (EnbRadarSystem)client.MainView1354.Radar80!;
            radar.SetTarget(null);
            Assert.False(client.StartWarp());
            EnbChatCommandTests.Frame(client);
            Assert.Empty(Take());
            radar.SetTarget(gate);

            // The button of the gate, then the pilot.
            var verbs = cockpit.ScannerD4.Verbs19C!;
            Assert.True(verbs.OnAction(unchecked((int)EnbVerbs.Gate)));
            pressed = Take();
            Assert.StartsWith("2C ", Assert.Single(pressed));
            Assert.True(client.UseVerb(EnbVerbs.Gate));
            Assert.Equal(pressed, Take());

            // The key "Stop": the pilot takes it, or the ship stops as always.
            hears.Heard.Clear();
            hears.Takes = true;
            cockpit.OnAction(EnbCockpitWindow.Stop);
            Assert.Empty(Take());
            hears.Takes = false;
            cockpit.OnAction(EnbCockpitWindow.Stop);
            Assert.NotEmpty(Take());
            Assert.Equal(["stop", "stop"], hears.Heard);

            // A line of the server, and none of the client's own.
            hears.Heard.Clear();
            client.AddChatMessage(17, "own"u8, false);
            Line(client, 17, "Too far away.");
            Assert.Equal(["17 Too far away."], hears.Heard);
            client.OwnPilot = null;
            Line(client, 17, "Too far away.");

            // On land the button is for the camera.
            client.SetMode(1);
            Assert.False(client.StartWarp());
            client.StopWarp();
            Assert.DoesNotContain(Take(), static p => p.StartsWith("9B "));
        });
    }

    private static void Line(EnbSClient client, int kind, string text)
    {
        var packet = new EnbPacketTestFrame().Short((short)text.Length).Byte((byte)kind).Text(text).Make(0x1D);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void AFrameOfAFlightMakesNothing()
    {
        using var f = new Flight();
        f.Routes.Choose(Gamma);
        Assert.Equal(0, Bytes());
        Assert.True(f.Start());
        f.Frame();
        Assert.Equal(0, Bytes());       // the server has not answered
        f.Target(81);
        f.Frame();
        f.State = 2;
        f.Tell();
        Assert.Equal(0, Bytes());       // in the warp
        Assert.True(f.Pilot.IsOn);

        long Bytes()
        {
            Run(20);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(1000);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        void Run(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                f.Routes.Step();
                f.Pilot.Step();
            }
        }
    }
}
