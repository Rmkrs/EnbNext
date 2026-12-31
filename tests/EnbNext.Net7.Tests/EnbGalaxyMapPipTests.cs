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

/// <summary>The scene of the galaxy map (galaxy_map_pip.cpp) and the base of the two map scenes (map_pip.cpp), with the installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapPipTests
{
    private sealed class Client : IEnbInterfaceClient
    {
        public EnbGalaxyMapClient* Map;
        public EnbAuxDataObject* Tree;
        public readonly List<string> Told = [];
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) => Told.Add(kind + new string((sbyte*)text) + plain);
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public EnbAuxDataObject* PlayerTree12C0 => Tree;
        public EnbGalaxyMapClient* Galaxy12A0 => Map;
        public int StartId1138 => 7;
    }

    internal sealed class View : EnbClientView;

    internal sealed class Window(EnbUiView view) : EnbInterfaceWindow(view, view.GetScene(), 0x84)
    {
        public readonly List<int> Used = [];
        public override bool OnAction(int id)
        {
            Used.Add(id);
            return true;
        }
    }

    /// <summary>A model with the two corners, and the part of it that names the place.</summary>
    internal sealed class Model : EnbRenderObjClass
    {
        public Vector2 TopLeft = new(-160f, 120f), BottomRight = new(40f, 20f);
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
        {
            var m = EnbMatrix3D.Identity;
            (m.M14, m.M24) = name is "tl" ? (TopLeft.X, TopLeft.Y) : (BottomRight.X, BottomRight.Y);
            return m;
        }
        public override int GetStaticSortLevel() => 12;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    internal sealed class Place(EnbRenderObjClass? model) : EnbRenderObjClass
    {
        public override EnbRenderObjClass? GetContainer() => model;
        public override int GetStaticSortLevel() => 8;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>The bare base, with bars.</summary>
    private sealed class Bare(bool hasGadget = true) : EnbMapPip(null, true)
    {
        public (EnbStarMapLineRenderObj, EnbStarMapLineRenderObj) Bars => (Across48!, Down4C!);
        protected override EnbPipSceneGadget? MakeGadget() => hasGadget ? new EnbGalaxyMapGadget(new Nothing(this)) : null;

        private sealed class Nothing(EnbMapPip pip) : IEnbGalaxyMapPip
        {
            public IEnbInterfaceClient? Client04 => null;
            public ref readonly EnbPipPlace Place14 => ref pip.Place14;
            public bool HasThingUnderMouse() => false;
            public void GoToThing(bool back) { }
            public void Pan(in Vector2 way) { }
            public void Turn(in Vector2 way) { }
            public void Zoom(float way) { }
        }
    }

    /// <summary>A view with a window, a client with a galaxy.</summary>
    private sealed class World : IDisposable
    {
        public readonly Client Client = new();
        public readonly View View = new();
        public readonly Window Window;
        public readonly Model Model = new();
        public readonly Place Place;

        public World(Rig rig, bool installed = false)
        {
            rig.Pass(10); // the first moment of the clock makes no map
            View.InitializeClientViewRenderResources();
            Window = new Window(View);
            View.Attach(Window);
            Place = new Place(Model);
            var map = Client.Map = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
            EnbGalaxyMapClient.Construct(map, false);
            byte* known = stackalloc byte[256];
            new Span<byte>(known, 256).Fill(0xFF);
            map->Known80 = EnbRetailHeap.AllocateMemory<EnbBitSet>();
            map->Known80->Construct(known, 256);
            if (installed)
            {
                byte[] raw = File.ReadAllBytes(Path.Combine(EnbNext.Installation.EnbInstallDiscovery.RequireLauncher(), "database", "GalaxyMap.dat"));
                fixed (byte* p = raw)
                    for (int at = 0; at < raw.Length; at += BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(at)))
                    {
                        EnbByteBuffer body = default;
                        body.ConstructView(p + at + 12, BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 8)), 0x400, false);
                        EnbGalaxyMapClient.Apply(map, null, BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 4)), &body);
                        body.Destruct();
                    }
            }
            else
            {
                (map->SystemScale88, map->SectorScale8C, map->Shift90) = (1f, 1f, Vector2.Zero);
                System(1, 0f, 0f);
                System(2, 100f, 0f);
                Sector(10, 1, 0f);
                Sector(11, 1, 20f);
                Sector(20, 2, 0f);
                var gate = EnbGalaxyMapGate.New();
                (gate->SectorHashId0C, gate->SectorHashId10) = (10, 20);
                EnbGalaxyMapData.Add(&map->Data, gate);
                EnbHeapRefCountClass.ReleaseRef(&gate->Entry.Base);
            }
            map->Version78 = 1;
        }

        private static void Name(EnbHeapString* to, string name)
        {
            fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) to->Assign(text);
        }

        private void System(uint hash, float x, float y)
        {
            var system = EnbGalaxyMapSystem.New();
            system->HashId0C = hash;
            Name(&system->Name10, "S" + hash);
            system->Position2C = new Vector3(x, y, 0f);
            system->Scale38 = 1f;
            EnbGalaxyMapData.Add(&Client.Map->Data, system);
            EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
        }

        private void Sector(uint hash, uint system, float x)
        {
            var sector = EnbGalaxyMapSector.New();
            (sector->HashId0C, sector->SystemHashId10, sector->Type24) = (hash, system, 6);
            Name(&sector->Name14, "N" + hash);
            sector->Position28 = new Vector3(x, 0f, 0f);
            EnbGalaxyMapData.Add(&Client.Map->Data, sector);
            EnbHeapRefCountClass.ReleaseRef(&sector->Entry.Base);
        }

        /// <summary>The player is in that sector.</summary>
        public void Enter(int sector, uint state)
        {
            if (Client.Tree == null)
            {
                var tree = EnbRetailHeap.AllocateMemory<EnbLocalPlayerAuxData>();
                EnbLocalPlayerAuxData.Construct(tree, 1);
                Client.Tree = &tree->Object;
            }
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.SectorNum);
            var value = EnbAuxDataTrees.FindValue<int>(Client.Tree, &name);
            (value->Value, value->Property.State) = (sector, state);
        }

        public EnbGalaxyMapPip Shown()
        {
            var pip = new EnbGalaxyMapPip(Client);
            Assert.True(pip.Attach(Window, Place, 5));
            Window.Open();
            Assert.True(Show(pip));
            return pip;
        }

        /// <summary>As the window's own opening does it, with its layer the list's.</summary>
        public bool Show(EnbMapPip pip)
        {
            var sort = new EnbLocalInterfaceSort(Window);
            try { return pip.SetActive(true); }
            finally { sort.Close(); }
        }

        public void Hide(EnbGalaxyMapPip pip)
        {
            Assert.True(pip.SetActive(false));
            Window.Close();
            Assert.True(pip.Detach());
            pip.Destroy();
        }

        public void Dispose()
        {
            EnbAuxDataTrees.Delete(Client.Tree);
            EnbGalaxyMapClient.Destruct(Client.Map);
            EnbRetailHeap.FreeMemory(Client.Map);
            Window.SetView(null, false);
            Window.Release();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Place.ReleaseRef();
            Model.ReleaseRef();
        }
    }

    private static void Near(Vector3 expected, Vector3 actual, float by = 1e-3f) => Assert.True((expected - actual).Length() < by, expected + " " + actual);

    [InstalledRetailFact(windowsOnly: true)]
    public void It_lies_at_a_place_of_its_window() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var window = world.Window;
        int count = window.Count3C;
        var pip = new Bare();
        Assert.Equal(Vector3.One, pip.Scene08!.Ambient);
        Assert.False(pip.SetActive(true));
        Assert.False(pip.Detach());
        Assert.Equal(["205"], rig.Said);
        rig.Said.Clear();
        var alone = new Window(world.View);
        alone.SetView(null, false);
        Assert.False(pip.Attach(null, world.Place, 5));
        Assert.False(pip.Attach(window, null, 5));
        Assert.False(pip.Attach(alone, world.Place, 5));
        window.Open();
        Assert.False(pip.Attach(window, world.Place, 5));
        window.Close();
        var none = new Bare(false);
        Assert.False(none.Attach(window, world.Place, 5));
        none.Destroy();
        world.Model.BottomRight = world.Model.TopLeft;
        Assert.False(pip.Attach(window, world.Place, 5));
        Assert.Equal((0, null), (window.Gadgets64.Count, pip.Window3C));
        Assert.Equal(["106", "108", "115", "107", "121", "128"], rig.Said);
        rig.Said.Clear();
        alone.Release();

        world.Model.BottomRight = new(40f, 20f);
        Assert.True(pip.Attach(window, world.Place, 5));
        var gadget = pip.Gadget38!;
        int destroyed = 0;
        EnbSignalHandler<EnbDestroyGadgetEvent> counts = (object _, ref EnbDestroyGadgetEvent _, nuint _, object? _) => destroyed++;
        nuint key = gadget.SignalKey;
        EnbSignalMap.Interface.Connect(key, this, counts);
        Assert.Equal((7, 1, count + 1, false), (pip.Level44, window.Gadgets64.Count, window.Count3C, gadget.IsEnabled()));
        var (across, down) = pip.Bars;
        Assert.Equal((11, 11), (across.GetStaticSortLevel(), down.GetStaticSortLevel())); // one in front of the whole model
        Assert.Equal((new Vector2(-160f, 20f), 200f, new Vector2(40f, 120f), 100f), (across.Corner10C, across.Size114, down.Corner10C, down.Size114));
        Assert.False(pip.Attach(window, world.Place, 5));
        Assert.Equal(["105"], rig.Said);
        rig.Said.Clear();

        var list = world.View.GetSortList()!;
        for (int i = 0; i < 3; i++)
        {
            window.Open();
            Assert.False(pip.SetActive(false));
            Assert.True(world.Show(pip));
            Assert.False(pip.SetActive(true));
            var entry = list.PipScenes.Find(pip.Scene08)!.Value!;
            Assert.Equal((window, 100f, 7u), (entry.SubList!.Interface, entry.PolyBudget, entry.Level));
            Assert.True(gadget.IsEnabled() && across.PeekScene() == window.Scene44 && down.PeekScene() == window.Scene44);
            if (i == 2) break; // detached while it is shown
            Assert.True(pip.SetActive(false));
            Assert.Equal((0, false, null, null), (list.PipScenes.Count, gadget.IsEnabled(), across.PeekScene(), down.PeekScene()));
            window.Close();
        }
        Assert.True(pip.Detach());
        EnbSignalMap.Interface.Disconnect(key, this, counts);
        Assert.Equal(1, destroyed); // by the map alone; the window had it borrowed
        Assert.Equal((0, 0, count, null, null, null), (list.PipScenes.Count, window.Gadgets64.Count, window.Count3C, pip.Gadget38, pip.Window3C, across.PeekScene()));
        Assert.False(pip.Detach());
        pip.Destroy();
        Assert.True(across.Freed && down.Freed);
        window.Close();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_map_is_shown_on_its_background() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Enter(20, 1);
        var pip = new EnbGalaxyMapPip(world.Client);
        Assert.Equal((0f, 2f, 500f), (pip.Focus58.Distance30, pip.Focus58.Nearest34, pip.Focus58.Farthest38));
        Assert.True(pip.Attach(world.Window, world.Place, 5));
        Assert.Equal((0.01f, 1000f), (pip.Camera0C!.ZNear, pip.Camera0C.ZFar));
        Assert.Same(pip, Assert.IsType<EnbGalaxyMapGadget>(pip.Gadget38).Map4C);
        EnbRenderObjClass background = pip.Background114!, grid = pip.Grid118!;
        Assert.Same(pip.Scene08, background.PeekScene());
        Assert.Null(grid.PeekScene());
        int size = world.Client.Map->Size84;
        Assert.True(size > 1);
        Assert.Equal(-0.05f * size, background.Transform.M34, 4);
        // As large as the map: its parts by its size, the grid twice.
        float Radius(string name, bool part)
        {
            var model = rig.Assets.CreateRenderObj(name)!;
            var obj = part ? model.GetSubObject(0)! : model;
            float radius = obj.GetBoundingBox().Extent.X;
            if (part) obj.ReleaseRef();
            model.ReleaseRef();
            return radius;
        }
        var first = background.GetSubObject(0)!;
        Assert.Equal(size, first.GetBoundingBox().Extent.X / Radius("sm_galaxy", true), 2);
        first.ReleaseRef();
        Assert.Equal(size * 2f, grid.GetBoundingBox().Extent.X / Radius("sm_grid", false), 2);
        var info = grid.GetMaterialInfo();
        var mapper = Assert.IsType<EnbScaleTextureMapperClass>(info.VertexMaterials[0]!.Mappers[0]);
        Assert.Equal((size * 2f, size * 2f, 1), (mapper.UScale, mapper.VScale, mapper.RefCount));
        info.ReleaseRef();

        // Shown: the camera stands at the player's system, tilted by 20 degrees.
        world.Window.Open();
        Assert.True(world.Show(pip));
        Assert.False(world.Show(pip));
        var map = pip.Map54!;
        Assert.Same(pip.Scene08, map.Sectors44.Find(10)!.Part!.RenderObject!.PeekScene());
        Assert.Same(pip.Scene08, map.Mark!.PeekScene());
        Near(new Vector3(100f, 0f, 0f), EnbGalaxyLineRenderObj.PlaceOf(map.Mark));
        Assert.Equal(-1f, pip.Gone10C);
        var middle = map.Systems2C.Find(2)!.Part!.RenderObject!.GetBoundingSphere().Center;
        float back = 10f / MathF.Tan(MathF.Atan(0.25f)); // the picture is 1 wide and a half high
        Assert.Equal(back, pip.Focus58.Distance30, 3);
        float tilt = MathF.PI / 9f;
        Near(middle + new Vector3(0f, -MathF.Sin(tilt), MathF.Cos(tilt)) * back, EnbGalaxyLineRenderObj.PlaceOf(pip.Camera0C));

        pip.ToggleGrid();
        Assert.Same(pip.Scene08, grid.PeekScene());
        pip.ToggleGrid();
        Assert.Null(grid.PeekScene());
        pip.ToggleGrid();
        Assert.True(pip.SetActive(false));
        Assert.Null(map.Mark.PeekScene());
        world.Window.Close();
        Assert.True(pip.Detach());
        pip.Destroy();
        pip.Destroy();
        Assert.True(background.Freed && grid.Freed && map.Mark is null);
        Assert.Empty(rig.Said);

        world.Client.Map->Size84 = 0;
        var small = new EnbGalaxyMapPip(world.Client);
        Assert.True(small.Attach(world.Window, world.Place, 5));
        Assert.Equal(["373"], rig.Said);
        Assert.Equal(-0.05f, small.Background114!.Transform.M34, 5);
        small.Detach();
        small.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_camera_goes_to_what_is_clicked() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Enter(20, 1);
        var pip = world.Shown();
        var map = pip.Map54!;
        void Frame(uint time)
        {
            rig.Pass(time);
            pip.Step();
        }
        var from = pip.Focus58;
        map.Under.System?.AddRef();
        // The sector of the map says where: the view of the whole.
        map.LeaveMouse();
        pip.GoToThing(true);
        Assert.Equal((0f, 0.001f), (pip.Gone10C, pip.Pace110));
        Assert.Equal(from.Place00, pip.FromD0.Place00);
        var whole = map.GetView(true);
        Near(whole.Center, new Vector3(pip.To94.Place00.M14, pip.To94.Place00.M24, pip.To94.Place00.M34));
        Assert.Equal(whole.Radius * 4f, pip.To94.Distance30, 2);
        Assert.Equal(MathF.Cos(MathF.PI / 9f), pip.To94.Place00.M22, 5);
        Assert.Equal(MathF.Sin(MathF.PI / 9f), pip.To94.Place00.M32, 5);
        // Slowly at first: 0.2 of the pace at the beginning, 0.8 at a tenth.
        Frame(100);
        Assert.Equal(0.02f, pip.Gone10C, 6);
        Assert.Equal((pip.To94.Distance30 - from.Distance30) * pip.Gone10C + from.Distance30, pip.Focus58.Distance30, 3);
        Frame(100);
        Assert.Equal(0.02f + 0.1f * (0.6f * 0.2f + 0.2f), pip.Gone10C, 6);
        pip.Gone10C = 0.95f;
        Frame(100);
        Assert.Equal(0.95f + 0.1f * 0.075f, pip.Gone10C, 6);
        pip.Gone10C = 0.45f;
        Frame(0);
        Assert.Equal(0.45f, pip.Gone10C);
        Frame(600);
        Assert.Equal((-1f, pip.To94.Place00, pip.To94.Distance30), (pip.Gone10C, pip.Focus58.Place00, pip.Focus58.Distance30));
        Near(whole.Center + new Vector3(pip.To94.Place00.M13, pip.To94.Place00.M23, pip.To94.Place00.M33) * pip.To94.Distance30, EnbGalaxyLineRenderObj.PlaceOf(pip.Camera0C!));

        // The mouse in the picture; a click goes to it at 45 degrees.
        pip.Focus58.Set(EnbMatrix3D.Identity with { M14 = 10f }, 100f);
        pip.Focus58.Apply(pip.Camera0C);
        Assert.False(pip.HasThingUnderMouse());
        Assert.True(pip.Gadget38!.HitTest((320f - 60f) / 640f, (240f - 70f) / 480f)); // the middle of the picture
        Frame(10);
        Assert.True(pip.HasThingUnderMouse());
        Assert.Same(map.Systems2C.Find(1)!.Part, map.Under.System);
        pip.GoToThing(false);
        Assert.Equal(MathF.Cos(MathF.PI / 4f), pip.To94.Place00.M22, 5);
        Near(map.Under.System!.RenderObject!.GetBoundingSphere().Center, new Vector3(pip.To94.Place00.M14, pip.To94.Place00.M24, 0f));

        // The hand on the map takes it from its way.
        pip.Pan(new Vector2(0.1f, 0f));
        Assert.Equal((-1f, 20f), (pip.Gone10C, pip.Focus58.Place00.M14));
        pip.GoToThing(false);
        pip.Turn(new Vector2(0.1f, 0f));
        Assert.Equal(-1f, pip.Gone10C);
        Assert.NotEqual(0f, pip.Focus58.Place00.M21);
        pip.GoToThing(false);
        pip.Zoom(-1e6f);
        Assert.Equal((-1f, map.Half * 3f, map.Half * 3f), (pip.Gone10C, pip.Focus58.Farthest38, pip.Focus58.Distance30));
        pip.Zoom(0.1f);
        Assert.True(pip.Focus58.Distance30 < map.Half * 3f);
        Near(new Vector3(pip.Focus58.Place00.M13, pip.Focus58.Place00.M23, pip.Focus58.Place00.M33) * pip.Focus58.Distance30
            + new Vector3(pip.Focus58.Place00.M14, pip.Focus58.Place00.M24, 0f), EnbGalaxyLineRenderObj.PlaceOf(pip.Camera0C!));

        // Out of the picture; and a change of the sector takes the camera along.
        pip.Gadget38.HitTest(0.99f, 0.99f);
        Frame(10);
        Assert.False(pip.HasThingUnderMouse());
        Assert.Equal(-1f, pip.Gone10C);
        world.Enter(10, 2);
        Frame(10);
        Assert.Equal(0f, pip.Gone10C);
        Near(new Vector3(0f, 0f, 0f), EnbGalaxyLineRenderObj.PlaceOf(map.Mark!));
        world.Enter(10, 1);
        Frame(10);
        Assert.True(pip.Gone10C > 0f);
        world.Hide(pip);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_whole_galaxy_or_what_is_known() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var pip = world.Shown();
        pip.ToggleShowsAll(); // this client sends nothing: told, and it stays
        Assert.Equal(["224"], rig.Said);
        world.Client.Map->ShowsAll98 = true;
        pip.ToggleShowsAll();
        Assert.Equal(["0Galaxymap PIP will now show only areas that you have explored.False", "0Galaxymap PIP will now show the whole galaxy.False"], world.Client.Told);
        rig.Said.Clear();
        var map = world.Client.Map;
        world.Client.Map = null;
        pip.ToggleShowsAll();
        Assert.Equal(["472"], rig.Said);
        world.Client.Map = map;
        pip.GoHome(true); // no player yet: the whole map
        Assert.Equal((0f, pip.Map54!.GetView(true).Center.X), (pip.Gone10C, pip.To94.Place00.M14));
        world.Hide(pip);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Files_are_read_again_when_that_is_asked_for() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var (arguments, count) = (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount);
        EnbGalaxyMapPip pip;
        try
        {
            (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount) = (["client.exe\0"u8.ToArray(), "-galaxy_map_debug\0"u8.ToArray()], 2);
            pip = world.Shown();
        }
        finally { (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount) = (arguments, count); }
        Assert.True(pip.SetActive(false));
        var background = pip.Background114!;
        var map = world.Client.Map;
        float scale = map->SystemScale88;
        map->SystemScale88 = 77f;
        Assert.True(world.Show(pip));
        Assert.True(background.Freed && pip.Background114!.PeekScene() == pip.Scene08);
        Assert.Equal(scale, map->SystemScale88);
        // And the map is made anew each time it is shown, without another version of the galaxy.
        var place = pip.Map54!.Systems2C.Find(2)!.Part!.RenderObject!;
        float x = place.Transform.M14;
        ((EnbGalaxyMapSystem*)pip.Map54!.Systems2C.Find(2)!.Part!.Entry)->Position2C.X += 9f;
        Assert.True(pip.SetActive(false));
        Assert.True(world.Show(pip));
        Assert.True(MathF.Abs(pip.Map54!.Systems2C.Find(2)!.Part!.RenderObject!.Transform.M14 - x) > 1f);
        world.Hide(pip);

        pip = world.Shown();
        Assert.True(pip.SetActive(false));
        map->SystemScale88 = 77f;
        background = pip.Background114!;
        Assert.True(world.Show(pip));
        Assert.Equal((77f, background), (map->SystemScale88, pip.Background114));
        world.Hide(pip);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_of_the_installed_galaxy_allocates_nothing() => Rig.With(rig =>
    {
        using var world = new World(rig, true);
        world.Enter(1015, 1);
        rig.Said.Clear();
        var pip = new EnbGalaxyMapPip(world.Client);
        Assert.True(pip.Attach(world.Window, world.Place, 5));
        world.Window.Open();
        rig.Pass(10);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(world.Show(pip));
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        var map = pip.Map54!;
        world.Client.Map->Version78++;
        rig.Pass(2000);
        before = GC.GetAllocatedBytesForCurrentThread();
        pip.Step();
        long again = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(map.Sectors44.Count > 50);
        // Measured: 19 systems, 86 sectors and 199 gates take 3.3 MB of managed objects when the map is shown first; another version only the lines of the gates.
        Assert.True(again < 100_000 && again < made / 10, $"{made} {again}");
        pip.GoToThing(true);
        int at = 0;
        void Frame()
        {
            rig.Pass(16);
            at = (at + 7) % 200;
            pip.Gadget38!.HitTest((160f + at) / 640f, (130f + at / 4f) / 480f);
            pip.Step();
            if (at == 0) pip.GoToThing(true);
            world.View.Render(true);
        }
        for (int i = 0; i < 400; i++) Frame();
        EnbAllocations.None(400, Frame);
        world.Hide(pip);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_maps_leave_nothing_behind() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Enter(20, 1);
        uint before = 0;
        int blocks = 0, count = world.Window.Count3C;
        for (int round = 0; round < 101; round++)
        {
            var pip = world.Shown();
            pip.ToggleGrid();
            pip.Gadget38!.HitTest((320f - 60f) / 640f, (240f - 70f) / 480f);
            rig.Pass(2000);
            pip.Step();
            pip.GoToThing(false);
            rig.Pass(100);
            pip.Step();
            EnbRenderObjClass[] objects = [pip.Background114!, pip.Grid118!, pip.Map54!.Mark!, pip.Map54.Sectors44.Find(10)!.Part!.RenderObject!];
            var (scene, camera, gadget) = (pip.Scene08!, pip.Camera0C!, pip.Gadget38);
            if (round % 3 == 0) world.Hide(pip);
            else
            {
                world.Window.Close();
                if (round % 3 == 1) Assert.True(pip.Detach());
                pip.Destroy(); // also while it is shown
            }
            Assert.All(objects, o => Assert.True(o.Freed, o.ToString()));
            Assert.True(scene.Freed && camera.Freed);
            Assert.Equal(count, world.Window.Count3C);
            world.Window.Gadgets64.Remove(gadget); // a map that went without Detach leaves its place in the list
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 2) (before, blocks) = (used, EnbMaterialBlocks.LiveOfThread);
            else if (round > 2) Assert.Equal((before, blocks), (used, EnbMaterialBlocks.LiveOfThread));
        }
        Assert.Empty(rig.Said);
    });
}
