using System.Numerics;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>The saved warp routes: what is kept of one, in which file, how its navs are found again, and which one leads from where the ship has come in to the gate it needs.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextSavedRoutesTests : IDisposable
{
    private const uint West = 21, East = 22, Station = 23, Far = 24, Planet = 25, Wreck = 26, One = 31, Two = 32, Three = 33, Sector = 1070;

    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-routes-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, true);

    /// <summary>A gate at each side, a station, a gate to another system, and three navs round a place where nobody wants to be.</summary>
    private sealed class Table : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbRouteBook Book = new();
        public readonly EnbNextSavedRoutes Routes;

        public Table()
        {
            Routes = new(World.Client, Book);
            Add(West, 0xB, new(2500, 0, 0), "Sector Gate to Glenn", 1);
            Add(East, 0xB, new(120000, 0, 0), "Sector Gate to Slayton", 2);
            Add(Station, 0xC, new(0, -90000, 0), "Aurora", 2);
            Add(Far, 0x25, new(120000, 90000, 0), "Gate to Tau Ceti System", 2).BaseId = EnbNextSavedRoutes.SystemGate;
            Add(Wreck, 0x25, new(95000, 42000, 0), "Old Wreck", 2); // a place like any other, of the same kind as the gates
            Add(One, 0x25, new(30000, 40000, 0), "Nav One", 1);
            Add(Two, 0x25, new(60000, 45000, 0), "Nav Two", 1);
            Add(Three, 0x25, new(90000, 40000, 0), "Nav Three", 1);
        }

        public EnbClientGameObject Add(uint id, byte type, Vector3 at, string name, int kind)
        {
            var obj = World.AddObject(id, type, at, name);
            EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 30000f, 1, kind, 0);
            return obj;
        }

        public void Fly(Vector3 to) => NextOwnWorld.Place(World.Client.GetPlayerObject()!, to);

        public EnbSavedRoute Save(params uint[] ids)
        {
            var route = Routes.Make(Sector, ids)!;
            Book.Add(route);
            return route;
        }

        public uint[] Way(uint exit) => Routes.FindWay(Sector, exit) is { } way ? [.. way.Ids] : [];

        public void Dispose() => World.Dispose();
    }

    private static readonly Vector3 s_west = Vector3.Zero, s_east = new(118000, 1000, 0), s_station = new(3000, -88000, 0), s_middle = new(60000, 0, 0);

    [Fact]
    public void ItKnowsItsTwoEnds()
    {
        using var t = new Table();
        var route = t.Save(One, Two, Three);
        Assert.Equal((Sector, "Glenn - Slayton"), (route.Sector, route.Name)); // the nearest to the last nav
        Assert.Equal((West, East, true), (route.From!.Id, route.To!.Id, route.LeadsSomewhere));
        Assert.Equal(["Nav One", "Nav Two", "Nav Three"], route.Points.Select(static p => p.Name));
        Assert.Equal("Glenn - Tau Ceti System", t.Save(One, Two, Three, Far).Name);

        // Its first nav is nearer to the west gate, and the ship is at the station, where the player begins.
        t.Fly(s_station);
        Assert.Equal((Station, East), (t.Save(One, Three, East).From!.Id, t.Book.Routes[^1].To!.Id));
        t.Fly(s_middle);
        Assert.Equal(West, t.Save(One, Three, East).From!.Id);

        // Round and back, and where there is no gate, station or planet at all.
        Assert.False(t.Save(West, Two, West).LeadsSomewhere);
        foreach (uint end in new[] { West, East, Station, Far, Wreck }) t.World.Client.RemoveGameObject(end)?.Destroy();
        var round = t.Save(One, Two);
        Assert.Equal((null, null, false, "Nav One - Nav Two"), (round.From, round.To, round.LeadsSomewhere, round.Name));
        Assert.Null(t.Routes.Make(Sector, [999]));
    }

    [Fact]
    public void ItIsFlownInBothDirections()
    {
        using var t = new Table();
        t.Save(One, Two, Three, East);
        Assert.Equal([One, Two, Three, East], t.Way(East));
        t.Fly(s_east);
        Assert.Equal([Three, Two, One, West], t.Way(West));

        // The gate comes behind the last nav by itself, and what lies where the ship is does not go in.
        t.Fly(s_west);
        t.Book.Load([]);
        t.Save(West, Two, East);
        Assert.Equal([Two, East], t.Way(East));
        t.Fly(s_east);
        Assert.Equal([Two, West], t.Way(West));
    }

    /// <summary>A planet is large: the ship is at it far from its middle, and the way from there does not begin with it.</summary>
    [Fact]
    public void FromAPlanetTheWayBeginsBehindIt()
    {
        using var t = new Table();
        t.Add(Planet, 3, new(0, 200000, 0), "Jupiter", 1).Radius = 30000f;
        Assert.Equal(30000f, t.World.Client.FindClientObjectByObjectId(Planet)!.GetDistanceRadius());
        Assert.Equal("Glenn - Jupiter", t.Save(One, Two, Planet).Name);
        t.Fly(new(0, 165000, 0));
        Assert.Equal([Two, One, West], t.Way(West));
    }

    /// <summary>One way out and another one back: each is flown as it was saved. Only where none was saved that way one is turned round.</summary>
    [Fact]
    public void TheDirectionGoesFirst()
    {
        using var t = new Table();
        t.Save(One, Two, East);
        t.Fly(s_east);
        t.Save(Three, West); // the last one saved
        Assert.Equal([Three, West], t.Way(West));
        t.Fly(s_west);
        Assert.Equal([One, Two, East], t.Way(East));

        // Among equals the last one saved, and of two the other way too.
        var later = t.Save(Two, East);
        Assert.Equal(later.Id, t.Routes.FindWay(Sector, East)!.Value.Route.Id);
        t.Fly(s_east);
        t.Book.Load(t.Book.Routes.Where(static r => r.To!.Id == East).ToList());
        Assert.Equal([Two, West], t.Way(West));

        // What was saved that way goes before also when this character does not know all of it.
        t.Fly(s_west);
        t.Save(One, Three, East);
        t.Fly(s_east);
        t.Save(Two, West);
        t.Fly(s_west);
        t.World.Client.RemoveGameObject(Three)?.Destroy();
        Assert.Equal([Two, East], t.Way(East));
    }

    /// <summary>Saved at the other end, or out in the sector: it begins where the player was when he began it.</summary>
    [Fact]
    public void ItBeginsWhereThePlayerBegan()
    {
        using var t = new Table();
        t.Fly(s_station);
        var start = t.Routes.PointOfHere();
        Assert.Equal(Station, start!.Id);
        foreach (var place in new[] { s_east, s_middle, s_west })
        {
            t.Fly(place);
            var route = t.Routes.Make(Sector, [One, Three, East], null, start)!;
            Assert.Equal((Station, East, "Aurora - Slayton"), (route.From!.Id, route.To!.Id, route.Name));
        }
    }

    /// <summary>By hand and backwards it ends where it began, at the gate itself, and not at the nav before it.</summary>
    [Fact]
    public void BackwardsByHandItEndsAtTheGate()
    {
        using var t = new Table();
        var route = t.Save(One, Two, Three, East);
        Assert.Equal([One, Two, Three, East], t.Routes.Read(route, out _));
        t.Fly(s_east);
        Assert.Equal([Three, Two, One, West], t.Routes.Read(route, out _));
        var closed = t.Save(West, Two, East);
        Assert.Equal([Two, West], t.Routes.Read(closed, out _));
        t.Fly(new(60000, 44000, 0));
        var round = t.Save(Two, One, West, Two); // it has one place at both ends
        Assert.False(round.LeadsSomewhere);
        Assert.Equal(4, t.Routes.Read(round, out _).Count);
    }

    /// <summary>Nothing is flown that begins or ends elsewhere, and where nothing is saved nothing is found.</summary>
    [Fact]
    public void AnotherWayIsNotTaken()
    {
        using var t = new Table();
        Assert.Null(t.Routes.FindWay(Sector, East));
        t.Save(One, Two, Three, East);
        Assert.NotNull(t.Routes.FindWay(Sector, East));
        Assert.Null(t.Routes.FindWay(Sector + 1, East)); // another sector's
        Assert.Null(t.Routes.FindWay(Sector, Far));      // another gate out
        Assert.Null(t.Routes.FindWay(Sector, West));     // out again where it came in
        t.Fly(s_station);
        Assert.Null(t.Routes.FindWay(Sector, East));     // in by another one
        t.Fly(s_middle);
        Assert.Null(t.Routes.FindWay(Sector, East));     // in the middle of the sector
        t.Fly(s_west);
        t.Book.Load([]);
        t.Save(West, Two, West);
        Assert.Null(t.Routes.FindWay(Sector, West));
        Assert.Null(t.Routes.FindWay(Sector, East));
    }

    [Fact]
    public void ANavThatIsNotKnownEndsIt()
    {
        using var t = new Table();
        var route = t.Save(One, Two, Three, East);
        t.World.Client.RemoveGameObject(Two)?.Destroy();
        var way = t.Routes.FindWay(Sector, East)!.Value;
        Assert.Equal((route.Id, false), (way.Route.Id, way.IsKnown));
        Assert.Equal([One, Three, East], t.Routes.Read(route, out int missing)); // by hand, without it
        Assert.Equal(1, missing);

        // Of two the one that can be flown, else the last one saved.
        var shorter = t.Save(One, Three, East);
        t.Book.Load([shorter, route]);
        Assert.Equal((shorter.Id, true), (t.Routes.FindWay(Sector, East)!.Value.Route.Id, t.Routes.FindWay(Sector, East)!.Value.IsKnown));
        t.Add(Two, 0x25, new(60000, 45000, 0), "Nav Two", 1);
        Assert.Equal(route.Id, t.Routes.FindWay(Sector, East)!.Value.Route.Id);

        // The same place under another number is the same nav; the same number elsewhere is another one.
        t.World.Client.RemoveGameObject(Two)?.Destroy();
        t.Add(Two + 100, 0x25, new(60000, 45000, 0), "Nav Two", 1);
        t.Add(Two, 0x25, new(0, 200000, 0), "Nav Nine", 1);
        Assert.Equal([One, Two + 100, Three, East], t.Way(East));
    }

    [Fact]
    public void ByHandItBeginsAtTheNearerEnd()
    {
        using var t = new Table();
        var route = t.Save(One, Two, Three);
        Assert.Equal([One, Two, Three], t.Routes.Read(route, out int missing));
        Assert.Equal(0, missing);
        t.Fly(s_east);
        Assert.Equal([Three, Two, One, West], t.Routes.Read(route, out _));
    }

    private string File1 => Path.Combine(_root, "warp-routes.json");
    private readonly List<string> _log = [];
    private NextRouteFile Open() => new(_root, _log.Add);
    private static EnbSavedRoute Plain(string name) => new(Guid.NewGuid(), Sector, name, new(West, "W", s_west), new(East, "E", s_east), [new(One, "Nav One", new(1, 2, 3)), new(East, "E", s_east)]);

    /// <summary>Two clients that save, rename and delete in turn: neither loses what the other did.</summary>
    [Fact]
    public void TwoClientsShareTheFile()
    {
        NextRouteFile one = Open(), two = Open();
        Assert.False(File.Exists(File1)); // nothing is written before there is something
        EnbSavedRoute a = Plain("A"), b = Plain("B"), c = Plain("C");
        one.Book.Add(a);
        two.Book.Add(b);
        one.Book.Add(c);
        Assert.Equal(["A", "B", "C"], Open().Book.Routes.Select(static r => r.Name).Order());
        one.Look();
        Assert.Equal(["A", "B", "C"], one.Book.Routes.Select(static r => r.Name).Order());
        two.Book.Rename(b.Id, "  B two  ");
        one.Book.Remove(a.Id);
        var now = Open().Book.Routes;
        Assert.Equal(["B two", "C"], now.Select(static r => r.Name).Order());
        var read = now.Single(r => r.Id == c.Id);
        Assert.Equal((c.Sector, c.From, c.To), (read.Sector, read.From, read.To));
        Assert.Equal(c.Points, read.Points);
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData("{ \"Routes\": [ { \"Id\"")]
    [InlineData("[]")]
    public void ADamagedFileIsKept(string text)
    {
        File.WriteAllText(File1, text);
        var file = Open();
        Assert.Empty(file.Book.Routes);
        Assert.Single(_log);
        Assert.Equal(text, File.ReadAllText(File1)); // looking changes nothing
        file.Book.Add(Plain("New"));
        Assert.Equal("New", Assert.Single(Open().Book.Routes).Name);
        Assert.Equal(text, File.ReadAllText(Directory.GetFiles(_root).Single(f => f != File1)));
    }

    /// <summary>A route that says nothing is left out; the others stay.</summary>
    [Theory]
    [InlineData("{ \"Routes\": null }", 0)]
    [InlineData("{}", 0)]
    [InlineData("{ \"Routes\": [ null, { \"Id\": \"6f0c9b60-5f0e-4f0e-8a51-7d1c1a5f0001\", \"Sector\": 7, \"Points\": null }, { \"Id\": \"6f0c9b60-5f0e-4f0e-8a51-7d1c1a5f0002\", \"Sector\": 7, \"Name\": null, \"Points\": [ { \"Id\": 1, \"Name\": null } ] } ] }", 1)]
    public void WhatSaysNothingIsLeftOut(string text, int count)
    {
        File.WriteAllText(File1, text);
        var book = Open().Book;
        Assert.Equal(count, book.Routes.Count);
        Assert.All(book.Routes, r => Assert.Equal(("Route", "", false), (r.Name, r.Points[0].Name, r.LeadsSomewhere)));
        book.Add(Plain("New"));
        Assert.Equal(count + 1, Open().Book.Routes.Count);
    }
}
