using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.LocalData;
using EnbNext.Net7.Protocol;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The planner of routes on the ported client against the earlier client's (EnbSectorRouteGuidance): the same made-up galaxies, sectors, gates and pilots give the same way, the same gate and the same texts.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextRoutesTests
{
    private static readonly string[] s_systems = ["Sol", "Far", "Smuggler's Run", "Beta Hydri", "The Rim"];
    private static readonly string[] s_sectors = ["Earth", "Luna", "Io", "Mars Beta", "High Earth", "Aragoth", "Blackbeard\u00e2\u0080\u0099s Wake", "Paramis", "The Valkyrie Twins", "Freya and Odin", "Odin", "Carpenter", "Europa", "Rim", "Beta Hydri", "Venus"];

    private static Net7GalaxyMapData Make(Random random)
    {
        var systems = s_systems.Select((name, i) => new Net7GalaxySystemRecord((uint)i, (uint)(100 + i), name, [], [], 0, 0)).ToArray();
        var names = s_sectors.OrderBy(_ => random.Next()).Take(random.Next(4, s_sectors.Length)).ToArray();
        var sectors = names.Select((name, i) => new Net7GalaxySectorRecord(6, (uint)(10 + i), (uint)(i + 1), random.Next(12) == 0 ? 999u : (uint)(100 + random.Next(s_systems.Length)), name, random.Next(8) == 0 ? 7u : 6u, [])).ToArray();
        if (random.Next(3) == 0) sectors[0] = sectors[0] with { Name = sectors[^1].Name }; // two of a name
        int ways = random.Next(sectors.Length, sectors.Length * 3);
        var gates = Enumerable.Range(0, ways).Select(i => new Net7GalaxyGateRecord((uint)(50 + i), (uint)random.Next(1, sectors.Length + 1), (uint)random.Next(1, sectors.Length + 2))).ToArray();
        return new([], systems, sectors, gates);
    }

    private static EnbRouteTravel Travels(Random random)
    {
        var holes = ImmutableArray.CreateBuilder<EnbRouteWormhole>();
        if (random.Next(3) == 0)
            for (int i = random.Next(1, 4); i > 0; i--) holes.Add(new(random.Next(5) == 0 ? "Valkyrie Twins" : s_sectors[random.Next(s_sectors.Length)], i, random.Next(2) == 0 ? "" : "Ann"));
        return new(random.Next(2) == 0, holes.ToImmutable());
    }

    [Fact]
    public void TheWayIsTodaysInMadeUpGalaxies()
    {
        var random = new Random(292);
        int ways = 0, byHole = 0;
        for (int round = 0; round < 60; round++)
        {
            using var world = new NextOwnWorld();
            var map = Make(random);
            world.PutGalaxy(map);
            var galaxy = EnbNextGalaxy.Read(&world.Client.Galaxy12A0->Data);
            Assert.Equal((map.Sectors.Count, map.Gates.Count), (galaxy.Sectors.Length, galaxy.Gates.Length));
            foreach (var from in map.Sectors)
                foreach (var to in map.Sectors)
                {
                    var travel = Travels(random);
                    var pilot = (random.Next(3), random.Next(3));
                    var holes = new Dictionary<uint, EnbRouteWormhole>();
                    var way = galaxy.FindWay(from.SectorHashId, to.SectorHashId, pilot, travel, holes);
                    NextFixed.Is(way, holes.OrderBy(static s => s.Key).Select(static s => (s.Key, s.Value.ToString())));
                    if (way.Count() > 2) ways++;
                    byHole += holes.Count;
                }
            Assert.Empty(galaxy.FindWay(1, 9999, (0, 0), EnbRouteTravel.None, []));
            Assert.Empty(galaxy.FindWay(9999, 1, (0, 0), EnbRouteTravel.None, []));
        }
        Assert.True(ways > 1000 && byHole > 100, $"{ways} {byHole}");
    }

    [InstalledRetailFact]
    public void TheWayIsTodaysBetweenAllSectorsOfTheInstalledGalaxy()
    {
        using var world = new NextOwnWorld();
        world.PutInstalledGalaxy();
        var map = Net7LocalDataAssets.CurrentGalaxyMap;
        var galaxy = EnbNextGalaxy.Read(&world.Client.Galaxy12A0->Data, EnbNextGalaxy.All);
        Assert.Equal(map.Sectors.Select(static s => s.SectorHashId).Order(), galaxy.Sectors.Select(static s => s.Id).Order());
        Assert.Equal(map.Gates.Select(static g => (g.SectorReferenceA, g.SectorReferenceB)), galaxy.Gates);
        EnbRouteTravel[] travels = [EnbRouteTravel.None, new(true, []), new(false, [new("Aragoth", 1, ""), new("Valkyrie Twins", 2, "Ann"), new("Endriago Nebula", 3, "")])];
        int ways = 0;
        foreach (var from in map.Sectors)
            foreach (var to in map.Sectors)
            {
                int n = ways++ % 9;
                var travel = travels[ways % 3];
                var holes = new Dictionary<uint, EnbRouteWormhole>();
                NextFixed.Is(galaxy.FindWay(from.SectorHashId, to.SectorHashId, (n / 3, n % 3), travel, holes), holes.OrderBy(static s => s.Key).Select(static s => (s.Key, s.Value.ToString())));
            }
        Assert.True(ways > 5000, ways.ToString());
    }

    private static readonly string?[] s_gateNames = ["Gate to Aragoth", "Ancient Portal", "Gate To Far System", "System Gate to Beta Hydri", "Sector Accelerator to Luna", "Gate to Odin", "Gate to Blackbeard's Wake", "Mystery", " ", "Gate to Nowhere", "Gate to Valkyrie Twins",
        "Pirate Gate - to Io", "Gate to Earth and a Companion", "Gate to Sol", "Accelerator to vENUS", "Gate to Smugglers Run System", "Gate to The Rim", "Gate to Far Corner"];

    /// <summary>Which gate leads on, over small sectors with every kind of gate: by its name, or the one that is left when all others are known.</summary>
    [Fact]
    public void TheGateIsTodaysOverThousandsOfSectors()
    {
        var random = new Random(295);
        string[] names = ["Gate to Beta", "Gate to Gamma", "Gate to Delta", "Ancient Portal", "Local Accelerator", "Gate to Nowhere", " ", "System Gate to Elsewhere System", "Gate to Elsewhere Corner", "Gate to Beta and Gamma"];
        int byName = 0, byRest = 0, none = 0;
        for (int round = 0; round < 400; round++)
        {
            var map = new Net7GalaxyMapData([], [new(0, 10, "Home", [], [], 0, 0), new(1, 20, "Elsewhere", [], [], 0, 0)],
                [new(6, 2, 1, 10, "Alpha", 6, []), new(6, 3, 2, 10, "Beta", 6, []), new(6, 4, 3, 20, "Gamma", random.Next(8) == 0 ? 7u : 6u, []), new(6, 5, 4, random.Next(2) == 0 ? 20u : 10u, "Delta", 6, [])],
                [.. Enumerable.Range(0, random.Next(1, 4)).Select(i => new Net7GalaxyGateRecord((uint)(10 + i), 1, random.Next(8) == 0 ? 2u : (uint)(2 + i)))]);
            using var world = new NextOwnWorld();
            world.PutGalaxy(map);
            var galaxy = EnbNextGalaxy.Read(&world.Client.Galaxy12A0->Data);
            for (int i = 0; i < 40; i++)
            {
                int count = random.Next(3) == 0 ? random.Next(0, 5) : map.Gates.Count;
                var gates = Enumerable.Range(0, count).Select(k => new EnbNextGate((uint)(80 + k), random.Next(3) == 0 || k >= map.Gates.Count ? names[random.Next(names.Length)] : "Gate to " + map.Sectors[(int)map.Gates[k].SectorReferenceB - 1].Name, random.Next(15) != 0)).ToArray();
                uint next = (uint)random.Next(2, 5);
                uint? now = galaxy.FindGate(1, next, gates);
                NextFixed.Is(now);
                foreach (var gate in gates) NextFixed.Is(gate.Name, galaxy.LeadsTo(1, gate.Name));
                if (now is not { } id) none++;
                else if (galaxy.LeadsTo(1, gates[id - 80].Name) == next) byName++;
                else byRest++;
            }
        }
        Assert.True(byName > 1000 && byRest > 200 && none > 1000, $"{byName} {byRest} {none}");
    }

    [Fact]
    public void ASectorByItsNameIsTheOnlyOne()
    {
        using var world = new NextOwnWorld();
        world.PutGalaxy(new([], [new(0, 10, "Home", [], [], 0, 0), new(1, 20, "Elsewhere", [], [], 0, 0)], [new(6, 2, 1, 10, "Twin", 6, []), new(6, 3, 2, 20, "Twin", 6, []), new(6, 4, 3, 20, "Gamma", 6, [])], []));
        var galaxy = EnbNextGalaxy.Read(&world.Client.Galaxy12A0->Data);
        Assert.Equal((null, 1u, 2u, 3u, null, null), (galaxy.FindByName("", "Twin"), galaxy.FindByName("home", "TWIN"), galaxy.FindByName("Elsewhere", "Twin"), galaxy.FindByName("", "gamma"), galaxy.FindByName("Home", "Gamma"), galaxy.FindByName("", "Delta")));
    }

    /// <summary>Both clients in the same made-up play.</summary>
    private sealed class Both : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbNextRoutes Routes;
        public Net7GalaxyMapData Map = new([], [], [], []);
        public EnbRouteTravel Travel = EnbRouteTravel.None;
        private (string, string)? _place;
        private readonly List<uint> _gates = [];

        public Both()
        {
            Routes = new(World.Client);
        }

        public void Dispose() => World.Dispose();

        public void PutMap(Net7GalaxyMapData map)
        {
            for (int i = 0; i < World.Client.Galaxy12A0->Data.AllData04.Count; i++)
                if (EnbGalaxyMapData.Get(&World.Client.Galaxy12A0->Data, (uint)i) != null) World.RemoveEntry(i);
            World.PutGalaxy(Map = map);
            if (_place is { } place) World.SetPlace(place.Item1, place.Item2);
        }

        public void SetSector(uint sector)
        {
            World.SetSector((int)sector);
        }

        public void SetPilot((int Race, int Profession)? pilot)
        {
            World.SetPilot(pilot);
        }

        public void SetLoading(bool loading) => World.Client.IsLoading = loading;

        public void SetDocked(bool docked, string system, string sector)
        {
            World.SetDocked(docked);
            _place = (system, sector);
            World.SetPlace(system, sector);
        }

        public void SetGates(params (uint Id, string? Name, bool Placed, bool Navigation)[] gates)
        {
            foreach (uint gate in _gates) World.Remove(gate);
            _gates.Clear();
            foreach (var gate in gates)
            {
                World.AddGate(gate.Id, gate.Name ?? "", new Vector3(gate.Id, 0, 0), gate.Navigation, gate.Placed);
                _gates.Add(gate.Id);
            }
        }

        public void Choose(uint? to)
        {
            Routes.Choose(to);
        }

        public string Compare()
        {
            Routes.Travel = Travel;
            Routes.Step();
            string now = $"{Routes.Destination} [{string.Join(' ', Routes.Route)}] {Routes.Gate} '{Routes.RouteText}' '{Routes.Status}' '{Routes.Restriction}' {Routes.NextWormhole}";
            NextFixed.Is(now);
            return now;
        }
    }

    /// <summary>Spear, Shield and Sword stand in the server's galaxy, but no way goes there and no name is found, until he is in one, or a gate to one stands in his sector.</summary>
    [InstalledRetailFact]
    public void TheThreeThatNobodyKnowsAreLeftOutUntilOneIsMet()
    {
        uint[] three = [4540, 4545, 4550];
        var map = Net7LocalDataAssets.CurrentGalaxyMap;
        Assert.Equal(["Shield", "Spear", "Sword"], map.Sectors.Where(s => three.Contains(s.SectorHashId)).Select(static s => s.Name).Order());
        uint carpenter = map.Sectors.Single(static s => s.Name == "Carpenter").SectorHashId;
        uint near = map.Gates.First(g => g.SectorReferenceA == carpenter && three.Contains(g.SectorReferenceB)).SectorReferenceB;
        using var both = new Both();
        both.PutMap(map);
        both.SetPilot((0, 0));
        both.SetSector(carpenter);
        var routes = both.Routes;
        Assert.Equal(map.Sectors.Select(static s => s.SectorHashId).Except(three).Order(), routes.Galaxy!.Sectors.Select(static s => s.Id).Order());
        Assert.DoesNotContain(routes.Galaxy.Gates, g => three.Contains(g.From) || three.Contains(g.To));
        both.SetGates((80, "Gate to Glenn", true, true));
        foreach (uint one in three)
        {
            routes.Choose(one);
            Assert.Equal((null, null), (routes.Destination, routes.JumpsTo(one)));
        }

        // The gate to one of them comes: that one is a sector as every other, the two others are not.
        both.SetGates((80, "Gate to Glenn", true, true), (81, "Gate to " + map.Sectors.Single(s => s.SectorHashId == near).Name, true, true));
        routes.Choose(near);
        routes.Step();
        Assert.Equal((near, 81u), (routes.Destination, routes.Gate));
        Assert.Equal([carpenter, near], routes.Route);
        Assert.Equal(2, three.Count(routes.LeavesOut));

        // He is in another one.
        uint other = three.First(routes.LeavesOut);
        both.SetSector(other);
        Assert.NotNull(routes.Galaxy!.Find(other));
        Assert.Equal(1, three.Count(routes.LeavesOut));
        both.SetSector(carpenter);
        Assert.NotNull(routes.Galaxy!.Find(other)); // it stays
        for (int i = 0; i < 10; i++) _ = routes.Galaxy;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _ = routes.Galaxy;
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void EveryStepOfAPlaySaysWhatTodaySays()
    {
        var random = new Random(293);
        int gates = 0, notices = 0, docked = 0, lost = 0, holes = 0;
        for (int round = 0; round < 25; round++)
        {
            using var both = new Both();
            var map = Make(random);
            both.PutMap(map);
            both.SetPilot((random.Next(3), random.Next(3)));
            both.SetSector((uint)random.Next(1, map.Sectors.Count + 1));
            for (int step = 0; step < 160; step++)
            {
                switch (random.Next(12))
                {
                    case 0: both.Choose(random.Next(6) == 0 ? null : (uint)random.Next(1, map.Sectors.Count + 2)); break;
                    case 1: both.SetSector((uint)random.Next(1, map.Sectors.Count + 1)); break;
                    case 2: both.SetPilot(random.Next(4) == 0 ? null : (random.Next(3), random.Next(3))); break;
                    case 3: both.SetLoading(random.Next(3) == 0); break;
                    case 4:
                        var at = map.Sectors[random.Next(map.Sectors.Count)];
                        both.SetDocked(random.Next(2) == 0, random.Next(4) == 0 ? "Elsewhere" : map.Systems.FirstOrDefault(s => s.SystemHashId == at.Field2)?.Name ?? "", random.Next(6) == 0 ? "" : at.Name);
                        break;
                    case 5: both.Travel = Travels(random); break;
                    case 6 when random.Next(4) == 0: both.PutMap(map = Make(random)); break;
                    default:
                        // The gates of the sector as they are named in the game, mostly.
                        uint here = (uint)both.World.Client.MainView1354!.OrbitalSector;
                        var ways = map.Gates.Where(g => g.SectorReferenceA == here).Select(g => map.Sectors.FirstOrDefault(s => s.SectorHashId == g.SectorReferenceB)?.Name).ToArray();
                        var some = random.Next(3) == 0 ? Enumerable.Range(0, random.Next(5)).Select(_ => s_gateNames[random.Next(s_gateNames.Length)]) : ways.Select(name => random.Next(8) == 0 ? "Ancient Portal" : "Gate to " + name);
                        both.SetGates([.. some.Select((name, i) => ((uint)(80 + i), name, random.Next(12) != 0, random.Next(12) != 0))]);
                        break;
                }
                string said = both.Compare();
                if (both.Routes.Gate != null) gates++;
                if (both.Routes.Restriction.Length > 0) notices++;
                if (both.Routes.NextWormhole != null) holes++;
                if (both.Routes.Route.Count > 1 && both.World.Client.IsInAvatarPresentation) docked++;
                if (both.Routes.Destination != null && both.Routes.Route.Count == 0) lost++;
                Assert.Equal(said, both.Compare()); // and in the next frame
            }
        }
        Assert.True(gates > 50 && notices > 50 && docked > 50 && lost > 50 && holes > 50, $"{gates} {notices} {docked} {lost} {holes}");
    }

    /// <summary>The jumps beside a place are those of the way he is shown: not through another class's sector of Sol nor through Smuggler's Run, unless he may.</summary>
    [Fact]
    public void TheJumpsAreThoseOfTheWay()
    {
        using var both = new Both();
        // 1 to 3 by Luna or by 4 and 5; 1 to 7 by Smuggler's Run or by 4 and 5.
        both.PutMap(new([], [new(0, 10, "Sol", [], [], 0, 0), new(1, 20, "Far", [], [], 0, 0), new(2, 30, "Smuggler's Run", [], [], 0, 0)],
            [new(6, 11, 1, 20, "Alpha", 6, []), new(6, 12, 2, 10, "Luna", 6, []), new(6, 13, 3, 20, "Gamma", 6, []), new(6, 14, 4, 20, "Delta", 6, []), new(6, 15, 5, 20, "Epsilon", 6, []), new(6, 16, 6, 30, "Wake", 6, []), new(6, 17, 7, 20, "Eta", 6, [])],
            [new(20, 1, 2), new(21, 2, 3), new(22, 1, 4), new(23, 4, 5), new(24, 5, 3), new(25, 1, 6), new(26, 6, 7), new(27, 5, 7)]));
        both.SetSector(1);
        foreach (var (pilot, runs, jumps) in new[] { ((1, 1), false, (3, 1, 3, 1)), ((0, 0), false, (2, 1, 3, 1)), ((1, 1), true, (3, 1, 2, 1)) })
        {
            both.SetPilot(pilot);
            both.Routes.Travel = new(runs, []);
            Assert.Equal(jumps, (both.Routes.JumpsTo(3), both.Routes.JumpsTo(2), both.Routes.JumpsTo(7), both.Routes.JumpsTo(6)));
            foreach (uint to in new uint[] { 1, 2, 3, 6, 7 })
            {
                both.Routes.Choose(to);
                both.Routes.Step();
                Assert.Equal(both.Routes.Route.Count - 1, both.Routes.JumpsTo(to));
            }
        }

        both.SetPilot(null);
        Assert.Equal((3, null), (both.Routes.JumpsTo(3), both.Routes.JumpsTo(99)));
    }

    /// <summary>From Jagerstadt, a planet, to Zweihander the gate was "not recognised", though it is the only one there and has its name. By the installed galaxy, for each planet that has a way out.</summary>
    [InstalledRetailFact]
    public void FromAPlanetTheGateIsKnown()
    {
        using var both = new Both();
        both.PutMap(Net7LocalDataAssets.CurrentGalaxyMap);
        both.SetPilot((0, 0));
        var planets = both.Map.Sectors.Where(s => s.Subtype is 7 or 8 && both.Map.Gates.Any(g => g.SectorReferenceA == s.SectorHashId)).ToArray();
        Assert.Contains(planets, static s => s.SectorHashId == 1493);
        foreach (var planet in planets)
        {
            var next = both.Map.Sectors.Single(s => s.SectorHashId == both.Map.Gates.Single(g => g.SectorReferenceA == planet.SectorHashId).SectorReferenceB);
            both.SetSector(planet.SectorHashId);
            both.SetGates((80, "Sector Accelerator to " + next.Name, true, true));
            both.Choose(next.SectorHashId);
            both.Compare();
            string name = next.Name.Replace("\u00e2\u0080\u0099", "'");
            Assert.Equal((80u, "Next sector: " + name), (both.Routes.Gate, both.Routes.Status));
            both.SetGates((81, "Sector Accelerator to Nowhere", true, true));
            both.Compare();
            Assert.Equal((null, "Next sector: " + name + ", gate not recognised"), (both.Routes.Gate, both.Routes.Status));
            // The way down has no gate: the player lands, and nothing is marked, whatever its name is.
            both.SetSector(next.SectorHashId);
            both.SetGates((82, "Gate to " + planet.Name, true, true));
            both.Choose(planet.SectorHashId);
            both.Compare();
            Assert.Equal((null, "Next sector: " + planet.Name), (both.Routes.Gate, both.Routes.Status));
        }
    }

    /// <summary>The gates of Akeron's Gate as the map names them: the one to Freya names the system, Aragoth, and not the sector. A navigation point beside it, whatever its name is, is not taken for it.</summary>
    [InstalledRetailFact]
    public void AGateIsKnownByTheNameOfTheSystemItLeadsTo()
    {
        using var both = new Both();
        both.PutMap(Net7LocalDataAssets.CurrentGalaxyMap);
        both.SetPilot((0, 0));
        uint Sector(string name) => both.Map.Sectors.Single(s => s.Name.Replace("\u00e2\u0080\u0099", "'") == name).SectorHashId;
        both.SetSector(Sector("Akeron's Gate"));
        NextOwnWorld.Navigate(both.World.AddObject(79, 0x25, new Vector3(82, 0, 0), "Akeron's Gate to Aragoth System"));
        both.SetGates((80, "Accelerator to Pluto and Charon", true, true), (81, "Akeron's Gate to Saturn", true, true), (82, "Akeron's Gate to Aragoth System", true, true));
        both.Choose(Sector("Freya"));
        both.Compare();
        Assert.Equal((82u, "Next sector: Freya"), (both.Routes.Gate, both.Routes.Status));
        both.Choose(Sector("Saturn"));
        both.Compare();
        Assert.Equal((81u, "Next sector: Saturn"), (both.Routes.Gate, both.Routes.Status));
    }

    [Fact]
    public void AnotherCharacterHasNoRoute()
    {
        using var both = new Both();
        both.Routes.Step();
        both.Choose(3);
        both.Routes.Step();
        Assert.Equal(3u, both.Routes.Destination);
        both.World.Client.AvatarId = 556;
        both.Routes.Step();
        Assert.Null(both.Routes.Destination);
    }

    [Fact]
    public void AFrameInWhichNothingChangesMakesNothing()
    {
        using var both = new Both();
        both.PutMap(new([], [new(0, 100, "Far", [], [], 0, 0)], [new(6, 1, 1, 100, "Alpha", 6, []), new(6, 2, 2, 100, "Beta", 6, []), new(6, 3, 3, 100, "Gamma", 6, [])], [new(10, 1, 2), new(11, 2, 3)]));
        both.SetPilot((0, 0));
        both.SetSector(1);
        both.SetGates((80, "Gate to Beta", true, true), (81, "Ancient Portal", true, true));
        long Bytes()
        {
            for (int i = 0; i < 50; i++) both.Routes.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) both.Routes.Step();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Assert.Equal(0, Bytes());
        both.Routes.Choose(3);
        both.Routes.Travel = new(true, [new("Nowhere", 1, "")]);
        Assert.Equal(0, Bytes());
        Assert.Equal((80u, "Next sector: Beta", "Alpha > Beta > Gamma"), (both.Routes.Gate, both.Routes.Status, both.Routes.RouteText));
        // The same travel, made anew each second, is no other.
        both.Routes.Travel = new(true, [new("Nowhere", 1, "")]);
        var way = both.Routes.Route;
        both.Routes.Step();
        Assert.Same(way, both.Routes.Route);
        both.SetDocked(true, "Far", "Beta");
        Assert.Equal(0, Bytes());
        Assert.Equal((null, "Next sector: Gamma"), (both.Routes.Gate, both.Routes.Status));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void StandingAndWormholesAreTodays() => Rig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        Assert.Null(EnbNextRouteTravel.FindRedDragon(world.Client));
        world.SetFaction(3, "Chavez", 5000f);
        Assert.Null(EnbNextRouteTravel.FindRedDragon(world.Client));
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        world.SetFaction(7, RedDragonKey(Path.Combine(paths.ClientIniDirectory, "cfaction_t.ini")), 1999.5f);
        Assert.Equal(1999.5f, EnbNextRouteTravel.FindRedDragon(world.Client));
        world.Tree->Reputation.Object.Property.State = 0; // not told by the server
        Assert.Null(EnbNextRouteTravel.FindRedDragon(world.Client));
        world.Tree->Reputation.Object.Property.State = 1;
        Assert.Equal(1999.5f, EnbNextRouteTravel.FindRedDragon(world.Client));
        Assert.Equal((0, 0), EnbNextRouteTravel.FindRanks(world.Client));
        world.SetPilot((1, 2));
        (int create, int extended) = (Place("Create Wormhole"), Place("Extended Wormhole"));
        Assert.True(create >= 0 && extended >= 0 && create != extended);
        int most = 0;
        for (int a = 0; a <= 9; a++)
            for (int b = 0; b <= 9; b++)
            {
                world.SetSkill(create, a);
                world.SetSkill(extended, b);
                Assert.Equal((a, b), EnbNextRouteTravel.FindRanks(world.Client));
                var holes = ImmutableArray.CreateBuilder<EnbRouteWormhole>();
                EnbNextRouteTravel.AddWormholes(holes, (a, b), "Ann");
                most = Math.Max(most, holes.Count);
            }
        Assert.True(most > 5, most.ToString());
    });

    private static int Place(string skill)
    {
        fixed (byte* name = Encoding.ASCII.GetBytes(skill + "\0")) return EnbSkillNames.Find(name);
    }

    // The section of the installed file whose "Name" it is.
    internal static string RedDragonKey(string file)
    {
        string key = "";
        foreach (string line in File.ReadAllLines(file))
        {
            if (line.StartsWith('[')) key = line.Trim()[1..^1];
            else if (line.Split('=') is [var entry, var name] && entry.Trim().Equals("Name", StringComparison.OrdinalIgnoreCase) && name.Trim().Trim('"').Equals("The Red Dragon", StringComparison.OrdinalIgnoreCase)) return key;
        }
        throw new InvalidOperationException("The installed file has no Red Dragon.");
    }
}
