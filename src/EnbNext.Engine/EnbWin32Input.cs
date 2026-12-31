using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The keyboard over window messages (app\input\w32kbd.cpp, vtable 00AE7228; constructor 00430490).</summary>
public sealed class EnbWin32Keyboard : EnbKeyboardHandler
{
    /// <summary>g_keyboardEventSink.</summary>
    private static EnbInputEventQueue? s_sink;
    /// <summary>00BDAAE8 (0x103 bytes, made once: 00BDABF0): 1 a letter key (Caps Lock turns it), 2 a key of the
    /// numeric pad's second meaning (0x21..0x28, 0x2D, 0x2E: Num Lock), else 0.</summary>
    private static byte[]? s_keyClass;
    /// <summary>00B6EA58 (1 in the image): repeated key-down messages pass (typing). 0: they do not, and the
    /// numeric pad's keys are told from the others.</summary>
    private static bool s_repeat = true;
    private static readonly EnbWindowMessageHandler s_onKey = OnKey;

    /// <summary>00430490(sink): the key classes (keys below 0xFF: isalpha 00A26285 and isupper 00A262B3 give 'A'..'Z' in
    /// the C locale) and the four messages.</summary>
    public EnbWin32Keyboard(EnbInputEventQueue sink)
    {
        s_sink = sink;
        if (s_keyClass is null)
        {
            var c = new byte[0x103];
            for (int key = 0; key < 0xFF; key++)
            {
                if (key is >= 0x21 and <= 0x28 or 0x2D or 0x2E) c[key] = 2;
                else if (key is >= 'A' and <= 'Z') c[key] = 1;
            }
            s_keyClass = c;
        }
        Acquire();
    }

    /// <summary>vt+0 = 00430600 -&gt; 00430630.</summary>
    public override void Destroy() => Unacquire();

    /// <summary>vt+4 = 00430700: WM_KEYDOWN, WM_KEYUP, WM_SYSKEYDOWN, WM_SYSKEYUP.</summary>
    public override void Acquire()
    {
        EnbWindowMessages.Register(0x100, s_onKey);
        EnbWindowMessages.Register(0x101, s_onKey);
        EnbWindowMessages.Register(0x104, s_onKey);
        EnbWindowMessages.Register(0x105, s_onKey);
    }

    /// <summary>vt+8 = 00430750.</summary>
    public override void Unacquire()
    {
        EnbWindowMessages.Unregister(0x100, s_onKey);
        EnbWindowMessages.Unregister(0x101, s_onKey);
        EnbWindowMessages.Unregister(0x104, s_onKey);
        EnbWindowMessages.Unregister(0x105, s_onKey);
    }

    /// <summary>vt+0xC = 00430CA0(key, withModifiers) (words): the window not in front -&gt; false. The buttons 1 and 2
    /// change places when SM_SWAPBUTTON is 1. withModifiers: GetAsyncKeyState of shift, control and alt must each be not
    /// 0 as well. The key's state without its lowest bit (pressed since the last call) is not 0.</summary>
    public override bool Query(int key, int withModifiers)
    {
        var host = EnbInputHandlers.Host!;
        if (!host.IsForeground()) return false;
        ushort k = (ushort)key;
        if ((k == 1 || k == 2) && host.GetSwapButton() == 1) k = (ushort)(k == 1 ? 2 : 1);
        int shift = 1, control = 1, alt = 1;
        if ((ushort)withModifiers != 0)
        {
            shift = host.GetAsyncKeyState(0x10);
            control = host.GetAsyncKeyState(0x11);
            alt = host.GetAsyncKeyState(0x12);
        }
        int state = host.GetAsyncKeyState(k) & ~1;
        return shift != 0 && control != 0 && alt != 0 && state != 0;
    }

    /// <summary>vt+0x10 = 004306D0(repeat): 00B6EA58 = it; the value before.</summary>
    public override bool SetRepeat(bool repeat)
    {
        bool before = s_repeat;
        s_repeat = repeat;
        return before;
    }

