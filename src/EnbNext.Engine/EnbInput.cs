using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The user32 calls of retail's input module (app\input) on the game window g_mainWindowHandle (00BDAA7C): the
/// import pointers 00C44148..00C44258 it calls through. The host window implements it.</summary>
public interface IEnbInputHost
{
    /// <summary>GetForegroundWindow() == 00BDAA7C (0042EE90 IsGameWindowForeground).</summary>
    bool IsForeground();
    /// <summary>GetMessageTime().</summary>
    int GetMessageTime();
    /// <summary>GetMessagePos(): the screen x in the low word, y in the high word.</summary>
    uint GetMessagePos();
    /// <summary>GetTickCount().</summary>
    uint GetTickCount();
    /// <summary>GetCaretBlinkTime(): milliseconds (00C4426C; the text gadget 006AAD10).</summary>
    uint GetCaretBlinkTime();
    /// <summary>GetCursorPos.</summary>
    void GetCursorPos(out int x, out int y);
    /// <summary>SetCursorPos.</summary>
    void SetCursorPos(int x, int y);
    /// <summary>ScreenToClient(00BDAA7C).</summary>
    void ScreenToClient(ref int x, ref int y);
    /// <summary>ClientToScreen(00BDAA7C).</summary>
    void ClientToScreen(ref int x, ref int y);
    /// <summary>GetClientRect(00BDAA7C).</summary>
    void GetClientRect(out int left, out int top, out int right, out int bottom);
    /// <summary>GetKeyState: the state at the message being handled.</summary>
    short GetKeyState(int key);
    /// <summary>GetAsyncKeyState: the state now.</summary>
    short GetAsyncKeyState(int key);
    /// <summary>GetSystemMetrics(SM_SWAPBUTTON 0x17).</summary>
    int GetSwapButton();
    /// <summary>MapVirtualKeyA(key, 0) and ToAscii(key, scan code, keyState, buffer, 0): the count and the first
    /// character.</summary>
    int ToAscii(byte key, ReadOnlySpan<byte> keyState, out byte character);
    /// <summary>ShowCursor(show): the display counter.</summary>
    int ShowCursor(bool show);
    /// <summary>SetCapture(00BDAA7C).</summary>
    void SetCapture();
    /// <summary>ReleaseCapture().</summary>
    void ReleaseCapture();
    /// <summary>PostQuitMessage(0).</summary>
    void PostQuitMessage();
}

/// <summary>One input event (0x10 bytes; constructor 0042ED50: all 0).</summary>
public struct EnbInputEvent
{
    /// <summary>+0: the virtual key, or the mouse button (1 left, 2 right, 4 middle, 0x101 wheel up, 0x102 wheel down);
    /// 0x100 the numpad's Enter; 0 none.</summary>
    public ushort Key;
    /// <summary>+2: 0x100 shift, 0x200 control, 0x400 alt, 0x1000 released.</summary>
    public ushort Flags;
    /// <summary>+4: the cursor's x over the client area, 0..1.</summary>
    public float X;
    /// <summary>+8: y.</summary>
    public float Y;
    /// <summary>+0xC: GetMessageTime.</summary>
    public uint Time;
}

/// <summary>The input event queue's base class (vtable 00AE7184): a ring of events. Type: +0x14.</summary>
public class EnbInputEventQueue
{
    /// <summary>+4: 255 events (0xFF0 bytes).</summary>
    public readonly EnbInputEvent[] Events = new EnbInputEvent[0xFF];
    /// <summary>+8: the next event to read.</summary>
    public uint Read;
    /// <summary>+0xC: the next slot to write.</summary>
    public uint Write;
    /// <summary>+0x10: 0xFF.</summary>
    public uint Size = 0xFF;

    /// <summary>vt+4 = 0042F2F0(event): next = (+0xC + 1) % +0x10; next is +8 (full) -&gt; false, the event dropped; else
    /// the event stored at +0xC, +0xC = next, true.</summary>
    public virtual bool Put(ref EnbInputEvent e)
    {
        uint next = (Write + 1) % Size;
        if (next == Read) return false;
        Events[Write] = e;
        Write = next;
        return true;
    }
}

