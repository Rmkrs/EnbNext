using System.Globalization;
using System.Text;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the captain's log of the Modern UI over the client's (<see cref="EnbCaptainsLogWindow"/>), which reads and writes the pages and in whose text and number is typed. Here
/// the text is cut to this window's own lines, so the mouse, the arrows and the pages move the cursor by those.</summary>
internal sealed unsafe class EnbOwnLog(EnbOwnDesk desk, EnbSClient client) : EnbOwnPage(desk)
{
    /// <summary>Its places: a button by the id in the client's window, the number of the page, the text.</summary>
    internal const int Press = 1, Number = 2, Writing = 3;
    private const int Lines = 16, MostLetters = 0x400;
    private const string File = "fa_log00a.ini";

    private readonly record struct State(EnbCaptainsLogWindow? Page, int Shown, int Length, int Cursor, bool Inserts, bool Writes, bool Blank);

    private readonly EnbOwnTheirLine _number = new(0x10);
    private readonly byte[] _bytes = new byte[MostLetters + 1];
    private readonly List<(int Start, int End)> _lines = [];
    private int _length, _first, _shown;
    private double _room;
    private string _text = "";
    private State _state;
    private bool _follows = true, _entered;

    public override string Name => "Log";

    internal EnbCaptainsLogWindow? Page => (client.ChatPanel as EnbChatPanel)?.PageF8 is EnbCaptainsLogWindow { Open7C: true, TextBC: not null, PageC0: not null } page ? page : null;
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbCaptainsLogWindow.ExitId);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        var page = Page;
        if (page is null) return false;
        if (page != _state.Page) _entered = false;
        var text = page.TextBC!;
        if (!_entered || page.ShownC4 != _shown)
        {
            // Ready to write, behind what stands on the page: when it opens, and on another page as long as he writes.
            if (!_entered || text.IsActive) Write(page);
            (_entered, _shown) = (true, page.ShownC4);
        }
        bool blank = text.Untouched60;
        int cursor = CursorOf(text);
        bool changed = TakeText(text);
        var state = new State(page, page.ShownC4, _length, cursor, text.Editor64->Insert1C, text.IsActive, blank);
        if (changed || cursor != _state.Cursor) _follows = true;
        changed |= state != _state;
        _state = state;
        return _number.Read(page.PageC0) | changed;
    }

    private static int CursorOf(EnbTextEditorGadget text) => text.Untouched60 ? 0 : (int)(text.Editor64->Cursor18 - text.Editor64->Text00);

    private bool TakeText(EnbTextEditorGadget text)
    {
        if (!EnbOwnChat.Keep(text.Untouched60 ? default : new(text.Editor64->Text00, (int)text.Editor64->Length0C), _bytes, ref _length)) return false;
        _text = Encoding.Latin1.GetString(_bytes, 0, _length);
        return true;
    }

    // Several keys and clicks can come in one frame: each goes by the text as the one before left it.
    private int Now()
    {
        var text = Page!.TextBC!;
        int cursor = CursorOf(text);
        bool changed = TakeText(text);
        if (changed) CutLines(_room);
        if (changed || cursor != _state.Cursor) ShowLine(LineOf(cursor));
        _state = _state with { Cursor = cursor };
        Dirty();
        return cursor;
    }

    // The view goes along no farther than it has to, with each key.
    private void ShowLine(int line) => _first = Math.Clamp(_first, line - Lines + 1, line);

    // The text the page was made with goes only when somebody goes into it. The cursor stands at the end of a page that was read.
    private static void Write(EnbCaptainsLogWindow page)
    {
        var text = page.TextBC!;
        text.TakeOver();
        text.Touch();
        text.Refresh(true);
    }

    // The client's text holds the left button while somebody writes, and lets go of the button whose event is worked on (EnbGadget.ReleaseCapture). Next's windows are asked before the client works on any.
    private static void Stop(EnbCaptainsLogWindow page)
    {
        uint before = EnbGadget.EventFlags;
        EnbGadget.EventFlags = 1;
        page.TextBC!.Deactivate();
        EnbGadget.EventFlags = before;
    }

    // ---- the text in lines

    private double TextSize => 14 * Unit;
    private double LineHeight => Math.Round(20 * Unit);

    private int LineOf(int cursor)
    {
        int line = 0;
        for (int i = 0; i < _lines.Count; i++) if (_lines[i].Start <= cursor) line = i;
        return line;
    }

    /// <summary>The letter nearest to that distance from the start of a line.</summary>
    private int IndexAt(int line, double x)
    {
        var (start, end) = _lines[line];
        // The last letter of a line that goes on (a space) belongs to the break: the cursor stops before it.
        int last = line + 1 < _lines.Count && _lines[line + 1].Start == end && end > start ? end - 1 : end, best = start;
        double nearest = double.MaxValue;
        for (int i = start; i <= last; i++)
        {
            double distance = Math.Abs(Measure(_text.AsSpan(start, i - start), TextSize) - x);
            if (distance < nearest) (nearest, best) = (distance, i);
        }
        return best;
    }

    /// <summary>The text's own lines, cut at spaces, or anywhere in a long word, to the width.</summary>
    private void CutLines(double width)
    {
        _lines.Clear();
        for (int start = 0; ;)
        {
            int newline = _text.IndexOf('\n', start), end = newline < 0 ? _text.Length : newline, from = start;
            while (from < end && Measure(_text.AsSpan(from, end - from), TextSize) > width)
            {
                int low = from + 1, high = end;
                while (low < high)
                {
                    int middle = (low + high + 1) / 2;
                    if (Measure(_text.AsSpan(from, middle - from), TextSize) <= width) low = middle;
                    else high = middle - 1;
                }
                int split = low, space = _text.LastIndexOf(' ', split - 1, split - from);
                if (space > from) split = space + 1;
                _lines.Add((from, split));
                from = split;
            }
            _lines.Add((from, end));
            if (newline < 0) return;
            start = newline + 1;
        }
    }

    private void SetCursor(int at)
    {
        Page!.TextBC!.Editor64->SetCursor((uint)at);
        Page.TextBC.Refresh(false);
        _follows = true;
    }

    private void Move(int lines)
    {
        int cursor = Now(), line = LineOf(cursor), target = Math.Clamp(line + lines, 0, _lines.Count - 1);
        double x = Measure(_text.AsSpan(_lines[line].Start, cursor - _lines[line].Start), TextSize);
        SetCursor(target == line ? lines < 0 ? 0 : _length : IndexAt(target, x));
    }

    // ---- what it looks like

    protected override void Build()
    {
        if (Page is not { } page) return;
        double u = Unit, text = TextSize, small = Small, gap = Gap, pad = 10 * u, head = Head, line = LineHeight, wide = Math.Round(560 * u), inner = 10 * u, foot = Math.Round(18 * u);
        double body = Lines * line + inner, height = pad * 2 + head + gap + head + gap * 2 + body + gap + foot, width = pad * 2 + wide;
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text(EnbOwnWords.Attached(File, "title", "Captain's Log"), new(x, y, wide - head, head), Title, 16 * u);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;

        // The pages: the one before, the number (a click, and one is typed), the next; the date at the right. Retail's "Prev" is written out.
        string next = EnbOwnWords.Attached(File, "Next", "Next"), number = EnbOwnWords.Attached(File, "page", "Page"), date = EnbOwnWords.Attached(File, "Date_stamp", "Date Stamp");
        double wideBack = WidthOf("Previous");
        Button(Press, EnbCaptainsLogWindow.PreviousId, "Previous", new(x, y, wideBack, head), text, "Save this page and turn to the previous one.", page.ShownC4 > 1);
        double at = x + wideBack + gap * 3, label = Math.Ceiling(Measure(number, text));
        Text(number, new(at, y, label, head), Quiet, text);
        var box = new EnbUiRect(at + label + gap * 2, y, Math.Round(52 * u), head);
        Frame(EnbOwnFrameKind.Info, box);
        Place(Number, 0, box, "Click to type the page to turn to (1 to 999).");
        Text(_number.WithCaret(), box, Plain, text, 1);
        at = box.Right + gap * 2;
        double all = Math.Ceiling(Measure("of 999", text));
        Text("of 999", new(at, y, all, head), Quiet, text);
        Button(Press, EnbCaptainsLogWindow.NextId, next, new(at + all + gap * 3, y, WidthOf(next), head), text, "Save this page and turn to the next one.", page.ShownC4 < EnbCaptainsLogWindow.LastPage);
        double dates = WidthOf(date);
        Button(Press, EnbCaptainsLogWindow.DateId, date, new(x + wide - dates, y, dates, head), text, "Write today's date at the caret.");
        y += head + gap * 2;

        var area = new EnbUiRect(x, y, wide, body);
        Frame(EnbOwnFrameKind.Info, area);
        Place(Writing, 0, area, "");
        double left = x + inner, room = wide - inner * 2 - 8 * u, top = y + inner / 2;
        CutLines(_room = room);
        int cursor = Math.Clamp(_state.Cursor, 0, _text.Length), on = LineOf(cursor);
        if (_follows) ShowLine(on);
        _first = Math.Clamp(_first, 0, Math.Max(0, _lines.Count - Lines));
        if (_text.Length == 0 && !_state.Writes) Text("Click here to write in your log.", new(left, top, room, line), Empty, text);
        for (int n = 0; n < Lines && _first + n < _lines.Count; n++)
        {
            var (start, end) = _lines[_first + n];
            if (end > start) Text(_text.AsSpan(start, end - start), new(left, Snap(top + n * line), room, line), Plain, text);
        }
        if (_state.Writes && on >= _first && on < _first + Lines)
        {
            double caretHeight = Math.Round(line * .8), scale = Desk.Scale;
            // One that writes over the letters is as wide as the letter.
            ReadOnlySpan<char> over = cursor < _text.Length && _text[cursor] != '\n' ? _text.AsSpan(cursor, 1) : "n";
            double wideCaret = _state.Inserts ? Math.Max(1, Math.Round(u * scale)) / scale : Math.Max(4 * u, Measure(over, text));
            Picture(EnbModernIcons.Fill(new(.55f, .8f, 1), (byte)(_state.Inserts ? 240 : 120)),
                new(Snap(left + Measure(_text.AsSpan(_lines[on].Start, cursor - _lines[on].Start), text)), Snap(top + (on - _first) * line + (line - caretHeight) / 2), wideCaret, caretHeight));
        }
        ScrollBar(0, area, _lines.Count, Lines, _first);
        y += body + gap;
        Text(string.Create(CultureInfo.InvariantCulture, $"{_length} of {MostLetters} characters"), new(x, y, wide, foot), _length >= MostLetters ? new(1, .7f, .4f) : new(.6f, .65f, .8f), small, 2);
    }

    // ---- what the player does

    protected override void Down(int part, int index, bool right)
    {
        // A press anywhere else ends the number, and beside the text and its buttons the writing.
        if (Page is not { } page || right) return;
        if (part != Number) page.EndNumber();
        if (part == Body) Stop(page);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        switch (part)
        {
            case Press when index == EnbCaptainsLogWindow.DateId: page.WriteDate(); break;
            case Press when index != EnbCaptainsLogWindow.PreviousId || page.ShownC4 > 1:
                page.OnAction(index);
                break;
            case Number:
                Stop(page);
                page.OnAction(EnbCaptainsLogWindow.NumberId);
                break;
            case Writing:
                if (!page.TextBC!.IsActive) Write(page);
                if (_lines.Count == 0) break;
                Now();
                int line = Math.Clamp(_first + (int)Math.Floor((PressPoint.Y - _writing.Y) / Math.Max(1, LineHeight)), 0, _lines.Count - 1);
                SetCursor(IndexAt(line, PressPoint.X - _writing.X));
                break;
        }
    }

    // Where the first letter stands.
    private EnbUiPoint _writing
    {
        get
        {
            foreach (var hit in Hits) if (hit.Part == Writing) return new(hit.Bounds.X + 10 * Unit, hit.Bounds.Y + 5 * Unit);
            return default;
        }
    }

    protected override void Wheel(int part, int index, int by)
    {
        _first = Math.Max(0, _first - 3 * by);
        _follows = false;
    }

    protected override void Scroll(int bar, int first)
    {
        _first = first;
        _follows = false;
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (Page is not { } page) return false;
        if (page.PageC0!.Active3C) return EnbOwnTheirLine.Key(page.PageC0, in e);
        if (!page.TextBC!.IsActive) return base.Key(in e);
        if (e.Key is 0x10 or 0x11 or 0x12) return false;
        switch (e.Key)
        {
            case 0x26: Move(-1); break;
            case 0x28: Move(1); break;
            case 0x21: Move(1 - Lines); break;
            case 0x22: Move(Lines - 1); break;
            case 0x1B: Stop(page); break;
            default:
                if (page.TextBC.Editor64->Key(in e, lines: true)) page.TextBC.Refresh(true);
                break;
        }
        return true;
    }
}

