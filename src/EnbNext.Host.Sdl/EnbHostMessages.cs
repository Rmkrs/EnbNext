using System.Text;
using EnbNext.Engine;
using SDL;
using static SDL.SDL3;

namespace EnbNext.Host.Sdl;

/// <summary>What <see cref="EnbHostMessages"/> asks of the window; <see cref="SdlMessageWindow"/> is the real one.</summary>
internal interface IEnbMessageWindow
{
    /// <summary>The client area in pixels. The scale of the interface has no part in it.</summary>
    int PixelWidth { get; }
    int PixelHeight { get; }
    /// <summary>Pixels for one unit of the coordinates in SDL's events.</summary>
    float Density { get; }
    /// <summary>SDL_GetTicksNS: the clock of the events' time stamps.</summary>
    ulong Ticks { get; }
    /// <summary>The modifiers as they are now.</summary>
    SDL_Keymod Modifiers { get; }
    /// <summary>The pointer now, in SDL's units from the corner of the client area; also outside of it.</summary>
    void Pointer(out float x, out float y);
    void Warp(float x, float y);
    void ShowPointer(bool show);
    /// <summary>What the key at this place gives on the layout in use, with these modifiers.</summary>
    uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers);
    /// <summary>Windows: the virtual key of the scan code on the layout in use. 0 where the system has no such thing.</summary>
    uint VirtualKeyOf(ushort raw);
    /// <summary>GetCaretBlinkTime.</summary>
    uint CaretBlinkTime { get; }
}

/// <summary>The window procedure of the ported client, over SDL: it makes of SDL's events the messages that Windows would have sent (<see cref="EnbWindowMessages.Dispatch"/>), and answers the calls that the handlers make while they have
/// one (<see cref="IEnbInputHost"/>). Not of retail: this is the host of Next. <para>The screen is the client area here: ScreenToClient changes nothing. So a window on a screen to the left of the first one or above it works, which it
/// does not in retail (004314C0 takes the words of GetMessagePos unsigned).</para> <para>There are no messages for a double click: retail's window class (00431CFE) has the style 3, without CS_DBLCLKS, so 004316A0 never sees one, and what
/// follows a double click there counts the presses itself.</para> <para>The mouse is never kept in the window, so SetCapture and ReleaseCapture do nothing; SDL itself keeps the pointer's events coming while a button is
/// held.</para></summary>
internal sealed unsafe class EnbHostMessages(IEnbMessageWindow window, Func<uint> clock, bool front = false) : IEnbInputHost
{
    private const uint KeyDown = 0x100, KeyUp = 0x101, SysKeyDown = 0x104, SysKeyUp = 0x105, ActivateApp = 0x1C, Close10 = 0x10, Destroy = 2, Wheel = 0x20A;
    private const int Places = 512, MostTyped = 0x100;

    /// <summary>One press as the input queue has it, and what it typed.</summary>
    private struct Typed
    {
        public byte Key, Character, Count;
        public bool Shift;
    }

    // By SDL's scan code: the virtual key it was pressed as, for its release and for letting go. 0: up.
    private readonly byte[] _pressed = new byte[Places];
    // By virtual key: how many places hold it.
    private readonly byte[] _down = new byte[0x100];
    private readonly Typed[] _typed = new Typed[MostTyped];
    private int _typedCount, _typedNext;
    private bool _typedOpen;
    private SDL_Keymod _modifiers;
    private uint _buttons;      // 1 left, 2 right, 4 middle, as the keys of the buttons
    private float _wheelRest;
    private int _time, _x, _y, _shown;
    private bool _front = front, _page;

    /// <summary>PostQuitMessage came: the last message of the program.</summary>
    public bool QuitPosted { get; private set; }

    /// <summary>The player asked to close the window. What then happens is the loop's (it asks first on the login screen); <see cref="Close"/> does it.</summary>
    public bool CloseAsked { get; set; }

