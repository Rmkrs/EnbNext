using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The keys of the catalogue of the items and of the quit menu as Windows sends them, through the whole ported client as the program makes it (<see cref="NextTypingTests.Hands"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextWindowKeysTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-window-keys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>What is typed in the line of the catalogue stands there and does nothing else in the game; the cross in the line empties it and he types on; the first Escape empties it too, the second closes the window.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePlayerSearchesTheCatalogue(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, station);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var modern = client.Own.Things!.Modern!;
        var items = modern.Items;
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        var still = cockpit.Way144;
        Assert.True(items.Toggle());
        client.Until(() => items.Found.Count > 0, "the items");
        int all = items.Found.Count;
        hands.Click(items, items.Hits.Single(static h => h.Part == EnbOwnWindow.Line));
        Assert.True(items.Search.IsTyping);
        hands.Type("beam weapon", () => Assert.Equal(still, cockpit.Way144));
        Assert.Equal("beam weapon", items.Search.Text);
        Assert.InRange(items.Found.Count, 1, all - 1);
        hands.Click(items, items.Hits.Single(static h => h.Part == EnbOwnWindow.ClearLine));
        hands.Turns(3);
        Assert.Equal(("", all, true), (items.Search.Text, items.Found.Count, items.Search.IsTyping));
        hands.Type("beam", () => Assert.Equal(still, cockpit.Way144));
        Assert.Equal("beam", items.Search.Text);
        Assert.InRange(items.Found.Count, 1, all - 1);
        Assert.False(modern.Chat.Local.IsOpen || modern.Chat.Maps.Sector.IsOpen);
        Assert.False(((EnbPlayerWindows)session.Player1284!).IsOpen(EnbPlayerWindows.Cargo));
        hands.Escape();
        Assert.Equal(("", all, false, true), (items.Search.Text, items.Found.Count, items.Search.IsTyping, items.IsOpen));
        hands.Escape();
        Assert.False(items.IsOpen);
        Assert.Null(((EnbChatPanel)session.ChatPanel!).Page104);
        Assert.Empty(client.Told);
    });

    /// <summary>"Edit mode" with the mouse, in space and in a station: pressed and left again it does nothing; a click closes the menu, and he can move the parts of the interface.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EditModeWithTheMouse(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, station);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var (quit, editor, chat) = (client.Own.Things!.Modern!.Chat.Quit, client.Own.Things.Editor, (EnbChatPanel)session.ChatPanel!);
        chat.SetNextOptionsPage(2);
        client.Until(() => quit.IsOpen && quit.Hits.Count > 0, "the quit menu");
        EnbOwnWindow.Hit Place(int part) => quit.Hits.Single(h => h.Part == part);
        hands.Move(quit.Desk, Place(EnbOwnQuit.ToEdit).Bounds.Center);
        hands.Button(true);
        hands.Move(quit.Desk, new(2, 2));
        hands.Button(false);
        hands.Turns(3);
        Assert.Equal((true, false), (quit.IsOpen, editor.IsOpen));
        hands.Click(quit, Place(EnbOwnQuit.ToEdit));
        hands.Turns(3);
        Assert.Equal((false, true), (quit.IsOpen, editor.IsOpen));
        Assert.Null(chat.Page104);
        Assert.Equal(0, session.LogoffKind138C);
        editor.Editor.Cancel();
        client.Until(() => !editor.IsOpen, "the game after Edit mode");
        hands.Turns(3);
        Assert.False(quit.IsOpen);
        Assert.Empty(client.Told);
    });

    /// <summary>Escape leaves the quit menu, and nothing is behind it that opens; "Cancel" does the same with the mouse.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapeLeavesTheQuitMenu(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, station);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var quit = client.Own.Things!.Modern!.Chat.Quit;
        var chat = (EnbChatPanel)session.ChatPanel!;
        for (int way = 0; way < 2; way++)
        {
            chat.SetNextOptionsPage(2);
            client.Until(() => quit.IsOpen && quit.Hits.Count > 0, "the quit menu");
            if (way == 0) hands.Escape();
            else hands.Click(quit, quit.Hits.Single(static h => (h.Part, h.Index) == (EnbOwnQuit.Press, EnbQuitWindow.Stay)));
            hands.Turns(3);
            Assert.False(quit.IsOpen);
            Assert.Null(chat.Page104);
            Assert.Equal(0, session.LogoffKind138C);
        }

        Assert.Empty(client.Told);
    });
}