/// <summary>g_inputState's class (vtable 00AE7178, 0x420 bytes): the queue that gives a key's repeat and release the
/// modifiers of its press. Type: base +0x14.</summary>
public sealed class EnbInputState : EnbInputEventQueue
{
    /// <summary>+0x14: 0x103 dwords, by key: 0 up, else the flags of the press | 0x10000.</summary>
    public readonly uint[] Down = new uint[0x103];

    /// <summary>Not in the original client: the presses somebody has heard and whose release nobody has heard yet, by key: the flags of the press | 0x10000; and where the mouse was last seen with one of them held (<see cref="EnbInputHandlers.Settle"/>).</summary>
    private readonly uint[] _heard = new uint[0x103];
    private int _held;
    internal float HeldX, HeldY;

    internal bool AnyHeld => _held != 0;
    internal bool IsHeld(int key) => (uint)key < (uint)_heard.Length && _heard[key] != 0;

    /// <summary>The event goes to somebody now.</summary>
    internal void Hear(in EnbInputEvent e)
    {
        if (e.Key == 0 || e.Key is 0x101 or 0x102 || e.Key >= _heard.Length) return;
        bool held = _heard[e.Key] != 0;
        if ((e.Flags & 0x1000) != 0)
        {
            if (held) _held--;
            _heard[e.Key] = 0;
            return;
        }

        if (!held) _held++;
        _heard[e.Key] = e.Flags | 0x10000u;
        (HeldX, HeldY) = (e.X, e.Y);
    }

    internal EnbInputEvent ReleaseOf(int key, float x, float y) => new() { Key = (ushort)key, Flags = (ushort)(_heard[key] | 0x1000), X = x, Y = y, Time = EnbInputHandlers.Host?.GetTickCount() ?? 0 };

    /// <summary>The next one; true: it does not stand in the queue. A button does not repeat: pressed again without a release between, that release comes first, where the mouse was last seen with the button held.</summary>
    internal bool Next(out EnbInputEvent e)
    {
        e = Events[Read];
        if (e.Key is not (1 or 2 or 4) || (e.Flags & 0x1000) != 0 || !IsHeld(e.Key)) return false;
        e = ReleaseOf(e.Key, HeldX, HeldY);
        return true;
    }

    /// <summary>What waits goes, but for the releases of what somebody has heard pressed.</summary>
    internal void Empty()
    {
        // They move to the front of what waited, each once.
        uint end = Read;
        for (uint at = Read; at != Write; at = (at + 1) % Size)
        {
            var e = Events[at];
            if ((e.Flags & 0x1000) == 0 || !IsHeld(e.Key)) continue;
            bool twice = false;
            for (uint i = Read; i != end; i = (i + 1) % Size) twice |= Events[i].Key == e.Key;
            if (twice) continue;
            Events[end] = e;
            end = (end + 1) % Size;
        }

        if (end == Read) end = Read = 0;
        Write = end;
    }

    /// <summary>vt+4 = 0042EEC0(event): key below 0x40C (retail tests the table's size in bytes; no key above 0x102 is
    /// ever sent): held down (0x10000) -&gt; the event's flags become the press's, for a release (0x1000) | 0x1000 and the
    /// entry 0; not held and no release -&gt; the entry = flags | 0x10000. Then the base's queueing.</summary>
    public override bool Put(ref EnbInputEvent e)
    {
        if (e.Key < 0x40C)
        {
            uint held = Down[e.Key];
            if ((held & 0x10000) == 0x10000)
            {
                if ((e.Flags & 0x1000) == 0) e.Flags = (ushort)held;
                else
                {
                    e.Flags = (ushort)(held | 0x1000);
                    Down[e.Key] = 0;
                }
            }
            else if ((e.Flags & 0x1000) == 0) Down[e.Key] = (uint)e.Flags | 0x10000;
        }
        return base.Put(ref e);
    }
}

