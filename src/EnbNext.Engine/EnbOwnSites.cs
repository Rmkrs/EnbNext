using System.Globalization;
using System.Text;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a page of the web in the game, in a window the player moves, makes larger and closes. Nothing is sent to the game's server. The browser is the host's.</summary>
internal abstract class EnbOwnSite(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    protected override bool OnlyLeft => true;

    internal const int Search = 1, Before = 2, Smaller = 3;

    /// <summary>It is a small tab with the name of the page, which waits behind it as it is: unseen, without the mouse and the keys.</summary>
    public bool IsSmall { get; private set; }

    /// <summary>Its name while it is a window; the tab has a place of its own.</summary>
    protected abstract string Full { get; }
    public sealed override string Name => IsSmall ? Full + "Tab" : Full;

    // One background for both.
    protected override bool HasSettings => true;
    protected override double GroundSolid => Desk.Grounds.Of(Full);
    protected override void SetGround(double solid)
    {
        Desk.Grounds.Set(Full, solid);
        Dirty();
    }

    protected override void KeepGround() => Desk.Grounds.Keep(Full);

    /// <summary>The player makes it small, or a window again.</summary>
    public void Resize()
    {
        if (!IsOpen) return;
        Turn(!IsSmall);
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    private void Turn(bool small)
    {
        if (small == IsSmall) return;
        if (Desk.Menu.Owner == Name) Desk.Menu.Close();
        IsSmall = small;
        PlacesChanged(); // those of the other name
        Open();
    }

    /// <summary>The one store of all the pages of a client, those of retail's links too: who signs in on a site in one window is signed in there in the others. The name is that of a folder, which there is not: the browser makes its own out of it.</summary>
    internal static string Store => EnbNext.Installation.EnbOwnPlaces.Of("Browser", "Pages");

    /// <summary>Makes the browser: the address, its store, a session (none here).</summary>
    public Func<Uri, string, string, IEnbInventoryBrowser>? Browser;

    private IEnbInventoryBrowser? _browser;
    private string? _error;
    // The page is to be seen; and one was there, so that the next goes into the same browser.
    private bool _loaded, _there;
    // The next page of the history is one that was asked for here.
    private bool _asked;
    private int _step;
    // What each page of the history was opened for.
    private readonly List<string> _topics = [];
    private EnbUiRect _page;
    private readonly List<EnbUiRect> _over = [];

    /// <summary>What it is called in a sentence, and over the page.</summary>
    protected abstract string Called { get; }
    protected abstract string Heading { get; }
    /// <summary>Where it stands at first, from the left.</summary>
    protected virtual double FirstLeft => 12;
    /// <summary>Its size at first, in units.</summary>
    protected virtual EnbUiPoint FirstSize => new(660, 600);
    /// <summary>What the page is about; empty for the first page.</summary>
    protected string Topic { get; private set; } = "";
    /// <summary>A line under the page.</summary>
    protected string? Status { get; set; }
    /// <summary>What the button "Search" says; null: there is none.</summary>
    protected virtual string? SearchTip => null;

    /// <summary>Where the tab stands at first, under the strip with the icons at the edge of the screen.</summary>
    protected virtual double FirstTop => 0;
    protected override EnbUiPoint LeastSize => new(380, 260);
    protected override bool ClosesWithEscape => !IsSmall;

    protected bool Show(string topic, Uri address)
    {
        Turn(false);
        if (IsOpen && _there && _error is null && _browser is { } open)
        {
            (Topic, Status) = (topic, null);
            _asked = topic.Length == 0 || topic != _topics[_step]; // the one that is there already makes no other page of the history
            // With a part behind the # the page may stay as it is, and nothing tells that it was loaded.
            if (address.Fragment.Length == 0) _loaded = false;
            open.Go(address);
            Open();
            Desk.Sound?.Invoke("SR_scifielectronic40.wav");
            return true;
        }

        Leave();
        (Topic, _error, Status, _loaded, _there, _asked, _step) = (topic, null, null, false, false, false, 0);
        _topics.Clear();
        _topics.Add(topic);
        if (!Open()) return false;
        try
        {
            var browser = (Browser ?? throw new InvalidOperationException("The in-game browser is not available."))(address, Store, "");
            _browser = browser;
            (_told, _tells) = (1, false);
            Ground(browser);
            _over.Clear();
            browser.IsVisible = false;
            browser.CountsSteps = true;
            browser.Failed += _ => Of(browser, () => _error = "The " + Called + " page could not be loaded. Close the window and try again.");
            browser.PageLoaded += () => Of(browser, () =>
            {
                (_loaded, _there, _error) = (true, true, null);
                // It may have begun with what was chosen before.
                if (_tells) browser.Script(EnbPageGround.Of(_told));
                Loaded(browser);
            });
            browser.Requested += request => Of(browser, () => Asked(request));
            browser.CloseRequested += () => Of(browser, Close);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException or BadImageFormatException or UriFormatException)
        {
            _error = "The " + Called + " could not be opened: " + ex.Message;
        }
        Desk.Sound?.Invoke("SR_scifielectronic40.wav");
        return true;
    }

    // How solid the page was told to be.
    private double _told = 1;
    private bool _tells;

    private void Ground(IEnbInventoryBrowser browser)
    {
        double solid = GroundSolid;
        if (solid == _told) return;
        (_told, _tells) = (solid, true);
        string code = EnbPageGround.Of(solid);
        browser.Begins = solid < 1 ? code : "";
        if (_there) browser.Script(code);
    }

    // One that was closed may still speak.
    private void Of(IEnbInventoryBrowser browser, Action what)
    {
        if (_browser != browser) return;
        what();
        Dirty();
    }

    /// <summary>The page is there.</summary>
    protected virtual void Loaded(IEnbInventoryBrowser browser) { }
    /// <summary>A button that was put into the page asks the game for something.</summary>
    protected virtual void Asked(Uri request) { }
    protected virtual void Searches() { }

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
        if (IsSmall)
        {
            IsSmall = false;
            PlacesChanged();
        }

        Desk.Sound?.Invoke("TextClick01.wav");
    }

    // The page lies over everything, the loading map too.
    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (_browser is { IsVisible: true } browser) browser.IsVisible = false;
    }

    internal override void Draw()
    {
        base.Draw();
        if (_browser is not { } browser) return;
        if (IsSmall)
        {
            if (browser.IsVisible) browser.IsVisible = false;
            return;
        }

        Ground(browser);
        // Both count units of the interface.
        if (browser.Bounds != _page) browser.Bounds = _page;
        if (Desk.LooksOver(this, _page, browser.TakePressed(), _over)) browser.Covered = _over;
        bool seen = _loaded && _error is null;
        if (browser.IsVisible != seen) browser.IsVisible = seen;
        if (browser.Step != _step) Stepped(browser.Step);
    }

    /// <summary>A page the player goes to in the page itself is still about the same.</summary>
    protected virtual bool KeepsTopic => false;

    // A page of the history that is known has its name back.
    private void Stepped(int step)
    {
        while (_topics.Count <= step) _topics.Add(_asked || KeepsTopic ? Topic : "");
        _asked = false;
        (_step, Topic) = (step, _topics[step]);
        Dirty();
    }

    private bool CanGoBack => _step > 0 && _loaded && _error is null;

    private void BuildTab()
    {
        double u = Unit, text = 14 * u, high = Math.Round(26 * u), left = 30 * u;
        string name = Cut(Topic.Length > 0 ? Topic : Heading, 260 * u, text);
        double width = Math.Ceiling(left + Measure(name, text) + 10 * u);
        var bounds = PlaceAt(width, high, (Desk.Size.Width - width) / 2, EnbModernMeasures.GutterDesign * Desk.Size.Height / 480 + FirstTop * u);
        bool hot = Hover.Part != Nothing || Held.Part != Nothing;
        // As dark as the ground of the missions that are tracked.
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 160), bounds, (float)GroundSolid);
        int pixels = (int)Math.Round(16 * u * Desk.Scale);
        double side = pixels / Desk.Scale;
        if (EnbModernSymbols.Get("items", pixels, hot) is { } book) Picture(book, new(Snap(bounds.X + 8 * u), Snap(bounds.Center.Y - side / 2), side, side));
        Text(name, bounds with { X = bounds.X + left, Width = width - left }, hot ? new(1, 1, 1) : new(.85f, .9f, 1), text);
        Place(Body, 0, bounds, "Left-click: open the page again\nRight-click: close it\nDrag: move it");
    }

    protected override void Build()
    {
        if (IsSmall)
        {
            BuildTab();
            return;
        }

        double u = Unit, text = 14 * u, title = 16 * u, gap = 6 * u, pad = 10 * u, head = 24 * u;
        var size = SizeOr(FirstSize);
        double width = Math.Round(size.X * u), height = Math.Round(size.Y * u);
        // At first at the left, beside the missions.
        var bounds = PlaceAt(width, height, FirstLeft * u, Desk.Size.Height * .12);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad, wide = width - pad * 2, search = SearchTip is not null ? Math.Ceiling(Measure("Search", text) + 32 * u) : 0, words = wide - head * 4 - search - gap * (search > 0 ? 4 : 3);
        Button(Before, 0, "<", new(x, y, head, head), text, null, CanGoBack);
        Text(Cut(Topic.Length > 0 ? Heading + ": " + Topic : Heading, words, title), new(x + head + gap, y, words, head), new(1, .85f, .3f), title);
        if (SearchTip is { } tip) Button(Search, 0, "Search", new(bounds.X + width - pad - head * 3 - gap * 2 - search, y, search, head), text, tip);
        GearAt(new(bounds.X + width - pad - head * 3 - gap, y, head, head));
        Button(Smaller, 0, "_", new(bounds.X + width - pad - head * 2 - gap, y, head, head), text, "Make it small: the page waits as it is");
        Cross(new(bounds.X + width - pad - head, y, head, head), gear: false);
        y += head + gap;
        // The page, above the corner to take it by.
        _page = new(x, y, wide, Math.Max(0, bounds.Y + height - pad - 14 * u - y));
        // A page without a ground of its own is black.
        Picture(EnbModernIcons.Fill(new(0, 0, 0), (byte)(_loaded && GroundSolid >= 1 ? 255 : 150)), _page, (float)GroundSolid);
        if (_error is { } error) Text(error, new(_page.X + 12 * u, _page.Y + 12 * u, _page.Width - 24 * u, head), new(1, .45f, .45f), text);
        else if (!_loaded) Text("Loading the " + Called + "...", new(_page.X, _page.Y + _page.Height / 2 - head / 2, _page.Width, head), new(.75f, .8f, .92f), text, 1);
        if (Status is { } status) Text(Cut(status, wide - 24 * u, 12 * u), new(x, _page.Bottom, wide - 24 * u, 14 * u), new(.7f, .85f, 1), 12 * u);
        Corner();
    }

    protected override void Click(int part, int index, bool right)
    {
        if (IsSmall)
        {
            if (!right) Resize();
            else Desk.Menu.Show(Name, Heading, [new("Open the page again", Resize), new("Close", Close)], PressPoint);
            return;
        }

        if (!right && part == Smaller)
        {
            Resize();
            return;
        }

        if (right || part != Search && (part != Before || !CanGoBack)) return;
        Desk.Sound?.Invoke("fontclick.wav");
        if (part == Search) Searches();
        else _browser?.Back();
    }
}

