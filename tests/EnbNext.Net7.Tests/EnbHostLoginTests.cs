using System.Text.Json;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What Next has of its own on the login screen, in the whole ported client: the servers, their status, "Remember login" and the saved accounts, in Next's files. No real server is asked and the store of the PC is not touched.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostLoginTests : IDisposable
{
    private const string Sunrise = "sunrise.net-7.org", Test = "ptr.net-7.org", Third = "dev.net-7.org";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-login-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static string Key(string login, string server = Sunrise) => AccountSecretStore.GameKey(server, login);
    private static string FileOf(Whole client) => Path.Combine(client.Folder, "accounts.json");
    private static SavedGameAccount[] Saved(Whole client) => JsonSerializer.Deserialize<SavedGameAccount[]>(File.ReadAllText(FileOf(client)))!;
    private static SavedGameAccount Account(string login, string server = Sunrise) => new(Guid.NewGuid(), server, login, [new(3, "Old One", "Terran", "Trader", 5)]);
    private static Action<Whole> With(params SavedGameAccount[] accounts) => client => File.WriteAllText(FileOf(client), JsonSerializer.Serialize(accounts));
    private static void Chose(Whole client, string server, string login) => File.WriteAllText(Path.Combine(client.Folder, "login-selection.json"), $"{{\"Server\":\"{server}\",\"GroupMode\":false,\"Group\":null,\"Login\":\"{login}\"}}");

    private static (string Name, string Password) Boxes(EnbLoginTask task)
    {
        if (task.View10?.Screen1B4 is not EnbNextLoginInterface { NameA4: { } name, PasswordA8: { } password }) return ("", "");
        return (EnbHostLaunch.TextOf(name.Text30->Text00), EnbHostLaunch.TextOf(password.Text30->Text00));
    }

    private static EnbHostLogin Ready(Whole client)
    {
        client.Login();
        var login = client.Host.Login!;
        client.Until(() => login.IsRead && !login.IsBusy, "the accounts");
        return login;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoPlayedLastStandsInTheBoxes() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: client =>
        {
            With(Account("Another"), Account("MadeUp"), Account("MadeUp", Test))(client);
            Chose(client, Sunrise, "madeup");
            client.Secrets[Key("madeup")] = "s\u00e9cret of it";
        });
        var login = Ready(client);
        var task = client.Login();
        client.Until(() => Boxes(task).Password.Length != 0, "the boxes");
        Assert.Equal(("MadeUp", "s\u00e9cret of it"), Boxes(task));
        Assert.True(login.RemembersLogin);
        Assert.Equal(["Another", "MadeUp"], Enumerable.Range(0, login.Count).Select(login.GetName));
        // Another one of the list; of two, the last that was chosen.
        client.Secrets[Key("another")] = "two";
        using var reached = new ManualResetEventSlim();
        using var goes = new ManualResetEventSlim();
        client.OnSecret = key =>
        {
            if (key != Key("another")) return;
            reached.Set();
            goes.Wait(TimeSpan.FromSeconds(60));
        };
        login.Choose(login.GetId(1));
        login.Choose(login.GetId(0));
        Span<byte> name = stackalloc byte[64], password = stackalloc byte[64], small = stackalloc byte[3];
        Assert.True(reached.Wait(TimeSpan.FromSeconds(60)));
        login.Before(client.Host.Kernel!); // the first one's is there, and nobody wants it any more
        Assert.False(login.TakeLogin(name, password));
        goes.Set();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); login.IsBusy;)
        {
            login.Before(client.Host.Kernel!);
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(60));
        }

        if (login.TakeLogin(name, small)) // the window can have had it in that turn already
        {
            Assert.Equal("Another", System.Text.Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
            Assert.Equal(0, small[0]); // no room for it and its zero: none
        }

        Assert.False(login.TakeLogin(name, password)); // once
    });

    // The film of the start: the login is made while it plays, and stands behind it.
    private sealed class Film(int pictures) : IEnbHostFilm
    {
        private int _left = pictures;
        public bool Step() => _left-- > 0;
        public void Render() { }
        public void LeaveCard(bool lost) { }
        public void OnCard() { }
        public void Dispose() { }
    }

    /// <summary>He opens Next and presses "Accept". Who played last stands there with his password, also behind the film of the start; without a saved one his name alone.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    public void HeOpensNextAndPressesAccept(bool film, bool saved, bool password) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: client =>
        {
            With(saved ? [Account("Another"), Account("MadeUp")] : [Account("Another")])(client);
            Chose(client, Sunrise, "madeup");
            client.Secrets[Key("madeup")] = password ? "notreal1" : null;
        }, films: film ? static _ => new Film(40) : null);
        if (film) Assert.IsType<EnbFilmTask>(client.Host.Kernel!.Front04);
        Ready(client);
        var task = client.Login();
        var window = Assert.IsType<EnbNextLoginInterface>(task.View10!.Screen1B4);
        client.Until(() => !window.ComesCA, "the window");
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        Assert.Equal((saved ? "MadeUp" : "madeup", password ? "notreal1" : ""), Boxes(task)); // as the list has it, else as it was kept
        Assert.False(task.Question34 is { Open7C: true });
        if (!password) return;
        Assert.True(window.OnAction(EnbLoginInterface.ActionLogIn));
        client.Until(() => task.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
    });

    // Not the one of the PC: that is the player's.
    private sealed class Copied : IEnbClipboard
    {
        public string Text = "";
        public int Reads;

        public bool Read(EnbPasted to)
        {
            Reads++;
            fixed (byte* text = System.Text.Encoding.UTF8.GetBytes(Text + "\0")) return SdlClipboard.Give(text, to);
        }
    }

    /// <summary>The name and the password come from a password manager: Ctrl+V and Shift+Insert as the window sends them, once for each press, without line ends and no more than the box takes; and nothing of it is written anywhere.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HePastesHisNameAndHisPassword() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        Ready(client);
        var task = client.Login();
        var window = Assert.IsType<EnbNextLoginInterface>(task.View10!.Screen1B4);
        client.Until(() => !window.ComesCA, "the window");
        var copied = new Copied();
        EnbClipboard.Host = copied;

        void Key(SDL_Scancode place, SDL_Keymod held = 0, char letter = '\0', bool down = true, bool again = false)
        {
            var e = default(SDL_Event);
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            (e.key.scancode, e.key.key, e.key.mod, e.key.down, e.key.repeat) = (place, (SDL_Keycode)letter, held, down, again);
            client.Surface.Events.Enqueue(e);
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        }

        void Paste(string text, SDL_Scancode with, SDL_Keymod held, SDL_Scancode key, char letter = '\0')
        {
            copied.Text = text;
            Key(with, held);
            Key(key, held, letter);
            Key(key, held, letter, again: true);
            Key(key, held, letter, down: false);
            Key(with, down: false);
        }

        Assert.True(window.OnAction(EnbLoginInterface.ActionName));
        client.Until(() => window.NameA4!.Active3C, "the box of the name");
        window.NameA4!.SetText(null, false);
        Paste(new string('x', 100), SDL_Scancode.SDL_SCANCODE_LCTRL, SDL_Keymod.SDL_KMOD_LCTRL, SDL_Scancode.SDL_SCANCODE_V, 'v');
        Assert.Equal(new string('x', EnbLoginInterface.MostCharacters), Boxes(task).Name);
        window.NameA4.SetText(null, false);
        Paste("made\r\nup\n", SDL_Scancode.SDL_SCANCODE_LCTRL, SDL_Keymod.SDL_KMOD_LCTRL, SDL_Scancode.SDL_SCANCODE_V, 'v');
        Key(SDL_Scancode.SDL_SCANCODE_INSERT); // alone it is still the other way of typing
        Key(SDL_Scancode.SDL_SCANCODE_INSERT, down: false);
        Assert.Equal((2, "madeup", false), (copied.Reads, Boxes(task).Name, window.NameA4.Text30->Insert1C));
        Key(SDL_Scancode.SDL_SCANCODE_TAB);
        Key(SDL_Scancode.SDL_SCANCODE_TAB, down: false);
        client.Until(() => window.PasswordA8!.Active3C, "the box of the password");
        Paste("notreal1\r\n", SDL_Scancode.SDL_SCANCODE_LSHIFT, SDL_Keymod.SDL_KMOD_LSHIFT, SDL_Scancode.SDL_SCANCODE_INSERT);
        Assert.Equal((3, ("madeup", "notreal1")), (copied.Reads, Boxes(task)));
        Key(SDL_Scancode.SDL_SCANCODE_RETURN);
        client.Until(() => task.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
        Assert.DoesNotContain(client.Told, static line => line.Contains("notreal1", StringComparison.Ordinal));
        foreach (string file in Directory.GetFiles(client.Folder, "*", SearchOption.AllDirectories))
        {
            using var read = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), System.Text.Encoding.Latin1);
            Assert.DoesNotContain("notreal1", read.ReadToEnd());
        }
    });

    /// <summary>The first login behind the film is remembered as any other, and stands in the boxes behind "Quit to Login" and at the next start.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherAccountWasTheLastOne() => EnbHostLoopTests.Alone(server =>
    {
        string folder = Path.Combine(_root, "one player");
        using (var client = new Whole(_root, server, before: client =>
        {
            With(Account("first"), Account("second"))(client);
            Chose(client, Sunrise, "first");
        }, folder: folder, films: static _ => new Film(40)))
        {
            var login = Ready(client);
            var session = client.Enter("second");
            client.Until(() => !login.IsBusy, "it is written");
            Assert.Contains("\"Login\":\"second\"", File.ReadAllText(Path.Combine(client.Folder, "login-selection.json")));
            Assert.Equal(client.Host.CharacterName, Saved(client).Single(static a => a.Login == "second").Characters.Single(static c => c.Slot == 0).Name);
            Assert.Equal("notreal1", client.Secrets.GetValueOrDefault(Key("second")));
            // "Quit to Login": the server lets him go.
            client.Secrets[Key("second")] = "two";
            session.LogoffKind138C = 2;
            EnbHostNetworkTests.Server.Send(server.Place, server.Client!, (uint)client.Host.Network.Session!.Proxy.Sector.Id, 0x2010, [8, 0, 0xBA, 0, 1, 0, 0, 0]);
            client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin } task && Boxes(task).Password.Length != 0, "the login and its password");
            Assert.Equal(("second", "two"), Boxes((EnbLoginTask)client.Host.Kernel!.Front04!));
        }

        using var next = new Whole(_root, server, before: static client => client.Secrets[Key("second")] = "two", folder: folder, films: static _ => new Film(40));
        Ready(next);
        next.Until(() => next.Host.Kernel!.Front04 is EnbLoginTask task && Boxes(task).Password.Length != 0, "the password");
        Assert.Equal(("second", "two"), Boxes((EnbLoginTask)next.Host.Kernel!.Front04!));
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ALoginIsRemembered(bool remembers, bool known) => EnbHostLoopTests.Alone(server =>
    {
        var other = Account("other");
        var old = Account("madeup");
        using var client = new Whole(_root, server, before: known ? With(other, old) : With(other));
        var login = Ready(client);
        login.RemembersLogin = remembers;
        client.Secrets.Clear();
        client.Enter();
        client.Until(() => !login.IsBusy, "it is written");
        var saved = Saved(client);
        Assert.Contains(saved, a => a.Id == other.Id && a.Characters.SequenceEqual(other.Characters));
        Assert.Equal(remembers || known ? 2 : 1, saved.Length);
        Assert.Equal(remembers || known ? "notreal1" : null, client.Secrets.GetValueOrDefault(Key("madeup")));
        if (remembers || known)
        {
            var mine = saved.Single(a => a.Id != other.Id);
            Assert.Equal((Sunrise, "madeup"), (mine.Server, mine.Login));
            if (known) Assert.Equal(old.Id, mine.Id);
            Assert.Equal(client.Host.CharacterName, mine.Characters.Single(static c => c.Slot == 0).Name);
            // As the file has them.
            Assert.Equal([new(0, "Aaa", CharacterClass.RaceName(0), CharacterClass.ClassName(0, 0), 12), new(3, "Bbb", CharacterClass.RaceName(2), CharacterClass.ClassName(2, 1), 12)], mine.Characters);
        }

        Assert.Contains("\"Login\":\"madeup\"", File.ReadAllText(Path.Combine(client.Folder, "login-selection.json")));
        client.Host.End();
        // The password is in no file of Next's and in no line.
        foreach (string file in Directory.GetFiles(client.Folder, "*", SearchOption.AllDirectories)) Assert.False(File.ReadAllText(file, System.Text.Encoding.Latin1).Contains("notreal1", StringComparison.Ordinal), Path.GetFileName(file));
        Assert.DoesNotContain(client.Told, static line => line.Contains("notreal1", StringComparison.Ordinal));
    });

    /// <summary>Another client of the player remembers one while this one does: both are there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherClientRemembersOneToo() => EnbHostLoopTests.Alone(server =>
    {
        var (other, late) = (Account("other"), Account("late"));
        using var client = new Whole(_root, server, before: With(other));
        var login = Ready(client);
        login.RemembersLogin = true;
        Thread? another = null;
        client.OnKept = _ =>
        {
            if (another is not null) return;
            another = new Thread(() =>
            {
                using var alone = EnbNext.Installation.EnbWholeFile.Alone(FileOf(client));
                With([.. Saved(client), late])(client);
            });
            another.Start();
            another.Join(500); // he has read the file already, and nobody writes it until he has
        };
        client.Enter();
        client.Until(() => !login.IsBusy && another is not null, "it is written");
        another!.Join();
        Assert.Equal(["late", "madeup", "other"], Saved(client).Select(static a => a.Login).Order(StringComparer.Ordinal));
    });

    // The login that comes behind another one or behind the game: the server is asked, the name and its password stand in the boxes, and who logs in is remembered.
    private static void IsNextsOwn(Whole client, int asked)
    {
        var task = client.Login();
        if (task.Question34 is { Open7C: false } none) none.Ask("OK\0"u8, "made up\0"u8, 0x140); // why he is here again
        var window = Assert.IsType<EnbNextLoginInterface>(task.View10!.Screen1B4);
        client.Until(() => !window.ComesCA, "the window");
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        Assert.Equal(("madeup", ""), Boxes(task));  // he reads first
        task.Question34!.Close();
        client.Until(() => Boxes(task).Password.Length != 0, "the password");
        Assert.Equal(("madeup", "s\u00e9cret of it"), Boxes(task));
        client.Until(() => client.Host.Login!.Status == EnbNextServerStatus.Online, "the status");
        Assert.True(client.Asked.Count > asked);
    }

    private static Whole Remembered(string root, EnbHostNetworkTests.Server server) => new(root, server, before: client =>
    {
        With(Account("other"), Account("madeup"))(client);
        client.Secrets[Key("madeup")] = "s\u00e9cret of it";
    });

    /// <summary>The first login ended with an error, and another one took its place (EnbHostWayBack).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLoginBehindALostServer() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Remembered(_root, server);
        var login = Ready(client);
        var first = client.Login();
        fixed (byte* name = "madeup\0"u8) first.SetUserName(name);
        first.Mode24 = EnbLoginTask.ModeError;
        Assert.True(client.Host.Turn());
        first.Question34!.Close();
        int asked = client.Asked.Count;
        first.Mode24 = EnbLoginTask.ModeEnd; // his answer
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask task && task != first, "another login");
        IsNextsOwn(client, asked);
        client.Secrets.Clear();
        client.Enter();
        client.Until(() => !login.IsBusy, "it is written");
        Assert.Equal("notreal1", client.Secrets.GetValueOrDefault(Key("madeup")));
        Assert.Equal(client.Host.CharacterName, Saved(client).Single(static a => a.Login == "madeup").Characters.Single(static c => c.Slot == 0).Name);
    });

    /// <summary>The server is lost in play, or he leaves for the characters and the server does not take him any more: the game makes that login (00766BD0).</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLoginBehindTheGame(bool refused) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Remembered(_root, server);
        var login = Ready(client);
        var session = client.Enter();
        client.Until(() => !login.IsBusy, "it is written");
        client.Secrets[Key("madeup")] = "s\u00e9cret of it";
        int asked = client.Asked.Count;
        if (refused)
        {
            server.Answers[0x2000] = _ => (0x2001, System.Text.Encoding.Latin1.GetBytes("Valid=FALSE\r\nreasoncode=INV-100\r\nreasontext=no\r\n"));
            var kernel = client.Host.Kernel!;
            kernel.Remove(kernel.Front04);
            fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8) kernel.Add(((IEnbGameTaskWorld)client.Host.World).MakeLogin(name, password, true)!);
            client.Until(() => kernel.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin, View10.Screen1B4: EnbNextLoginInterface }, "he is refused");
        }
        else
        {
            client.Host.Network.Session!.Dispose();
            client.Until(() =>
            {
                if (session.ShownQuestion is EnbQuestionWindow { Open7C: true } question && client.Host.Session == session)
                {
                    var e = new EnbInputEvent { Key = (ushort)question.AnswerGadget(0)!.Number04 };
                    session.HandleEvent(ref e);
                }

                return client.Host.Kernel!.Front04 is EnbLoginTask;
            }, "the login");
        }

        IsNextsOwn(client, asked);
        if (refused) return;
        client.Secrets.Clear();
        client.Enter();
        client.Until(() => !login.IsBusy, "it is written again");
        Assert.Equal("notreal1", client.Secrets.GetValueOrDefault(Key("madeup")));
    });

    /// <summary>Escape is "no" to the question whether a login is forgotten.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EscapeForgetsNobody() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Remembered(_root, server);
        Ready(client);
        var task = client.Login();
        var window = Assert.IsType<EnbNextLoginInterface>(task.View10!.Screen1B4);
        client.Until(() => Boxes(task).Password.Length != 0 || !window.ComesCA && window.NameA4 is not null && client.Host.Login!.Count == 2, "the window");
        for (int i = 0; i < 5; i++) client.Host.Turn();
        Assert.True(window.OnAction(EnbNextLoginInterface.ActionList));
        client.Host.Turn();
        Assert.True(window.OnAction(EnbNextLoginInterface.ActionForget));
        client.Until(() => task.Question34 is { Open7C: true }, "the question");
        client.Host.Turn();
        var e = new EnbInputEvent { Key = 0x1B };
        EnbInputHandlers.PutEvent(ref e);
        client.Until(() => task.Question34 is { Open7C: false }, "it is closed");
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.False(task.Question34!.Open7C); // nor is he asked whether he wants to quit
        Assert.Equal((2, EnbLoginTask.ModeLogin), (client.Host.Login!.Count, task.Mode24));
        Assert.Equal("s\u00e9cret of it", client.Secrets[Key("madeup")]);
        Assert.True(window.OnAction(EnbNextLoginInterface.ActionList)); // the window goes on
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnAccountIsForgotten() => EnbHostLoopTests.Alone(server =>
    {
        var (stays, goes, meanwhile) = (Account("stays"), Account("goes"), Account("meanwhile"));
        using var client = new Whole(_root, server, before: With(stays, goes));
        var login = Ready(client);
        With(stays, goes, meanwhile)(client); // by another client of the player
        client.Secrets[Key("goes")] = "x";
        login.Choose(goes.Id); // its password is on its way
        login.Forget(goes.Id);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); login.IsBusy;)
        {
            login.Before(client.Host.Kernel!);
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(60));
        }

        Span<byte> name = stackalloc byte[64], password = stackalloc byte[64];
        Assert.False(login.TakeLogin(name, password));
        Assert.Null(client.Secrets[Key("goes")]);
        Assert.Equal([stays.Id, meanwhile.Id], Saved(client).Select(static a => a.Id));
        Assert.Equal([stays.Id, meanwhile.Id], Enumerable.Range(0, login.Count).Select(login.GetId));
        // A file that is not one stays as it is, and the player hears it.
        File.WriteAllText(FileOf(client), "[{]");
        login.Forget(stays.Id);
        client.Until(() => !login.IsBusy, "it is not");
        Assert.Equal("[{]", File.ReadAllText(FileOf(client)));
        Assert.Contains(client.Told, static line => line.Contains("Could not fully forget this saved login. The saved account list could not be read.", StringComparison.Ordinal));
        Assert.True(client.Login().Question34!.Open7C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherServerIsAnotherServer() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: With(Account("one"), Account("two", Test), Account("three", Third)));
        client.Other = name => name == Third ? server.Options : Whole.Nowhere with { Host = "127.0.0.2" };
        var login = Ready(client);
        Assert.Equal((Sunrise, "one"), (login.Server, login.GetName(0)));
        client.Until(() => client.Host.Network.Session is not null, "the first server");
        login.ChooseNextServer();
        Assert.Null(client.Host.Network.Session); // what was there is not the other one's
        Assert.Equal("127.0.0.2", client.Host.Server);
        Assert.Equal((Test, "two", 1), (login.Server, login.GetName(0), login.Count));
        var task = (EnbLoginTask)client.Host.Kernel!.Front04!;
        Assert.False(task.Connected30);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(3);)
        {
            Assert.True(client.Host.Turn());
            Assert.False(task.Connected30);
        }

        Assert.False(task.Connected30); // nobody listens there
        client.Until(() => !login.IsBusy, "the choice is written");
        Assert.Contains("\"Server\":\"" + Test + "\"", File.ReadAllText(Path.Combine(client.Folder, "login-selection.json")));
        login.ChooseNextServer();
        NextReconnectTests.Trust(client.Host.Network);
        Assert.Equal((Third, "three"), (login.Server, login.GetName(0)));
        client.Enter(); // the whole way into the sector, on the other one
        client.Until(() => !login.IsBusy, "it is kept");
        Assert.Equal([Sunrise, Test, Third], client.Asked);
        Assert.Equal(Third, client.Host.Window.Preferences.Server);
        Assert.Contains("\"Server\":\"" + Third + "\"", File.ReadAllText(Path.Combine(client.Folder, "login-selection.json")));
        Assert.Equal(server.Options.Host, client.Host.Server);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheStatusIsWhatTheLastQuestionSays() => EnbHostLoopTests.Alone(server =>
    {
        var answers = new Queue<TaskCompletionSource<Net7ServerStatus>>();
        using var client = new Whole(_root, server);
        var login = Ready(client);
        client.Until(() => login.Status == EnbNextServerStatus.Online, "the first answer");
        Assert.Equal("ONLINE - 42 PLAYERS", login.StatusText);
        client.Status = (_, _) =>
        {
            var one = new TaskCompletionSource<Net7ServerStatus>();
            lock (answers) answers.Enqueue(one);
            return one.Task;
        };
        TaskCompletionSource<Net7ServerStatus> Question()
        {
            login.AskStatus();
            Assert.Equal((EnbNextServerStatus.Checking, "CHECKING..."), (login.Status, login.StatusText));
            TaskCompletionSource<Net7ServerStatus>? one = null;
            client.Until(() => { lock (answers) return answers.TryDequeue(out one); }, "the question");
            return one!;
        }

        foreach (var (said, status, text) in new[] { (new Net7ServerStatus(true), EnbNextServerStatus.Online, "ONLINE"), (new(false), EnbNextServerStatus.Offline, "OFFLINE"), (new(false, null, true), EnbNextServerStatus.Starting, "STARTING") })
        {
            Question().SetResult(said);
            client.Until(() => login.Status != EnbNextServerStatus.Checking, "the answer");
            Assert.Equal((status, text), (login.Status, login.StatusText));
        }

        var (first, second) = (Question(), Question());
        first.SetResult(new(true, 1)); // too late
        for (int i = 0; i < 10; i++) client.Host.Turn();
        Assert.Equal(EnbNextServerStatus.Checking, login.Status);
        second.SetException(new IOException("made up"));
        client.Until(() => login.Status != EnbNextServerStatus.Checking, "the answer");
        Assert.Equal("OFFLINE", login.StatusText);
    });
}
