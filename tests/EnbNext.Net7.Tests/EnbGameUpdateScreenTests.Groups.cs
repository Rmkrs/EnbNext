using System.Text.Json;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Engine;
using Program = EnbNext.Net7.Tests.EnbHostProgramTests.Program;

namespace EnbNext.Net7.Tests;

// A group of accounts and an update of the game's files. No other client is started: a list has the arguments it would have had.
public sealed unsafe partial class EnbGameUpdateScreenTests
{
    private readonly List<string[]> _started = [];

    private static SavedGameAccount Account(string login, string character) => new(Guid.NewGuid(), "sunrise.net-7.org", login, [new(0, character, "Terran", "Enforcer", 12)]);

    private Program WithGroup(EnbHostNetworkTests.Server server, out SavedLoginGroup wing)
    {
        var program = Make(server);
        SavedGameAccount one = Account("one", EnbHostProgramTests.CharacterName), two = Account("two", "Bo");
        wing = new(Guid.NewGuid(), "Wing", one.Server, [new(Guid.NewGuid(), one.Id, one.Characters[0].Name), new(Guid.NewGuid(), two.Id, "Bo")]);
        File.WriteAllText(Path.Combine(program.Folder, "accounts.json"), JsonSerializer.Serialize(new[] { one, two }));
        File.WriteAllText(Path.Combine(program.Folder, "groups.json"), JsonSerializer.Serialize(new[] { wing }));
        program.Started = _started;
        return program;
    }

    private static bool IsInTheGame(EnbHostClient client) => client.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector };

    /// <summary>"--group" while there is an update: this client brings it, starts anew with the same argument, and only then starts the others, once; they come to a client that plays and look for nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupByTheArgumentsIsStartedBehindTheUpdate() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        var program = WithGroup(server, out _);
        Play(program, client => { ReadsIt(client); return false; });
        Assert.Equal(0, Run(program, "--group", "Wing"));
        Assert.Equal(["--group", "Wing"], Assert.Single(program.Again));
        Assert.Empty(_started);
        program = WithGroup(server, out var wing);
        bool skipped = false;
        Play(program, client => IsInTheGame(client) && _started.Count > 0, Now(_ =>
        {
            Serve("Client", "322", s_first);
            _web.Asked.Clear();
            var other = Update(static _ => { });
            other.Start();
            Assert.True(SpinWait.SpinUntil(() => other.Result is not null, TimeSpan.FromSeconds(60)));
            skipped = other.Result!.End == EnbUpdateEnd.Skipped && other.MayLogIn() && _web.Asked.IsEmpty;
            other.End(TimeSpan.FromSeconds(10));
            other.Dispose();
        }));
        Assert.Equal(0, Run(program, "--group", "Wing"));
        Assert.Equal(["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString()], Assert.Single(_started)[..4]);
        Assert.True(skipped);
        Assert.Empty(program.Again);
    });

    /// <summary>One that is started from the login screen before the check is over waits, is told why, and goes on by itself; and one account that he logs in with meanwhile is what he wants instead.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AGroupFromTheLoginWaits(bool changesHisMind) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.EndsWith("Version.txt", StringComparison.Ordinal)) gate.Wait(TimeSpan.FromSeconds(120)); };
        var program = WithGroup(server, out var wing);
        Play(program,
            client => Screen(client) is { ComesCA: false } && client.Login is { IsRead: true, IsBusy: false } && Task(client) is { Connected30: true },
            Now(client => client.Login!.Groups!.Refresh()),
            client => !client.Login!.IsBusy,
            Now(client =>
            {
                client.Login!.Groups!.Select(wing.Id);
                client.Login.Groups.Start();
            }),
            changesHisMind ? Presses : static _ => true, // before the dialog is there: behind it nothing can be pressed
            client =>
            {
                Assert.Empty(_started);
                return Screen(client) is { SaysUpdate: true };
            },
            For(20),
            Now(client =>
            {
                Assert.Equal("Looking for updates.", Says(client).Title);
                Assert.Equal(EnbLoginTask.ModeLogin, Task(client)!.Mode24);
                Assert.Empty(_started);
            }),
            For(5),
            Now(_ => gate.Set()),
            client =>
            {
                if (!changesHisMind) return IsInTheGame(client);
                Assert.Empty(_started);
                return IsIn(client);
            });
        try { Assert.Equal(0, Run(program)); }
        finally { gate.Set(); }
        Assert.Equal(changesHisMind ? 0 : 1, _started.Count);
        Assert.Empty(program.Told);
    });
}
