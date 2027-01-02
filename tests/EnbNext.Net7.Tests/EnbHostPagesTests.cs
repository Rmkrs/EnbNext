using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using SDL;
using Page = EnbNext.Net7.Tests.EnbBrowserLinksTests.Page;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The pages of the browser in the whole ported client, as the program plugs them in, over a browser that is none: no page of any server is asked for.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostPagesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-pages-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal sealed class Source : IEnbPageSource
    {
        public readonly List<Page> Pages = [];
        public Exception? Fault;
        public bool Closes = true;
        public TimeSpan? Limit;
        public int Drawn, Left, Pumped;
        public SDL_Event? Heard;
        public bool OpenAtTheEnd;

        /// <summary>The last page was asked for with a clear ground.</summary>
        public bool Clear;

        public IEnbInventoryBrowser Create(Uri page, string profile, string query, bool clear)
        {
            if (Fault is { } fault) throw fault;
            Clear = clear;
            var made = new Page(page, profile, query);
            Pages.Add(made);
            return made;
        }

        public Action? FocusTaken { get; set; }
        public double Scale => 2;
        public bool Any => Pages.Any(static p => !p.Gone);
        /// <summary>Where the pointer is.</summary>
        public bool OnIt;
        public bool Over => OnIt && Any && !Hidden;
        public bool Hidden { get; set; }
        public void Draw(EnbGlApi gl, int width, int height) => Drawn++;
        public void LeaveCard(bool lost) => Left++;
        public bool Handle(in SDL_Event e)
        {
            Heard = e;
            return Any && e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN;
        }
        public void Pump() => Pumped++;
        public bool Close(TimeSpan limit)
        {
            (Limit, OpenAtTheEnd) = (limit, Any);
            return Closes;
        }
    }

    private static readonly EnbQualityOfLifeOptions s_modern = new(ModernUi: true);

    /// <summary>A page of the wiki: made by the browser of the program, over the picture, and gone with its window, with the Modern UI and with the session.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWikiHasItsPages() => EnbHostLoopTests.Alone(server =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(_root); // the pages of the browser have a folder there
        var source = new Source();
        using var client = new Whole(_root, server, choices: s_modern, pages: source);
        EnbOwnThingsTests.Enters(client);
        var wiki = client.Own.Things!.Modern!.Wiki;
        client.Surface.Pointers.Clear();
        Assert.True(client.Host.Turn());
        Assert.True(source.Pumped > 0 && source.Drawn == 0);
        Assert.Empty(client.Surface.Pointers); // nothing has changed

        Assert.True(wiki.OpenPage("Made Up?secret"));
        var first = Assert.Single(source.Pages);
        Assert.True(source.Clear);
        Assert.EndsWith(Path.Combine("EnbNext", "Browser", "Pages"), first.Profile);
        first.Loads();
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.Empty(client.Surface.Pointers); // beside the page the pointer is the game's
        var mouse = (EnbInterfaceMouse)client.Host.Session!.Mouse!;
        Assert.True(mouse.Sprite04!.IsNotHiddenAtAll());
        source.OnIt = true;
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.Equal([true], client.Surface.Pointers); // once
        Assert.False(mouse.Sprite04!.IsNotHiddenAtAll()); // and never two of them
        // To another program and back, over the page: the pointer is there all the time.
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST });
        Assert.True(client.Host.Turn());
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED });
        Assert.True(client.Host.Turn());
        Assert.Equal([true], client.Surface.Pointers);
        source.OnIt = false;
        for (int i = 0; i < 2; i++) Assert.True(client.Host.Turn());
        Assert.Equal([true, false], client.Surface.Pointers);
        Assert.True(mouse.Sprite04!.IsNotHiddenAtAll());
        source.OnIt = true;
        Assert.True(client.Host.Turn());
        client.Surface.Pointers.Clear();
        // It lies in its window, in the units of the browser, however large the interface is.
        wiki.Draw();
        Assert.True(first.IsVisible && first.Bounds.Width > 100);
        client.Surface.UiScale = 1.25;
        Assert.True(client.Host.Turn());
        Assert.Equal(1.25, client.Own.Things.Desk.Scale);
        wiki.Draw();
        Assert.InRange(first.Bounds.X, wiki.Bounds.X, wiki.Bounds.X + 40);
        Assert.InRange(first.Bounds.Right, wiki.Bounds.Right - 40, wiki.Bounds.Right);
        client.Surface.UiScale = null;
        Assert.True(client.Host.Turn());

        // The next one goes into the same browser.
        Assert.True(wiki.OpenHome());
        Assert.Single(source.Pages);
        Assert.Single(first.Went);
        wiki.Close();
        Assert.True(first.Gone);
        Assert.True(client.Host.Turn());
        Assert.Equal([false], client.Surface.Pointers); // it went from under the pointer

        // One that cannot be made is told in the window, and one that fails in the log, by its server alone.
        source.Fault = new InvalidOperationException("made up", new IOException("the reason"));
        Assert.True(wiki.OpenHome());
        Assert.Single(source.Pages);
        Assert.Contains("BROWSER " + first.Address.Host + ": not made: made up the reason", client.Told);
        source.Fault = null;
        Assert.True(wiki.OpenPage("Secret"));
        source.Pages[1].Fails();
        Assert.Contains("BROWSER " + first.Address.Host + ": no", client.Told);
        Assert.Contains(client.Told, line => line.StartsWith("BROWSER " + first.Address.Host + ": loaded ", StringComparison.Ordinal));
        Assert.DoesNotContain(client.Told, static line => line.Contains("ecret", StringComparison.Ordinal));

        // Retail's interface has no wiki, and the end of a session leaves none.
        Assert.True(wiki.OpenHome());
        client.Host.Window.Change(static p => p with { QualityOfLife = s_modern with { ModernUi = false } });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.False(source.Any);
        client.Host.Window.Change(static p => p with { QualityOfLife = s_modern });
        Assert.True(client.Host.Turn());
        Assert.True(client.Own.Things.Modern!.Wiki.OpenHome());
        client.Host.End();
        Assert.False(source.OpenAtTheEnd);
        Assert.NotNull(source.Limit);
    });

    /// <summary>"Hide user interface" hides the pages too, those of retail's links and those of Next's windows: the pointer is the game's again, and with the interface they come back as they were, not loaded anew.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePagesGoAndComeWithTheInterface() => EnbHostLoopTests.Alone(server =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(_root); // the pages of the browser have a folder there
        var source = new Source();
        using var client = new Whole(_root, server, choices: s_modern, pages: source);
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.SetMode(0);
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        var things = client.Own.Things!;
        Assert.True(things.Modern!.Wiki.OpenHome() && things.Modern.Database.OpenHome());
        IEnbBrowserLinks.Instance!.Open(EnbWebLinks.Credits, new EnbAABoxClass { Extent = new System.Numerics.Vector3(320f, 240f, 1f) }, "https://example.invalid/page\0"u8);
        Assert.Equal(3, source.Pages.Count);
        foreach (var page in source.Pages) page.Loads();
        source.OnIt = true;
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.All(source.Pages, static p => Assert.True(p.IsVisible));
        client.Surface.Pointers.Clear();

        things.Hidden.Toggle();
        Assert.True(EnbOwnInterface.IsHidden);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.True(source.Hidden && EnbOwnInterface.IsHidden);
        Assert.Equal([false], client.Surface.Pointers);

        things.Hidden.Toggle();
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.False(source.Hidden);
        Assert.Equal([false, true], client.Surface.Pointers);
        Assert.Equal(3, source.Pages.Count);
        Assert.All(source.Pages, static p => Assert.True(p.IsVisible && !p.Gone && p.Went.Count == 0));
    });

    /// <summary>Retail's own pages: whose they are, what is sent along, the store they share with Next's own windows, what the player's own browser shows, and the keys.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void RetailsPagesAreThoseOfWhoPlays() => EnbHostLoopTests.Alone(server =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(_root); // the pages of the browser have a folder there
        var source = new Source();
        using var client = new Whole(_root, server, pages: source);
        client.Login();
        var links = IEnbBrowserLinks.Instance!;
        Assert.NotNull(links);
        links.Open(5, new EnbAABoxClass { Extent = new System.Numerics.Vector3(320f, 240f, 1f) }, "https://example.invalid/first\0"u8);
        Assert.Equal(0, source.Drawn);
        for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
        Assert.True(source.Drawn > 0); // over the picture of the login
        links.Close(5);
        source.Pages.Clear();
        EnbOwnThingsTests.Enters(client);
        links.Open(3, new EnbAABoxClass { Extent = new System.Numerics.Vector3(320f, 240f, 1f) }, "https://example.invalid/page\0"u8);
        var page = Assert.Single(source.Pages);
        Assert.EndsWith(Path.Combine("EnbNext", "Browser", "Pages"), page.Profile);
        Assert.StartsWith("characterid=", page.Query);
        Assert.Equal((client.Surface.PixelWidth / 2d, client.Surface.PixelHeight / 2d), (page.Bounds.Width, page.Bounds.Height)); // two pixels for one unit

        // An event that the page takes does not reach the game; what is held there is let go when the page takes the keys.
        client.Surface.Events.Enqueue(new SDL_Event { key = new SDL_KeyboardEvent { type = SDL_EventType.SDL_EVENT_KEY_DOWN, scancode = SDL_Scancode.SDL_SCANCODE_F10 } });
        Assert.True(client.Host.Turn());
        Assert.Equal((uint)SDL_EventType.SDL_EVENT_KEY_DOWN, source.Heard!.Value.type);
        Assert.NotNull(source.FocusTaken);
        source.FocusTaken();
        Assert.Null(client.Host.Card.Choose("two"));
        Assert.Equal(1, source.Left);

        // A page that waits is shown outside behind the client's end, and those that are there go; what does not end is left behind and told.
        links.Show("https://example.invalid/bye\0"u8, true);
        Assert.Empty(client.Outside);
        source.Closes = false;
        client.Host.End();
        Assert.Equal("https://example.invalid/bye", Assert.Single(client.Outside).AbsoluteUri);
        Assert.False(source.OpenAtTheEnd);
        Assert.InRange(source.Limit!.Value, TimeSpan.Zero, TimeSpan.FromSeconds(1.7));
        Assert.Contains("SHUTDOWN: the pages of the browser are left behind.", client.Told);
    });

    /// <summary>A page tells the client that it is there, that it is not, that it is to go, and the requests of the wiki's buttons. What its scripts write anywhere, which can be what the player has typed, comes to nobody.</summary>
    [Fact]
    public void NobodyHearsWhatTheScriptsOfAPageWrite() => Assert.Equal(["CloseRequested", "Failed", "PageLoaded", "Requested"], typeof(IEnbInventoryBrowser).GetEvents().Select(static e => e.Name).Order(StringComparer.Ordinal));

    /// <summary>The program's own: SDL's window has the browser that comes with Next, another one has none.</summary>
    [Fact]
    public void ATestsWindowHasNoBrowser() => Assert.Null(new EnbHostPlaces().Pages(new EnbHostLoopTests.Surface()));
}
