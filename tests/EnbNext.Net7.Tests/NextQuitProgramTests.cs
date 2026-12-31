using EnbNext.Engine;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The quit menu of the Modern UI in the whole ported client, as the program makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextQuitProgramTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-quit-menu-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>It comes with the client's own menu and stands for it, and goes with it; with retail's interface the client's own is there alone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItStandsForTheClientsOwn() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        var quit = NextCatalogueAndMusicProgramTests.Enters(client).Chat.Quit;
        var chat = Assert.IsAssignableFrom<EnbChatPanel>(client.Host.Session!.ChatPanel);
        Assert.False(quit.IsOpen);
        chat.SetNextOptionsPage(2);
        client.Until(() => quit.IsOpen, "the menu");
        var page = Assert.IsType<EnbQuitWindow>(chat.Page104);
        Assert.True(EnbOwnInterface.Replaces(page.Key));
        page.OnAction(EnbQuitWindow.Stay);
        client.Until(() => !quit.IsOpen && chat.Page104 is null, "the game again");
        chat.SetNextOptionsPage(2);
        client.Until(() => quit.IsOpen, "the menu once more");
        client.Host.Window.Change(static p => p with { QualityOfLife = new EnbQualityOfLifeOptions() });
        client.Until(() => client.Own.Things!.Modern is null, "retail's interface");
        Assert.False(quit.IsOpen);
        Assert.False(EnbOwnInterface.Replaces(chat.Page104!.Key));
        Assert.Empty(client.Told);
    });
}
