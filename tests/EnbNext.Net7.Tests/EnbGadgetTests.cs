using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Gadget.cpp (0065ED50..00661180) and gadget_list_manager.cpp (006611B0..00662D70).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGadgetTests : IDisposable
{
    private sealed class Mouse : EnbMouseHandler
    {
        public float X = 0.5f, Y = 0.5f;
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public bool Left, Right;
        public override void Destroy() { }
        public override bool Query(int key, int withModifiers) => key == 1 ? Left : Right;
        public override bool SetRepeat(bool on) => false;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public readonly List<(uint Events, uint Number)> Got = [];
        public Action<EnbGadget>? Then;
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget)
        {
            Got.Add((events, gadget.Number04));
            Then?.Invoke(gadget);
        }
    }

    private sealed class Rect(uint mask = 0x1FF, int x = 0, int y = 0, int width = 640, int height = 480) : EnbRectGadget(x, y, width, height, mask)
    {
        public EnbRenderObjClass? FlashObject;
        public int Hits;
        public override bool HitTest(float x, float y)
        {
            Hits++;
            return base.HitTest(x, y);
        }
        public Vector3 FlashAt;
        public readonly List<string> Calls = [];
        public override void OnDestroy() => Calls.Add($"destroy {Flags2C:x}");
        protected override void Destruct()
        {
            Calls.Add("destruct");
            base.Destruct();
        }
        public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
        {
            position = FlashAt;
            frame = 0f;
            return FlashObject;
        }
        public void DestructOnly() => base.Destruct();
    }

    /// <summary>A model with one mesh as its part.</summary>
    private sealed class Model(EnbMeshClass? mesh) : EnbRenderObjClass
    {
        public Model? Copy;
        public int Level;
        public readonly List<bool> Hidden = [];
        public readonly List<(int Bone, float X, float Y)> Bones = [];
        public readonly List<int> Captured = [];
        public override int GetNumSubObjects() => mesh is null ? 0 : 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            mesh?.AddRef();
            return mesh;
        }
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name) => GetSubObject(0);
        public override int GetBoneIndex(ReadOnlySpan<char> name) => "TRBL".IndexOf(name.ToString(), StringComparison.Ordinal) + 1;
        public override void CaptureBone(int index) => Captured.Add(index);
        public override void ReleaseBone(int index) => Captured.Remove(index);
        public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation) => Bones.Add((index, transform.M14, transform.M24));
        public override int GetStaticSortLevel() => Level;
        public override void SetStaticSortLevel(int level) => Level = level;
        public override void SetHidden(bool hidden)
        {
            Hidden.Add(hidden);
            base.SetHidden(hidden);
        }
        public override EnbRenderObjClass Clone() => Copy = new Model(mesh is null ? null : Mesh());
        public override int GetClassId() => 5;
    }

    private static EnbMeshClass Mesh()
    {
        var model = new EnbMeshModelClass { Name = "m" };
        model.CurrentMaterial.SetShader(0x000984C0, 0);
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        model.MaterialInfo.Textures.Add(null!);
        return new EnbMeshClass { Model = model };
    }

    private sealed class Assets(Func<EnbRenderObjClass?> make) : EnbW3DAssetManager
    {
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name) => name is "hud04a" ? make() : null;
    }

    private sealed class View(EnbSimpleSceneClass? scene) : IEnbGadgetView
    {
        public Vector2 Size40 => new(2f, 4f);
        public IEnbSceneClass? GetScene() => scene;
    }

    private readonly EnbKeyboardHandler? _keyboardBefore = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouseBefore = EnbInputHandlers.Mouse;
    private readonly EnbInputState? _stateBefore = EnbInputHandlers.State;
    private readonly EnbW3DAssetManager? _assetsBefore = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly Mouse _mouse = new();
    private readonly Keyboard _keyboard = new();
    private readonly List<int> _lines = [];
    private readonly EnbDX8Wrapper _dx8 = new(new EnbNext.RetailRender.Tests.RecordingDX8Device());
    private readonly EnbGadgetListManager _manager = new();
    private uint _now = 5000;

    public EnbGadgetTests()
    {
        EnbInputHandlers.Keyboard = _keyboard;
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.State = new EnbInputState();
        EnbW3DAssetManager.Instance = new Assets(() => new Model(Mesh())) { Dx8 = _dx8 };
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbTimerOrigin.Reset(() => _now);
        Clear();
    }

    private static void Clear()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = EnbGadget.EventGadget = EnbGadget.FrontGadget = null;
        EnbGadget.EventFlags = 0;
    }

    public void Dispose()
    {
        Clear();
        EnbInputHandlers.Keyboard = _keyboardBefore;
        EnbInputHandlers.Mouse = _mouseBefore;
        EnbInputHandlers.State = _stateBefore;
        EnbW3DAssetManager.Instance = _assetsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        EnbClientGameObject.Files = _filesBefore;
        EnbGadget.ForgetTooltips(); // and the next one does not find that of here
        EnbTimerOrigin.Reset();
    }

    private Rect Add(nuint group = 1, int sort = 0, uint mask = 0x1FF)
    {
        var gadget = new Rect(mask) { Sort0C = sort };
        gadget.AddToList(_manager, group);
        return gadget;
    }

    private static void Put(ushort key, ushort flags = 0, float x = 0.5f, float y = 0.5f)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags, X = x, Y = y, Time = 9 };
        EnbInputHandlers.State!.Events[EnbInputHandlers.State.Write] = e;
        EnbInputHandlers.State.Write++;
    }

    private EnbGadget[] Walk()
    {
        var list = new List<EnbGadget>();
        for (var at = new EnbGadgetIterator(_manager); at.Current() is { } g; at.Next()) list.Add(g);
        return [.. list];
    }

    [Fact]
    public void AGroupIsSortedAndEqualOnesKeepTheirOrder()
    {
        var a = Add(1, 5);
        var b = Add(1, 3);
        var c = Add(1, 5);
        var d = Add(1, -1);
        Assert.Equal([d, b, a, c], Walk());
        a.AddToList(_manager, 1);
        Assert.Equal([0x5A], _lines);
        Assert.Equal(4, Walk().Length);
        c.RemoveFromList(_manager);
        Assert.Equal(((nuint)0, 0u), (c.Group08, c.Flags2C & 2));
        Assert.Equal([d, b, a], Walk());
        c.Group08 = 1;
        _manager.Remove(c);
        Assert.Equal([0x5A, 0x6A], _lines);
    }

    [Fact]
    public void ANewGroupComesInFrontAndTheTwoSpecialOnesStayOutside()
    {
        var rear = new Rect();
        rear.SetLastSortGroup(true);
        rear.AddToList(_manager, 7);
        var front = new Rect();
        front.SetFirstSortGroup(true);
        front.AddToList(_manager, 7);
        var a = Add(1);
        var b = Add(2);
        var c = Add(3);
        Assert.Equal([front, c, b, a, rear], Walk());
        Assert.False(_manager.BringToFront(3));
        Assert.True(_manager.BringToFront(1));
        Assert.Equal([front, a, c, b, rear], Walk());
        Assert.False(_manager.BringToFront(99));
        Assert.Equal((5, 4u), (_manager.GroupCount, _manager.EntryCount));
        c.RemoveFromList(_manager);
        Assert.Equal((4, 4u), (_manager.GroupCount, _manager.EntryCount));
        front.SetLastSortGroup(true);
        Assert.Equal([0x2DD], _lines);
        front.RemoveFromList(_manager);
        front.SetLastSortGroup(true);
        Assert.Equal([0x2DD, 0x2DE], _lines);
        Assert.Equal(4, _manager.GroupCount);
        _manager.Destroy();
        Assert.Equal([0x2DD, 0x2DE, 0x37], _lines);
    }

    [Fact]
    public void ManyGroupsGrowTheTable()
    {
        for (uint i = 1; i <= 200; i++) Add(i);
        Assert.Equal(200u, _manager.EntryCount);
        Assert.True(_manager.BringToFront(1));
        Assert.Equal(1u, Walk()[0].Group08);
        Assert.Equal(200, Walk().Select(g => g.Group08).Distinct().Count());
    }

    [Fact]
    public void DestroySendsDisablesMarksAndFreesInThatOrder()
    {
        var gadget = Add();
        gadget.SetName("abc"u8);
        gadget.SetTooltip("tip"u8);
        EnbGadget.StickyLeft = gadget;
        var seen = new List<uint>();
        EnbSignalHandler<EnbDestroyGadgetEvent> handler = (object target, ref EnbDestroyGadgetEvent e, nuint key, object? sender) =>
        {
            Assert.Equal(gadget.SignalKey, key);
            Assert.Same(gadget, e.Gadget);
            Assert.Same(gadget, sender);
            seen.Add(gadget.Flags2C);
        };
        EnbSignalMap.Interface.Connect(gadget.SignalKey, this, handler);
        EnbGadget.Destroy(gadget);
        EnbSignalMap.Interface.Disconnect(gadget.SignalKey, this, handler);
        Assert.Equal([0xA2u], seen);
        Assert.Equal(["destroy 282", "destruct"], gadget.Calls);
        Assert.True(gadget.Name24 == null && gadget.Tooltip14 == null);
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Empty(_lines);
        EnbGadget.Destroy(null);
        new Rect().DestructOnly();
        Assert.Equal([0xA2, 0x97], _lines);
    }

    [Fact]
    public void ARectIsHitWithItsEdges()
    {
        var gadget = new Rect(0, 64, 48, 320, 240);
        Assert.True(gadget.HitTest(gadget.X30, gadget.Y34));
        Assert.True(gadget.HitTest(gadget.X30 + gadget.Width38, gadget.Y34 + gadget.Height3C));
        Assert.False(gadget.HitTest(0.09f, 0.2f));
        Assert.False(gadget.HitTest(0.2f, 0.61f));
        Assert.False(gadget.HitTest(float.NaN, 0.2f));
        gadget.GetBox(out var box);
        Assert.Equal((0.1f + 0.25f, 0.25f), (box.Center.X, box.Extent.X));
        Assert.Equal(0.25f, box.Extent.Y);
    }

    [Theory]
    [InlineData(0, 0, false, false, 0x88u)]
    [InlineData(0, 0, true, true, 0x22u)]
    [InlineData(1, 0, true, false, 0x83u)]
    [InlineData(1, 0x1000, false, false, 0x8Cu)]
    [InlineData(2, 0x100, false, true, 0x238u)]
    [InlineData(2, 0x1000, false, false, 0xC8u)]
    [InlineData(0x101, 0x200, true, true, 0x1400u)]
    [InlineData('A', 0x400, true, true, 0x900u)]
    public void TheEventBits(int key, int flags, bool left, bool right, uint events)
    {
        (_keyboard.Left, _keyboard.Right) = (left, right);
        var listener = new Listener();
        var gadget = Add(1, 0, 0xFFFFFFFF);
        gadget.Listener18 = listener;
        if (key != 0) Put((ushort)key, (ushort)flags);
        var e = EnbGadget.RunInput(_manager);
        Assert.Equal([(events, gadget.Number04)], listener.Got);
        Assert.Equal((ushort)gadget.Number04, e.Key);
        Assert.Equal((events, gadget), (EnbGadget.EventFlags, EnbGadget.EventGadget));
    }

    [Fact]
    public void AMiddleButtonIsSkippedAndTheMouseIsClamped()
    {
        Put(0x10);
        Put(0x12);
        _mouse.X = 0.25f;
        var gadget = Add(1, 0, 0);
        var e = EnbGadget.RunInput(_manager);
        Assert.Equal((0, 0.25f, 0u), (e.Key, e.X, e.Time));
        Assert.Equal(0.25f, EnbGadget.LastEvent.X);
        Assert.Equal(0x3Cu, gadget.Flags2C & 0x3C);
        Put('B', 0, 2f, -1f);
        e = EnbGadget.RunInput(_manager);
        Assert.Equal((2f, -1f), (e.X, e.Y));
        Assert.Equal(1, _manager.UnderMouse3C.Count);
    }

    [Fact]
    public void TheFrontOneTakesItAndTheOthersOnlyLieUnderTheMouse()
    {
        var off = Add(1, 0);
        off.SetEnabled(false);
        var a = Add(1, 1);
        var b = Add(1, 2);
        var listener = new Listener();
        a.Listener18 = b.Listener18 = off.Listener18 = listener;
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Equal([(0x89u, a.Number04)], listener.Got);
        Assert.Equal([off, a, b], [_manager.UnderMouse3C[0], _manager.UnderMouse3C[1], _manager.UnderMouse3C[2]]);
        Assert.Equal((0x14u, 0x2Cu, 0x24u), (off.Flags2C & 0x3C, a.Flags2C & 0x3C, b.Flags2C & 0x3C));
        Assert.Same(off, EnbGadget.FindUnderMouse(_manager, false, true));
        Assert.Null(EnbGadget.FindUnderMouse(_manager, true, true));
        Assert.Same(a, EnbGadget.FindUnderMouse(_manager, true, false));
        _mouse.X = _mouse.Y = 0.5f;
        off.X30 = a.X30 = b.X30 = 0.9f;
        EnbGadget.RunInput(_manager);
        Assert.Equal((0, 0u), (_manager.UnderMouse3C.Count, a.Flags2C & 4));
        Assert.Null(EnbGadget.FindUnderMouse(null, true, false));
        Assert.Equal([0x1A4], _lines);
    }

    [Fact]
    public void AKeyReachesTheGadgetThatTakesKeysAwayFromTheMouse()
    {
        var a = Add(1, 0, 0xFF);
        var b = Add(1, 1, 0x100);
        a.X30 = b.X30 = 0.9f;
        var listener = new Listener();
        a.Listener18 = b.Listener18 = listener;
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Empty(listener.Got);
        Put('A');
        EnbGadget.RunInput(_manager);
        Assert.Equal([(0x100u, b.Number04)], listener.Got);
    }

    [Fact]
    public void AHolderGetsTheEventsFirstUntilItLetsGo()
    {
        var a = Add(1, 0);
        var b = Add(1, 1);
        var listener = new Listener { Then = g => { if ((EnbGadget.EventFlags & 1) != 0) g.Capture(); } };
        b.Listener18 = listener;
        a.SetEnabled(false);
        Put(1);
        EnbGadget.RunInput(_manager);
        EnbGadget.StickyLeft = null;
        // The flags of the event are written after the listener, so the press itself captures by the step before.
        EnbGadget.EventFlags = 1;
        Assert.True(b.Capture());
        a.SetEnabled(true);
        a.Listener18 = new Listener();
        listener.Then = null;
        listener.Got.Clear();
        b.X30 = 0.9f;
        b.Hits = 0;
        _keyboard.Left = true;
        EnbGadget.RunInput(_manager);
        Assert.Equal(1, b.Hits);
        Assert.Equal([(0x82u, b.Number04)], listener.Got);
        Assert.Empty(((Listener)a.Listener18).Got);
        // The holder is left out of the walk, so its flags are those of the step before.
        Assert.Equal((4u, 8u), (a.Flags2C & 0x1C, b.Flags2C & 8));
        EnbGadget.EventFlags = 4;
        Assert.False(a.Capture());
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Equal([0x309], _lines);
        EnbGadget.EventFlags = 0x10;
        Assert.True(a.Capture());
        Assert.Same(a, EnbGadget.StickyRight);
        EnbGadget.EventFlags = 0x40;
        b.ReleaseCapture();
        Assert.Equal([0x309, 0x325], _lines);
        EnbGadget.ReleaseCaptures();
        Assert.Null(EnbGadget.StickyRight);
    }

    [Theory]
    [InlineData(1, 0x1000, false, true, true)]
    [InlineData(2, 0x1000, true, false, false)]
    [InlineData(0, 0, true, true, true)]
    [InlineData(0, 0, false, true, false)]
    [InlineData(0, 0, false, false, true)]
    public void WithBothButtonsHeldThePressAndReleaseChooseTheHolder(int key, int flags, bool left, bool right, bool leftHolder)
    {
        (_keyboard.Left, _keyboard.Right) = (left, right);
        var a = Add(1, 0);
        var b = Add(1, 1);
        var listener = new Listener();
        a.Listener18 = b.Listener18 = listener;
        a.X30 = b.X30 = 0.9f;
        (EnbGadget.StickyLeft, EnbGadget.StickyRight) = (a, b);
        if (key != 0) Put((ushort)key, (ushort)flags);
        EnbGadget.RunInput(_manager);
        Assert.Equal((leftHolder ? a : b).Number04, Assert.Single(listener.Got).Number);
    }

    [Fact]
    public void TwoPressesWithinHalfASecondAreADoubleClick()
    {
        var gadget = Add();
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1000);
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Equal((0.5f, false), (gadget.DoubleClick28, gadget.IsDoubleClick()));
        _dx8.SetSyncTime(1200);
        EnbGadget.RunInput(_manager);
        Assert.Equal(0.5f - 200f * 0.001f, gadget.DoubleClick28);
        Put(1);
        _dx8.SetSyncTime(1201);
        EnbGadget.RunInput(_manager);
        Assert.Equal((0f, true), (gadget.DoubleClick28, gadget.IsDoubleClick()));
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.False(gadget.IsDoubleClick());
        _dx8.SetSyncTime(1900);
        EnbGadget.RunInput(_manager);
        Assert.Equal(0f, gadget.DoubleClick28);
    }

    [Fact]
    public void AClickBringsTheGroupToTheFrontAndTellsItsWindow()
    {
        nuint window = EnbSignalMap.NewKey(0x100);
        var a = Add(window);
        var b = Add(EnbSignalMap.NewKey(0x100));
        b.X30 = 0.9f;
        var got = new List<(nuint, nuint)>();
        EnbSignalHandler<EnbGadgetGroupToFrontEvent> handler = (object target, ref EnbGadgetGroupToFrontEvent e, nuint key, object? sender) => got.Add((e.Group, key));
        EnbSignalMap.Interface.Connect(window, this, handler);
        EnbGadget.RunInput(_manager);
        Assert.Equal([b, a], Walk());
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Equal([a, b], Walk());
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        Put(1);
        EnbGadget.RunInput(_manager);
        EnbSignalMap.Interface.Disconnect(window, this, handler);
        Assert.Equal([(window, window)], got);
        // A release does not, of either button; a press of the right one does.
        (a.X30, b.X30) = (0.9f, 0f);
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        Put(2, 0x1000);
        EnbGadget.RunInput(_manager);
        Assert.Equal([a, b], Walk());
        Put(2);
        EnbGadget.RunInput(_manager);
        Assert.Equal([b, a], Walk());
    }

    [Theory]
    [InlineData(0x101)]
    [InlineData(0x102)]
    public void TheWheelBringsTheGroupToTheFront(int key)
    {
        var a = Add(1, 0, 0x1000);
        var b = Add(2, 0, 0x1000);
        b.X30 = 0.9f;
        a.Listener18 = new Listener();
        Assert.Equal([b, a], Walk());
        Put((ushort)key);
        EnbGadget.RunInput(_manager);
        Assert.Equal([a, b], Walk());
        Assert.Equal([(0x1000u, a.Number04)], ((Listener)a.Listener18).Got);
    }

    [Fact]
    public void AWindowThatOpensAgainUsesItsEntryAgain()
    {
        nuint first = 0;
        for (int i = 0; i < 1000; i++)
        {
            // The heap gives the block that was freed last, and this collection runs alone: the same key every time.
            nuint window = EnbSignalMap.NewKey(0x7D0);
            if (i == 0) first = window;
            Assert.Equal(first, window);
            var gadget = Add(window);
            Assert.Equal(3, _manager.GroupCount);
            gadget.RemoveFromList(_manager);
            EnbGadget.Destroy(gadget);
            EnbSignalMap.FreeKey(window);
            Assert.Equal(1u, _manager.EntryCount);
        }
        Assert.Equal(2, _manager.GroupCount);
    }

    [Fact]
    public void ADestroyedGadgetGivesItsKeyBackOnce()
    {
        var keys = new HashSet<nuint>();
        for (int i = 0; i < 200; i++)
        {
            var gadget = new Rect();
            keys.Add(gadget.SignalKey);
            EnbGadget.Destroy(gadget);
        }
        Assert.Single(keys);

        var twice = new Rect();
        EnbGadget.Destroy(twice);
        EnbGadget.Destroy(twice);
        var next = new nuint[8];
        for (int i = 0; i < next.Length; i++) next[i] = EnbSignalMap.NewKey(0x30);
        Assert.Equal(next.Length, next.Distinct().Count());
        foreach (nuint key in next) EnbSignalMap.FreeKey(key);
    }

    [Fact]
    public void AGadgetThatWentAwayBeforeItsTurnIsNotUnderTheMouse()
    {
        var a = Add(1, 0, 0x100);
        var b = Add(1, 1);
        a.X30 = 0.9f;
        a.Listener18 = new Listener { Then = _ => { b.RemoveFromList(_manager); EnbGadget.Destroy(b); } };
        Put('A');
        EnbGadget.RunInput(_manager);
        Assert.Equal((0, 0u), (b.Hits, b.Flags2C & 0x1C));
        Assert.Null(EnbGadget.FrontGadget);
        Assert.Equal(0, _manager.UnderMouse3C.Count);
    }

    [Fact]
    public void ATakerThatWentAwayDoesNotStartToFlash()
    {
        var (gadget, robj, _) = Flashing();
        gadget.Listener18 = new Listener { Then = g => { g.RemoveFromList(_manager); EnbGadget.Destroy(g); } };
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.False(gadget.Flash20.Present);
        Assert.Null(robj.Copy);
    }

    private sealed class Tree(int level, params EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public int Level = level;
        public bool Keeps = true;
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
        public override int GetStaticSortLevel() => Level;
        public override void SetStaticSortLevel(int level) { if (Keeps) Level = level; }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    [Fact]
    public void ASortLevelGoesToThePartsLowerOnlyWhenAsked()
    {
        Tree leaf = new(1), part = new(1, leaf), top = new(1, part);
        EnbRenderObjFunctions.SetSortLevel(top, 9, false);
        Assert.Equal((9, 9, 9), (top.Level, part.Level, leaf.Level));
        EnbRenderObjFunctions.SetSortLevel(top, 9, true);
        Assert.Equal((9, 8, 7), (top.Level, part.Level, leaf.Level));
        EnbRenderObjFunctions.SetSortLevel(top, 0, true);
        Assert.Equal((0, 0, 0), (top.Level, part.Level, leaf.Level));
        part.Keeps = false;
        EnbRenderObjFunctions.SetSortLevel(top, 9, true);
        Assert.Equal((9, 0, 8), (top.Level, part.Level, leaf.Level));
        Assert.Equal((1, 1), (part.RefCount, leaf.RefCount));
    }

    [Fact]
    public void TheLevelComesFromTheLowestPartThatHasOne()
    {
        Tree obj = new(3), like = new(0, new Tree(0), new Tree(12), new Tree(7), new Tree(20));
        Assert.True(EnbRenderObjFunctions.AdjustSortLevel(obj, -1, like));
        Assert.Equal(6, obj.Level);
        Assert.True(EnbRenderObjFunctions.AdjustSortLevel(obj, -1, new Tree(0, new Tree(0))));
        Assert.Equal(31, obj.Level);
        Assert.False(EnbRenderObjFunctions.AdjustSortLevel(obj, 0, new Tree(0)));
        Assert.False(EnbRenderObjFunctions.AdjustSortLevel(obj, -7, like));
    }

    [Fact]
    public void AGadgetMayGoAwayInItsOwnEvent()
    {
        var a = Add(1, 0);
        var b = Add(1, 1);
        a.Listener18 = new Listener { Then = g => { g.RemoveFromList(_manager); EnbGadget.Destroy(g); } };
        EnbGadget.RunInput(_manager);
        Assert.Equal([b], Walk());
        Assert.Equal(2, _manager.UnderMouse3C.Count);
        Assert.Equal(4u, b.Flags2C & 4);
    }

    [Fact]
    public void NamesCountWhileTheTextStaysTheSame()
    {
        static string Name(EnbGadget g) => Encoding.Latin1.GetString(EnbGadget.TextOf(g.Name24));
        var a = new Rect();
        var b = new Rect();
        a.SetName("other"u8);
        a.SetName("button\0rest"u8);
        b.SetName("button"u8);
        Assert.Equal(("button_0", "button_1"), (Name(a), Name(b)));
        a.SetName(""u8);
        Assert.Equal("button_0", Name(a));
        a.SetName("0123456789012345678901234567890123456789"u8);
        Assert.Equal("0123456789012345678901234567890_0", Name(a));
        a.SetName("button"u8);
        Assert.Equal("button_0", Name(a));
        a.AddToList(_manager, 1);
        b.AddToList(_manager, 1);
        Assert.Same(b, _manager.FindByName("button_1\0"u8.ToArray()));
        Assert.Null(_manager.FindByName("button_2"u8.ToArray()));
        Assert.Null(_manager.FindByName(null));
        Assert.Equal([0x76], _lines);
    }

    [Fact]
    public void ATooltipComesFromTheIniWithItsArguments()
    {
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[Radar]\r\nzoom=Zoom %d of %s\r\nplain=Plain\r\n");
        EnbGadget.ForgetTooltips(); // another test may have read the installed one
        static string Tip(EnbGadget g) => Encoding.Latin1.GetString(EnbGadget.TextOf(g.Tooltip14));
        var a = new Rect();
        a.SetLocalizedTooltip("Radar"u8, "zoom"u8, 3, "ten"u8.ToArray());
        Assert.Equal(("Zoom 3 of ten", 0x80u), (Tip(a), a.Flags2C & 0x80));
        Assert.StartsWith("Radar_zoom_", Encoding.Latin1.GetString(EnbGadget.TextOf(a.Name24)));
        a.Flags2C &= ~0x80u;
        byte* same = a.Tooltip14;
        a.SetLocalizedTooltip("Radar"u8, "zoom"u8, 3, "ten"u8.ToArray());
        Assert.True(same == a.Tooltip14 && (a.Flags2C & 0x80) == 0);
        a.SetLocalizedTooltip("Radar"u8, "none"u8);
        Assert.Equal(("ToolTip [Radar]:none not found!", 0x80u), (Tip(a), a.Flags2C & 0x80));
        a.Flags2C &= ~0x80u;
        a.SetLocalizedTooltip(default, default);
        Assert.True(a.Tooltip14 == null && (a.Flags2C & 0x80) != 0);
        Assert.Empty(_lines);
        a.SetLocalizedTooltip("Radar"u8, default);
        Assert.Equal([0xF9], _lines);
        a.SetTooltip(""u8);
        Assert.True(a.GetTooltip() == null);
    }

    private (Rect Gadget, Model Object, EnbClientUiView Scene) Flashing(bool mesh = true)
    {
        var list = new EnbClientUiList();
        var scene = new EnbClientUiView(list);
        var robj = new Model(mesh ? Mesh() : null) { Level = 7 };
        list.List.PushInterface("window");
        list.List.SetCurrentInterface("window");
        robj.AddToScene(scene);
        list.List.SetCurrentInterface(null);
        var gadget = Add();
        gadget.FlashObject = robj;
        return (gadget, robj, scene);
    }

    [Fact]
    public void AFlashShowsAnAdditiveCloneInFrontAndEndsAfterTheMouseLeft()
    {
        var (gadget, robj, scene) = Flashing();
        int events = 0;
        var layers = ((EnbClientUiList)scene.List9C).List;
        var open = new List<object?>();
        EnbSignalHandler<EnbFlashingGadgetEvent> handler = (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) =>
        {
            events++;
            open.Add(layers.Current?.Interface);
        };
        EnbSignalMap.Interface.Connect(0, this, handler);
        try
        {
            gadget.StartFlash(false, null);
            var clone = robj.Copy!;
            Assert.True(gadget.Flash20.Present);
            Assert.Same(clone, gadget.Flash20.Object4);
            Assert.Equal((scene, 6, 2, 1), (clone.PeekScene(), clone.Level, robj.RefCount - 1, events));
            var part = (EnbMeshClass)clone.GetSubObject(0)!;
            Assert.Equal(0x000984C0u & 0xFFFF7F3F | 0x4020, part.Model!.CurrentMaterial.Shaders[0]);
            Assert.Equal(5, part.GetStaticSortLevel());
            gadget.StartFlash(false, null);
            Assert.Equal(1, events);

            gadget.FlashAt = new(1f, 2f, 3f);
            gadget.Flags2C |= 0xC;
            gadget.StepFlash();
            Assert.True(gadget.Flash20.Entered0C);
            Assert.Equal((1f, 2f, 3f), (clone.Transform.M14, clone.Transform.M24, clone.Transform.M34));
            gadget.Flags2C &= ~4u;
            gadget.Flags2C |= 0x800;
            gadget.StepFlash();
            Assert.False(gadget.Flash20.Entered0C);
            gadget.Flash20.Entered0C = true;
            gadget.Flags2C &= ~0x800u;
            gadget.StepFlash();
            Assert.False(gadget.Flash20.Present);
            Assert.True(clone.Freed);
            Assert.Null(clone.PeekScene());
            Assert.Equal((2, 2), (events, robj.RefCount));
            Assert.Equal(["window", null], open);
            Assert.Null(layers.Current);
            gadget.StepFlash();
            Assert.Equal([0x40C], _lines);
        }
        finally { EnbSignalMap.Interface.Disconnect(0, this, handler); }
    }

    [Theory]
    [InlineData(0u, 1f)]
    [InlineData(250u, 0.5f)]
    [InlineData(750u, 0.5f)]
    public void TheBrightnessGoesDownAndUpInASecond(uint ms, float bright)
    {
        var (gadget, robj, _) = Flashing();
        gadget.StartFlash(false, null);
        _now += 1000 - EnbTimerOrigin.GetMilliseconds() % 1000 + ms;
        gadget.StepFlash();
        var info = ((EnbMeshClass)robj.Copy!.GetSubObject(0)!).Model!.MaterialInfo;
        Assert.Equal(bright, info.VertexMaterials[0].Material.Emissive.X, 1e-4f);
        gadget.StopFlash();
    }

    [Fact]
    public void AnObjectWithoutAMeshDoesNotFlashAndTheFlagForbidsIt()
    {
        var (gadget, robj, _) = Flashing(false);
        gadget.StartFlash(false, null);
        Assert.False(gadget.Flash20.Present);
        Assert.True(robj.Copy!.Freed);
        Assert.Equal(2, robj.RefCount);
        var (other, mesh, _) = Flashing();
        other.Flags2C |= 0x400;
        other.StartFlash(false, null);
        Assert.Null(mesh.Copy);
    }

    [Fact]
    public void UnderTheMouseForTwoStepsAGadgetFlashesAndTheTakerEndsIt()
    {
        var (gadget, _, _) = Flashing();
        gadget.EventMask10 = 1;
        EnbGadget.RunInput(_manager);
        Assert.False(gadget.Flash20.Present);
        EnbGadget.RunInput(_manager);
        Assert.True(gadget.Flash20.Present);
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.False(gadget.Flash20.Present);
        gadget.SetEnabled(false);
        EnbGadget.RunInput(_manager);
        Assert.False(gadget.Flash20.Present);
    }

    [Fact]
    public void TheArrowsCloseInOnTheObject()
    {
        var scene = new EnbSimpleSceneClass();
        var arrows = new EnbUserClickIndicator();
        var model = (Model)arrows.Model00!;
        Assert.Equal([1, 2, 3, 4], model.Captured);
        Assert.False(arrows.Show(null));
        Assert.False(arrows.Show(new View(null)));
        Assert.Equal([0x6D, 0x7D], _lines);
        Assert.True(arrows.Show(new View(scene)));
        Assert.Equal((6f, true, true), (arrows.Distance34, arrows.Moving38, model.IsHidden()));
        _dx8.SetSyncTime(100);
        _dx8.SetSyncTime(104);
        var sphere = new EnbSphereClass { Center = new(1f, 2f, 3f), Radius = 5f };
        arrows.Step(sphere);
        Assert.Equal(4f, arrows.Distance34);
        Assert.Equal([(1, 0f, 4f), (2, 4f, 0f), (4, -4f, 0f), (3, 0f, -4f)], model.Bones);
        Assert.False(model.IsHidden());
        Assert.Equal((1f, 2f, 3f), (model.Transform.M14, model.Transform.M24, model.Transform.M34));
        Assert.Equal(MathF.Sqrt(0.5f), model.Transform.M11, 1e-6f);
        Assert.Equal(-MathF.Sqrt(0.5f), model.Transform.M12, 1e-6f);
        float before = model.Transform.M11;
        arrows.Step(sphere);
        Assert.False(arrows.Moving38);
        Assert.Equal(4, model.Bones.Count);
        Assert.NotEqual(before, model.Transform.M11);
        sphere.Radius = 7.5f;
        arrows.Step(sphere);
        Assert.Equal(6f, arrows.Distance34);
        sphere.Radius = 6.25f;
        arrows.Step(sphere);
        Assert.Equal(5f, arrows.Distance34);
        sphere.Radius = 7.5f;
        arrows.Step(sphere);
        Assert.Equal(6f, arrows.Distance34);
        arrows.Destroy();
        Assert.Empty(model.Captured);
        Assert.True(model.Freed);
        Assert.Null(model.PeekScene());
    }

    [Fact]
    public void AStepOfTheInputAndOfAFlashAllocatesNothing()
    {
        var (flashing, _, _) = Flashing();
        flashing.EventMask10 = 0;
        for (int i = 0; i < 20; i++) Add((uint)(2 + i % 4), i).Listener18 = null;
        flashing.StartFlash(false, null);
        flashing.Flags2C |= 0x800;
        Assert.True(flashing.Flash20.Present);
        for (int i = 0; i < 50; i++) Step(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Step(i);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(flashing.Flash20.Present);

        void Step(int i)
        {
            _now += 17;
            _dx8.SetSyncTime(_now);
            _mouse.X = i % 3 == 0 ? 2f : 0.5f;
            if (i % 5 == 0)
            {
                EnbInputHandlers.State!.Read = EnbInputHandlers.State.Write = 0;
                Put(1);
            }
            EnbGadget.RunInput(_manager);
        }
    }
}
