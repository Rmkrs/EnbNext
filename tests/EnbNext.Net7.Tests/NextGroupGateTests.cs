using System.Globalization;
using System.Numerics;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>A group of the player's own goes through a gate: the others first, each by its own button, the leader last; ported clients over the real pipe, up to six of them. The server of the tests locks the ship of whoever has pressed.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextGroupGateTests
{
    private const uint Gate = 90, Rock = 80, Ann = 21, Bo = 22;

    private sealed class Flight : IDisposable
    {
        public readonly Table Table;
        public readonly List<string>[] Logs;
        /// <summary>When each has pressed, by the clock of the test.</summary>
        public readonly List<(string Name, uint At)> Presses = [];
        /// <summary>Whom the gate does not take, however often they press.</summary>
        public readonly HashSet<string> Deaf = [];
        public uint Now = 10000;

        public Flight(int others = 2)
        {
            Table = new(others);
            Logs = [.. Table.Seats.Select(static _ => new List<string>())];
            for (int i = 0; i < Table.Seats.Length; i++)
            {
                var (seat, log) = (Table.Seats[i], Logs[i]);
                typeof(NextMultibox).GetProperty(nameof(NextMultibox.Log))!.SetValue(seat.Box, (Action<string>)log.Add);
                seat.Box.LeaveClock = () => Now;
                seat.World.AddGate(Gate, "Gate to Gamma", new Vector3(50f, 0f, 0f));
                seat.Box.Options = new(true); // as a new character has them: each choice of its own is off
                seat.World.Client.VerbsNow = [EnbVerbs.Gate];
            }
            Table.Publish(() => Table.Seats.All(s => s.Box.Bus!.Peers.All(static p => p is { InFormation: true, FollowWormhole: false, FollowDock: false, FollowTarget: false })));
            // The looks of each client at the others.
            for (int i = 0; i < 3; i++) Table.Step(1000);
            foreach (var seat in Table.Seats)
            {
                seat.World.TakeSent();
                seat.World.Client.Lines.Clear();
            }
            Table.Answer(Jenna, Gate);
        }

        public Seat Jenna => Table.Seats[0];
        public Seat AnnS => Table.Seats[1];
        public Seat BoS => Table.Seats[2];
        public IEnumerable<Seat> Others => Table.Seats.Skip(1);
        public int Count(string name) => Presses.Count(p => p.Name == name);
        public string Log => string.Join("\n", Logs.Select(static l => string.Join(" | ", l)));
        /// <summary>The one of Ann and Bo whose turn is the second.</summary>
        public Seat Second => Table.Seats[Logs[1][0].Contains("number 2") ? 1 : 2];

        /// <summary>The player's own press in the leader's client. True: it waits for the others.</summary>
        public bool PressedByLeader() => ((IEnbOwnDeeds)Jenna.Box).Holds(Gate, EnbVerbs.Gate);

        /// <summary>A press that has been on its way for too long.</summary>
        public void OldOrder()
        {
            string text = (Now - NextMultibox.GateOrderAge - 1).ToString(CultureInfo.InvariantCulture);
            foreach (var peer in Jenna.Box.Bus!.Peers)
                Jenna.Box.Bus.SendAsync(peer.Instance, "event", Guid.NewGuid(), "gatePressed", command: new(Guid.NewGuid(), "gatePressed", Gate, Jenna.Box.Context!) { Text = text }).Wait(TimeSpan.FromSeconds(30));
        }

        /// <summary>Everybody has heard of the press.</summary>
        public void Heard() => Table.Until(() => Logs.Skip(1).All(static l => l.Count > 0));

        public void Run(uint time)
        {
            Now += time;
            Table.Step(time);
            Thread.Sleep(5);
            while (Presses.Count < Table.Pressed.Count)
            {
                string name = Table.Pressed[Presses.Count].Split(' ')[0];
                Presses.Add((name, Now));
                if (!Deaf.Contains(name)) Lock(Table.Seats.Single(s => s.Box.Pilot.Name == name), true);
            }
            foreach (var seat in Others)
                if (seat.World.Client.Targeting12A4!.IsPending10) Table.Answer(seat, Gate);
        }

        public void For(uint time)
        {
            for (uint done = 0; done < time; done += 200) Run(200);
        }

        public void Until(Func<bool> there, uint most)
        {
            for (uint done = 0; !there(); done += 50)
            {
                Assert.True(done <= most, Log);
                Run(50);
            }
        }

        /// <summary>The server ends the formation.</summary>
        public void Ends()
        {
            uint[] ids = [.. Table.Seats.Select(static s => s.World.Client.PlayerObjectId)];
            for (int i = 0; i < ids.Length; i++) Table.Seats[i].Group(i == 0, 0, [.. ids.Where(id => id != ids[i])]);
        }

        public static void Quits(Seat seat)
        {
            seat.Box.Bus!.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
            seat.Box.Bus = null;
        }

        /// <summary>The others hear of it at once, and not at its next look, which a second of its own clock brings.</summary>
        public static void Loads(Seat seat)
        {
            seat.World.Client.IsLoading = true;
            Tells(seat);
        }

        public static void Tells(Seat seat) => seat.Box.Bus!.Publish(seat.Box.Capture()!);

        public static void Arrives(Seat seat, int sector = 4)
        {
            seat.World.SetSector(sector);
            Lock(seat, false);
            seat.World.Client.IsLoading = false;
            Tells(seat);
        }

        private static MultiboxState? Of(Seat at, Seat who) => at.Box.Bus!.Peers.SingleOrDefault(p => p.Name == who.Box.Pilot.Name);
        public void Gone(Seat seat) => Table.Until(() => Table.Seats.Where(s => s != seat && s.Box.Bus is not null).All(s => Of(s, seat)?.Context?.Sector != 3));
        public void Seen(Seat seat) => Table.Until(() => Table.Seats.Where(s => s != seat && s.Box.Bus is not null).All(s => Of(s, seat)?.Context is { Sector: not 3 }));

        /// <summary>As the gate does it: the lock, and the state 4 of the warp with it.</summary>
        public static unsafe void Lock(Seat seat, bool on)
        {
            Scan(seat, on);
            NextOwnWorld.Set(&((EnbShipAuxData*)seat.World.Client.GetPlayerObject()!.AuxDataTree)->PrivateWarpState, on ? 4 : 0);
        }

        /// <summary>The lock alone, as while the server scans a ship that has come into the sector.</summary>
        public static unsafe void Scan(Seat seat, bool on) => NextOwnWorld.Set(&((EnbShipAuxData*)seat.World.Client.GetPlayerObject()!.AuxDataTree)->LockSpeed, on ? (byte)1 : (byte)0);

        /// <summary>That client knows the galaxy, and so where the gate leads.</summary>
        public static void Knows(Seat seat)
        {
            var world = seat.World;
            world.AddSystem(1, "Alpha");
            world.AddSector(3, 1, "Beta");
            world.AddSector(4, 1, "Gamma");
            world.AddSector(5, 1, "Delta");
            world.AddWay(3, 4);
            world.AddWay(3, 5);
            world.TakeSent();
            seat.Box.Play = new(world.Client);
        }

        /// <summary>The gate takes him to where the leader is, and the leader has nothing to read.</summary>
        public void ComesThrough(Seat seat)
        {
            For(1000);
            Loads(seat);
            For(1000);
            Arrives(seat);
            Arrives(Jenna);
            for (int i = 0; i < 40; i++) Run(50);
            Assert.Empty(Jenna.World.Client.Lines);
        }

        public void Dispose()
        {
            foreach (var seat in Table.Seats) seat.Box.Play = null;
            Table.Dispose();
        }
    }

    /// <summary>One, two or five others: each as soon as it is its turn, and the leader at once when the gate has the last one.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void TheOthersFirstAndTheLeaderLast(int others)
    {
        using var f = new Flight(others);
        uint at = f.Now;
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Count("Jenna") == 1, 10000);
        Assert.Equal("Jenna", f.Presses[^1].Name);
        Assert.Equal(f.Others.Select(static s => s.Box.Pilot.Name).Order(), f.Presses.SkipLast(1).Select(static p => p.Name).Order());
        for (int i = 1; i < others; i++) Assert.True(f.Presses[i].At - f.Presses[i - 1].At is >= NextMultibox.DockStagger - 100 and <= NextMultibox.DockStagger + 200, f.Log);
        Assert.True(f.Presses[^1].At - f.Presses[^2].At <= 500 && f.Presses[^1].At - at <= (uint)others * NextMultibox.DockStagger + 700, f.Log);
        foreach (var seat in f.Others) Assert.StartsWith("17 ", Assert.Single(seat.World.TakeSent())); // the gate as the target, and nothing else

        // With the leader's press the server takes them along once more, those too whom the gate has. They come out before him; nobody presses again, and nothing is said.
        f.Ends();
        foreach (var seat in f.Others)
        {
            Flight.Lock(seat, false);
            f.Run(50);
            Flight.Lock(seat, true);
        }
        foreach (var seat in f.Others)
        {
            f.For(400);
            Flight.Loads(seat);
            f.For(400);
            Flight.Arrives(seat);
        }
        f.For(1000);
        Flight.Loads(f.Jenna);
        f.For(NextMultibox.GateWait + 1000);
        Flight.Arrives(f.Jenna);
        f.For(20000);
        Assert.Equal(others + 1, f.Presses.Count);
        Assert.All(f.Table.Seats, static s => Assert.Empty(s.World.Client.Lines));
        Assert.Contains(f.Logs[1], static l => l.EndsWith("after its own press", StringComparison.Ordinal));
        Assert.Contains(f.Logs[0], l => l.Contains($"the leader uses it; {others} of {others} are in the gate"));
        Assert.DoesNotContain(f.Logs.SelectMany(static l => l), static l => l.Contains("LEFT BEHIND"));
    }

    public enum Help { Locks, Loads, LocksBefore }

    /// <summary>The server takes one along by itself before its turn: it is in the gate or gone, does not press, and the leader does not wait for it.</summary>
    [Theory]
    [InlineData(Help.Locks)]
    [InlineData(Help.Loads)]
    [InlineData(Help.LocksBefore)]
    public void WhomTheServerTakesDoesNotPress(Help how)
    {
        using var f = new Flight();
        if (how == Help.LocksBefore) foreach (var seat in f.Others) Flight.Lock(seat, true);
        uint at = f.Now;
        Assert.True(f.PressedByLeader());
        f.Heard();
        var second = f.Second;
        if (how == Help.Locks) Flight.Lock(second, true);
        if (how == Help.Loads) Flight.Loads(second);
        f.Until(() => f.Count("Jenna") == 1, 1500);
        Assert.True(f.Now - at < NextMultibox.GateAnswerTime, f.Log);
        f.Ends();
        f.For(4000);
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(0, f.Count(second.Box.Pilot.Name));
        Assert.Equal(how == Help.LocksBefore ? 1 : 2, f.Presses.Count);
        Assert.Contains(f.Logs[0], static l => l.Contains("2 of 2 are in the gate"));
    }

    /// <summary>A lock that is not the gate's: the server scans the ship when it is its turn. It does not count as taken and does not press while it is locked; then it does, before the leader or behind him.</summary>
    [Theory]
    [InlineData(1000u)]
    [InlineData(5500u)]
    public void OneIsScanned(uint time)
    {
        using var f = new Flight();
        Flight.Scan(f.BoS, true);
        Assert.True(f.PressedByLeader());
        f.For(time);
        Assert.Equal(0, f.Count("Bo"));
        Assert.Equal(time > 3000 ? 1 : 0, f.Count("Jenna"));
        Flight.Scan(f.BoS, false);
        f.For(1000);
        f.Ends();
        Flight.Loads(f.AnnS);
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(1, f.Count("Bo"));
        Assert.Equal(3, f.Presses.Count);
        f.ComesThrough(f.BoS);
    }

    /// <summary>One who is left behind waits for the button of the gate, and while the server scans him: then he presses, once, and nobody is told that he stayed.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoIsLeftWaitsForTheButton(bool scanned)
    {
        using var f = new Flight();
        Left(f);
        f.Deaf.Remove("Bo");
        f.BoS.World.Client.VerbsNow = [];
        Flight.Loads(f.AnnS);
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.Until(() => f.Logs[2].Any(static l => l.Contains("LEFT BEHIND")), NextMultibox.GateWait + 1000);
        if (scanned) Flight.Scan(f.BoS, true);
        else f.For(1000);
        f.BoS.World.Client.VerbsNow = [EnbVerbs.Gate];
        if (scanned) f.For(NextMultibox.GateButtonTime + 1000);
        Assert.Equal(1, f.Count("Bo"));
        Flight.Scan(f.BoS, false);
        f.For(600);
        Assert.Equal(2, f.Count("Bo"));
        f.ComesThrough(f.BoS);
        Assert.Equal(2, f.Count("Bo"));
    }

    /// <summary>The leader is scanned: his own go, and he presses when he is free.</summary>
    [Fact]
    public void TheLeaderIsScanned()
    {
        using var f = new Flight();
        Flight.Scan(f.Jenna, true);
        Assert.True(f.PressedByLeader());
        f.For(4000);
        Assert.Equal(["Ann", "Bo"], f.Presses.Select(static p => p.Name).Order());
        Flight.Scan(f.Jenna, false);
        f.For(400);
        Assert.Equal("Jenna", f.Presses[^1].Name);
    }

    /// <summary>The server takes the leader along with one of the others before his own press, which falls away; who is still to go goes by itself, and nobody is called off.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLeaderIsTakenAlong(bool loads)
    {
        using var f = new Flight();
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Presses.Count == 1, 2000);
        if (loads) Flight.Loads(f.Jenna);
        else Flight.Lock(f.Jenna, true);
        f.Run(50);
        Assert.False(f.Jenna.Box.IsLeadingThroughGate);
        f.For(3000);
        Assert.Equal(["Ann", "Bo"], f.Presses.Select(static p => p.Name).Order());
        Assert.Empty(f.Jenna.World.Client.Lines);
        Assert.Contains(f.Logs[0], static l => l.Contains("which falls away"));
        if (!loads) Assert.False(f.PressedByLeader()); // once more by hand while the gate has him: the others hear nothing of it
        f.For(1000);
        Assert.Equal(2, f.Presses.Count);
    }

    /// <summary>An order for the sector before, which comes while the ship loads or when it is in the next one: nobody goes back through a gate that is right beside him. Nor is an old one of this sector an order.</summary>
    [Theory]
    [InlineData("loads")]
    [InlineData("is there")]
    [InlineData("is old")]
    public void AnOrderThatComesTooLate(string how)
    {
        using var f = new Flight();
        void Comes(Seat seat)
        {
            seat.World.SetSector(4);
            seat.World.AddGate(91, "Gate to Beta", new Vector3(10f, 0f, 0f));
            Table.Answer(seat, Gate); // the same number there, even as the target, with its button
            seat.World.Client.IsLoading = false;
        }

        if (how == "is old")
        {
            f.OldOrder();
            f.For(3000);
            Assert.Empty(f.Presses);
            return;
        }

        Assert.True(f.PressedByLeader());
        if (how == "loads") foreach (var seat in f.Others) seat.World.Client.IsLoading = true;
        else foreach (var seat in f.Others) Comes(seat);
        for (int i = 0; i < 20; i++) f.Run(20);
        foreach (var seat in f.Others) if (how == "loads") Comes(seat);
        f.For(1500);
        Flight.Loads(f.Jenna);
        f.For(8000);
        Flight.Arrives(f.Jenna);
        f.For(8000);
        Assert.Equal(0, f.Count("Ann") + f.Count("Bo"));
        Assert.All(f.Others, static s => Assert.Empty(s.World.TakeSent()));
    }

    /// <summary>One whom the gate does not take, or whose client has quit, does not hold the leader up for long.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NobodyHangs(bool quits)
    {
        using var f = new Flight();
        f.Deaf.Add("Bo");
        if (quits) Flight.Quits(f.BoS); // and the leader does not know it yet
        uint at = f.Now;
        Assert.True(f.PressedByLeader());
        Assert.True(f.PressedByLeader()); // he presses again: it does not begin anew
        f.Until(() => f.Count("Jenna") == 1, NextMultibox.DockStagger + NextMultibox.GateAnswerTime + 200);
        Assert.True(f.Now > at);
        Assert.Equal(1, f.Count("Ann"));
        Assert.False(f.Jenna.Box.IsLeadingThroughGate);
    }

    /// <summary>The one whom the gate did not take goes once more when the leader has gone, and not a third time.</summary>
    [Fact]
    public void WhoIsLeftAllTheSameGoesOnceMore()
    {
        using var f = new Flight();
        Left(f);
        Flight.Loads(f.Jenna);
        Flight.Loads(f.AnnS);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait - 1000);
        Assert.Equal(1, f.Count("Bo"));
        f.For(3000);
        Assert.Equal(2, f.Count("Bo"));
        Assert.Contains(f.Logs[2], static l => l.Contains("LEFT BEHIND"));
        f.For(NextMultibox.GateOwnTime + 1000);
        Assert.Equal(2, f.Count("Bo"));
        Assert.Empty(f.Jenna.World.Client.Lines); // he loads
        Flight.Arrives(f.Jenna);
        f.For(1000);
        Assert.Equal(["19 Bo stayed behind: the gate cannot be used now."], f.Jenna.World.Client.Lines);
    }

    /// <summary>The server was only slow: the gate has him after his press was given up, and he does not press again.</summary>
    [Fact]
    public void WhomTheGateTakesLateDoesNotPressAgain()
    {
        using var f = new Flight();
        Left(f);
        Flight.Lock(f.BoS, true);
        f.Run(50);
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 5000);
        Flight.Loads(f.BoS);
        f.For(1000);
        Assert.Equal(1, f.Count("Bo"));
        Assert.DoesNotContain(f.Logs[2], static l => l.Contains("LEFT BEHIND"));
    }

    [Fact]
    public void WhoCannotSaysWhy()
    {
        using var f = new Flight();
        f.AnnS.World.Client.VerbsNow = [EnbVerbs.Gate | 2];
        f.BoS.World.Client.VerbsNow = [];
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Count("Jenna") == 1, NextMultibox.DockStagger + NextMultibox.GateAnswerTime + 200);
        f.For(NextMultibox.GateReadyTime);
        f.Ends();
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + NextMultibox.GateButtonTime + 2000);
        Assert.Single(f.Presses);
        Flight.Arrives(f.Jenna);
        f.For(1000);
        Assert.Equal(["19 Ann stayed behind at the gate: too far away.", "19 Bo stayed behind: the gate cannot be used now."], f.Jenna.World.Client.Lines.Order());
    }

    /// <summary>He turns to something else before his own press: it falls away, and who has not pressed stays. Who is in the gate is named.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeChangesHisMind(bool warps)
    {
        using var f = new Flight(5);
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Presses.Count == 2, 5000);
        f.Run(50);
        f.Run(50);
        if (warps) Warp(f.Jenna);
        else
        {
            f.Jenna.World.Client.SelectQuietly(f.Jenna.World.Client.FindClientObjectByObjectId(Rock));
            Table.Answer(f.Jenna, Rock);
        }
        f.Run(10);
        Assert.False(f.Jenna.Box.IsLeadingThroughGate);
        for (int i = 0; i < 20; i++) f.Run(10);
        f.For(8000);
        Assert.Equal(2, f.Presses.Count);
        Assert.Equal(f.Presses.Select(static p => $"19 {p.Name} is already going through the gate.").Order(), f.Jenna.World.Client.Lines.Order());
        Assert.Equal(3, f.Logs.Skip(1).Count(static l => l.Any(static x => x.Contains("called it off"))));
        // The others do not follow when he goes away later.
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(2, f.Presses.Count);
    }

    /// <summary>With local multiboxing off all is the server's: he is not held back, and nobody presses.</summary>
    [Fact]
    public void WithoutMultiboxingHeGoesAtOnce()
    {
        using var f = new Flight();
        f.Jenna.Box.Options = new();
        Assert.False(f.PressedByLeader());
        f.For(3000);
        Assert.Empty(f.Presses);
        Assert.All(f.Others, static s => Assert.Empty(s.World.TakeSent()));
    }

    /// <summary>One who does not fly in the formation, and a press of a client that does not lead: nobody's.</summary>
    [Fact]
    public void OnlyTheFormationAndOnlyTheLeader()
    {
        using var f = new Flight();
        f.BoS.Group(false, 0, NextOwnWorld.Player, Ann);
        f.Table.Publish(() => f.Jenna.Box.Bus!.Peers.Any(static p => p.Name == "Bo" && !p.InFormation));
        Table.Answer(f.AnnS, Gate);
        Assert.False(((IEnbOwnDeeds)f.AnnS.Box).Holds(Gate, EnbVerbs.Gate));
        f.Run(50);
        Assert.Empty(f.Logs[1]);
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Count("Jenna") == 1, 2000);
        f.For(1000);
        Assert.Equal(["Ann", "Jenna"], f.Presses.Select(static p => p.Name));
        Assert.Empty(f.Logs[2]);

        // Nobody of his own in the formation: as with one client.
        f.Jenna.Group(true, 0, Ann, Bo);
        Flight.Lock(f.Jenna, false);
        Assert.False(f.PressedByLeader());
    }

    /// <summary>Another order of its player ends it for that ship, and the leader does not wait for it.</summary>
    [Fact]
    public void AnotherOrderInTime()
    {
        using var f = new Flight();
        Assert.True(f.PressedByLeader());
        f.Heard();
        var second = f.Second;
        ((IEnbInterfaceClient)second.World.Client).SendMove(1);
        uint at = f.Now;
        f.Until(() => f.Count("Jenna") == 1, 1000);
        Assert.True(f.Now - at < NextMultibox.GateAnswerTime);
        f.For(5000);
        Assert.Equal(0, f.Count(second.Box.Pilot.Name));
    }

    /// <summary>By hand: the formation that was left through the gate is made once more when all have come out, whoever came first.</summary>
    [Fact]
    public void TheFormationBehindTheGate()
    {
        using var f = new Flight();
        f.Jenna.Box.Play = new(f.Jenna.World.Client);
        f.Jenna.Group(true, 5, Ann, Bo);
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Count("Jenna") == 1, 4000);
        f.Ends();
        foreach (var seat in f.Table.Seats) Flight.Loads(seat);
        Flight.Arrives(f.AnnS);
        f.For(1000);
        f.Jenna.World.TakeSent();
        Flight.Arrives(f.Jenna);
        f.For(5000);
        Assert.Empty(f.Jenna.World.TakeSent()); // Bo is on his way
        Flight.Arrives(f.BoS);
        f.Seen(f.AnnS);
        f.Seen(f.BoS);
        f.For(3000);
        Assert.Equal(["BC 09000000" + "00000000" + "05000000"], f.Jenna.World.TakeSent());
    }

    /// <summary>Where the gate leads is known here: then the leader has to have come out there, and while he loads nobody knows.</summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void OnlyWhereTheGateLeads(int sector, bool goes)
    {
        using var f = new Flight();
        Flight.Knows(f.BoS);
        Left(f);
        f.Deaf.Remove("Bo");
        Flight.Loads(f.Jenna);
        Flight.Loads(f.AnnS);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(1, f.Count("Bo"));
        Flight.Arrives(f.Jenna, sector);
        f.Seen(f.Jenna);
        f.For(2000);
        Assert.Equal(goes ? 2 : 1, f.Count("Bo"));
        Assert.Equal(!goes, f.Logs[2].Any(static l => l.Contains("went another way")));
        if (goes) f.ComesThrough(f.BoS);
    }

    /// <summary>Both are left behind, and both wait until the leader has come out: one goes after the other all the same.</summary>
    [Fact]
    public void OneAfterTheOther()
    {
        using var f = new Flight();
        Flight.Knows(f.AnnS);
        Flight.Knows(f.BoS);
        f.Deaf.Add("Ann");
        Left(f);
        Flight.Loads(f.Jenna);
        f.Gone(f.Jenna);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(3, f.Presses.Count);
        Flight.Arrives(f.Jenna);
        f.Seen(f.Jenna);
        f.Until(() => f.Presses.Count == 5, 3000);
        Assert.InRange(f.Presses[4].At - f.Presses[3].At, NextMultibox.DockStagger - 100, NextMultibox.DockStagger + 100);
    }

    // Bo has pressed and the gate did not take him, and the leader has pressed after that; the formation has ended.
    private static void Left(Flight f)
    {
        f.Deaf.Add("Bo");
        Assert.True(f.PressedByLeader());
        f.Until(() => f.Count("Jenna") == 1, 4000);
        f.For(NextMultibox.GateLockTime);
        f.Ends();
        Assert.Equal(1, f.Count("Bo"));
        f.BoS.World.TakeSent();
    }

    public enum Other { Target, Steers, Turns, Fires, Warps, LeaderStays, LeaderDocks, LeaderQuits, LeavesGroup }

    /// <summary>One who is left behind: the player has given this ship another order since, or there is no reason to follow.</summary>
    [Theory]
    [InlineData(Other.Target)]
    [InlineData(Other.Steers)]
    [InlineData(Other.Turns)]
    [InlineData(Other.Fires)]
    [InlineData(Other.Warps)]
    [InlineData(Other.LeaderStays)]
    [InlineData(Other.LeaderDocks)]
    [InlineData(Other.LeaderQuits)]
    [InlineData(Other.LeavesGroup)]
    public void NotAgainstThePlayer(Other what)
    {
        using var f = new Flight();
        Left(f);
        IEnbInterfaceClient bo = f.BoS.World.Client;
        switch (what)
        {
            case Other.Target: f.BoS.World.Client.Targeting12A4!.Select(f.BoS.World.Client.FindClientObjectByObjectId(Rock)); break;
            case Other.Steers: bo.SendMove(1); break;
            case Other.Turns: bo.SendTurn(.5f); break;
            case Other.Fires: bo.SendPlayerAction(EnbSClient.FireAllAction, Bo, 0); break;
            case Other.Warps: Warp(f.BoS); break;
            case Other.LeavesGroup: f.BoS.Group(false, 0); break;
        }
        f.BoS.World.TakeSent();
        if (what == Other.LeaderQuits)
        {
            Flight.Quits(f.Jenna);
            f.Table.Until(() => f.BoS.Box.Bus!.Peers.Length == 1);
        }
        else if (what == Other.LeaderDocks)
        {
            f.Jenna.Station(7);
            Flight.Tells(f.Jenna);
            f.Gone(f.Jenna);
        }
        else
        {
            if (what == Other.LeaderStays) f.For(NextMultibox.GateForgotten); // some other way, later
            Flight.Loads(f.Jenna);
            f.Gone(f.Jenna);
        }
        Flight.Loads(f.AnnS);
        f.For(NextMultibox.GateWait + 3000);
        Assert.Equal(1, f.Count("Bo"));
        Assert.Empty(f.BoS.World.TakeSent());
        Assert.Contains(f.Logs[2], static l => l.Contains("the leader is not followed"));
        Assert.DoesNotContain(f.Logs[2], static l => l.Contains("LEFT BEHIND"));
    }

    private static unsafe void Warp(Seat seat) => NextOwnWorld.Set(&((EnbShipAuxData*)seat.World.Client.GetPlayerObject()!.AuxDataTree)->PrivateWarpState, 2);

    [Fact]
    public void AQuietFrameMakesNothing()
    {
        using var f = new Flight();
        for (int i = 0; i < 50; i++) f.BoS.Box.Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => f.BoS.Box.Step());
        Left(f);
        for (int i = 0; i < 50; i++) f.BoS.Box.Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => f.BoS.Box.Step()); // and while it waits behind him
    }
}
