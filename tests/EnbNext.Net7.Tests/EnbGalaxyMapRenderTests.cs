using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The galaxy map itself (galaxy_map_render.cpp, its second part), with the installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapRenderTests
{
    private static readonly Vector3 Blue = new(0f, 0.5f, 1f), Plain = new(0.2f, 0.6f, 1f), Turned = new(0.8f, 0.4f, 0f);

    /// <summary>A client's galaxy, the map of it, and the end of both.</summary>
    private sealed class Galaxy : IDisposable
    {
        public readonly EnbGalaxyMapClient* Client = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        public readonly EnbGalaxyMapRender Map;
        public readonly EnbSimpleSceneClass Scene = new();
        public readonly EnbCameraClass Camera = new();

        public Galaxy()
        {
            EnbGalaxyMapClient.Construct(Client, true);
            (Client->SystemScale88, Client->SectorScale8C, Client->Shift90) = (1f, 1f, Vector2.Zero);
            byte* known = stackalloc byte[64];
            new Span<byte>(known, 64).Fill(0xFF);
            Client->Known80 = EnbRetailHeap.AllocateMemory<EnbBitSet>();
            Client->Known80->Construct(known, 64);
            Map = new EnbGalaxyMapRender(Client);
        }

        public static void Name(EnbHeapString* to, string name)
        {
            fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) to->Assign(text);
        }

        public Galaxy System(uint hash, float x, float y)
        {
            var system = EnbGalaxyMapSystem.New();
            system->HashId0C = hash;
            Name(&system->Name10, "S" + hash);
            system->Colour20 = Blue;
            system->Position2C = new Vector3(x, y, 0f);
            system->Scale38 = 1f;
            EnbGalaxyMapData.Add(&Client->Data, system);
            EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
            return this;
        }

        public Galaxy Sector(uint hash, uint system, float x, float y, int type = 6)
        {
            var sector = EnbGalaxyMapSector.New();
            sector->HashId0C = hash;
            sector->SystemHashId10 = system;
            Name(&sector->Name14, "N" + hash);
            sector->Type24 = type;
            sector->Position28 = new Vector3(x, y, 0f);
            EnbGalaxyMapData.Add(&Client->Data, sector);
            EnbHeapRefCountClass.ReleaseRef(&sector->Entry.Base);
            return this;
        }

        public Galaxy Gate(uint from, uint to)
        {
            var gate = EnbGalaxyMapGate.New();
            gate->SectorHashId0C = from;
            gate->SectorHashId10 = to;
            EnbGalaxyMapData.Add(&Client->Data, gate);
            EnbHeapRefCountClass.ReleaseRef(&gate->Entry.Base);
            return this;
        }

        public EnbGalaxyMapSectorPart this[uint hash] => Map.Sectors44.Find(hash)!.Part!;

        /// <summary>The mouse over a place of the plane.</summary>
        public void Point(float x, float y)
        {
            Camera.SetPosition(new Vector3(x, y, 100f));
            Map.SetMouse(0.5f, 0.5f);
        }

        /// <summary>Another version, made at once.</summary>
        public Galaxy Make(Rig rig)
        {
            Client->Version78++;
            rig.Pass(2000);
            Assert.True(Map.Step(false));
            return this;
        }

        public void Dispose()
        {
            Map.Destroy();
            Assert.Equal((0, 0, 0, 0), (Map.Systems2C.Count, Map.Sectors44.Count, Map.Gates5C.Count, Map.Turning74.Count));
            EnbGalaxyMapClient.Destruct(Client);
            EnbRetailHeap.FreeMemory(Client);
            Camera.ReleaseRef();
            Scene.ReleaseRef();
        }
    }

    /// <summary>Two systems with a way between them, and one of a sector alone.</summary>
    private static Galaxy Two(Rig rig, bool open = true)
    {
        var galaxy = new Galaxy();
        galaxy.System(1, 0f, 0f).System(2, 100f, 0f);
        galaxy.Sector(10, 1, 0f, 0f).Sector(11, 1, 20f, 8f, 7).Sector(20, 2, 0f, 0f);
        galaxy.Gate(10, 11).Gate(10, 20).Gate(20, 10).Gate(11, 10); // 5 to 8 in the list
        galaxy.Make(rig);
        if (open) galaxy.Map.Open(galaxy.Scene, galaxy.Camera);
        return galaxy;
    }

    private static List<uint> Keys<T>(EnbGalaxyMapPartTable<T> parts) where T : EnbGalaxyMapPart
    {
        var keys = new List<uint>();
        for (var node = parts.First; node is not null; node = parts.After(node)) keys.Add(node.Key);
        return keys;
    }

    private static Vector3 PlaceOf(EnbRenderObjClass obj) => EnbGalaxyLineRenderObj.PlaceOf(obj);

    private static void Near(Vector3 expected, Vector3 actual, float by = 1e-4f) => Assert.True((expected - actual).Length() < by, expected + " " + actual);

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

    // The colour ColourOf reads.
    private static void Paint(EnbRenderObjClass obj, Vector3 colour)
    {
        if (obj.GetMaterialInfo() is { IsNull: false } info)
        {
            info.VertexMaterials[0]!.SetEmissive(colour);
            info.ReleaseRef();
            return;
        }
        var sub = obj.GetSubObject(0)!;
        Paint(sub, colour);
        sub.ReleaseRef();
    }

    private static EnbGalaxyLineRenderObj Line(EnbGalaxyMapGatePart gate) => (EnbGalaxyLineRenderObj)gate.RenderObject!;

    [InstalledRetailFact(windowsOnly: true)]
    public void The_order_is_that_of_the_clients_tables() => Rig.With(rig =>
    {
        // 5 and 3 are in buckets of their own; 196 = 3 + 193 is in that of 3, where the newest is the first.
        List<uint> Of(uint[] sent, out uint first)
        {
            using var galaxy = new Galaxy();
            galaxy.System(1, 0f, 0f);
            foreach (uint hash in sent) galaxy.Sector(hash, 1, hash, 0f);
            foreach (uint to in sent) galaxy.Gate(5, to);
            galaxy.Make(rig);
            var sectors = galaxy.Map.Systems2C.Find(1)!.Part!.Sectors1C;
            var order = new List<uint>();
            foreach (var part in sectors.AsSpan()) order.Add(part.Sector->HashId0C);
            // As the walk over the client's own table.
            var walk = new List<uint>();
            for (var node = galaxy.Client->Data.Sectors2C.First; node != null; node = galaxy.Client->Data.Sectors2C.After(node)) walk.Add(node->Key);
            Assert.Equal(walk, order);
            // The map's own table has them the other way round in the one bucket.
            Assert.Equal([walk[1], walk[0], 5], Keys(galaxy.Map.Sectors44));
            first = galaxy[5].Gates1C[0].Ends.To!.Sector->HashId0C;
            // Made anew, the lists have the same order, and each only once.
            galaxy.Make(rig);
            Assert.Equal((3, order[0]), (sectors.Count, sectors[0].Sector->HashId0C));
            Assert.Equal(3, galaxy[5].Gates1C.Count);
            return order;
        }

        Assert.Equal([196u, 3, 5], Of([5, 3, 196], out uint first));
        Assert.Equal(5u, first); // the gates go by their place in the list
        Assert.Equal([3u, 196, 5], Of([196, 5, 3], out first));
        Assert.Equal(196u, first);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_is_made_from_the_galaxy_once_a_second_at_most() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var map = galaxy.Map;
        galaxy.System(1, 0f, 0f).Sector(10, 1, 0f, 0f);
        rig.Pass(1);
        Assert.False(map.Step(false)); // no version yet
        galaxy.Client->Version78 = 1;
        Assert.True(map.Step(false));
        Assert.False(map.Step(false));
        Assert.Equal((1, 1), (map.Systems2C.Count, map.Sectors44.Count));
        galaxy.Sector(11, 1, 4f, 0f, 8);
        galaxy.Client->Version78 = 2;
        rig.Pass(1000);
        Assert.False(map.Step(false));
        rig.Pass(1);
        Assert.True(map.Step(false));
        Assert.Equal((2, 1), (map.Sectors44.Count, map.Turning74.Count));
        Assert.True(map.Step(true)); // at once
        Assert.Equal((2, 1), (map.Sectors44.Count, map.Turning74.Count));

        // What is in no galaxy more goes with its system and its gates; a sector without its system and a gate without its sector are taken out again.
        galaxy.System(2, 50f, 0f).Sector(20, 2, 0f, 0f).Gate(10, 11).Gate(11, 20).Gate(10, 99).Sector(30, 9, 0f, 0f);
        galaxy.Make(rig);
        Assert.Equal([10u, 11, 20], Keys(map.Sectors44));
        Assert.Equal((2, 2), (map.Systems2C.Count, map.Gates5C.Count));
        var (sector, system, gate) = (galaxy[11], map.Systems2C.Find(2)!.Part!, galaxy[10].Gates1C[0]);
        EnbGalaxyMapData.Remove(&galaxy.Client->Data, (uint)sector.Entry->Id08);
        EnbGalaxyMapData.Remove(&galaxy.Client->Data, (uint)system.Entry->Id08);
        galaxy.Make(rig);
        Assert.True(sector.Freed && system.Freed && gate.Freed);
        Assert.Equal((1, 1, 0, 0, 0), (map.Systems2C.Count, map.Sectors44.Count, map.Gates5C.Count, map.Turning74.Count, galaxy[10].Gates1C.Count));
        Assert.Equal(1, map.Systems2C.Find(1)!.Part!.Sectors1C.Count);
        galaxy.Sector(11, 1, 4f, 0f); // the gates 10 to 11 and back were kept by the galaxy
        galaxy.Make(rig);
        Assert.Equal((2, 1), (map.Sectors44.Count, map.Gates5C.Count));
        gate = galaxy[10].Gates1C[0]; // the gate alone
        EnbGalaxyMapData.Remove(&galaxy.Client->Data, (uint)gate.Entry->Id08);
        galaxy.Make(rig);
        Assert.Equal((2, 0, true), (map.Sectors44.Count, map.Gates5C.Count, gate.Freed));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_has_its_bounds_and_the_view_of_the_whole() => Rig.With(rig =>
    {
        using (var none = new Galaxy())
        {
            none.Make(rig);
            Assert.Equal((Vector3.Zero, 10f), (none.Map.GetView(true).Center, none.Map.GetView(true).Radius)); // the installed file has no number of its own, or this one
        }
        using var galaxy = Two(rig);
        var map = galaxy.Map;
        var one = map.Systems2C.Find(1)!.Part!.RenderObject!.GetBoundingSphere();
        var two = map.Systems2C.Find(2)!.Part!.RenderObject!.GetBoundingSphere();
        Assert.True(one.Radius > two.Radius && one.Radius > 10f);
        Assert.Equal(one.Radius, map.Largest);
        var (least, most) = map.Bounds;
        Assert.Equal(new Vector2(one.Center.X - one.Radius - 10f, one.Center.Y - one.Radius - 10f), least);
        Assert.Equal(new Vector2(two.Center.X + two.Radius + 10f, one.Center.Y + one.Radius + 10f), most);
        var whole = map.GetView(true);
        Near(new Vector3((least.X + most.X) / 2f, (least.Y + most.Y) / 2f, 0f), whole.Center);
        Assert.Equal((most.X - least.X) / 2f, whole.Radius, 3);
        galaxy.Point(60f, 30f);
        var here = map.GetView(false);
        Near(new Vector3(60f, 30f, 0f), here.Center);
        Assert.Equal(one.Radius, here.Radius);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_bounds_begin_anew_with_each_version() => Rig.With(rig =>
    {
        using var galaxy = Two(rig);
        var map = galaxy.Map;
        float before = map.Largest;
        var two = map.Systems2C.Find(2)!.Part!.RenderObject!.GetBoundingSphere();
        Assert.True(before > two.Radius && two.Radius > 1f);
        EnbGalaxyMapData.Remove(&galaxy.Client->Data, (uint)map.Systems2C.Find(1)!.Part!.Entry->Id08);
        galaxy.Make(rig);
        Assert.Equal(two.Radius, map.Largest); // not that of the one that went
        EnbGalaxyMapData.Remove(&galaxy.Client->Data, (uint)map.Systems2C.Find(2)!.Part!.Entry->Id08);
        galaxy.Make(rig);
        Assert.Equal((0, 1f), (map.Systems2C.Count, map.Largest));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_map_higher_than_wide_is_shown_to_its_height() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        galaxy.System(1, 0f, 0f).System(2, 0f, 100f).Sector(10, 1, 0f, 0f).Sector(20, 2, 0f, 0f);
        galaxy.Make(rig);
        var (least, most) = galaxy.Map.Bounds;
        Assert.True(most.Y - least.Y > most.X - least.X + 50f);
        Assert.Equal((most.Y - least.Y) / 2f, galaxy.Map.GetView(true).Radius, 3);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_mouse_finds_a_system_its_sector_and_a_gate() => Rig.With(rig =>
    {
        using var galaxy = Two(rig);
        var map = galaxy.Map;
        var system = map.Systems2C.Find(1)!.Part!;
        var element = (EnbGalaxyMapRenderObj)system.RenderObject!;
        var gates = new[] { galaxy[10].Gates1C[0], galaxy[10].Gates1C[1], galaxy[20].Gates1C[0], galaxy[11].Gates1C[0] };
        Assert.Equal((true, false, false, true), (gates[0].IsWithin, gates[1].IsWithin, gates[2].IsWithin, gates[3].IsWithin));

        // Nothing: all icons, and the gates between the systems.
        galaxy.Point(60f, 30f);
        Near(new Vector3(60f, 30f, 0f), map.Point);
        Assert.Equal((null, null, null), map.Under);
        Assert.False(map.HasThingUnderMouse());
        void Lines(bool within, bool between) => Assert.Equal((!within, !between, !between, !within), (Line(gates[0]).FadesOutF4, Line(gates[1]).FadesOutF4, Line(gates[2]).FadesOutF4, Line(gates[3]).FadesOutF4));
        Lines(false, true);
        Assert.All(new uint[] { 10, 11, 20 }, hash => Assert.False(galaxy[hash].RenderObject!.IsHidden()));

        // The system: the gates within it.
        galaxy.Point(10f, 4f);
        Assert.Equal((system, null, null), map.Under);
        Assert.True(map.HasThingUnderMouse() && element.PulseClock == 1);
        Lines(true, false);
        Assert.False(galaxy[20].RenderObject!.IsHidden());
        Assert.Equal(0, element.NameElement!.Field440);
        var sphere = element.GetBoundingSphere();
        Assert.Equal((sphere.Center, sphere.Radius), (map.GetView(false).Center, map.GetView(false).Radius));
        Assert.Equal(sphere.Radius * 2f, map.GetView(true).Radius);

        // One of its sectors: it alone, with its gates, and no names of systems.
        galaxy.Point(20f, 8f);
        Assert.Equal((system, galaxy[11], null), map.Under);
        Assert.Equal((true, false, true), (galaxy[10].RenderObject!.IsHidden(), galaxy[11].RenderObject!.IsHidden(), galaxy[20].RenderObject!.IsHidden()));
        Near(Turned, ColourOf(galaxy[11].RenderObject!));
        Assert.Equal((false, 2), (Line(gates[3]).FadesOutF4, element.NameElement!.Field440));
        Assert.Same(galaxy.Scene, galaxy[10].Name!.PeekScene()); // the name of the one at the end of its gate
        element.PulseClock = 77;
        galaxy.Point(20f, 8.1f);
        Assert.Equal(77u, element.PulseClock);

        // A gate between the systems, when it is near but not under the mouse: only its line, and that of the way back, and the names of its ends.
        galaxy.Point(60f, 0.5f);
        Assert.Equal((null, null, gates[1]), map.Under);
        Assert.Equal(0u, element.PulseClock);
        Lines(false, true);
        Assert.All(new uint[] { 10, 11, 20 }, hash => Assert.True(galaxy[hash].RenderObject!.IsHidden()));
        Assert.Equal(0, element.NameElement!.Field440);

        // It stays, though the other is as near; beside it by more than 1.5, or right on it, there is none.
        galaxy.Point(60f, -1.4f);
        Assert.Same(gates[1], map.Under.Gate);
        galaxy.Point(60f, 1.6f);
        Assert.Equal((null, null, null), map.Under);
        galaxy.Point(60f, 0f);
        Assert.Null(map.Under.Gate);
        galaxy.Point(10f, 4f);
        map.LeaveMouse();
        Assert.Equal((null, null, null, 0u), (map.Under.System, map.Under.Sector, map.Under.Gate, element.PulseClock));
        Lines(false, true);
        Assert.Empty(rig.Said);

        // Both systems at one place of the mouse: the one it is nearer to in height does not matter, the nearest hit does.
        EnbAllocations.None(100, () =>
        {
            galaxy.Point(60f, 30f);
            galaxy.Point(10f, 4f);
            galaxy.Point(20f, 8f);
            galaxy.Point(60f, 0.5f);
            galaxy.Point(40f, 0.5f);
            map.Step(false);
            map.LeaveMouse();
        });
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_first_of_two_things_at_one_place_is_taken() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var map = galaxy.Map;
        galaxy.System(1, 0f, 0f).System(194, 0f, 0f).Sector(10, 1, 0f, 0f).Sector(203, 194, 0f, 0f).Sector(12, 1, 0f, 0f);
        galaxy.System(2, 100f, 0f).Sector(20, 2, 0f, 0f).Sector(11, 1, 20f, 8f).Gate(10, 20).Gate(11, 20);
        galaxy.Make(rig);
        map.Open(galaxy.Scene, galaxy.Camera);
        galaxy.Point(0f, 0f);
        Assert.Same(map.Systems2C.First!.Part, map.Under.System);
        Assert.NotSame(map.Systems2C.First.Part, map.Systems2C.Find(1)!.Part == map.Systems2C.First.Part ? map.Systems2C.Find(194)!.Part : map.Systems2C.Find(1)!.Part);
        Assert.Same(map.Under.System!.Sectors1C[0], map.Under.Sector);

        // From aside: the line goes on behind the point the way it came.
        var camera = galaxy.Camera;
        float half = MathF.Sqrt(0.5f);
        camera.SetTransform(new EnbMatrix3D { M11 = half, M13 = -half, M14 = -100f, M22 = 1f, M24 = 0f, M31 = half, M33 = half, M34 = 100f });
        map.SetMouse(0.5f, 0.5f);
        Near(Vector3.Zero, map.Point, 1e-3f);
        Assert.NotNull(map.Under.System);
        camera.SetTransform(new EnbMatrix3D { M11 = 1f, M22 = half, M23 = -half, M24 = -100f, M32 = half, M33 = half, M34 = 100f });
        map.SetMouse(0.5f, 0.5f);
        Near(Vector3.Zero, map.Point, 1e-3f);
        Assert.NotNull(map.Under.System);

        // The gate the mouse came to stays, though another is nearer by now.
        camera.SetTransform(EnbMatrix3D.Identity);
        var (first, second) = (galaxy[10].Gates1C[0], galaxy[11].Gates1C[0]);
        galaxy.Point(90f, 0.4f);
        Assert.Same(first, map.Under.Gate);
        galaxy.Point(90f, 0.7f);
        Assert.Same(first, map.Under.Gate);
        map.LeaveMouse();
        galaxy.Point(90f, 0.7f);
        Assert.Same(second, map.Under.Gate);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Of_two_gates_as_near_the_first_and_none_within_a_system() => Rig.With(rig =>
    {
        using var galaxy = Two(rig);
        var map = galaxy.Map;
        // The way there and the way back lie on one line: the first of the walk.
        EnbGalaxyMapGatePart? first = null;
        for (var node = map.Gates5C.First; node is not null && first is null; node = map.Gates5C.After(node))
            if (!node.Part!.IsWithin) first = node.Part;
        galaxy.Point(60f, 0.5f);
        Assert.True(ReferenceEquals(first, map.Under.Gate));

        // A system without its icon is not under the mouse, and the way between its sectors is not either.
        map.LeaveMouse();
        map.Systems2C.Find(1)!.Part!.Clear();
        galaxy.Point(10f, 4.5f);
        Assert.True(map.Under.System is null && map.Under.Gate is null);
        Assert.InRange(galaxy[11].Gates1C[0].DistanceTo(new Vector2(10f, 4.5f)), 0.1f, 1f); // near enough
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_ends_of_a_gate_have_their_names_along_it() => Rig.With(rig =>
    {
        using var galaxy = Two(rig);
        var map = galaxy.Map;
        EnbInterfaceTextElementRenderObj from = galaxy[10].Name!, to = galaxy[20].Name!;
        galaxy.Point(60f, 0.5f);
        var gate = map.Under.Gate!;
        Assert.Same(galaxy[20], gate.Ends.To);
        // Both on the line, under the mouse: the second end's to the right.
        Near(new Vector3(60f, 0f, 0f), PlaceOf(from));
        Near(new Vector3(60f, 0f, 0f), PlaceOf(to));
        Near(new Vector3(1f, 0f, 0f), new Vector3(to.Transform.M11, to.Transform.M21, 0f));
        Assert.Equal((1, 3, 2, 4), (to.Style.Dword2C, to.Style.Dword30, from.Style.Dword2C, from.Style.Dword30));
        Assert.True(from.PeekScene() == galaxy.Scene && to.PeekScene() == galaxy.Scene);
        Assert.Equal((0, 0), (from.Field440, to.Field440));
        Near(Plain, ColourOf(galaxy[10].RenderObject!));
        Near(Turned, ColourOf(galaxy[20].RenderObject!));
        Near(Plain, from.Colour494.AsVector3());
        Near(Turned, to.Colour494.AsVector3());
        var end = map.GetView(false);
        Assert.Equal(galaxy[20].RenderObject!.GetBoundingSphere().Center, end.Center);
        Assert.Equal(map.Largest, end.Radius);
        var both = map.GetView(true);
        Near(new Vector3(50f, 0f, 0f), both.Center);
        Assert.Equal(50f, both.Radius, 3);

        // Along it to the second end nothing changes; back past where it began the first one is chosen; and again.
        Vector3 other = new(0.1f, 0.2f, 0.3f);
        Paint(galaxy[20].RenderObject!, other);
        galaxy.Point(70f, 0.5f);
        Near(other, ColourOf(galaxy[20].RenderObject!)); // the colours are not even set again
        Paint(galaxy[20].RenderObject!, Turned);
        Near(new Vector3(60f, 0f, 0f), PlaceOf(to)); // the names stay
        galaxy.Point(50f, 0.5f);
        Near(Turned, ColourOf(galaxy[10].RenderObject!));
        Near(Plain, ColourOf(galaxy[20].RenderObject!));
        Near(Turned, from.Colour494.AsVector3());
        Near(Plain, to.Colour494.AsVector3());
        Assert.Equal(galaxy[10].RenderObject!.GetBoundingSphere().Center, map.GetView(false).Center);
        galaxy.Point(61f, 0.5f);
        Near(Turned, ColourOf(galaxy[20].RenderObject!));
        galaxy.Point(50f, 0.5f);
        Assert.True(gate.IsAway19);
        galaxy.Point(60f, 30f);
        galaxy.Point(40f, -0.5f); // it remembers which end it was
        Near(Turned, ColourOf(galaxy[10].RenderObject!));
        Near(new Vector3(40f, 0f, 0f), PlaceOf(to));

        // A line that goes to the left: turned round, so that it can be read, and the sides change.
        map.LeaveMouse();
        var back = galaxy[20].Gates1C[0];
        back.ShowEnds(new Vector3(30f, 1f, 0f));
        Near(new Vector3(30f, 0f, 0f), PlaceOf(to));
        Near(new Vector3(1f, 0f, 0f), new Vector3(to.Transform.M11, to.Transform.M21, 0f));
        Assert.Equal((1, 3, 2, 4), (to.Style.Dword2C, to.Style.Dword30, from.Style.Dword2C, from.Style.Dword30));
        Assert.False(Line(gate).FadesOutF4 || Line(back).FadesOutF4);
        // Aslant: at 90 degrees to the line, to the nearest point of it.
        var slant = galaxy[10].Gates1C[0]; // to (20, 8)
        slant.ShowEnds(new Vector3(10f - 0.8f, 4f + 2f, 0f));
        Near(new Vector3(10f, 4f, 0f), PlaceOf(galaxy[11].Name!), 1e-3f);
        slant.ShowEnds(new Vector3(10f + 0.8f, 4f - 2f, 0f));
        Near(new Vector3(10f, 4f, 0f), PlaceOf(galaxy[11].Name!), 1e-3f);
        float length = MathF.Sqrt(464f);
        Near(new Vector3(20f / length, 8f / length, 0f), new Vector3(from.Transform.M11, from.Transform.M21, 0f));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_mark_stands_on_the_players_sector() => Rig.With(rig =>
    {
        using var galaxy = Two(rig, false);
        var (map, mark) = (galaxy.Map, galaxy.Map.Mark!);
        Assert.False(map.SetHome(99));
        Assert.True(map.SetHome(20));
        Assert.Null(mark.PeekScene());
        map.Open(galaxy.Scene, galaxy.Camera);
        Assert.Same(galaxy.Scene, galaxy[10].RenderObject!.PeekScene());
        Assert.Same(galaxy.Scene, galaxy[10].Gates1C[0].RenderObject!.PeekScene());
        Assert.Same(galaxy.Scene, map.Systems2C.Find(1)!.Part!.RenderObject!.PeekScene());
        Assert.True(map.SetHome(20));
        Assert.Same(galaxy.Scene, mark.PeekScene());
        Near(new Vector3(100f, 0f, 0f), PlaceOf(mark));
        Near(Turned, ColourOf(mark));
        Assert.True(map.GetHomeView(out var view));
        Assert.Equal(map.Systems2C.Find(2)!.Part!.RenderObject!.GetBoundingSphere().Center, view.Center);
        Assert.Equal(10f, view.Radius);
        Assert.Same(map.Systems2C.Find(2)!.Part, map.Under.System);

        // It turns, as the planet does, but not in the step that makes the map anew.
        var before = mark.Transform;
        var planet = galaxy[11].RenderObject!.Transform;
        Assert.False(map.Step(false));
        Assert.Equal(before.M11 * MathF.Cos(0.01f) + before.M12 * MathF.Sin(0.01f), mark.Transform.M11, 6);
        Assert.Equal(before.M12 * MathF.Cos(0.01f) - before.M11 * MathF.Sin(0.01f), mark.Transform.M12, 6);
        Assert.NotEqual(planet, galaxy[11].RenderObject!.Transform);
        before = mark.Transform;
        ((EnbGalaxyMapSector*)galaxy[20].Entry)->Position28 = new Vector3(5f, 0f, 0f);
        galaxy.Sector(12, 1, 1f, 1f);
        galaxy.Make(rig);
        Assert.Equal(before.M11, mark.Transform.M11);
        Near(new Vector3(105f, 0f, 0f), PlaceOf(mark)); // goes along
        Assert.Null(map.Under.System);
        Assert.Same(galaxy.Scene, galaxy[12].RenderObject!.PeekScene()); // a new one comes into the open map

        galaxy.Point(10f, 4f);
        map.SetHome(99);
        Assert.False(map.GetHomeView(out view));
        Assert.Equal((map.Systems2C.Find(1)!.Part, 10f), (map.Under.System, map.GetView(false).Radius < 10f ? 0f : 10f));
        map.LeaveMouse();
        Assert.Equal((map.GetView(true).Center, map.GetView(true).Radius), (view.Center, view.Radius));

        galaxy.Point(10f, 4f);
        map.Close();
        Assert.True(mark.PeekScene() is null && galaxy[10].RenderObject!.PeekScene() is null && galaxy[10].Gates1C[0].RenderObject!.PeekScene() is null);
        Assert.Null(map.Systems2C.Find(1)!.Part!.RenderObject!.PeekScene());
        Assert.Equal((1, 1, null), (galaxy.Scene.RefCount, galaxy.Camera.RefCount, map.Under.System));
        Assert.Empty(rig.Said);
        map.SetMouse(0.5f, 0.5f);
        map.Open(null, galaxy.Camera);
        map.Open(galaxy.Scene, null);
        Assert.Equal(["446", "336", "337"], rig.Said);
        Assert.Equal((1, 1), (galaxy.Scene.RefCount, galaxy.Camera.RefCount));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_place_in_the_picture_is_a_place_on_the_plane() => Rig.With(rig =>
    {
        using var galaxy = Two(rig);
        var (map, camera) = (galaxy.Map, galaxy.Camera);
        camera.SetProjectionBounds(new Vector2(-0.5f, -0.4f), new Vector2(0.5f, 0.4f));
        camera.SetPosition(new Vector3(3f, 7f, 100f));
        map.SetMouse(0f, 0f); // the upper left
        Near(new Vector3(3f - 50f, 7f + 40f, 0f), map.Point, 1e-3f);
        map.SetMouse(1f, 0.75f);
        Near(new Vector3(3f + 50f, 7f - 20f, 0f), map.Point, 1e-3f);
        Assert.Equal(new Vector3(3f + 0.25f, 7f - 0.1f, 99f), camera.UnProject(new Vector2(0.5f, -0.25f)));
        // Aslant, as the camera's own projection has it.
        var t = EnbMatrix3D.Identity with { M14 = 1f, M24 = -30f, M34 = 60f };
        (t.M22, t.M23, t.M32, t.M33) = (0.8f, -0.6f, 0.6f, 0.8f);
        camera.SetTransform(t);
        map.SetMouse(0.7f, 0.2f);
        Assert.Equal(0f, map.Point.Z, 4);
        camera.SetClipPlanes(1f, 1000f);
        Assert.Equal(0, camera.ProjectWorld(out var seen, map.Point));
        Assert.Equal((0.4f, 0.6f), (MathF.Round(seen.X, 3), MathF.Round(seen.Y, 3)));
        // Along the plane: where the camera is.
        (t.M22, t.M23, t.M32, t.M33) = (0f, -1f, 1f, 0f);
        camera.SetTransform(t);
        map.SetMouse(0.5f, 0.5f);
        Assert.Equal(new Vector3(1f, -30f, 60f), map.Point);

        // A camera on the plane itself, under the icons, is taken back first.
        camera.SetTransform(EnbMatrix3D.Identity with { M14 = 20f, M24 = 8f, M34 = 0.5f });
        map.SetMouse(0.5f, 0.5f);
        Assert.Same(galaxy[11], map.Under.Sector);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Senseless_entries_are_told_and_do_nothing() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        var map = galaxy.Map;
        galaxy.System(1, 0f, 0f).Sector(10, 1, 0f, 0f, 5).Sector(11, 1, 30f, 0f).Gate(10, 11).Gate(11, 11);
        galaxy.System(2, float.NaN, float.PositiveInfinity).Sector(20, 2, float.NaN, 0f).Gate(20, 11).Gate(11, 20);
        galaxy.Make(rig);
        Assert.NotEmpty(rig.Said); // the type that is none
        map.Open(galaxy.Scene, galaxy.Camera);
        Assert.True(map.SetHome(10));
        for (float x = -5f; x < 35f; x += 0.7f)
        {
            galaxy.Point(x, 0.4f);
            map.GetView(false);
            map.GetView(true);
            Assert.True(map.GetHomeView(out _));
            map.Step(false);
        }
        map.Under.System?.Clear();
        galaxy.Point(20f, 0.4f);
        map.GetView(true);
        map.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_installed_galaxy_is_shown() => Rig.With(rig =>
    {
        using var galaxy = new Galaxy();
        byte[] raw = File.ReadAllBytes(Path.Combine(EnbNext.Installation.EnbInstallDiscovery.RequireLauncher(), "database", "GalaxyMap.dat"));
        for (int at = 0; at < raw.Length; at += BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(at)))
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 8));
            fixed (byte* p = raw)
            {
                EnbByteBuffer body = default;
                body.ConstructView(p + at + 12, size, 0x400, false);
                EnbGalaxyMapClient.Apply(galaxy.Client, null, BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 4)), &body);
                body.Destruct();
            }
        }
        rig.Said.Clear();
        EnbGalaxyMapClient.LoadLayout(galaxy.Client);
        galaxy.Make(rig);
        var map = galaxy.Map;
        map.Open(galaxy.Scene, galaxy.Camera);
        Assert.True(map.Systems2C.Count > 10 && map.Sectors44.Count > 50 && map.Gates5C.Count > 50, $"{map.Systems2C.Count} {map.Sectors44.Count} {map.Gates5C.Count}");
        Assert.Empty(rig.Said);
        // Each sector is found where it stands, or one that lies over it.
        int own = 0;
        foreach (uint hash in Keys(map.Sectors44))
        {
            var place = PlaceOf(galaxy[hash].RenderObject!);
            galaxy.Point(place.X, place.Y);
            Assert.NotNull(map.Under.System);
            if (map.Under.Sector == galaxy[hash]) own++;
        }
        Assert.True(own > map.Sectors44.Count * 9 / 10, $"{own} of {map.Sectors44.Count}");
        map.Close();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_maps_leave_nothing_behind() => Rig.With(rig =>
    {
        uint before = 0;
        for (int round = 0; round < 101; round++)
        {
            EnbGalaxyMapPart[] parts;
            EnbRenderObjClass[] objects;
            using (var galaxy = Two(rig))
            {
                var map = galaxy.Map;
                map.SetHome(20);
                galaxy.Point(20f, 8f);
                galaxy.Point(60f, 0.5f);
                parts = [map.Systems2C.Find(1)!.Part!, map.Systems2C.Find(2)!.Part!, galaxy[10], galaxy[11], galaxy[20], .. galaxy[10].Gates1C.AsSpan()];
                galaxy.Make(rig);
                galaxy.Point(10f, 4f);
                objects = [map.Mark!, .. parts.Select(part => part.RenderObject!), galaxy[10].Name!, galaxy[20].Name!];
                if ((round & 1) == 0) map.Close(); // or freed as it is, open
                else foreach (var text in new[] { galaxy[10].Name!, galaxy[11].Name!, galaxy[20].Name! }) if (text.PeekScene() is not null) text.RemoveFromScene();
                if ((round & 1) == 0) foreach (var text in new[] { galaxy[10].Name!, galaxy[11].Name!, galaxy[20].Name! }) if (text.PeekScene() is not null) text.RemoveFromScene();
            }
            Assert.All(parts, part => Assert.True(part.Freed));
            if ((round & 1) == 0) Assert.All(objects, o => Assert.True(o.Freed, o.ToString()));
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) before = used;
            else if (round > 1) Assert.Equal(before, used);
        }
        Assert.Empty(rig.Said);
    });
}
