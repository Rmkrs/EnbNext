using System.Diagnostics;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Rendering.OpenGL;
using SDL;

namespace EnbNext.App;

/// <summary>What makes the pages and shows them: the browser that comes with Next (<see cref="EnbCefPages"/>), or one of a test.</summary>
internal interface IEnbPageSource
{
    /// <summary>address, the store it keeps its cookies in, what is sent along; <paramref name="clear"/>: where the page has no ground of its own one sees through it, else it is black there.</summary>
    IEnbInventoryBrowser Create(Uri page, string profile, string query, bool clear);
    /// <summary>A page takes the keys.</summary>
    Action? FocusTaken { set; }
    /// <summary>The browser does not run yet: a page that is made now is on its way, and <see cref="Made"/> says when it is there, with its server and how long it took.</summary>
    bool Starts => false;
    Action<string, string>? Made { set { } }
    /// <summary>Pixels of the picture for one unit of the window.</summary>
    double Scale { get; }
    /// <summary>One is there, or on its way.</summary>
    bool Any { get; }
    /// <summary>The pointer is over a page that is seen, or one of its buttons is held there: the page has the pointer, and the game has none.</summary>
    bool Over { get; }
    /// <summary>No page is seen or has the mouse and the keys for as long; then each is there as it was.</summary>
    bool Hidden { set; }
    void Draw(EnbGlApi gl, int width, int height);
    void LeaveCard(bool lost);
    bool Handle(in SDL_Event e);
    /// <summary>Once a turn: what the pages have to say comes here, on the client's thread.</summary>
    void Pump();
    /// <summary>All of them go, and the browser ends; false: it has not in that time, and is left behind.</summary>
    bool Close(TimeSpan limit);
}

/// <summary>The earlier client's browser (<see cref="CefBrowserService"/>) without the rest of the program. It starts with the first page.</summary>
internal sealed unsafe class EnbCefPages : IEnbPageSource
{
    private readonly SdlGameWindow _window;
    private readonly SdlBrowserSnapshots _layers = new();
    private readonly CefBrowserService _service;
    private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _said = new();
    private readonly Dictionary<SDL_SystemCursor, nint> _shapes = [];
    private SDL_SystemCursor? _shape;

    public EnbCefPages(SdlGameWindow window)
    {
        _window = window;
        // The game takes characters for as long as the window is there (SdlMessageWindow).
        _service = new CefBrowserService(window, _layers, _said.Enqueue) { OwnsText = false };
    }

    public IEnbInventoryBrowser Create(Uri page, string profile, string query, bool clear) => _service.Create(page, profile, query, clear: clear);
    public Action? FocusTaken { set => _service.FocusTaken = value; }
    public bool Starts => _service.Starts;
    public Action<string, string>? Made { set => _service.Made = value; }
    public double Scale => _window.Scale;
    public bool Any => !_layers.Empty;
    public bool Over => _shape is not null;
    public bool Hidden { set => _service.Hidden = value; }
    /// <summary>What a page of these does with the mouse and the keys.</summary>
    internal BrowserPageInput Input() => _service.MakeInput();
    public void Draw(EnbGlApi gl, int width, int height) => _layers.Render(gl, 0, width, height, _window.Scale);
    public void LeaveCard(bool lost) => _layers.ReleaseGpu(lost);
    public bool Handle(in SDL_Event e) => _service.Handle(e);

    public void Pump()
    {
        _service.Pump();
        while (_said.TryDequeue(out var one)) one();
        float x, y;
        uint held = (uint)SDL3.SDL_GetMouseState(&x, &y);
        Show(_service.Under(x, y, held) is { } page ? ShapeOf(page.Shape) : null);
    }

    // Over a page the pointer has the shape the page wants; the game's own is drawn into the picture, so Windows' is as always when it is shown there.
    private void Show(SDL_SystemCursor? shape)
    {
        if (shape == _shape) return;
        _shape = shape;
        if (shape is not { } one)
        {
            SDL3.SDL_SetCursor(SDL3.SDL_GetDefaultCursor());
            return;
        }
        if (!_shapes.TryGetValue(one, out nint made)) _shapes[one] = made = (nint)SDL3.SDL_CreateSystemCursor(one);
        SDL3.SDL_SetCursor(made != 0 ? (SDL_Cursor*)made : SDL3.SDL_GetDefaultCursor());
    }

