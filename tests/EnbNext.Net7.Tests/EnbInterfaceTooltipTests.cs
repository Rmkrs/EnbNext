using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The windows that lay themselves out (dynamic_window files) and the tooltip (tooltip.cpp) that stands on them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceTooltipTests : IDisposable
{
    private const string Ini = "[FRAME]\r\nMinX=10\r\nMinY=20\r\nMaxX=400\r\nMaxY=100\r\nBorderX=4\r\nBorderY=3\r\nMeshFile=frame\r\nAnimX=wide\r\nAnimY=high\r\n"
        + "[TOOLTIPS]\r\nUse=FRAME\r\nBorderY=5\r\n[NOANIM]\r\nMeshFile=frame\r\nBorderX=4\r\n[LOST]\r\nUse=FRAME\r\nAnimX=lost\r\n"
        + "[BAD]\r\nMinX=-1\r\nMinY=-1\r\nMaxX=-2\r\nMaxY=-3\r\nMeshFile=frame\r\n[DEEP]\r\nUse=TOOLTIPS\r\nMinX=12\r\n[RING]\r\nUse=GNIR\r\nMinX=7\r\n[GNIR]\r\nUse=RING\r\n";

    private sealed class View : EnbClientView;

    private sealed class PlainView : EnbUiView;

    private sealed class Mouse : IEnbInterfaceMouse
    {
        public void Restore00515400() { }
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture) => 0;
        public Vector2 Place14 { get; set; } = new(0.5f, 0.5f);
        public Vector2 Size1C => default;
    }

    private sealed class Client(List<string> log) : IEnbInterfaceClient
    {
        public readonly Mouse Pointer = new();
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => Pointer;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public bool ShowsGadgetNames10 { get; set; }
        public void SendGadgetControl(int action, byte* name) => log.Add(action + " " + Encoding.Latin1.GetString(EnbGadget.TextOf(name)));
    }

    private sealed class Keys : EnbKeyboardHandler
    {
        public bool Alt;
        public override bool Query(int key, int withModifiers) => Alt && key == 0x12 && withModifiers == 0;
    }

    private sealed class Options(float delay) : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => name == "Interface_Tooltip_Delay" ? delay : -1f;
    }

    /// <summary>A picture with a box of its own.</summary>
    private class Obj(float x, float y, float halfWidth, float halfHeight) : EnbRenderObjClass
    {
        public int Level = -1;
        public Vector3 Extent = new(halfWidth, halfHeight, 0f);
        public Vector3 At => new(Transform.M14, Transform.M24, Transform.M34);
        public override void GetObjectBox(ref EnbAABoxClass box) => (box.Center, box.Extent) = (new Vector3(x, y, 0f), Extent);
        public override void SetStaticSortLevel(int level) => Level = level;
        public override int GetStaticSortLevel() => Level;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>The model of a frame: what it was last shown with.</summary>
    private sealed class Frame() : Obj(0f, 0f, 1f, 1f)
    {
        public readonly List<(string, float, float)> Shown = [];
        private EnbMeshClass? _mesh;
        public bool OwnMaterial => ((EnbMeshClass)GetSubObject(0)!).Model!.MaterialInfo.VertexMaterials[0].Reserved64 != 0;
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            if (_mesh is null)
            {
                var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = [default], Normals = [default] };
                model.CurrentMaterial.SetShader(0x000984C0, 0);
                model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
                _mesh = new EnbMeshClass { Model = model };
            }
            _mesh.AddRef();
            return _mesh;
        }
        protected override void Destruct()
        {
            _mesh?.ReleaseRef();
            _mesh = null;
            base.Destruct();
        }
        public override void SetAnimation(EnbHAnimComboClass? combo)
        {
            Shown.Clear();
            for (int i = 0; i < combo!.Count; i++) Shown.Add((combo.GetAnim(i)!.GetName(), combo.GetFrame(i), combo.GetPrevFrame(i)));
        }
    }

    private sealed class Clip(string name) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 10;
        public override float GetFrameRate() => 30f;
        public override Vector3 GetTranslation(int pivot, float frame) => default;
        public override Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public Frame? Made;
        public readonly List<Clip> Clips = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name) => name is "frame" ? Made = new Frame() : null;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
        {
            if (name is "lost") return null;
            var clip = new Clip(name.ToString());
            Clips.Add(clip);
            return clip;
        }
    }

    /// <summary>An element that notes the room it gets.</summary>
    private sealed class Part(float width, float height, uint flags = 0) : EnbDynamicObject(new Obj(0f, 0f, width / 2f, height / 2f), flags)
    {
        public Vector2 PlacedAt, PlacedSize;
        public Obj Own => (Obj)RenderObject08!;
        public override void Place(Vector2 place, Vector2 size)
        {
            (PlacedAt, PlacedSize) = (place, size);
            base.Place(place, size);
        }
    }

    private sealed class Parent : IEnbDynamicParent
    {
        public int Changes;
        public void OnChildChanged(EnbDynamicElement child) => Changes++;
        public void Clear(bool deep) { }
        public bool Remove(EnbDynamicElement? child) => false;
    }

    private sealed class Box(EnbAABoxClass box = default) : EnbRectGadget(0, 0, 640, 480, 0x1FF)
    {
        public readonly List<uint> Asked = [];
        public string? Next;
        public override void Slot20(uint value)
        {
            Asked.Add(value);
            if (value != 0 || Next is null) return;
            SetTooltip(Encoding.Latin1.GetBytes(Next + "\0"));
            Next = null;
        }
        public override void GetBox(out EnbAABoxClass at) => at = box;
    }

    private const uint LT = EnbDynamicElement.Left | EnbDynamicElement.Top;

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly IEnbMainViewOptions? _optionsBefore = EnbInterfaceTooltip.Options;
    private readonly uint _connected = EnbSignalMap.Interface.Count;
    private readonly List<int> _lines = [];
    private readonly List<string> _log = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Assets _assets;
    private readonly Keys _keys = new();
    private readonly Client _client;
    private readonly View _view;
    private uint _now = 5000;

    public EnbInterfaceTooltipTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles(Ini);
        EnbDynamicBackgroundData.Forget();
        EnbW3DAssetManager.Instance = _assets = new Assets { Dx8 = _setup.Dx8, FileFactory = _setup.Files };
        EnbInputHandlers.Keyboard = _keys;
        EnbInterfaceTooltip.Options = new Options(50f);
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds();
        var font = _setup.Font;
        font.PixelWidth.AsSpan().Fill(6);
        font.Spacing = font.BaseSpacing = 0;
        font.PixelHeight = 10;
        font.Scale = 1f;
        (font.DisplayWidth, font.DisplayHeight) = (640f, 480f);
        _client = new Client(_log);
        _view = new View { Client4C = _client };
        _view.InitializeClientViewRenderResources();
    }

    public void Dispose()
    {
        _view.ReleaseClientViewRenderResources();
        EnbTimerOrigin.Reset();
        EnbInterfaceTooltip.Options = _optionsBefore;
        EnbClientGameObject.Files = _filesBefore;
        EnbDynamicBackgroundData.Forget();
        _setup.Dispose();
        EnbRetailReport.DiagnosticManager = _reportBefore;
        Assert.Equal(_connected, EnbSignalMap.Interface.Count);
    }

    // ---- an object ----

    [Theory]
    [InlineData(0u, 106f, 48f)]
    [InlineData(LT, 100f, 50f)]
    [InlineData(EnbDynamicElement.Right | EnbDynamicElement.Bottom, 112f, 46f)]
    public void AnObjectStandsInItsRoomWhereItsFlagsSay(uint flags, float x, float y)
    {
        var obj = new Obj(10f, 20f, 4f, 3f);
        var element = new EnbDynamicObject(obj, flags);
        Assert.Equal((2, new Vector2(8f, 6f), true), (obj.RefCount, element.GetSize(), element.IsChanged()));
        element.Place(new Vector2(100f, 50f), new Vector2(20f, 10f));
        Assert.Equal((false, new Vector2(20f, 10f)), (element.IsChanged(), element.GetGivenSize()));
        element.MoveTo(new Vector2(1f, 2f));
        // Its own top left corner, (6, 23), comes to the place.
        Assert.Equal(new Vector3(x + 1f - 6f, y + 2f - 23f, 0f), obj.At);
        element.GetBox30(out var box);
        Assert.Equal((new Vector3(10f, 5f, 0f), new Vector3(x + 1f + 10f, y + 2f - 5f, 0f)), (box.Extent, box.Center));
        element.ReleaseRef();
        Assert.Equal(1, obj.RefCount);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AnObjectTellsItsParentOfEachChange()
    {
        var parent = new Parent();
        Obj a = new(0f, 0f, 4f, 3f), b = new(0f, 0f, 1f, 9f);
        var element = new EnbDynamicObject(a, EnbDynamicElement.GrowX);
        element.SetParent(parent);
        Assert.Equal(1, parent.Changes);
        element.SetLeastSize(new Vector2(5f, 7f));
        Assert.Equal((2, new Vector2(8f, 7f)), (parent.Changes, element.GetSize()));
        element.AddFlags(EnbDynamicElement.GrowX);
        Assert.Equal(2, parent.Changes);
        element.AddFlags(EnbDynamicElement.Left);
        element.SetAlignment(EnbDynamicElement.Bottom | EnbDynamicElement.GrowY);
        Assert.Equal((4, true, false, false, false),
            (parent.Changes, element.Has(EnbDynamicElement.GrowX | EnbDynamicElement.Bottom), element.Has(EnbDynamicElement.GrowX | EnbDynamicElement.Left), element.Has(EnbDynamicElement.Left), element.Has(EnbDynamicElement.GrowY)));
        element.RemoveFlags(EnbDynamicElement.GrowX);
        Assert.False(element.Has(EnbDynamicElement.GrowX));

        // Another object: where the scene, the level and (here) the place are the same.
        var scene = _view.GetScene();
        _view.GetSortList()!.SetCurrentToBaseLayer();
        element.SetSortLevel(4);
        element.AddToScene(scene);
        _view.GetSortList()!.SetCurrentToBottomLayer();
        element.AddToScene(scene); // there already: it stays in its layer
        Assert.Same(_view.GetSortList()!.BaseLayer, _view.GetSortList()!.RenderObjMap.Find(a)!.Value);
        a.SetPosition(new Vector3(3f, 2f, 1f));
        element.ReplaceObject(b);
        Assert.Equal((1, 2, null, scene, 4, new Vector3(3f, 2f, 1f)), (a.RefCount - 0, b.RefCount - 1, a.PeekScene(), b.PeekScene(), b.Level, b.At));
        Assert.Equal((new Vector2(5f, 18f), scene, 4), (element.GetSize(), element.GetScene(), element.GetSortLevel()));
        element.RemoveFromScene();
        Assert.Null(element.GetScene());
        Assert.Empty(_lines);

        element.SetParent(parent);
        element.SetParent(null);
        element.ClearParent();
        element.ClearParent();
        element.SetObject(null);
        element.GetBox30(out _);
        element.MoveTo(default);
        Assert.Equal([0x90, 0x90, 0x91, 0x9A, 0x81, 0xD7], _lines);
        Assert.Equal(new Vector2(5f, 7f), element.GetSize());
        element.ReleaseRef();
    }

    // ---- a row and a column ----

    [Fact]
    public void ARowGivesTheRoomThatIsLeftToThoseThatGrow()
    {
        var row = new EnbDynamicRow(0);
        Part a = new(8f, 6f), b = new(4f, 10f, EnbDynamicElement.GrowX), c = new(2f, 2f, EnbDynamicElement.Top | EnbDynamicElement.GrowX), d = new(2f, 2f, EnbDynamicElement.Bottom), e = new(2f, 2f, EnbDynamicElement.GrowY);
        row.Append(a);
        row.Append(b);
        row.Set(c, 3); // place 2 stays empty
        row.Append(d);
        row.Append(e);
        Assert.Equal((5 + 1, new Vector2(18f, 10f), true, true), (row.Count, row.GetSize(), row.Has(EnbDynamicElement.GrowX), row.Has(EnbDynamicElement.GrowY)));
        row.Place(new Vector2(100f, 50f), new Vector2(24f, 12f));
        Assert.Equal((new Vector2(100f, 47f), new Vector2(8f, 6f)), (a.PlacedAt, a.PlacedSize));
        Assert.Equal((new Vector2(108f, 49f), new Vector2(7f, 10f)), (b.PlacedAt, b.PlacedSize));
        // The empty place is as wide as what the one before it needs.
        Assert.Equal((new Vector2(119f, 50f), new Vector2(5f, 2f)), (c.PlacedAt, c.PlacedSize));
        Assert.Equal((new Vector2(124f, 40f), new Vector2(2f, 2f)), (d.PlacedAt, d.PlacedSize));
        Assert.Equal((new Vector2(126f, 50f), new Vector2(2f, 12f)), (e.PlacedAt, e.PlacedSize));
        Assert.True(row.IsChanged());
        row.MoveTo(new Vector2(1f, 2f));
        Assert.Equal(new Vector3(100f + 1f + 4f, 47f + 2f - 3f, 0f), a.Own.At);
        row.GetBox30(out var box);
        Assert.Equal((new Vector3(12f, 6f, 0f), new Vector3(113f, 46f, 0f)), (box.Extent, box.Center));
        Assert.Equal((new Vector2(24f, 12f), null, row), (row.GetGivenSize(), row.GetScene(), row.AsParent()));
        Assert.Empty(_lines);
        row.Place(default, new Vector2(4f, 3f)); // less than it needs
        Assert.Equal([0xA3, 0xA4], _lines);
        Assert.Equal((new Vector2(8f, 0f + 3.5f), new Vector2(4f, 10f)), (b.PlacedAt, b.PlacedSize));
        FreeAll(row, a, b, c, d, e);
    }

    [Fact]
    public void AColumnIsTheSameTheOtherWay()
    {
        var column = new EnbDynamicColumn(0);
        Part a = new(6f, 8f), b = new(10f, 4f, EnbDynamicElement.GrowY), c = new(2f, 2f, EnbDynamicElement.Left | EnbDynamicElement.GrowY), d = new(2f, 2f, EnbDynamicElement.Right), e = new(2f, 2f, EnbDynamicElement.GrowX);
        column.Append(a);
        column.Append(b);
        column.Set(c, 3);
        column.Append(d);
        column.Append(e);
        Assert.Equal(new Vector2(10f, 18f), column.GetSize());
        column.Place(new Vector2(100f, 50f), new Vector2(12f, 24f));
        Assert.Equal((new Vector2(103f, 50f), new Vector2(6f, 8f)), (a.PlacedAt, a.PlacedSize));
        Assert.Equal((new Vector2(101f, 42f), new Vector2(10f, 7f)), (b.PlacedAt, b.PlacedSize));
        Assert.Equal((new Vector2(100f, 31f), new Vector2(2f, 5f)), (c.PlacedAt, c.PlacedSize));
        Assert.Equal((new Vector2(110f, 26f), new Vector2(2f, 2f)), (d.PlacedAt, d.PlacedSize));
        Assert.Equal((new Vector2(100f, 24f), new Vector2(12f, 2f)), (e.PlacedAt, e.PlacedSize));
        Assert.Empty(_lines);
        column.Place(default, new Vector2(3f, 4f));
        Assert.Equal([0xA3, 0xA4], _lines);
        Assert.Equal((new Vector2(-3.5f, -8f), new Vector2(10f, 4f)), (b.PlacedAt, b.PlacedSize));
        FreeAll(column, a, b, c, d, e);
    }

    private static void FreeAll(EnbDynamicLine line, params Part[] parts)
    {
        foreach (var part in parts) Assert.Equal(2, part.RefCount);
        line.ReleaseRef();
        foreach (var part in parts)
        {
            Assert.Equal(1, part.RefCount);
            var obj = part.Own;
            part.ReleaseRef();
            Assert.Equal(1, obj.RefCount); // the test's own
        }
    }

    [Fact]
    public void ALineLetsGoOfWhatLeavesIt()
    {
        var line = new EnbDynamicRow(0);
        Part a = new(8f, 6f, EnbDynamicElement.GrowX), b = new(4f, 10f);
        line.SetSortLevel(3);
        line.Append(a);
        line.Set(b, 0);
        Assert.Equal((1, 2, 3, 1, new Vector2(4f, 10f), false), (a.RefCount, b.RefCount, b.Own.Level, line.Count, line.GetSize(), line.Has(EnbDynamicElement.GrowX)));
        line.Append(a);
        line.SetSortLevel(5);
        _view.GetSortList()!.SetCurrentToBaseLayer();
        line.AddToScene(_view.GetScene());
        Assert.Equal((5, _view.GetScene(), 5), (a.Own.Level, a.GetScene(), line.GetSortLevel()));
        // One that is replaced leaves the scene too.
        var third = new Part(1f, 1f);
        line.Set(third, 2);
        third.AddToScene(_view.GetScene());
        line.Set(new Part(1f, 1f), 2);
        Assert.Equal((null, 1), (third.GetScene(), third.RefCount));
        Assert.True(line.Remove(line.Elements[2]));
        line.Elements.Erase(2, 3);
        Assert.True(line.Remove(a));
        Assert.Equal((2, 1, null, new Vector2(4f, 10f)), (line.Count, a.RefCount, a.GetScene(), line.GetSize()));
        Assert.False(line.Remove(a));
        Assert.False(line.Remove(null));
        line.SetLeastSize(new Vector2(20f, 1f));
        Assert.Equal(new Vector2(20f, 10f), line.GetSize());
        line.RemoveFromScene();
        Assert.Null(b.GetScene());
        Assert.Empty(_lines);
        line.Set(null, 0);
        Assert.Equal([0x34], _lines);
        // A line in a line is emptied with it only when that is asked.
        var inner = new EnbDynamicColumn(0);
        inner.Append(a);
        line.Append(inner);
        line.Clear(false);
        Assert.Equal((0, 1, 1), (line.Count, inner.Count, inner.RefCount));
        line.Append(inner);
        line.Clear(true);
        Assert.Equal((0, 0, 1, 1), (line.Count, inner.Count, a.RefCount, b.RefCount));
        foreach (var gone in (EnbDynamicElement[])[line, inner, a, b]) gone.ReleaseRef();
    }

    // ---- the frame ----

    [Fact]
    public void AFrameIsAsLargeAsItsContents()
    {
        var frame = new EnbDynamicBackground("TOOLTIPS\0"u8, 0);
        var data = frame.Data60;
        Assert.Equal((10, 20, 400, 100, new Vector2(4f, 5f)), (data.LeastX08, data.LeastY0C, data.MostX10, data.MostY14, data.Border18));
        Assert.Equal(("frame", "wide", "high"), (data.Mesh20, data.AnimX30, data.AnimY40));
        var model = _assets.Made!;
        Assert.Same(model, frame.RenderObject08);
        Assert.True(model.OwnMaterial);
        Assert.Equal((1, new Vector2(4f, 5f)), (model.RefCount, frame.GetSize()));
        var part = new Part(30f, 20f);
        frame.SetSortLevel(3);
        _view.GetSortList()!.SetCurrentToBaseLayer();
        frame.AddToScene(_view.GetScene());
        frame.SetContents(part);
        Assert.Equal((2, 2, _view.GetScene(), new Vector2(40f, 32f)), (part.RefCount, part.Own.Level, part.GetScene(), frame.GetSize()));
        frame.Place(new Vector2(100f, 50f), new Vector2(40.6f, 32.4f));
        Assert.Equal([("wide", 31f, 0f), ("high", 12f, 0f)], model.Shown);
        Assert.Equal((new Vector2(104f, 45f), new Vector2(40.6f - 8f, 32.4f - 10f)), (part.PlacedAt, part.PlacedSize));
        frame.MoveTo(new Vector2(1f, 2f));
        Assert.Equal((121.3f, 35.8f), (MathF.Round(part.Own.At.X, 3), MathF.Round(part.Own.At.Y, 3)));
        // The rest of a unit is on both sides; the model is 2 wide and high round its middle.
        Assert.Equal(new Vector3((float)((40.6f - 41f) * 0.5f + 100f) + 1f + 1f, (float)(50f - (32.4f - 32f) * 0.5f) + 2f - 1f, 0f), model.At);
        frame.Place(default, new Vector2(1000f, 1f)); // no larger and no smaller than the file says
        Assert.Equal([("wide", 390f, 31f), ("high", 0f, 12f)], model.Shown);
        frame.SetLeastSize(new Vector2(50f, 60f));
        Assert.Equal(new Vector2(42f, 50f), part.GetSize());
        Assert.Empty(_lines);
        frame.SetLeastSize(new Vector2(8f, 9f));
        Assert.Equal([0xD6, 0xD7], _lines);
        Assert.False(frame.Remove(null));
        Assert.False(frame.Remove(new Part(1f, 1f)));
        frame.OnChildChanged(new Part(1f, 1f));
        Assert.Equal([0xD6, 0xD7, 0x153, 0x138], _lines);
        frame.SetSortLevel(9);
        Assert.Equal((9, 8), (model.Level, part.Own.Level));
        Assert.True(frame.Remove(part));
        Assert.Equal((null, 1, null), (frame.Contents50, part.RefCount, part.GetScene()));
        frame.SetContents(part);
        frame.RemoveFromScene();
        Assert.Equal((null, null), (model.PeekScene(), part.GetScene()));
        int free = EnbHAnimComboEntryPool.FreeCount;
        frame.ReleaseRef();
        Assert.Equal((true, free + 2, 1), (model.Freed, EnbHAnimComboEntryPool.FreeCount, part.RefCount));
        Assert.All(_assets.Clips[^2..], clip => Assert.True(clip.Freed));
        part.ReleaseRef();
    }

    [Fact]
    public void AFrameTheFileDoesNotHaveIsEmpty()
    {
        var none = new EnbDynamicBackground("NOPE\0"u8, 0);
        Assert.Equal([0x93], _lines);
        Assert.IsType<EnbNullRenderObjClass>(none.RenderObject08);
        none.Place(new Vector2(3f, 4f), new Vector2(50f, 50f));
        none.MoveTo(default);
        // The empty object has a box of 0.2 round it, whose corner goes there.
        Assert.Equal(new Vector2(3.1f, 3.9f), new Vector2(none.RenderObject08!.Transform.M14, none.RenderObject08.Transform.M24));
        var still = new EnbDynamicBackground("NOANIM\0"u8, 0);
        Assert.IsType<EnbNullRenderObjClass>(still.RenderObject08);
        Assert.Equal([0x93], _lines);
        var lost = new EnbDynamicBackground("LOST\0"u8, 0);
        lost.Place(default, new Vector2(50f, 50f));
        Assert.Equal([0x93, 0x89], _lines);
        Assert.Equal([("high", 30f, 0f)], _assets.Made!.Shown);
        var bad = new EnbDynamicBackground("BAD\0"u8, 0);
        Assert.Equal([0x93, 0x89, 0x6E, 0x6F, 0x70, 0x71], _lines);
        var ring = new EnbDynamicBackground("RING\0"u8, 0);
        Assert.Equal((7, 0x93), (ring.Data60.LeastX08, _lines[^1]));
        var deep = new EnbDynamicBackground("DEEP\0"u8, 0);
        Assert.Equal((12, 20, new Vector2(4f, 5f)), (deep.Data60.LeastX08, deep.Data60.LeastY0C, deep.Data60.Border18));
        foreach (var gone in (EnbDynamicElement[])[none, still, lost, bad, ring, deep]) gone.ReleaseRef();
    }

    // ---- the window ----

    [Fact]
    public void AWindowPutsItsElementsInRows()
    {
        var window = new EnbDynamicWindow("TOOLTIPS\0"u8);
        Part a = new(30f, 10f), b = new(20f, 6f), c = new(8f, 4f);
        window.Add(b, 2); // the two before it are made
        Assert.Equal(3, window.RowCount);
        window.Add(a, 0);
        window.Add(c, -1);
        Assert.Equal(new Vector2(30f + 8f + 2f, 16f + 10f + 2f), window.GetSize());
        window.LayOut(window.GetSize());
        Assert.False(window.IsChanged());
        // A row stands in the middle of the 32 there are for it, one below the other from the top.
        Assert.Equal((new Vector2(5f, -5f), new Vector2(30f, 10f)), (a.PlacedAt, a.PlacedSize));
        Assert.Equal((new Vector2(6f, -15f), new Vector2(26f, -16f)), (b.PlacedAt, c.PlacedAt));
        var middle = new Vector2(10f, 20f);
        window.CentreOn(ref middle);
        Assert.Equal((new Vector2(10f, 20f), new Vector2(30f, 6f)), (window.GetMiddle(), middle));
        // Never nearer than 5 to a side, the left and the top one first.
        foreach (var (at, to) in ((Vector2, Vector2)[])[(new(-400f, 300f), new(-295f, 221f)), (new(400f, -300f), new(295f, -221f))])
        {
            middle = at;
            window.CentreOn(ref middle);
            Assert.Equal(to, window.GetMiddle());
        }
        // Something changed: the next time lays out again.
        c.SetLeastSize(new Vector2(40f, 4f));
        Assert.True(window.IsChanged());
        middle = default;
        window.CentreOn(ref middle);
        Assert.Equal((false, new Vector2(70f, 28f)), (window.IsChanged(), window.GetGivenSize()));

        Assert.True(window.Remove(a, 0));
        Assert.True(window.Remove(c));
        Assert.False(window.Remove(c));
        Assert.False(window.Remove(b, -9));
        Assert.True(window.Remove(b, -1));
        Assert.Equal([0x73], _lines);
        Assert.False(window.Remove(b, 3));
        Assert.False(window.Remove(null, 0));
        Assert.False(window.Remove(null));
        window.Add(null, 0);
        Assert.Equal([0x73, 0x76, 0x5C, 0xE4, 0x30], _lines);
        window.Add(a, -8);
        Assert.Equal((3, 2), (window.RowCount, a.RefCount));
        window.Clear(false);
        Assert.Equal((0, 1, 0), (window.RowCount, a.RefCount, ((EnbDynamicColumn)window.Contents50!).Count));
        window.Add(a, 0);
        var column = (EnbDynamicColumn)window.Contents50!;
        var row = column.Elements[0]!;
        window.ReleaseRef();
        Assert.Equal((true, 0, 0), (_assets.Made!.Freed, column.RefCount, row.RefCount));
        foreach (var part in (Part[])[a, b, c])
        {
            Assert.Equal(1, part.RefCount);
            part.ReleaseRef();
        }
    }

    // ---- the tooltip ----

    private static byte[] Z(string text) => Encoding.Latin1.GetBytes(text + "\0");

    private Box Under(EnbUiView view, string? tooltip, EnbAABoxClass box = default, bool front = true)
    {
        var gadget = new Box(box);
        if (tooltip is not null) gadget.SetTooltip(Z(tooltip));
        gadget.Flags2C |= front ? 0x14u : 4u;
        gadget.Flags2C &= 0xFFFFFF7F;
        view.Gadgets2C!.UnderMouse3C.PushBack(gadget);
        return gadget;
    }

    private static string TextOf(EnbInterfaceTooltip tooltip, int line)
    {
        var bytes = tooltip.Line(line).String2F0.Bytes;
        return Encoding.Latin1.GetString(bytes[..bytes.IndexOf((byte)0)]);
    }

    /// <summary>The first sight of a gadget moves the mouse's last place; the second takes it.</summary>
    private static void Watch(EnbInterfaceTooltip tooltip)
    {
        tooltip.Update();
        tooltip.Update();
    }

    [Fact]
    public void ATooltipComesAfterItsTimeAndGoesWithItsGadget()
    {
        var tooltip = _view.Tooltip30!;
        tooltip.Update();
        Assert.Null(tooltip.Gadget04);
        var gadget = Under(_view, "0123456789 0123456789 0123456789");
        tooltip.Update();
        Assert.Null(tooltip.Gadget04); // the mouse moved
        _view.UpdateUiSystems(); // the view does it each frame
        Assert.Same(gadget, tooltip.Gadget04);
        Assert.Equal([1u, 1u], gadget.Asked);
        Assert.Equal(1, EnbSignalMap.Interface.SlotCount(gadget.SignalKey));
        _now += 599;
        tooltip.Update();
        Assert.False(tooltip.IsShown);
        gadget.Flags2C |= 0x80;
        _now++;
        tooltip.Update();
        Assert.True(tooltip.IsShown);
        Assert.Equal((0x100u, 2), (gadget.Flags2C & 0x180, tooltip.Window14.RowCount));
        Assert.Equal(("0123456789 0123456789", "0123456789"), (TextOf(tooltip, 0), TextOf(tooltip, 1)));
        Assert.Equal((0, 2), (tooltip.Line(0).Field44C, tooltip.Line(0).RefCount));
        Assert.Null(tooltip.Window14.GetScene());
        tooltip.Update(); // now it is in the scene, in the top layer
        Assert.Same(_view.GetScene(), tooltip.Window14.GetScene());
        Assert.Same(_view.GetSortList()!.BaseLayer, _view.GetSortList()!.RenderObjMap.Find(_assets.Made!)!.Value);
        // There was no layer before: the top one stays, as in retail; another one is put back.
        Assert.Same(_view.GetSortList()!.BaseLayer, _view.GetSortList()!.Current);
        object other = new();
        _view.GetSortList()!.PushInterface(other);
        _view.GetSortList()!.SetCurrentInterface(other);
        tooltip.Update();
        Assert.Same(other, _view.GetSortList()!.Current!.Interface);
        _view.GetSortList()!.SetCurrentInterface(null);
        _view.GetSortList()!.PopInterface(other);
        var size = tooltip.Window14.GetGivenSize();
        Assert.Equal(new Vector2(size.X * 0.5f - 3f, size.Y * 0.5f - 3f), tooltip.Window14.GetMiddle());
        Assert.Equal(2, _assets.Made!.Level);
        _client.Pointer.Place14 = new Vector2(0.25f, 0.75f);
        tooltip.Update();
        Assert.Equal(new Vector2(size.X * 0.5f - 163f, size.Y * 0.5f - 123f), tooltip.Window14.GetMiddle());

        // A new text at once.
        gadget.Next = "A";
        gadget.SetEnabled(false);
        tooltip.Update();
        Assert.Equal((true, "A", 1, 1, 0x100u), (tooltip.IsShown, TextOf(tooltip, 0), tooltip.Line(0).Field44C, tooltip.Window14.RowCount, gadget.Flags2C & 0x180));
        Assert.Equal((3, 1), (tooltip.Line(0).RefCount, tooltip.Line(1).RefCount)); // its own, the element's and the scene's
        Assert.Same(_view.GetScene(), tooltip.Line(0).PeekScene());

        // The gadget goes.
        _view.Gadgets2C!.UnderMouse3C.Erase(0, 1);
        EnbGadget.Destroy(gadget);
        Assert.Equal((null, false, 0, null, 1), (tooltip.Gadget04, tooltip.IsShown, tooltip.Window14.RowCount, tooltip.Window14.GetScene(), tooltip.Line(0).RefCount));
        Assert.Empty(_lines);
        Assert.Empty(_log);
    }

    [Fact]
    public void AHeldGadgetHasNoTooltipUnlessAltIsDown()
    {
        var tooltip = _view.Tooltip30!;
        var gadget = Under(_view, "T");
        gadget.SetName(Z("The name"));
        string name = Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.Name24));
        Assert.StartsWith("The name", name);
        Watch(tooltip);
        _now += 600;
        tooltip.Update();
        Assert.True(tooltip.IsShown);
        EnbGadget.StickyLeft = gadget;
        try
        {
            tooltip.Update();
            Assert.Equal((false, 0u), (tooltip.IsShown, gadget.Flags2C & 0x100));
            _now += 5000;
            tooltip.Update();
            Assert.False(tooltip.IsShown);
            EnbGadget.StickyLeft = null;
            _now += 1199;
            tooltip.Update();
            Assert.False(tooltip.IsShown);
            _now++;
            tooltip.Update();
            Assert.True(tooltip.IsShown);

            // Asked for: at once, held or not.
            _view.Gadgets2C!.UnderMouse3C.Erase(0, 1);
            tooltip.Update();
            tooltip.ShowNow(); // nothing there
            _view.Gadgets2C.UnderMouse3C.PushBack(gadget);
            tooltip.Update();
            tooltip.Update();
            Assert.False(tooltip.IsShown);
            EnbGadget.StickyLeft = gadget;
            tooltip.ShowNow();
            tooltip.Update();
            Assert.True(tooltip.IsShown);
            EnbGadget.StickyLeft = null;
            // Away and back with Alt: the same.
            _view.Gadgets2C!.UnderMouse3C.Erase(0, 1);
            tooltip.Update();
            Assert.False(tooltip.IsShown);
            _keys.Alt = true;
            EnbGadget.StickyRight = gadget;
            _view.Gadgets2C.UnderMouse3C.PushBack(gadget);
            tooltip.Update();
            tooltip.Update();
            Assert.Equal((true, "T"), (tooltip.IsShown, TextOf(tooltip, 0)));
            Assert.Empty(_log);
            // For one who may see them: the gadget's name, and the server hears of it.
            _view.Gadgets2C.UnderMouse3C.Erase(0, 1);
            tooltip.Update();
            _client.ShowsGadgetNames10 = true;
            _view.Gadgets2C.UnderMouse3C.PushBack(gadget);
            tooltip.Update();
            tooltip.Update();
            Assert.Equal((true, name), (tooltip.IsShown, TextOf(tooltip, 0)));
            _view.Gadgets2C.UnderMouse3C.Erase(0, 1);
            tooltip.Update();
            Assert.Equal(["16 " + name], _log);
            // The next one without Alt has its own text again.
            _keys.Alt = false;
            EnbGadget.StickyRight = null;
            _view.Gadgets2C.UnderMouse3C.PushBack(gadget);
            tooltip.Update();
            _now += 600;
            tooltip.Update();
            Assert.Equal((true, "T"), (tooltip.IsShown, TextOf(tooltip, 0)));
            _view.Gadgets2C.UnderMouse3C.Erase(0, 1);
            tooltip.Update();
            Assert.Single(_log);
            // One without a name has its text with Alt too.
            _keys.Alt = true;
            var plain = Under(_view, "P");
            tooltip.Update();
            tooltip.Update();
            Assert.Equal((true, "P"), (tooltip.IsShown, TextOf(tooltip, 0)));
            _view.Gadgets2C.UnderMouse3C.Erase(0, 1);
            EnbGadget.Destroy(plain);
        }
        finally
        {
            EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        }
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheTimeIsAPartOfTheOptionAndShortForSomeGadgets()
    {
        var tooltip = _view.Tooltip30!;
        var gadget = Under(_view, "T", front: false);
        gadget.Flags2C |= 0x40;
        EnbInterfaceTooltip.Options = new Options(100f);
        Watch(tooltip);
        Assert.Same(gadget, tooltip.Gadget04); // one that is not in front will do
        _now += 29;
        tooltip.Update();
        Assert.False(tooltip.IsShown);
        _now++;
        tooltip.Update();
        Assert.True(tooltip.IsShown);
        // One in front goes before it; without a text there is none.
        var front = Under(_view, null);
        tooltip.Update();
        Assert.Equal((null, false), (tooltip.Gadget04, tooltip.IsShown));
        front.SetTooltip(Z("F"));
        EnbInterfaceTooltip.Options = null;
        _client.Pointer.Place14 = new Vector2(0.5f, 0.6f); // moved, up only
        tooltip.Update();
        Assert.Null(tooltip.Gadget04);
        tooltip.Update();
        Assert.Same(front, tooltip.Gadget04);
        tooltip.Update();
        Assert.True(tooltip.IsShown);
        _view.Gadgets2C!.UnderMouse3C.Erase(0, 2);
        EnbGadget.Destroy(gadget);
        Assert.Same(front, tooltip.Gadget04);
        var e = new EnbDestroyGadgetEvent { Gadget = gadget };
        EnbSignalMap.Interface.Emit(front.SignalKey, front, ref e);
        Assert.Equal([0xD2], _lines);
        EnbGadget.Destroy(front);
    }

    [Fact]
    public void ALongTextGetsWiderLinesUntilItFits()
    {
        var tooltip = _view.Tooltip30!;
        // Breaks of its own: as many lines and one, at 100.
        var gadget = Under(_view, "a\\nb\\nc");
        EnbInterfaceTooltip.Options = null;
        Watch(tooltip);
        tooltip.Update();
        Assert.Equal((3, "a", "c"), (tooltip.Window14.RowCount, TextOf(tooltip, 0), TextOf(tooltip, 2)));
        // 12 words of 10: 1, 2, 3, 3 a line at 100, 150, 200, 250.
        gadget.Next = string.Join(' ', Enumerable.Repeat("0123456789", 12));
        tooltip.Update();
        Assert.Equal((4, "0123456789 0123456789 0123456789"), (tooltip.Window14.RowCount, TextOf(tooltip, 0)));
        Assert.Empty(_lines);
        gadget.Next = string.Join("\\n", Enumerable.Range(0, 30));
        tooltip.Update();
        Assert.Equal((20, "19"), (tooltip.Window14.RowCount, TextOf(tooltip, 19)));
        Assert.Equal([0x14B], _lines);
        // No end of lines: 20 tries and the first 20.
        gadget.Next = string.Join(' ', Enumerable.Repeat(new string('w', 60), 40));
        tooltip.Update();
        Assert.Equal((20, new string('w', 60)), (tooltip.Window14.RowCount, TextOf(tooltip, 0))); // never wider than 600: one a line
        Assert.Equal([0x14B], _lines);
        _view.Gadgets2C!.UnderMouse3C.Erase(0, 1);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void WithoutAMouseItStandsOnTheGadget()
    {
        var view = new PlainView();
        view.InitializeClientViewRenderResources();
        var tooltip = view.Tooltip30!;
        EnbInterfaceTooltip.Options = null;
        var gadget = Under(view, "T", new EnbAABoxClass { Center = new Vector3(50f, 60f, 0f), Extent = new Vector3(9f, 7f, 0f) });
        tooltip.Update();
        Assert.Same(gadget, tooltip.Gadget04);
        tooltip.Update();
        float half = tooltip.Window14.GetGivenSize().Y * 0.5f;
        Assert.Equal(new Vector2(50f, 67f + half), tooltip.Window14.GetMiddle());
        tooltip.Update();
        tooltip.Window14.MoveTo(new Vector2(1f, 2f));
        var middle = tooltip.Window14.GetMiddle();
        tooltip.Update(); // it stands
        Assert.Equal(middle, tooltip.Window14.GetMiddle());
        view.ReleaseClientViewRenderResources();
        Assert.Null(view.Tooltip30);
        Assert.Equal(0, EnbSignalMap.Interface.SlotCount(gadget.SignalKey));
        EnbGadget.Destroy(gadget);
        view.Destroy();
    }

    [Fact]
    public void AShownTooltipAllocatesNothingAndAHundredLeaveNothing()
    {
        var gadget = Under(_view, "0123456789 0123456789 0123456789");
        EnbInterfaceTooltip.Options = null;
        var shown = _view.Tooltip30!;
        Watch(shown);
        shown.Update();
        shown.Update();
        Assert.True(shown.IsShown);
        float x = 0f;
        gadget.Asked.Capacity = 1000;
        EnbAllocations.None(200, () =>
        {
            _client.Pointer.Place14 = new Vector2(x += 0.001f, 0.5f);
            shown.Update();
        });
        shown.SetGadget(null);
        gadget.Asked.Clear();
        (int, int, int, uint) before = default;
        for (int i = 0; i < 102; i++)
        {
            var tooltip = new EnbInterfaceTooltip(_view);
            Watch(tooltip);
            tooltip.Update();
            tooltip.Update();
            Assert.True(tooltip.IsShown);
            var line = tooltip.Line(0);
            tooltip.Destroy();
            Assert.True(line.Freed && _assets.Made!.Freed);
            gadget.Asked.Clear();
            if (i == 1) before = Counts();
        }
        Assert.Equal(before, Counts());
        Assert.Empty(_lines);
        _view.Gadgets2C!.UnderMouse3C.Erase(0, 1);
        EnbGadget.Destroy(gadget);
    }

    private static (int, int, int, uint) Counts()
        => (EnbHAnimComboEntryPool.FreeCount, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbSignalMap.Interface.Count);
}