    /// <summary>One event. True when it was one of the keys, the buttons or the window's front.</summary>
    public bool Handle(in SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_KEY_DOWN:
            case SDL_EventType.SDL_EVENT_KEY_UP:
                Stamp(e.common.timestamp);
                Key(e.key, (SDL_EventType)e.type == SDL_EventType.SDL_EVENT_KEY_DOWN);
                return true;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                Text(e.text.text);
                return true;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                Place(e.motion.x, e.motion.y);
                return true;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN:
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                Stamp(e.common.timestamp);
                Place(e.button.x, e.button.y);
                Button(e.button.button switch { SDL_BUTTON_LEFT => 1u, SDL_BUTTON_RIGHT => 2u, SDL_BUTTON_MIDDLE => 4u, _ => 0u }, (SDL_EventType)e.type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);
                return true;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                Stamp(e.common.timestamp);
                Place(e.wheel.mouse_x, e.wheel.mouse_y);
                Turn(e.wheel.direction == SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED ? -e.wheel.y : e.wheel.y);
                return true;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED:
                if (_front) return true;
                _front = true;
                _modifiers = window.Modifiers;
                EnbWindowMessages.Dispatch(ActivateApp, 1, 0);
                return true;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
            case SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED:
                if (!_front) return true;
                LetGo();
                _front = false;
                // To the mouse of the input module only. The kernel is not told: the pace in the background is Next's own.
                EnbWindowMessages.Dispatch(ActivateApp, 0, 0);
                return true;
            case SDL_EventType.SDL_EVENT_QUIT:
            case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                CloseAsked = true;
                return true;
            default:
                return false;
        }
    }

    /// <summary>WM_CLOSE and, when nobody answers it, what DefWindowProc does: the window goes (WM_DESTROY), and the handler of that posts the quit.</summary>
    public void Close()
    {
        if (EnbWindowMessages.Dispatch(Close10, 0, 0) == -1) EnbWindowMessages.Dispatch(Destroy, 0, 0);
    }

    /// <summary>Every key and button that is down is let go by messages, as if the player did it here and now; so a ship that flies by a key that is held stops, and the server hears it, and one that flies by itself flies on, as in retail. While the window still has the front, for the handlers take nothing without it.</summary>
    public void LetGo()
    {
        _time = (int)clock();
        for (int place = 0; place < Places; place++)
            if (_pressed[place] != 0) Release((SDL_Scancode)place, 0);
        _modifiers &= ~(SDL_Keymod)(SDL_KMOD_SHIFT | SDL_KMOD_CTRL | SDL_KMOD_ALT | (uint)SDL_Keymod.SDL_KMOD_MODE);
        for (uint button = 1; button <= 4; button <<= 1) Button(button, false);
    }

    private void Stamp(ulong ticks)
    {
        ulong now = window.Ticks;
        uint ago = ticks != 0 && now > ticks ? (uint)((now - ticks) / 1_000_000) : 0;
        _time = unchecked((int)(clock() - ago));
    }

    // The words of GetMessagePos: never below 0, for the mouse takes them unsigned.
    private void Place(float x, float y)
    {
        float density = window.Density;
        _x = (int)Math.Clamp(MathF.Floor(x * density), 0f, 0x7FFF);
        _y = (int)Math.Clamp(MathF.Floor(y * density), 0f, 0x7FFF);
    }

    private bool Has(uint modifier) => ((uint)_modifiers & modifier) != 0;
    private bool AltGr => Has((uint)SDL_Keymod.SDL_KMOD_MODE);

    private void Key(in SDL_KeyboardEvent key, bool down)
    {
        if ((uint)key.scancode >= Places) return;
        if (!down)
        {
            // One that is not down here was pressed in another window, or let go already when this one lost the front.
            bool ours = _pressed[(int)key.scancode] != 0;
            _modifiers = key.mod;
            if (ours) Release(key.scancode, key.raw);
            return;
        }
        // The repeat of a key that was let go here is not a new press.
        bool held = _pressed[(int)key.scancode] != 0;
        if (!_front || (key.repeat && !held)) return;
        _modifiers = key.mod;
        byte code = held ? _pressed[(int)key.scancode] : VirtualKey(key);
        if (code == 0) return;
        if (!held)
        {
            _pressed[(int)key.scancode] = code;
            _down[code]++;
        }
        Remember(key, code);
        bool alone = Has(SDL_KMOD_ALT) && !Has(SDL_KMOD_CTRL) && !AltGr;
        EnbWindowMessages.Dispatch(alone || code == 0x79 ? SysKeyDown : KeyDown, code, KeyWord(key.scancode, key.raw, alone, held, up: false));
    }

    private void Release(SDL_Scancode place, ushort raw)
    {
        byte code = _pressed[(int)place];
        _pressed[(int)place] = 0;
        if (_down[code] != 0) _down[code]--;
        bool alone = Has(SDL_KMOD_ALT) && !Has(SDL_KMOD_CTRL) && !AltGr;
        EnbWindowMessages.Dispatch(alone || code is 0x79 or 0x12 ? SysKeyUp : KeyUp, code, KeyWord(place, raw, alone, held: true, up: true));
    }

    // lParam of a key message: one, the scan code, bit 24 for the keys of the second block, 29 alt, 30 down before, 31 a release.
    private static int KeyWord(SDL_Scancode place, ushort raw, bool alt, bool held, bool up)
        => unchecked((int)(1u | (uint)(raw & 0xFF) << 16 | (IsExtended(place) ? 1u << 24 : 0) | (alt ? 1u << 29 : 0) | (held ? 1u << 30 : 0) | (up ? 1u << 31 : 0)));

    private static bool IsExtended(SDL_Scancode place) => place is SDL_Scancode.SDL_SCANCODE_RCTRL or SDL_Scancode.SDL_SCANCODE_RALT or SDL_Scancode.SDL_SCANCODE_KP_ENTER
        or SDL_Scancode.SDL_SCANCODE_KP_DIVIDE or SDL_Scancode.SDL_SCANCODE_NUMLOCKCLEAR or SDL_Scancode.SDL_SCANCODE_INSERT or SDL_Scancode.SDL_SCANCODE_DELETE or SDL_Scancode.SDL_SCANCODE_HOME
        or SDL_Scancode.SDL_SCANCODE_END or SDL_Scancode.SDL_SCANCODE_PAGEUP or SDL_Scancode.SDL_SCANCODE_PAGEDOWN or SDL_Scancode.SDL_SCANCODE_LEFT or SDL_Scancode.SDL_SCANCODE_RIGHT
        or SDL_Scancode.SDL_SCANCODE_UP or SDL_Scancode.SDL_SCANCODE_DOWN or SDL_Scancode.SDL_SCANCODE_PRINTSCREEN or SDL_Scancode.SDL_SCANCODE_LGUI or SDL_Scancode.SDL_SCANCODE_RGUI
        or SDL_Scancode.SDL_SCANCODE_APPLICATION;

    /// <summary>wParam of a key message. The keys that every layout has at the same place go by the place; the others by what the layout gives there, as Windows does: a letter or a digit is itself wherever it lies; then Windows is
    /// asked; without it a sign has the key that Windows gives it on every layout, or the key an American keyboard has there.</summary>
    private byte VirtualKey(in SDL_KeyboardEvent key)
    {
        if (Fixed(key.scancode) is var always and not 0) return always;
        uint sign = (uint)key.key;
        if (sign is >= 'a' and <= 'z') return (byte)(sign - 0x20);
        if (sign is >= 'A' and <= 'Z' or >= '0' and <= '9') return (byte)sign;
        if (window.VirtualKeyOf(key.raw) is > 0 and < 0xFF and var native) return (byte)native;
        byte code = sign switch
        {
            ';' => 0xBA, '=' or '+' => 0xBB, ',' => 0xBC, '-' => 0xBD, '.' => 0xBE, '/' => 0xBF, '`' => 0xC0, '[' => 0xDB, '\\' => 0xDC, ']' => 0xDD, '\'' => 0xDE,
            _ => 0,
        };
        return code != 0 ? code : American(key.scancode);
    }

    private byte Fixed(SDL_Scancode place)
    {
        if (place is >= SDL_Scancode.SDL_SCANCODE_F1 and <= SDL_Scancode.SDL_SCANCODE_F12) return (byte)(0x70 + (place - SDL_Scancode.SDL_SCANCODE_F1));
        if (place is >= SDL_Scancode.SDL_SCANCODE_F13 and <= SDL_Scancode.SDL_SCANCODE_F24) return (byte)(0x7C + (place - SDL_Scancode.SDL_SCANCODE_F13));
        // The digits of the pad: with Num Lock and without shift, else the keys of the second block.
        bool digits = Has((uint)SDL_Keymod.SDL_KMOD_NUM) && !Has(SDL_KMOD_SHIFT);
        return place switch
        {
            SDL_Scancode.SDL_SCANCODE_LSHIFT or SDL_Scancode.SDL_SCANCODE_RSHIFT => 0x10,
            SDL_Scancode.SDL_SCANCODE_LCTRL or SDL_Scancode.SDL_SCANCODE_RCTRL => 0x11,
            SDL_Scancode.SDL_SCANCODE_LALT or SDL_Scancode.SDL_SCANCODE_RALT => 0x12,
            SDL_Scancode.SDL_SCANCODE_LGUI => 0x5B, SDL_Scancode.SDL_SCANCODE_RGUI => 0x5C, SDL_Scancode.SDL_SCANCODE_APPLICATION => 0x5D,
            SDL_Scancode.SDL_SCANCODE_BACKSPACE => 8, SDL_Scancode.SDL_SCANCODE_TAB => 9, SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER => 0x0D,
            SDL_Scancode.SDL_SCANCODE_PAUSE => 0x13, SDL_Scancode.SDL_SCANCODE_CAPSLOCK => 0x14, SDL_Scancode.SDL_SCANCODE_ESCAPE => 0x1B, SDL_Scancode.SDL_SCANCODE_SPACE => 0x20,
            SDL_Scancode.SDL_SCANCODE_PAGEUP => 0x21, SDL_Scancode.SDL_SCANCODE_PAGEDOWN => 0x22, SDL_Scancode.SDL_SCANCODE_END => 0x23, SDL_Scancode.SDL_SCANCODE_HOME => 0x24,
            SDL_Scancode.SDL_SCANCODE_LEFT => 0x25, SDL_Scancode.SDL_SCANCODE_UP => 0x26, SDL_Scancode.SDL_SCANCODE_RIGHT => 0x27, SDL_Scancode.SDL_SCANCODE_DOWN => 0x28,
            SDL_Scancode.SDL_SCANCODE_PRINTSCREEN => 0x2C, SDL_Scancode.SDL_SCANCODE_INSERT => 0x2D, SDL_Scancode.SDL_SCANCODE_DELETE => 0x2E,
            SDL_Scancode.SDL_SCANCODE_KP_0 => digits ? (byte)0x60 : (byte)0x2D, SDL_Scancode.SDL_SCANCODE_KP_1 => digits ? (byte)0x61 : (byte)0x23,
            SDL_Scancode.SDL_SCANCODE_KP_2 => digits ? (byte)0x62 : (byte)0x28, SDL_Scancode.SDL_SCANCODE_KP_3 => digits ? (byte)0x63 : (byte)0x22,
            SDL_Scancode.SDL_SCANCODE_KP_4 => digits ? (byte)0x64 : (byte)0x25, SDL_Scancode.SDL_SCANCODE_KP_5 => digits ? (byte)0x65 : (byte)0x0C,
            SDL_Scancode.SDL_SCANCODE_KP_6 => digits ? (byte)0x66 : (byte)0x27, SDL_Scancode.SDL_SCANCODE_KP_7 => digits ? (byte)0x67 : (byte)0x24,
            SDL_Scancode.SDL_SCANCODE_KP_8 => digits ? (byte)0x68 : (byte)0x26, SDL_Scancode.SDL_SCANCODE_KP_9 => digits ? (byte)0x69 : (byte)0x21,
            SDL_Scancode.SDL_SCANCODE_KP_PERIOD => digits ? (byte)0x6E : (byte)0x2E,
            SDL_Scancode.SDL_SCANCODE_KP_MULTIPLY => 0x6A, SDL_Scancode.SDL_SCANCODE_KP_PLUS => 0x6B, SDL_Scancode.SDL_SCANCODE_KP_MINUS => 0x6D, SDL_Scancode.SDL_SCANCODE_KP_DIVIDE => 0x6F,
            SDL_Scancode.SDL_SCANCODE_NUMLOCKCLEAR => 0x90, SDL_Scancode.SDL_SCANCODE_SCROLLLOCK => 0x91,
            _ => 0,
        };
    }

    private static byte American(SDL_Scancode place)
    {
        if (place is >= SDL_Scancode.SDL_SCANCODE_A and <= SDL_Scancode.SDL_SCANCODE_Z) return (byte)('A' + (place - SDL_Scancode.SDL_SCANCODE_A));
        if (place is >= SDL_Scancode.SDL_SCANCODE_1 and <= SDL_Scancode.SDL_SCANCODE_9) return (byte)('1' + (place - SDL_Scancode.SDL_SCANCODE_1));
        return place switch
        {
            SDL_Scancode.SDL_SCANCODE_0 => (byte)'0', SDL_Scancode.SDL_SCANCODE_MINUS => 0xBD, SDL_Scancode.SDL_SCANCODE_EQUALS => 0xBB, SDL_Scancode.SDL_SCANCODE_LEFTBRACKET => 0xDB,
            SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET => 0xDD, SDL_Scancode.SDL_SCANCODE_BACKSLASH or SDL_Scancode.SDL_SCANCODE_NONUSHASH => 0xDC, SDL_Scancode.SDL_SCANCODE_SEMICOLON => 0xBA,
            SDL_Scancode.SDL_SCANCODE_APOSTROPHE => 0xDE, SDL_Scancode.SDL_SCANCODE_GRAVE => 0xC0, SDL_Scancode.SDL_SCANCODE_COMMA => 0xBC, SDL_Scancode.SDL_SCANCODE_PERIOD => 0xBE,
            SDL_Scancode.SDL_SCANCODE_SLASH => 0xBF, SDL_Scancode.SDL_SCANCODE_NONUSBACKSLASH => 0xE2,
            _ => 0,
        };
    }

    // ---- what a press types: the client asks for it later in the frame (0042EB80 with ToAscii), SDL tells it behind the press

    private void Remember(in SDL_KeyboardEvent key, byte code)
    {
        // The client has taken every press: a new list.
        if (EnbInputHandlers.State is not { } state || state.Read == state.Write) _typedCount = _typedNext = 0;
        _typedOpen = _typedCount < MostTyped;
        if (!_typedOpen) return;
        bool control = Has(SDL_KMOD_CTRL) && !AltGr, alt = Has(SDL_KMOD_ALT);
        uint sign = code switch
        {
            8 or 9 or 0x0D or 0x1B => code,
            // Control and a letter: 1 to 26.
            >= (byte)'A' and <= (byte)'Z' when control && !alt => code - 0x40u,
            // With alt alone Windows gives the letter as without it, and SDL says nothing.
            _ when alt && !control && !AltGr => window.KeyAt(key.scancode, key.mod & ~(SDL_Keymod)SDL_KMOD_ALT) is > 0x1F and < 0x10000 and var plain ? plain : 0,
            _ => 0,
        };
        byte character = Ansi(sign);
        bool letter = code is >= (byte)'A' and <= (byte)'Z';
        _typed[_typedCount++] = new Typed { Key = code, Character = character, Count = character != 0 ? (byte)1 : (byte)0, Shift = Has(SDL_KMOD_SHIFT) || (letter && Has((uint)SDL_Keymod.SDL_KMOD_CAPS)) };
    }

    private void Text(byte* text)
    {
        // Text without a press (a panel of the system) has no message that the client would read.
        if (text == null || !_typedOpen) return;
        ref var last = ref _typed[_typedCount - 1];
        var bytes = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);
        int count = 0;
        while (!bytes.IsEmpty)
        {
            Rune.DecodeFromUtf8(bytes, out var rune, out int used);
            bytes = bytes[used..];
            if (count++ == 0) last.Character = Ansi((uint)rune.Value);
        }
        // Two for one press (an accent that does not go on the letter): retail takes neither (0042EB80 wants exactly one).
        last.Count = last.Character == 0 ? (byte)0 : (byte)Math.Min(count, 2);
    }

    /// <summary>The character in Windows' code page 1252, which retail's fonts have; 0 for one it does not have.</summary>
    internal static byte Ansi(uint sign)
    {
        if (sign is < 0x80 or >= 0xA0 and <= 0xFF) return (byte)sign;
        if (sign > 0xFFFF) return 0;
        int at = High.IndexOf((char)sign);
        return at < 0 ? (byte)0 : (byte)(0x80 + at);
    }

    // 0x80 to 0x9F; five of them have no character.
    private static ReadOnlySpan<char> High => "\u20AC\0\u201A\u0192\u201E\u2026\u2020\u2021\u02C6\u2030\u0160\u2039\u0152\0\u017D\0\0\u2018\u2019\u201C\u201D\u2022\u2013\u2014\u02DC\u2122\u0161\u203A\u0153\0\u017E\u0178";

    /// <summary>What the press typed: the presses in the order in which the client asks; the same shift first, for one it did not ask about is passed over.</summary>
    public int ToAscii(byte key, ReadOnlySpan<byte> keyState, out byte character)
    {
        bool shift = keyState[0x10] != 0;
        int at = Find(key, shift, true, _typedNext, _typedCount);
        if (at < 0) at = Find(key, shift, false, _typedNext, _typedCount);
        if (at < 0) at = Find(key, shift, true, 0, _typedNext);
        if (at < 0) at = Find(key, shift, false, 0, _typedNext);
        character = 0;
        if (at < 0) return 0;
        _typedNext = at + 1;
        character = _typed[at].Character;
        return _typed[at].Count;
    }

    private int Find(byte key, bool shift, bool exact, int from, int to)
    {
        for (int i = from; i < to; i++)
            if (_typed[i].Key == key && (!exact || _typed[i].Shift == shift)) return i;
        return -1;
    }

    // ---- the mouse

    private void Button(uint button, bool down)
    {
        if (button == 0) return;
        if (down)
        {
            if (!_front) return;
            _buttons |= button;
            _modifiers = window.Modifiers;
        }
        else
        {
            if ((_buttons & button) == 0) return;
            _buttons &= ~button;
        }
        uint message = button switch { 1 => 0x201u, 2 => 0x204u, _ => 0x207u } + (down ? 0u : 1u);
        EnbWindowMessages.Dispatch(message, Held, Point);
    }

    // MK_LBUTTON, MK_RBUTTON, MK_SHIFT, MK_CONTROL, MK_MBUTTON.
    private uint Held => (_buttons & 3) | (Has(SDL_KMOD_SHIFT) ? 4u : 0) | (Has(SDL_KMOD_CTRL) ? 8u : 0) | ((_buttons & 4) != 0 ? 0x10u : 0);
    private int Point => _x | _y << 16;

    // 120 for a notch. A fine wheel gives parts of one: what is left of a unit waits for the next.
    private void Turn(float notches)
    {
        if (!_front || !float.IsFinite(notches)) return;
        _modifiers = window.Modifiers;
        _wheelRest += notches * 120f;
        int step = (int)Math.Clamp(_wheelRest, short.MinValue, short.MaxValue);
        _wheelRest = Math.Abs(_wheelRest) > short.MaxValue ? 0f : _wheelRest - step;
        if (step != 0) EnbWindowMessages.Dispatch(Wheel, (uint)(step << 16) | Held, Point);
    }

    // ---- user32

    public bool IsForeground() => _front;
    public int GetMessageTime() => _time;
    public uint GetMessagePos() => (uint)Point;
    public uint GetTickCount() => clock();
    public uint GetCaretBlinkTime() => window.CaretBlinkTime;

    public void GetCursorPos(out int x, out int y)
    {
        window.Pointer(out float px, out float py);
        x = (int)MathF.Floor(px * window.Density);
        y = (int)MathF.Floor(py * window.Density);
    }

    /// <summary>A client in the background leaves the pointer to the window the player is in.</summary>
    public void SetCursorPos(int x, int y)
    {
        if (_front) window.Warp(x / window.Density, y / window.Density);
    }

    public void ScreenToClient(ref int x, ref int y) { }
    public void ClientToScreen(ref int x, ref int y) { }

    public void GetClientRect(out int left, out int top, out int right, out int bottom)
    {
        left = top = 0;
        right = window.PixelWidth;
        bottom = window.PixelHeight;
    }

    /// <summary>The state behind the message that is handled: -0x8000 down; 1 for a lock that is on.</summary>
    public short GetKeyState(int key)
    {
        bool on = key switch { 0x14 => Has((uint)SDL_Keymod.SDL_KMOD_CAPS), 0x90 => Has((uint)SDL_Keymod.SDL_KMOD_NUM), 0x91 => Has((uint)SDL_Keymod.SDL_KMOD_SCROLL), _ => false };
        return (short)((IsDown(key, _modifiers) ? -0x8000 : 0) | (on ? 1 : 0));
    }

    public short GetAsyncKeyState(int key) => IsDown(key, window.Modifiers) ? short.MinValue : (short)0;

    private bool IsDown(int key, SDL_Keymod modifiers)
    {
        uint now = (uint)modifiers;
        bool altGr = (now & (uint)SDL_Keymod.SDL_KMOD_MODE) != 0;      // control and alt, on Windows
        return key switch
        {
            1 or 2 or 4 => (_buttons & (uint)key) != 0,
            0x10 => (now & SDL_KMOD_SHIFT) != 0,
            0x11 => altGr || (now & SDL_KMOD_CTRL) != 0,
            0x12 => altGr || (now & SDL_KMOD_ALT) != 0,
            _ => (uint)key < 0x100 && _down[key] != 0,
        };
    }

    /// <summary>0: SDL's left button is the one the player has chosen for it already.</summary>
    public int GetSwapButton() => 0;

    public int ShowCursor(bool show)
    {
        bool before = PointerShows;
        _shown += show ? 1 : -1;
        if (PointerShows != before) window.ShowPointer(!before);
        return _shown;
    }

    // One place says whether the system's pointer is seen: where the game shows it, and over a page.
    private bool PointerShows => _shown >= 0 || _page;

    /// <summary>Not in the original client: the pointer is a page's from now on, or the game's again. The counter of the game is its own.</summary>
    public void ShowOverPage(bool over)
    {
        bool before = PointerShows;
        _page = over;
        if (PointerShows != before) window.ShowPointer(!before);
    }

    public void SetCapture() { }
    public void ReleaseCapture() { }
    public void PostQuitMessage() => QuitPosted = true;
}