/// <summary>g_mouseHandler's class (vtable 00AE71A8: every slot but the destructor is __purecall 009CCD10).</summary>
public abstract class EnbMouseHandler
{
    /// <summary>vt+0(1): the destructor.</summary>
    public virtual void Destroy() { }
    /// <summary>vt+4: takes the mouse messages.</summary>
    public virtual void Acquire() { }
    /// <summary>vt+8: gives them back.</summary>
    public virtual void Unacquire() { }
    /// <summary>vt+0xC(x, y): the cursor in client pixels.</summary>
    public virtual void GetClientPosition(out int x, out int y) => x = y = 0;
    /// <summary>vt+0x10(x, y): the cursor position (0..1 of the client area, as 006CD180 scales it).</summary>
    public abstract void GetPosition(out float x, out float y);
    /// <summary>vt+0x18(x, y): moves the cursor, 0..1 of the client area.</summary>
    public virtual void SetPosition(float x, float y) { }
    // vt+0x1C (00431AA0 in 00AE7248): moves a cursor that left the client area back inside, called each time through
    // UpdateMouseInputIfActive 0042EDB0 (thunk 004118EC). Not ported: there is no mouse lock.
}

/// <summary>g_keyboardHandler's class (vtable 00AE7190: every slot but the destructor is __purecall).</summary>
public abstract class EnbKeyboardHandler
{
    /// <summary>vt+0(1): the destructor.</summary>
    public virtual void Destroy() { }
    /// <summary>vt+4: takes the keyboard messages.</summary>
    public virtual void Acquire() { }
    /// <summary>vt+8: gives them back.</summary>
    public virtual void Unacquire() { }
    /// <summary>vt+0xC(key, withModifiers): the key is down now (006CD6F0 asks (1, 0)).</summary>
    public abstract bool Query(int key, int withModifiers);
    /// <summary>vt+0x10(repeat): repeated key-down messages pass (typing) or not; the value before.</summary>
    public virtual bool SetRepeat(bool repeat) => false;
}

/// <summary>The DirectInput mouse of input.ini's DIRECTX_MOUSE (vtable 00AE7134): in this client.exe every slot is
/// empty.</summary>
public sealed class EnbDirectInputMouse : EnbMouseHandler
{
    /// <summary>0042F0F0: returns without writing (the caller's stack stays; 0 here).</summary>
    public override void GetPosition(out float x, out float y) => x = y = 0f;
}

/// <summary>The DirectInput keyboard of DIRECTX_KEYBOARD (vtable 00AE7160): every slot is empty.</summary>
public sealed class EnbDirectInputKeyboard : EnbKeyboardHandler
{
    /// <summary>0042EFD0: 0.</summary>
    public override bool Query(int key, int withModifiers) => false;
    /// <summary>0042EFF0: 0.</summary>
    public override bool SetRepeat(bool repeat) => false;
}

/// <summary>A window message handler (cdecl (message, wParam, lParam)): -1 passes the message on to
/// DefWindowProc.</summary>
public delegate int EnbWindowMessageHandler(uint message, uint wParam, int lParam);

/// <summary>The window message table 00BDAAD8 (the singly linked list class 00AE71E8 over the shared node pool; static
/// initialiser 0042F880).</summary>
public static class EnbWindowMessages
{
    /// <summary>One registration (8 bytes: +0 the message, +4 the handler).</summary>
    public sealed class Entry
    {
        /// <summary>+0</summary>
        public uint Message;
        /// <summary>+4</summary>
        public EnbWindowMessageHandler? Handler;
    }

    /// <summary>00BDAADC: the head.</summary>
    public static EnbBridgeMeshPoolNode? Head;
    /// <summary>00BDAAE0: the tail.</summary>
    public static EnbBridgeMeshPoolNode? Tail;