    /// <summary>DispatchKeyboardInputEvent 004307A0(message, wParam, lParam), 0 always: nothing with the window not in
    /// front, for a repeat (bit 30, not a release) while repeats are off, or for the Windows keys 0x5B, 0x5C (logged,
    /// line 0x7C). The event: the message's place over the client area (the words of GetMessagePos signed), its time;
    /// shift, or Caps Lock on a letter while typing, 0x100; control 0x200; alt 0x400; a release (bit 31) 0x1000. With
    /// repeats off a key of the numeric pad (bit 24 clear) takes its VK_NUMPAD code, 0x100 with Num Lock on for one of
    /// class 2, and the pad's Enter (bit 24 set) is 0x100. Then the sink's vt+4 and the log (line 0x10E).</summary>
    private static int OnKey(uint message, uint wParam, int lParam)
    {
        var host = EnbInputHandlers.Host!;
        if (!host.IsForeground()) return 0;
        if (!s_repeat && (lParam & 0x40000000) != 0 && lParam >= 0) return 0;
        if (wParam is > 0x5A and < 0x5D)
        {
            EnbRetailReport.LogInfoMessage(0x00B6EA94, 0x00BDA908, 0x00B6EA9C, 0x7C, 0x00B6EAC8, wParam);
            return 0;
        }
        int time = host.GetMessageTime();
        uint pos = host.GetMessagePos();
        int x = (short)pos, y = (short)(pos >> 16);
        host.ScreenToClient(ref x, ref y);
        EnbInputHandlers.Normalize(x, y, out float nx, out float ny);
        bool pad = !s_repeat;
        bool shift = host.GetKeyState(0x10) < 0;
        bool control = host.GetKeyState(0x11) < 0;
        bool alt = host.GetKeyState(0x12) < 0;
        int k = (int)(wParam & 0xFFFF);
        bool caps = (host.GetKeyState(0x14) & 1) != 0 && s_keyClass![k] == 1;
        bool num = (host.GetKeyState(0x90) & 1) != 0 && s_keyClass![k] == 2;
        int flags = shift || (caps && !pad) ? 0x100 : 0;
        if (control) flags |= 0x200;
        if (alt) flags |= 0x400;
        if (lParam < 0) flags |= 0x1000;
        else if ((lParam & 0x40000000) != 0 && EnbClipboard.Host is not null && EnbClipboard.IsPaste(k, flags)) return 0; // Not in the original client: a held Ctrl+V pastes once
        if (pad)
        {
            if (((lParam >> 24) & 1) == 0)
            {
                k = k switch
                {
                    0x0C => 0x65,
                    0x21 => 0x69,
                    0x22 => 0x63,
                    0x23 => 0x61,
                    0x24 => 0x67,
                    0x25 => 0x64,
                    0x26 => 0x68,
                    0x27 => 0x66,
                    0x28 => 0x62,
                    0x2D => 0x60,
                    0x2E => 0x6E,
                    _ => k,
                };
                if (num) flags |= 0x100;
            }
            else if (k == 0x0D) k = 0x100;
        }
        EnbInputEvent e;
        e.Key = (ushort)k;
        e.Flags = (ushort)flags;
        e.X = nx;
        e.Y = ny;
        e.Time = (uint)time;
        s_sink!.Put(ref e);
        EnbRetailReport.LogInfoMessage(0x00B6EA94, 0x00BDA908, 0x00B6EA9C, 0x10E, 0x00B6EA5C, wParam);
        return 0;
    }
}

