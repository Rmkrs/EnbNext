using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;

namespace EnbNext.Net7.Tests;

/// <summary>Megan introduces herself to a new player only. Who has entered the game once is none (0055D2DE, 00616B22 -> 006AD3E0), by the file of Retail beside client.exe or by Next's own startup.json.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostKnownPlayerTests
{
    // What she says first, in a client that has just started.
    private static string FirstWords(EnbHostLoopTests.Client client)
    {
        string? said = null;
        client.Until(() => (said = EnbTutorialManager.Current?.Step?.Name is { } name ? Encoding.Latin1.GetString(name).TrimEnd('\0') : null) is not null, "her greeting");
        return said!;
    }

    private static void In(Action<string, Server> body)
    {
        string root = Path.Combine(Path.GetTempPath(), "enb-first-" + Guid.NewGuid().ToString("N"));
        try { EnbHostLoopTests.Alone(server => body(root, server)); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    /// <summary>Whether he presses the button of his character or the start's arguments (a shortcut, a group) bring him in.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewPlayerIsNewUntilHeHasEnteredTheGame(bool byArguments) => In((root, server) =>
    {
        string folder = Path.Combine(root, "player");
        for (int start = 0; start < 2; start++)     // he only looked at the login: still new
        {
            using var client = new EnbHostLoopTests.Client(root, server, folder: folder);
            Assert.Equal("Welcome", FirstWords(client));
            Assert.False(client.Host.World.TutorialCompleted);
            if (start == 1 && !byArguments) Enter(client);
        }

        if (byArguments)
        {
            using var client = new EnbHostLoopTests.Client(root, server, folder: folder, login: StartupLogin.ForMember("madeup", "Aaa", EnbHostProgram.Servers[0]));
            client.Until(() => client.Host.Session is not null, "the session");
        }

        using var again = new EnbHostLoopTests.Client(root, server, folder: folder);
        Assert.True(again.Host.World.TutorialCompleted);
        Assert.StartsWith("ReturningUser", FirstWords(again));
        Assert.False(File.Exists(Path.Combine(folder, "tutorial.dat")));       // Next keeps it in its own file
    });

    // By the screen of the characters: the first one, and the button that goes on.
    private static unsafe void Enter(EnbHostLoopTests.Client client)
    {
        var login = client.Login();
        fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        login.SetMode(EnbLoginTask.ModeLogsIn);
        client.Until(() => login.View10?.Screen1B4 is EnbAvatarInterface { WaitsF9: false, ComesFC: false } screen && screen.ThereE4[0] && screen.OnAction(1) && screen.Chosen90 == 0, "the characters");
        client.Until(() => client.Host.Session is not null || login.View10?.Screen1B4 is EnbAvatarInterface screen && screen.OnAction(EnbAvatarInterface.ActionContinue) && client.Host.Session is not null, "the session");
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoHasPlayedRetailOrPublicIsNotNew(bool retail) => In((root, server) =>
    {
        using var client = new EnbHostLoopTests.Client(root, server, files: folder =>
        {
            if (retail) File.WriteAllBytes(Path.Combine(folder, "tutorial.dat"), new byte[32]);        // 006AD3E0 writes 32 bytes; nobody looks at them
            else File.WriteAllText(Path.Combine(folder, "startup.json"), "{\"IntroductoryTutorialCompleted\":true}");
        });
        Assert.True(client.Host.World.TutorialCompleted);
        Assert.StartsWith("ReturningUser", FirstWords(client));
    });
}