    /// <summary>0042F940(message, handler): a new entry in a pool node in front of the list.</summary>
    public static void Register(uint message, EnbWindowMessageHandler handler)
    {
        var entry = new Entry { Handler = handler, Message = message };
        var node = EnbBridgeMeshPoolNode.Allocate();
        node.Value4 = entry;
        node.Next0 = null;
        node.Next0 = Head;
        Head = node;
        if (Tail is null) Tail = node;
    }

    /// <summary>0042FAC0(message, handler): the first entry with both unlinked, its node back to the pool, the entry
    /// freed; none: nothing.</summary>
    public static void Unregister(uint message, EnbWindowMessageHandler handler)
    {
        EnbBridgeMeshPoolNode? before = null;
        for (var node = Head; node is not null; before = node, node = node.Next0)
        {
            var entry = (Entry)node.Value4!;
            if (entry.Message != message || entry.Handler != handler) continue;
            if (before is null)
            {
                Head = node.Next0;
                if (Head is null) Tail = null;
            }
            else
            {
                before.Next0 = node.Next0;
                if (node == Tail) Tail = before;
            }
            EnbBridgeMeshPoolNode.Free(node);
            return;
        }
    }

    /// <summary>0042FBA0(message, wParam, lParam), from the window procedure 00431DF2: every handler of the message, the
    /// last registered first; the last one's answer, -1 with none.</summary>
    public static int Dispatch(uint message, uint wParam, int lParam)
    {
        int result = -1;
        for (var node = Head; node is not null; node = node.Next0)
        {
            var entry = (Entry)node.Value4!;
            if (entry.Message == message) result = entry.Handler!(message, wParam, lParam);
        }
        return result;
    }
}

/// <summary>The input handlers the interface reads directly, and the functions of app\input\input.cpp over them:
/// g_inputState (00BDA968), g_keyboardHandler (00BDAA70) and g_mouseHandler (00BDAA74); retail dereferences the
/// globals plainly.</summary>
public static class EnbInputHandlers
{
    /// <summary>00BDAA70: g_keyboardHandler.</summary>
    public static EnbKeyboardHandler? Keyboard;
    /// <summary>00BDAA74: g_mouseHandler.</summary>
    public static EnbMouseHandler? Mouse;
    /// <summary>00BDA968: g_inputState.</summary>
    public static EnbInputState? State;
    /// <summary>g_mainWindowHandle 00BDAA7C with the calls made on it.</summary>
    public static IEnbInputHost? Host;
    /// <summary>00BDAA80: TrackMouseCounter, the mouse trackers that hold a button (0 or 1).</summary>
    public static int TrackMouseCounter;
    /// <summary>00BDAA84: KeyRepeatCount, how many want repeated keys.</summary>
    public static int KeyRepeatCount;
    /// <summary>ReportFailIfTriggered 00402C3E / ReportAssertionFailure 0040AA51.</summary>
    public static Action<uint, uint, int> ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
    /// <summary>ReportAssertionFailure 0040AA51.</summary>
    public static Action<uint, uint, int> ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;

    /// <summary>00BDA96C: the key state array 0042EB80 gives ToAscii (0x103 bytes).</summary>
    private static readonly byte[] s_keyState = new byte[0x103];
    private static readonly EnbWindowMessageHandler s_destroy = OnDestroy;