/// <summary>The Net-7 Wiki. The help menu opens its first page, a mission or an item the page with its name.</summary>
internal sealed class EnbOwnWiki(EnbOwnDesk desk) : EnbOwnSite(desk)
{
    /// <summary>The places a page may name, with their sectors; and a route to one was asked for: whether it was planned.</summary>
    public Func<IEnumerable<(string Name, uint Sector)>>? Places;
    public Func<uint, string, bool>? Route;

    protected override string Full => "Wiki";
    protected override string Called => "wiki";
    protected override string Heading => "Net-7 Wiki";
    // Its search is for what was looked up, also when a link was followed from there.
    protected override bool KeepsTopic => true;
    protected override string? SearchTip => Topic.Length > 0 ? "Search the wiki for \"" + Topic + "\"\n(when its page is not the one you want)" : null;

    public bool OpenHome() => Show("", new(EnbWikiPages.WikiHome));
    public bool OpenPage(string topic) => topic.Trim() is { Length: > 0 } name && Show(name, EnbWikiPages.WikiPage(name));
    protected override void Searches() => Show(Topic, EnbWikiPages.WikiSearch(Topic));

    protected override void Loaded(IEnbInventoryBrowser browser)
    {
        if (Places?.Invoke() is { } places && EnbWikiPages.WikiRouteCode(places) is { } code) browser.Script(code);
    }

