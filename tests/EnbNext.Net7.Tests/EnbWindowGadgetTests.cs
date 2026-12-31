using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The buttons, proxies, backgrounds and sliders of the windows (gd_proxy.cpp, gd_uiback.cpp, gd_uisld.cpp, gd_resize.cpp, gd_dynamicwindow.cpp, gd_slot_data.cpp
/// 00671300) and the gadget that waits for a key (gd_key_press.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbWindowGadgetTests : IDisposable
{
    /// <summary>A part of a window: a mesh with a linear offset mapper, bones, parts by name.</summary>
    private sealed class Part : EnbRenderObjClass
    {
        public readonly Dictionary<string, Part> Parts = [];
        public readonly Dictionary<string, (int Index, EnbMatrix3D Place)> Bones = [];
        public readonly List<string> Calls = [];
        public readonly EnbLinearOffsetMapperClass Mapper = new(Vector2.One, Vector2.Zero, false, Vector2.One, 0, 0);
        private readonly EnbMeshClass _mesh;
        private EnbAABoxClass _box;
        public Vector3 Extent = new(10f, 4f, 0f);
        public bool Hit;
        public EnbMatrix3D Controlled;
        public int Level = 9;

        public Part(EnbTextureMapperClass? mapper = null)
        {
            var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = [default], Normals = [default] };
            model.CurrentMaterial.SetShader(0x000984C0, 0);
            var material = new EnbVertexMaterialClass();
            material.Mappers[0] = mapper ?? Mapper;
            material.Mappers[0]!.AddRef();
            model.MaterialInfo.VertexMaterials.Add(material);
            _mesh = new EnbMeshClass { Model = model };
        }
        protected override void Destruct()
        {
            _mesh.ReleaseRef();
            foreach (var part in Parts.Values) part.ReleaseRef();
            base.Destruct();
        }
        public EnbVertexMaterialClass Material => _mesh.Model!.MaterialInfo.VertexMaterials[0]!;
        public Vector3 Emissive => Material.Material.Emissive is var e ? new(e.X, e.Y, e.Z) : default;
        public Vector3 Place => new(Transform.M14, Transform.M24, Transform.M34);
        public override int GetClassId() => 5;
        public override EnbMaterialInfoClass GetMaterialInfo() => _mesh.GetMaterialInfo();
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            _mesh.AddRef();
            return _mesh;
        }
        public override EnbRenderObjClass Clone() => new Part();
        public override int GetStaticSortLevel() => Level;
        public override void SetStaticSortLevel(int level) => Level = level;
        public override bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result) => Hit;
        public override ref readonly EnbAABoxClass GetBoundingBox()
        {
            _box = new EnbAABoxClass { Center = Place, Extent = Extent };
            return ref _box;
        }
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            if (!Parts.TryGetValue(name.ToString(), out var part)) return null;
            part.AddRef();
            return part;
        }
        public override int GetBoneIndex(ReadOnlySpan<char> name) => Bones.TryGetValue(name.ToString(), out var bone) ? bone.Index : 0;
        public override EnbMatrix3D GetBoneTransform(int index)
        {
            foreach (var bone in Bones.Values)
                if (bone.Index == index) return bone.Place;
            return EnbMatrix3D.Identity;
        }
        public override void CaptureBone(int index) => Calls.Add("capture " + index);
        public override void ReleaseBone(int index) => Calls.Add("release " + index);
        public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation)
        {
            Controlled = transform;
            Calls.Add($"control {index} {transform.M14} {transform.M24} {transform.M34}");
        }
    }

    private sealed class View : IEnbGadgetView
    {
        private EnbRenderLayer _layer = new();
        public View(EnbSimpleSceneClass scene, EnbCameraClass camera) => (_layer.Scene1C, _layer.Camera20) = (scene, camera);
        public Vector2 Size40 => default;
        public ref readonly EnbRenderLayer Layer00 => ref _layer;
        public IEnbSceneClass? GetScene() => _layer.Scene1C;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public readonly List<uint> Events = [];
        public bool Quiet;
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget) { if (!Quiet) Events.Add(events); }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public readonly HashSet<int> Down = [];
        public override bool Query(int a, int b) => Down.Contains(a);
    }

    private sealed class Bar : IEnbShortcutBar
    {
        public EnbShortcutGadget? Active;
        public (EnbRenderObjectGadget? Gadget, int Button, int Group, bool Tell) Put;
        public void SetActiveShortcut(EnbShortcutGadget? shortcut) => Active = shortcut;
        public void SetGadgetAtGroupButton(EnbRenderObjectGadget? gadget, int button, int group, bool tell) => Put = (gadget, button, group, tell);
    }

    private sealed class Dynamic(Part robj) : IEnbDynamicObject
    {
        public int Refs = 1;
        public EnbRenderObjClass? RenderObject08 => robj;
        public void GetBox30(out EnbAABoxClass box) => box = new EnbAABoxClass { Center = new(100f, 50f, 0f), Extent = new(20f, 10f, 0f) };
        public void AddRef() => Refs++;
        public void ReleaseRef() => Refs--;
    }

    private sealed class Stepped(EnbRenderObjClass? robj) : EnbRenderObjectGadget(robj, 0x33)
    {
        public EnbShortcutGadget? By;
        public override void StepShortcut(EnbShortcutGadget? shortcut) => By = shortcut;
    }

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly long _blocks = EnbMaterialBlocks.LiveOfThread;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private static readonly List<string> s_sounds = [];
    private readonly List<int> _lines = [];
    private readonly EnbSimpleSceneClass _scene = new();
    private readonly EnbCameraClass _camera = new();
    private readonly View _view;
    private readonly Listener _listener = new();
    private readonly Keyboard _keys = new();
    private readonly List<Part> _parts = [];

    public EnbWindowGadgetTests()
    {
        _view = new View(_scene, _camera);
        s_sounds.Clear();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(Encoding.ASCII.GetString(name));
            return null;
        };
        EnbInputHandlers.Keyboard = _keys;
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbGadget.EventFlags = 0;
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        foreach (var part in _parts) part.ReleaseRef();
        _setup.Dispose();
        // Every gadget gave back what it had.
        Assert.All(_parts, part => Assert.True(part.Freed));
        Assert.Equal(_blocks, EnbMaterialBlocks.LiveOfThread);
    }

    private Part New(float x = 0f, float y = 0f)
    {
        var part = new Part();
        part.SetPosition(new Vector3(x, y, 0f));
        _parts.Add(part);
        return part;
    }

    private bool Send(EnbGadget gadget, uint events, float x = 0f, float y = 0f, ushort key = 1, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        return gadget.OnEvent(ref e, (x + 320f) / 640f, (240f - y) / 480f, events);
    }

    private static bool Hit(EnbGadget gadget, float x, float y) => gadget.HitTest((x + 320f) / 640f, (240f - y) / 480f);

    private static readonly Vector3 Dim = new(0.35f);

    [Fact]
    public void AButtonShowsThatItIsHeldAndTakesTheRelease()
    {
        var part = New();
        var gadget = new EnbUiButtonGadget(part, in _view.Layer00, 0x77, 3);
        gadget.SetListener(_listener);
        Assert.True(Send(gadget, 1));
        Assert.Same(gadget, EnbGadget.StickyLeft);
        Assert.Equal(Dim, part.Emissive);
        Assert.True(Send(gadget, 2));
        Assert.False(Send(gadget, 0x20));
        Assert.False(Send(gadget, 0x40));
        Assert.True(Send(gadget, 4));
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Equal(Vector3.One, part.Emissive);
        Assert.False(Send(gadget, 4));
        Assert.False(Send(gadget, 2));
        Assert.True(Send(gadget, 0x1000));
        Assert.True(Send(gadget, 0x10));
        Assert.Same(gadget, EnbGadget.StickyRight);
        Assert.True(Send(gadget, 0x20));
        Assert.True(Send(gadget, 0x40));
        Assert.Null(EnbGadget.StickyRight);
        Assert.Equal([1u, 2, 4, 0x1000, 0x10, 0x20, 0x40], _listener.Events);
        // Off while it is held: dimmed for being off, and the button is let go.
        Send(gadget, 1);
        gadget.SetEnabled(false);
        Assert.Equal((Dim, null), (part.Emissive, EnbGadget.StickyLeft));
        Assert.False(Send(gadget, 1));
        gadget.SetEnabled(true);
        Assert.Equal(Vector3.One, part.Emissive);
        EnbGadget.Destroy(gadget);

        // It does not ask for the release: the press is told, the button is not held.
        gadget = new EnbUiButtonGadget(part, 0x33, EnbButtonGadget.DimsHeld);
        Assert.True(Send(gadget, 1));
        Assert.True(Send(gadget, 0x10));
        Assert.Equal((null, null, Vector3.One), (EnbGadget.StickyLeft, EnbGadget.StickyRight, part.Emissive));
        // Only one button's release: the other button is told and not held.
        gadget.EventMask10 = 0x40;
        Send(gadget, 1);
        Assert.Null(EnbGadget.StickyLeft);
        Send(gadget, 0x10);
        Assert.Same(gadget, EnbGadget.StickyRight);
        Send(gadget, 0x40);
        gadget.EventMask10 = 4;
        Send(gadget, 0x10);
        Assert.Equal((null, Vector3.One), (EnbGadget.StickyRight, part.Emissive));
        Send(gadget, 1);
        Assert.Same(gadget, EnbGadget.StickyLeft);
        Send(gadget, 4);
        // Only dimmed while held: plain when it goes off then, untouched when it is not held.
        gadget.EventMask10 = 0x77;
        Send(gadget, 0x10);
        Assert.Equal(Dim, part.Emissive);
        gadget.SetEnabled(false);
        Assert.Equal(Vector3.One, part.Emissive);
        gadget.SetEnabled(true);
        gadget.Dim();
        gadget.SetEnabled(false);
        Assert.Equal(Dim, part.Emissive);
        gadget.Undim();
        EnbGadget.Destroy(gadget);

        gadget = new EnbUiButtonGadget(part, 0x77, EnbButtonGadget.HidesOff);
        gadget.SetEnabled(false);
        Assert.True(part.IsHidden());
        gadget.SetEnabled(true);
        Assert.False(part.IsHidden());
        Send(gadget, 1);
        Assert.Equal(Vector3.One, part.Emissive);
        Send(gadget, 4);
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AWindowsButtonLeavesTheSceneToTheWindow()
    {
        var manager = new EnbGadgetListManager();
        var part = New();
        foreach (var gadget in new EnbRenderObjectGadget[] { new EnbUiButtonGadget(part, in _view.Layer00, 0x77, 0), new EnbWindowPartGadget(part, in _view.Layer00, 0x77), new EnbWindowBackGadget(part) })
        {
            gadget.AddToList(manager, 1);
            Assert.Null(part.PeekScene());
            part.AddToScene(_scene);
            gadget.RemoveFromList(manager);
            Assert.Same(_scene, part.PeekScene());
            EnbGadget.Destroy(gadget);
            Assert.Same(_scene, part.PeekScene());
            part.RemoveFromScene();
        }
        var plain = new EnbButtonGadget(part, in _view.Layer00, 0x77, 0);
        plain.AddToList(manager, 1);
        Assert.Same(_scene, part.PeekScene());
        plain.RemoveFromList(manager);
        Assert.Null(part.PeekScene());
        EnbGadget.Destroy(plain);
        var back = new EnbWindowBackGadget(part);
        Assert.Equal((0x10FFu, 1000, 0), (back.EventMask10, back.Sort0C, back.Flags5C & 8));
        EnbGadget.Destroy(back);
        Assert.Equal(1, part.RefCount);
    }

    [Fact]
    public void AButtonIsFoundByTheNameOfItsPart()
    {
        var model = New();
        var inner = New();
        var deep = New();
        model.Parts["a"] = inner;
        inner.Parts["b"] = deep;
        inner.AddRef();
        deep.AddRef();
        var mesh = new EnbBridgeInterfaceMesh(null, 0) { Model1C = model };
        int before = deep.RefCount;
        var gadget = new EnbUiButtonGadget(mesh, "a.b", 0x77, 1);
        Assert.Same(deep, gadget.Object30);
        Assert.Equal(before + 1, deep.RefCount);
        EnbGadget.Destroy(gadget);
        gadget = new EnbUiButtonGadget(mesh, "a", in _view.Layer00, 0x33, 2);
        Assert.Equal((inner, 0x33u, 2u, _scene), (gadget.Object30, gadget.EventMask10, gadget.Looks60, gadget.Layer38.Scene1C));
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
        // A part that is not there: reported, and a button that does nothing.
        gadget = new EnbUiButtonGadget(mesh, "c", in _view.Layer00, 0x77, 7);
        Assert.Equal([0], _lines);
        Assert.False(Hit(gadget, 0f, 0f));
        gadget.SetEnabled(false);
        gadget.SetEnabled(true);
        EnbGadget.Destroy(gadget);
        Assert.Equal(before, deep.RefCount);
    }

    [Fact]
    public void AProxyHandsOnWhatTheMouseDoes()
    {
        var part = New();
        var theirs = New();
        var target = new EnbUiButtonGadget(theirs, in _view.Layer00, 0x77, 1);
        target.SetListener(_listener);
        var proxy = new EnbProxyGadget(part, in _view.Layer00, 0x55);
        Assert.Equal((3u, 0x55u, proxy.Number04), (proxy.Looks60, proxy.OwnEvents68, proxy.GetProxyNumber()));
        Assert.Same(proxy, proxy.GetProxy());
        part.AddToScene(_scene);
        part.Hit = true;
        Assert.True(Hit(proxy, 0f, 0f));
        part.SetHidden(true);
        Assert.False(Hit(proxy, 0f, 0f));
        part.SetHidden(false);
        proxy.SetTarget(target);
        Assert.True(Hit(proxy, 0f, 0f));
        Assert.Equal(4u, target.Flags2C & 4);
        part.Hit = false;
        Assert.False(Hit(proxy, 0f, 0f));
        Assert.Equal((0u, 0x20u), (target.Flags2C & 4, target.Flags2C & 0x20));
        Send(proxy, 1);
        Assert.Same(target, EnbGadget.StickyLeft);
        Assert.Equal([1u], _listener.Events);
        // The key of the bar: the holder is put aside and comes back.
        proxy.BorrowLeftButton(false);
        Assert.Null(EnbGadget.StickyLeft);
        proxy.ReturnLeftButton();
        Assert.Equal((target, null), (EnbGadget.StickyLeft, proxy.StickySave70));
        proxy.BorrowLeftButton(true);
        Assert.Same(target, EnbGadget.StickyLeft);
        Assert.Empty(_lines);
        proxy.BorrowLeftButton(true);
        Assert.Equal([0x6B], _lines);
        proxy.ReturnLeftButton();
        proxy.SetTarget(null);
        proxy.BorrowLeftButton(true);
        Assert.Same(proxy, EnbGadget.StickyLeft);
        proxy.ReturnLeftButton();
        EnbGadget.StickyLeft = null;
        // Its own button again.
        Send(proxy, 1);
        Assert.Same(proxy, EnbGadget.StickyLeft);
        Assert.Equal([1u], _listener.Events);
        EnbGadget.Destroy(proxy);
        proxy = new EnbProxyGadget(null, in _view.Layer00, 0x55);
        Assert.False(Hit(proxy, 0f, 0f));
        EnbGadget.Destroy(proxy);
        EnbGadget.Destroy(target);
        part.RemoveFromScene();
    }

    [Fact]
    public void AShortcutShowsThePictureOfItsGadget()
    {
        var bar = new Bar();
        var place = New(50f, -20f);
        var picture = New(1f, 2f);
        var whole = New(3f, 4f);
        picture.SetContainer(whole);
        var target = new Stepped(picture);
        var shortcut = new EnbShortcutGadget(bar, place, in _view.Layer00, 0x77, 2);
        Assert.Equal((shortcut, shortcut, null, null), (shortcut.AsShortcut(), shortcut.AsPictureProxy(), target.AsShortcut(), target.AsPictureProxy()));
        Vector3 at = Vector3.One;
        float frame = 5f;
        Assert.Null(shortcut.GetFlashObject(ref at, ref frame, false));
        Assert.Equal(Vector3.One, at);
        Assert.Same(place, shortcut.GetFlashObject(ref at, ref frame, true));
        shortcut.StepTarget();
        // Its own place is in no scene yet: reported, nothing is shown.
        shortcut.SetTarget(target);
        Assert.Equal([0], _lines);
        Assert.Equal((null, 0x33u), (shortcut.Shown74, shortcut.EventMask10));
        _lines.Clear();
        place.AddToScene(_scene);
        shortcut.SetTarget(target);
        Assert.Same(whole, shortcut.Shown74);
        Assert.Equal((_scene, new Vector3(50f, -20f, 0f), 3, 0x33u), (whole.PeekScene(), whole.Place, whole.RefCount, shortcut.EventMask10));
        // The picture's own container is only the way up; its gadget's object flashes at the shortcut's place.
        picture.SetContainer(null);
        Assert.Same(picture, shortcut.GetFlashObject(ref at, ref frame, false));
        Assert.Equal(new Vector3(50f, -20f, 0f), at);
        shortcut.StepTarget();
        Assert.Same(shortcut, target.By);
        // The mouse on it.
        Send(shortcut, 1);
        Assert.Same(shortcut, bar.Active);
        Send(shortcut, 2);
        Assert.Same(shortcut, bar.Active);
        Send(shortcut, 4);
        Assert.Null(bar.Active);
        shortcut.PutHere(target);
        Assert.Equal((target, 2, -1, true), bar.Put);
        shortcut.SetTarget(null);
        Assert.Equal((null, 1, 0x77u, null), (whole.PeekScene(), whole.RefCount, shortcut.EventMask10, shortcut.Shown74));
        shortcut.SetEnabled(false);
        Assert.False(Send(shortcut, 1));
        Assert.Null(bar.Active);
        shortcut.SetTarget(target);
        // The test, its gadget, the shortcut and the scene.
        Assert.Equal((picture, 4), (shortcut.Shown74, picture.RefCount));
        EnbGadget.Destroy(shortcut);
        picture.RemoveFromScene();
        EnbGadget.Destroy(target);
        place.RemoveFromScene();
        Assert.Empty(_lines);

        shortcut = new EnbShortcutGadget(bar, null, in _view.Layer00, 0x77, 2);
        target = new Stepped(null);
        shortcut.SetTarget(target);
        Assert.Empty(_lines);
        Assert.Null(shortcut.GetFlashObject(ref at, ref frame, true));
        Assert.Equal([0], _lines);
        EnbGadget.Destroy(shortcut);
        EnbGadget.Destroy(target);
    }

    [Fact]
    public void TheMovableBackTakesItsWindowAlong()
    {
        var window = New(10f, 20f);
        window.Extent = new Vector3(100f, 50f, 0f);
        var back = new EnbMovableBackGadget(window, new Vector3(5f, -5f, 0f));
        Assert.Equal((100f, 50f), (back.HalfWidth9C, back.HalfHeightA0));
        var moved = new List<object?>();
        EnbSignalMap.Interface.Connect<EnbBackMovedEvent>(back.SignalKey, moved, static (object target, ref EnbBackMovedEvent _, nuint _, object? sender) => ((List<object?>)target).Add(sender));
        Assert.True(Send(back, 2, 300f, 0f));
        Send(back, 1, 0f, 0f);
        Assert.Same(back, EnbGadget.StickyLeft);
        Send(back, 2, 0f, 0f);
        Assert.Equal((new Vector3(10f, 20f, 0f), false, 0), (window.Place, back.Moved64, moved.Count));
        Send(back, 2, 7.75f, 3.5f);
        Assert.Equal((new Vector3(17f, 23f, 0f), true), (window.Place, back.Moved64));
        Assert.Same(back, Assert.Single(moved));
        Send(back, 2, -2.25f, -3.5f);
        Assert.Equal(new Vector3(7f, 16f, 0f), window.Place);
        // The edges: 320 less half its width less the middle.
        Send(back, 2, 300f, 230f);
        Assert.Equal(new Vector3(215f, 195f, 0f), window.Place);
        Send(back, 2, -310f, -230f);
        Assert.Equal(new Vector3(-225f, -185f, 0f), window.Place);
        Assert.Equal(4, moved.Count);
        Send(back, 2, -310f, -230f);
        Assert.Equal((4, false), (moved.Count, back.Moved64));
        Send(back, 2, 0f, 0f);
        Send(back, 4, 0f, 0f);
        Assert.Equal((null, false), (EnbGadget.StickyLeft, back.Moved64));
        Send(back, 2, 50f, 0f);
        Assert.Equal(new Vector3(10f, 20f, 0f), window.Place);
        EnbGadget.Destroy(back);
        Assert.Equal(1, window.RefCount);

        // With a target of its own it has no size and no middle.
        var target = EnbRenderObjectMoveTarget.Make(window)!;
        back = new EnbMovableBackGadget(window, target);
        Assert.Equal((2, 0f, 0f, Vector3.Zero), (target.RefCount, back.HalfWidth9C, back.HalfHeightA0, back.Middle80));
        Send(back, 1, 0f, 0f);
        Send(back, 2, 319f, 0f);
        Assert.Equal(320f, window.Place.X);
        Send(back, 4);
        EnbGadget.Destroy(back);
        target.ReleaseRef();
        Assert.True(target.Freed);
        Assert.Empty(_lines);

        back = new EnbMovableBackGadget(null, Vector3.Zero);
        Assert.Equal([0x41], _lines);
        Assert.True(Send(back, 1));
        Assert.Null(EnbGadget.StickyLeft);
        EnbGadget.Destroy(back);
    }

    private static EnbMatrix3D At(float x, float y, float z = 0f)
    {
        var at = EnbMatrix3D.Identity;
        (at.M14, at.M24, at.M34) = (x, y, z);
        return at;
    }

    [Fact]
    public void TheStarMapsBackIsHitBetweenItsBones()
    {
        var part = New();
        part.Bones["back_tl"] = (3, At(-64f, 48f));
        part.Bones["back_br"] = (4, At(128f, -96f));
        var back = new EnbBoneBackGadget(part);
        Assert.Equal((3, 4), (back.TopLeft60, back.BottomRight64));
        Assert.True(Hit(back, 0f, 0f));
        Assert.True(Hit(back, -64f, 0f) && Hit(back, 128f, 0f) && Hit(back, 0f, 48f) && Hit(back, 0f, -96f));
        Assert.False(Hit(back, -65f, 0f) || Hit(back, 129f, 0f) || Hit(back, 0f, 49f) || Hit(back, 0f, -97f));
        EnbGadget.Destroy(back);
        Assert.Empty(_lines);
        back = new EnbBoneBackGadget(null);
        Assert.False(Hit(back, 0f, 0f));
        Assert.Equal([0xC6, 0xCF], _lines);
        EnbGadget.Destroy(back);
    }

    [Fact]
    public void TheCornerSaysHowLargeTheWindowShallBe()
    {
        var corner = New(32f, -16f);
        var gadget = new EnbResizeGadget(corner);
        Assert.Equal(0x77u, gadget.EventMask10);
        gadget.StartHere();
        Assert.Equal((32f, -16f), (gadget.StartX60, gadget.StartY64));
        (gadget.LeastWidth70, gadget.LeastHeight74, gadget.MostWidth78, gadget.MostHeight7C) = (-8f, -4f, 64f, 32f);
        Assert.False(Send(gadget, 2, 40f, -20f));
        Assert.True(Send(gadget, 1, 40f, -24f));
        Assert.Equal((-8f, 8f, true, 8f, 8f), (gadget.GripX80, gadget.GripY84, gadget.Held88, gadget.Width68, gadget.Height6C));
        Assert.True(Send(gadget, 2, 200f, -200f));
        Assert.Equal((64f, 32f), (gadget.Width68, gadget.Height6C));
        Assert.True(Send(gadget, 2, -200f, 200f));
        Assert.Equal((-8f, -4f), (gadget.Width68, gadget.Height6C));
        Assert.True(Send(gadget, 4, 48f, -32f));
        Assert.Equal((16f, 16f, false, null), (gadget.Width68, gadget.Height6C, gadget.Held88, EnbGadget.StickyLeft));
        Assert.False(Send(gadget, 4));
        Assert.True(Send(gadget, 0x10, 200f, 0f));
        Assert.Same(gadget, EnbGadget.StickyRight);
        Assert.Equal(16f, gadget.Width68);
        Assert.True(Send(gadget, 0x40, 200f, 0f));
        Assert.Equal((null, 16f), (EnbGadget.StickyRight, gadget.Width68));
        gadget.SetEnabled(false);
        Assert.True(corner.IsHidden());
        gadget.SetEnabled(true);
        Assert.False(corner.IsHidden());
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
        gadget = new EnbResizeGadget(null);
        gadget.StartHere();
        Assert.False(Send(gadget, 1));
        Assert.Equal([0x40], _lines);
        EnbGadget.Destroy(gadget);
    }

    private (Part Model, Part Back, Part Thumb) SliderParts()
    {
        var (model, back, thumb) = (New(), New(20f, 30f), New(2f, 5f));
        back.Extent = new Vector3(60f, 40f, 0f);
        thumb.Extent = new Vector3(10f, 8f, 0f);
        model.Parts["back"] = back;
        model.Parts["thumb"] = thumb;
        back.AddRef();
        thumb.AddRef();
        model.Bones["thumb"] = (7, At(1f, 2f, 3f));
        return (model, back, thumb);
    }

    [Fact]
    public void ADynamicObjectsButtonLightsUnderTheMouse()
    {
        var part = New();
        var dynamic = new Dynamic(part);
        var gadget = new EnbDynamicObjectGadget(dynamic, 0x77, 0, true);
        Assert.Equal((2, part, new Vector3(0.6f)), (dynamic.Refs, gadget.Object30, part.Emissive));
        Assert.False(Hit(gadget, 100f, 50f));
        part.AddToScene(_scene);
        Assert.True(Hit(gadget, 100f, 50f));
        Assert.Equal(Vector3.One, part.Emissive);
        Assert.True(Hit(gadget, 80f, 50f) && Hit(gadget, 120f, 50f) && Hit(gadget, 100f, 60f) && Hit(gadget, 100f, 40f));
        foreach (var (x, y) in new[] { (79f, 50f), (121f, 50f), (100f, 61f), (100f, 39f) })
        {
            Hit(gadget, 100f, 50f);
            Assert.False(Hit(gadget, x, y));
            Assert.Equal(new Vector3(0.6f), part.Emissive);
        }
        Vector3 at = default;
        float frame = 0f;
        Assert.Null(gadget.GetFlashObject(ref at, ref frame, true));
        part.SetHidden(true);
        Assert.False(Hit(gadget, 100f, 50f));
        part.SetHidden(false);
        part.RemoveFromScene();
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, 1), (dynamic.Refs, part.RefCount));
        gadget = new EnbDynamicObjectGadget(dynamic, 0x77, 0, false);
        part.Material.SetEmissive(Vector3.UnitX);
        part.AddToScene(_scene);
        Assert.True(Hit(gadget, 100f, 50f));
        Assert.Equal(Vector3.UnitX, part.Emissive);
        part.RemoveFromScene();
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
        gadget = new EnbDynamicObjectGadget(null, 0x77, 0, true);
        Assert.False(Hit(gadget, 100f, 50f));
        Assert.Equal([0x3D], _lines);
        EnbGadget.Destroy(gadget);
    }

    private void Pass(uint milliseconds)
    {
        _setup.Dx8.PreviousTextureClock = _setup.Dx8.TextureClock;
        _setup.Dx8.TextureClock += milliseconds;
    }

    [Fact]
    public void AMovingButtonRunsItsTexture()
    {
        var (part, texture) = (New(), New());
        int refs = texture.Mapper.RefCount;
        var gadget = new EnbMovingButtonGadget(part, texture, in _view.Layer00, -1, 2, 3);
        Assert.Equal((0x77u, 2, refs + 1), (gadget.EventMask10, texture.RefCount, texture.Mapper.RefCount));
        // The mapper stands still: a rate of 0 times -0.001.
        Assert.Equal((-0f, -0f), (texture.Mapper.UPerMs, texture.Mapper.VPerMs));
        Assert.True(float.IsNegative(texture.Mapper.UPerMs));
        Pass(500);
        gadget.Step();
        Assert.Equal((0f, 0f), (gadget.Time6C, texture.Mapper.UCurrent));
        gadget.Run(3f);
        gadget.Step();
        gadget.Step();
        Assert.Equal((1f, -3f, 6f), (gadget.Time6C, texture.Mapper.UCurrent, texture.Mapper.VCurrent));
        gadget.Stop();
        Assert.Equal((0f, 0f, false, 0f), (gadget.Time6C, texture.Mapper.VCurrent, gadget.Runs74, gadget.Speed70));
        Assert.True(Send(gadget, 1));
        Assert.Equal((true, false, false), (gadget.Pressed64, gadget.Held65, gadget.Released66));
        Assert.True(Send(gadget, 2));
        Assert.True(Send(gadget, 4));
        Assert.Equal((true, true, true, null), (gadget.Pressed64, gadget.Held65, gadget.Released66, EnbGadget.StickyLeft));
        gadget.Forget();
        Assert.False(Send(gadget, 0x1000));
        // Whoever holds the button.
        Assert.True(Send(gadget, 0x40));
        Assert.Equal((false, false, true), (gadget.Pressed64, gadget.Held65, gadget.Released66));
        gadget.SetEnabled(false);
        Assert.False(Send(gadget, 1));
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, refs), (texture.RefCount, texture.Mapper.RefCount));
        Assert.Empty(_lines);

        // Without a texture it does not run; to stop it is reported.
        gadget = new EnbMovingButtonGadget(part, null, 1, 1, 0);
        gadget.Run(1f);
        gadget.Step();
        gadget.Stop();
        Assert.Equal([0x94], _lines);
        EnbGadget.Destroy(gadget);
        // A mapper of another kind, and none.
        _lines.Clear();
        var other = new Part(new EnbScreenMapperClass(EnbMapperArgs.Empty, 0, 0));
        _parts.Add(other);
        gadget = new EnbMovingButtonGadget(part, other, 1, 1, 0);
        gadget.Run(1f);
        gadget.Step();
        Assert.Equal([0x71, 0x80, 0x94], _lines);
        EnbGadget.Destroy(gadget);
        _lines.Clear();
        other.Material.Mappers[0]!.ReleaseRef();
        other.Material.Mappers[0] = null;
        gadget = new EnbMovingButtonGadget(part, other, 1, 1, 0);
        Assert.Equal([0x70, 0x80], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void TheWarpButtonsBarFillsUntilTheWarp()
    {
        var (part, bar) = (New(), New());
        var gadget = new EnbWarpButtonGadget(part, bar, in _view.Layer00);
        Assert.Equal((Vector3.UnitX, 3, 3u), (bar.Emissive, bar.RefCount, gadget.Looks60));
        _setup.Dx8.TextureClock = 1000;
        gadget.Run(0f);
        gadget.SetState(EnbWarpButtonState.Fills, 3000);
        Assert.Equal((2f, EnbWarpButtonState.Fills), (gadget.Duration88, gadget.State84));
        Pass(500);
        gadget.Step();
        Assert.Equal((0f, 0.25f * 0.46f), (bar.Mapper.UCurrent, bar.Mapper.VCurrent));
        Pass(5000);
        gadget.Step();
        Assert.Equal(0.46f, bar.Mapper.VCurrent);
        gadget.SetState(EnbWarpButtonState.Empties, 8500);
        Assert.Equal((2f, 0f), (gadget.Duration88, gadget.Time6C));
        Pass(500);
        bar.Material.SetEmissive(Vector3.One);
        gadget.Step();
        Assert.Equal((0.75f * 0.46f, Vector3.UnitX), (bar.Mapper.VCurrent, bar.Emissive));
        gadget.SetState(EnbWarpButtonState.Full, 0);
        Assert.Equal(0.46f, bar.Mapper.VCurrent);
        // A time that is over, or none.
        gadget.SetState(EnbWarpButtonState.Fills, 7000);
        Assert.Equal((EnbWarpButtonState.Empty, 0f), (gadget.State84, bar.Mapper.VCurrent));
        gadget.SetState(EnbWarpButtonState.Empties, 0x80000000);
        Assert.Equal(EnbWarpButtonState.Empty, gadget.State84);

        // The pulse: a flash of a second that begins red, and a light with the cosine.
        gadget.SetState(EnbWarpButtonState.Pulses, 0);
        gadget.Run(0.5f);
        Pass(250);
        gadget.Step();
        Assert.Equal((Vector3.UnitX, 0.75f, 1f), (part.Emissive, gadget.Flash90, gadget.Time6C));
        Assert.Equal((float)(Math.Cos(1.0) + 1.0) * 0.5f, bar.Emissive.X);
        gadget.Step();
        Assert.Equal(new Vector3(1f, 0.25f, 0.25f), part.Emissive);
        Pass(2000);
        gadget.Step();
        Assert.Equal((Vector3.One, 0f), (part.Emissive, gadget.Flash90));
        gadget.SetState(EnbWarpButtonState.PulsesToo, 0);
        Assert.Equal(1f, gadget.Flash90);
        gadget.SetEnabled(false);
        gadget.Step();
        Assert.Equal(Dim, part.Emissive);
        // It stands: the flash goes on, the bar does not.
        gadget.Stop();
        bar.Material.SetEmissive(Vector3.One);
        gadget.Step();
        Assert.Equal(Vector3.One, bar.Emissive);
        EnbGadget.Destroy(gadget);
        gadget = new EnbWarpButtonGadget(part, null, in _view.Layer00);
        gadget.SetState(EnbWarpButtonState.Full, 0);
        gadget.Run(1f);
        gadget.Step();
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
    }

    private static string Text(EnbInterfaceTextElementRenderObj text) => Encoding.ASCII.GetString(text.String2F0.Text);

    [Fact]
    public unsafe void TheGadgetThatWaitsForAKey()
    {
        var gadget = new EnbKeyPressGadget();
        Assert.Equal((0xFFFFu, -1000, false), (gadget.EventMask10, gadget.Sort0C, gadget.IsEnabled()));
        Assert.False(gadget.HitTest(0f, 0f));
        gadget.SetEnabled(true);
        Assert.False(gadget.IsEnabled());
        gadget.ShowKey();
        Assert.Equal([0x75, 0x92], _lines);
        var text = _setup.Element("A");
        int count = text.RefCount;
        gadget.SetText(text);
        gadget.SetText(text);
        gadget.SetEnabled(true);
        Assert.Equal((true, true, count + 1, 1), (gadget.IsEnabled(), gadget.HitTest(0f, 0f), text.RefCount, text.Field44C));
        Assert.Equal("????", Text(text));
        gadget.SetText(null);
        Assert.Equal((0x87, text), (_lines[^1], gadget.Text30));
        // Shift and alt are held: shown, and the step is not taken.
        _keys.Down.UnionWith([0x10, 0x12]);
        Assert.False(Send(gadget, 0x88, key: 0));
        Assert.Equal(("Alt-Shift-", 0x500u), (Text(text)[..10], gadget.LastFlags44));
        _keys.Down.Remove(0x12);
        _keys.Down.Add(0x11);
        Send(gadget, 0x88, key: 0);
        Assert.Equal("Ctrl-Shift-", Text(text)[..11]);
        // The press of a key: shown; its event is empty for the others.
        var e = new EnbInputEvent { Key = 0x74, Flags = 0x200 };
        Assert.True(gadget.OnEvent(ref e, 0f, 0f, 0x100));
        Assert.Equal((0, 0, "Ctrl-F5"), (e.Key, e.Flags, Text(text)));
        _keys.Down.Clear();
        Send(gadget, 0x88, key: 0);
        Assert.True(gadget.IsEnabled());
        Assert.Equal((0x74, 0x200), (gadget.Key34.Key, gadget.Key34.Flags));
        // Its release ends it.
        e = new EnbInputEvent { Key = 0x74, Flags = 0x1200 };
        Assert.True(gadget.OnEvent(ref e, 0f, 0f, 0x100));
        Assert.Equal((false, 0x200, null, count, 0), (gadget.IsEnabled(), gadget.Key34.Flags, gadget.Text30, text.RefCount, text.Field44C));

        // Control alone: its end is the end.
        gadget.SetText(text);
        gadget.SetEnabled(true);
        Assert.Equal((0, 0u), (gadget.Key34.Key, gadget.LastFlags44));
        Send(gadget, 0x88, key: 0);
        Assert.True(gadget.IsEnabled());
        _keys.Down.Add(0x11);
        Send(gadget, 0x88, key: 0);
        _keys.Down.Clear();
        Assert.False(Send(gadget, 0x88, key: 0));
        Assert.False(gadget.IsEnabled());
        // Control, let go, and then a key by itself: that key waits for its release.
        gadget.SetText(text);
        gadget.SetEnabled(true);
        _keys.Down.Add(0x11);
        Send(gadget, 0x88, key: 0);
        _keys.Down.Clear();
        Send(gadget, 0x100, key: 0x75);
        Send(gadget, 0x88, key: 0);
        Assert.Equal((true, "F6"), (gadget.IsEnabled(), Text(text)));
        gadget.SetEnabled(false);
        gadget.SetText(text);
        EnbGadget.Destroy(gadget);
        Assert.Equal(count, text.RefCount);

        EnbHeapString name = default;
        name.Construct();
        foreach (var (key, flags, expected) in new[] { (0x12, 0x700, "Ctrl-Alt-Shift-R Alt"), (0x2E, 0, "Ext Del"), (0x100, 0, "Keypad Enter"), (0xFF, 0x100, "Shift-") })
        {
            var pressed = new EnbInputEvent { Key = (ushort)key, Flags = (ushort)flags };
            EnbKeyPressGadget.DescribeKey(in pressed, ref name);
            Assert.Equal(expected, name.ToString());
        }
        name.Destruct();
        text.ReleaseRef();
    }

    [Fact]
    public void AStepOfThemAllocatesNothing()
    {
        _listener.Quiet = true;
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var (part, texture, window) = (New(), New(), New());
        part.AddToScene(_scene);
        var text = _setup.Element("A");
        var key = new EnbKeyPressGadget();
        key.SetText(text);
        key.SetEnabled(true);
        _keys.Down.Add(0x11);
        var warp = new EnbWarpButtonGadget(part, texture, in _view.Layer00);
        warp.SetState(EnbWarpButtonState.Pulses, 0);
        var moving = new EnbMovingButtonGadget(part, texture, in _view.Layer00, 1, 1, 3);
        moving.Run(1f);
        warp.Run(1f);
        var gadgets = new EnbGadget[]
        {
            key, warp, moving, new EnbUiButtonGadget(part, in _view.Layer00, 0x77, 7), new EnbShortcutGadget(new Bar(), part, in _view.Layer00, 0x77, 1),
            new EnbMovableBackGadget(window, Vector3.Zero), new EnbResizeGadget(part),
            new EnbDynamicObjectGadget(new Dynamic(part), 0x77, 0, true),
        };
        foreach (var gadget in gadgets) gadget.SetView(in _view.Layer00);
        Pass(20);
        Step();
        Step();
        Assert.Empty(_lines);
        EnbNext.RetailRender.Tests.EnbAllocations.None(300, Step);
        foreach (var gadget in gadgets) EnbGadget.Destroy(gadget);
        part.RemoveFromScene();
        text.ReleaseRef();

        void Step()
        {
            warp.Step();
            moving.Step();
            foreach (var gadget in gadgets)
            {
                Hit(gadget, 0f, 0f);
                Send(gadget, 1);
                Send(gadget, 2, 30f, 10f, 0);
                Send(gadget, 4, 40f, 0f);
                if (gadget == key) continue;
                gadget.SetEnabled(false);
                gadget.SetEnabled(true);
            }
        }
    }

    [Fact]
    public void AHundredOfThemLeaveNoBlock()
    {
        var (part, texture) = (New(), New());
        part.AddToScene(_scene);
        Round();
        long blocks = EnbMaterialBlocks.LiveOfThread;
        var refs = (part.RefCount, texture.RefCount, texture.Mapper.RefCount, _scene.RefCount, _camera.RefCount);
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(refs, (part.RefCount, texture.RefCount, texture.Mapper.RefCount, _scene.RefCount, _camera.RefCount));
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        part.RemoveFromScene();

        void Round()
        {
            var text = _setup.Element("A");
            var key = new EnbKeyPressGadget();
            key.SetText(text);
            key.SetEnabled(true);
            var target = new EnbUiButtonGadget(texture, in _view.Layer00, 0x77, 7);
            var shortcut = new EnbShortcutGadget(new Bar(), part, in _view.Layer00, 0x77, 1);
            shortcut.SetTarget(target);
            shortcut.SetTarget(null);
            foreach (var gadget in new EnbGadget[]
            {
                key, shortcut, target, new EnbProxyGadget(part, in _view.Layer00, 1), new EnbMovableBackGadget(part, Vector3.Zero), new EnbBoneBackGadget(part), new EnbResizeGadget(part),
                new EnbDynamicObjectGadget(new Dynamic(part), 0x77, 0, true),
                new EnbMovingButtonGadget(part, texture, in _view.Layer00, 1, 1, 3), new EnbWarpButtonGadget(part, texture, in _view.Layer00),
            }) EnbGadget.Destroy(gadget);
            text.ReleaseRef();
        }
    }
}