    /// <summary>0042E4A0(window) (thunk 00408B3E, called at start-up from 00527198): "..\data\input.ini" (00B6E998), its
    /// [INPUT] SETTINGS section name (0x104 bytes); the input state; the keyboard and the mouse, each the DirectInput
    /// class when that section's DIRECTX_KEYBOARD / DIRECTX_MOUSE is true (default false), else the window message one;
    /// DIRECTX_JOYSTICK read and unused (g_joystickHandler: one byte that nothing reads); the ToAscii key state
    /// cleared; WM_DESTROY -&gt; 0042E390; KeyRepeatCount = 1 and the keyboard's repeat on.</summary>
    public static void Initialize(IEnbInputHost window, IEnbFileFactory files)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "..\\data\\input.ini");
        Span<byte> settings = stackalloc byte[0x104];
        ini.GetString("INPUT"u8, "SETTINGS"u8, ""u8, settings);
        ReadOnlySpan<byte> section = settings[..EnbIniClass.StrLen(settings)];
        Host = window;
        State = new EnbInputState();
        Keyboard = ini.GetBool(section, "DIRECTX_KEYBOARD"u8, false) ? new EnbDirectInputKeyboard() : new EnbWin32Keyboard(State);
        Mouse = ini.GetBool(section, "DIRECTX_MOUSE"u8, false) ? new EnbDirectInputMouse() : new EnbWin32Mouse(State);
        ini.GetBool(section, "DIRECTX_JOYSTICK"u8, false);
        s_keyState.AsSpan().Clear();
        EnbWindowMessages.Register(2, s_destroy);
        KeyRepeatCount = 1;
        Keyboard.SetRepeat(true);
    }

    /// <summary>0042E7B0 (thunk 0041484E): WM_DESTROY's handler back, the state, the keyboard and the mouse destroyed.
    /// Retail leaves the globals as they are.</summary>
    public static void Shutdown()
    {
        EnbWindowMessages.Unregister(2, s_destroy);
        Keyboard?.Destroy();
        Mouse?.Destroy();
    }

    /// <summary>0042E390: PostQuitMessage(0); -1.</summary>
    private static int OnDestroy(uint message, uint wParam, int lParam)
    {
        Host!.PostQuitMessage();
        return -1;
    }

    /// <summary>0042E8A0(event): the next event taken from the queue. While no tracker holds the mouse
    /// (TrackMouseCounter below 1) it waits for one. With a tracker and an empty queue: key 0, flags 0, the cursor's
    /// place now and GetTickCount.</summary>
    public static void GetEvent(out EnbInputEvent e)
    {
        var state = State!;
        e = default;
        if (TrackMouseCounter < 1)
        {
            do
            {
                if (state.Read != state.Write) break;
                e = default;
            } while (TrackMouseCounter < 1);
        }
        else if (state.Read == state.Write)
        {
            Mouse!.GetPosition(out e.X, out e.Y);
            e.Time = Host!.GetTickCount();
            return;
        }
        if (state.Read == state.Write) return;
        if (!state.Next(out e)) state.Read = (state.Read + 1) % state.Size;
        state.Hear(in e);
    }

    /// <summary>0042EA80(event): the next event without taking it, true; an empty queue: all 0, and true when a tracker
    /// holds the mouse.</summary>
    public static bool PeekEvent(out EnbInputEvent e)
    {
        var state = State!;
        if (state.Read != state.Write)
        {
            state.Next(out e);
            return true;
        }
        e = default;
        return TrackMouseCounter > 0;
    }

    /// <summary>0042EB20 (thunk 0040975F): the queue emptied, TrackMouseCounter 0. Not as in retail: the release of what somebody has heard pressed stays, for whoever holds the button or the key waits for it.</summary>
    public static void Flush()
    {
        State!.Empty();
        TrackMouseCounter = 0;
    }

    /// <summary>Not in the original client: the one rule for all who wait for a release (a window that is moved, an item, a slider, a map, a list, a small menu that was closed, a gadget of the client's): it always comes. Before the queue is read: a button of the mouse, or Escape, that somebody has
    /// heard pressed and that is up with nothing left in the queue has lost its release, wherever that was; it is let go now, where the mouse is.</summary>
    internal static void Settle()
    {
        if (State is not { AnyHeld: true } state || state.Read != state.Write || Keyboard is not { } keyboard || Mouse is not { } mouse) return;
        mouse.GetPosition(out float x, out float y);
        foreach (int key in (ReadOnlySpan<int>)[1, 2, 4, 0x1B])
        {
            if (!state.IsHeld(key) || keyboard.Query(key, 0)) continue;
            var e = state.ReleaseOf(key, x, y);
            state.Put(ref e);
        }

        (state.HeldX, state.HeldY) = (x, y);
    }

    /// <summary>0042EB50(event): g_inputState's vt+4.</summary>
    public static void PutEvent(ref EnbInputEvent e) => State!.Put(ref e);

    /// <summary>0042EB80(event): a release -&gt; 0. The character of the key with its shift, control and alt (0x80 at
    /// VK_SHIFT, VK_CONTROL and VK_MENU of the key state while ToAscii runs); 0 unless ToAscii gives exactly one.</summary>
    public static byte ToCharacter(in EnbInputEvent e)
    {
        if ((e.Flags & 0x1000) != 0) return 0;
        if ((e.Flags & 0x100) != 0) s_keyState[0x10] = 0x80;
        if ((e.Flags & 0x200) != 0) s_keyState[0x11] = 0x80;
        if ((e.Flags & 0x400) != 0) s_keyState[0x12] = 0x80;
        int count = Host!.ToAscii((byte)e.Key, s_keyState, out byte character);
        if ((e.Flags & 0x100) != 0) s_keyState[0x10] = 0;
        if ((e.Flags & 0x200) != 0) s_keyState[0x11] = 0;
        if ((e.Flags & 0x400) != 0) s_keyState[0x12] = 0;
        return count == 1 ? character : (byte)0;
    }

    /// <summary>0042EC60(key, withModifiers) (cdecl): g_keyboardHandler's vt+0xC, its byte result.</summary>
    public static bool KeyboardQuery(int key, int withModifiers) => Keyboard!.Query(key, withModifiers);

    /// <summary>0042EC90: the x of vt+0x10.</summary>
    public static float GetMouseX()
    {
        Mouse!.GetPosition(out float x, out _);
        return x;
    }

    /// <summary>0042ECC0: the y of vt+0x10.</summary>
    public static float GetMouseY()
    {
        Mouse!.GetPosition(out _, out float y);
        return y;
    }

    /// <summary>0042ECF0(x, y) (cdecl): g_mouseHandler's vt+0x10(x, y).</summary>
    public static void GetMousePosition(out float x, out float y) => Mouse!.GetPosition(out x, out y);

    /// <summary>0042ED20(x, y): vt+0x18.</summary>
    public static void SetMousePosition(float x, float y) => Mouse!.SetPosition(x, y);

    /// <summary>0042ED80: vt+0x18(0.5f, 0.5f).</summary>
    public static void CentreMouse() => Mouse!.SetPosition(0.5f, 0.5f);

    /// <summary>0042EE00(on): on: KeyRepeatCount + 1 and the keyboard's vt+0x10(on). Off: KeyRepeatCount - 1; above 0
    /// -&gt; false; not 0 -&gt; reported (00B6E9B0, line 0x12A) and 0; then vt+0x10(off).</summary>
    public static bool SetKeyRepeat(bool on)
    {
        if (on)
        {
            KeyRepeatCount++;
            return Keyboard!.SetRepeat(true);
        }
        KeyRepeatCount--;
        if (KeyRepeatCount > 0) return false;
        if (KeyRepeatCount != 0)
        {
            ReportFailIfTriggered(0x00B6E9B0, 0x00B6E9C4, 0x12A);
            KeyRepeatCount = 0;
        }
        return Keyboard!.SetRepeat(false);
    }

    /// <summary>The message position in client pixels over (width - 1, height - 1), clamped to 0..1, as 004307A0 and
    /// 004314C0 both compute it (FILD, FIDIV, FSTP float; below 0 or unordered -&gt; 0, above 1 -&gt; 1).</summary>
    internal static void Normalize(int x, int y, out float nx, out float ny)
    {
        Host!.GetClientRect(out int left, out int top, out int right, out int bottom);
        nx = Clamp01((float)x / (float)(right - left - 1));
        ny = Clamp01((float)y / (float)(bottom - top - 1));
    }

    private static float Clamp01(float v) => !(v >= 0f) ? 0f : v > 1f ? 1f : v;
}