/// <summary>The mouse over window messages (app\input\w32mouse.cpp, vtable 00AE7248; constructor 00430D90). Its
/// DebugLogInfo lines ("ShowCursor FALSE, returned %d" and the like) are not ported.</summary>
public sealed class EnbWin32Mouse : EnbMouseHandler
{
    /// <summary>g_mouseEventSink.</summary>
    private static EnbInputEventQueue? s_sink;
    /// <summary>00BDAACC: the one mouse.</summary>
    public static EnbWin32Mouse? Instance;
    /// <summary>g_cursorVisible.</summary>
    public static bool CursorVisible;
    /// <summary>00BDAC30: the wheel movement not yet sent, in units of 1 / 120 notch.</summary>
    private static int s_wheel;
    private static readonly EnbWindowMessageHandler s_onButton = OnButton, s_onMove = OnMove, s_onActivate = OnActivateApp;
    /// <summary>The button messages in the order 00430F50 and 004310E0 name them: client area, then the same for the
    /// frame (0xA1..), then the wheel.</summary>
    private static ReadOnlySpan<ushort> ButtonMessages =>
    [
        0x201, 0x203, 0x202, 0x204, 0x206, 0x205, 0x207, 0x209, 0x208,
        0xA1, 0xA3, 0xA2, 0xA4, 0xA6, 0xA5, 0xA7, 0xA9, 0xA8, 0x20A,
    ];

    /// <summary>00430D90(sink): a second mouse is reported ("Mouse == NULL" 00B6EB08, line 0x25) and takes over; its
    /// messages; ShowCursor(0), the cursor not visible.</summary>
    public EnbWin32Mouse(EnbInputEventQueue sink)
    {
        s_sink = sink;
        if (Instance is not null) EnbInputHandlers.ReportAssertionFailure(0x00B6EB08, 0x00B6EB18, 0x25);
        Instance = this;
        Acquire();
        EnbInputHandlers.Host!.ShowCursor(false);
        CursorVisible = false;
    }

    /// <summary>vt+0 = 00430EB0 -&gt; 00430EE0: the messages back, 00BDAACC = 0.</summary>
    public override void Destroy()
    {
        Unacquire();
        Instance = null;
    }

    /// <summary>vt+4 = 00430F50: the buttons and the wheel, WM_MOVE (3), WM_ACTIVATEAPP (0x1C).</summary>
    public override void Acquire()
    {
        foreach (ushort message in ButtonMessages) EnbWindowMessages.Register(message, s_onButton);
        EnbWindowMessages.Register(3, s_onMove);
        EnbWindowMessages.Register(0x1C, s_onActivate);
    }

    /// <summary>vt+8 = 004310E0.</summary>
    public override void Unacquire()
    {
        foreach (ushort message in ButtonMessages) EnbWindowMessages.Unregister(message, s_onButton);
        EnbWindowMessages.Unregister(3, s_onMove);
        EnbWindowMessages.Unregister(0x1C, s_onActivate);
    }

    /// <summary>vt+0xC = 00431900(x, y): GetCursorPos, ScreenToClient.</summary>
    public override void GetClientPosition(out int x, out int y)
    {
        var host = EnbInputHandlers.Host!;
        host.GetCursorPos(out x, out y);
        host.ScreenToClient(ref x, ref y);
    }

    /// <summary>vt+0x10 = 00431950(x, y): the client position over (width - 1, height - 1), clamped to 0..1.</summary>
    public override void GetPosition(out float x, out float y)
    {
        GetClientPosition(out int cx, out int cy);
        EnbInputHandlers.Normalize(cx, cy, out x, out y);
    }

    /// <summary>vt+0x18 = 00431B70(x, y): the width * x + left and the height * y + top (FILD, FMUL float, FIADD at
    /// 24 bits, __ftol), then as vt+0x14.</summary>
    public override void SetPosition(float x, float y)
    {
        var host = EnbInputHandlers.Host!;
        host.GetClientRect(out int left, out int top, out int right, out int bottom);
        int cx = (int)EnbX87.Ftol((float)((float)(right - left) * x) + (float)left);
        int cy = (int)EnbX87.Ftol((float)((float)(bottom - top) * y) + (float)top);
        host.ClientToScreen(ref cx, ref cy);
        host.SetCursorPos(cx, cy);
    }