    protected override void Asked(Uri request)
    {
        if (!request.AbsolutePath.Equals("/route", StringComparison.Ordinal)) return;
        var query = System.Web.HttpUtility.ParseQueryString(request.Query);
        if (!uint.TryParse(query["sector"], NumberStyles.None, CultureInfo.InvariantCulture, out uint sector)) return;
        string name = query["name"] is { Length: > 0 } shown ? shown : "the sector";
        bool planned = Route?.Invoke(sector, name) == true;
        Status = planned ? "Route planned to " + name + "." : "No route to " + name + " (the route planner is off, or the sector is not reachable).";
        Desk.Sound?.Invoke(planned ? "TextClick03.wav" : "Roll_Select02b.wav");
    }
}

/// <summary>The database of Net-7's own site, where the player signs in himself: nothing of that is read or filled in, and the client has two scripts in its pages: one says which page of the history is shown, the other makes the page go with the background of the window (<see cref="EnbPageGround"/>). The help menu opens the list of the items, an item its page.</summary>
internal sealed class EnbOwnDatabase(EnbOwnDesk desk) : EnbOwnSite(desk)
{
    private const string Site = "https://www.net-7.org/", Items = Site + "#database/items", Item = Site + "#item/";

    protected override string Full => "Database";
    protected override string Called => "database";
    protected override string Heading => "Net-7 Database";
    // Not wholly over the wiki, and its tab under that one's.
    protected override double FirstLeft => 52;
    protected override double FirstTop => 30;
    // The site needs that much room for its menu and its search, in units of the browser, however large the interface is.
    protected override EnbUiPoint FirstSize => new(1100 / Unit + 20, 800 / Unit);

    public bool OpenHome() => Show("", new(Items));
    public bool OpenItem(string name) => name.Trim().Length > 0 && Show(name, PageOf(name));

    /// <summary>The page of an item: its whole name as it is, with + for a space and every sign that means something in an address as its number.</summary>
    internal static Uri PageOf(string name) => new(Item + Uri.EscapeDataString(name).Replace("%20", "+", StringComparison.Ordinal));
}
