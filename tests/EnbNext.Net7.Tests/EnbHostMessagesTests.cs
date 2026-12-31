using System.Text;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.RetailRender;
using SDL;
using static SDL.SDL_Scancode;

namespace EnbNext.Net7.Tests;

/// <summary>From SDL's events to what the ported client reads: the messages, the calls of user32 in between, and the input queue behind the ported handlers (<see cref="EnbInputHandlerTests"/> has those by themselves).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostMessagesTests : IDisposable
{
    private sealed class Window : IEnbMessageWindow
    {
        public int PixelWidth { get; set; } = 1001;
        public int PixelHeight { get; set; } = 501;
        public float Density { get; set; } = 1f;
        public ulong Ticks { get; set; } = 50_000_000_000;
        public SDL_Keymod Modifiers { get; set; }
        public float X, Y;
        public readonly List<(float, float)> Warps = [];
        public readonly List<bool> Shown = [];
        public readonly Dictionary<SDL_Scancode, uint> Signs = [];
        public readonly Dictionary<ushort, uint> Native = [];
        public void Pointer(out float x, out float y) => (x, y) = (X, Y);
        public void Warp(float x, float y) => Warps.Add((x, y));
        public void ShowPointer(bool show) => Shown.Add(show);
        public uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers) => Signs.GetValueOrDefault(place) is var sign && ((uint)modifiers & 3) != 0 && sign is >= 'a' and <= 'z' ? sign - 32 : sign;
        public uint VirtualKeyOf(ushort raw) => Native.GetValueOrDefault(raw);
        public uint CaretBlinkTime => 530;
    }

    private const uint None = 0, Shift = 1, Control = 0x40, Alt = 0x100, AltGr = 0x4000, Num = 0x1000, Caps = 0x2000;

    private readonly EnbKeyboardHandler? _keyboard = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly Window _window = new();
    private readonly EnbHostMessages _host;
    private readonly List<(uint Message, uint W, int L)> _seen = [];
    private readonly EnbWindowMessageHandler _spy;
    private uint _clock = 100_000;

    public EnbHostMessagesTests()
    {
        Assert.Null(EnbWindowMessages.Head);
        _host = new EnbHostMessages(_window, () => _clock, front: true);
        EnbInputHandlers.TrackMouseCounter = 0;
        EnbInputHandlers.Initialize(_host, new EnbIniTestDocs.TextFiles("[INPUT]\r\nSETTINGS=M\r\n[M]\r\nDIRECTX_KEYBOARD=F\r\nDIRECTX_MOUSE=F\r\n"));
        _spy = (message, w, l) =>
        {
            _seen.Add((message, w, l));
            return -1;
        };
        // Last in, first asked: what the client's own handlers answer stands.
        foreach (uint message in s_sent) EnbWindowMessages.Register(message, _spy);
    }

    private static readonly uint[] s_sent = [2, 0x10, 0x1C, 0x100, 0x101, 0x104, 0x105, 0x201, 0x202, 0x203, 0x204, 0x205, 0x206, 0x207, 0x208, 0x209, 0x20A];

    public void Dispose()
    {
        foreach (uint message in s_sent) EnbWindowMessages.Unregister(message, _spy);
        EnbInputHandlers.Shutdown();
        (EnbInputHandlers.Keyboard, EnbInputHandlers.Mouse, EnbInputHandlers.State, EnbInputHandlers.Host) = (_keyboard, _mouse, null, null);
        EnbInputHandlers.TrackMouseCounter = 0;
    }

    private void Key(SDL_Scancode place, uint sign, bool down = true, uint mods = None, bool repeat = false, ushort raw = 0, ulong at = 0)
    {
        var e = default(SDL_Event);
        e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
        e.key.scancode = place;
        e.key.key = (SDL_Keycode)sign;
        e.key.mod = (SDL_Keymod)mods;
        e.key.raw = raw;
        e.key.repeat = repeat;
        e.key.down = down;
        e.common.timestamp = at;
        _window.Modifiers = (SDL_Keymod)mods;
        Assert.True(_host.Handle(e));
    }

    private void Text(string text)
    {
        var e = default(SDL_Event);
        e.type = (uint)SDL_EventType.SDL_EVENT_TEXT_INPUT;
        fixed (byte* at = Encoding.UTF8.GetBytes(text + "\0"))
        {
            e.text.text = at;
            Assert.True(_host.Handle(e));
        }
    }

    private void Tap(SDL_Scancode place, uint sign, string? text = null, uint mods = None)
    {
        Key(place, sign, true, mods);
        if (text != null) Text(text);
        Key(place, sign, false, mods);
    }

    private void Mouse(SDL_EventType type, float x, float y, int button = 0, float wheel = 0f, bool flipped = false, int clicks = 1, ulong at = 0)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        e.common.timestamp = at;
        if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (x, y);
        else if (type == SDL_EventType.SDL_EVENT_MOUSE_WHEEL)
        {
            (e.wheel.mouse_x, e.wheel.mouse_y, e.wheel.y) = (x, y, wheel);
            e.wheel.direction = flipped ? SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED : SDL_MouseWheelDirection.SDL_MOUSEWHEEL_NORMAL;
        }
        else
        {
            (e.button.x, e.button.y, e.button.clicks) = (x, y, (byte)clicks);
            e.button.button = (byte)button;
        }
        Assert.True(_host.Handle(e));
    }

    private void Of(SDL_EventType type)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        Assert.True(_host.Handle(e));
    }

    private static List<EnbInputEvent> Queue()
    {
        List<EnbInputEvent> all = [];
        var state = EnbInputHandlers.State!;
        while (state.Read != state.Write)
        {
            EnbInputHandlers.GetEvent(out var e);
            all.Add(e);
        }
        return all;
    }

    // What a text box of the client gets: the characters of the presses, in the order of the queue.
    private static string Typed() => Encoding.Latin1.GetString([.. Queue().Select(e => EnbInputHandlers.ToCharacter(e)).Where(c => c != 0)]);

    [Fact]
    public void EveryMessageTheClientListensToIsSentOrHasAReasonNotToBe()
    {
        // WM_MOVE does nothing; no double clicks (the window class has none); no frame of the window that is the client's.
        uint[] never = [3, 0x203, 0x206, 0x209, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9];
        SortedSet<uint> asked = [];
        for (var node = EnbWindowMessages.Head; node is not null; node = node.Next0)
            if (node.Value4 is EnbWindowMessages.Entry entry && entry.Handler != _spy) asked.Add(entry.Message);
        Assert.Equal([2, 3, 0x1C, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9, 0x100, 0x101, 0x104, 0x105, 0x201, 0x202, 0x203, 0x204, 0x205, 0x206, 0x207, 0x208, 0x209, 0x20A], asked);
        Tap(SDL_SCANCODE_A, 'a');
        Tap(SDL_SCANCODE_A, 'a', mods: Alt);
        for (int button = 1; button <= 3; button++)
        {
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 5, 5, button);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 5, 5, button);
        }
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 5, 5, wheel: 1f);
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        _host.Close();
        Assert.Equal(asked.Except(never), _seen.Select(s => s.Message).Distinct().Where(m => m != 0x10).Order());
    }

    [Fact]
    public void AKeyIsDownUntilTheLastOfItsPlacesIsLetGo()
    {
        Assert.Equal(0, _host.GetKeyState(13));
        Key(SDL_SCANCODE_RETURN, 13);
        Assert.Equal((short.MinValue, short.MinValue), (_host.GetKeyState(13), _host.GetAsyncKeyState(13)));
        Key(SDL_SCANCODE_KP_ENTER, 13);
        Key(SDL_SCANCODE_RETURN, 13, down: false);
        Assert.Equal((short.MinValue, short.MinValue), (_host.GetKeyState(13), _host.GetAsyncKeyState(13)));
        Key(SDL_SCANCODE_KP_ENTER, 13, down: false);
        Assert.Equal((0, 0), (_host.GetKeyState(13), _host.GetAsyncKeyState(13)));
    }

    [Fact]
    public void AltByItselfIsASystemKeyDownAndUp()
    {
        Key(SDL_SCANCODE_LALT, 0, mods: Alt);
        Key(SDL_SCANCODE_LALT, 0, down: false);             // the state behind it has no alt any more
        Assert.Equal([(0x104u, 0x12u), (0x105u, 0x12u)], _seen.Select(s => (s.Message, s.W)));
    }

    [Fact]
    public void TheScanCodeOfAnArrowHasItsEightBitsAndTheOtherBlocksBit()
    {
        Key(SDL_SCANCODE_UP, 0, raw: 0xE048);
        Key(SDL_SCANCODE_UP, 0, down: false, raw: 0xE048);
        Assert.Equal([0x01480001, unchecked((int)0xC1480001)], _seen.Select(s => s.L));
    }

    [Fact]
    public void APressBeyondTheListLeavesTheLastOneAsItWas()
    {
        for (int i = 0; i < 200; i++) Tap(SDL_SCANCODE_A, 'a', "a");
        Tap(SDL_SCANCODE_B, 'b', "b");
        int typed = 0;
        for (int i = 0; i < 200; i++)
            if (_host.ToAscii(0x41, new byte[0x100], out byte character) == 1 && character == (byte)'a') typed++;
        Assert.Equal(200, typed);
    }

    [Fact]
    public void APressIsFoundByItsShiftFirst()
    {
        byte[] plain = new byte[0x100], shift = new byte[0x100];
        shift[0x10] = 0x80;
        Tap(SDL_SCANCODE_A, 'a', "A", Caps);
        Tap(SDL_SCANCODE_A, 'a', "a");
        Assert.Equal((1, (byte)'a'), (_host.ToAscii(0x41, plain, out byte character), character));     // the first was not asked about
        Assert.Equal((1, (byte)'A'), (_host.ToAscii(0x41, shift, out character), character));
        Queue();
        Tap(SDL_SCANCODE_A, 'a', "A", Shift);
        Assert.Equal((1, (byte)'A'), (_host.ToAscii(0x41, plain, out character), character));          // no other there is
        Assert.Equal((1, (byte)'A'), (_host.ToAscii(0x41, plain, out character), character));
        Assert.Equal(0, _host.ToAscii(0x42, plain, out _));
    }

    [Fact]
    public void TextWithoutAPressIsNobodys()
    {
        Text("x");
        Assert.Equal(0, _host.ToAscii(0x58, new byte[0x100], out _));
        Assert.Equal(((byte)0x80, (byte)0, (byte)0), (EnbHostMessages.Ansi(0x20AC), EnbHostMessages.Ansi(0x120AC), EnbHostMessages.Ansi(0x1F600)));
    }

    [Fact]
    public void AWheelThatRunsWildIsOneMessage()
    {
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 5, 5, wheel: 1e6f);
        int wild = _seen.Count(s => s.Message == 0x20A);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 5, 5, wheel: 0.001f);
        Assert.Equal((1, 1), (wild, _seen.Count(s => s.Message == 0x20A)));
    }

    [Fact]
    public void AltGrIsNoControl()
    {
        Tap(SDL_SCANCODE_Q, 'q', mods: AltGr | Control);    // nothing on this key
        Assert.Equal(0, _host.ToAscii(0x51, new byte[0x100], out _));
        Tap(SDL_SCANCODE_Q, 'q', mods: Control);
        _host.ToAscii(0x51, new byte[0x100], out byte character);
        Assert.Equal(17, character);
    }

    [Fact]
    public void AHeldKeyStaysTheKeyItWasWhenTheLayoutChanges()
    {
        Key(SDL_SCANCODE_Q, 'q');
        Key(SDL_SCANCODE_Q, 'a', repeat: true);
        Key(SDL_SCANCODE_Q, 'a', down: false);
        Assert.Equal([(0x100u, 0x51u), (0x100u, 0x51u), (0x101u, 0x51u)], _seen.Select(s => (s.Message, s.W)));
    }

    // The place, the sign the layout gives there, the virtual key, bit 24.
    [Theory]
    [InlineData(SDL_SCANCODE_A, 'a', 0x41, false)]
    [InlineData(SDL_SCANCODE_Q, 'a', 0x41, false)]            // French: the letter, not the place
    [InlineData(SDL_SCANCODE_Z, 'y', 0x59, false)]            // German
    [InlineData(SDL_SCANCODE_SEMICOLON, 'm', 0x4D, false)]    // French
    [InlineData(SDL_SCANCODE_1, '1', 0x31, false)]
    [InlineData(SDL_SCANCODE_0, '0', 0x30, false)]
    [InlineData(SDL_SCANCODE_1, '&', 0x31, false)]            // French, when SDL gives the sign
    [InlineData(SDL_SCANCODE_A, 0x444, 0x41, false)]          // Russian: by the place
    [InlineData(SDL_SCANCODE_SLASH, '-', 0xBD, false)]        // German: the sign's own key
    [InlineData(SDL_SCANCODE_SEMICOLON, 0xF6, 0xBA, false)]   // no system to ask: as an American keyboard has it
    [InlineData(SDL_SCANCODE_SEMICOLON, ';', 0xBA, false)]
    [InlineData(SDL_SCANCODE_EQUALS, '=', 0xBB, false)]
    [InlineData(SDL_SCANCODE_RIGHTBRACKET, '+', 0xBB, false)] // German
    [InlineData(SDL_SCANCODE_COMMA, ',', 0xBC, false)]
    [InlineData(SDL_SCANCODE_MINUS, '-', 0xBD, false)]
    [InlineData(SDL_SCANCODE_PERIOD, '.', 0xBE, false)]
    [InlineData(SDL_SCANCODE_SLASH, '/', 0xBF, false)]
    [InlineData(SDL_SCANCODE_GRAVE, '`', 0xC0, false)]
    [InlineData(SDL_SCANCODE_LEFTBRACKET, '[', 0xDB, false)]
    [InlineData(SDL_SCANCODE_BACKSLASH, '\\', 0xDC, false)]
    [InlineData(SDL_SCANCODE_RIGHTBRACKET, ']', 0xDD, false)]
    [InlineData(SDL_SCANCODE_APOSTROPHE, '\'', 0xDE, false)]
    [InlineData(SDL_SCANCODE_NONUSBACKSLASH, 0xDF, 0xE2, false)]
    [InlineData(SDL_SCANCODE_LSHIFT, 0, 0x10, false)]
    [InlineData(SDL_SCANCODE_RSHIFT, 0, 0x10, false)]
    [InlineData(SDL_SCANCODE_LCTRL, 0, 0x11, false)]
    [InlineData(SDL_SCANCODE_RCTRL, 0, 0x11, true)]
    [InlineData(SDL_SCANCODE_LALT, 0, 0x12, false)]
    [InlineData(SDL_SCANCODE_RALT, 0, 0x12, true)]
    [InlineData(SDL_SCANCODE_BACKSPACE, 8, 8, false)]
    [InlineData(SDL_SCANCODE_TAB, 9, 9, false)]
    [InlineData(SDL_SCANCODE_RETURN, 13, 13, false)]
    [InlineData(SDL_SCANCODE_KP_ENTER, 13, 13, true)]
    [InlineData(SDL_SCANCODE_ESCAPE, 27, 27, false)]
    [InlineData(SDL_SCANCODE_SPACE, 32, 32, false)]
    [InlineData(SDL_SCANCODE_PAGEUP, 0, 0x21, true)]
    [InlineData(SDL_SCANCODE_PAGEDOWN, 0, 0x22, true)]
    [InlineData(SDL_SCANCODE_END, 0, 0x23, true)]
    [InlineData(SDL_SCANCODE_HOME, 0, 0x24, true)]
    [InlineData(SDL_SCANCODE_LEFT, 0, 0x25, true)]
    [InlineData(SDL_SCANCODE_UP, 0, 0x26, true)]
    [InlineData(SDL_SCANCODE_RIGHT, 0, 0x27, true)]
    [InlineData(SDL_SCANCODE_DOWN, 0, 0x28, true)]
    [InlineData(SDL_SCANCODE_PRINTSCREEN, 0, 0x2C, true)]
    [InlineData(SDL_SCANCODE_INSERT, 0, 0x2D, true)]
    [InlineData(SDL_SCANCODE_DELETE, 127, 0x2E, true)]
    [InlineData(SDL_SCANCODE_PAUSE, 0, 0x13, false)]
    [InlineData(SDL_SCANCODE_CAPSLOCK, 0, 0x14, false)]
    [InlineData(SDL_SCANCODE_NUMLOCKCLEAR, 0, 0x90, true)]
    [InlineData(SDL_SCANCODE_SCROLLLOCK, 0, 0x91, false)]
    [InlineData(SDL_SCANCODE_F1, 0, 0x70, false)]
    [InlineData(SDL_SCANCODE_F12, 0, 0x7B, false)]
    [InlineData(SDL_SCANCODE_F13, 0, 0x7C, false)]
    [InlineData(SDL_SCANCODE_F24, 0, 0x87, false)]
    [InlineData(SDL_SCANCODE_APOSTROPHE, 0, 0xDE, false)]
    [InlineData(SDL_SCANCODE_GRAVE, 0, 0xC0, false)]
    [InlineData(SDL_SCANCODE_KP_DIVIDE, 0, 0x6F, true)]
    [InlineData(SDL_SCANCODE_KP_MULTIPLY, 0, 0x6A, false)]
    [InlineData(SDL_SCANCODE_KP_MINUS, 0, 0x6D, false)]
    [InlineData(SDL_SCANCODE_KP_PLUS, 0, 0x6B, false)]
    [InlineData(SDL_SCANCODE_LGUI, 0, 0x5B, true)]
    [InlineData(SDL_SCANCODE_APPLICATION, 0, 0x5D, true)]
    public void APlaceHasItsVirtualKey(SDL_Scancode place, int sign, int key, bool extended)
    {
        Key(place, (uint)sign, raw: 0x2C);
        Key(place, (uint)sign, repeat: true, raw: 0x2C);
        Key(place, (uint)sign, false, raw: 0x2C);
        int word = 1 | 0x2C << 16 | (extended ? 1 << 24 : 0);
        Assert.Equal([((uint)key, word), ((uint)key, word | 1 << 30), ((uint)key, word | unchecked((int)0xC0000000))], _seen.Select(s => (s.W, s.L)));
        Assert.Equal(0x101u, key == 0x12 ? 0x101u : _seen[2].Message);
    }

    [Fact]
    public void WindowsIsAskedForASignThatIsOnNoAmericanKeyboard()
    {
        _window.Native[0x27] = 0xC0;                         // German: the key of the o with two dots
        _window.Native[0x1E] = 0x51;
        Key(SDL_SCANCODE_SEMICOLON, 0xF6, raw: 0x27);
        Key(SDL_SCANCODE_A, 'a', raw: 0x1E);                 // a letter is itself
        Assert.Equal([0xC0u, 0x41u], _seen.Select(s => s.W));
    }

    [Theory]
    [InlineData(SDL_SCANCODE_KP_0, 0x60, 0x2D)]
    [InlineData(SDL_SCANCODE_KP_1, 0x61, 0x23)]
    [InlineData(SDL_SCANCODE_KP_2, 0x62, 0x28)]
    [InlineData(SDL_SCANCODE_KP_3, 0x63, 0x22)]
    [InlineData(SDL_SCANCODE_KP_4, 0x64, 0x25)]
    [InlineData(SDL_SCANCODE_KP_5, 0x65, 0x0C)]
    [InlineData(SDL_SCANCODE_KP_6, 0x66, 0x27)]
    [InlineData(SDL_SCANCODE_KP_7, 0x67, 0x24)]
    [InlineData(SDL_SCANCODE_KP_8, 0x68, 0x26)]
    [InlineData(SDL_SCANCODE_KP_9, 0x69, 0x21)]
    [InlineData(SDL_SCANCODE_KP_PERIOD, 0x6E, 0x2E)]
    public void ThePadHasDigitsWithNumLockAndTheOtherKeysWithout(SDL_Scancode place, int digit, int other)
    {
        Tap(place, 0, mods: Num);
        Tap(place, 0);
        Tap(place, 0, mods: Num | Shift);
        Assert.Equal([(uint)digit, (uint)digit, (uint)other, (uint)other, (uint)other, (uint)other], _seen.Select(s => s.W));
        Assert.All(_seen, s => Assert.Equal(0, s.L >> 24 & 1));
        Queue();
        // While nobody types the client makes the pad's own keys of them again (004307A0).
        EnbInputHandlers.SetKeyRepeat(false);
        Tap(place, 0);
        Assert.Equal([(ushort)digit, (ushort)digit], Queue().Select(e => e.Key));
        EnbInputHandlers.SetKeyRepeat(true);
    }

    [Fact]
    public void AKeyIsLetGoAsWhatItWasPressedAs()
    {
        Key(SDL_SCANCODE_KP_4, 0, mods: Num);
        Key(SDL_SCANCODE_KP_4, 0, false);                    // Num Lock went off in between
        Assert.Equal([(0x100u, 0x64u), (0x101u, 0x64u)], _seen.Select(s => (s.Message, s.W)));
        Assert.All(EnbInputHandlers.State!.Down, d => Assert.Equal(0u, d));
    }

    [Fact]
    public void AltMakesSystemKeysAndAltGrDoesNot()
    {
        Tap(SDL_SCANCODE_F4, 0, mods: Alt);
        Tap(SDL_SCANCODE_Q, 'q', mods: Alt | Control);
        Tap(SDL_SCANCODE_Q, 'q', mods: AltGr);
        Tap(SDL_SCANCODE_F10, 0);
        Assert.Equal([0x104u, 0x105u, 0x100u, 0x101u, 0x100u, 0x101u, 0x104u, 0x105u], _seen.Select(s => s.Message));
        Assert.Equal([1 << 29, 1 << 29, 0, 0, 0, 0, 0, 0], _seen.Select(s => s.L & 1 << 29));
        Assert.Equal([0x400, 0x1400, 0x600, 0x1600, 0x600, 0x1600, 0, 0x1000], Queue().Select(e => (int)e.Flags));
    }

    [Fact]
    public void TheLocksAreSeenInTheState()
    {
        Tap(SDL_SCANCODE_A, 'a', mods: Caps);
        Assert.Equal((1, 0, 0), (_host.GetKeyState(0x14), _host.GetKeyState(0x90), _host.GetKeyState(0x91)));
        Assert.Equal([0x100, 0x1100], Queue().Select(e => (int)e.Flags));
        Tap(SDL_SCANCODE_A, 'a', mods: Num | 0x8000);
        Assert.Equal((0, 1, 1), (_host.GetKeyState(0x14), _host.GetKeyState(0x90), _host.GetKeyState(0x91)));
        Assert.Equal([0, 0x1000], Queue().Select(e => (int)e.Flags));
    }

    [Fact]
    public void WhatIsTypedComesAsCharacters()
    {
        Tap(SDL_SCANCODE_H, 'h', "H", Shift);
        Tap(SDL_SCANCODE_I, 'i', "i");
        Tap(SDL_SCANCODE_SPACE, ' ', " ");
        Tap(SDL_SCANCODE_1, '1', "!", Shift);
        Tap(SDL_SCANCODE_KP_7, 0, "7", Num);
        Tap(SDL_SCANCODE_F3, 0);
        Tap(SDL_SCANCODE_Q, 'q', "@", AltGr);
        Tap(SDL_SCANCODE_E, 'e', "\u20AC", AltGr);
        Tap(SDL_SCANCODE_SEMICOLON, 0xF6, "\u00F6");
        Tap(SDL_SCANCODE_A, 'a', "\u0436");                  // no font of the client has it
        Tap(SDL_SCANCODE_RETURN, 13);
        Tap(SDL_SCANCODE_BACKSPACE, 8);
        Tap(SDL_SCANCODE_TAB, 9);
        Tap(SDL_SCANCODE_ESCAPE, 27);
        Tap(SDL_SCANCODE_C, 'c', mods: Control);
        _window.Signs[SDL_SCANCODE_X] = 'x';
        Tap(SDL_SCANCODE_X, 'x', mods: Alt);
        Tap(SDL_SCANCODE_X, 'x', mods: Alt | Shift);
        Assert.Equal("Hi !7@\u0080\u00F6\r\b\t\u001B\u0003xX", Typed());
    }

    [Fact]
    public void AnAccentGoesOnTheLetterBehindIt()
    {
        Tap(SDL_SCANCODE_GRAVE, 0xB4);                       // types nothing yet
        Tap(SDL_SCANCODE_E, 'e', "\u00E9");
        Tap(SDL_SCANCODE_E, 'e', "e");                       // the same key in the same frame, without
        Tap(SDL_SCANCODE_GRAVE, 0xB4);
        Tap(SDL_SCANCODE_X, 'x', "\u00B4x");                 // does not go on it: retail takes neither
        Tap(SDL_SCANCODE_X, 'x', "x");
        Assert.Equal("\u00E9ex", Typed());
    }

    [Fact]
    public void APressNobodyAsksAboutIsPassedOver()
    {
        Tap(SDL_SCANCODE_A, 'a', "a");
        Tap(SDL_SCANCODE_A, 'a', "A", Shift);
        var all = Queue();
        Assert.Equal((byte)'A', EnbInputHandlers.ToCharacter(all[2]));
        Assert.Equal((byte)'A', EnbInputHandlers.ToCharacter(all[2]));      // and again
        Assert.Equal((byte)'a', EnbInputHandlers.ToCharacter(all[0]));
        Assert.Equal(0, EnbInputHandlers.ToCharacter(all[1]));              // a release
        // The next frame begins a list of its own.
        Tap(SDL_SCANCODE_B, 'b', "b");
        Assert.Equal(0, EnbInputHandlers.ToCharacter(all[0]));
        Assert.Equal("b", Typed());
        Text("x");                                                          // nobody pressed a key for it, but the last one is still open
        Assert.Equal(0, EnbInputHandlers.ToCharacter(new EnbInputEvent { Key = 'C' }));
    }

    [Fact]
    public void MoreThanTheListHoldsTypesNothingAndBreaksNothing()
    {
        for (int i = 0; i < 300; i++) Tap(SDL_SCANCODE_A, 'a', i < 256 ? "a" : "b");
        Assert.Equal(254u, EnbInputHandlers.State!.Write - EnbInputHandlers.State.Read);
        string typed = Typed();
        Assert.Equal(127, typed.Length);
        Assert.DoesNotContain('b', typed);
        Tap(SDL_SCANCODE_A, 'a', "c");
        Assert.Equal("c", Typed());
    }

    [Fact]
    public void AnEventHasThePlaceAndTheTimeOfItsMessage()
    {
        _window.Density = 2f;
        _window.Ticks = 9_000_000_000;
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, 125.4f, 100f);
        Key(SDL_SCANCODE_A, 'a', at: 8_940_000_000);
        var e = Queue().Single();
        Assert.Equal((250f / 1000f, 200f / 500f, 99_940u), (e.X, e.Y, e.Time));
        Key(SDL_SCANCODE_B, 'b', at: 9_500_000_000);         // later than now, which SDL's own events can be by a hair
        Assert.Equal(100_000u, Queue().Single().Time);
        // Outside of the window, while a button keeps it: at the edge, and never on the other side.
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 1);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, -700, 9000, 1);
        var up = Queue()[1];
        Assert.Equal((0f, 1f), (up.X, up.Y));
    }

    [Fact]
    public void TheButtonsAndTheWheelHaveTheTimeOfTheirEvents()
    {
        _window.Ticks = 9_000_000_000;
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 1, at: 8_940_000_000);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 1, 1, 1, at: 8_950_000_000);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 1, 1, wheel: 1f, at: 8_960_000_000);
        Assert.Equal([99_940u, 99_950u, 99_960u], Queue().Select(e => (uint)e.Time));
    }

    [Fact]
    public void WithoutTheFrontEachButtonIsLetGo()
    {
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 1);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 3);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 2);
        _seen.Clear();
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        Assert.Equal([0x202u, 0x205u, 0x208u, 0x1Cu], _seen.Select(s => s.Message));
        Assert.All(EnbInputHandlers.State!.Down, d => Assert.Equal(0u, d));
    }

    [Fact]
    public void ControlAndTheFirstAndTheLastLetterAreCharacters()
    {
        Tap(SDL_SCANCODE_A, 'a', mods: Control);
        Tap(SDL_SCANCODE_Z, 'z', mods: Control);
        Assert.Equal("\u0001\u001A", Typed());
    }

    [Fact]
    public void AMessageKeepsTheClientsPixels()
    {
        _window.Density = 1.5f;
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 100, 10, 1);
        _window.Modifiers = (SDL_Keymod)(Shift | Control);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 100, 10, 3);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 100, 10, 2);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 100, 10, 4);       // the thumb's: retail has none
        int at = 150 | 15 << 16;
        Assert.Equal([(0x201u, 1u, at), (0x204u, 1u | 2u | 4u | 8u, at), (0x207u, 1u | 2u | 4u | 8u | 0x10u, at)], _seen);
        Assert.Equal([(1, 0), (2, 0x300), (4, 0x300)], Queue().Select(e => ((int)e.Key, (int)e.Flags)));
        Assert.Equal((short.MinValue, short.MinValue, short.MinValue, (short)0), (_host.GetAsyncKeyState(1), _host.GetAsyncKeyState(2), _host.GetAsyncKeyState(4), _host.GetAsyncKeyState('A')));
        Assert.True(EnbInputHandlers.KeyboardQuery(1, 0));
        Assert.True(EnbInputHandlers.KeyboardQuery(2, 0));
    }

    /// <summary>Three screens, the first in the middle: the window stands on the one to the left of it and above. In retail 004314C0 takes the words of the place unsigned, and the pointer is always at the right edge there.</summary>
    [Theory]
    [InlineData(-2560, -300)]
    [InlineData(2560, 1440)]
    [InlineData(0, 0)]
    public void TheMouseWorksOnEveryScreen(int left, int top)
    {
        // The pointer is at (left + 250, top + 100) of all screens: SDL's events have the place in the window, and so has Pointer.
        (float X, float Y) all = (left + 250f, top + 100f);
        (_window.X, _window.Y) = (all.X - left, all.Y - top);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, all.X - left, all.Y - top, 1);
        Key(SDL_SCANCODE_A, 'a');
        foreach (var e in Queue()) Assert.Equal((0.25f, 0.2f), (e.X, e.Y));
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        Assert.Equal((0.25f, 0.2f), (x, y));
        EnbInputHandlers.SetMousePosition(0.25f, 0.2f);
        Assert.Equal([(250f, 100f)], _window.Warps);
    }

    [Fact]
    public void AWindowThatGoesToAnotherScaleHasItsNewPixelsAtOnce()
    {
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, 500, 250);
        Key(SDL_SCANCODE_A, 'a');
        // To a screen of 150 per cent: SDL's units stay, the pixels are more (Wayland), or the pixels stay (Windows); either way the middle is the middle.
        (_window.Density, _window.PixelWidth, _window.PixelHeight) = (1.5f, 1501, 751);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 500, 250, 1);
        (_window.Density, _window.PixelWidth, _window.PixelHeight) = (1f, 1501, 751);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 750, 375, 1);
        (_window.Density, _window.PixelWidth, _window.PixelHeight) = (1f, 1001, 501);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 500, 250, 3);
        Assert.Equal(4u, EnbInputHandlers.State!.Write);
        Assert.All(Queue(), e => Assert.Equal((0.5f, 0.5f), (e.X, e.Y)));
        // Back on 150 per cent the client moves the pointer to the middle.
        (_window.Density, _window.PixelWidth, _window.PixelHeight) = (1.5f, 1501, 751);
        EnbInputHandlers.CentreMouse();
        Assert.Equal((500f, 250f), (MathF.Round(_window.Warps[0].Item1), MathF.Round(_window.Warps[0].Item2)));
    }

    [Fact]
    public void ADoubleClickIsTwoClicks()
    {
        for (int i = 1; i <= 3; i++)
        {
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 10, 10, 1, clicks: i);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 10, 10, 1, clicks: i);
        }
        Assert.Equal([0, 0x1000, 0, 0x1000, 0, 0x1000], Queue().Select(e => (int)e.Flags));
        Assert.DoesNotContain(_seen, s => s.Message is 0x203 or 0x206 or 0x209);
    }

    [Fact]
    public void TheWheelCountsParts()
    {
        void Turn(float y, bool flipped = false) => Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 3, 4, wheel: y, flipped: flipped);
        Turn(1f);
        Turn(-2f);
        Turn(1f, flipped: true);
        Assert.Equal([0x101, 0x102, 0x102, 0x102], Queue().Select(e => (int)e.Key));
        for (int i = 0; i < 1000; i++) Turn(0.0041f);       // 4.1 notches of a pad that slides
        Assert.Equal([0x101, 0x101, 0x101, 0x101], Queue().Select(e => (int)e.Key));
        Turn(float.NaN);
        Turn(1e30f);
        Assert.InRange(Queue().Count, 1, 273);
        Assert.Equal(3 | 4 << 16, _seen[0].L);
        Assert.Equal((120u << 16, unchecked((uint)(-240 << 16))), (_seen[0].W, _seen[1].W));
    }

    [Fact]
    public void WithoutTheFrontEverythingIsLetGo()
    {
        Key(SDL_SCANCODE_W, 'w');
        Key(SDL_SCANCODE_LSHIFT, 0, mods: Shift);
        Key(SDL_SCANCODE_RSHIFT, 0, mods: Shift);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 40, 50, 3);
        Assert.Equal(4, Queue().Count);
        _seen.Clear();
        _clock += 500;
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        Assert.Equal([(0x101u, 'W'), (0x101u, 0x10u), (0x101u, 0x10u), (0x205u, 0u), (0x1Cu, 0u)], _seen.Select(s => (s.Message, s.W)));
        var ups = Queue();
        Assert.All(ups, e => Assert.Equal((0x1000, 100_500u), (e.Flags & 0x1000, e.Time)));
        Assert.All(EnbInputHandlers.State!.Down, d => Assert.Equal(0u, d));
        Assert.Equal((0, 0), (_host.GetKeyState(0x10), _host.GetKeyState('W')));
        Assert.False(_host.IsForeground());

        // In the background nothing arrives; the keys' own releases, which SDL sends as well, are over already.
        Of(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        Key(SDL_SCANCODE_W, 'w', false);
        Key(SDL_SCANCODE_S, 's');
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 1, 1);
        Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 1, 1, wheel: 1f);
        Assert.Equal((5, 0), (_seen.Count, Queue().Count));
        _host.SetCursorPos(3, 4);
        Assert.Empty(_window.Warps);

        // Back again: the repeat of a key that was held all the time is no press, the next press is.
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
        Key(SDL_SCANCODE_W, 'w', repeat: true);
        Key(SDL_SCANCODE_W, 'w', false);
        Assert.Equal([(0x1Cu, 1u)], _seen.Skip(5).Select(s => (s.Message, s.W)));
        Key(SDL_SCANCODE_W, 'w');
        Assert.Equal(['W'], Queue().Select(e => (char)e.Key));
    }

    [Fact]
    public void AWindowMadeSmallLetsGoToo()
    {
        Key(SDL_SCANCODE_W, 'w');
        Of(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        Assert.Equal([(0x100u, 'W'), (0x101u, 'W'), (0x1Cu, 0u)], _seen.Select(s => (s.Message, s.W)));
    }

    [Fact]
    public void TheKernelIsNotToldThatTheFrontIsLost()
    {
        var before = EnbKernel.Instance;
        Assert.Null(before);
        var kernel = new EnbKernel(new Silent()) { Draws0D = true };
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        Assert.True(kernel.Draws0D);
        kernel.Destroy();
    }

    private sealed class Silent : IEnbKernelSystem
    {
        public bool DealWithMessages() => false;
    }

    [Fact]
    public void ThePointerIsShownWhereRetailShowsItAndNeverLocked()
    {
        Assert.Equal([false], _window.Shown);                // the mouse's constructor
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        Assert.Equal([false, true], _window.Shown);
        Of(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
        Assert.Equal([false, true, false], _window.Shown);
        Assert.Equal(-2, _host.ShowCursor(false));           // a counter: hidden twice
        Assert.Equal(-1, _host.ShowCursor(true));
        Assert.Equal(3, _window.Shown.Count);

        _window.Density = 2f;
        (_window.X, _window.Y) = (250.25f, -3f);
        EnbInputHandlers.Mouse!.GetClientPosition(out int x, out int y);
        Assert.Equal((500, -6), (x, y));
        EnbInputHandlers.GetMousePosition(out float px, out float py);
        Assert.Equal((0.5f, 0f), (px, py));
        EnbInputHandlers.SetMousePosition(0.5f, 0.5f);
        Assert.Equal([(250f, 125f)], _window.Warps);
        Assert.Equal((530u, 100_000u, 0), (_host.GetCaretBlinkTime(), _host.GetTickCount(), _host.GetSwapButton()));
    }

    [Fact]
    public void ClosingAsksAndThenQuits()
    {
        Of(SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED);
        Assert.Equal((true, false, 0), (_host.CloseAsked, _host.QuitPosted, _seen.Count));
        _host.Close();
        Assert.Equal([0x10u, 2u], _seen.Select(s => s.Message));
        Assert.True(_host.QuitPosted);
        // Somebody who answers WM_CLOSE keeps the window.
        var host = new EnbHostMessages(_window, () => _clock);
        EnbWindowMessageHandler keep = (_, _, _) => 0;
        EnbWindowMessages.Unregister(0x10, _spy);
        EnbWindowMessages.Register(0x10, keep);
        host.Close();
        EnbWindowMessages.Unregister(0x10, keep);
        Assert.Equal(2, _seen.Count);
        Assert.False(host.QuitPosted);
        var other = default(SDL_Event);
        other.type = (uint)SDL_EventType.SDL_EVENT_WINDOW_MOVED;
        Assert.False(host.Handle(other));
    }

    [Fact]
    public void Windows1252HasItsSigns()
    {
        var page = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        for (int b = 0; b < 0x100; b++)
        {
            char sign = page.GetString([(byte)b])[0];
            Assert.Equal(b is 0x81 or 0x8D or 0x8F or 0x90 or 0x9D ? 0 : b, EnbHostMessages.Ansi(sign));
        }
        Assert.Equal(0, EnbHostMessages.Ansi(0x80)); // no sign: the code of the euro is another
        Assert.Equal((0, 0, 0), (EnbHostMessages.Ansi(0x100), EnbHostMessages.Ansi(0x1F600), EnbHostMessages.Ansi(0x436)));
    }

    [Fact]
    public void PlayingMakesNoGarbage()
    {
        foreach (uint message in s_sent) EnbWindowMessages.Unregister(message, _spy);
        void Round()
        {
            Key(SDL_SCANCODE_W, 'w');
            Key(SDL_SCANCODE_W, 'w', repeat: true);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, 5, 6);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 5, 6, 1);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 5, 6, 1);
            Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, 5, 6, wheel: 1f);
            Key(SDL_SCANCODE_W, 'w', false);
            while (EnbInputHandlers.State!.Read != EnbInputHandlers.State.Write)
            {
                EnbInputHandlers.GetEvent(out var e);
                EnbInputHandlers.ToCharacter(e);
            }
        }
        for (int i = 0; i < 50; i++) Round();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Round());
        foreach (uint message in s_sent) EnbWindowMessages.Register(message, _spy);
    }
}
