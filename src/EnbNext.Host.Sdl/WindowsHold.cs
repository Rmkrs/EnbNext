using System.Diagnostics;
using System.Runtime.InteropServices;
using SDL;

namespace EnbNext.Host.Sdl;

/// <summary>Windows moves and sizes a window, and shows its menu, in loops of its own: whoever hands it the click on the title gets nothing back until the player lets go, and the game would stand still. (A button that is held on the title, the edges or the three buttons, the right one too; the
/// menu, by the right button, the icon or Alt and Space.) Each of these loops takes what another thread sends to a window of this thread. So there is a small one that nobody sees, and when a question for the messages takes long and one of these loops is why, a turn of the game is asked for by it, again
/// and again, until the loop is over. What Windows does with its window stays Windows' own.</summary>
internal sealed unsafe partial class WindowsHold : IDisposable
{
    private const uint Asked = 0x401; // WM_USER + 1
    private const int LooksEach = 8, LongAfter = 12;

    private static readonly nint s_class = Register();
    [ThreadStatic] private static WindowsHold? s_mine;

    private readonly nint _window, _small;
    private readonly Action _turn;
    private readonly Thread _thread;
    private readonly AutoResetEvent _done = new(false);
    private long _since;
    private int _pending;
    private volatile bool _over;
    private uint _message;

    /// <param name="window">The window of the game, made by this thread.</param>
    /// <param name="turn">One turn, from inside such a loop: it may not ask for the messages of Windows again. It throws nothing.</param>
    public WindowsHold(nint window, Action turn)
    {
        (_window, _turn) = (window, turn);
        s_mine = this;
        _small = CreateWindowEx(0, s_class, null, 0, 0, 0, 0, 0, -3, 0, 0, 0); // HWND_MESSAGE: it is on no screen
        if (OperatingSystem.IsWindows()) SDL3.SDL_SetWindowsMessageHook(&Heard, 0);
        _thread = new Thread(Watch) { IsBackground = true, Name = "asks for turns while the window is held" };
        _thread.Start();
    }

    /// <summary>A turn is on its way from inside such a loop.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Round each question for the messages.</summary>
    public void Begin()
    {
        _message = 0;
        Volatile.Write(ref _since, Stopwatch.GetTimestamp());
    }

    public void End() => Volatile.Write(ref _since, 0);

    private void Watch()
    {
        while (!_over)
        {
            long since = Volatile.Read(ref _since);
            if (since == 0 || Stopwatch.GetElapsedTime(since).TotalMilliseconds < LongAfter)
            {
                Thread.Sleep(LooksEach);
                continue;
            }

            if (Interlocked.Exchange(ref _pending, 1) == 0) _ = SendNotifyMessage(_small, Asked, 0, 0);
            _done.WaitOne(100);
            Thread.Sleep(1); // the loop of Windows hears the mouse between two turns
        }
    }

    // On the window's thread, from whatever loop asks for messages.
    private void Ask()
    {
        Volatile.Write(ref _pending, 0);
        // Long for another reason, or over: the game has its turns by itself.
        if (!IsHeld && !_over && Volatile.Read(ref _since) != 0 && IsLoop())
        {
            IsHeld = true;
            try { _turn(); }
            finally { IsHeld = false; }
        }

        _done.Set();
    }

    // Moving, sizing or a menu says so itself; a button that is held on the frame does not, but it began with a message of the frame.
    private bool IsLoop() => IsTold() || _message is >= 0xA1 and <= 0xAD or 0x112 or 0x104 or 0x105 or 0x106;

    private static bool IsTold()
    {
        var info = new GuiThread { Size = (uint)sizeof(GuiThread) };
        return GetGUIThreadInfo(GetCurrentThreadId(), &info) != 0 && (info.Flags & 0x1E) != 0;
    }

    /// <summary>From a turn: moving, sizing and the menu end, as when another window comes in front; the client has to go on without them. To be asked again until it is over: a title that is held is no moving yet in its first half second, and to end it then keeps Windows in it for good. A button that is
    /// held ends with the player's hand alone.</summary>
    public void LetGo()
    {
        if (IsTold()) _ = SendMessage(_window, 0x1F, 0, 0); // WM_CANCELMODE
    }

    public void Dispose()
    {
        _over = true;
        _done.Set();
        _thread.Join(1000);
        if (OperatingSystem.IsWindows()) SDL3.SDL_SetWindowsMessageHook(null, 0);
        if (s_mine == this) s_mine = null;
        _ = DestroyWindow(_small);
        _done.Dispose();
    }

    // Each message that SDL is about to hand to the window.
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static SDLBool Heard(nint userdata, MSG* message)
    {
        if (s_mine is { } mine) mine._message = ((uint*)message)[2]; // behind the window's handle
        return true;
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nint w, nint l)
    {
        if (message != Asked || s_mine is not { } mine || window != mine._small) return DefWindowProc(window, message, w, l);
        mine.Ask();
        return 0;
    }

    private static nint Register()
    {
        fixed (char* name = "EnbNext.Hold")
        {
            var it = new WindowClass { Size = (uint)sizeof(WindowClass), Procedure = &Procedure, Module = GetModuleHandle(0), Name = name };
            return RegisterClassEx(&it);
        }
    }

    private struct WindowClass
    {
        public uint Size, Style;
        public delegate* unmanaged<nint, uint, nint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Module, Icon, Cursor, Background;
        public char* Menu, Name;
        public nint SmallIcon;
    }

    private struct GuiThread
    {
        public uint Size, Flags;
        public nint Active, Focus, Capture, Menu, Moves, Caret;
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW")] private static partial ushort RegisterClassEx(WindowClass* it);
    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW")] private static partial nint CreateWindowEx(uint more, nint type, char* title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint data);
    [LibraryImport("user32.dll")] private static partial int DestroyWindow(nint window);
    [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")] private static partial nint DefWindowProc(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll", EntryPoint = "SendNotifyMessageW")] private static partial int SendNotifyMessage(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")] private static partial nint SendMessage(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll")] private static partial int GetGUIThreadInfo(uint thread, GuiThread* info);
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")] private static partial nint GetModuleHandle(nint name);
}
