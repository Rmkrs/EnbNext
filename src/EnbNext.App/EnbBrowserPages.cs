using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>The pages of the ported client in the browser (<see cref="IEnbBrowserHost"/>): each number has one page of its own, which lies over the picture where the client says. A page is shown when it has loaded; one that fails goes and says so, and one the
/// player leaves with Escape goes too: the client's window closes behind it. What a page asks of the game (<see cref="IEnbInventoryBrowser.Requested"/>) is not listened to.</summary> <param name="create">makes a page: address, whose it is, what is sent
/// along.</param> <param name="scale">how many pixels of the picture one unit of the window is, in which the browser has its places.</param> <param name="outside">shows a page in the player's own browser.</param> <param name="profile">whose pages these are: their
/// store is apart for each character.</param> <param name="pointer">true while there is a page: the pointer of the system is shown, for the game hides its own; false when none is there any more.</param>
internal sealed class EnbBrowserPages(Func<Uri, string, string, IEnbInventoryBrowser> create, Func<double> scale, Action<Uri> outside, Func<string> profile, Action<bool>? pointer = null) : IEnbBrowserHost, IDisposable
{
    private readonly IEnbInventoryBrowser?[] _pages = new IEnbInventoryBrowser?[EnbWebLinks.Count];
    private readonly bool[] _failed = new bool[EnbWebLinks.Count];

    /// <summary>A page that did not come the first time is asked for once more by itself, so long behind that: the forum's server is often slow. Until then it is on its way, and the player is told only when that one fails too.</summary>
    internal const long Pause = 2000;
    private sealed record Again(Uri Page, string Query, long Due);
    private readonly Again?[] _again = new Again?[EnbWebLinks.Count];
    private readonly (int X, int Y, int Width, int Height)[] _at = new (int, int, int, int)[EnbWebLinks.Count];
    /// <summary>For tests: the milliseconds of a clock.</summary>
    internal Func<long> Clock { get; init; } = static () => Environment.TickCount64;
    private readonly IReadOnlyList<EnbUiRect>[] _covered = [.. Enumerable.Repeat<IReadOnlyList<EnbUiRect>>([], EnbWebLinks.Count)];
    private bool _pointer;

    public void Create(int number, Uri page, string query, int x, int y, int width, int height) => Create(number, page, query, x, y, width, height, page.Scheme is "http" or "https");

    private void Create(int number, Uri page, string query, int x, int y, int width, int height, bool again)
    {
        _failed[number] = false;
        _again[number] = null;
        _at[number] = (x, y, width, height);
        Take(number)?.Dispose();
        IEnbInventoryBrowser made;
        try { made = create(page, profile(), query); }
        catch (Exception fault) when (fault is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            _failed[number] = true;
            TellPointer();
            return;
        }
        _pages[number] = made;
        Place(number, x, y, width, height);
        if (_covered[number].Count > 0) made.Covered = _covered[number];
        made.PageLoaded += () => { if (Has(number, made)) made.IsVisible = true; };
        made.Failed += _ =>
        {
            if (!Has(number, made)) return;
            Drop(number);
            if (again) _again[number] = new(page, query, Clock() + Pause);
            else _failed[number] = true;
        };
        made.CloseRequested += () => { if (Has(number, made)) Drop(number); };
        TellPointer();
    }

    private bool Has(int number, IEnbInventoryBrowser page) => ReferenceEquals(_pages[number], page);

    public void Place(int number, int x, int y, int width, int height)
    {
        _at[number] = (x, y, width, height);
        double one = scale();
        if (_pages[number] is { } page) page.Bounds = new EnbUiRect(x / one, y / one, width / one, height / one);
    }

    public void Cover(int number, IReadOnlyList<EnbUiRect> windows)
    {
        double one = scale();
        _covered[number] = [.. windows.Select(w => new EnbUiRect(w.X / one, w.Y / one, w.Width / one, w.Height / one))];
        if (_pages[number] is { } page) page.Covered = _covered[number];
    }

    public bool TakePressed(int number) => _pages[number]?.TakePressed() == true;

    public void Destroy(int number)
    {
        _failed[number] = false;
        _again[number] = null;
        _covered[number] = [];
        Drop(number);
    }

    private void Drop(int number)
    {
        Take(number)?.Dispose();
        TellPointer();
    }

    private IEnbInventoryBrowser? Take(int number)
    {
        var page = _pages[number];
        _pages[number] = null;
        return page;
    }

    private void TellPointer()
    {
        bool any = Array.Exists(_pages, static page => page is not null);
        if (any == _pointer) return;
        _pointer = any;
        pointer?.Invoke(any);
    }

    /// <summary>Asked for in each frame of the page's window: here the second try begins.</summary>
    public bool IsOpen(int number)
    {
        if (_again[number] is not { } again) return _pages[number] is not null;
        if (Clock() < again.Due) return true;
        var (x, y, width, height) = _at[number];
        Create(number, again.Page, again.Query, x, y, width, height, false);
        return _pages[number] is not null;
    }

    public bool HasFailed(int number) => _failed[number];

    public void ShowOutside(Uri page)
    {
        if (page.Scheme is "http" or "https") outside(page);
    }

    public void Dispose()
    {
        for (int i = 0; i < _pages.Length; i++) Destroy(i);
    }
}
