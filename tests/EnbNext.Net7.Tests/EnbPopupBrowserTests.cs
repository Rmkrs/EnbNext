using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The window with a page of the browser (005DAE90..005DB660), opened from the menus of the chat of a client that made itself. The browser is a stand-in: nothing opens on the PC.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPopupBrowserTests : IDisposable
{
    private const int Exit = 1, HelpKey = 0x10;
    private readonly EnbChatCommandTests _client = new();
    private readonly IEnbBrowserLinks? _before = IEnbBrowserLinks.Instance;
    private readonly Browser _browser = new();

    public EnbPopupBrowserTests() => IEnbBrowserLinks.Instance = _browser;

    public void Dispose()
    {
        IEnbBrowserLinks.Instance = _before;
        _client.Dispose();
    }

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public EnbAABoxClass Box;
        public bool Quiet;
        public bool Open34 { get; set; }
        public bool? OverPage { get; set; }
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page)
        {
            Open34 = true;
            Box = box;
            if (!Quiet) Did.Add($"open {number} {Encoding.Latin1.GetString(page)}|");
        }
        public void Close(int number)
        {
            Open34 = false;
            if (!Quiet) Did.Add("close " + number);
        }
        public bool IsActive(int number) => Open34;
        public void Put(int number, int x, int y, int width, int height) => throw new InvalidOperationException();
        public bool Keep(int number, out bool failed) => !(failed = false);
        public void SetCharacter(long id) { }
        public void Show(ReadOnlySpan<byte> page, bool always) => throw new InvalidOperationException();
    }

    private static void Frame(EnbSClient client) => EnbChatCommandTests.Frame(client);

    // The player opens the menu that has it, and takes it.
    private static void Choose(EnbSClient client, string name)
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        for (int menu = 0; menu < chat.MenusC0.Length; menu++)
        {
            Assert.True(chat.OnAction(8 + menu));
            var box = chat.MenusC0[menu]!;
            for (int i = 0; box.GetText(i).Length > 1; i++)
            {
                if (Encoding.ASCII.GetString(box.GetText(i)[..^1]) != name) continue;
                box.Select(i);
                Frame(client);
                return;
            }
        }
        throw new InvalidOperationException("no menu has it");
    }

    private static string TitleOf(EnbPopupBrowserWindow page) => Encoding.Latin1.GetString(EnbAttachedTexts.Instance!.Get("TITLE_JWEB01\0"u8, page.Model84).Text.Text).TrimEnd('\0').Trim();

    // From the first frame of the window: the page comes in the fifth, and once.
    private void PageComes(EnbSClient client, EnbPopupBrowserWindow page, string opens)
    {
        for (int i = 0; page.FramesA4 > 1; i++)
        {
            Assert.InRange(i, 0, 4);
            Assert.Empty(_browser.Did);
            Frame(client);
        }
        Assert.Empty(_browser.Did);
        for (int i = 0; i < 12; i++) Frame(client);
        Assert.Equal([opens], _browser.Did);
        var part = page.Model84!.GetSubObjectByName("BROWSER")!;
        var box = part.GetBoundingBox();
        part.ReleaseRef();
        Assert.Equal((box.Center, box.Extent), (_browser.Box.Center, _browser.Box.Extent));
        Assert.True(box.Extent is { X: > 0.1f, Y: > 0.1f });
        _browser.Did.Clear();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenusOpenAPage() => _client.With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        foreach (var (open, number, title) in new (Action, int, string)[]
        {
            (() => Choose(client, "Credits"), 5, "Credits"),
            (() => Choose(client, "Self Help"), 0, "Knowledgebase"),
            (() => chat.OnAction(HelpKey), 6, "Online Manual"),
        })
        {
            Assert.False(mouse.Hidden24);
            open();
            var page = Assert.IsType<EnbPopupBrowserWindow>(chat.PageF8);
            Assert.Equal((true, 1, number, title, true), (page.Open7C, page.Layer74, page.PageC8, TitleOf(page), mouse.Hidden24));
            Assert.InRange(page.FramesA4, 4, 5);
            Assert.NotEqual(0u, page.ExitA0!.Flags2C & 0x1000);
            PageComes(client, page, $"open {number} |");

            // As long as it is there no other comes.
            chat.OnAction(HelpKey);
            Choose(client, "Credits");
            Choose(client, "Self Help");
            chat.SetNextOptionsPage(11);
            Frame(client);
            Assert.Same(page, chat.PageF8);
            Assert.Null(chat.Page104);
            Assert.Empty(_browser.Did);

            Assert.False(page.OnAction(2));
            Assert.True(page.Open7C);
            var button = new EnbInputEvent { Key = (ushort)page.ExitA0.Number04 };
            Assert.True(client.MainView1354!.Dispatcher04.Dispatch(in button));
            Assert.Equal((false, false), (page.Open7C, mouse.Hidden24));
            Assert.Equal(["close " + number], _browser.Did);
            Frame(client);
            Assert.Null(chat.PageF8);
            Assert.Equal(["close " + number], _browser.Did);
            _browser.Did.Clear();
        }

        // From the options it lies in the middle, and goes the same way.
        chat.SetNextOptionsPage(11);
        Frame(client);
        var credits = Assert.IsType<EnbPopupBrowserWindow>(chat.Page104);
        Assert.Equal((5, "Credits", true), (credits.PageC8, TitleOf(credits), mouse.Hidden24));
        PageComes(client, credits, "open 5 |");
        Assert.True(credits.OnAction(Exit));
        Frame(client);
        Assert.Null(chat.Page104);
        _browser.Did.Clear();

        // The client ends with one that is open.
        Choose(client, "Credits");
        PageComes(client, (EnbPopupBrowserWindow)chat.PageF8!, "open 5 |");
    });

    /// <summary>What the client's end does with an open one; and one with an address of its own, without a title, without a browser.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesWhileItIsOpen()
    {
        TheMenusOpenAPage();
        Assert.Equal(["close 5"], _browser.Did);
        _browser.Did.Clear();
        _client.With(client =>
        {
            var chat = (EnbChatPanel)client.ChatPanel!;
            var mouse = (EnbInterfaceMouse)client.Mouse!;
            var page = new EnbPopupBrowserWindow(client, 1, "Tech Support\0"u8, "http://127.0.0.1/a?b=1\0"u8);
            page.Load();
            page.SetView(client.MainView1354, true);
            Assert.Equal(("Tech Support", true), (TitleOf(page), mouse.Hidden24));
            page.Open();                                    // is open
            PageComes(client, page, "open 1 http://127.0.0.1/a?b=1|");
            page.SetView(null, false);
            page.Release();
            Assert.Equal(["close 1"], _browser.Did);
            Assert.False(mouse.Hidden24);
            _browser.Did.Clear();

            page = new EnbPopupBrowserWindow(client, 2, default, default);
            page.Load();
            Assert.Equal("", TitleOf(page));
            page.Close();
            Assert.Empty(_browser.Did);                     // was not open
            page.Release();
            Assert.Empty(_browser.Did);

            IEnbBrowserLinks.Instance = null;
            Choose(client, "Credits");
            for (int i = 0; i < 9; i++) Frame(client);
            var empty = (EnbPopupBrowserWindow)chat.PageF8!;
            Assert.True(empty.Open7C);
            // A gadget that goes while its window is open: its number is another one's one day, and is no key of this window any more.
            var button = new EnbInputEvent { Key = (ushort)empty.ExitA0!.Number04 };
            empty.Gadgets64.Remove(empty.ExitA0);
            Assert.False(client.MainView1354!.Dispatcher04.Dispatch(in button));
            Assert.True(empty.Open7C);
            Assert.True(empty.OnAction(Exit));
            Frame(client);
            Assert.Null(chat.PageF8);
        });
    }

    /// <summary>Next's host says where the pointer is: then the window leaves the mouse of the game alone, which goes as long as the pointer is over the page.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void RoundThePageTheGameHasItsMouse() => _client.With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        _browser.OverPage = false;
        Choose(client, "Credits");
        PageComes(client, (EnbPopupBrowserWindow)chat.PageF8!, "open 5 |");
        Assert.Equal((false, true), (mouse.Hidden24, mouse.Sprite04!.IsNotHiddenAtAll()));
        _browser.OverPage = true;
        mouse.Update();
        Assert.Equal((false, false), (mouse.Hidden24, mouse.Sprite04!.IsNotHiddenAtAll()));
        mouse.SetPicture00515120(mouse.Picture0C == 4 ? 1 : 4); // another picture is not seen either
        mouse.Update();
        Assert.False(mouse.Sprite04!.IsNotHiddenAtAll());
        Assert.True(chat.PageF8!.OnAction(Exit));
        _browser.OverPage = false;
        mouse.Update();
        Assert.Equal((false, true), (mouse.Hidden24, mouse.Sprite04!.IsNotHiddenAtAll()));
    });

    /// <summary>Over the links and the pages that the game has, with a browser that is none: the window goes when the player leaves the page with Escape, when it fails (which the chat says, once) and when the browser does not start.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowGoesWithItsPage() => _client.With(client =>
    {
        const string Told = "11 The page could not be opened.";
        var chat = (EnbChatPanel)client.ChatPanel!;
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        var browser = new EnbBrowserLinksTests.Browser();
        IEnbBrowserLinks.Instance = browser.Links;
        int told = 0;
        for (int way = 0; way < 4; way++)
        {
            browser.Fault = way == 2 ? new InvalidOperationException() : null;
            Choose(client, "Credits");
            var page = (EnbPopupBrowserWindow)chat.PageF8!;
            int frames = 0;
            while (page.FramesA4 > 0)
            {
                Assert.True(page.Open7C);
                Frame(client);
                Assert.InRange(++frames, 1, 6);
            }
            if (way != 2)
            {
                Assert.Equal((way == 0 ? 1 : way == 1 ? 2 : 4, false), (browser.Pages.Count, browser.Last.IsVisible));
                browser.Last.Loads();
                for (int i = 0; i < 10; i++) Frame(client);
                Assert.Equal((true, true, true, false), (page.Open7C, mouse.Hidden24, browser.Last.IsVisible, browser.Last.Gone));
                if (way == 0) EnbAllocations.None(200, () => Frame(client));
                if (way == 0) browser.Last.Escape();
                else if (way == 1) browser.FailsTwice(EnbWebLinks.Credits);
                else page.OnAction(Exit);
                Assert.Equal(way != 3, page.Open7C);        // the window hears of it in its next frame
            }
            else Assert.True(page.Open7C);
            Frame(client);
            Assert.False(mouse.Hidden24);
            Frame(client);
            Assert.Null(chat.PageF8);
            Assert.True(browser.Last.Gone);
            Assert.False(browser.Links.Open34);
            if (way is 1 or 2) told++;
            Assert.Equal(told, client.Said.Count(line => line == Told));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => _client.With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        _browser.Quiet = true;
        void Once(int i)
        {
            Choose(client, i % 3 == 0 ? "Self Help" : "Credits");
            for (int k = 0; k < i % 7; k++) Frame(client);
            var page = Assert.IsType<EnbPopupBrowserWindow>(chat.PageF8);
            if (i % 2 == 0) page.OnAction(Exit);
            else chat.ClosePage();
            Frame(client);
            Assert.Null(chat.PageF8);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        (long, long, long, long, long, long) Now() => (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        for (int i = 0; i < 14; i++) Once(i);
        var before = Now();
        for (int i = 0; i < 98; i++) Once(i);
        Assert.Equal(before, Now());

        Choose(client, "Credits");
        for (int i = 0; i < 9; i++) Frame(client);
        EnbAllocations.None(300, () => Frame(client));
    });
}