/// <summary>Not in the original client: a page of the Net-7 Wiki in the game, in a window the player moves, makes larger and closes. The help menu opens its first page, a mission or an item the page with its name. Nothing is sent to the
/// game's server. The browser is the host's.</summary>
internal sealed class EnbOwnWiki(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    protected override bool OnlyLeft => true;

    internal const int Search = 1;
    private const string Home = "https://net7wiki.bmsite.net/";

    /// <summary>Makes the browser: the address, the folder of its profile, a session (none here).</summary>
    public Func<Uri, string, string, IEnbInventoryBrowser>? Browser;

    /// <summary>The places a page may name, with their sectors; and a route to one was asked for: whether it was planned.</summary>
    public Func<IEnumerable<(string Name, uint Sector)>>? Places;
    public Func<uint, string, bool>? Route;

    private IEnbInventoryBrowser? _browser;
    private string _topic = "";
    private string? _error, _status;
    private bool _loaded;
    private EnbUiRect _page;
    private readonly List<EnbUiRect> _over = [];

    public override string Name => "Wiki";
    protected override bool EndsWithSector => true;
    protected override EnbUiPoint LeastSize => new(380, 260);
    protected override bool ClosesWithEscape => true;

    public bool OpenHome() => Show("", new(Home));
    public bool OpenPage(string topic) => topic.Trim().Length > 0 && Show(topic, EnbWikiPages.WikiPage(topic));

    private bool Show(string topic, Uri address)
    {
        Leave();
        (_topic, _error, _status, _loaded) = (topic.Trim(), null, null, false);
        if (!Open()) return false;
        try
        {
            // Its own profile: nothing of the game's station pages or their session.
            string profile = EnbNext.Installation.EnbOwnPlaces.Of("Browser", "Wiki");
            var browser = (Browser ?? throw new InvalidOperationException("The in-game browser is not available."))(address, profile, "");
            _browser = browser;
            _over.Clear();
            browser.IsVisible = false;
            browser.Failed += _ => Of(browser, () => _error = "The wiki page could not be loaded. Close the window and try again.");
            browser.PageLoaded += () => Of(browser, () =>
            {
                (_loaded, _error) = (true, null);
                if (Places?.Invoke() is { } places && EnbWikiPages.WikiRouteCode(places) is { } code) browser.Script(code);
            });
            browser.Requested += request => Of(browser, () => Asked(request));
            browser.CloseRequested += () => Of(browser, Close);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException or BadImageFormatException or UriFormatException)
        {
            _error = "The wiki could not be opened: " + ex.Message;
        }
        Desk.Sound?.Invoke("SR_scifielectronic40.wav");
        return true;
    }

    // One that was closed may still speak.
    private void Of(IEnbInventoryBrowser browser, Action what)
    {
        if (_browser != browser) return;
        what();
        Dirty();
    }

    private void Asked(Uri request)
    {
        if (!request.AbsolutePath.Equals("/route", StringComparison.Ordinal)) return;
        var query = System.Web.HttpUtility.ParseQueryString(request.Query);
        if (!uint.TryParse(query["sector"], NumberStyles.None, CultureInfo.InvariantCulture, out uint sector)) return;
        string name = query["name"] is { Length: > 0 } shown ? shown : "the sector";
        bool planned = Route?.Invoke(sector, name) == true;
        _status = planned ? "Route planned to " + name + "." : "No route to " + name + " (the route planner is off, or the sector is not reachable).";
        Desk.Sound?.Invoke(planned ? "TextClick03.wav" : "Roll_Select02b.wav");
    }

    private void Leave()
    {
        var browser = _browser;
        _browser = null;
        browser?.Dispose();
    }

    /// <summary>The page goes, also when the window was shut from outside, which closes without a word (the end of the client).</summary>
    public void End() => Leave();

    protected override void Closed()
    {
        Leave();
        _loaded = false;
        Desk.Sound?.Invoke("TextClick01.wav");
    }

    /// <summary>The page lies over the whole of the client, so it is hidden while the window is not drawn (the host: the interface hidden, the question whether to quit).</summary>
    public void Hide()
    {
        if (_browser is { } browser) browser.IsVisible = false;
    }

    internal override void Draw()
    {
        base.Draw();
        if (_browser is not { } browser) return;
        // Both count units of the interface.
        if (browser.Bounds != _page) browser.Bounds = _page;
        if (Desk.LooksOver(this, _page, browser.TakePressed(), _over)) browser.Covered = _over;
        bool seen = _loaded && _error is null;
        if (browser.IsVisible != seen) browser.IsVisible = seen;
    }

    protected override void Build()
    {
        double u = Unit, text = 14 * u, title = 16 * u, gap = 6 * u, pad = 10 * u, head = 24 * u;
        var size = SizeOr(new(660, 600));
        double width = Math.Round(size.X * u), height = Math.Round(size.Y * u);
        // At first at the left, beside the missions.
        var bounds = PlaceAt(width, height, 12 * u, Desk.Size.Height * .12);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad, wide = width - pad * 2, search = _topic.Length > 0 ? Math.Ceiling(Measure("Search", text) + 32 * u) : 0, words = wide - head - search - gap * (search > 0 ? 2 : 1);
        Text(Cut(_topic.Length > 0 ? "Net-7 Wiki: " + _topic : "Net-7 Wiki", words, title), new(x, y, words, head), new(1, .85f, .3f), title);
        if (search > 0) Button(Search, 0, "Search", new(bounds.X + width - pad - head - gap - search, y, search, head), text, "Search the wiki for \"" + _topic + "\"\n(when its page is not the one you want)");
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;
        // The page, above the corner to take it by.
        _page = new(x, y, wide, Math.Max(0, bounds.Y + height - pad - 14 * u - y));
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 150), _page);
        if (_error is { } error) Text(error, new(_page.X + 12 * u, _page.Y + 12 * u, _page.Width - 24 * u, head), new(1, .45f, .45f), text);
        else if (!_loaded) Text("Loading the wiki...", new(_page.X, _page.Y + _page.Height / 2 - head / 2, _page.Width, head), new(.75f, .8f, .92f), text, 1);
        if (_status is { } status) Text(Cut(status, wide - 24 * u, 12 * u), new(x, _page.Bottom, wide - 24 * u, 14 * u), new(.7f, .85f, 1), 12 * u);
        Corner();
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || part != Search) return;
        Desk.Sound?.Invoke("fontclick.wav");
        Show(_topic, EnbWikiPages.WikiSearch(_topic));
    }
}