    /// <summary>DispatchMouseInputEvent 004314C0(button, released), 0: nothing with the window not in front; else the
    /// event of the button at the message's place (the words of GetMessagePos unsigned) and time, with shift 0x100,
    /// control 0x200, alt 0x400 (GetKeyState's high bit) and 0x1000 for a release, to the sink's vt+4.</summary>
    private static int Send(ushort button, bool released)
    {
        var host = EnbInputHandlers.Host!;
        if (!host.IsForeground()) return 0;
        int flags = released ? 0x1000 : 0;
        int time = host.GetMessageTime();
        uint pos = host.GetMessagePos();
        int x = (int)(pos & 0xFFFF), y = (int)(pos >> 16);
        host.ScreenToClient(ref x, ref y);
        EnbInputEvent e;
        EnbInputHandlers.Normalize(x, y, out e.X, out e.Y);
        if (host.GetKeyState(0x10) < 0) flags |= 0x100;
        if (host.GetKeyState(0x11) < 0) flags |= 0x200;
        if (host.GetKeyState(0x12) < 0) flags |= 0x400;
        e.Key = button;
        e.Flags = (ushort)flags;
        e.Time = (uint)time;
        s_sink!.Put(ref e);
        return 0;
    }

    /// <summary>004316A0(message, wParam): nothing (0) with the window not in front. A button down or up; a double click
    /// sends down and up; each clears the wheel rest. The wheel adds the high word of wParam and sends 0x101 for every
    /// 0x78 up, 0x102 for every 0x78 down.</summary>
    private static int OnButton(uint message, uint wParam, int lParam)
    {
        if (!EnbInputHandlers.Host!.IsForeground()) return 0;
        int result;
        switch (message)
        {
            case 0x201 or 0xA1: result = Send(1, false); break;
            case 0x202 or 0xA2: result = Send(1, true); break;
            case 0x203 or 0xA3:
                Send(1, false);
                result = Send(1, true);
                break;
            case 0x204 or 0xA4: result = Send(2, false); break;
            case 0x205 or 0xA5: result = Send(2, true); break;
            case 0x206 or 0xA6:
                Send(2, false);
                result = Send(2, true);
                break;
            case 0x207 or 0xA7: result = Send(4, false); break;
            case 0x208 or 0xA8: result = Send(4, true); break;
            case 0x209 or 0xA9:
                Send(4, false);
                result = Send(4, true);
                break;
            case 0x20A:
                s_wheel += (int)wParam >> 16;
                while (s_wheel > 0x77)
                {
                    s_wheel -= 0x78;
                    Send(0x101, false);
                }
                while (s_wheel < -0x77)
                {
                    s_wheel += 0x78;
                    Send(0x102, false);
                }
                return 0;
            default: result = -1; break;
        }
        s_wheel = 0;
        return result;
    }

    /// <summary>00431470: -1.</summary>
    private static int OnMove(uint message, uint wParam, int lParam) => -1;

    /// <summary>SetExclusiveMouseMode 004312C0(message, active), -1: not active: ReleaseCapture and the cursor shown
    /// when it was not; active: SetCapture and the cursor hidden when it was shown.</summary>
    private static int OnActivateApp(uint message, uint active, int lParam)
    {
        var host = EnbInputHandlers.Host!;
        if (active == 0)
        {
            host.ReleaseCapture();
            if (CursorVisible) return -1;
            host.ShowCursor(true);
            CursorVisible = true;
        }
        else
        {
            host.SetCapture();
            if (!CursorVisible) return -1;
            host.ShowCursor(false);
            CursorVisible = false;
        }
        return -1;
    }
}

/// <summary>The mouse tracker of app\input\input.h (vtable 00AE71D0, constructor 0042F360): follows one button and tells
/// a click from a drag. 0042F3A0..0042F6F2. Type: +0x24.</summary>
public abstract class EnbMouseTracker
{
    /// <summary>+4: the button.</summary>
    public ushort Button;
    /// <summary>+8: 0 idle, 1 pressed, 2 held longer than +0x1C, 3 pressed again, 4 dragging.</summary>
    public int State;
    /// <summary>+0xC: the press is this tracker's.</summary>
    public bool Pressed;
    /// <summary>+0x10: the place of the press.</summary>
    public float X, Y;
    /// <summary>+0x18: the drag distance squared.</summary>
    public float DragDistanceSquared;
    /// <summary>+0x1C: the longest click, in milliseconds.</summary>
    public uint ClickTime;
    /// <summary>+0x20: the time of the press.</summary>
    public uint PressTime;

