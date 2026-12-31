using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text cut into lines (004F9D90), the field of several lines (gd_text_editor.cpp, 00671790..006732F0) and the button that tells how long it is held
/// (00673EE0..00674160).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTextEditorGadgetTests : IDisposable
{
    private sealed class Area : EnbRenderObjClass
    {
        public Vector3 Extent;
        public bool Hit = true;
        private EnbAABoxClass _box;
        public override int GetClassId() => 5;
        public override EnbRenderObjClass Clone() => new Area();
        public override bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result) => Hit;
        public override ref readonly EnbAABoxClass GetBoundingBox()
        {
            _box = new EnbAABoxClass { Extent = Extent };
            return ref _box;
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

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public readonly List<bool> Repeats = [];
        public override bool Query(int a, int b) => false;
        public override bool SetRepeat(bool on)
        {
            Repeats.Add(on);
            return false;
        }
    }

    /// <summary>A client with a question that has a button everywhere.</summary>
    private sealed class Client : IEnbInterfaceClient
    {
        public bool Asks;
        public bool IsQuestionUnderMouse(float x, float y) => Asks;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => false;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public EnbNext.Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    }

    /// <summary>A slider whose range and value are noted.</summary>
    private sealed class Slider() : EnbSliderGadget(false)
    {
        public readonly List<float> Values = [];
        public override void SetValue(float value, bool always)
        {
            Values.Add(value);
            Value_D4 = value;
        }
    }

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;
    private readonly int _repeatBefore = EnbInputHandlers.KeyRepeatCount;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private static int s_clicks;
    private readonly List<int> _lines = [];
    private readonly Keyboard _keys = new();
    private readonly EnbSimpleSceneClass _scene = new();
    private readonly EnbCameraClass _camera = new();
    private readonly Area _area = new();
    private readonly Slider _slider = new();
    private readonly float _wide, _high;

    public EnbTextEditorGadgetTests()
    {
        s_clicks = 0;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputHandlers.Keyboard = _keys;
        EnbInputHandlers.KeyRepeatCount = 0;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) =>
        {
            // 0x3D: the caret has no window here, whose interface it would stand in.
            if (line != 0x3D) _lines.Add(line);
        };
        EnbRslSoundSystem.LoadAudioResource = static (_, _) =>
        {
            s_clicks++;
            return null;
        };
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbGadget.EventFlags = 0;
        var line = new EnbInterfaceTextElementRenderObj(EnbInterfaceTextTestSetup.Z("Nope"), _area, null);
        line.SetTextWidgetText("AAAA\0"u8, 0);
        line.ClipSize(out _wide, out _high);
        _wide = line.Font!.ScreenCharWidth('A', 640f);
        line.RemoveFromScene();
        line.ReleaseRef();
        _high = MathF.Floor(_high + 1f);
        _area.AddToScene(_scene);
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbInputHandlers.Host = _hostBefore;
        EnbInputHandlers.KeyRepeatCount = _repeatBefore;
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _setup.Dispose();
    }

    private static byte* P(ReadOnlySpan<byte> literal) => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(literal));

    /// <summary>The lines with '|' between them.</summary>
    private static string Cut(EnbTextWrap wrap)
    {
        var lines = new List<string>();
        for (int i = 0; i < wrap.LineCount; i++) lines.Add(Marshal.PtrToStringAnsi((nint)wrap.Line(i))!);
        return string.Join('|', lines);
    }

    [Theory]
    // The spaces stay: the lines together are as long as the text.
    [InlineData("one two three", 8, 0, "one two |three", 0, 0, 8)]
    [InlineData("one two three", 8, 8, "one two |three", 1, 0, 8)]
    [InlineData("one two three", 8, 7, "one two |three", 0, 7, 8)]
    [InlineData("one two three", 7, 13, "one |two |three", 2, 5, 5)]
    [InlineData("abcdefghij", 4, 5, "abcd|efgh|ij", 1, 1, 4)]
    [InlineData("a\nb\r\nc", 9, 6, "a |b  |c", 2, 1, 1)]
    [InlineData("a\n", 9, 2, "a |", 1, 0, 1)]
    [InlineData("a\n\n", 9, 3, "a | |", 2, 0, 1)]
    [InlineData("a\n\nb", 9, 0, "a | |b", 0, 0, 1)]
    [InlineData("a\\nb", 9, 0, "a\\nb", 0, 0, 4)]
    [InlineData("long text without a width", 0, 4, "long text without a width", 0, 4, 25)]
    [InlineData("", 9, 0, "", 0, 0, 0)]
    public void ATextIsCutIntoLines(string text, int width, int cursor, string lines, int line, int column, float widest)
    {
        var wrap = new EnbTextWrap { Backslash24 = false, TrimsLast25 = false, Trims26 = false };
        for (int i = 0; i < 2; i++)
        {
            Assert.True(wrap.Wrap(P(EnbInterfaceTextTestSetup.Z(text)), width, (uint)cursor));
            Assert.Equal((lines, line, column, widest), (Cut(wrap), wrap.CursorLine18, wrap.CursorColumn1C, wrap.Widest14));
        }
        wrap.Destruct();
        Assert.Equal(0, wrap.LineCount);
    }

    [Fact]
    public void TheWrapWithItsOwnFlags()
    {
        var wrap = new EnbTextWrap();
        Assert.True(wrap.Wrap(P("one \\n two  \0"u8), 9f, 0));
        Assert.Equal(("one| two", 1), (Cut(wrap), wrap.Breaks20));
        Assert.True(wrap.Wrap(P("one\n   \0"u8), 9f, 0));
        Assert.Equal("one", Cut(wrap));
        // A line of nothing but spaces in front of another one stays, empty.
        Assert.True(wrap.Wrap(P("  \nb\n   \nc\0"u8), 9f, 0));
        Assert.Equal(("|b||c", 4), (Cut(wrap), wrap.LineCount));
        Assert.True(wrap.Wrap(null, 9f, 0));
        Assert.Equal((0, true), (wrap.LineCount, wrap.Line(0) == null));
        // A character that is wider than all: the text as it is.
        Assert.False(wrap.Wrap(P("abc\0"u8), 0.5f, 0));
        Assert.Equal(("abc", -1f), (Cut(wrap), wrap.Widest14));
        wrap.Font28 = _setup.Font;
        Assert.True(wrap.Wrap(P("AAAAA\0"u8), _setup.Font.ScreenCharWidth('A', 640f) * 2.5f, 0));
        Assert.Equal("AA|AA|A", Cut(wrap));
        wrap.Destruct();
    }

    /// <summary>Four characters wide, as many lines as asked.</summary>
    private EnbTextEditorGadget New(int rows, string? text = null, EnbSliderGadget? slider = null, int max = 100)
    {
        _area.Extent = new Vector3(_wide * 4.9f * 0.5f, _high * (rows + 0.5f) * 0.5f, 0f);
        var editor = new EnbTextEditorGadget(null, _area, P("Nope\0"u8), slider, max, text == null ? null : P(EnbInterfaceTextTestSetup.Z(text)));
        editor.SetView(in new View(_scene, _camera).Layer00);
        editor.AddToLayer();
        return editor;
    }

    private bool Send(EnbTextEditorGadget editor, uint events, float x = 0f, float y = 0f, ushort key = 1, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        return editor.OnEvent(ref e, (x + 320f) / 640f, (240f - y) / 480f, events);
    }

    private bool Key(EnbTextEditorGadget editor, ushort key, ushort flags = 0) => Send(editor, 0x100, 0f, 0f, key, flags);

    private static int Cursor(EnbTextEditorGadget editor) => (int)(editor.Editor64->Cursor18 - editor.Editor64->Text00);

    private static string Shown(EnbTextEditorGadget editor)
    {
        var lines = new List<string>();
        foreach (var line in editor.Lines78.AsSpan()) lines.Add(Encoding.ASCII.GetString(line.String2F0.Text));
        return string.Join('|', lines);
    }

    [Fact]
    public void AsManyLinesAsItsBoxHolds()
    {
        int refs = _area.RefCount;
        var editor = New(3, "AAAAAA");
        Assert.Equal((0x105u, -1001, 0u, 0x1000u), (editor.EventMask10, editor.Sort0C, (uint)editor.Flags5C & 8, editor.Flags2C & 0x1000));
        Assert.Equal((3, _high, (int)(_wide * 4.9f)), (editor.Lines78.Count, editor.LineHeight_AC, editor.Width_A0));
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal((0f, 1), (editor.Lines78[i].Position47C.X, editor.Lines78[i].RefCount - (editor.Lines78[i].PeekScene() is null ? 0 : 1)));
            Assert.Equal(-i * _high, editor.Lines78[i].Position47C.Y, 2);
        }
        Assert.Equal("AAAA|AA| ", Shown(editor));
        Assert.Equal((2, 1, 2), (editor.Count94, editor.CursorLine98, editor.CursorColumn9C));
        // The caret is in no scene while it is not active, and the object is the window's.
        Assert.Null(editor.Caret8C!.PeekScene());
        var old = editor.Lines78[1];
        var caret = editor.Caret8C;
        editor.SetObject(null);
        Assert.Equal((0, true, null), (editor.Lines78.Count, old.Freed, editor.Object30));
        editor.PageUp();
        editor.PageDown();
        editor.SetObject(_area);
        Assert.Equal(3, editor.Lines78.Count);
        EnbGadget.Destroy(editor);
        Assert.Equal((true, refs), (caret.Freed, _area.RefCount));
        editor = New(0, "A");
        Assert.Single(editor.Lines78.AsSpan().ToArray());
        EnbGadget.Destroy(editor);
        Assert.Empty(_lines);
    }

    [Fact]
    public void APressMakesItActiveAndTheTextItWasMadeWithGoes()
    {
        var editor = New(2, "AAA", _slider);
        Assert.False(Send(editor, 0x100, key: 'A'));
        Assert.False(Send(editor, 4));
        Assert.True(Send(editor, 1));
        Assert.Equal((editor, true, false, 1), (EnbGadget.StickyLeft, editor.IsActive, editor.Untouched60, s_clicks));
        Assert.Equal([true], _keys.Repeats);
        Assert.Equal((0, " | "), (editor.Editor64->Length0C, Shown(editor)));
        Assert.Equal(1, editor.Lines78[0].Field44C);
        Assert.True(Key(editor, 'A'));
        Assert.True(Key(editor, 'A', 0x1000));
        Assert.Equal(("a| ", 2), (Shown(editor), s_clicks));
        Assert.Same(_scene, editor.Caret8C!.PeekScene());
        // The slider was held: the first event after it is dropped.
        EnbGadget.StickyRight = _slider;
        Assert.False(editor.HitTest(0.5f, 0.5f));
        EnbGadget.StickyRight = null;
        Assert.True(editor.HitTest(0.5f, 0.5f));
        Assert.True(Key(editor, 'B'));
        Assert.Equal("a| ", Shown(editor));
        Assert.True(Key(editor, 'B'));
        Assert.Equal("ab| ", Shown(editor));
        // A press on it stays, a release beside it ends it.
        Assert.True(Send(editor, 1));
        Assert.True(editor.IsActive);
        Assert.True(Send(editor, 4));
        Assert.True(editor.IsActive);
        _area.Hit = false;
        Assert.True(Send(editor, 4));
        Assert.Equal((false, null, 0), (editor.IsActive, editor.Caret8C.PeekScene(), editor.Lines78[0].Field44C));
        Assert.Equal([true, false], _keys.Repeats);
        _area.Hit = true;
        // Again: the text stays now. Escape ends it.
        Send(editor, 1);
        Assert.Equal("ab| ", Shown(editor));
        Assert.True(Key(editor, 0x1B));
        Assert.False(editor.IsActive);
        editor.Deactivate();
        Assert.Equal(4, _keys.Repeats.Count);
        // A question in front of it: only a press beside its buttons stays.
        var client = new Client();
        editor.Client_B8 = client;
        Send(editor, 1);
        Send(editor, 1);
        Assert.True(editor.IsActive);
        client.Asks = true;
        Send(editor, 1);
        Assert.False(editor.IsActive);
        // Something else holds the button: a press does not take it, TakeOver does.
        EnbGadget.StickyLeft = _slider;
        editor.Activate();
        Assert.False(editor.IsActive);
        Assert.True(editor.TakeOver());
        Assert.False(editor.TakeOver());
        Assert.True(editor.IsActive);
        editor.Deactivate();
        // Made active without a press on it, it holds the left button.
        foreach (uint flags in new[] { 0u, 0x10u })
        {
            EnbGadget.EventFlags = flags;
            editor.Activate();
            Assert.Equal((true, null, 1u), (editor.IsActive, EnbGadget.StickyRight, EnbGadget.EventFlags));
            editor.Deactivate();
        }
        EnbGadget.EventFlags = 4;
        editor.Activate();
        Assert.Equal((true, 4u), (editor.IsActive, EnbGadget.EventFlags));
        editor.Deactivate();
        EnbGadget.Destroy(editor);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheKeysMoveTheCursor()
    {
        var editor = New(2, "AAAAAAAAAA", _slider);
        editor.Untouched60 = false;
        // AAAA|AAAA|AA, the cursor at the end: the last two are shown.
        Assert.Equal((3, 1, 2, 2), (editor.Count94, editor.First90, editor.CursorLine98, editor.CursorColumn9C));
        Assert.Equal((3f, 2f, 1f), (_slider.Count_C0, _slider.Seen_C8, _slider.Values[^1]));
        EnbGadget.EventFlags = 1;
        editor.TakeOver();
        Key(editor, 0x26);
        Assert.Equal((6, 1, 2, 1), (Cursor(editor), editor.CursorLine98, editor.CursorColumn9C, editor.First90));
        Key(editor, 0x26);
        Assert.Equal((2, 0, 2, 0), (Cursor(editor), editor.CursorLine98, editor.CursorColumn9C, editor.First90));
        Key(editor, 0x26);
        Assert.Equal(2, Cursor(editor));
        Key(editor, 0x28);
        Assert.Equal(6, Cursor(editor));
        // End: before the last character, and from there the end of the text.
        Key(editor, 0x23);
        Assert.Equal((7, 3), (Cursor(editor), editor.CursorColumn9C));
        // From a longer line to the end of a shorter one.
        Key(editor, 0x28);
        Assert.Equal((10, 2, 2), (Cursor(editor), editor.CursorLine98, editor.CursorColumn9C));
        Key(editor, 0x28);
        Assert.Equal(10, Cursor(editor));
        Key(editor, 0x24);
        Assert.Equal((8, 0), (Cursor(editor), editor.CursorColumn9C));
        Key(editor, 0x23);
        Key(editor, 0x23);
        Assert.Equal((10, 2), (Cursor(editor), editor.CursorColumn9C));
        // A page is the lines that are shown; without showing them each step goes by the same line.
        Key(editor, 0x21);
        Assert.Equal((2, 0), (Cursor(editor), editor.First90));
        Key(editor, 0x22);
        Assert.Equal(10, Cursor(editor));
        Key(editor, 0x24);
        Key(editor, 0x24);
        Assert.Equal((0, 0), (Cursor(editor), editor.CursorLine98));
        Assert.False(editor.Home());
        // To a longer line above: a line that is shorter than the column gives its end.
        fixed (byte* text = "A\nAAA\0"u8)
        {
            EnbHeapString other = default;
            other.Construct();
            other.Assign(text);
            editor.SetText(in other);
            Assert.Equal((5, 0f), (Cursor(editor), _slider.Values[^1]));
            editor.Up(true);
            Assert.Equal(1, Cursor(editor));
            editor.InsertText(in other);
            editor.GetText(out var all);
            Assert.Equal("AA\nAAA\nAAA", all.ToString());
            all.Destruct();
            other.Destruct();
        }
        // Down from a longer line: behind the shorter one, whose break counts, which is the start of the next.
        fixed (byte* text = "AAA\nA\nAAA\0"u8)
        {
            EnbHeapString other = default;
            other.Construct();
            other.Assign(text);
            editor.SetText(in other);
            editor.Editor64->SetCursor(3);
            editor.Refresh(true);
            Assert.True(editor.Down(true));
            Assert.Equal(6, Cursor(editor));
            editor.Editor64->SetCursor(0);
            Assert.Equal((2, 0), (editor.CursorLine98, editor.CursorColumn9C));
            other.Assign(P("AA\nAAA\nAAA\0"u8));
            editor.SetText(in other);
            editor.Editor64->SetCursor(6);
            editor.Refresh(true);
            other.Destruct();
        }
        // The slider is followed; the cursor out of sight has no caret.
        editor.End();
        Assert.Equal((1, 2), (editor.First90, editor.CursorLine98));
        _slider.Value_D4 = 0.9f;
        editor.FollowSlider();
        Assert.Equal((0, "AA |AAA "), (editor.First90, Shown(editor)));
        Assert.Null(editor.Caret8C!.PeekScene());
        editor.Deactivate();
        editor.LayoutSlider();
        Assert.Equal([0x2DD], _lines);
        EnbGadget.Destroy(editor);
        _lines.Clear();

        editor = New(2, "AAAAAAAAAA");
        editor.FollowSlider();
        EnbHeapString none = default;
        none.Construct();
        editor.SetText(in none);
        none.Destruct();
        Assert.Equal([0x169, 0], _lines);
        Assert.Equal((0, 0), (editor.First90, editor.Count94));
        Assert.False(editor.End());
        EnbGadget.Destroy(editor);
    }

    [Fact]
    public void TheMousePutsTheCursorIntoTheText()
    {
        var editor = New(3, "AAAAAAAAAA");
        // Between the characters of the second line.
        editor.SetCursorByMouse(At(2.5f), Down(1));
        var (line, column) = (editor.CursorLine98, editor.CursorColumn9C);
        Assert.Equal((1, 4 + column), (line, Cursor(editor)));
        Assert.InRange(column, 1, 3);
        // At the left of the first, at the right of it: not past its last character.
        editor.SetCursorByMouse(At(-3f), Down(0));
        Assert.Equal((0, 1, 1), (editor.CursorLine98, editor.CursorColumn9C, Cursor(editor)));
        editor.SetCursorByMouse(At(50f), Down(0));
        Assert.Equal((0, 3, 3), (editor.CursorLine98, editor.CursorColumn9C, Cursor(editor)));
        // Below the text: its last line.
        editor.SetCursorByMouse(At(50f), Down(9));
        Assert.Equal((2, 1, 9), (editor.CursorLine98, editor.CursorColumn9C, Cursor(editor)));
        // With other lines in sight.
        editor.First90 = 1;
        editor.SetCursorByMouse(At(50f), Down(0));
        Assert.Equal((1, 7), (editor.CursorLine98, Cursor(editor)));
        EnbGadget.Destroy(editor);
        editor = New(3);
        editor.SetCursorByMouse(At(1f), Down(2));
        Assert.Equal((0, 0, 0), (editor.CursorLine98, editor.CursorColumn9C, Cursor(editor)));
        EnbGadget.Destroy(editor);
        Assert.Empty(_lines);

        float At(float characters) => (characters * _wide + 320f) / 640f;
        float Down(int row) => (240f + (row + 0.5f) * _high) / 480f;
    }

    [Fact]
    public void AHundredOfThemLeaveNoBlock()
    {
        Round();
        long blocks = EnbMaterialBlocks.LiveOfThread;
        int area = _area.RefCount, scene = _scene.RefCount;
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal((blocks, area, scene), (EnbMaterialBlocks.LiveOfThread, _area.RefCount, _scene.RefCount));

        void Round()
        {
            var editor = New(3, "AAAAAA", _slider);
            Send(editor, 1);
            Key(editor, 'A');
            editor.Deactivate();
            editor.RemoveFromLayer();
            EnbGadget.Destroy(editor);
        }
    }

    [Fact]
    public void AStepAllocatesNothing()
    {
        var editor = New(3, "AAAAAA", _slider);
        editor.TakeOver();
        Step();
        Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(300, Step);
        editor.Deactivate();
        EnbGadget.Destroy(editor);

        void Step()
        {
            editor.HitTest(0.5f, 0.5f);
            Key(editor, 0x26);
            Key(editor, 0x28);
            Key(editor, 0x24);
            Key(editor, 0x23);
            _slider.Values.Clear();
        }
    }

    [Fact]
    public void AButtonTellsHowLongItIsHeld()
    {
        var part = new Area();
        var layer = new EnbRenderLayer();
        var gadget = new EnbHeldButtonGadget(part, null, in layer, 1, 0);
        Assert.Equal(3u, gadget.Looks60);
        Time(500);
        Assert.True(Press(1));
        Assert.True(Press(2));
        Assert.Equal(0f, gadget.Held84);
        Assert.True(Press(4));
        Assert.Equal((true, false, true, 0f), (gadget.Pressed64, gadget.Held65, gadget.Released66, gadget.Held84));
        gadget.Forget();
        gadget.CountTime(true);
        Press(1);
        Press(2);
        Press(2);
        Assert.Equal((1f, false), (gadget.Held84, gadget.Pressed64));
        Assert.False(gadget.TakeHeld(1f));
        Assert.True(gadget.TakeHeld(0.75f));
        Assert.Equal(0f, gadget.Held84);
        Press(2);
        Assert.False(Press(0x1000));
        Assert.Equal(0f, gadget.Held84);
        Press(2);
        Press(4);
        Assert.Equal((0f, true), (gadget.Held84, gadget.Released66));
        gadget.Forget();
        gadget.NotePressOnly(true);
        Press(1);
        Press(2);
        Press(4);
        Assert.Equal((true, false, 0f, false), (gadget.Pressed64, gadget.Released66, gadget.Held84, gadget.TakeHeld(-1f)));
        gadget.NotePressOnly(false);
        Assert.Equal(0, gadget.Mode80);
        gadget.SetEnabled(false);
        Assert.False(Press(1));
        EnbGadget.Destroy(gadget);
        Assert.Equal(1, part.RefCount);

        bool Press(uint events)
        {
            var e = new EnbInputEvent { Key = 1 };
            return gadget.OnEvent(ref e, 0f, 0f, events);
        }
        void Time(uint milliseconds)
        {
            _setup.Dx8.PreviousTextureClock = 1000;
            _setup.Dx8.TextureClock = 1000 + milliseconds;
        }
    }
}
