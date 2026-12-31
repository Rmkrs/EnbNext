using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The text gadget of textgadg.cpp (006AA810..006AB190), its caret (fontsys_cursor.cpp, 00685680..00685DD0) and the local interface
/// sort of a window (006E0E80).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTextGadgetTests : IDisposable
{
    private sealed class Window : IEnbInputHost
    {
        public uint Ticks = 10000;
        public bool IsForeground() => true;
        public int GetMessageTime() => 0;
        public uint GetMessagePos() => 0;
        public uint GetTickCount() => Ticks;
        public uint GetCaretBlinkTime() => 500;
        public void GetCursorPos(out int x, out int y) => (x, y) = (0, 0);
        public void SetCursorPos(int x, int y) { }
        public void ScreenToClient(ref int x, ref int y) { }
        public void ClientToScreen(ref int x, ref int y) { }
        public void GetClientRect(out int l, out int t, out int r, out int b) => (l, t, r, b) = (0, 0, 1, 1);
        public short GetKeyState(int key) => 0;
        public short GetAsyncKeyState(int key) => 0;
        public int GetSwapButton() => 0;
        public int ToAscii(byte key, ReadOnlySpan<byte> state, out byte character)
        {
            character = key;
            return 1;
        }
        public int ShowCursor(bool show) => 0;
        public void SetCapture() { }
        public void ReleaseCapture() { }
        public void PostQuitMessage() { }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public override bool Query(int key, int withModifiers) => false;
        public override bool SetRepeat(bool on) => true;
    }

    /// <summary>A model that is its own part, with a box.</summary>
    private sealed class Model(Vector3 center, Vector3 extent) : EnbRenderObjClass
    {
        public readonly List<string> Asked = [];
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            Asked.Add(name.ToString());
            AddRef();
            return this;
        }
        public override void GetObjectBox(ref EnbAABoxClass box) => (box.Center, box.Extent) = (center, extent);
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere.Radius = 1f;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>The scene the caret goes into: notes whose layer is open then.</summary>
    private sealed class CaretScene(EnbUiLayeredSortList list) : EnbSimpleSceneClass
    {
        public readonly List<object?> Layers = [];
        public override void AddRenderObject(EnbRenderObjClass obj)
        {
            Layers.Add(list.Current?.Interface);
            base.AddRenderObject(obj);
        }
    }

    /// <summary>A window with its interface and its view in one.</summary>
    private sealed class Screen : IEnbLocalInterfaceOwner, IEnbLocalInterface, IEnbGadgetView
    {
        public readonly EnbClientUiList List = new();
        public readonly CaretScene Scene;
        private readonly EnbClientUiView _view;
        public bool HasInterface = true;
        public Screen()
        {
            Scene = new CaretScene(List.List);
            Layer.Scene1C = Scene;
            _view = new EnbClientUiView(List);
            List.List.PushInterface(this);
            List.List.SetCurrentInterface(null);
        }
        public IEnbLocalInterface? Local78 => HasInterface ? this : null;
        public IEnbGadgetView? View48 => this;
        public int Layer74 { get; set; }
        /// <summary>The layer a window gives its gadgets.</summary>
        public EnbRenderLayer Layer = new();
        public Vector2 Size40 => default;
        public IEnbSceneClass? GetScene() => _view;
    }

    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;
    private readonly int _repeatBefore = EnbInputHandlers.KeyRepeatCount;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly Window _window = new();
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Screen _screen = new();

    public EnbTextGadgetTests()
    {
        EnbInputHandlers.Host = _window;
        EnbInputHandlers.Keyboard = new Keyboard();
        EnbInputHandlers.KeyRepeatCount = 0;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbInputGadget.ActiveUI = null;
        // Every character 6 wide on a screen of 640 x 480, the line 10 high.
        var font = _setup.Font;
        font.PixelWidth.AsSpan().Fill(6);
        font.Spacing = font.BaseSpacing = 0;
        font.PixelHeight = 10;
        font.Scale = 1f;
        (font.DisplayWidth, font.DisplayHeight) = (640f, 480f);
    }

    public void Dispose()
    {
        EnbInputGadget.ActiveUI = null;
        _setup.Dispose();
        EnbInputHandlers.Host = _hostBefore;
        EnbInputHandlers.KeyRepeatCount = _repeatBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    private static Model Box(float width = 200f) => new(new Vector3(10f, 20f, 0f), new Vector3(width, 8f, 1f));

    private EnbTextGadget New(Model model, uint flags = 0, int max = 30) => new(_screen, max, "Nope\0"u8, model, flags, null);

    private static void Set(EnbTextGadget gadget, string text)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) gadget.SetText(p, false);
        gadget.Typed3B = true;
    }

    private static string Shown(EnbTextGadget gadget)
    {
        var bytes = gadget.Text44!.String2F0.Bytes;
        return Encoding.Latin1.GetString(bytes[..bytes.IndexOf((byte)0)]);
    }

    private static Vector3[] Corners(EnbTextGadget gadget) => gadget.Caret4C!.Model!.Positions!.AsSpan(0, 4).ToArray();

    private static Vector3[] Quad(float x, float y, float w, float h) => [new(x, y, 0f), new(w + x, y, 0f), new(x, y - h, 0f), new(w + x, y - h, 0f)];

    [Fact]
    public void TheTextHangsOnTheOutermostHolderUnlessTheFlagKeepsTheModel()
    {
        Model outer = Box(), inner = new(new Vector3(1f, 2f, 0f), new Vector3(3f, 4f, 0f));
        inner.SetContainer(outer);
        var a = New(inner);
        Assert.Same(outer, a.Text44!.Owner);
        Assert.Equal((new Vector3(10f, 20f, 0f), new Vector3(200f, 8f, 1f)), (a.Box60.Center, a.Box60.Extent));
        Assert.Equal((0f, 2, 1), (a.Left78, inner.RefCount, outer.RefCount));
        var b = New(inner, EnbTextGadget.KeepsItsModel | EnbTextGadget.FromTheLeft);
        Assert.Same(inner, b.Text44!.Owner);
        // The text stands at 0, the left side at 1 - 3.
        Assert.Equal((new Vector3(3f, 4f, 0f), 2f), (b.Box60.Extent, b.Left78));
        Assert.Same(_screen, b.Caret4C!.FieldF8);
        EnbInterfaceTextElementRenderObj text = a.Text44;
        var caret = a.Caret4C!;
        EnbGadget.Destroy(a);
        EnbGadget.Destroy(b);
        Assert.Equal((1, true, true), (inner.RefCount, text.Freed, caret.Freed));
        Assert.Empty(_lines);
        _ = new EnbTextGadget(_screen, 4, "\0"u8, Box(), 0, null);
        Assert.Equal([0x15C], _lines);
    }

    [Fact]
    public void AChangeShowsTheTextAndPutsTheCaretBehindIt()
    {
        var gadget = New(Box());
        gadget.SetView(in _screen.Layer);
        Assert.Equal(2, _screen.Scene.RefCount);
        Set(gadget, "ABC");
        gadget.SetActive(true);
        gadget.Update();
        Assert.Equal(("ABC", false, 1), (Shown(gadget), gadget.Changed38, gadget.Text44!.Field44C));
        gadget.Text44.GetTextPlace(out var place);
        // Three characters of 6 before it; the character it stands on ('n') 6 + 1 wide; inserting: a line of 2 under 10 of height.
        float up = gadget.Text44.Style.Dword2C == 0 ? 5f : 0f;
        Assert.Equal(Quad(place.X + 18f, place.Y + up - 8f, 7f, 2f), Corners(gadget));
        Assert.Same(_screen.Scene, gadget.Caret4C!.PeekScene());
        // It went in while its window's layer was open, which is closed again.
        Assert.Same(_screen, Assert.Single(_screen.Scene.Layers));
        Assert.Null(_screen.List.List.Current);
        Assert.Equal(1, gadget.Caret4C.GetStaticSortLevel());

        gadget.Text44.Style.Dword2C = up == 0f ? 0 : 1;
        up = 5f - up;
        gadget.Text44.SetStaticSortLevel(9);
        gadget.Text30->SetCursor(1);
        gadget.Text30->Insert1C = false;
        gadget.AsStars5C = true;
        gadget.Changed38 = true;
        gadget.Update();
        Assert.Equal("***", Shown(gadget));
        gadget.Text44.GetTextPlace(out place);
        Assert.Equal(Quad(place.X + 6f, place.Y + up, 7f, 9f), Corners(gadget));
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        gadget.Caret4C.Place(gadget.Text44, 1, false, false);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.Equal(8, gadget.Caret4C.GetStaticSortLevel());

        gadget.SetActive(false);
        Assert.Null(gadget.Caret4C.PeekScene());
        gadget.Update();
        Assert.Equal(0, gadget.Text44.Field44C);
        Assert.Null(gadget.Caret4C.PeekScene());
        gadget.SetView(in _screen.Layer);
        Assert.Equal(2, _screen.Scene.RefCount);
        EnbGadget.Destroy(gadget);
        Assert.Equal(1, _screen.Scene.RefCount);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ACentredTextStartsHalfItsWidthToTheLeft()
    {
        var gadget = New(Box(), EnbTextGadget.Centred);
        gadget.SetView(in _screen.Layer);
        Set(gadget, "ABC");
        gadget.SetActive(true);
        gadget.Update();
        gadget.Text44!.GetTextPlace(out var place);
        Assert.Equal(place.X - 9f + 18f, Corners(gadget)[0].X);
        gadget.Caret4C!.Place(null, 0, true, false);
        Assert.Equal([0x4E], _lines);
        gadget.Caret4C.SetCaretScene(null);
        Assert.Null(gadget.Caret4C.PeekScene());
        gadget.Caret4C.Place(null, 0, true, false);
        Assert.Single(_lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void ThePlaceIsTheTranslationOrTheOneOfItsOwn()
    {
        var line = _setup.Element("A");
        line.SetPosition(new Vector3(1f, 2f, 3f));
        line.Position47C = new Vector3(10f, 20f, 30f);
        (line.Field488, line.Field48C, line.Field490) = (100f, 200f, 300f);
        (line.Field464, line.Field468, line.Field46C) = (5f, 6f, 7f);
        line.GetTextPlace(out var place);
        Assert.Equal(new Vector3(111f, 222f, 333f), place);
        line.Byte302 = 1;
        line.GetTextPlace(out place);
        Assert.Equal(new Vector3(115f, 226f, 337f), place);
        (line.Byte4C5, line.Field44C, line.Fields254[1]) = (1, 0, 0);
        line.SetActiveColour(false);
        Assert.Equal((1, 1), (line.Byte4C5, line.Fields254[1]));
        line.Fields254[1] = 3;
        line.SetActiveColour(true);
        Assert.Equal((0, 3, 1), (line.Byte4C5, line.Fields254[1], line.Field44C));
    }

    [Fact]
    public void TheCaretBlinksInWindowsTime()
    {
        var gadget = New(Box(), EnbTextGadget.Blinks);
        gadget.SetView(in _screen.Layer);
        gadget.SetActive(true);
        gadget.Update();
        // The first time after a change it is shown.
        Assert.Equal((false, 10000u, 0), (gadget.Caret4C!.IsHidden(), gadget.BlinkTime54, gadget.Text44!.Field44C));
        _window.Ticks += 500;
        gadget.Update();
        Assert.Equal((false, 10000u), (gadget.Caret4C.IsHidden(), gadget.BlinkTime54));
        _window.Ticks++;
        gadget.Update();
        Assert.Equal((true, 10501u), (gadget.Caret4C.IsHidden(), gadget.BlinkTime54));
        _window.Ticks += 501;
        gadget.Update();
        Assert.False(gadget.Caret4C.IsHidden());
        gadget.Changed38 = true;
        gadget.Update();
        Assert.Equal((false, 11002u), (gadget.Caret4C.IsHidden(), gadget.BlinkTime54));
        EnbGadget.Destroy(gadget);
    }

    [Theory]
    [InlineData("ABCDEFGH", 48f, 8, "ABCDEFGH", 8)]
    [InlineData("ABCDEFGH", 48f, 2, "ABCDEFGH", 2)]
    [InlineData("ABCDEFGH", 30f, 8, "DEFGH", 5)]
    [InlineData("ABCDEFGH", 30f, 2, "ABCDE", 2)]
    [InlineData("ABCDEFGH", 30f, 6, "CDEFG", 4)]
    [InlineData("ABCDEFGH", 30f, 0, "ABCDE", 0)]
    [InlineData("AB", 0f, 2, "", 0)]
    public void ATextIsCutBehindTheCursorFirst(string text, float width, int cursor, string expected, int expectedCursor)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0"))
        {
            byte* shown = EnbTextGadget.Cut(p, width, _setup.Font, &cursor);
            Assert.Equal((expected, expectedCursor), (Encoding.Latin1.GetString(shown, EnbStringEditor.StrLen(shown)), cursor));
        }
        Assert.Equal(width > 0f ? [] : [0x21D], _lines);
    }

    [Fact]
    public void TheModelsWidthCutsTheText()
    {
        // 2 * 20 * 0.75 = 30: five characters.
        var gadget = New(Box(20f));
        gadget.Width58 = 0.75f;
        Set(gadget, "ABCDEFGH");
        gadget.Update();
        Assert.Equal("DEFGH", Shown(gadget));
        gadget.Text30->SetCursor(1);
        gadget.Changed38 = true;
        gadget.Update();
        Assert.Equal("ABCDE", Shown(gadget));
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void AScrollingTextLosesItsFrontWhileActiveAndIsClampedToTheBox()
    {
        var gadget = New(Box(20f), EnbTextGadget.Scrolls);
        // The model's own width does not cut here.
        gadget.Width58 = 10f;
        gadget.Left78 = 8f;
        Set(gadget, "ABCDEFGH");
        gadget.Update();
        Assert.Equal("ABCDEFGH", Shown(gadget));
        var line = gadget.Text44!;
        line.ValidateTransform();
        int y = (int)line.Transform.M24;
        Assert.Equal((10 - 20 + 8, y + 8, 20 + 10 - 8, y - 8), (line.Field430, line.Field438, line.Field434, line.Field43C));
        gadget.SetActive(true);
        gadget.Update();
        // 40 - 16 = 24 of the 640: at 800 wide 30, and a character is 7.5 there.
        Assert.Equal("EFGH", Shown(gadget));
        EnbGadget.Destroy(gadget);
    }

    [Theory]
    [InlineData(17f)]
    [InlineData(18f)]
    public void ARoomForOneCharacterOrNoneCutsNothing(float left)
    {
        // 40 less twice the distance of the 640: 7.5 at 800, one character, or 5. Nothing stands behind the last one, so nothing is moved.
        var gadget = New(Box(20f), EnbTextGadget.Scrolls);
        gadget.Width58 = 10f;
        gadget.Left78 = left;
        Set(gadget, "ABCDEFGH");
        gadget.SetActive(true);
        gadget.Update();
        Assert.Equal("ABCDEFGH", Shown(gadget));
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void ATextOfMoreThan255CharactersIsShownCut()
    {
        var gadget = New(Box(5000f), 0, 300);
        Set(gadget, new string('A', 290));
        gadget.Update();
        Assert.Equal((new string('A', 255), 290), (Shown(gadget), gadget.GetLength()));
        Assert.Equal([0x195], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void AnActiveGadgetTakesItsCaretOutOfTheSceneWhenItGoes()
    {
        var gadget = New(Box());
        gadget.SetView(in _screen.Layer);
        gadget.SetActive(true);
        gadget.Update();
        var caret = gadget.Caret4C!;
        Assert.Same(_screen.Scene, caret.PeekScene());
        caret.AddRef();
        EnbGadget.Destroy(gadget);
        Assert.Null(caret.PeekScene());
        caret.ReleaseRef();
    }

    [Fact]
    public void ACaretIsAtLeastTwoWide()
    {
        _setup.Font.PixelWidth.AsSpan().Clear();
        var gadget = New(Box());
        gadget.SetView(in _screen.Layer);
        gadget.SetActive(true);
        gadget.Update();
        var corners = Corners(gadget);
        Assert.Equal(2f, corners[1].X - corners[0].X);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void AnElementWithoutAFontAndALongTextAreReported()
    {
        var gadget = New(Box(), 0, 0xFF);
        Set(gadget, "A");
        gadget.Update();
        Assert.Equal([0x195], _lines);
        gadget.Text44!.Font = null;
        gadget.SetActive(true);
        gadget.Update();
        Assert.Equal([0x195, 0x18D], _lines);
        Assert.Equal(0, gadget.Text44.Field44C);
        gadget.Text44.GetBoundingBox();
        gadget.GetBox(out var box);
        Assert.Equal(gadget.Text44.GetBoundingBox().Extent, box.Extent);
    }

    [Fact]
    public void AWindowsSortTakesTheLayerItsInterfaceNames()
    {
        var list = _screen.List.List;
        var seen = new List<object?>();
        list.PushInterface("before");
        list.SetCurrentInterface("before");
        foreach (int layer in new[] { 0, 1, 2, 3 })
        {
            _screen.Layer74 = layer;
            var sort = new EnbLocalInterfaceSort(_screen);
            seen.Add(list.Current == list.BaseLayer ? "base" : list.Current == list.BottomLayer ? "bottom" : list.Current?.Interface);
            sort.Close();
            Assert.Equal("before", list.Current?.Interface);
        }
        Assert.Equal([_screen, "base", "bottom", _screen], seen);
        Assert.Equal([0x48], _lines);
        new EnbLocalInterfaceSort((IEnbLocalInterfaceOwner?)null).Close();
        _screen.HasInterface = false;
        new EnbLocalInterfaceSort(_screen).Close();
        Assert.Equal([0x48, 0x3D, 0x3F], _lines);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(EnbTextGadget.Blinks)]
    public void AStepWithoutAChangeAllocatesNothing(uint flags)
    {
        var gadget = New(Box(), flags);
        gadget.SetView(in _screen.Layer);
        Set(gadget, "ABC");
        gadget.SetActive(true);
        Step();
        EnbAllocations.None(1000, () => Step());
        EnbGadget.Destroy(gadget);

        void Step()
        {
            _window.Ticks += 100;
            gadget.Update();
        }
    }
}
