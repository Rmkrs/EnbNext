using System.Diagnostics;
using System.Numerics;
using EnbNext.App;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>The kinds of way to the player's target: what each picks of the navs, how it stays away from those he avoids, what is kept of that, and that the client's own way is the same as ever where he has chosen nothing.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextWarpPlanTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-avoided-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, true);

    // ---- the places alone

    // As far apart as the navs of a sector are, no two nearer than 5000.
    private static Vector3[] Places(int seed, int count)
    {
        var random = new Random(seed);
        List<Vector3> places = [];
        while (places.Count < count)
        {
            var place = new Vector3(random.Next(-200, 200) * 1000f + random.Next(1000), random.Next(-150, 150) * 1000f, random.Next(-3, 3) * 1000f);
            if (places.TrueForAll(p => Vector3.Distance(p, place) > 5000f)) places.Add(place);
        }

        return [.. places];
    }

    private static readonly Vector3 s_from = new(-210000, 3000, 0), s_to = new(215000, -20000, 0);

    private static double Length(Vector3[] way)
    {
        double sum = 0;
        for (int i = 1; i < way.Length; i++) sum += Vector3.Distance(way[i - 1], way[i]);
        return sum;
    }

    private static Vector3[] Way(EnbWarpPlanner.Plan plan, Vector3[] navs) => [s_from, .. plan.Navs.Select(i => navs[i]), s_to];

    private static float Nearest(Vector3[] way, Vector3 bad)
    {
        float least = float.MaxValue;
        for (int i = 1; i < way.Length; i++) least = Math.Min(least, EnbWarpBerth.DistanceTo(way[i - 1], way[i], bad));
        return least;
    }

    public static TheoryData<int, int> Sectors
    {
        get
        {
            TheoryData<int, int> all = [];
            for (int seed = 1; seed <= 12; seed++) all.Add(seed, 6 + seed * 2);
            return all;
        }
    }

    [Theory]
    [MemberData(nameof(Sectors))]
    public void EachNavOnceAndNoneTooFar(int seed, int count)
    {
        var navs = Places(seed, count);
        var scenic = EnbWarpPlanner.Make(false, s_from, s_to, navs, [], 10000f);
        var tour = EnbWarpPlanner.Make(true, s_from, s_to, navs, [], 10000f);
        Assert.Equal(scenic.Navs.Length, scenic.Navs.Distinct().Count());
        Assert.InRange(Length(Way(scenic, navs)), 0, Vector3.Distance(s_from, s_to) * 1.5 + 1);
        Assert.Equal(Enumerable.Range(0, count).Where(i => Vector3.Distance(navs[i], s_from) > EnbWarpPlanner.AtHand), tour.Navs.Order());
        Assert.True(Vector3.Distance(navs[tour.Navs[0]], s_from) > 10000f);
        Assert.True(tour.Navs.Length >= scenic.Navs.Length && !tour.PassesClose && !scenic.PassesClose);

        // No two legs cross where the other way round would be shorter, and no nav lies better elsewhere.
        foreach (var way in new[] { Way(scenic, navs), Way(tour, navs) })
        {
            double length = Length(way);
            for (int i = 1; i < way.Length - 2; i++)
                for (int j = i + 1; j < way.Length - 1; j++)
                {
                    Vector3[] turned = [.. way[..i], .. way[i..(j + 1)].Reverse(), .. way[(j + 1)..]];
                    Assert.True(Vector3.Distance(turned[1], s_from) <= 10000f || Length(turned) >= length - 3, $"{i} to {j}: {length - Length(turned)}");
                }

            for (int i = 1; i < way.Length - 1; i++)
                for (int k = 1; k < way.Length - 1; k++)
                {
                    Vector3[] rest = [.. way[..i], .. way[(i + 1)..]];
                    Vector3[] moved = [.. rest[..k], way[i], .. rest[k..]];
                    Assert.True(Vector3.Distance(moved[1], s_from) <= 10000f || Length(moved) >= length - 3);
                }
        }

        // The same again is the same.
        Assert.Equal(tour.Navs, EnbWarpPlanner.Make(true, s_from, s_to, navs, [], 10000f).Navs);
    }

    /// <summary>The shortest of all rounds, for so few navs that each can be tried.</summary>
    [Fact]
    public void ATourIsNearlyTheShortest()
    {
        double worst = 0;
        for (int seed = 30; seed < 50; seed++)
        {
            var navs = Places(seed, 8);
            if (navs.Any(static n => Vector3.Distance(n, s_from) <= 10000f)) continue;
            double best = double.MaxValue;
            void Try(List<int> way, double sum, Vector3 at)
            {
                if (sum >= best) return;
                if (way.Count == navs.Length)
                {
                    best = Math.Min(best, sum + Vector3.Distance(at, s_to));
                    return;
                }

                for (int i = 0; i < navs.Length; i++)
                {
                    if (way.Contains(i)) continue;
                    way.Add(i);
                    Try(way, sum + Vector3.Distance(at, navs[i]), navs[i]);
                    way.RemoveAt(way.Count - 1);
                }
            }

            Try([], 0, s_from);
            worst = Math.Max(worst, Length(Way(EnbWarpPlanner.Make(true, s_from, s_to, navs, [], 10000f), navs)) / best);
        }

        Assert.InRange(worst, .999, 1.03);
    }

    [Theory]
    [MemberData(nameof(Sectors))]
    public void ItGoesRoundWhatIsAvoided(int seed, int count)
    {
        var navs = Places(seed, count);
        for (int bad = 0; bad < count; bad++)
        {
            var scenic = EnbWarpPlanner.Make(false, s_from, s_to, navs, [navs[bad]], 10000f);
            var tour = EnbWarpPlanner.Make(true, s_from, s_to, navs, [navs[bad]], 10000f);
            Assert.DoesNotContain(bad, scenic.Navs);
            // The marked one alone is left out.
            Assert.Equal(Enumerable.Range(0, count).Where(i => i != bad && Vector3.Distance(navs[i], s_from) > EnbWarpPlanner.AtHand), tour.Navs.Order());
            Assert.InRange(Length(Way(scenic, navs)), 0, Vector3.Distance(s_from, s_to) * 4 + 1);
            float room = navs.Where((n, i) => i != bad).Append(s_from).Append(s_to).Min(n => Vector3.Distance(n, navs[bad]));
            foreach (var plan in new[] { scenic, tour })
            {
                float far = Nearest(Way(plan, navs), navs[bad]);
                if (room * .9f >= EnbWarpPlanner.Berth) Assert.True(far >= EnbWarpPlanner.Berth / 4, far.ToString());
                if (far >= EnbWarpPlanner.Berth) Assert.False(plan.PassesClose);
            }
        }
    }

    [Fact]
    public void WhereThereIsNoRoomItSaysSo()
    {
        Vector3 from = default, to = new(200000, 0, 0), bad = new(100000, 1000, 0);
        // Nothing but the straight way, over it.
        Assert.True(EnbWarpPlanner.Make(false, from, to, [bad], [bad], 10000f) is { PassesClose: true, Navs.Length: 0 });
        // A nav beside it gives a way round, as far as is wished.
        Assert.Equal([1], EnbWarpPlanner.Make(false, from, to, [bad, new(100000, 50000, 0)], [bad], 10000f).Navs);
        // One that lies nearer to it than that is flown to all the same.
        var plan = EnbWarpPlanner.Make(true, from, to, [bad, new(100000, 13000, 0)], [bad], 10000f);
        Assert.Equal([1], plan.Navs);
        Assert.True(plan.PassesClose); // and it is said
        // Long is no matter; only beyond all sense it is past it, and it is said; over what else lies along the way.
        Assert.Equal([1], EnbWarpPlanner.Make(false, from, to, [bad, new(100000, 300000, 0)], [bad], 10000f).Navs);
        Assert.Equal([1], EnbWarpPlanner.Round(false, from, to, [bad, new(100000, 300000, 0)], [bad], 10000f)!);
        Assert.Null(EnbWarpPlanner.Round(false, from, to, [bad, new(100000, 450000, 0)], [bad], 10000f));
        plan = EnbWarpPlanner.Make(false, from, to, [bad, new(100000, 450000, 0), new(160000, 2000, 0)], [bad], 10000f);
        Assert.Equal([2], plan.Navs);
        Assert.True(plan.PassesClose);
        // What the player has chosen as the end is his own choice, and so is where he is.
        Assert.False(EnbWarpPlanner.Make(false, from, to, [], [to + new Vector3(3000, 0, 0)], 10000f).PassesClose);
        Assert.False(EnbWarpPlanner.Make(false, from, to, [], [from + new Vector3(-3000, 0, 0)], 10000f).PassesClose);
    }

    /// <summary>What is too close to begin with comes later; the one where the ship is has been seen.</summary>
    [Fact]
    public void ATourHasTheNavsNearTheShipToo()
    {
        Vector3[] navs = [s_from + new Vector3(3000, 0, 0), s_from + new Vector3(0, 4000, 0), s_from + new Vector3(8000, 2000, 0), new(-100000, 0, 0), new(100000, 0, 0)];
        int[] tour = EnbWarpPlanner.Make(true, s_from, s_to, navs, [], 10000f).Navs;
        Assert.Equal([1, 2, 3, 4], tour.Order());
        Assert.True(tour[0] > 2);
        Assert.Equal([3, 4], EnbWarpPlanner.Make(false, s_from, s_to, navs, [], 10000f).Navs);
        // Nothing else to begin with: the target alone.
        Assert.Empty(EnbWarpPlanner.Make(true, s_from, s_to, navs[..3], [], 10000f).Navs);
    }

    [Fact]
    public void OddPlacesAreLeftOut()
    {
        Vector3[] navs = [new(float.NaN, 0, 0), new(0, 0, float.PositiveInfinity), new(1000, 4000, 0), new(1000, 4050, 0), s_from + new Vector3(5000, 0, 0), s_to];
        Assert.Equal([2, 4], EnbWarpPlanner.Make(true, s_from, s_to, navs, [], 10000f).Navs);
        Assert.Empty(EnbWarpPlanner.Make(true, s_from, s_to, [], [], 10000f).Navs);
        var many = Places(7, 90);
        Assert.Equal(EnbWarpPlanner.Most - 1, EnbWarpPlanner.Make(true, s_from, s_to, many, [], 10000f).Navs.Length);
    }

    /// <summary>It is made when the target changes and when the warp begins, in a frame like any other.</summary>
    [Fact]
    public void SixtyNavsAreQuick()
    {
        var navs = Places(5, 60);
        double best = double.MaxValue;
        for (int i = 0; i < 40; i++)
        {
            long start = Stopwatch.GetTimestamp();
            EnbWarpPlanner.Make(true, s_from, s_to, navs, [navs[i]], 10000f);
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        Assert.InRange(best, 0, 8);
    }

    /// <summary>The worst there is: many navs, several avoided, and no way round them. All of it is one frame's.</summary>
    [Theory]
    [InlineData(EnbWarpKind.Default), InlineData(EnbWarpKind.Scenic), InlineData(EnbWarpKind.GrandTour)]
    public void WithoutAWayRoundItIsQuickToo(EnbWarpKind kind)
    {
        using var t = new Table(5, 60);
        t.Plan.Kind = kind;
        // Round the ship, and no gap as wide as the least that is asked.
        for (int i = 0; i < 14; i++) t.Plan.Avoided.Toggle(7, new((uint)(900 + i), "", s_from + new Vector3(15000 * MathF.Cos(i * MathF.Tau / 14), 15000 * MathF.Sin(i * MathF.Tau / 14), 0)));
        double best = double.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            long start = Stopwatch.GetTimestamp();
            t.Warp(Gate);
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        Assert.InRange(best, 0, 15);
    }

    // ---- on the client

    private const uint Gate = 21, Rock = 40;

    private sealed class Table : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbNextPlay Play;
        public NextOwnWorld.SClient Client => World.Client;
        public EnbNextWarpPlan Plan => Play.WarpPlan;
        public readonly Vector3[] Navs;

        public Table(int seed, int count) : this(Places(seed, count), s_from, s_to) { }

        public Table(Vector3[] navs, Vector3 from, Vector3 to)
        {
            Play = new(Client);
            World.SetSector(7);
            Navs = navs;
            for (int i = 0; i < navs.Length; i++) Add((uint)(100 + i), 0x25, Navs[i], i % 4 == 3 ? 2 : 1);
            Add(Gate, 0xB, to, 2);
            World.AddObject(Rock, 0x26, new(5000, 5000, 0));
            NextOwnWorld.Place(Client.GetPlayerObject()!, from);
            Client.PutMode(0);
        }

        public void Add(uint id, byte type, Vector3 at, int kind)
        {
            var nav = World.AddObject(id, type, at, "Nav " + id);
            NextOwnWorld.Navigate(nav);
            EnbStarMapObjectPresentation.FindOrCreate(nav, true); // the star map knows it
            EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(nav.Address, true), 15000f + id % 5 * 20000f, 1, kind, 0);
        }

        public uint[] Shown => [.. World.Radar.Shown3C.List.Ids.Entries];

        public uint[] Warp(uint to)
        {
            Target(to);
            Assert.True(World.Radar.PrepareWarp(true));
            return [.. World.Radar.Warp40.List.Ids.Entries];
        }

        public void Target(uint to)
        {
            World.Radar.SetTarget(null);
            World.Radar.SetTarget(Client.FindClientObjectByObjectId(to));
            Client.Targeting12A4!.IsPending10 = false;
        }

        public void Fly(int state) => NextOwnWorld.Set(&((Retail.EnbShipAuxData*)Client.GetShipObject()!.AuxDataTree)->PrivateWarpState, state);
        public void Dispose() => World.Dispose();
    }

    /// <summary>Nothing chosen and nothing marked: the client's own way, point for point.</summary>
    [Theory]
    [InlineData(3, 14), InlineData(4, 22), InlineData(8, 30)]
    public void AtFirstItIsTheClientsOwnWay(int seed, int count)
    {
        using var t = new Table(seed, count);
        foreach (uint to in new[] { Gate, 100u, 103u, (uint)(99 + count), Rock })
        {
            var now = t.Warp(to);
            var shown = t.Shown;
            t.Client.OwnWarpPlan = null;
            Assert.Equal(t.Warp(to), now);
            Assert.Equal(t.Shown, shown);
            t.Client.OwnWarpPlan = t.Plan;
            Assert.False(t.Plan.IsSent);
        }

        // A mark in another sector, and one that no way comes near, change nothing.
        var before = t.Warp(Gate);
        t.Plan.Avoided.Toggle(8, new(100, "", t.Navs[0]));
        Assert.Equal(before, t.Warp(Gate));
        t.Plan.Avoided.Toggle(7, new(1, "", new(0, 900000, 0)));
        Assert.Equal(before, t.Warp(Gate));
        Assert.False(t.Plan.IsSent); // it is the client's own all the same
        Assert.Empty(t.Client.Lines);
    }

    [Fact]
    public void EachKindMakesItsWay()
    {
        using var t = new Table(4, 22);
        t.Plan.Kind = EnbWarpKind.Direct;
        Assert.Equal([Gate], t.Warp(Gate));
        t.Plan.Kind = EnbWarpKind.Scenic;
        uint[] scenic = t.Warp(Gate);
        Assert.Equal(scenic, t.Shown); // what the map shows is what is flown
        t.Plan.Kind = EnbWarpKind.GrandTour;
        uint[] tour = t.Warp(Gate);
        Assert.Equal(Gate, scenic[^1]);
        Assert.Equal(Gate, tour[^1]);
        Assert.True(scenic.Length > 2 && tour.Length > scenic.Length);
        // A scenic way goes only through what the client itself puts on one; a tour through all with a sign, but no planet.
        Assert.All(scenic[..^1], static id => Assert.NotEqual(3u, (id - 100) % 4));
        Assert.Equal(Enumerable.Range(100, 22).Select(static i => (uint)i), tour[..^1].Order());
        t.Add(60, 3, new(9000, 90000, 0), 2);
        Assert.DoesNotContain(60u, t.Warp(Gate));
        Assert.Equal(60u, t.Warp(60)[^1]);
        t.Target(Gate);
        // To what is no nav it is as ever.
        Assert.Equal([Rock], t.Warp(Rock));
        // Of a newer client: as ever.
        t.Plan.Kind = (EnbWarpKind)9;
        Assert.Equal(EnbWarpKind.Default, t.Plan.Kind);

        // Another kind is seen at once.
        t.Target(Gate);
        t.Plan.Kind = EnbWarpKind.GrandTour;
        Assert.Equal(tour, t.Shown);
    }

    /// <summary>After a stop a tour flies what is left, until it is another target or another stay in the sector.</summary>
    [Fact]
    public void AfterAStopATourGoesOn()
    {
        using var t = new Table(4, 22);
        t.Plan.Kind = EnbWarpKind.GrandTour;
        uint[] tour = t.Warp(Gate);
        t.Fly(2);
        t.World.Radar.PassWarpPoint(1);
        t.World.Radar.PassWarpPoint(3);
        Assert.True(t.World.Radar.PrepareWarp(true)); // the button ends it
        t.World.Radar.PassWarpPoint(uint.MaxValue);
        t.Fly(0);
        uint[] rest = t.Warp(Gate);
        Assert.Equal(tour[3..].Order(), rest.Order());
        t.Client.IsLoading = true;
        t.Play.Step();
        t.Client.IsLoading = false;
        Assert.Equal(tour.Order(), t.Warp(Gate).Order());

        t.World.Radar.PassWarpPoint(2);
        t.Warp(100);
        Assert.Equal(tour.Order(), t.Warp(Gate).Order());
    }

    [Theory]
    [InlineData(EnbWarpKind.Default), InlineData(EnbWarpKind.Scenic), InlineData(EnbWarpKind.GrandTour)]
    public void AMarkedNavIsLeftOut(EnbWarpKind kind)
    {
        for (int seed = 1; seed < 12; seed++)
        {
            using var t = new Table(seed, 24);
            t.Plan.Kind = kind;
            uint[] way = t.Warp(Gate);
            if (way.Length < 2) continue;
            uint bad = way[way.Length / 2 - (way.Length == 2 ? 1 : 0)];
            t.Plan.Avoided.Toggle(7, new(bad, "", t.Navs[bad - 100]));
            t.Play.Step();
            Assert.DoesNotContain(bad, t.Shown);
            uint[] round = t.Warp(Gate);
            Assert.DoesNotContain(bad, round);
            Assert.Equal((Gate, round.Length), (round[^1], round.Distinct().Count()));
            // To itself it flies, and with the mark off it is as before.
            Assert.Equal(bad, t.Warp(bad)[^1]);
            Assert.False(t.Plan.Avoided.Toggle(7, new(999, "", t.Navs[bad - 100])));
            Assert.Equal(way, t.Warp(Gate));
        }
    }

    /// <summary>It is said once for each warp, when it is sent, and not of a way that is only shown.</summary>
    [Fact]
    public void AWayCloseByIsSaid()
    {
        using var t = new Table([], s_from, s_to);
        t.Plan.Kind = EnbWarpKind.Direct;
        t.Plan.Avoided.Toggle(7, new(1, "", (s_from + s_to) / 2 + new Vector3(0, 3000, 0)));
        t.Target(Gate);
        Assert.Empty(t.Client.Lines);
        for (int i = 1; i <= 2; i++)
        {
            Assert.Equal([Gate], t.Warp(Gate));
            ((IEnbInterfaceClient)t.Client).SendWarp();
            Assert.Equal(Enumerable.Repeat("19 " + EnbNextWarpPlan.ClosePass, i), t.Client.Lines);
        }

        t.Plan.Avoided.Toggle(7, new(1, "", (s_from + s_to) / 2 + new Vector3(0, 3000, 0)));
        t.Plan.Avoided.Toggle(7, new(1, "", (s_from + s_to) / 2 + new Vector3(0, 21000, 0)));
        t.Warp(Gate);
        ((IEnbInterfaceClient)t.Client).SendWarp();
        Assert.Equal(2, t.Client.Lines.Count);
    }

    // A sector with both gates nearly above each other on the map and nothing between them; the navs lie at both sides and one by the upper gate. All at heights of their own.
    private static readonly Vector3 s_lower = new(4000, -170000, 9000), s_upper = new(-6000, 175000, -14000);
    private static readonly Vector3[] s_sides =
    [
        new(-62000, -120000, 3000), new(-88000, -46000, -5000), new(-95000, 31000, 12000), new(-59000, 104000, 2000),
        new(58000, -98000, -7000), new(91000, -20000, 1000), new(84000, 66000, -3000), new(31000, 150000, 4000),
    ];

    private static EnbMapNote Well(Table t)
    {
        t.Play.Waypoints.Take(new(MapMarkers: true));
        return t.Play.Waypoints.Book.Add(7, "Here", new(-1000, 0, 0), "Well");
    }

    private static float NearestTo(Table t, uint[] way, Vector3 from, EnbAvoidedPlace place)
    {
        float least = float.MaxValue;
        foreach (uint id in way)
        {
            var to = t.Client.FindClientObjectByObjectId(id)!.GetPosition();
            least = Math.Min(least, EnbWarpBerth.DistanceTo(from, to, place));
            from = to;
        }

        return least;
    }

    /// <summary>A marker where no nav is: every kind goes round it, by the navs at a side.</summary>
    [Theory]
    [InlineData(EnbWarpKind.Default), InlineData(EnbWarpKind.Direct), InlineData(EnbWarpKind.Scenic), InlineData(EnbWarpKind.GrandTour)]
    public void AMarkerBetweenTheGatesIsFlownRound(EnbWarpKind kind)
    {
        using var t = new Table(s_sides, s_lower, s_upper);
        var book = t.Play.Waypoints.Book;
        t.Plan.Kind = kind;
        uint[] before = t.Warp(Gate);
        var note = Well(t);
        var well = new EnbAvoidedPlace(note.Position, true);
        Assert.Equal(before, t.Warp(Gate)); // only a marker
        if (kind == EnbWarpKind.Direct) Assert.InRange(NearestTo(t, before, s_lower, well), 0, EnbWarpPlanner.AtHand);

        book.Update(note with { Avoid = true });
        t.Play.Step();
        uint[] shown = t.Shown, round = t.Warp(Gate);
        Assert.Equal(round, shown);
        ((IEnbInterfaceClient)t.Client).SendWarp();
        Assert.True(round.Length > 1 && round[^1] == Gate);
        if (kind == EnbWarpKind.Direct) Assert.Equal(2, round.Length); // over one nav
        Assert.InRange(NearestTo(t, round, s_lower, well), EnbWarpPlanner.Berth, float.MaxValue);
        Assert.Empty(t.Client.Lines);

        // With another name it is still avoided, and with the markers not shown too; deleted it is gone.
        book.Update(book.Notes[0] with { Name = "Pirates", Color = "FF0000" });
        Assert.Equal(round, t.Warp(Gate));
        t.Play.Waypoints.Take(new());
        Assert.Equal(round, t.Warp(Gate));
        book.Remove(note.Id);
        t.Play.Step();
        Assert.Equal(before, t.Shown);
        Assert.Equal(before, t.Warp(Gate));
    }

    /// <summary>A nav within the circle of the marker is left out like a marked one, unless it is where he wants to go.</summary>
    [Theory]
    [InlineData(EnbWarpKind.Default), InlineData(EnbWarpKind.Scenic), InlineData(EnbWarpKind.GrandTour)]
    public void ANavBesideTheMarkerIsLeftOut(EnbWarpKind kind)
    {
        using var t = new Table([.. s_sides, new(-1000, 3000, 2000)], s_lower, s_upper);
        t.Plan.Kind = kind;
        var note = Well(t);
        t.Play.Waypoints.Book.Update(note with { Avoid = true });
        uint[] round = t.Warp(Gate);
        Assert.DoesNotContain(108u, round);
        Assert.InRange(NearestTo(t, round, s_lower, new(note.Position, true)), EnbWarpPlanner.Berth, float.MaxValue);
        Assert.Equal(108u, t.Warp(108)[^1]);
    }

    /// <summary>A saved route, which the autopilot sends, and one he has just put together are flown as they are; the line comes all the same.</summary>
    [Fact]
    public void AWayOfHisOwnIsSaidToo()
    {
        using var t = new Table(s_sides, s_lower, s_upper);
        var note = Well(t);
        t.Play.Waypoints.Book.Update(note with { Avoid = true });
        t.Target(Gate);
        void Send(string? words)
        {
            t.Client.Lines.Clear();
            ((IEnbInterfaceClient)t.Client).SendWarp();
            Assert.Equal(words is null ? [] : ["19 " + words], t.Client.Lines);
        }

        t.World.Radar.TakeWay([Gate]);
        Send(EnbNextWarpPlan.CloseMarker);
        t.World.Radar.TakeWay([100, 101, 102, 103, Gate]);
        Send(null);
        t.Plan.Avoided.Toggle(7, new(101, "", s_sides[1]));
        t.World.Radar.TakeWay([100, 101, 102, 103, Gate]);
        Send(EnbNextWarpPlan.ClosePass);
        foreach (uint id in new uint[] { 100, 101, 102 }) t.Play.WarpRoute.Click(t.Client.FindClientObjectByObjectId(id)!);
        t.Target(102);
        Assert.True(t.World.Radar.PrepareWarp(true));
        Assert.Equal([100, 101, 102], t.World.Radar.Warp40.List.Ids.Entries.ToArray());
        Send(EnbNextWarpPlan.ClosePass);
    }

    /// <summary>A small sector, in which the way round is about half as far again as the straight one: in both directions, for each kind, and by the size of the circle.</summary>
    [Theory]
    [InlineData(EnbWarpKind.Default, true), InlineData(EnbWarpKind.Default, false), InlineData(EnbWarpKind.Direct, true), InlineData(EnbWarpKind.Direct, false)]
    [InlineData(EnbWarpKind.Scenic, true), InlineData(EnbWarpKind.Scenic, false), InlineData(EnbWarpKind.GrandTour, true), InlineData(EnbWarpKind.GrandTour, false)]
    public void ALongWayRoundIsFlown(EnbWarpKind kind, bool down)
    {
        Vector3 upper = new(4000, 30000, 2000), lower = new(0, -32000, -1000);
        Vector3[] navs = [new(34000, -2000, 500), new(25000, -21000, 0), new(-34000, 3000, 0), new(5000, 45000, 0), new(-30000, 17000, 900), new(-27000, -22000, 0)];
        var (from, to) = down ? (upper, lower) : (lower, upper);
        foreach (float range in new[] { 0f, 30000f, 400000f })
        {
            using var t = new Table(navs, from, to);
            typeof(EnbRadarSystem).GetProperty(nameof(EnbRadarSystem.ScanRange44))!.SetValue(t.World.Radar, range);
            t.Plan.Kind = kind;
            var note = t.Play.Waypoints.Book.Add(7, "Here", default, "Well");
            t.Play.Waypoints.Book.Update(note with { Avoid = true });
            uint[] round = t.Warp(Gate);
            ((IEnbInterfaceClient)t.Client).SendWarp();
            Assert.InRange(NearestTo(t, round, from, new(default, true)), EnbWarpPlanner.Berth, float.MaxValue);
            Assert.Empty(t.Client.Lines);
            if (kind == EnbWarpKind.Direct) Assert.Equal([100u, Gate], round);

            // Beside the straight leg, about 7000 from it: a small circle is not in the way, a larger one is.
            t.Play.Waypoints.Book.Update(t.Play.Waypoints.Book.Notes[0] with { Position = new(9000, 0, 0), AvoidSize = 5000 });
            if (kind == EnbWarpKind.Direct) Assert.Equal([Gate], t.Warp(Gate));
            t.Play.Waypoints.Book.Update(t.Play.Waypoints.Book.Notes[0] with { AvoidSize = 12000 });
            Assert.InRange(NearestTo(t, t.Warp(Gate), from, new(new(9000, 0, 0), true)), 12000, float.MaxValue);
        }
    }

    /// <summary>The client's own way when it can see from gate to gate goes straight over it.</summary>
    [Fact]
    public void TheClientsOwnWayGoesRoundItToo()
    {
        using var t = new Table(s_sides, s_lower, s_upper);
        typeof(EnbRadarSystem).GetProperty(nameof(EnbRadarSystem.ScanRange44))!.SetValue(t.World.Radar, 400000f);
        Assert.Equal([Gate], t.Warp(Gate));
        var note = Well(t);
        t.Play.Waypoints.Book.Update(note with { Avoid = true });
        uint[] round = t.Warp(Gate);
        Assert.InRange(NearestTo(t, round, s_lower, new(note.Position, true)), EnbWarpPlanner.Berth, float.MaxValue);
        Assert.InRange(round.Length, 2, 4);
    }

    /// <summary>With no nav at a side there is no way round, and it is said.</summary>
    [Fact]
    public void WithoutANavAtASideItIsSaid()
    {
        using var t = new Table([new(-3000, 90000, 0)], s_lower, s_upper);
        var note = Well(t);
        t.Play.Waypoints.Book.Update(note with { Avoid = true });
        Assert.Equal(Gate, t.Warp(Gate)[^1]);
        ((IEnbInterfaceClient)t.Client).SendWarp();
        Assert.Equal(["19 " + EnbNextWarpPlan.CloseMarker], t.Client.Lines);
    }

    /// <summary>How high it lies is not known: a leg that is over it on the map is close to it at any height. A nav has its place in space.</summary>
    [Fact]
    public void AMarkerHasNoHeight()
    {
        Vector3 from = new(-100000, 0, 50000), to = new(100000, 0, 50000), place = new(0, 1000, 0);
        Assert.Equal(1000f, EnbWarpBerth.DistanceTo(from, to, new EnbAvoidedPlace(place, true)), 1f);
        Assert.InRange(EnbWarpBerth.DistanceTo(from, to, place), 50000f, 50100f);
        Assert.Equal(1000f, new EnbAvoidedPlace(place, true).DistanceTo(new(0, 0, 50000)), 1f);
    }

    // ---- what is kept

    /// <summary>It stands with the marker in its file; a file from before has none.</summary>
    [Fact]
    public void AnAvoidedMarkerIsKept()
    {
        var one = new NextMarkerFile(_root, _log.Add);
        var note = one.Book.Add(7, "Here", new(1, 2, 0), "Well");
        // Another client that runs already reads it, and its arrow stays where it points.
        var two = new NextMarkerFile(_root, _log.Add);
        var place = new EnbWaypoint(7, "Here", new(5, 5, 0), "There");
        two.Book.SetActive(place);
        one.Book.SetActive(null);
        one.Book.Update(note with { Avoid = true });
        one.Finish(TimeSpan.FromSeconds(5));
        Assert.False(two.Book.Notes[0].Avoid);
        two.Book.Look!();
        Assert.Equal((true, place), (two.Book.Notes[0].Avoid, two.Book.Active));

        // So does its size.
        one.Book.Update(one.Book.Notes[0] with { AvoidSize = 7000 });
        two.Book.Look!();
        Assert.Equal(7000, two.Book.Notes[0].AvoidSize);

        // The mark of the one and another name of the other go together, and the arrow of each is no change of the other's.
        var other = new EnbWaypoint(7, "Here", new(9, 9, 0), "Elsewhere");
        one.Book.SetActive(other);
        two.Book.Look!();
        two.Book.Update(two.Book.Notes[0] with { Name = "Pirates" });
        Assert.Equal(other, new NextMarkerFile(_root, _log.Add).Book.Active);
        one.Book.Update(one.Book.Notes[0] with { Note = "Do not go there" });
        Assert.True(Assert.Single(new NextMarkerFile(_root, _log.Add).Book.Notes) is { Avoid: true, Name: "Pirates", Note: "Do not go there" });
        one.Book.Update(one.Book.Notes[0] with { Name = "Well" });
        one.Book.SetActive(null);

        // A file that is gone or damaged takes nothing from a client that runs, and it is whole again with the next change.
        string all = Path.Combine(_root, "map-markers.json");
        File.Delete(all);
        two.Book.Look!();
        Assert.True(two.Book.Notes[0].Avoid);
        File.WriteAllText(all, "{ \"Notes\": [ {");
        two.Book.Look!();
        Assert.True(two.Book.Notes[0].Avoid);
        two.Book.Update(two.Book.Notes[0] with { Name = "Well", Note = "" });
        _log.Clear(); // it has told of the damaged one
        var there = Assert.Single(new NextMarkerFile(_root, _log.Add).Book.Notes);
        Assert.True(there.Avoid && there.Name == "Well");
        string file = Path.Combine(_root, "map-markers.json");
        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), ",\\s*\"Avoid\": true", ""));
        Assert.False(Assert.Single(new NextMarkerFile(_root, _log.Add).Book.Notes).Avoid);
        Assert.Empty(_log);
    }

    private readonly List<string> _log = [];
    private NextAvoidedFile Open() => new(_root, _log.Add);

    [Fact]
    public void TheMarksAreKeptForAllClients()
    {
        string file = Path.Combine(_root, "avoided-navs.json");
        NextAvoidedFile one = Open(), two = Open();
        Assert.False(File.Exists(file));
        Assert.True(one.Book.Toggle(7, new(1, "Nav One", new(1, 2, 3))));
        Assert.True(two.Book.Toggle(7, new(2, "Nav Two", new(4000, 5, 6))));
        // The second one had not read the first one's: it does before it marks.
        Assert.Equal(2, Open().Book.Navs.Count);
        one.Book.Look!();
        Assert.True(one.Book.Has(7, new(4000, 5, 6)) && one.Book.Has(7, new(1, 2, 50)) && !one.Book.Has(8, new(1, 2, 3)));
        Assert.False(one.Book.Toggle(7, new(9, "", new(4000, 5, 6))));
        Assert.Equal("Nav One", Assert.Single(Open().Book.Navs).Nav.Name);
        // Steps of the wheel, no farther than its ends, and kept.
        Assert.True(one.Book.Resize(7, new(1, 2, 3), 1000));
        Assert.Equal(21000, Assert.Single(Open().Book.Navs).Size);
        for (int i = 0; i < 60; i++) one.Book.Resize(7, new(1, 2, 3), -1000);
        Assert.Equal(2000, Assert.Single(Open().Book.Navs).Size);
        Assert.False(one.Book.Resize(8, new(1, 2, 3), 1000));

        // What the other client has marked meanwhile is read before it, and stays.
        two.Book.Look!();
        one.Book.Toggle(7, new(5, "Nav Five", new(90000, 0, 0)));
        Assert.True(two.Book.Resize(7, new(1, 2, 3), 1000));
        Assert.Equal(2, two.Book.Navs.Count);
        Assert.Equal([3000f, 20000f], Open().Book.Navs.Select(static n => n.Size));
        one.Book.Toggle(7, new(5, "", new(90000, 0, 0)));
        Assert.False(two.Book.Toggle(7, new(1, "", new(1, 2, 3))));
        Assert.Empty(Open().Book.Navs);

        File.WriteAllText(file, "{ \"Navs\": [ null, { \"Id\": \"6f0c9b60-5f0e-4f0e-8a51-7d1c1a5f0001\", \"Sector\": 7, \"Nav\": null }, { \"Id\": \"6f0c9b60-5f0e-4f0e-8a51-7d1c1a5f0002\", \"Sector\": 7, \"Nav\": { \"Id\": 3 } } ] }");
        Assert.Equal("", Assert.Single(Open().Book.Navs).Nav.Name);
        File.WriteAllText(file, "{ \"Navs\": [ {");
        Assert.Empty(Open().Book.Navs);
        Assert.Single(_log);
        Assert.Equal("{ \"Navs\": [ {", File.ReadAllText(file));
    }
}
