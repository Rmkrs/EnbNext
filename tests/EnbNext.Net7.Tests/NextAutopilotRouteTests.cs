using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The autopilot on a saved route of the player's: when it takes one and which, what it sends, what happens when the server does not take it or the flight is stopped, and that without one it does what it did before.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextAutopilotRouteTests
{
    private const uint Alpha = 1, Beta = 2, Gamma = 3, In = 80, Out = 81, Station = 82, One = 31, Two = 32, Three = 33;
    private static readonly Vector3 s_start = new(0, 2000, 0);

    internal static void SetEnergy(EnbClientGameObject ship, float part)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.EnergyPercent);
        var energy = EnbAuxDataTrees.FindInterpolated(ship.AuxDataTree, &name);
        (energy->LastValue, energy->Ended, energy->Object.Property.State, energy->LastTime) = (part, true, 1, 0);
    }

    private sealed class Flight : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbNextRoutes Routes;
        public readonly EnbNextAutopilot Pilot;
        public readonly EnbNextSavedRoutes Saved;
        public readonly List<string> Log = [];
        public List<string> Lines => World.Client.Lines;

        public Flight()
        {
            Saved = new(World.Client, new());
            Routes = new(World.Client);
            Pilot = new(World.Client, Routes) { IsAllowed = true, SavedRoutes = Saved, Log = Log.Add };
            World.Client.OwnPilot = Pilot;
            World.SetPlace("", "");
            World.AddSystem(100, "Far");
            foreach (var (sector, name) in new[] { (Alpha, "Alpha"), (Beta, "Beta"), (Gamma, "Gamma") }) World.AddSector(sector, 100, name);
            World.AddWay(Alpha, Beta);
            World.AddWay(Beta, Gamma);
            World.SetPilot((0, 0));
            World.SetSector((int)Alpha);
            World.AddGate(In, "Gate to Gamma");
            World.AddGate(Out, "Gate to Beta", new(120000, 0, 0));
            Nav(Station, new(0, -90000, 0), 2);
            Nav(One, new(30000, 40000, 0));
            Nav(Two, new(60000, 45000, 0));
            Nav(Three, new(90000, 40000, 0));
            Fly(s_start);
            Ship(0);
            Routes.Choose(Beta);
        }

        public void Dispose() => World.Dispose();

        public void Nav(uint id, Vector3 at, int kind = 1)
        {
            var nav = World.AddObject(id, 0x25, at, "Nav " + id);
            EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(nav.Address, true), 30000f, 1, kind, 0);
        }

        public void Fly(Vector3 to) => NextOwnWorld.Place(World.Client.GetPlayerObject()!, to);

        public EnbSavedRoute Save(params uint[] ids)
        {
            var route = Saved.Make(Alpha, ids, "Round")!;
            Saved.Book.Add(route);
            return route;
        }

        public void Ship(int state)
        {
            var ship = (EnbNext.Net7.Retail.EnbShipAuxData*)World.Client.GetPlayerObject()!.AuxDataTree;
            NextOwnWorld.Set(&ship->PrivateWarpState, state);
            NextOwnWorld.Set(&ship->WarpAvailable, 2);
            NextOwnWorld.Set(&ship->MaxSpeed, 100f);
        }

        public void Energy(float part) => SetEnergy(World.Client.GetPlayerObject()!, part);

        public void Target(uint id)
        {
            World.Shown.ShownTarget = id == 0 ? null : World.Client.FindClientObjectByObjectId(id);
            World.Radar.SetTarget(World.Shown.ShownTarget);
            World.Client.Targeting12A4!.IsPending10 = false;
        }

        public void Frame(uint milliseconds = 16)
        {
            World.Client.FrameTime += milliseconds;
            Routes.Step();
            Pilot.Step();
        }

        /// <summary>The points of each warp that was sent since the last time.</summary>
        public string[] Warps() => [.. World.TakeSent().Where(static s => s.StartsWith("9B ")).Select(static s =>
        {
            byte[] bytes = Convert.FromHexString(s[3..]);
            return string.Join(" ", Enumerable.Range(0, BitConverter.ToUInt16(bytes, 4)).Select(i => BitConverter.ToUInt32(bytes, 6 + i * 4)));
        })];

        /// <summary>The autopilot is started, and the server names the gate as the target.</summary>
        public void Start(uint wait = 16)
        {
            Routes.Step();
            Assert.True(Pilot.Start());
            Frame();
            Target(Out);
            Frame(wait);
        }

        public void Say(int kind, string text)
        {
            fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) ((IEnbOwnPilot)Pilot).ServerSaid(kind, EnbGadget.TextOf(bytes));
        }

        /// <summary>It warps, and the ship heads for that point of the list now.</summary>
        public void Pass(uint index)
        {
            Ship(2);
            World.Radar.PassWarpPoint(index);
            Frame();
        }
    }

    [Fact]
    public void ASavedRouteIsFlown()
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        Assert.Equal(["31 32 33 81"], f.Warps());
        Assert.Equal("19 Autopilot: flying your route \"Round\".", Assert.Single(f.Lines));
        Assert.Equal(["Autopilot: a saved route, 4 points sent"], f.Log);
        f.Ship(1);
        f.Frame();
        foreach (uint index in new uint[] { 1, 2, 3 })
        {
            f.Target(index == 3 ? Out : One + index); // the server names each point
            f.Pass(index);
            f.Frame(EnbNextAutopilot.AnswerTime + 1);
        }

        f.Pass(uint.MaxValue);
        f.Ship(0);
        f.Fly(new(118000, 0, 0));
        f.Target(Out);
        f.Frame();
        f.World.Client.VerbsNow = [EnbVerbs.Gate];
        f.Frame();
        Assert.True(f.Pilot.IsOn && f.Pilot.IsLeaving);
        Assert.Empty(f.Warps());
        Assert.Single(f.Lines);
    }

    /// <summary>The same route the other way round, from the gate it ends at.</summary>
    [Fact]
    public void ItIsFlownBackToo()
    {
        using var f = new Flight();
        f.Save(One, Two, Three, Out);
        f.World.Remove(In);
        f.World.Remove(Out);
        f.World.AddGate(In, "Gate to Beta");
        f.World.AddGate(Out, "Gate to Gamma", new(120000, 0, 0));
        f.Fly(new(118000, 0, 0));
        f.Routes.Step();
        Assert.True(f.Pilot.Start());
        f.Frame();
        f.Target(In);
        f.Frame();
        Assert.Equal(["33 32 31 80"], f.Warps());
    }

    /// <summary>Where no saved route fits, and without the option, the same is sent as ever, at the same time and without a word.</summary>
    [Theory]
    [InlineData("nothing saved"), InlineData("another gate"), InlineData("the middle"), InlineData("another exit"), InlineData("a round"), InlineData("the option"), InlineData("none kept")]
    public void ElseItIsAsEver(string how)
    {
        string[] Sent(bool with)
        {
            using var f = new Flight();
            if (how == "another gate") f.Fly(new(0, -88000, 0));
            if (how == "the middle") f.Fly(new(60000, 0, 0));
            if (with)
            {
                if (how == "another exit") f.Save(One, Station);
                else if (how == "a round") f.Save(In, Two, In);
                else if (how != "nothing saved")
                {
                    f.Fly(s_start);
                    f.Save(One, Two, Three);
                    if (how == "another gate") f.Fly(new(0, -88000, 0));
                    if (how == "the middle") f.Fly(new(60000, 0, 0));
                }
                if (how == "the option") f.Pilot.PrefersSavedRoutes = false;
                if (how == "none kept") f.Saved.Book.Load(null);
            }

            f.Start();
            Assert.Empty(f.Lines);
            return f.Warps();
        }

        Assert.Single(Sent(false));
        Assert.Equal(Sent(false), Sent(true));
    }

    /// <summary>A nav that the one who flies does not know: it is waited for a moment, for it may still come, and then the client's own way is flown, with a word.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void ANavThatIsNotKnown(bool comes)
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.World.Remove(Two);
        f.Start();
        for (int i = 0; i < 10; i++) f.Frame(100);
        Assert.Empty(f.Warps());
        Assert.Empty(f.Lines);
        if (comes) f.Nav(Two, new(60000, 45000, 0));
        f.Frame(EnbNextAutopilot.NavTime);
        string warp = Assert.Single(f.Warps());
        string line = Assert.Single(f.Lines);
        if (comes) Assert.Equal(("31 32 33 81", true), (warp, line.Contains("flying your route \"Round\"")));
        else Assert.Equal((true, true), (!warp.StartsWith("31 32 33"), line.Contains("\"Round\" has a nav this character does not know yet")));
    }

    /// <summary>Navs that become known during the flight change nothing: nothing is sent, nothing is said, and it flies on.</summary>
    [Fact]
    public void WhatIsFoundOnTheWayDoesNotDisturbIt()
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        f.World.TakeSent();
        f.Lines.Clear();
        f.Pass(1);
        for (uint id = 200; id < 230; id++)
        {
            f.Nav(id, new(id * 400f, 20000, 0), id % 3 == 0 ? 2 : 1);
            f.Frame(100);
        }

        f.World.Remove(Three); // and one that goes
        f.Pass(2);
        f.Frame(5000);
        Assert.True(f.Pilot.IsOn);
        Assert.Empty(f.World.TakeSent());
        Assert.Empty(f.Lines);
    }

    /// <summary>The server refuses the way with a line of its own, or nothing comes of it: once the client's own way, and never a second time while the first could still begin.</summary>
    [Theory]
    [InlineData("!Target too close for warp drive."), InlineData(null)]
    public void AWayThatIsNotTaken(string? refusal)
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        Assert.Equal(["31 32 33 81"], f.Warps());
        f.Lines.Clear();
        if (refusal != null) f.Say(17, refusal);
        else
        {
            while (f.World.Client.FrameTime % 100 != 0) f.World.Client.FrameTime++;
            for (int i = 0; i < EnbNextAutopilot.AnswerTime / 100 - 1; i++) f.Frame(100);
            Assert.Empty(f.World.TakeSent());
            f.Frame(200);
        }

        Assert.Contains("the server did not take your route \"Round\"", Assert.Single(f.Lines));
        f.Frame();
        f.Target(Out);
        f.Frame();
        string own = Assert.Single(f.Warps());
        Assert.NotEqual("31 32 33 81", own);
        for (int i = 0; i < 100; i++) f.Frame(100);
        Assert.Empty(f.Warps());
        Assert.True(f.Pilot.IsOn);
    }

    private static EnbNextWarpPlan Pick(Flight f, EnbWarpKind kind)
    {
        foreach (uint id in new[] { One, Two, Three }) EnbStarMapObjectPresentation.FindOrCreate(f.World.Client.FindClientObjectByObjectId(id)!, true);
        return f.World.Client.OwnWarpPlan = new(f.World.Client, new(), static () => Alpha) { Kind = kind };
    }

    private const string NotTaken = "19 Autopilot: the server did not take the \"Grand tour\" route. Taking the game's own way.";

    /// <summary>The same for a way of the kind the player has chosen on the map: once in a sector, and a saved route goes before it.</summary>
    [Theory]
    [InlineData("!Target too close for warp drive."), InlineData(null)]
    public void APickedWayThatIsNotTaken(string? refusal)
    {
        using var f = new Flight();
        var plan = Pick(f, EnbWarpKind.GrandTour);
        void Refuse()
        {
            if (refusal != null) f.Say(17, refusal);
            else
            {
                for (int i = 0; i < EnbNextAutopilot.AnswerTime / 100 - 1; i++) f.Frame(100);
                Assert.Empty(f.World.TakeSent());
                f.Frame(300);
            }
        }

        f.Start();
        Assert.Equal(["31 32 33 81"], f.Warps());
        Assert.Empty(f.Lines);
        Refuse();
        Assert.Equal([NotTaken], f.Lines);
        f.Frame();
        f.Target(Out);
        f.Frame();
        string own = Assert.Single(f.Warps());
        Assert.NotEqual("31 32 33 81", own);
        Assert.True(plan.IsLeft && !plan.IsSent && f.Pilot.IsOn);
        Refuse();
        for (int i = 0; i < 100; i++) f.Frame(100);
        Assert.Empty(f.Warps());
        Assert.Single(f.Lines);

        // With the pilot off the player's own warps are of his kind again; started again it is tried again.
        f.Pilot.Stop();
        f.Lines.Clear();
        plan.Step();
        Assert.False(plan.IsLeft);
        f.Start();
        Assert.Equal(["31 32 33 81"], f.Warps());

        // One that begins is flown without a word.
        f.Ship(2);
        for (int i = 0; i < 100; i++) f.Frame(100);
        Assert.Empty(f.Lines);

        f.Pilot.Stop();
        f.Ship(0);
        f.Save(One, Two, Three);
        f.World.TakeSent();
        f.Start();
        Assert.Equal(["31 32 33 81"], f.Warps());
        Assert.False(plan.IsSent);
    }

    /// <summary>A tour goes past a station too. When the server does not take that, it is tried once without, and only then it is the game's own way, with the line.</summary>
    [Fact]
    public void ATourIsTriedWithoutStationsFirst()
    {
        using var f = new Flight();
        var plan = Pick(f, EnbWarpKind.GrandTour);
        EnbStarMapObjectPresentation.FindOrCreate(f.World.Client.FindClientObjectByObjectId(Station)!, true);
        string Next()
        {
            f.Say(17, "!Target too close for warp drive.");
            f.Frame();
            f.Target(Out);
            f.Frame();
            return Assert.Single(f.Warps());
        }

        f.Start();
        Assert.Contains("82", Assert.Single(f.Warps()));
        Assert.Equal("31 32 33 81", Next());
        Assert.Empty(f.Lines);
        Assert.NotEqual("31 32 33 81", Next());
        Assert.Equal([NotTaken], f.Lines);
        Assert.True(plan.IsLeft);
        f.Pilot.Stop();
        plan.Step();
        f.Start();
        Assert.Contains("82", Assert.Single(f.Warps()));
    }

    /// <summary>With a nav to avoid on the client's own way: each refused way is another one, and the one that goes close to it at last is never flown without a word.</summary>
    [Theory]
    [InlineData(EnbWarpKind.Default), InlineData(EnbWarpKind.GrandTour), InlineData(EnbWarpKind.Direct), InlineData(EnbWarpKind.Scenic)]
    public void WhatIsAvoidedIsNotForgottenAfterARefusal(EnbWarpKind kind)
    {
        using var f = new Flight();
        var plan = Pick(f, kind);
        var bad = new Vector3(60000, 1000, 0);
        plan.Avoided.Toggle(Alpha, new(99, "", bad));
        List<string> sent = [];
        bool hasSaid = false;
        f.Start();
        for (int i = 0; i < 6; i++)
        {
            string[] now = f.Warps();
            if (now.Length == 0) break;
            string way = Assert.Single(now);
            Assert.DoesNotContain(way, sent);
            sent.Add(way);
            var before = s_start;
            bool isClose = false;
            foreach (string id in way.Split(' '))
            {
                var next = f.World.Client.FindClientObjectByObjectId(uint.Parse(id))!.GetPosition();
                isClose |= EnbWarpBerth.DistanceTo(before, next, bad) < EnbWarpPlanner.Berth;
                before = next;
            }

            Assert.Equal(isClose && !hasSaid, f.Lines.Remove("19 " + EnbNextWarpPlan.ClosePass)); // once in a sector
            hasSaid |= isClose;
            f.Say(17, "!Target too close for warp drive.");
            f.Frame();
            f.Target(Out);
            f.Frame();
        }

        Assert.InRange(sent.Count, kind == EnbWarpKind.Direct ? 2 : 1, 3);
        Assert.DoesNotContain(f.Lines, static l => l.Contains("\"Default\""));
        Assert.True(f.Lines.Count(static l => l.Contains("did not take")) == (kind == EnbWarpKind.Default ? 0 : 1), string.Join("\n", f.Lines) + "\n" + string.Join("\n", sent));
    }

    /// <summary>It begins late, but it begins: nothing else is sent.</summary>
    [Fact]
    public void ASlowStartIsWaitedFor()
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        f.Warps();
        f.Frame(EnbNextAutopilot.AnswerTime - 100);
        f.Ship(1);
        for (int i = 0; i < 50; i++) f.Frame(200);
        Assert.Empty(f.World.TakeSent());
        Assert.Single(f.Lines);
    }

    private const string OutOfEnergy = "'Can't engage warp now - out of energy.";

    /// <summary>The server refuses a warp for want of energy: the same one is sent again when there is clearly enough, with a saved route and without.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void WithoutEnergyItGoesOnWhenItIsBack(bool saved)
    {
        using var f = new Flight();
        if (saved) f.Save(One, Two, Three);
        f.Energy(.05f);
        f.Start();
        string warp = Assert.Single(f.Warps());
        Assert.Equal(saved, warp == "31 32 33 81");
        f.Lines.Clear();
        f.Say(17, OutOfEnergy);
        f.Energy(.29f);
        for (int i = 0; i < 300; i++) f.Frame(100);
        Assert.Empty(f.World.TakeSent());
        Assert.Equal(["19 Autopilot waits: your ship has not enough energy for the warp yet."], f.Lines);
        f.Say(17, "Your cargo hold is full."); // what else the server says does not end the waiting
        f.Energy(.31f);
        f.Frame();
        Assert.Equal([warp], f.Warps());

        // Refused once more: it was not enough for this ship.
        f.Say(17, OutOfEnergy);
        f.Energy(.5f);
        f.Frame(5000);
        Assert.Empty(f.Warps());
        f.Energy(.52f);
        f.Frame();
        Assert.Equal([warp], f.Warps());

        // With nearly all of it: then it is not the want of it, and the player has to look.
        f.Energy(.9f);
        f.Say(17, OutOfEnergy);
        f.Energy(1f);
        for (int i = 0; i < 900; i++) f.Frame(100);
        Assert.Empty(f.Warps());
        Assert.True(f.Pilot.IsOn);
    }

    [Fact]
    public void ItDoesNotWaitForEnergyForEver()
    {
        using var f = new Flight();
        f.Energy(.05f);
        f.Start();
        f.Warps();
        f.Say(17, OutOfEnergy);
        f.Lines.Clear();
        for (int i = 0; i < 590; i++) f.Frame(100);
        Assert.True(f.Pilot.IsOn);
        for (int i = 0; i < 20; i++) f.Frame(100);
        Assert.Equal((false, "Out of energy"), (f.Pilot.IsOn, f.Pilot.StopReason));
        Assert.Equal(["19 Autopilot waits: your ship has not enough energy for the warp yet.", "19 Autopilot stopped: your ship does not get enough energy for the warp."], f.Lines);

        // The player ends it himself: nothing comes after it.
        f.Start();
        f.Warps();
        f.Say(17, OutOfEnergy);
        f.Frame();
        f.Pilot.Stop();
        f.Energy(1f);
        for (int i = 0; i < 100; i++) f.Frame(100);
        Assert.Empty(f.Warps());
    }

    /// <summary>How much it has is not known: it waits for the player.</summary>
    [Fact]
    public void WhereTheEnergyIsNotKnownNothingIsSentAgain()
    {
        using var f = new Flight();
        f.Start();
        f.Warps();
        f.Say(17, OutOfEnergy);
        for (int i = 0; i < 900; i++) f.Frame(100);
        Assert.Empty(f.Warps());
        Assert.True(f.Pilot.IsOn);
    }

    /// <summary>The player stops it half way, or its button: it ends as ever, and started again in this sector it flies the rest.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void AfterAStopTheRestIsFlown(bool byWarp)
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        f.Pass(1);
        f.Target(Two);
        f.World.TakeSent();
        if (byWarp) Assert.False(((IEnbOwnPilot)f.Pilot).WarpPressed()); // the button ends the warp
        else f.Pilot.Stop();
        Assert.False(f.Pilot.IsOn);
        f.Ship(0);
        f.World.Radar.PassWarpPoint(uint.MaxValue);
        f.Fly(new(45000, 42000, 0));
        for (int i = 0; i < 20; i++) f.Frame(500);
        f.World.TakeSent();
        f.Start();
        Assert.Equal(["32 33 81"], f.Warps());

        // At the next nav itself: that one is too close.
        f.Pilot.Stop();
        f.Ship(0);
        f.Fly(new(58000, 45000, 0));
        f.World.TakeSent();
        f.Start();
        Assert.Equal(["33 81"], f.Warps());
    }

    /// <summary>The rest is only for the stay in which it was flown: who docks, lands, jumps or warps by himself in between starts afresh, as if there were none.</summary>
    [Theory]
    [InlineData("a jump"), InlineData("a landing"), InlineData("a warp by hand")]
    public void TheRestEndsWith(string what)
    {
        string[] Sent(bool saved)
        {
            using var f = new Flight();
            if (saved) f.Save(One, Two, Three);
            f.Start();
            f.Pass(1);
            f.Pilot.Stop();
            f.Ship(0);
            f.World.Radar.PassWarpPoint(uint.MaxValue);
            f.Frame();
            if (what == "a jump") f.World.Client.IsLoading = true;
            if (what == "a landing") f.World.Client.PutMode(1);
            if (what == "a warp by hand") foreach (uint index in new uint[] { 1, 2, uint.MaxValue }) f.Pass(index);
            f.Frame();
            f.World.Client.IsLoading = false;
            f.World.Client.PutMode(0);
            f.Ship(0);
            f.Fly(what == "a warp by hand" ? new(45000, 42000, 0) : new(0, -88000, 0));
            f.Frame();
            f.World.TakeSent();
            f.Lines.Clear();
            f.Start();
            Assert.Empty(f.Lines);
            return f.Warps();
        }

        Assert.Single(Sent(false));
        Assert.Equal(Sent(false), Sent(true));
    }

    /// <summary>A line about something else is no answer to the warp, which may still begin.</summary>
    [Fact]
    public void AnotherLineIsNoRefusal()
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Start();
        f.Warps();
        f.Say(17, "Your cargo hold is full.");
        for (int i = 0; i < 10; i++) f.Frame(100);
        Assert.Empty(f.World.TakeSent());
        Assert.Single(f.Lines);
    }

    /// <summary>Another sector: nothing of the last one is left.</summary>
    [Fact]
    public void TheRestEndsWithTheSector()
    {
        using var f = new Flight();
        f.Save(One, Two, Three);
        f.Routes.Choose(Gamma);
        f.Start();
        f.Pass(1);
        f.Ship(0);
        foreach (uint id in new[] { In, Out }) f.World.Remove(id);
        f.World.SetSector((int)Beta);
        f.World.AddGate(Out, "Gate to Gamma", new(120000, 0, 0));
        f.Fly(new(45000, 42000, 0));
        f.World.TakeSent();
        f.Frame();
        f.Target(Out);
        f.Frame();
        Assert.DoesNotContain("32 33 81", f.Warps());
    }
}
