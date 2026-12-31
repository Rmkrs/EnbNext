using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Stredit.cpp (0084AA10..0084B2F0) and the input gadget of textgadg.cpp (006AA000..006AA720).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInputGadgetTests : IDisposable
{
    /// <summary>A window whose ToAscii gives the key itself with shift, and its small letter without; 0xBD and 0xBE are - and .</summary>
    internal sealed class Window : IEnbInputHost
    {
        /// <summary>Not 0: what every key gives.</summary>
        public byte Always;
        public bool IsForeground() => true;
        public int GetMessageTime() => 0;
        public uint GetMessagePos() => 0;
        public uint GetTickCount() => 0;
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
            if (Always != 0) key = Always;
            if (key is 0xBD or 0xBE) key -= 0x90;
            character = state[0x10] == 0 && key is >= (byte)'A' and <= (byte)'Z' ? (byte)(key | 0x20) : key;
            return 1;
        }
        public int ShowCursor(bool show) => 0;
        public void SetCapture() { }
        public void ReleaseCapture() { }
        public void PostQuitMessage() { }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public readonly List<bool> Repeats = [];
        public override void Destroy() { }
        public override bool Query(int key, int withModifiers) => false;
        public override bool SetRepeat(bool on)
        {
            Repeats.Add(on);
            return true;
        }
    }

    private const ushort Shift = 0x100, Control = 0x200, Alt = 0x400, Release = 0x1000;

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;
    private readonly EnbKeyboardHandler? _keyboardBefore = EnbInputHandlers.Keyboard;
    private readonly int _repeatBefore = EnbInputHandlers.KeyRepeatCount;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly Keyboard _keyboard = new();
    private readonly List<nint> _editors = [];

    public EnbInputGadgetTests()
    {
        EnbInputHandlers.Host = new Window();
        EnbInputHandlers.Keyboard = _keyboard;
        EnbInputHandlers.KeyRepeatCount = 0;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        foreach (nint p in _editors)
        {
            ((EnbStringEditor*)p)->Destruct();
            EnbRetailHeap.FreeMemory((void*)p);
        }
        EnbInputHandlers.Host = _hostBefore;
        EnbInputHandlers.Keyboard = _keyboardBefore;
        EnbInputHandlers.KeyRepeatCount = _repeatBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        EnbInputGadget.ActiveUI = null;
    }

    /// <summary>The address of a literal, which stays where it is.</summary>
    private static byte* P(ReadOnlySpan<byte> literal) => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(literal));

    private EnbStringEditor* New(int max, ReadOnlySpan<byte> text = default, uint flags = 0, byte* characters = null)
    {
        var editor = EnbStringEditor.Construct(EnbRetailHeap.AllocateMemory<EnbStringEditor>(), max, text.IsEmpty ? null : P(text), flags, characters);
        _editors.Add((nint)editor);
        return editor;
    }

    private static bool Key(EnbStringEditor* editor, int key, ushort flags = 0) => editor->Key(new EnbInputEvent { Key = (ushort)key, Flags = flags });

    /// <summary>The text with '|' at the cursor; its length is the counted one.</summary>
    private static string Show(EnbStringEditor* editor)
    {
        string text = Encoding.Latin1.GetString(editor->Text00, EnbStringEditor.StrLen(editor->Text00));
        Assert.Equal(text.Length, editor->Length0C);
        return text.Insert((int)(editor->Cursor18 - editor->Text00), "|");
    }

    [Fact]
    public void ANewTextIsCutAndTheCursorStandsBehindIt()
    {
        Assert.Equal("abc|", Show(New(3, "abcdef"u8)));
        Assert.Equal("ab|", Show(New(8, "ab"u8)));
        var editor = New(4);
        Assert.Equal("|", Show(editor));
        Assert.Equal((byte)'~', editor->Text00[5]);
        Assert.True(editor->Insert1C);
    }

    [Fact]
    public void KeysTypeMoveAndTakeOut()
    {
        var editor = New(6, "abcd"u8);
        Assert.True(Key(editor, 0x25) && Key(editor, 0x25));
        Assert.True(Key(editor, 'X') && Key(editor, 'Y', Shift));
        Assert.Equal("abxY|cd", Show(editor));
        // Full: nothing typed, yet true.
        Assert.True(Key(editor, 'Z'));
        Assert.Equal("abxY|cd", Show(editor));
        Assert.True(Key(editor, 8));
        Assert.Equal("abx|cd", Show(editor));
        Assert.True(Key(editor, 0x2E));
        Assert.Equal("abx|d", Show(editor));
        Assert.True(Key(editor, 0x27) && Key(editor, 0x27));
        Assert.Equal("abxd|", Show(editor));
        Assert.True(Key(editor, 0x2E));
        Assert.Equal("abx|", Show(editor));
        Assert.True(Key(editor, 0x24) && Key(editor, 8) && Key(editor, 0x25));
        Assert.Equal("|abx", Show(editor));
        Assert.True(Key(editor, 0x23));
        Assert.Equal("abx|", Show(editor));
        Assert.False(Key(editor, 'X', Release) || Key(editor, 9) || Key(editor, 0x1B) || Key(editor, 0x26) || Key(editor, 0x70));
        Assert.False(Key(editor, 'X', Control) || Key(editor, 0xD));
        Assert.Equal("abx|", Show(editor));
        Assert.True(Key(editor, 'X', Control | Shift));
        Assert.Equal("abxX|", Show(editor));
        Assert.Empty(_lines);
    }

    [Fact]
    public void WithControlTheCursorGoesToTheNextWhiteSpace()
    {
        var editor = New(20, "ab cd"u8);
        Key(editor, 0x25, Control);
        Assert.Equal("ab| cd", Show(editor));
        Key(editor, 0x25, Control);
        Assert.Equal("|ab cd", Show(editor));
        Key(editor, 0x27, Control);
        Assert.Equal("ab| cd", Show(editor));
        Key(editor, 0x27, Control);
        Assert.Equal("ab cd|", Show(editor));
    }

    [Fact]
    public void OverwritingReplacesAndGrowsOnlyAtTheEnd()
    {
        var editor = New(4, "abc"u8);
        Assert.True(Key(editor, 0x2D));
        Key(editor, 0x24);
        Assert.True(Key(editor, 'X'));
        // Retail counts only a character put at the end.
        Assert.Equal("x|bc", Show(editor));
        Key(editor, 0x23);
        Assert.True(Key(editor, 'D'));
        Assert.Equal("xbcd|", Show(editor));
        Key(editor, 0x24);
        Assert.True(Key(editor, 'Q'));
        Assert.Equal("|xbcd", Show(editor));
        Assert.True(Key(editor, 0x2D) && editor->Insert1C);
    }

    [Theory]
    [InlineData(0u, null, "aB1- ", "aB1- ")]
    [InlineData(1u, null, "aB1", "AB1")]
    [InlineData(2u, null, "aB1", "ab1")]
    [InlineData(4u, null, "a1-2 ", "12")]
    [InlineData(8u, null, "a1-b ", "ab")]
    [InlineData(0x10u, null, "a1-b ", "a1b")]
    [InlineData(0x210u, null, "a 1-", "a 1")]
    [InlineData(4u, "-.", "a1-2.", "1-2.")]
    [InlineData(0u, "ab", "abcAB", "ab")]
    [InlineData(1u, "ab", "abcAB", "AB")]
    [InlineData(0x20u, "ab", "abcA", "cA")]
    [InlineData(0x30u, "ab", "abc-1", "c1")]
    public void TheFlagsSayWhatMayBeTyped(uint flags, string? characters, string typed, string expected)
    {
        byte[] bytes = Encoding.Latin1.GetBytes((characters ?? "") + "\0");
        fixed (byte* p = bytes)
        {
            var editor = New(20, default, flags, characters is null ? null : p);
            foreach (char c in typed)
                Key(editor, c is '-' or '.' ? c + 0x90 : char.ToUpperInvariant(c), char.IsUpper(c) ? Shift : (ushort)0);
            Assert.Equal(expected + "|", Show(editor));
        }
    }

    [Fact]
    public void EnterIsANewLineOnlyWithItsFlagAndUnprintableKeysTypeNothing()
    {
        var editor = New(9, default, 0x44);
        Assert.True(Key(editor, 0xD));
        Assert.Equal("\n|", Show(editor));
        editor->Flags14 = 0;
        Assert.False(Key(editor, 0x07) || Key(editor, 0xE4) || Key(editor, 0x100));
        Assert.Equal("\n|", Show(editor));
    }

    [Fact]
    public void KeysWithoutACharacterOfTheirOwnTypeNothingWhateverWindowsGives()
    {
        ((Window)EnbInputHandlers.Host!).Always = (byte)'s';
        var editor = New(9);
        foreach (int key in new[] { 1, 2, 9, 0xC, 0x10, 0x11, 0x12, 0x13, 0x14, 0x1B, 0x21, 0x22, 0x26, 0x28, 0x2C, 0x70, 0x75, 0x7B, 0x90, 0x91 })
            Assert.False(Key(editor, key));
        Assert.False(Key(editor, 'A', Alt) || Key(editor, 'A', Control) || Key(editor, 'A', Control | Alt));
        Assert.Equal("|", Show(editor));
        Assert.True(Key(editor, 'A', Alt | Shift) && Key(editor, 0x7C) && Key(editor, 0x15));
        Assert.Equal("sss|", Show(editor));
    }

    [Fact]
    public void ATextLongerThanTheLimitIsOnlyOverwrittenInTheMiddle()
    {
        var editor = New(4, "abcd"u8);
        editor->MaxLength08 = 3;
        Assert.False(Key(editor, 'X'));
        editor->SetCursor(1);
        Assert.False(Key(editor, 'X'));
        Key(editor, 0x2D);
        Assert.True(Key(editor, 'X'));
        Assert.Equal("ax|cd", Show(editor));
        editor->SetCursor(4);
        Assert.False(Key(editor, 'X'));
        Assert.Equal("axcd|", Show(editor));
        // The '~' is not where the smaller limit has it.
        Assert.Equal([0x14F, 0x14F, 0x14F, 0x14F, 0x14F], _lines);
    }

    [Fact]
    public void OverwritingClosesTheTextInABufferThatIsNotClean()
    {
        var editor = New(6, "ab"u8);
        editor->Insert1C = false;
        new Span<byte>(editor->Text00 + 3, 4).Fill((byte)'#');
        Assert.True(Key(editor, 'C'));
        Assert.Equal("abc|", Show(editor));
        new Span<byte>(editor->Text00 + 4, 3).Fill((byte)'#');
        Assert.True(editor->InsertText(P("de"u8)));
        Assert.Equal("abcde|", Show(editor));
        // No room: the text ends at the cursor, wherever that is.
        editor->Length0C = 6;
        editor->Cursor18 = editor->Text00 + 2;
        Assert.False(editor->InsertText(P("x"u8)));
        Assert.Equal(2, EnbStringEditor.StrLen(editor->Text00));
        Assert.Empty(_lines);
    }

    [Fact]
    public void EveryBlockGoesBackToTheHeap()
    {
        uint before = Used;
        var a = new EnbInputGadget(8, 0, null);
        a.SetText(P("abc"u8), false);
        uint built = Used;
        Assert.True(built > before);
        Assert.Equal(("abc@3", "***@3"), (Text(a), Text(a, true)));
        Assert.Equal(built, Used);
        EnbGadget.Destroy(a);
        Assert.Equal(before, Used);
    }

    [Fact]
    public void ATextIsPutInAsFarAsItFits()
    {
        var editor = New(6, "ad"u8);
        Key(editor, 0x25);
        Assert.True(editor->InsertText(P("bc"u8)));
        Assert.Equal("abc|d", Show(editor));
        Assert.True(editor->InsertText(P("12345"u8)));
        Assert.Equal("abc12|d", Show(editor));
        Assert.False(editor->InsertText(P("6"u8)) || editor->InsertText((byte*)null) || editor->InsertText(P(""u8)));
        editor->Clear();
        Assert.Equal("|", Show(editor));
        editor->Insert1C = false;
        Assert.True(editor->InsertText(P("abcd"u8)));
        Assert.Equal("abcd|", Show(editor));
        Assert.True(editor->SetCursor(1));
        Assert.True(editor->InsertText(P("XY"u8)));
        Assert.Equal("aXY|d", Show(editor));
        // The character that reaches the end is counted too, so the last place is never used; one without room ends the text.
        Assert.False(editor->InsertText(P("12345"u8)));
        Assert.True(new ReadOnlySpan<byte>(editor->Text00, 7).SequenceEqual("aXY12\0\0"u8));
        Assert.Equal((6, 5), (editor->Length0C, (int)(editor->Cursor18 - editor->Text00)));
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheCursorStopsAtTheEndOnBothSides()
    {
        var editor = New(9, "abcd"u8);
        Assert.False(editor->SetCursor(9));
        Assert.True(editor->SetCursor(1));
        Assert.False(editor->SetCursor(1));
        Assert.True(editor->MoveCursor(2));
        Assert.Equal("abc|d", Show(editor));
        Assert.True(editor->MoveCursor(-2));
        Assert.Equal("a|bcd", Show(editor));
        Assert.True(editor->MoveCursor(-2));
        Assert.Equal("abcd|", Show(editor));
        Assert.False(editor->MoveCursor(5));
    }

    [Fact]
    public void AStdStringIsSetOrPutIn()
    {
        var text = new EnbHeapString();
        text.Construct(P("xy"u8));
        var editor = New(9, "abcd"u8);
        editor->SetCursor(1);
        editor->Insert1C = false;
        editor->InsertText(in text);
        Assert.Equal("axy|bcd", Show(editor));
        Assert.False(editor->Insert1C);
        editor->SetText(in text);
        Assert.Equal("xy|", Show(editor));
        text.Destruct();
        text.Construct();
        editor->SetText(in text);
        Assert.Equal("|", Show(editor));
        text.Destruct();
    }

    [Fact]
    public void ACopyHasTheTextAndZerosBehindIt()
    {
        var editor = New(9, "abcd"u8);
        byte* copy = editor->CopyText(0xFFFFFFFF, null);
        Assert.True(new ReadOnlySpan<byte>(copy, 5).SequenceEqual("abcd\0"u8));
        EnbRetailHeap.FreeMemory(copy);
        byte* place = stackalloc byte[7];
        new Span<byte>(place, 7).Fill(9);
        Assert.True(editor->CopyText(6, place) == place);
        Assert.True(new ReadOnlySpan<byte>(place, 7).SequenceEqual("abcd\0\0\t"u8));
        editor->CopyText(2, place);
        Assert.Equal((byte)'c', place[2]);
    }

    [Fact]
    public void AWriteBehindTheBufferIsAsserted()
    {
        var editor = New(2);
        editor->Text00[3] = 0;
        Key(editor, 9);
        editor->InsertText(P("a"u8));
        Assert.Equal([0x14F, 0x190], _lines);
    }

    // ---- the gadget ----

    private static bool Send(EnbInputGadget gadget, int key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = (ushort)key, Flags = flags };
        bool taken = gadget.HandleInput(ref e, 0.5f, 0.5f, 0x100);
        if (taken) Assert.Equal((ushort)gadget.Number04, e.Key);
        return taken;
    }

    private static string Text(EnbInputGadget gadget, bool stars = false, uint size = 0x40, string prompt = "")
    {
        byte* to = stackalloc byte[0x40];
        byte[] p = Encoding.Latin1.GetBytes(prompt + "\0");
        int cursor;
        fixed (byte* q = p) gadget.GetText(to, size, &cursor, null, prompt == "" ? null : q, stars);
        return Encoding.Latin1.GetString(to, EnbStringEditor.StrLen(to)) + "@" + cursor;
    }

    [Fact]
    public void OnlyTheActiveGadgetGetsTheKeysAndLeavesThem()
    {
        var sounds = new List<string>();
        var before = EnbRslSoundSystem.LoadAudioResource;
        EnbRslSoundSystem.LoadAudioResource = (name, mode) =>
        {
            sounds.Add(Encoding.Latin1.GetString(name)[0] + mode.ToString());
            return null;
        };
        try
        {
            EnbInputGadget a = new(8, 0, null), b = new(8, 0, null);
            a.Next40 = b;
            Assert.False(Send(a, 'A'));
            a.SetText(P("old"u8), false);
            Assert.True(a.Changed38);
            a.Changed38 = false;
            a.SetActive(true);
            // Nobody typed in it, so its text goes.
            Assert.Equal((true, true, "@0"), (a.Active3C, a.Changed38, Text(a)));
            Assert.Same(a, EnbInputGadget.ActiveUI);
            Assert.True(Send(a, 'A'));
            Assert.Equal(("a@1", true), (Text(a), a.Typed3B));
            a.Changed38 = false;
            Assert.True(Send(a, 'B', Release));
            Assert.True(Send(a, 0x70));
            Assert.Equal(("a@1", false), (Text(a), a.Changed38));
            Assert.True(Send(a, 9));
            Assert.Equal((false, true, false), (a.Active3C, b.Active3C, a.Tab39));
            Assert.Same(b, EnbInputGadget.ActiveUI);
            Assert.True(Send(b, 'B'));
            // A text somebody typed in stays.
            a.SetActive(true);
            Assert.Equal((false, "a@1", "b@1"), (b.Active3C, Text(a), Text(b)));
            b.SetActive(true);
            Assert.True(Send(b, 9));
            Assert.Equal((false, true), (b.Active3C, b.Tab39));
            Assert.Null(EnbInputGadget.ActiveUI);
            b.SetActive(true);
            Assert.True(Send(b, 0x1B));
            Assert.Equal((false, true), (b.Active3C, b.Escape3A));
            a.SetActive(true);
            Assert.True(Send(a, 0xD));
            Assert.Equal((false, false, "a@1"), (a.Active3C, a.Escape3A, Text(a)));
            Assert.Equal(["f2", "f2", "R2", "f2", "R2", "R2", "R2"], sounds);
            Assert.Equal(0, EnbInputHandlers.KeyRepeatCount);
            Assert.True(_keyboard.Repeats[0]);
            Assert.False(_keyboard.Repeats[^1]);
            Assert.False(a.HitTest(0.5f, 0.5f));
            Assert.Empty(_lines);
            EnbGadget.Destroy(a);
            EnbGadget.Destroy(b);
        }
        finally { EnbRslSoundSystem.LoadAudioResource = before; }
    }

    [Fact]
    public void ADestroyedGadgetIsNoLongerActiveAndGivesItsTextsBack()
    {
        var a = new EnbInputGadget(8, 0, null);
        a.SetActive(true);
        EnbInputGadget.ActiveUI = null;
        a.SetActive(true);
        Assert.Null(EnbInputGadget.ActiveUI);
        a.Active3C = false;
        EnbInputGadget.ActiveUI = a;
        a.SetActive(true);
        Assert.Equal([0x123], _lines);
        EnbGadget.Destroy(a);
        Assert.Null(EnbInputGadget.ActiveUI);
        Assert.True(a.Text30 == null && a.Stars34 == null);
        Assert.Equal([0x123], _lines);
    }

    [Fact]
    public void ThePromptStandsBeforeTheTextOrItsStars()
    {
        var a = new EnbInputGadget(8, 0, null);
        a.SetText(P("abcde"u8), false);
        a.Text30->SetCursor(2);
        Assert.Equal("> abcde@4", Text(a, prompt: "> "));
        Assert.Equal("> *****@4", Text(a, true, prompt: "> "));
        Assert.Equal("> abc@4", Text(a, size: 6, prompt: "> "));
        Assert.Empty(_lines);
        Assert.Equal("> abcde@4", Text(a, size: 2, prompt: "> "));
        Assert.Equal([0xC7], _lines);
        a.SetText(P("X"u8), true);
        Assert.Equal(("abXcde@3", 6), (Text(a), a.GetLength()));
        byte* copy = a.CopyText();
        Assert.True(new ReadOnlySpan<byte>(copy, 7).SequenceEqual("abXcde\0"u8));
        EnbRetailHeap.FreeMemory(copy);
        a.MakeStars();
        copy = a.CopyStars();
        Assert.True(new ReadOnlySpan<byte>(copy, 7).SequenceEqual("******\0"u8));
        EnbRetailHeap.FreeMemory(copy);
        bool insert;
        byte* to = stackalloc byte[9];
        a.Text30->Insert1C = false;
        a.GetText(to, 9, null, &insert, null, false);
        Assert.False(insert);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void TypingAllocatesNothing()
    {
        var before = EnbRslSoundSystem.LoadAudioResource;
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        try
        {
            var a = new EnbInputGadget(30, 0, null);
            a.SetActive(true);
            Step();
            EnbAllocations.None(1000, () => Step());
            Assert.Equal(21, a.GetLength());
            EnbGadget.Destroy(a);

            void Step()
            {
                byte* to = stackalloc byte[0x40];
                for (int key = 'A'; key < 'Q'; key++) Press(key);
                for (int i = 0; i < 9; i++) Press(8);
                a.GetText(to, 0x40, null, null, null, true);
            }

            void Press(int key)
            {
                var e = new EnbInputEvent { Key = (ushort)key };
                a.HandleInput(ref e, 0.5f, 0.5f, 0x100);
            }
        }
        finally { EnbRslSoundSystem.LoadAudioResource = before; }
    }
}