    /// <summary>0042F360(button, dragDistance, clickTime).</summary>
    protected EnbMouseTracker(ushort button, float dragDistance, uint clickTime)
    {
        Button = button;
        DragDistanceSquared = dragDistance * dragDistance;
        State = 0;
        Pressed = false;
        ClickTime = clickTime;
    }

    /// <summary>vt+0 (0042F7E0: nothing): the button went down at (x, y).</summary>
    protected virtual void OnPress(float x, float y) { }
    /// <summary>vt+4 (0042F800: nothing): a second press within the click time, at the first press's place.</summary>
    protected virtual void OnDoubleClick(float x, float y) { }
    /// <summary>vt+8 (0042F820: nothing): a drag begins at the press's place.</summary>
    protected virtual void OnDragStart(float x, float y) { }
    /// <summary>vt+0xC (0042F840: nothing): the drag's rectangle, low corner and high corner.</summary>
    protected virtual void OnDrag(float x0, float y0, float x1, float y1) { }
    /// <summary>vt+0x10 (0042F860: nothing): the drag ended with this rectangle.</summary>
    protected virtual void OnDragEnd(float x0, float y0, float x1, float y1) { }

    /// <summary>0042F3A0(event): another key while idle -&gt; false. The tracker's own press or release (any flag set) or,
    /// for another key, a movement; true when the event was the tracker's button.</summary>
    public bool Handle(in EnbInputEvent e)
    {
        bool mine = e.Key == Button;
        if (!mine && State == 0) return false;
        float x = e.X, y = e.Y;
        if (!mine) Move(x, y, e.Time);
        else if (e.Flags != 0) Release(x, y, e.Time);
        else if (State == 0)
        {
            State = 1;
            PressTime = e.Time;
            X = x;
            Y = y;
            Count(1);
            OnPress(x, y);
            Pressed = true;
        }
        else
        {
            State = 3;
            Pressed = true;
        }
        return mine;
    }

    private void Release(float x, float y, uint time)
    {
        switch (State)
        {
            case 2:
                Count(-1);
                State = 0;
                break;
            case 3:
                State = 0;
                if (time - PressTime < ClickTime) OnDoubleClick(X, Y);
                Count(-1);
                break;
            case 4:
                float x0 = X, y0 = Y;
                if (x0 > x) (x0, x) = (x, x0);
                if (y0 > y) (y0, y) = (y, y0);
                State = 0;
                Count(-1);
                OnDragEnd(x0, y0, x, y);
                break;
        }
        Pressed = false;
    }

    private void Move(float x, float y, uint time)
    {
        int state = State;
        if (state == 1)
        {
            if (time - PressTime > ClickTime)
            {
                State = 2;
                return;
            }
        }
        else if (state is not (2 or 4)) return;
        if (!Pressed)
        {
            if (state != 2) return;
            Count(-1);
            State = 0;
            return;
        }
        float dx = x - X, dy = y - Y;
        if (!((float)((float)(dy * dy) + (float)(dx * dx)) > DragDistanceSquared)) return;
        if (state != 4)
        {
            OnDragStart(X, Y);
            State = 4;
        }
        float x0 = X, y0 = Y;
        if (x0 > x) (x0, x) = (x, x0);
        if (y0 > y) (y0, y) = (y, y0);
        OnDrag(x0, y0, x, y);
    }

    /// <summary>TrackMouseCounter (00BDAA80) + step; outside 0..1 reported (00B6E9F0, line 0xAE).</summary>
    private static void Count(int step)
    {
        EnbInputHandlers.TrackMouseCounter += step;
        if (EnbInputHandlers.TrackMouseCounter is < 0 or > 1)
            EnbInputHandlers.ReportAssertionFailure(0x00B6E9F0, 0x00B6EA30, 0xAE);
    }
}
