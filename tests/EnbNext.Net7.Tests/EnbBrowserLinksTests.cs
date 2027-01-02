using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The pages of the browser (007C97B0..007CF3E0), the terminal with the news of a station (0065A020), and the browser under them. The browser itself is a stand-in: nothing opens on the PC and nothing is loaded.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbBrowserLinksTests : IDisposable
{
    private readonly IEnbBrowserLinks? _before = IEnbBrowserLinks.Instance;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public void Dispose()
    {
        IEnbBrowserLinks.Instance = _before;
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
    }

    private static string Client => EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath;

    /// <summary>A page of the browser that is none.</summary>
    internal sealed class Page(Uri address, string profile, string query) : IEnbInventoryBrowser
    {
        public readonly Uri Address = address;
        public readonly string Profile = profile, Query = query;
        public readonly List<Uri> Went = [];
        public bool Gone, Asked, Pressed;
        public IReadOnlyList<EnbUiRect> Covered { get; set; } = [];
        public bool TakePressed() => Pressed && !(Pressed = false);
        public bool IsVisible { get; set; }
        public EnbUiRect Bounds { get; set; }
        public event Action<string>? Failed;
        public event Action? PageLoaded, CloseRequested;
        public event Action<Uri>? Requested { add => Asked = true; remove { } }
        public void Script(string code) => throw new InvalidOperationException();
        public void Go(Uri address) => Went.Add(address);
        public void Dispose() => Gone = true;
        public void Loads() => PageLoaded!();
        public void Fails() => Failed!("no");
        public void Escape() => CloseRequested!();
    }

    /// <summary>The whole of the port's side over the stand-in.</summary>
    internal sealed class Browser
    {
        public readonly List<Page> Pages = [];
        public readonly List<Uri> Outside = [];
        public readonly List<bool> Pointer = [];
        public Exception? Fault;
        public double Scale = 1;
        /// <summary>The clock of the second try; it stands.</summary>
        public long Now = 1000;
        /// <summary>A page that fails for good: also the second time.</summary>
        public void FailsTwice(int number)
        {
            Last.Fails();
            Now += EnbBrowserPages.Pause;
            if (Host.IsOpen(number)) Last.Fails();
        }
        public readonly EnbBrowserPages Host;
        public readonly EnbBrowserLinks Links;
        public Page Last => Pages[^1];

        public Browser()
        {
            Host = new EnbBrowserPages((address, profile, query) =>
            {
                if (Fault is { } fault) throw fault;
                var page = new Page(address, profile, query);
                Pages.Add(page);
                return page;
            }, () => Scale, Outside.Add, () => "who", Pointer.Add) { Clock = () => Now };
            Links = new EnbBrowserLinks(Host, Client);
        }
    }

    private static readonly EnbAABoxClass s_box = new() { Center = new Vector3(10f, -20f, 0f), Extent = new Vector3(100f, 50f, 1f) };

    // Where 007CA5C0 puts a page: the size of the picture, the box as the bits of floats, then x, y, width and height.
    private const string Places = """
        640 480 00000000 00000000 00000000 43a00000 43700000 3f800000 0 0 640 480
        2560 1440 00000000 00000000 00000000 43a00000 43700000 3f800000 0 0 2560 1440
        1366 768 00000000 00000000 00000000 43a00000 43700000 3f800000 0 0 1366 768
        640 480 c2bb45bb c28e588d 00000000 42ae60e5 427aa0e5 3f800000 139 248 174 125
        1024 768 42a19558 c2b6ac67 00000000 42abad78 41b6fd99 3f800000 503 493 274 73
        1920 1080 428f1320 c3146689 00000000 42eb48f1 4262d11e 3f800000 821 746 705 255
        2560 1440 4304db93 c2c2f4ca 00000000 42bcf40e 424457f0 3f800000 1433 865 755 294
        3840 2160 3e78b876 c0abd90e 00000000 42728079 42de93bb 3f800000 1557 603 727 1001
        1366 768 42bed79e 42e3b72c 00000000 4013bed1 42b8f93a 3f800000 881 53 9 295
        640 480 c3332ee9 c281110c 00000000 41af925a 42a321d6 3f800000 118 222 43 163
        1024 768 42f96c37 4247f54d 00000000 42bd2bb0 42e80b27 3f800000 560 118 302 371
        1920 1080 4192dd2a c3014795 00000000 42bd4de9 42a31eb7 3f800000 731 647 567 367
        2560 1440 41d2638d c1210e7f 00000000 41cfb53d 42cb8534 3f800000 1281 444 207 610
        3840 2160 424c89c8 41d02f4a 00000000 42db5134 42a1d12f 3f800000 1568 598 1315 728
        1366 768 4208002e c2f2844c 00000000 42d4f580 4287b94c 3f800000 528 469 454 217
        640 480 c2d80551 42a97b02 00000000 431791c8 42323408 3f800000 60 110 303 89
        1024 768 42e392c7 422254fc 00000000 415b6445 4205eda6 3f800000 672 265 43 107
        1920 1080 42bd7ee0 43076e70 00000000 42b55d2f 41a2cbdc 3f800000 972 189 544 91
        2560 1440 4340b033 42dd2b38 00000000 41990d11 424a7349 3f800000 1974 236 153 303
        3840 2160 c1660ead 430a0fa4 00000000 421cb8b2 425e9b80 3f800000 1598 208 470 500
        1366 768 42e166e8 42aad3ed 00000000 42eb4629 4281b914 3f800000 672 143 502 207
        """;

    [InstalledRetailFact(windowsOnly: true)]
    public void APageLiesWhereRetailHasIt() => Rig.With(rig =>
    {
        var dx8 = rig.Assets.Dx8!;
        var (width, height) = (dx8.ResolutionWidth, dx8.ResolutionHeight);
        try
        {
            foreach (string line in Places.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] row = line.Split(' ');
                float F(int i) => BitConverter.UInt32BitsToSingle(uint.Parse(row[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                int N(int i) => int.Parse(row[i], CultureInfo.InvariantCulture);
                (dx8.ResolutionWidth, dx8.ResolutionHeight) = (N(0), N(1));
                var browser = new Browser { Scale = 1.5 };
                browser.Links.Open(5, new EnbAABoxClass { Center = new Vector3(F(2), F(3), F(4)), Extent = new Vector3(F(5), F(6), F(7)) }, default);
                Assert.Equal((line, new EnbUiRect(N(8) / 1.5, N(9) / 1.5, N(10) / 1.5, N(11) / 1.5)), (line, browser.Last.Bounds));
            }

            // The picture gets another size: the page goes along, once.
            (dx8.ResolutionWidth, dx8.ResolutionHeight) = (640, 480);
            var one = new Browser();
            one.Links.Open(5, in s_box, default);
            Assert.Equal(new EnbUiRect(230, 210, 200, 100), one.Last.Bounds);
            Assert.True(one.Links.Keep(5, out bool failed) && !failed);
            one.Last.Bounds = default;
            Assert.True(one.Links.Keep(5, out _));
            Assert.Equal(default, one.Last.Bounds);
            (dx8.ResolutionWidth, dx8.ResolutionHeight) = (1280, 960);
            Assert.True(one.Links.Keep(5, out _));
            Assert.Equal(new EnbUiRect(460, 420, 400, 200), one.Last.Bounds);
            Assert.Single(one.Pages);
            EnbAllocations.None(300, () => one.Links.Keep(5, out _));
        }
        finally { (dx8.ResolutionWidth, dx8.ResolutionHeight) = (width, height); }
    });

    /// <summary>The installed client cannot be read: no page, and the log says what Windows says of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhyAnAddressCannotBeRead()
    {
        string file = Path.Combine(Path.GetTempPath(), "enb-address-" + Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            List<string> said = [];
            var browser = new Browser();
            var links = new EnbBrowserLinks(browser.Host, file) { Log = said.Add };
            links.Open(EnbWebLinks.StationNews, in s_box, default);
            using (new FileStream(file, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) links.Open(EnbWebLinks.StationNews, in s_box, default);
            Assert.Empty(browser.Pages);
            Assert.Equal(2, said.Count);
            Assert.StartsWith("BROWSER: the address of page 3 could not be read out of client.exe: FileNotFoundException 0x80070002, ", said[0], StringComparison.Ordinal);
            Assert.StartsWith("BROWSER: the address of page 3 could not be read out of client.exe: IOException 0x80070020, ", said[1], StringComparison.Ordinal);
            Assert.All(said, line => Assert.DoesNotContain("enb-address", line, StringComparison.Ordinal));
        }
        finally { File.Delete(file); }
    }

    /// <summary>Which page a number is, and what is no page: nothing of this PC, whatever a server names.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhichPagesThereAre() => Rig.With(rig =>
    {
        var browser = new Browser();
        var links = browser.Links;
        links.SetCharacter(-77);
        for (int number = -2; number < 11; number++)
        {
            browser.Pages.Clear();
            links.Open(number, in s_box, "\0"u8);
            bool has = number is 0 or 1 or 2 or 3 or 5 or 6;
            Assert.Equal((number, has, number is >= 0 and <= EnbWebLinks.LauncherNews), (number, browser.Pages.Count == 1, links.Open34));
            Assert.Equal(has, links.IsActive(number));
            if (has)
            {
                Assert.Equal((EnbWebLinks.AddressOf(Client, number), "characterid=-77&lkey=", "who"), (browser.Last.Address, browser.Last.Query, browser.Last.Profile));
                Assert.DoesNotContain("lkey", browser.Last.Address.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
            }
            links.Close(number);
            Assert.Equal((false, false), (links.Open34, links.IsActive(number)));
            if (has) Assert.True(browser.Last.Gone);
        }

        // A page that is named.
        links.Open(1, in s_box, "http://127.0.0.1/a?b=1\0rest"u8);
        Assert.Equal("http://127.0.0.1/a?b=1", browser.Last.Address.AbsoluteUri);
        // The question "HTML": what it says, and nothing goes along with it.
        links.Open(7, in s_box, "about:<html><body>\xE9+/=</body><html>\0"u8);
        const string Begin = "data:text/html;charset=iso-8859-1;base64,";
        Assert.StartsWith(Begin, browser.Last.Address.OriginalString, StringComparison.Ordinal);
        Assert.Equal(("<html><body>\u00C3\u00A9+/=</body><html>", ""), (Encoding.Latin1.GetString(Convert.FromBase64String(browser.Last.Address.OriginalString[Begin.Length..])), browser.Last.Query));
        Assert.True(browser.Pages.Count > 1);
        links.Open(7, in s_box, Encoding.Latin1.GetBytes("about:<" + new string('x', 200_000) + "\0"));
        Assert.True(browser.Last.Address.OriginalString.Length > 200_000);
        links.Open(1, in s_box, Encoding.Latin1.GetBytes("http://a/" + new string('x', 200_000) + "\0"));   // too long or not, it does not stop the game

        foreach (string page in new[] { "file:///C:/Windows/win.ini", "C:\\Windows\\win.ini", "javascript:alert(1)", "ftp://127.0.0.1/", "http://name:word@127.0.0.1/", "about:blank", "data:text/html,x", "news", "ms-settings:" })
        {
            links.Open(1, in s_box, "http://127.0.0.1/\0"u8);
            browser.Pages.Clear();
            links.Open(1, in s_box, Encoding.Latin1.GetBytes(page + "\0"));
            Assert.Equal((page, 0, false), (page, browser.Pages.Count, links.IsActive(1)));    // and the one before it is gone
            links.Show(Encoding.Latin1.GetBytes(page + "\0"), true);
            links.End();
            Assert.Empty(browser.Outside);
        }
    });

    /// <summary>007CB2E0 and 007CB3D0: a page for the end of the program; the first one stays, but when another one has to be it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APageForTheEnd() => Rig.With(rig =>
    {
        var browser = new Browser();
        browser.Links.End();
        Assert.Empty(browser.Outside);
        browser.Links.Show("http://a/\0"u8, false);
        browser.Links.Show("http://b/\0"u8, false);
        Assert.Empty(browser.Outside);
        browser.Links.Open(2, in s_box, default);
        browser.Links.End();
        Assert.Equal([new Uri("http://a/")], browser.Outside);
        Assert.Equal((true, false), (browser.Last.Gone, browser.Links.Open34));
        browser.Links.End();
        Assert.Single(browser.Outside);
        browser.Links.Show("http://a/\0"u8, false);
        browser.Links.Show("http://b/\0"u8, true);
        browser.Links.End();
        Assert.Equal(new Uri("http://b/"), browser.Outside[^1]);
    });

    /// <summary>The earlier client's browser under it: shown when it has loaded; gone when it fails or the player leaves it; what a page that is gone still says changes nothing; and nobody listens to what a page asks of the game.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePagesInTodaysBrowser() => Rig.With(rig =>
    {
        var browser = new Browser();
        var host = browser.Host;
        browser.Links.Open(5, in s_box, default);
        var first = browser.Last;
        Assert.Equal((false, true, false), (first.IsVisible, host.IsOpen(5), first.Asked));
        first.Loads();
        Assert.True(first.IsVisible);
        Assert.Equal([true], browser.Pointer);
        browser.Links.Open(6, in s_box, default);
        Assert.Equal([true], browser.Pointer);
        browser.Last.Escape();
        Assert.Equal((false, true, false, false), (host.IsOpen(6), host.IsOpen(5), host.HasFailed(6), first.Gone));
        Assert.Equal([true], browser.Pointer);

        // The same number again: the one that was there goes, and nothing it says counts.
        browser.Links.Open(5, in s_box, default);
        var second = browser.Last;
        Assert.Equal((true, false), (first.Gone, second.Gone));
        first.IsVisible = false;
        first.Loads();
        first.Fails();
        first.Escape();
        Assert.Equal((false, false, true, false, false), (first.IsVisible, second.IsVisible, host.IsOpen(5), host.HasFailed(5), second.Gone));

        // The first time it is asked for once more by itself, in the same place, and nothing is said; the second time it has failed.
        int pages = browser.Pages.Count;
        second.Fails();
        Assert.Equal((true, true, false, pages), (second.Gone, browser.Links.Keep(5, out bool tells), tells, browser.Pages.Count));
        browser.Links.Put(5, 30, 40, 500, 300);
        browser.Now += EnbBrowserPages.Pause - 1;
        Assert.True(browser.Links.Keep(5, out tells) && browser.Pages.Count == pages);
        browser.Now++;
        Assert.True(browser.Links.Keep(5, out tells) && browser.Pages.Count == pages + 1);
        var third = browser.Last;
        Assert.Equal((second.Address, second.Query, new EnbUiRect(30, 40, 500, 300)), (third.Address, third.Query, third.Bounds));
        third.Fails();
        Assert.Equal((true, false, true), (third.Gone, host.IsOpen(5), host.HasFailed(5)));
        Assert.False(browser.Links.Keep(5, out bool failed));
        Assert.True(failed);
        Assert.Equal([true, false, true, false], browser.Pointer);
        browser.Links.Close(5);
        Assert.False(host.HasFailed(5));

        // A browser that does not start.
        foreach (var fault in new Exception[] { new InvalidOperationException(), new DllNotFoundException(), new IOException(), new ArgumentException() })
        {
            browser.Fault = fault;
            browser.Links.Open(5, in s_box, default);
            Assert.False(browser.Links.Keep(5, out failed));
            Assert.True(failed);
            browser.Fault = null;
            browser.Links.Open(5, in s_box, default);
            Assert.False(host.HasFailed(5));
            browser.Links.Close(5);
        }
        Assert.Equal(browser.Pointer.Count / 2 * 2, browser.Pointer.Count);
        // One is there, and the next under its number does not start: none is there.
        browser.Links.Open(5, in s_box, default);
        Assert.True(browser.Pointer[^1]);
        browser.Fault = new InvalidOperationException();
        browser.Links.Open(5, in s_box, default);
        Assert.False(browser.Pointer[^1]);
        browser.Fault = null;
        browser.Links.Open(5, in s_box, default);
        host.Dispose();
        Assert.True(browser.Last.Gone);
        host.ShowOutside(new Uri("file:///C:/a.exe"));
        Assert.Empty(browser.Outside);
    });

    /// <summary>What a page may open (<see cref="BrowserPageRules"/>).</summary>
    [Fact]
    public void WhereAPageMayGo()
    {
        const string Text = "data:text/html;charset=iso-8859-1;base64,PGI+";
        string asks = "https://" + EnbWikiPages.PageRequestHost + "/a";
        foreach (var (address, kind, value, verdict, target) in new (string, int, string, string, string?)[]
        {
            ("http://h/news", 4, "http://h/news?q=1", "Loads", "http://h/news?q=1"),
            ("http://h/news", 4, "http://h/other", "Navigates", "http://h/other?q=1"),
            ("http://h/news", 4, "https://elsewhere/x", "Loads", "https://elsewhere/x"),        // and nothing of the player goes there
            ("http://h/news", 5, "https://elsewhere/x", "Navigates", "https://elsewhere/x"),
            ("http://h/news", 4, "about:blank", "Loads", null),
            ("http://h/news", 4, "file:///C:/Windows/win.ini", "Refused", null),
            ("http://h/news", 5, "javascript:1", "Refused", null),
            ("http://h/news", 4, "steam://run/1", "Refused", null),
            ("http://h/news", 4, Text, "Refused", null),
            ("http://h/news", 4, "nothing", "Refused", null),
            ("http://h/news", 4, asks, "Asks", asks),
            (Text, 4, Text, "Loads", null),
            (Text, 5, Text, "Refused", null),
            (Text, 4, "http://h/", "Refused", null),
            (Text, 5, "http://h/", "Refused", null),
            (Text, 4, asks, "Refused", null),
            (Text, 4, "file:///C:/", "Refused", null),
        })
        {
            var said = BrowserPageRules.Decide(kind, value, new Uri(address), "q=1", out var to);
            Assert.Equal((address, value, verdict, target), (address, value, said.ToString(), to?.AbsoluteUri));
        }
        foreach (var (page, may) in new[] { ("http://h/", true), ("https://h/", true), (Text, true), ("file:///C:/a.html", false), ("data:application/x,1", false), ("about:blank", false) })
            Assert.Equal((page, may), (page, BrowserPageRules.MayOpen(new Uri(page))));
    }

    private static EnbStationNewsWindow Open(EnbItemsTestWorld world, EnbAnalyzeWindowTests.Station station)
    {
        // 0069F8F0, case 9: made for the client, loaded, into the view and open.
        var window = new EnbStationNewsWindow(world);
        window.Load();
        window.SetView(station, true);
        return window;
    }

    private static object MaterialOf(EnbUiButtonGadget button)
    {
        var info = button.Object30!.GetMaterialInfo();
        var first = info.VertexMaterials[0]!;
        info.ReleaseRef();
        return first;
    }

    private static void Frame(Rig rig, EnbUiView view)
    {
        rig.Pass(20);
        view.UpdateView();
    }

    /// <summary>The terminal with the news (JWEB00): the page twenty frames after the window, over its part; the two buttons and Escape, which ask the station; and the ways a page can go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewsOfAStation() => EnbAnalyzeWindowTests.With((rig, world, station, _) =>
    {
        List<string> sounds = [];
        EnbRslSoundSystem.LoadAudioResource = (name, kind) =>
        {
            sounds.Add(EnbRslSoundSystem.Text(name) + " " + kind);
            return null;
        };
        var browser = new Browser();
        IEnbBrowserLinks.Instance = browser.Links;
        var mouse = (EnbItemsTestWorld.Pointer)((IEnbInterfaceClient)world).GetSClient()!.Mouse1274;
        var window = Open(world, station);
        Assert.Equal((true, true), (window.Open7C, mouse.Hidden));
        Assert.True(window.Button(0) is not null && window.Button(1) is not null);
        var (exit, other) = (window.Button(0)!, window.Button(1)!);
        Assert.NotSame(exit.Object30, other.Object30);
        List<object> chained = [];
        for (var node = window.Mesh84.Chain20.Head4; node is not null; node = node.Next0) chained.Add(node.View4!);
        Assert.Equal([other, exit], chained);
        var box01 = window.Mesh84.Model1C!.GetSubObjectByName("Box01")!;
        int backs = 0;
        for (var all = new EnbGadgetIterator(station.Gadgets2C!); all.Current() is { } gadget; all.Next()) if (gadget is EnbWindowBackGadget back && back.Object30 == box01) backs++;
        Assert.Equal(1, backs);
        box01.ReleaseRef();
        // The buttons of two windows have materials of their own: one can be dimmed without the other.
        var second = new EnbStationNewsWindow(world);
        second.Load();
        Assert.NotSame(MaterialOf(exit), MaterialOf(second.Button(0)!));
        second.Release();
        for (int i = 0; i < 19; i++) Frame(rig, station);
        Assert.Empty(browser.Pages);
        Frame(rig, station);
        Assert.Equal(EnbWebLinks.AddressOf(Client, 3), Assert.Single(browser.Pages).Address);
        Assert.True(browser.Last.Bounds is { X: 0, Y: 171, Width: 1024, Height: > 200 and < 597 });     // the whole width of 1024 x 768
        for (int i = 0; i < 30; i++) Frame(rig, station);
        Assert.Single(browser.Pages);
        EnbAllocations.None(200, () => Frame(rig, station));

        Assert.Empty(station.Calls);
        foreach (var key in new[] { (ushort)window.Button(0)!.Number04, (ushort)window.Button(1)!.Number04, (ushort)0x1B })
        {
            var e = new EnbInputEvent { Key = key };
            Assert.True(station.Dispatcher04.Dispatch(in e));
            Assert.Equal(["leave"], station.Calls);
            Assert.Equal(["INTERFACE_MenuSlide01C.wav 2"], sounds);
            station.Calls.Clear();
            sounds.Clear();
        }
        Assert.False(window.OnAction(3) || window.OnAction(0) || window.OnAction(4));
        window.SetView(null, false);
        Assert.Equal((false, true, false), (window.Open7C, browser.Last.Gone, mouse.Hidden));
        window.Release();

        // Left with Escape in the page: the station is asked once, and nothing is said. A page that fails: it is told as well.
        foreach (bool fails in new[] { false, true })
        {
            world.Chat.Clear();
            window = Open(world, station);
            for (int i = 0; i < 25; i++) Frame(rig, station);
            Assert.Empty(station.Calls);
            if (fails) browser.FailsTwice(EnbWebLinks.StationNews);
            else browser.Last.Escape();
            for (int i = 0; i < 5; i++) Frame(rig, station);
            Assert.Equal(["leave"], station.Calls);
            // Opened once more, it asks once more.
            window.Close();
            window.Open();
            for (int i = 0; i < 25; i++) Frame(rig, station);
            Assert.Equal(["leave"], station.Calls);
            browser.Last.Escape();
            for (int i = 0; i < 5; i++) Frame(rig, station);
            Assert.Equal(["leave", "leave"], station.Calls);
            Assert.Equal(fails ? 1 : 0, world.Chat.Count(line => line.Contains("The page could not be opened.", StringComparison.Ordinal)));
            station.Calls.Clear();
            window.SetView(null, false);
            window.Release();
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTerminalsLeaveNothing() => EnbAnalyzeWindowTests.With((rig, world, station, _) =>
    {
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var browser = new Browser();
        IEnbBrowserLinks.Instance = browser.Links;
        void Once(int i)
        {
            var window = Open(world, station);
            for (int k = 0; k < 15 + i % 10; k++) Frame(rig, station);
            window.SetView(null, false);
            window.Release();
            Assert.All(browser.Pages, page => Assert.True(page.Gone));
            browser.Pages.Clear();
            browser.Pages.TrimExcess();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        (long, long, long, long, long, long) Now() => (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        for (int i = 0; i < 12; i++) Once(i);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_jweb00.ini"));
        var before = Now();
        for (int i = 0; i < 100; i++) Once(i);
        Assert.Equal(before, Now());
        Assert.False(browser.Links.IsActive(3));
    });
}
