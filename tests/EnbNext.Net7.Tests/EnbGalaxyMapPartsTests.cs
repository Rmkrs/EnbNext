using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What stands on the galaxy map (galaxy_map_render.cpp, its first part), with the installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapPartsTests
{
    private static readonly Vector3 Blue = new(0f, 0.5f, 1f);

    private static void Name(EnbHeapString* to, string name)
    {
        fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) to->Assign(text);
    }

    private static EnbGalaxyMapSystemPart System(uint hash, Vector3 place, float scale = 1f)
    {
        var system = EnbGalaxyMapSystem.New();
        system->HashId0C = hash;
        Name(&system->Name10, "Sol");
        system->Colour20 = Blue;
        system->Position2C = place;
        system->Scale38 = scale;
        var part = new EnbGalaxyMapSystemPart(system);
        EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
        return part;
    }

    private static EnbGalaxyMapSectorPart Sector(uint hash, uint system, Vector3 place, int type = 6)
    {
        var sector = EnbGalaxyMapSector.New();
        sector->HashId0C = hash;
        sector->SystemHashId10 = system;
        Name(&sector->Name14, "Luna");
        sector->Type24 = type;
        sector->Position28 = place;
        var part = new EnbGalaxyMapSectorPart(sector);
        EnbHeapRefCountClass.ReleaseRef(&sector->Entry.Base);
        return part;
    }

    private static EnbGalaxyMapGatePart Gate(uint from, uint to)
    {
        var gate = EnbGalaxyMapGate.New();
        gate->SectorHashId0C = from;
        gate->SectorHashId10 = to;
        var part = new EnbGalaxyMapGatePart(gate);
        EnbHeapRefCountClass.ReleaseRef(&gate->Entry.Base);
        return part;
    }

    /// <summary>A table that takes over what it is given.</summary>
    private sealed class Parts<T> where T : EnbGalaxyMapPart
    {
        public readonly EnbGalaxyMapPartTable<T> Table = new();
        public T? this[uint hash] => Table.Find(hash)!.Part;
        public IEnumerable<T> Values
        {
            get
            {
                for (var node = Table.First; node is not null; node = Table.After(node))
                    if (node.Part is { } part) yield return part;
            }
        }

        public void Add(uint hash, T? part)
        {
            Table.Set(hash, part);
            part?.ReleaseRef();
        }
    }

    /// <summary>A galaxy, its parts by their hash, and the end of all of it.</summary>
    private sealed class Galaxy : IDisposable
    {
        public readonly EnbGalaxyMapClient* Client = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        public readonly Parts<EnbGalaxyMapSystemPart> Systems = new();
        public readonly Parts<EnbGalaxyMapSectorPart> Sectors = new();
        public readonly List<EnbGalaxyMapGatePart> Gates = [];
        public readonly EnbSimpleSceneClass Scene = new();

        public Galaxy()
        {
            EnbGalaxyMapClient.Construct(Client, false);
            (Client->SystemScale88, Client->SectorScale8C, Client->Shift90) = (2f, 0.5f, new Vector2(1f, 0f));
        }

        public EnbGalaxyMapSectorPart Add(uint hash, uint system, Vector3 place, int type = 6, bool coloured = true)
        {
            var part = Sector(hash, system, place, type);
            Sectors.Add(hash, part);
            Assert.True(part.JoinSystem(Systems.Table, coloured));
            return part;
        }

        public EnbGalaxyMapGatePart AddGate(uint from, uint to)
        {
            var part = Gate(from, to);
            Gates.Add(part);
            Assert.True(part.JoinSectors(Sectors.Table));
            return part;
        }

        public void Dispose()
        {
            EnbGalaxyMapPart[] all = [.. Systems.Values, .. Sectors.Values, .. Gates];
            foreach (var part in all) part.Clear();
            Assert.All(all, part => Assert.Equal(0, part is EnbGalaxyMapSystemPart system ? system.Sectors1C.Count : part is EnbGalaxyMapSectorPart sector ? sector.Gates1C.Count : 0));
            while (Systems.Table.First is { } node) Systems.Table.Erase(node);
            while (Sectors.Table.First is { } node) Sectors.Table.Erase(node);
            Assert.Equal((0, 0), (Systems.Table.Count, Sectors.Table.Count));
            foreach (var part in Gates) part.ReleaseRef();
            Assert.All(all, part => Assert.True(part.Freed));
            EnbGalaxyMapClient.Destruct(Client);
            EnbRetailHeap.FreeMemory(Client);
        }
    }

    private static Vector3 PlaceOf(EnbRenderObjClass obj) => EnbGalaxyLineRenderObj.PlaceOf(obj);

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True((expected - actual).Length() < 2e-5f, expected + " " + actual);

    private static Vector3 ColourOf(EnbRenderObjClass obj)
    {
        if (obj.GetMaterialInfo() is { IsNull: false } info)
        {
            var colour = info.VertexMaterials[0]!.GetEmissive();
            info.ReleaseRef();
            return colour;
        }
        var sub = obj.GetSubObject(0)!;
        var found = ColourOf(sub);
        sub.ReleaseRef();
        return found;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_system_and_its_sectors_stand_in_their_places() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var system = System(1, new Vector3(5f, 10f, 0f), 2f);
        galaxy.Systems.Add(1, system);
        var sector = galaxy.Add(10, 1, new Vector3(4f, 2f, 6f));
        var planet = galaxy.Add(11, 1, new Vector3(-20f, 0f, 0f), 7);
        Assert.Equal((false, false, true), (system.Turns, sector.Turns, planet.Turns));
        var sphere = system.Place(galaxy.Client);
        Assert.Equal(new Vector3(21f, 40f, 0f), PlaceOf(system.RenderObject!));
        Assert.Equal(new Vector3(23f, 41f, 6f), PlaceOf(sector.RenderObject!));
        Assert.Equal(new Vector3(23f, 41f, 6f), PlaceOf(sector.Dot!));
        Assert.Equal(new Vector3(23f, 42f, 2f), PlaceOf(sector.Name!));
        Assert.Equal(new Vector3(11f, 40f, 0f), PlaceOf(planet.RenderObject!));
        var t = sector.RenderObject!.Transform;
        float c = MathF.Cos(MathF.PI / 12f), s = MathF.Sin(MathF.PI / 12f);
        Near(new Vector3(c, -s, 0f), new Vector3(t.M11, t.M12, t.M13));
        Near(new Vector3(s, c, 0f), new Vector3(t.M21, t.M22, t.M23));
        Assert.Equal(new Vector3(0f, 0f, 1f), new Vector3(t.M31, t.M32, t.M33));
        // Around (2, 1) and (-10, 0): 12 and 1 wide, 1 more on each side, and an eighth of that.
        var corners = ((EnbGalaxyMapRenderObj)system.RenderObject!).Model!.Positions!;
        Assert.Equal((new Vector3(-12.75f, 2.375f, 0f), new Vector3(4.75f, -1.375f, 0f)), (corners[0], corners[3]));
        Assert.Equal(new Vector3(17f, 40.5f, 0f), sphere.Center);

        // A planet is one and a half times as large as its model, a dot a quarter.
        float Size(string name)
        {
            var model = rig.Assets.CreateRenderObj(name)!;
            float radius = model.GetBoundingSphere().Radius;
            model.ReleaseRef();
            return radius;
        }
        Assert.Equal(1.5f, planet.RenderObject!.GetBoundingSphere().Radius / Size("sm_planet"), 4);
        Assert.Equal(1f, sector.RenderObject!.GetBoundingSphere().Radius / Size("sm_sector"), 4);
        Assert.Equal(0.25f, sector.Dot!.GetBoundingSphere().Radius / Size("sm_dot"), 4);
        planet.SetScale(new Vector3(3f));
        planet.SetScale(new Vector3(3f));
        Assert.Equal(3f, planet.RenderObject!.GetBoundingSphere().Radius / Size("sm_planet"), 4);
        Assert.Equal(("Luna", 0.1f, 2, 9), (Rig.TextOf(sector.Name!), sector.Name!.Field2F4, sector.Name.Field450, sector.Name.GetStaticSortLevel()));
        Assert.Empty(rig.Said);
        planet.SetScale(new Vector3(float.NaN, 1f, 1f));
        planet.SetScale(new Vector3(1f, 0f, 1f));
        planet.SetScale(new Vector3(1f, 1f, -1f));
        Assert.Equal(["1147", "1148", "1149"], rig.Said);
        rig.Said.Clear();
        Assert.Equal(default, system.Place(null));
        Assert.Equal(["1246"], rig.Said);
        Assert.Equal(3f, planet.RenderObject!.GetBoundingSphere().Radius / Size("sm_planet"), 4);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void They_have_the_colour_of_their_system() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var system = System(1, default);
        galaxy.Systems.Add(1, system);
        galaxy.Systems.Add(2, null);
        var coloured = galaxy.Add(10, 1, default);
        var grey = galaxy.Add(11, 1, default, 8, false);
        Near(new Vector3(0.2f, 0.6f, 1f), coloured.Colour(false));
        Near(new Vector3(0.8f, 0.4f, 0f), coloured.Colour(true));
        Assert.Equal(new Vector3(0.35f), grey.Colour(false));
        Near(new Vector3(0.65f), grey.Colour(true));
        Assert.Equal(coloured.Colour(false), ColourOf(coloured.RenderObject!));
        Assert.Equal(grey.Colour(false), ColourOf(grey.RenderObject!));
        Assert.Same(system, coloured.System);

        var alone = Sector(12, 3, default);
        Assert.False(alone.JoinSystem(galaxy.Systems.Table, true));
        Assert.Empty(rig.Said);
        Assert.Equal(new Vector3(0.35f), alone.Colour(false));
        alone.Sector->SystemHashId10 = 2;
        Assert.False(alone.JoinSystem(galaxy.Systems.Table, true));
        Assert.Equal(["124"], rig.Said);
        rig.Said.Clear();
        alone.Clear();
        alone.ReleaseRef();

        // The two ends of a gate: the line within a system has the colour of the second turned over.
        galaxy.Add(13, 1, new Vector3(8f, 0f, 0f), 11); // the other type with the icon of a sector
        var other = System(4, new Vector3(50f, 0f, 0f));
        galaxy.Systems.Add(4, other);
        galaxy.Add(14, 4, default);
        system.Place(galaxy.Client);
        other.Place(galaxy.Client);
        var within = galaxy.AddGate(10, 13);
        var between = galaxy.AddGate(13, 14);
        var ini = EnbRenderStateListStore.ReadIni(rig.Files, "galaxy_map_c.ini")!;
        within.MakeLine(ini);
        between.MakeLine(ini);
        Assert.Empty(rig.Said);
        var line = (EnbGalaxyLineRenderObj)within.RenderObject!;
        Near(new Vector3(0.8f, 0.4f, 0f), line.ColourE8);
        Assert.Equal((new Vector3(1f, 0f, 0f), new Vector3(5f, 0f, 0f)), (line.PointLocations[0], line.PointLocations[line.PointLocations.Count - 1]));
        var far = (EnbGalaxyLineRenderObj)between.RenderObject!;
        Near(new Vector3(0.2f, 0.6f, 1f), far.ColourE8);
        Assert.Equal(new Vector3(101f, 0f, 0f), far.PointLocations[far.PointLocations.Count - 1]);
        // Each is made from its own section of the file.
        static (float, float, Vector2, float) Look(EnbGalaxyLineRenderObj l) => (l.GetWidth(), l.LineRenderer.Opacity, l.GetUVOffsetRate(), l.GetNoiseAmplitude());
        EnbGalaxyLineRenderObj Made(string section)
        {
            var made = new EnbGalaxyLineRenderObj();
            Assert.True(made.Initialize(ini, section, Vector3.One, coloured.RenderObject, galaxy.Sectors[13]!.RenderObject));
            return made;
        }
        EnbGalaxyLineRenderObj intra = Made("IntraGateLine"), inter = Made("InterGateLine");
        Assert.NotEqual((Look(intra), intra.LineRenderer.Texture!.Name.ToString()), (Look(inter), inter.LineRenderer.Texture!.Name.ToString()));
        Assert.Equal((Look(intra), intra.LineRenderer.Texture!.Name.ToString()), (Look(line), line.LineRenderer.Texture!.Name.ToString()));
        Assert.Equal((Look(inter), inter.LineRenderer.Texture!.Name.ToString()), (Look(far), far.LineRenderer.Texture!.Name.ToString()));
        intra.ReleaseRef();
        inter.ReleaseRef();
        // One comes and goes by each of the two switches.
        foreach (var (a, b) in new[] { (false, true), (true, false), (true, true) })
        {
            coloured.Show(true, a, b, false);
            galaxy.Sectors[13]!.Show(true, a, b, false);
            Assert.Equal((!b, !a), (line.FadesOutF4, far.FadesOutF4));
        }

        // A gate without one of its sectors has none.
        foreach (var (from, to) in new[] { (10u, 99u), (99u, 10u) })
        {
            var gate = Gate(from, to);
            Assert.False(gate.JoinSectors(galaxy.Sectors.Table));
            Assert.Equal((null, null), gate.Ends);
            Assert.Empty(rig.Said);
            gate.MakeLine(ini);
            Assert.Equal(["1683"], rig.Said);
            rig.Said.Clear();
            gate.ReleaseRef();
            Assert.True(gate.Freed);
        }
        Assert.Equal(1, coloured.Gates1C.Count);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_chosen_one_and_its_neighbours_have_their_names() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        galaxy.Client->Shift90 = Vector2.Zero;
        var system = System(1, default);
        galaxy.Systems.Add(1, system);
        var middle = galaxy.Add(10, 1, default);
        Vector3[] around = [new(20f, 0f, 0f), new(0f, 20f, 0f), new(-20f, 0f, 0f), new(-20f, -20f, 0f)];
        for (uint i = 0; i < 4; i++) galaxy.Add(20 + i, 1, around[i]);
        system.Place(galaxy.Client);
        middle.AddToScene(galaxy.Scene);
        var name = middle.Name!;

        // Without gates: above it.
        middle.Show(true, true, true, true);
        Assert.Equal((new Vector3(0f, 2f, 0f), 2, 0, 0), (PlaceOf(name), name.Style.Dword2C, name.Style.Dword30, name.Field440));
        Assert.Same(galaxy.Scene, name.PeekScene());
        Near(new Vector3(0.8f, 0.4f, 0f), new Vector3(name.Colour494.X, name.Colour494.Y, name.Colour494.Z));
        Assert.Equal(name.Colour494, name.Colour4A4);
        Near(new Vector3(0.8f, 0.4f, 0f), ColourOf(middle.RenderObject!));
        Assert.False(middle.RenderObject!.IsHidden());

        // With them: in the middle of the widest gap, and read from the left.
        void Check(Vector3 place, int side, Vector3 along)
        {
            middle.Show(true, true, true, true);
            Near(place, PlaceOf(name));
            Assert.Equal((0, side), (name.Style.Dword2C, name.Style.Dword30));
            Near(along, new Vector3(name.Transform.M11, name.Transform.M21, name.Transform.M31));
            Near(new Vector3(-along.Y, along.X, 0f), new Vector3(name.Transform.M12, name.Transform.M22, name.Transform.M32));
        }
        var right = galaxy.AddGate(10, 20);
        right.AddToScene(galaxy.Scene);
        Check(new Vector3(-2f, 0f, 0f), 4, new Vector3(1f, 0f, 0f));
        galaxy.AddGate(10, 22);
        float half = MathF.Sqrt(0.5f);
        Check(new Vector3(0f, -2f, 0f), 3, new Vector3(0f, -1f, 0f)); // two gaps as wide: the first one, from -pi to 0
        galaxy.AddGate(10, 23); // at -135 degrees: from 0 to 180 is the widest
        Check(new Vector3(0f, 2f, 0f), 3, new Vector3(0f, 1f, 0f));
        galaxy.AddGate(10, 21); // from -135 to 0 now
        float at = -67.5f * MathF.PI / 180f;
        Check(new Vector3(MathF.Cos(at), MathF.Sin(at), 0f) * 2f, 3, new Vector3(MathF.Cos(at), MathF.Sin(at), 0f));

        // The names of the neighbours stand along the lines, 2 away from the middle.
        void CheckNeighbour(uint hash, Vector3 place, int side, Vector3 along)
        {
            var other = galaxy.Sectors[hash]!.Name!;
            Near(place, PlaceOf(other));
            Assert.Equal((0, side, 0), (other.Style.Dword2C, other.Style.Dword30, other.Field440));
            Near(along, new Vector3(other.Transform.M11, other.Transform.M21, other.Transform.M31));
            Near(new Vector3(0.2f, 0.6f, 1f), new Vector3(other.Colour494.X, other.Colour494.Y, other.Colour494.Z));
        }
        CheckNeighbour(20, new Vector3(2f, 0f, 0f), 3, new Vector3(1f, 0f, 0f));
        CheckNeighbour(21, new Vector3(0f, 2f, 0f), 3, new Vector3(0f, 1f, 0f));
        CheckNeighbour(22, new Vector3(-2f, 0f, 0f), 4, new Vector3(1f, 0f, 0f));
        CheckNeighbour(23, new Vector3(-2f * half, -2f * half, 0f), 4, new Vector3(half, half, 0f));
        Assert.Same(galaxy.Scene, galaxy.Sectors[20]!.Name!.PeekScene());
        Assert.Equal(2, galaxy.Sectors[20]!.Name!.RefCount); // put into it once, though shown again and again
        Assert.Null(galaxy.Sectors[21]!.Name!.PeekScene()); // its line is in no scene

        // Another one is chosen.
        name.Field420 = 5;
        middle.Show(false, true, true, false);
        Assert.Equal((2, 0, 2), (name.Field440, name.Field420, galaxy.Sectors[22]!.Name!.Field440));
        Assert.True(middle.RenderObject!.IsHidden());
        Near(new Vector3(0.2f, 0.6f, 1f), ColourOf(middle.RenderObject!));
        name.RemoveFromScene();
        name.RestartText(0);
        middle.Show(true, true, true, false);
        Assert.Equal(0, name.Field440); // in no scene: left alone
        Assert.Empty(rig.Said);

        EnbAllocations.None(200, () =>
        {
            middle.Show(true, true, true, true);
            middle.Show(true, false, true, false);
            middle.Turn();
        });
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void They_come_into_a_scene_and_are_hit_by_a_line() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        galaxy.Client->Shift90 = Vector2.Zero;
        var system = System(1, default);
        galaxy.Systems.Add(1, system);
        var sector = galaxy.Add(10, 1, default);
        var planet = galaxy.Add(11, 1, new Vector3(20f, 8f, 0f), 8);
        system.Place(galaxy.Client);
        Assert.False(sector.AddToScene(null));
        Assert.Equal(["1058"], rig.Said);
        rig.Said.Clear();
        Assert.Null(sector.RemoveFromScene());
        Assert.True(sector.AddToScene(galaxy.Scene));
        Assert.False(sector.AddToScene(galaxy.Scene));
        Assert.True(sector.RenderObject!.PeekScene() == galaxy.Scene && sector.Dot!.PeekScene() == galaxy.Scene && sector.Name!.PeekScene() is null);
        Assert.Same(galaxy.Scene, sector.RemoveFromScene());
        Assert.True(sector.RenderObject!.PeekScene() is null && sector.Dot!.PeekScene() is null);
        Assert.True(system.AddToScene(galaxy.Scene));

        var before = planet.RenderObject!.Transform;
        planet.Turn();
        var after = planet.RenderObject!.Transform;
        float c = MathF.Cos(0.01f), s = MathF.Sin(0.01f);
        Near(new Vector3(before.M11 * c + before.M12 * s, before.M12 * c - before.M11 * s, before.M14), new Vector3(after.M11, after.M12, after.M14));
        Near(new Vector3(before.M21 * c + before.M22 * s, before.M22 * c - before.M21 * s, before.M24), new Vector3(after.M21, after.M22, after.M24));
        system.Turn();
        Assert.Equal(["194"], rig.Said);
        rig.Said.Clear();

        var line = EnbLineEffectObject.MakeLineSeg(10f, 4f, 50f, 10f, 4f, -50f);
        ref readonly var box = ref planet.RenderObject!.GetBoundingBox();
        Assert.True(planet.IsHit(line, out var place));
        Near(new Vector3(10f, 4f, box.Center.Z + box.Extent.Z), place);
        Assert.False(sector.IsHit(line, out _));
        // Beside the box, but within the sphere.
        float beside = (box.Extent.X + planet.RenderObject.GetBoundingSphere().Radius) / 2f;
        Assert.True(beside > box.Extent.X);
        Assert.False(planet.IsHit(EnbLineEffectObject.MakeLineSeg(10f + beside, 4f, 50f, 10f + beside, 4f, -50f), out _));

        var gate = galaxy.AddGate(10, 11); // from (0, 0) to (10, 4)
        Assert.Equal(0f, gate.DistanceTo(new Vector2(5f, 2f)), 5);
        Assert.Equal(10f / MathF.Sqrt(116f), gate.DistanceTo(new Vector2(5f, 3f)), 5);
        Assert.Equal((-1f, -1f, -1f, -1f), (gate.DistanceTo(new Vector2(11.6f, 4f)), gate.DistanceTo(new Vector2(-1.6f, 0f)), gate.DistanceTo(new Vector2(10f, 5.6f)), gate.DistanceTo(new Vector2(0f, -1.6f))));
        Assert.True(gate.DistanceTo(new Vector2(11.4f, 5.4f)) > 0f && gate.DistanceTo(new Vector2(-1.4f, -1.4f)) > 0f);
        var back = galaxy.AddGate(11, 10);
        Assert.Equal((-1f, -1f), (back.DistanceTo(new Vector2(11.6f, 4f)), back.DistanceTo(new Vector2(0f, -1.6f))));
        Assert.Equal(10f / MathF.Sqrt(116f), back.DistanceTo(new Vector2(5f, 3f)), 5);
        var none = galaxy.AddGate(10, 10);
        Assert.Equal(1f, none.DistanceTo(new Vector2(0.6f, 0.8f)), 5);

        ((EnbGalaxyMapRenderObj)system.RenderObject!).SetPulse(true);
        system.StopPulse();
        Assert.Equal(0u, ((EnbGalaxyMapRenderObj)system.RenderObject!).PulseClock);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void They_are_found_and_walked_as_in_retail() => Rig.With(rig =>
    {
        var table = new EnbGalaxyMapPartTable<EnbGalaxyMapGatePart>();
        List<uint> Walk()
        {
            var keys = new List<uint>();
            for (var node = table.First; node is not null; node = table.After(node)) keys.Add(node.Key);
            return keys;
        }
        var gate = Gate(1, 2);
        Assert.True(table.First is null && table.Find(3) is null && table.BucketCount == 193);
        foreach (uint key in (uint[])[195, 5, 2, 388, 192]) table.Set(key, gate);
        // By the bucket, 193 of them, and in one the newest first: 195, 2 and 388 are all in the bucket 2.
        Assert.Equal([388u, 2, 195, 5, 192], Walk());
        Assert.Equal((6, 5), (gate.RefCount, table.Count));
        var other = Gate(3, 4);
        table.Set(2, other); // in its place
        Assert.Equal([388u, 2, 195, 5, 192], Walk());
        Assert.True(table.Find(2)!.Part == other && table.Find(195)!.Part == gate && table.Find(195 + 193 * 2) is null);
        Assert.Equal((5, 2, 5), (gate.RefCount, other.RefCount, table.Count));
        table.Erase(table.Find(2));
        table.Erase(null);
        Assert.Equal([388u, 195, 5, 192], Walk());
        Assert.Equal((1, 4), (other.RefCount, table.Count));
        // More than there are buckets: 389 now, and each chain turned round.
        table.Set(4 + 389, gate);
        table.Set(4, gate);
        for (uint key = 1000; table.Count < 193; key++) table.Set(key, gate);
        Assert.Equal(193, table.BucketCount);
        table.Set(9999, gate);
        Assert.Equal((389, 194), (table.BucketCount, table.Count));
        var after = Walk();
        Assert.Equal(194, after.Count);
        Assert.Equal(after.OrderBy(key => key % 389), after);
        Assert.True(after.IndexOf(393) < after.IndexOf(4)); // 393 was in another bucket, 7, and went over after the 4
        while (table.First is { } node) table.Erase(node);
        Assert.Equal((1, 0), (gate.RefCount, table.Count));
        gate.ReleaseRef();
        other.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sector_of_no_type_does_nothing() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var system = System(1, default);
        galaxy.Systems.Add(1, system);
        foreach (int type in new[] { -1, 0, 5, 9, 10, 12, int.MaxValue })
        {
            rig.Said.Clear();
            var none = galaxy.Add((uint)type, 1, default, type);
            Assert.Equal(["1340"], rig.Said);
            Assert.True(none.RenderObject is null && none.Name is null && none.Dot is null);
            Assert.False(none.AddToScene(galaxy.Scene));
            Assert.Null(none.RemoveFromScene());
            none.Show(true, true, true, true);
            none.Turn();
            none.SetScale(Vector3.One);
            Assert.False(none.IsHit(default, out _));
            Assert.Equal(["1340", "1516", "1485", "1144"], rig.Said);
        }
        rig.Said.Clear();
        system.Place(galaxy.Client);
        Assert.Equal(7, rig.Said.Count(x => x == "1409"));
        galaxy.Add(30, 1, default);
        var gate = galaxy.AddGate(30, 9);
        rig.Said.Clear();
        galaxy.Sectors[30]!.Show(true, true, true, true);
        Assert.Empty(rig.Said);
        gate.DistanceTo(default);
        Assert.Equal(["1171"], rig.Said);
        system.Clear();
        rig.Said.Clear();
        system.Place(galaxy.Client);
        system.StopPulse();
        Assert.Equal(["1245", "1299"], rig.Said);
        Assert.Equal(new Vector3(0.35f), galaxy.Sectors[30]!.Colour(true));
        Assert.Equal(["1245", "1299", "1441"], rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_galaxies_leave_nothing_behind() => Rig.With(rig =>
    {
        var ini = EnbRenderStateListStore.ReadIni(rig.Files, "galaxy_map_c.ini")!;
        var scene = new EnbSimpleSceneClass();
        uint before = 0;
        for (int round = 0; round < 101; round++)
        {
            EnbRenderObjClass[] kept;
            using (var galaxy = new Galaxy())
            {
                galaxy.Systems.Add(1, System(1, default));
                for (uint i = 0; i < 6; i++) galaxy.Add(i, 1, new Vector3(i * 3f, i, 0f), 6 + (int)(i & 1));
                galaxy.Systems[1]!.Place(galaxy.Client);
                for (uint i = 1; i < 6; i++) galaxy.AddGate(0, i).MakeLine(ini);
                EnbGalaxyMapPart[] all = [.. galaxy.Systems.Values, .. galaxy.Sectors.Values, .. galaxy.Gates];
                foreach (var part in all) part.AddToScene(scene);
                galaxy.Sectors[0]!.Show(true, true, true, true);
                galaxy.Sectors[0]!.Show(true, true, true, false);
                foreach (var sector in galaxy.Sectors.Values) sector!.Name!.RemoveFromScene();
                kept = [.. all.Select(p => p.RenderObject!), .. galaxy.Sectors.Values.Select(p => p!.Dot!), .. galaxy.Sectors.Values.Select(p => (EnbRenderObjClass)p!.Name!)];
                Assert.All(kept, o => Assert.Equal(o.PeekScene() is null ? 1 : 2, o.RefCount));
            }
            Assert.All(kept, o => Assert.True(o.Freed && o.PeekScene() is null));
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 0) before = used;
            else Assert.Equal(before, used);
        }
    });
}