    /// <summary>The system's pointer for one of the browser's (cef_cursor_type_t).</summary>
    internal static SDL_SystemCursor ShapeOf(int type) => type switch
    {
        1 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_CROSSHAIR,
        2 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER, // the hand
        3 or 30 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT,
        4 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,
        6 or 13 or 15 or 18 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_EW_RESIZE,
        7 or 10 or 14 or 19 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NS_RESIZE,
        8 or 12 or 16 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NESW_RESIZE,
        9 or 11 or 17 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NWSE_RESIZE,
        29 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_MOVE,
        34 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_PROGRESS,
        35 or 38 => SDL_SystemCursor.SDL_SYSTEM_CURSOR_NOT_ALLOWED,
        _ => SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT,
    };

    public bool Close(TimeSpan limit)
    {
        bool closed = _service.Close(limit);
        _layers.Dispose();
        Show(null);
        foreach (nint made in _shapes.Values) if (made != 0) SDL3.SDL_DestroyCursor((SDL_Cursor*)made);
        _shapes.Clear();
        return closed;
    }
}

/// <summary>The pages of the ported client: retail's eight (<see cref="Links"/>) and those of Next's own windows (<see cref="Create"/>), over the picture. That a page was loaded and why one was not goes to the log with the name of its server alone, for the address
/// carries what the server knows the session by; what its scripts write goes nowhere, for the player can sign in on a page.</summary>
internal sealed class EnbHostPages : IEnbHostPages
{
    private readonly IEnbPageSource _source;
    private readonly Action<bool> _pointer;
    private readonly Action<string> _log;
    private readonly EnbBrowserLinks _links;
    private bool _shown, _hidden, _ended;

    /// <param name="outside">shows a page in the player's own browser.</param> <param
    /// name="pointer">true while the pointer is a page's: the one of the system is shown, for a page lies over the one of the game, which is not drawn then (<see cref="IEnbBrowserLinks.OverPage"/>).</param> <param
    /// name="letGo">what is held in the game when a page takes the keys, for its release comes to the page.</param>
    public EnbHostPages(IEnbPageSource source, string clientExecutable, Action<Uri> outside, Action<bool> pointer, Action letGo, Action<string> log)
    {
        (_source, _pointer, _log) = (source, pointer, log);
        source.FocusTaken = letGo;
        source.Made = (host, what) => log("BROWSER " + host + ": " + what);
        _links = new EnbBrowserLinks(new EnbBrowserPages((page, profile, query) => Make(page, profile, query, false), () => source.Scale, page =>
        {
            try { outside(page); }
            catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { log("BROWSER: " + fault.Message); }
        }, static () => EnbOwnSite.Store), clientExecutable) { Over = () => _shown, Log = log };
    }

    public IEnbBrowserLinks Links => _links;

    /// <summary>A page for one of Next's own windows.</summary>
    public IEnbInventoryBrowser Create(Uri page, string profile, string query) => Make(page, profile, query, true);

    private IEnbInventoryBrowser Make(Uri page, string profile, string query, bool clear)
    {
        if (_ended) throw new InvalidOperationException("The client ends.");
        long since = Stopwatch.GetTimestamp();
        string host = page.Host;
        void Say(string what) => _log(FormattableString.Invariant($"BROWSER {host}: {what} {Stopwatch.GetElapsedTime(since).TotalMilliseconds:0} ms after it was asked for"));
        IEnbInventoryBrowser made;
        bool later = _source.Starts;
        try { made = _source.Create(page, profile, query, clear); }
        catch (Exception fault)
        {
            // The window says only that it could not be opened.
            string why = fault.Message;
            for (var inner = fault.InnerException; inner is not null; inner = inner.InnerException) why += " " + inner.Message;
            _log("BROWSER " + host + ": not made: " + why);
            throw;
        }

        if (!later) Say("made");
        made.PageLoaded += () => Say("loaded");
        made.Failed += why => _log("BROWSER " + host + ": " + why);
        return made;
    }

    public bool Any => _source.Any;

    public void Draw(EnbGlApi gl, int width, int height)
    {
        Follow();
        _source.Draw(gl, width, height);
    }

    public void LeaveCard(bool lost) => _source.LeaveCard(lost);

    public bool Handle(in SDL_Event e)
    {
        Follow();
        return _source.Handle(in e);
    }

    // The windows of the pages are not drawn while the player has hidden the interface, and the pages lie over the whole picture: they go and come with it.
    private void Follow()
    {
        if (_hidden != EnbOwnInterface.IsHidden) _source.Hidden = _hidden = EnbOwnInterface.IsHidden;
    }

    public void Pump()
    {
        Follow();
        _source.Pump();
        if (_source.Over == _shown) return;
        _shown = !_shown;
        _pointer(_shown);
    }

    public bool End(TimeSpan limit)
    {
        if (_ended) return true;
        _ended = true;
        return _source.Close(limit); // retail's own have gone with the client (005278FE)
    }
}
