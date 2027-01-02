using EnbNext.Engine;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The options of the Modern UI in the whole ported client, as the program makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextOptionsProgramTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-options-window-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>Whose the settings of a category are: the row stands where the earlier client's window has it, holds at once and for its own section alone, also with Cancel; what he had changed on the page stays; another client of his that says so is seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ForAllHisCharactersOrEachHisOwn() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        _ = NextCatalogueAndMusicProgramTests.Enters(client);
        var (own, pages, chat) = (client.Own, client.Own.Things!.OptionPages, Assert.IsAssignableFrom<EnbChatPanel>(client.Host.Session!.ChatPanel));
        chat.SetNextOptionsPage(1);
        client.Until(() => pages.IsOpen, "the options");
        string[] sections = [IEnbOwnScopes.Game, IEnbOwnScopes.Navigation, IEnbOwnScopes.Chat, IEnbOwnScopes.Multibox];
        var found = new List<string>();
        foreach (var (category, _) in pages.Categories)
        {
            if (category is "credits" or "setup") continue;
            pages.Select(category);
            var row = pages.Rows.SingleOrDefault(static r => r.Id.StartsWith("scope/", StringComparison.Ordinal));
            if (row is null) continue;
            found.Add(category + ": " + row.Label);
            Assert.Same(row, pages.Rows[0]);
            string section = row.Id[6..];
            Assert.Equal((0, "Each character"), (row.Value, row.ValueText));
            pages.Choose(row.Id, 2);
            pages.Choose(row.Id, 1);
            Assert.All(sections, s => Assert.Equal((s, s == section), (s, own.IsForAll(s))));
            Assert.Equal((1, "All characters"), (pages.Rows[0].Value, pages.Rows[0].ValueText));
            own.SetForAll(section, false); // as when another client of his says so
            Assert.Equal(0, pages.Rows[0].Value);
        }

        Assert.DoesNotContain("fonts", pages.Categories.Select(static c => c.Key)); // that page is for the chat of the original interface
        Assert.Equal(["camera: Game options for", "interface: Game options for", "chatcolors: Game options for", "navigation: Navigation and UI layout for", "modern: Chat tabs for"], found);
        pages.Select("navigation");
        string planner = pages.Rows.Single(static r => r.Label == "Enable Route Planner").Id;
        bool was = own.Options.Kept.RoutePlanner;
        pages.Toggle(planner);
        pages.Choose("scope/navigation", 1);
        Assert.Equal(!was, pages.Rows.Single(r => r.Id == planner).On);
        pages.Cancel();
        client.Until(() => !pages.IsOpen, "the game");
        Assert.Equal((true, was), (own.IsForAll(IEnbOwnScopes.Navigation), own.Options.Kept.RoutePlanner));
        client.Host.End();
    });

    /// <summary>A color of the chat with the mouse and the keys, as Windows sends them: the lines have it at once, no key reaches the ship, Escape takes back one step after the other, and what OK keeps is there in the next session.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeChoosesAColourOfTheChat() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the Modern UI");
        var (things, panel) = (client.Own.Things!, (EnbChatPanel)session.ChatPanel!);
        var (window, pages, chat) = (things.Options, things.OptionPages, things.Modern!.Chat);
        var still = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).Way144;
        void Still() => Assert.Equal(still, ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).Way144);
        EnbOwnWindow.Hit Of(int part, int index = 0) => window.Hits.Last(h => (h.Part, h.Index) == (part, index));
        void Open()
        {
            panel.SetNextOptionsPage(1);
            client.Until(() => window.IsOpen, "the options");
            hands.Heard();
            hands.Click(window, Of(EnbOwnOptions.Category, pages.Categories.Select(static (c, i) => (c.Key, i)).Single(static c => c.Key == "chatcolors").i));
            Assert.Equal("chatcolors", pages.Category);
        }

        int Guild() => pages.Rows.Select(static (r, i) => (r.Label, i)).Single(static r => r.Label == "Guild").i;
        Open();
        var first = chat.ColourOf(8);
        hands.Click(window, Of(EnbOwnOptions.Colour, Guild()));
        hands.Click(window, Of(EnbOwnOptions.Wheels));
        Assert.Equal(new(1, 1, 1), chat.ColourOf(8));
        hands.Click(window, Of(EnbOwnWindow.Line));
        hands.Paste("#8FED8F");
        Assert.Equal(new(143 / 255f, 237 / 255f, 143 / 255f), chat.ColourOf(8));
        hands.Click(window, Of(EnbOwnWindow.ClearLine));
        hands.Type("aaddff", Still);
        Assert.Equal(("aaddff", new(170 / 255f, 221 / 255f, 1)), (window.Code.Text, chat.ColourOf(8)));
        hands.Escape();
        Assert.Equal((false, true), (window.Code.IsTyping, window.Hits.Any(static h => h.Part == EnbOwnOptions.Wheels)));
        hands.Escape();
        Assert.Equal((first, true, false), (chat.ColourOf(8), window.IsOpen, window.Hits.Any(static h => h.Part == EnbOwnOptions.Wheels)));
        hands.Escape();
        client.Until(() => !window.IsOpen && panel.Page104 is null, "the game");

        Open();
        hands.Click(window, Of(EnbOwnOptions.Colour, Guild()));
        hands.Click(window, Of(EnbOwnOptions.Wheels));
        hands.Enter();
        Assert.True(window.IsOpen);
        hands.Click(window, Of(EnbOwnOptions.Ok));
        client.Until(() => !window.IsOpen && panel.Page104 is null, "the game again");
        Still();
        Assert.Equal(new(1, 1, 1), chat.ColourOf(8));
        Assert.Empty(client.Told);
        client.Host.End();
        string file = Assert.Single(Directory.GetFiles(Path.Combine(client.Folder, "output"), "player*_options.ini"));
        Assert.Matches("OptionName=Color_Guild\\s+OptionValue=1.000000,1.000000,1.000000", File.ReadAllText(file));
    });

    /// <summary>From the quit menu into the window; each category opens and is drawn, and a quiet frame of it makes nothing; what he changes is in his file, also that he takes retail's interface, and then the client's own menu is there again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeChoosesInIt() => EnbHostLoopTests.Alone(server =>
    {
        string? shown = null;
        using var client = new Whole(_root, server, choices: new(ModernUi: true)) { OnShowFolder = folder => shown = folder };
        var quit = NextCatalogueAndMusicProgramTests.Enters(client).Chat.Quit;
        var (things, chat) = (client.Own.Things!, Assert.IsAssignableFrom<EnbChatPanel>(client.Host.Session!.ChatPanel));
        var (window, pages) = (things.Options, things.OptionPages);
        void Turn(int frames)
        {
            for (int i = 0; i < frames; i++) Assert.True(client.Host.Turn());
        }

        chat.SetNextOptionsPage(2);
        client.Until(() => quit.IsOpen, "the quit menu");
        ((EnbQuitWindow)chat.Page104!).GoToOptions();
        client.Until(() => window.IsOpen, "the options");
        Assert.False(quit.IsOpen);
        var menu = Assert.IsType<EnbOptionsMenuWindow>(chat.Page104);
        Assert.True(EnbOwnInterface.Replaces(menu.Key));
        foreach (var (category, _) in pages.Categories)
        {
            if (category is "credits" or "setup") continue;
            pages.Select(category);
            Turn(30);
            Assert.Equal((category, true), (pages.Category, window.IsOpen));
            Assert.NotEmpty(pages.Rows);
            Assert.Null(pages.Error);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) _ = pages.Rows;
            pages.Step();
            Assert.Equal((category, 0L), (category, GC.GetAllocatedBytesForCurrentThread() - before));
        }

        pages.Select("modern");
        pages.Press(pages.Rows[^1].Id);
        Assert.NotNull(shown);
        Assert.True(Directory.Exists(shown) && shown.StartsWith(client.Folder, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(client.Told);
        client.OnShowFolder = static _ => throw new IOException("madeup");
        pages.Press(pages.Rows[^1].Id);
        string told = Assert.Single(client.Told);
        Assert.Contains("the logs", told);
        Assert.DoesNotContain("madeup", told);
        pages.Toggle(pages.Rows.Single(static r => r.Label == "Show the time of each message").Id);
        pages.Toggle(pages.Rows.Single(static r => r.Label == "Enable Modern UI").Id);
        client.Until(() => things.Modern is null, "retail's interface");
        Turn(3);
        Assert.True(window.IsOpen && EnbOwnInterface.Replaces(menu.Key) && client.Host.Window.Preferences.QualityOfLife!.ModernUi);
        pages.Cancel();
        client.Until(() => things.Modern is not null && !window.IsOpen && chat.Page104 is null, "the Modern UI again");

        chat.SetNextOptionsPage(1);
        client.Until(() => window.IsOpen, "the options again");
        pages.Select("modern");
        pages.Toggle(pages.Rows.Single(static r => r.Label == "Enable Modern UI").Id);
        Turn(3);
        pages.Ok();
        client.Until(() => !window.IsOpen && chat.Page104 is null, "the game");
        Assert.False(client.Host.Window.Preferences.QualityOfLife!.ModernUi);
        chat.SetNextOptionsPage(1);
        client.Until(() => chat.Page104 is EnbOptionsMenuWindow, "the client's own menu");
        Turn(3);
        Assert.False(window.IsOpen);
        Assert.False(EnbOwnInterface.Replaces(chat.Page104!.Key));
        Assert.Equal([told], client.Told);

        // The game ends while something is only shown: it is not kept, and nothing of the window stays.
        client.Host.Window.Change(static p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = true } });
        client.Until(() => window.IsOpen, "the options once more");
        pages.Select("quality");
        pages.Toggle(pages.Rows.Single(static r => r.Label == "Auto form up").Id);
        var own = client.Own.Options;
        Assert.True(own.Now.AutoFormUp && !own.Kept.Quality.AutoFormUp);
        client.Host.End();
        Assert.False(own.Now.AutoFormUp || window.IsOpen || pages.IsOpen);
    });
}
