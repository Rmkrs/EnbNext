using System.IO.Pipes;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Engine;
using EnbNext.RetailRender;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The groups of accounts on the login screen and by the arguments, in the whole ported client. No other client is started: a list has the arguments it would have had. The pipe between them is the earlier client's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostGroupsTests : IDisposable
{
    private const string Sunrise = "sunrise.net-7.org", Test = "ptr.net-7.org";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-groups-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // The server of the tests has one character for everybody.
    private const string First = "Aaa";

    private static SavedGameAccount Account(string login, string character, string server = Sunrise) => new(Guid.NewGuid(), server, login, [new(0, character, "Terran", "Enforcer", 12)]);
    private static SavedLoginGroup Group(string name, params SavedGameAccount[] of) => new(Guid.NewGuid(), name, of[0].Server, [.. of.Select(static a => new SavedGroupMember(Guid.NewGuid(), a.Id, a.Characters[0].Name))]);
    private static string FileOf(string folder, string name) => Path.Combine(folder, name);
    private static void Write<T>(Whole client, string name, T value) => File.WriteAllText(FileOf(client.Folder, name), JsonSerializer.Serialize(value));
    private static SavedLoginGroup[] Saved(Whole client) => JsonSerializer.Deserialize<SavedLoginGroup[]>(File.ReadAllText(FileOf(client.Folder, "groups.json")))!;
    private static string Selection(Whole client) => File.ReadAllText(FileOf(client.Folder, "login-selection.json"));

    private static IEnbNextGroups Ready(Whole client)
    {
        client.Login();
        var login = client.Host.Login!;
        client.Until(() => login.IsRead && !login.IsBusy, "the accounts");
        login.Groups!.Refresh();
        client.Until(() => !login.IsBusy, "the groups");
        return login.Groups!;
    }

    private static string Words(Whole client) => string.Join(" / ", client.Told);

    /// <summary>The groups of the server that is chosen, by name; the mode and the choice are kept in Next's file.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupsOfTheServer() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", "Ann"), two = Account("two", "Bo"), far = Account("far", "Cy", Test), away = Account("away", "Di", Test);
        SavedLoginGroup wing = Group("Wing", one, two), army = Group("army", two, one), other = Group("Other", far, away);
        using var client = new Whole(_root, server, before: client =>
        {
            Write(client, "accounts.json", new[] { one, two, far, away });
            Write(client, "groups.json", new[] { wing, army, other });
            File.WriteAllText(FileOf(client.Folder, "login-selection.json"), $"{{\"Server\":\"{Sunrise}\",\"GroupMode\":true,\"Group\":\"{wing.Id}\",\"Login\":\"\"}}");
        });
        client.Login();
        var login = client.Host.Login!;
        client.Until(() => login.IsRead && !login.IsBusy, "the groups come by themselves in that mode");
        var groups = login.Groups!;
        Assert.True(groups.GroupMode);
        Assert.Equal(["army", "Wing"], Enumerable.Range(0, groups.Count).Select(groups.GetName));
        Assert.Equal((army.Id, wing.Id), (groups.GetId(0), groups.Selected));
        Assert.Equal(["one: Ann", "two: Bo"], groups.Members);
        Assert.Same(groups.Members, groups.Members);
        groups.Select(Guid.NewGuid());
        groups.Select(other.Id); // of another server
        Assert.Equal(wing.Id, groups.Selected);
        groups.Select(army.Id);
        Assert.Equal(["two: Bo", "one: Ann"], groups.Members);
        groups.GroupMode = false;
        client.Until(() => !login.IsBusy, "it is kept");
        Assert.Contains("\"GroupMode\":false", Selection(client));
        Assert.Contains(army.Id.ToString(), Selection(client));

        login.Forget(one.Id); // the groups are not read again for that
        client.Until(() => !login.IsBusy, "it is forgotten");
        Assert.Equal(["two: Bo", "Missing account: Ann"], groups.Members);

        // An account that is gone; a group that is deleted.
        Write(client, "accounts.json", new[] { one });
        groups.Refresh();
        client.Until(() => !login.IsBusy, "they are read anew");
        Assert.Equal(["Missing account: Bo", "one: Ann"], groups.Members);
        var fresh = Group("Fresh", one, two);
        Write(client, "groups.json", new[] { wing, army, other, fresh });
        groups.Delete(army.Id);
        groups.Delete(Guid.NewGuid());
        client.Until(() => !login.IsBusy, "it is deleted");
        Assert.Equal([wing.Id, other.Id, fresh.Id], Saved(client).Select(static g => g.Id));
        Assert.Equal((2, Guid.Empty, 0), (groups.Count, groups.Selected, groups.Members.Count));

        login.ChooseNextServer();
        Assert.Equal(["Other"], Enumerable.Range(0, groups.Count).Select(groups.GetName));
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
        Assert.Empty(client.Started);
    });

    /// <summary>"Compose group": a new one, one of the same name, one that is edited; who has no password, and what cannot be saved.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupIsPutTogether() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", "Ann"), two = Account("two", "Bo"), three = Account("three", "Cy");
        using var client = new Whole(_root, server, before: client =>
        {
            Write(client, "accounts.json", new[] { one, two, three });
            client.Secrets[AccountSecretStore.GameKey(Sunrise, "three")] = "";
        });
        var groups = Ready(client);
        var login = client.Host.Login!;
        Assert.Null(groups.Compose(Guid.NewGuid()));
        var made = groups.Compose(Guid.Empty)!;
        Assert.Equal((3, "", 0, "", false, false), (made.AccountCount, made.Name, made.Members.Count, made.Status, made.IsBusy, made.IsOver));
        Assert.Equal([("one", true, "Ann"), ("two", true, "Bo"), ("three", false, "Cy")], Enumerable.Range(0, 3).Select(i => (made.GetLogin(i), made.HasPassword(i), made.GetCharacter(i, made.GetCharacterCount(i) - 1))));
        Assert.Equal(two.Id, made.GetId(1));
        EnbNextMember A = new(one.Id, "Ann"), B = new(two.Id, "Bo"), C = new(three.Id, "Cy");
        made.Save("Wing", [A, C]);
        Assert.True(made.IsBusy);
        client.Until(() => !made.IsBusy, "the answer");
        Assert.Equal(("Save the game password for three before launching this group.", false), (made.Status, made.IsOver));
        Assert.False(File.Exists(FileOf(client.Folder, "groups.json")));
        made.Save("Wing", [B, A]);
        client.Until(() => made.IsOver, "it is saved");
        made.End();
        var wing = Assert.Single(Saved(client));
        Assert.Equal(("Wing", Sunrise, wing.Id), (wing.Name, wing.Server, groups.Selected));
        Assert.Equal([(two.Id, "Bo"), (one.Id, "Ann")], wing.Members.Select(static m => (m.AccountId, m.Character)));

        // Edited: it keeps its number, and so does who stays in it.
        client.Secrets.Remove(AccountSecretStore.GameKey(Sunrise, "three"), out _);
        var edit = groups.Compose(wing.Id)!;
        Assert.Equal(("Wing", true, false), (edit.Name, edit.IsTaken("WING"), edit.IsTaken("Army")));
        Assert.Equal([B, A], edit.Members);
        edit.Save("Army", [C, B]);
        client.Until(() => edit.IsOver, "it is saved");
        var army = Assert.Single(Saved(client));
        Assert.Equal((wing.Id, "Army", wing.Members[0].Id), (army.Id, army.Name, army.Members[1].Id));
        Assert.NotEqual(wing.Members[1].Id, army.Members[0].Id);

        // Cleared: another one, and the edited one stays; then one of the name of the first is written over.
        var anew = groups.Compose(wing.Id)!;
        anew.BeginAnew();
        anew.Save("Second", [A, B]);
        client.Until(() => anew.IsOver, "it is saved");
        Assert.Equal(["Army", "Second"], Saved(client).Select(static g => g.Name));
        var over = groups.Compose(Guid.Empty)!;
        over.Save("army", [A, C]);
        client.Until(() => over.IsOver, "it is saved");
        Assert.Equal(2, Saved(client).Length);
        var now = Saved(client).Single(g => g.Id == wing.Id);
        Assert.Equal(("army", army.Members[0].Id), (now.Name, now.Members[1].Id));

        // The window has gone before the answer: the player hears it all the same.
        var late = groups.Compose(Guid.Empty)!;
        late.Save("Late", [A]);
        late.End();
        client.Until(() => Words(client).Contains("Choose between two and six characters."), "what is wrong");
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
        Assert.False(login.IsBusy);
    });

    // As a click on the answer: its gadget's number comes to the view.
    private static void Answer(Whole client)
    {
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Question34.Open7C: true }, "the player is told");
        var e = new EnbInputEvent { Key = (ushort)((EnbQuestionWindow)((EnbLoginTask)client.Host.Kernel!.Front04!).Question34!).AnswerGadget(0)!.Number04 };
        EnbInputHandlers.PutEvent(ref e);
    }

    private static StreamWriter Answers(string[] args)
    {
        var pipe = new NamedPipeClientStream(".", args[7], PipeDirection.Out, PipeOptions.CurrentUserOnly);
        pipe.Connect(30000);
        return new StreamWriter(pipe) { AutoFlush = true };
    }

    /// <summary>From the login screen: the others are started, this client goes into the game with the first one, and hears how the others do. Another login of his own ends it for this client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupIsStarted() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", First), two = Account("two", "Bo"), three = Account("three", "Cy");
        var wing = Group("Wing", one, two, three);
        using var client = new Whole(_root, server, before: client =>
        {
            Write(client, "accounts.json", new[] { one, two, three });
            Write(client, "groups.json", new[] { wing });
        });
        var groups = Ready(client);
        groups.Start(); // none is chosen
        groups.Select(wing.Id);
        var host = (IEnbHostPlayer)client.Host;
        Assert.Equal((null, false), (host.Launched, host.LeadsLaunch));
        groups.Start();
        groups.Start(); // and once
        client.Until(() => client.Started.Count == 2, "the others");
        Assert.Equal(["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString(), "--server", Sunrise, "--launch-pipe"], client.Started[0][..7]);
        Assert.Equal(wing.Members[2].Id.ToString(), client.Started[1][3]);
        Assert.NotEqual(client.Started[0][7], client.Started[1][7]);
        client.Until(() => client.Host.Session is not null, "the first of them is in the game");
        var launch = client.Launch.Launch!;
        Assert.Equal(((wing.Id, wing.Members[0].Id), true, "one"), (host.Launched, host.LeadsLaunch, client.Host.AccountName));
        Assert.Equal(["Starting", "Starting", "Starting"], launch.Members.Select(static m => m.State));
        EnbOwnThingsTests.Arrives(client);
        Assert.Equal("Online", launch.Members[0].State);
        client.Until(() => client.Own.Box!.LaunchGroup == wing.Id && client.Own.Box.IsHost, "the other clients hear of it");
        using (var bo = Answers(client.Started[0]))
        {
            bo.WriteLine(wing.Members[1].Id.ToString("N") + "|Online|");
            client.Until(() => launch.Members[1].State == "Online", "the second one is in the game");
        }

        client.Until(() => launch.Members[1].State == "Offline", "and has gone");
        using (var cy = Answers(client.Started[1]))
        {
            cy.WriteLine(wing.Members[2].Id.ToString("N") + "|Failed|made up");
            client.Until(() => launch.Members[2].State == "Failed", "the third one could not");
        }

        Assert.Equal("made up", launch.Members[2].Error);
        // Once more, for the panel in the game.
        client.Launch.StartOther(2);
        Assert.Equal(("Starting", 3), (launch.Members[2].State, client.Started.Count));
        client.Launch.StartOther(2);
        Assert.Equal(("Close this offline client before launching it again.", 3), (launch.Members[2].Error, client.Started.Count));
        foreach (int none in (int[])[-1, 0, 3]) client.Launch.StartOther(none);
        Assert.DoesNotContain("Close this", launch.Members[0].Error ?? ""); // he is this client himself
        Assert.Equal(3, client.Started.Count);
        groups.Start();
        client.Until(() => Words(client).Contains("This client already manages a running group."), "one at a time");
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal) || line.Contains("notreal1", StringComparison.Ordinal));
        client.Host.End();
        Assert.Null(client.Launch.Launch);
    });

    /// <summary>The client that starts the group showed an empty room, a small picture in the corner, black, and only then the loading screen. The login stands until the server has accepted, nobody can press anything on it, and the first picture of the game fills the window, also when the character has a size of his own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLoginStandsUntilTheGameComes() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", First), two = Account("two", "Bo");
        var wing = Group("Wing", one, two);
        using var client = new Whole(_root, server, before: client =>
        {
            Write(client, "accounts.json", new[] { one, two });
            Write(client, "groups.json", new[] { wing });
        });
        var groups = Ready(client);
        groups.Select(wing.Id);
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        var screen = login.View10!.Screen1B4;
        Assert.NotNull(screen);
        List<(int Wide, int Seen)> pictures = [];
        client.Feature.OnSession = _ => client.Surface.Size = client.Surface.Size == 1280 ? 1024 : 1280;
        client.Surface.OnPresent = () => { if (client.Host.Session is not null) pictures.Add((client.Surface.Size, EnbW3DAssetManager.Instance!.Dx8!.DisplayWidth)); };
        // A login that is his again (a password that was refused) says nothing, though the task would still go on by itself.
        login.KeepsLogin = true;
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Equal(("", EnbLoginTask.ModeLogin), (LineOf(login).LineText, login.Mode24));
        login.KeepsLogin = false;
        groups.Start();
        int waited = 0;
        Assert.Equal(("", true), (LineOf(login).LineText, LineOf(login).UpdateLine!.IsHidden()));
        client.Until(() =>
        {
            if (login.Mode24 is EnbLoginTask.ModeLogsIn or EnbLoginTask.ModeWaits)
            {
                waited++;
                Assert.Same(screen, login.View10!.Screen1B4);
                Assert.True(screen.Open7C);
                // Without a button, a question or a line of its own, as retail and the version of November.
                Assert.False(login.Question34!.Open7C);
                Assert.Equal(("", true), (LineOf(login).LineText, LineOf(login).UpdateLine!.IsHidden()));
            }
            return client.Host.Session is not null;
        }, "the game");
        Assert.True(waited > 1, waited.ToString());
        EnbOwnThingsTests.Arrives(client);
        Assert.NotEmpty(pictures);
        Assert.All(pictures, static p => Assert.Equal(p.Wide, p.Seen));
    });

    private static EnbNextLoginInterface LineOf(EnbLoginTask login) => (EnbNextLoginInterface)login.View10!.Screen1B4!;

    /// <summary>He logged in by himself, chooses a saved group in the game and starts one of it from the panel: this client is the first of the launch, though he is not the first of the group, and only that one is started. When a password is missing he is told, and nothing is taken up.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupIsTakenUpInTheGame() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        client.Login();
        client.Enter();
        EnbOwnThingsTests.Arrives(client);
        var (own, host) = (client.Own, (IEnbHostPlayer)client.Host);
        string here = own.Box!.Pilot.Server;
        SavedGameAccount one = Account("one", "Bo", here), two = Account("two", own.Box.Pilot.Name, here), three = Account("three", "Cy", here);
        SavedLoginGroup wing = Group("Wing", one, two, three), far = Group("Far", Account("far", "Di", "elsewhere.invalid"), Account("away", "Ed", "elsewhere.invalid"));
        Write(client, "accounts.json", new[] { one, two, three });
        Write(client, "groups.json", new[] { far, wing });
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true, ShowCharacterPanel = true } });
        var his = (IEnbOwnCharacters)typeof(EnbHostOwnThings).GetField("_characters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(own)!;
        his.LookForGroups();
        Assert.Equal(["Wing"], his.Groups);
        string saved = File.ReadAllText(FileOf(client.Folder, "groups.json"));
        File.WriteAllText(FileOf(client.Folder, "groups.json"), "[{}]"); // damaged: those from before stay
        his.LookForGroups();
        Assert.Equal(["Wing"], his.Groups);
        File.WriteAllText(FileOf(client.Folder, "groups.json"), saved);
        his.Choose(1);
        client.Until(() => his.IsShown && his.Rows.Count == 3, "the panel");
        int cy = Array.FindIndex([.. his.Rows], static r => r.Name == "Cy");
        Assert.True(his.Rows[cy].CanStart, his.Rows[cy].ToString());
        string key = AccountSecretStore.GameKey(here, "three");
        client.Secrets[key] = "";
        his.Start(cy);
        Assert.True(client.Launch.Launch is null && host.Launched is null && client.Started.Count == 0);
        client.Secrets[key] = "notreal1";
        his.Start(cy);
        Assert.Equal(["--group", wing.Id.ToString(), "--member", wing.Members[2].Id.ToString(), "--server", here, "--launch-pipe"], Assert.Single(client.Started)[..7]);
        var launch = client.Launch.Launch!;
        Assert.Equal([own.Box.Pilot.Name + " Online", "Bo Offline", "Cy Starting"], launch.Members.Select(static m => m.Definition.Character + " " + m.State));
        Assert.Equal(((wing.Id, wing.Members[1].Id), true), (host.Launched, host.LeadsLaunch));
        using (var pipe = Answers(client.Started[0]))
        {
            pipe.WriteLine(wing.Members[2].Id.ToString("N") + "|Online|");
            client.Until(() => his.Rows.Any(static r => r is { Name: "Cy", State: "Online" }), "he is in the game");
        }

        Assert.Equal((wing.Id, true), (own.Box.LaunchGroup, own.Box.IsHost));
        client.Host.End();
        Assert.Null(client.Launch.Launch);
    });

    /// <summary>What is missing is said, and nobody is started; a first one that cannot log in is back at the login, and the client goes on. Then he logs in by himself, and nothing of the group is left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupThatCannotBeStarted() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", "Nobody Here"), two = Account("two", "Bo");
        SavedLoginGroup wing = Group("Wing", one, two), wrong = wing with { Id = Guid.NewGuid(), Name = "Wrong", Members = [wing.Members[0], new(Guid.NewGuid(), two.Id, "Gone")] };
        using var client = new Whole(_root, server, before: client =>
        {
            Write(client, "accounts.json", new[] { one, two });
            Write(client, "groups.json", new[] { wing, wrong });
        });
        var groups = Ready(client);
        groups.Select(wrong.Id);
        groups.Start();
        client.Until(() => Words(client).Contains("Gone is no longer in the saved roster. Import accounts or edit the group."), "who is missing");
        Assert.Empty(client.Started);
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        client.Until(() => login.Question34 is { Open7C: true }, "the player is told");
        login.Question34!.Close();
        groups.Select(wing.Id);
        groups.Start();
        client.Until(() => client.Launch.Launch?.Members[0].State == "Failed", "the first one has no such character");
        Assert.Equal("Character not found on this account.", client.Launch.Launch!.Members[0].Error);
        Assert.Single(client.Started);
        Assert.Null(client.Launch.Launched);
        Assert.False(client.Host.Launch!.EndsClient);
        Answer(client);
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin } next && next != login, "the login again");
        Assert.NotNull(client.Launch.Launch); // the second one's client is still there
        client.Enter();
        Assert.Equal((null, null), (client.Launch.Launch, client.Launch.Launched));
        Assert.Equal("madeup", client.Host.AccountName);
    });

    /// <summary>"--group" alone, as a shortcut of the player has it, starts all; with "--member" and "--launch-pipe" it is one of the others and tells the client that has started it how it goes.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ByTheArguments(bool member) => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", First), two = Account("two", First);
        var wing = Group("Wing", one, two);
        using var other = new GroupLaunchSession(wing);
        other.Begin(1);
        string[] args = member ? ["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString(), "--server", Sunrise, "--launch-pipe", other.Listen(1)] : ["--group", "wing"];
        using var client = new Whole(_root, server, before: static _ => { }, login: StartupLogin.Parse(args), files: folder =>
        {
            File.WriteAllText(FileOf(folder, "accounts.json"), JsonSerializer.Serialize(new[] { one, two }));
            File.WriteAllText(FileOf(folder, "groups.json"), JsonSerializer.Serialize(new[] { wing }));
        });
        client.Until(() => client.Host.Session is not null, "the game");
        EnbOwnThingsTests.Arrives(client);
        Assert.Equal((member ? "two" : "one", member ? 0 : 1, !member), (client.Host.AccountName, client.Started.Count, client.Host.LeadsLaunch));
        Assert.Equal((wing.Id, wing.Members[member ? 1 : 0].Id), client.Host.Launched);
        Assert.Equal(member, client.Host.Launch!.EndsClient);
        if (!member) return;
        client.Until(() => { other.Tick(); return other.Members[1].State == "Online"; }, "the first client hears it");
        client.Host.End();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); other.Members[1].State != "Offline"; other.Tick()) Assert.True(since.Elapsed < TimeSpan.FromSeconds(60));
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The window of the second client opened right over the first one, in front, with the picture of the start, black and "Connecting to server", and jumped to its own screen only with the game. It stands where the member's window belongs from its first
    /// moment, takes neither the front nor the keys, and the first the player sees of it is the game's loading screen, in its size. Without a place of its own it is where the window for all is.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void AClientOfAGroupIsSeenWithTheGame(bool placed) => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", First), two = Account("two", First);
        var wing = Group("Wing", one, two);
        using var other = new GroupLaunchSession(wing);
        other.Begin(1);
        List<string> seen = [];
        string his = "";
        using var client = new Whole(_root, server, before: client =>
        {
            var (surface, host) = (client.Surface, client.Host);
            surface.OnOpen = () => seen.Add($"open {surface.Position.X} {surface.Position.Y} {surface.Size} {surface.OpenedQuietly} {surface.Waits}");
            surface.OnPresent = () => { if (host.Kernel?.Front04 is EnbLoginTask { Question34.Open7C: true }) seen.Add("a question"); };
            surface.OnSeen = () => seen.Add($"{host.Kernel?.Front04?.GetType().Name} {surface.Position.X} {surface.Size} {EnbW3DAssetManager.Instance!.Dx8!.DisplayWidth}");
        }, login: StartupLogin.Parse(["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString(), "--server", Sunrise, "--launch-pipe", other.Listen(1)]), files: folder =>
        {
            File.WriteAllText(FileOf(folder, "accounts.json"), JsonSerializer.Serialize(new[] { one, two }));
            File.WriteAllText(FileOf(folder, "groups.json"), JsonSerializer.Serialize(new[] { wing }));
            File.WriteAllText(FileOf(folder, "startup.json"), JsonSerializer.Serialize(new EnbStartupPreferences { PlayStartupIntro = false, X = 40, Y = 50, DisplayWidth = 1280, DisplayHeight = 960 }));
            his = SavedGroupStore.DisplayPath(FileOf(folder, "startup.json"), wing.Id, wing.Members[1].Id);
            if (!placed) return;
            Directory.CreateDirectory(Path.GetDirectoryName(his)!);
            File.WriteAllText(his, JsonSerializer.Serialize(new EnbCharacterDisplayPreferences(true, 300, 150, DisplayWidth: 1600, DisplayHeight: 1200)));
        });
        client.Until(() => client.Host.Session is not null, "the game");
        EnbOwnThingsTests.Arrives(client);
        Assert.Equal(placed ? ["open 300 150 1600 True True", "EnbGameTask 300 1600 1600"] : (string[])["open 40 50 1280 True True", "EnbGameTask 40 1280 1280"], seen);
        Assert.Equal((0, true), (client.Surface.Overs, client.Surface.Seen < client.Surface.Presented));
        client.Host.End();
        // The place for all is still that, and his is his.
        var all = JsonSerializer.Deserialize<EnbStartupPreferences>(File.ReadAllText(FileOf(client.Folder, "startup.json")))!;
        Assert.Equal((40, 50, 1280), (all.X, all.Y, all.DisplayWidth));
        var own = JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(his))!;
        Assert.Equal((true, placed ? 300 : 40, placed ? 1600 : 1280), (own.Enabled, own.X, own.DisplayWidth));
    });

    /// <summary>When nothing comes at all the player sees what is there after a while.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientOfAGroupIsNotUnseenForGood() => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", First), two = Account("two", First);
        var wing = Group("Wing", one, two);
        using var other = new GroupLaunchSession(wing);
        other.Begin(1);
        using var client = new Whole(_root, server, before: client => client.Host.MostWait = TimeSpan.Zero, options: Whole.Nowhere, login: StartupLogin.Parse(["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString(), "--launch-pipe", other.Listen(1)]), files: folder =>
        {
            File.WriteAllText(FileOf(folder, "accounts.json"), JsonSerializer.Serialize(new[] { one, two }));
            File.WriteAllText(FileOf(folder, "groups.json"), JsonSerializer.Serialize(new[] { wing }));
        });
        Assert.True(client.Surface is { OpenedQuietly: true, Overs: 1, Waits: false } && client.Surface.Seen > 0);
    });

    /// <summary>One of the others that cannot log in tells it, and its client ends with the player's answer; so does one whose group is not there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Character not found on this account.")]
    [InlineData("Saved group member not found.")]
    public void AMemberThatCannotLogInTellsIt(string why) => EnbHostLoopTests.Alone(server =>
    {
        SavedGameAccount one = Account("one", "Ann"), two = Account("two", "Nobody Here");
        var wing = Group("Wing", one, two);
        using var other = new GroupLaunchSession(wing);
        other.Begin(1);
        var saved = why.Contains("member") ? wing with { Members = [wing.Members[0], new(Guid.NewGuid(), two.Id, "Nobody Here")] } : wing;
        using var client = new Whole(_root, server, before: static client => client.Host.MostWait = TimeSpan.FromHours(1), login: StartupLogin.Parse(["--group", wing.Id.ToString(), "--member", wing.Members[1].Id.ToString(), "--launch-pipe", other.Listen(1)]), files: folder =>
        {
            File.WriteAllText(FileOf(folder, "accounts.json"), JsonSerializer.Serialize(new[] { one, two }));
            File.WriteAllText(FileOf(folder, "groups.json"), JsonSerializer.Serialize(new[] { saved }));
        });
        client.Until(() => { other.Tick(); return other.Members[1].State == "Failed"; }, "the first client hears it");
        Assert.Equal(why, other.Members[1].Error);
        Assert.True(client.Host.Launch is { Ended: true, EndsClient: true });
        // Nobody has seen it so far; now it lies over the others and says why.
        client.Until(() => client.Surface.Seen > 0, "it is seen");
        Assert.Equal((true, 1, true), (client.Surface.OpenedQuietly, client.Surface.Overs, client.Host.Kernel!.Front04 is EnbLoginTask { Question34.Open7C: true }));
        Answer(client);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); client.Host.Turn();) Assert.True(since.Elapsed < TimeSpan.FromSeconds(60), "the client goes on");
    });
}
