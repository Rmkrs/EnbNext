using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Program = EnbNext.Net7.Tests.EnbHostProgramTests.Program;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Web = EnbNext.Net7.Tests.EnbGameUpdateTests.Web;

namespace EnbNext.Net7.Tests;

/// <summary>The update of the game's files on the login screen, in the whole program with the window and the server of the tests. The files, the folders and the server that has them are made up, on this computer; nothing asks a real one.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class EnbGameUpdateScreenTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    private const string Name = "madeup", Password = "notreal1";
    private static readonly (string, string)[] s_first = [("Data/client/ini/a.ini", "first a"), ("release/readme.txt", "first text")];
    private static readonly (string, string)[] s_second = [("Data/client/ini/a.ini", "second a, longer"), ("release/readme.txt", "first text"), ("Data/b.tga", new string('b', 300_000))];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-update-screen-" + Guid.NewGuid().ToString("N"));
    private readonly Web _web = new();
    private Func<string, long> _room = static _ => long.MaxValue;
    private string? _missing;
    private TimeSpan _patience = TimeSpan.FromSeconds(60);
    private Action<string>? _placing;

    private string Game => Path.Combine(_root, "game");
    private string Launcher => Path.Combine(_root, "launcher");
    private string Own => Path.Combine(_root, "updates");

    public void Dispose()
    {
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(30));
        _web.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static byte[] B(string text) => Encoding.Latin1.GetBytes(text);
    private static byte[] ListOf((string Path, string Text)[] files) => B(string.Concat(files.Select(f => $"./{f.Path}\t{EnbUpdateFile.CrcOf(B(f.Text)):X8}\t{f.Text.Length}\r\n")));

    private static void Put(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private void Install(string version, (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files) Put(Path.Combine(Game, path), B(text));
        Put(Path.Combine(Launcher, "Client-Version.txt"), B(version));
        Put(Path.Combine(Launcher, "Client-FileList.txt"), ListOf(files));
    }

    private void Serve(string list, string version, params (string Path, string Text)[] files)
    {
        _web.Pages[$"/{list}/Version.txt"] = B(version);
        _web.Pages[$"/{list}/Files.txt"] = ListOf(files);
        foreach (var (path, text) in files) _web.Pages[$"/{list}/Files/{path}"] = B(text);
    }

    private EnbGameUpdate Update(Action<string> log) => new(new EnbUpdatePlaces
    {
        Game = Game, Launcher = Launcher, Own = Own, Server = () => new EnbUpdateServer(_web.Addresses, EnbUpdateServer.Handler(), static () => TimeSpan.FromSeconds(20), log), Room = f => _room(f), Missing = _ => _missing, KnownClient = "none", Patience = _patience, Check = TimeSpan.FromSeconds(60), Placing = f => _placing?.Invoke(f),
    }, log);

    private Program Make(EnbHostNetworkTests.Server server) => new(_root, server) { Update = (_, _, _, log) => Update(log) };

    private static EnbLoginTask? Task(EnbHostClient client) => client.Kernel?.Front04 as EnbLoginTask;
    private static EnbNextLoginInterface? Screen(EnbHostClient client) => Task(client)?.View10?.Screen1B4 as EnbNextLoginInterface;
    private static string Of(EnbInterfaceTextElementRenderObj? text) => text is null || !text.IsNotHiddenAtAll() ? "" : Rig.TextOf(text);
    private static EnbQuestionWindow? Question(EnbHostClient? client) => client is null ? null : Task(client)?.Question34 as EnbQuestionWindow;
    // What the dialog says: its title, its words, its answers.
    private static (string Title, string Words, string Answers) Says(EnbHostClient client) => Question(client)?.Nexts is { Name: EnbNextLoginInterface.UpdateName } own ? (own.Title, own.Words, string.Join('|', own.Answers)) : ("", "", "");
    // What he has to read he reads: "OK".
    private static void ReadsIt(EnbHostClient client)
    {
        if (Says(client).Answers == "OK") Assert.True(Question(client)!.OnAction(1));
    }

    // The screen has come in, and he types and presses.
    private static bool Presses(EnbHostClient client)
    {
        if (Task(client) is not { Connected30: true } || Screen(client) is not { ComesCA: false, WaitsC9: false, SaysUpdate: false } screen) return false;
        Types(screen);
        Assert.True(screen.OnAction(EnbLoginInterface.ActionLogIn));
        Assert.True(screen.WaitsC9);
        return true;
    }

    private static void Types(EnbNextLoginInterface screen)
    {
        fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
        {
            screen.NameA4!.SetText(name, false);
            screen.PasswordA8!.SetText(password, false);
        }
    }

    private Exception? _wrong;

    // The client contains what is thrown in its turn, so it would go on for good: the first thing that is wrong ends it, and is told behind it.
    private void Play(Program program, params Func<EnbHostClient, bool>[] steps)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        program.Play([.. steps.Select((step, at) => (Func<EnbHostClient, bool>)(client =>
        {
            try
            {
                if (_wrong is null && since.Elapsed > TimeSpan.FromSeconds(60)) throw new TimeoutException($"step {at}: \"{Says(client)}\" mode {Task(client)?.Mode24}: {string.Join(" / ", program.Lines)}");
                if (_wrong is null) return step(client);
            }
            catch (Exception wrong) { _wrong = wrong; }
            if (Task(client) is { } login) login.Mode24 = EnbLoginTask.ModeEnd;
            else program.Window.Of.Events.Enqueue(new SDL.SDL_Event { type = (uint)SDL.SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
            return false;
        }))]);
    }

    private int Run(Program program, params string[] args)
    {
        int code = program.Run(args);
        Assert.True(_wrong is null, _wrong?.ToString());
        return code;
    }

    private static bool IsIn(EnbHostClient client) => Task(client) is { Mode24: EnbLoginTask.ModeCharacters };

    private static Func<EnbHostClient, bool> For(int turns)
    {
        int left = turns;
        return _ => --left <= 0;
    }

    private static Func<EnbHostClient, bool> Now(Action<EnbHostClient> action) => client =>
    {
        action(client);
        return true;
    };

    [InstalledRetailFact(windowsOnly: true)]
    public void APressBeforeTheCheckHasEndedWaitsAndGoesOn() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.EndsWith("Version.txt", StringComparison.Ordinal)) gate.Wait(TimeSpan.FromSeconds(60)); };
        var program = Make(server);
        bool quiet = false;
        Play(program,
            client => Screen(client) is { ComesCA: false },
            Now(client => quiet = !Screen(client)!.SaysUpdate && !Question(client)!.Open7C),
            Presses,
            client => Screen(client) is { SaysUpdate: true },
            Now(client =>
            {
                Assert.True(Task(client)!.Mode24 == EnbLoginTask.ModeLogin && Screen(client)!.WaitsC9);
                Assert.Equal(("Looking for updates.", "One moment, please.", ""), Says(client));
                gate.Set();
            }),
            IsIn);
        try { Assert.Equal(0, Run(program)); }
        finally { gate.Set(); }
        Assert.True(quiet);
        Assert.Empty(program.Again);
        Assert.Empty(program.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUpdateIsSeenAndTheProgramStartsAnew(bool byArguments) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.EndsWith("b.tga", StringComparison.Ordinal)) gate.Wait(TimeSpan.FromSeconds(60)); };
        var program = Make(server);
        string waits = "", says = "";
        Play(program,
            client => Screen(client) is { SaysUpdate: true, ComesCA: false },
            client => Says(client).Words.Contains("1 of 2"),
            Now(client =>
            {
                var screen = Screen(client)!;
                Assert.Equal(("The game is being updated.", ""), (Says(client).Title, Says(client).Answers));
                waits = Says(client).Words;
                if (!byArguments) Types(screen);
                // Nothing behind it can be pressed; the window of the program can be closed, and he does not want to after all.
                Assert.True(screen.OnAction(EnbLoginInterface.ActionLogIn) && screen.OnAction(EnbLoginInterface.ActionQuit));
                Assert.Equal((false, waits), (screen.LoggingInD9, Says(client).Words));
                Task(client)!.View10!.AskToQuit();
                Assert.True(Question(client) is { Open7C: true, Nexts: null });
                Assert.True(Question(client)!.OnAction(2));
            }),
            client => Says(client).Words.Contains("1 of 2"),
            For(20),
            Now(client =>
            {
                Assert.Equal((EnbLoginTask.ModeLogin, true), (Task(client)!.Mode24, Screen(client)!.SaysUpdate));
                Assert.Equal("first a", File.ReadAllText(Path.Combine(Game, "Data/client/ini/a.ini")));
                gate.Set();
            }),
            client => Says(client).Title == "The game has been updated.",
            Now(client =>
            {
                says = Says(client).Words + Says(client).Answers;
            }),
            For(60),
            Now(client =>
            {
                // It waits for him, also when a login by the arguments does.
                Assert.Equal(("The game has been updated.", EnbLoginTask.ModeLogin), (Says(client).Title, Task(client)!.Mode24));
                Assert.Empty(program.Again);
                ReadsIt(client);
            }),
            static _ => false);
        string[] args = byArguments ? ["--username", Name, "--character", EnbHostProgramTests.CharacterName] : [];
        try { Assert.Equal(0, Run(program, args)); }
        finally { gate.Set(); }
        Assert.Equal("1 of 2 files, 0.0 of 0.3 MB\n0%", waits);
        Assert.Equal("OK", says);
        Assert.Equal("second a, longer", File.ReadAllText(Path.Combine(Game, "Data/client/ini/a.ini")));
        Assert.Equal(args, Assert.Single(program.Again));
        Assert.Equal(1, program.Window.Disposed); // behind everything
        // His name is there again, and what he typed as his password is nowhere.
        string kept = Path.Combine(program.Folder, "login-selection.json");
        if (byArguments) Assert.False(File.Exists(kept)); // the arguments have it
        else Assert.Contains(Name, File.ReadAllText(kept));
        foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) Assert.DoesNotContain(Password, Encoding.Latin1.GetString(File.ReadAllBytes(file)));
        // The one that starts then has nothing to do.
        program = Make(server);
        Play(program, Presses, IsIn);
        Assert.Equal(0, Run(program));
        Assert.Empty(program.Again);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void OneThatDidNotSucceedIsToldAndKeepsNobodyOut(bool unknown) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        if (unknown)
        {
            Serve("Client", "321", [.. s_first, ("release/client.exe", "another one")]);
            _missing = "a piece";
        }
        else
        {
            Serve("Client", "321", s_second);
            _room = static _ => 1000;
        }

        var program = Make(server);
        string title = "", says = "";
        Play(program,
            client => Screen(client) is { SaysUpdate: true, ComesCA: false },
            Now(client =>
            {
                (title, says, string answers) = Says(client);
                Assert.Equal("OK", answers);
                ReadsIt(client);
            }),
            For(3),
            Now(client => Assert.False(Screen(client)!.SaysUpdate || Task(client)!.Question34!.Open7C)),
            Presses, IsIn);
        Assert.Equal(0, Run(program));
        Assert.Equal(unknown ? "This update needs a newer EnbNext." : "The game could not be updated.", title);
        Assert.Equal(unknown ? "You can go on playing." : "There is not enough free space on the disk.\nYou can play. Free some space before the next start.", says);
        Assert.Equal("first a", File.ReadAllText(Path.Combine(Game, "Data/client/ini/a.ini")));
        // The next start: what this Next does not know is told once, what failed each time.
        program = Make(server);
        bool told = false;
        Play(program, client => { told |= Screen(client)?.SaysUpdate == true; ReadsIt(client); return Presses(client); }, client => { told |= Screen(client)?.SaysUpdate == true; return IsIn(client); });
        Assert.Equal(0, Run(program));
        Assert.Equal(!unknown, told);
        if (unknown) return;
        // Who comes by the arguments sees it too, and goes on when it is read.
        program = Make(server);
        bool seen = false;
        Play(program, client =>
        {
            seen |= Says(client).Title == "The game could not be updated.";
            ReadsIt(client);
            return client.Kernel!.Front04 is EnbGameTask;
        });
        Assert.Equal(0, Run(program, "--username", Name, "--character", EnbHostProgramTests.CharacterName, "--server", "ptr.net-7.org"));
        Assert.True(seen);
    });

    /// <summary>The server does not answer: retail's dialog with "OK", once, when the screen has come in. Behind it he logs in as always.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0xD)]
    [InlineData(0x1B)]
    public void ThatTheServerDoesNotAnswerIsSaidOnce(int key) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        var program = Make(server); // nothing is served
        bool early = false, again = false;
        Play(program,
            client =>
            {
                early |= Screen(client) is { ComesCA: true, SaysUpdate: true };
                return Screen(client) is { ComesCA: false, SaysUpdate: true };
            },
            Now(client =>
            {
                Assert.Equal(("The update server did not answer.", "", "OK"), Says(client));
                Assert.True(Question(client)!.Open7C);
            }),
            For(60), // it stands until he has read it
            Now(client =>
            {
                Assert.True(Screen(client)!.SaysUpdate);
                foreach (ushort released in (ushort[])[0, 0x1000])
                {
                    var e = new EnbInputEvent { Key = (ushort)key, Flags = released };
                    EnbInputHandlers.PutEvent(ref e);
                }
            }),
            client => Screen(client) is { SaysUpdate: false } && !Question(client)!.Open7C,
            client => { again |= Screen(client)?.SaysUpdate == true; return Presses(client); },
            client => { again |= Screen(client)?.SaysUpdate == true; return IsIn(client); });
        Assert.Equal(0, Run(program));
        Assert.Equal((false, false), (early, again));
        Assert.Empty(program.Told);
    });

    /// <summary>A login that waits for the check goes on without a word when the server does not answer.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALoginThatWasBegunIsNotHeldByIt() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        using var gate = new ManualResetEventSlim();
        _web.Asking = _ => gate.Wait(TimeSpan.FromSeconds(60));
        var program = Make(server);
        bool told = false;
        Play(program, Presses, For(5), Now(_ => gate.Set()), client =>
        {
            told |= Says(client).Title.Contains("did not answer", StringComparison.Ordinal);
            return IsIn(client);
        });
        try { Assert.Equal(0, Run(program)); }
        finally { gate.Set(); }
        Assert.False(told);
    });

    /// <summary>The check ends while the login is being made: the login by the arguments goes on all the same, whatever came of the check.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCheckMayEndWhileALoginByTheArgumentsIsMade(bool answers) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        if (answers) Serve("Client", "320", s_first);
        using var gate = new ManualResetEventSlim();
        _web.Asking = _ => gate.Wait(TimeSpan.FromSeconds(60));
        var program = Make(server);
        Play(program,
            Now(client =>
            {
                Assert.Null(Task(client)); // it is made in the turn that comes
                gate.Set();
            }),
            client =>
            {
                Assert.DoesNotContain(program.Lines, static line => line.Contains("BY THE ARGUMENTS", StringComparison.Ordinal));
                return client.Kernel!.Front04 is EnbGameTask;
            });
        try { Assert.Equal(0, Run(program, "--username", Name, "--character", EnbHostProgramTests.CharacterName, "--server", "ptr.net-7.org")); }
        finally { gate.Set(); }
        Assert.Empty(program.Told);
    });

    /// <summary>It holds no login, not even for the time in which others are read.</summary>
    [Fact]
    public void ThatTheServerDoesNotAnswerHoldsNobody()
    {
        Install("320", s_first);
        uint now = 1000;
        var update = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        update.Start();
        update.Loaded();
        Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
        says.Before(null!);
        Assert.Equal((true, true, false, "The update server did not answer.", ""), (says.Shown!.HoldsNobody, says.IsOver, says.CanTryAgain, says.Title, says.Text));
        Assert.True(says.MayLogIn());
        Assert.Null(says.Shown);
        // Whoever waited already, also by the arguments or in a group, is not told at all.
        var other = Update(static _ => { });
        var waits = new EnbHostUpdate(other, static done => done(), () => now);
        Assert.False(waits.MayLogIn());
        other.Start();
        other.Loaded();
        Assert.True(SpinWait.SpinUntil(() => other.Result is not null, TimeSpan.FromSeconds(60)));
        waits.Before(null!);
        Assert.Null(waits.Shown);
        Assert.True(waits.MayLogIn());
        waits.End(TimeSpan.FromSeconds(10));
        EnbAllocations.None(300, () => says.Before(null!));
        says.End(TimeSpan.FromSeconds(10));
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HalfAnUpdateLetsNobodyIn(bool again) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        Serve("Net7", "545", ("bin/other.dll", "x")); // so that there is something to note
        // One was cut off, and somebody plays: it cannot be put right. Before this one starts, or while it stands at the login.
        void Breaks() => Put(Path.Combine(Own, "placing.txt"), B("""{"Own":"1","Looked":"320","Net7":null,"OfGame":false,"OfLauncher":false,"Targets":[],"New":[]}"""));
        FileStream? plays = null;
        void Another() => plays = new FileStream(Path.Combine(Own, "playing.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
        if (again)
        {
            Breaks();
            Another();
            _patience = TimeSpan.Zero;
        }

        try
        {
            var program = Make(server);
            Play(program,
                client =>
                {
                    if (again) return Screen(client) is { SaysUpdate: true, ComesCA: false };
                    if (Screen(client) is not { ComesCA: false } || !File.Exists(Path.Combine(Own, "updates.json"))) return false; // it has looked, and there is nothing to do
                    Breaks();
                    Another();
                    return true;
                },
                again ? static _ => true : Presses,
                client => Says(client).Title == "The update was not finished.", For(20),
                Now(client =>
                {
                    Assert.Equal(("The update was not finished.", "Another copy of the game may still be open.\nClose it, then press Try again.", "Try again|Quit"), Says(client));
                    Assert.Equal(EnbLoginTask.ModeLogin, Task(client)!.Mode24);
                    plays!.Dispose();
                    // He tries again; or who waits comes in by himself.
                    if (again) Assert.True(Question(client)!.OnAction(1));
                }),
                // What this one has read may have been half an update: it starts anew.
                again ? client => { ReadsIt(client); return false; } : IsIn);
            Assert.Equal(0, Run(program));
            Assert.Equal(again ? 1 : 0, program.Again.Count);
            Assert.False(File.Exists(Path.Combine(Own, "placing.txt")));
        }
        finally { plays?.Dispose(); }
    });

    /// <summary>A shortcut with an account and a character waits too, and goes into the game when it may.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALoginByTheArgumentsWaits() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.EndsWith("Version.txt", StringComparison.Ordinal)) gate.Wait(TimeSpan.FromSeconds(60)); };
        var program = Make(server);
        Play(program,
            client => Screen(client) is { SaysUpdate: true, ComesCA: false },
            Now(client =>
            {
                Assert.True(Task(client)!.Mode24 == EnbLoginTask.ModeLogin && client.Launch is { Begun: false, Ended: false });
                gate.Set();
            }),
            static client => client.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector });
        try { Assert.Equal(0, Run(program, "--username", Name, "--character", EnbHostProgramTests.CharacterName, "--server", "ptr.net-7.org")); }
        finally { gate.Set(); }
        Assert.Empty(program.Told);
    });

    /// <summary>The launcher's two files are new and the game's are not: they are read again, and nothing starts anew.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLaunchersFilesAreReadAgain() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        Put(Path.Combine(Launcher, "bin", "cdata.dat"), B("old"));
        Serve("Net7", "9", ("bin/cdata.dat", "a new one"));
        var program = Make(server);
        object? before = null, after = null;
        program.Made = client => before = client.Network.Data;
        Play(program,
            client =>
            {
                if (ReferenceEquals(before, client.Network.Data)) return false;
                NextReconnectTests.Trust(client.Network); // whose tickets are new ones too
                return true;
            },
            Presses, IsIn, Now(client => after = client.Network.Data));
        Assert.Equal(0, Run(program));
        Assert.Equal("a new one", File.ReadAllText(Path.Combine(Launcher, "bin", "cdata.dat")));
        Assert.True(before is not null && after is not null && !ReferenceEquals(before, after));
        Assert.Empty(program.Again);
    });

    /// <summary>A short check is not seen, and the program ends when he has read why, and not by the clock.</summary>
    [Fact]
    public void ItIsSaidInTime()
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        using var gate = new ManualResetEventSlim();
        using var one = new ManualResetEventSlim();
        using var two = new ManualResetEventSlim();
        _web.Asking = path => (path.EndsWith("Version.txt", StringComparison.Ordinal) ? gate : path.EndsWith("a.ini", StringComparison.Ordinal) ? one : path.EndsWith("b.tga", StringComparison.Ordinal) ? two : null)?.Wait(TimeSpan.FromSeconds(60));
        uint now = 0;
        var update = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        IEnbNextUpdate? At(uint time)
        {
            now = time;
            says.Before(null!);
            return says.Shown;
        }

        try
        {
            update.Start();
            update.Loaded();
            Assert.Null(At(4000)); // nobody waits
            now = 5000;
            Assert.False(says.MayLogIn());
            Assert.Null(At(5999));
            Assert.Equal("Looking for updates.", At(6000)!.Title);
            gate.Set();
            Assert.True(SpinWait.SpinUntil(() => update.Doing == EnbGameUpdate.Work.Fetches, TimeSpan.FromSeconds(60)));
            Assert.Equal("0 of 2 files, 0.0 of 0.3 MB\n0%", At(6001)!.Text);
            string same = At(6002)!.Text;
            Assert.Same(same, At(6003)!.Text);
            EnbAllocations.None(300, () => says.Before(null!)); // nothing is made while nothing comes
            one.Set();
            Assert.True(SpinWait.SpinUntil(() => update.Files.Done == 1, TimeSpan.FromSeconds(60)));
            Assert.StartsWith("1 of 2 files", At(6004)!.Text);
            two.Set();
            Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
            Assert.Equal(("The game has been updated.", true, false), (At(7000)!.Title, says.IsOver, says.StartsAnew));
            Assert.NotNull(At(100_000_000));
            Assert.False(says.StartsAnew || says.MayLogIn());
            says.Close();
            Assert.True(says.StartsAnew && !says.MayLogIn());
        }
        finally
        {
            foreach (var waits in new[] { gate, one, two }) waits.Set();
            says.End(TimeSpan.FromSeconds(10));
        }
    }

    /// <summary>One that did not succeed: nobody goes on before it is read, however long that takes, also not a login by the arguments. Behind it a frame makes nothing.</summary>
    [Fact]
    public void WhyItDidNotSucceedCanBeRead()
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        _room = static _ => 1000;
        foreach (bool byArguments in new[] { false, true })
        {
            uint now = 1000;
            var update = Update(static _ => { });
            var says = new EnbHostUpdate(update, static done => done(), () => now);
            update.Start();
            update.Loaded();
            Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
            if (byArguments) Assert.False(says.MayLogIn()); // a login by the arguments asks before the first turn
            says.Before(null!);
            Assert.Equal("The game could not be updated.", says.Shown!.Title);
            now = 100_000_000;
            says.Before(null!);
            Assert.False(says.MayLogIn());
            says.Close();
            Assert.True(says.MayLogIn());
            says.Before(null!);
            EnbAllocations.None(300, () =>
            {
                says.Before(null!);
                says.MayLogIn();
            });
            says.End(TimeSpan.FromSeconds(10));
        }
    }

    /// <summary>He is let in, and at that moment another client begins to exchange files: he waits, and reads why.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoWaitsForAnotherClientIsTold(bool answers)
    {
        Install("320", s_first);
        if (answers) Serve("Client", "320", s_first);
        uint now = 1000;
        EnbGameUpdate update = Update(static _ => { }), other = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        using var gate = new ManualResetEventSlim();
        using var reached = new ManualResetEventSlim();
        try
        {
            update.Start();
            update.Loaded();
            Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
            says.Before(null!);
            Assert.Equal(!answers, says.Shown is { HoldsNobody: true });
            Serve("Client", "321", s_second);
            _placing = _ =>
            {
                reached.Set();
                gate.Wait(TimeSpan.FromSeconds(60));
            };
            other.Loaded();
            other.Start();
            Assert.True(reached.Wait(TimeSpan.FromSeconds(60)));
            Assert.False(says.MayLogIn());
            says.Before(null!);
            Assert.Equal(!answers, says.Shown is { HoldsNobody: true });
            now = 2000;
            Assert.False(says.MayLogIn());
            says.Before(null!);
            Assert.Equal("The game is being updated.", says.Shown!.Title);
            Assert.StartsWith("Another EnbNext", says.Text);
            says.Before(null!); // he does not ask any more
            Assert.Null(says.Shown);
        }
        finally { gate.Set(); }
        Assert.True(SpinWait.SpinUntil(() => other.Result is not null, TimeSpan.FromSeconds(60)));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            says.MayLogIn();
            says.Before(null!);
            return says.Shown?.Title == "The game has been updated.";
        }, TimeSpan.FromSeconds(60)));
        says.End(TimeSpan.FromSeconds(10));
        other.End(TimeSpan.FromSeconds(10));
        other.Dispose();
    }

    /// <summary>Another client was ended in the middle of an exchange while he stood at the login: he reads it as long as it cannot be put right, and no longer.</summary>
    [Fact]
    public void WhatWasCutOffIsNoLongerSaidWhenItIsPutRight()
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        uint now = 1000;
        var update = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        update.Start();
        update.Loaded();
        Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
        says.Before(null!);
        Put(Path.Combine(Own, "placing.txt"), B("""{"Own":"1","Looked":"320","Net7":null,"OfGame":false,"OfLauncher":false,"Targets":[],"New":[]}"""));
        using (new FileStream(Path.Combine(Own, "playing.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read))
        {
            Assert.False(says.MayLogIn());
            now = 2000;
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Assert.False(says.MayLogIn());
                says.Before(null!);
                return says.Shown?.Title == "The update was not finished.";
            }, TimeSpan.FromSeconds(60)));
        }

        Assert.True(SpinWait.SpinUntil(says.MayLogIn, TimeSpan.FromSeconds(60)));
        says.Before(null!);
        Assert.Null(says.Shown);
        says.End(TimeSpan.FromSeconds(10));
    }

    /// <summary>Who wanted to log in and does not any more, before the check was over, is told nothing when it is.</summary>
    [Fact]
    public void WhoNoLongerWaitsIsToldNothing()
    {
        Install("320", s_first);
        Serve("Client", "320", s_first);
        uint now = 1000;
        var update = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        Assert.False(says.MayLogIn());
        update.Start();
        update.Loaded();
        Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(60)));
        for (now = 1500; now < 9000; now += 500)
        {
            says.Before(null!);
            Assert.Null(says.Shown);
        }

        Assert.True(says.MayLogIn());
        says.End(TimeSpan.FromSeconds(10));
    }

    /// <summary>He quits in the middle of an update: the program waits for no server, and the next start ends it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void QuittingInTheMiddleOfAnUpdate() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.EndsWith("b.tga", StringComparison.Ordinal)) gate.Wait(TimeSpan.FromSeconds(120)); };
        var program = Make(server);
        var since = new System.Diagnostics.Stopwatch();
        Play(program,
            client => Screen(client) is { SaysUpdate: true, ComesCA: false } && Says(client).Words.Contains("1 of 2"),
            Now(client =>
            {
                Task(client)!.View10!.AskToQuit();
                Assert.True(((EnbQuestionWindow)Task(client)!.Question34!).OnAction(1));
                since.Start();
            }),
            static _ => false);
        try { Assert.Equal(0, Run(program)); }
        finally { gate.Set(); }
        output.WriteLine($"from his word to the end of the program: {since.ElapsedMilliseconds} ms");
        Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), "it waited for the server");
        Assert.Empty(program.Again);
        Assert.Equal("first a", File.ReadAllText(Path.Combine(Game, "Data/client/ini/a.ini")));
        Assert.Equal("320", File.ReadAllText(Path.Combine(Launcher, "Client-Version.txt")));
        _web.Asked.Clear();
        program = Make(server);
        Play(program, client => { ReadsIt(client); return false; });
        Assert.Equal(0, Run(program));
        Assert.Single(program.Again);
        Assert.DoesNotContain(_web.Asked, static a => a.EndsWith("a.ini", StringComparison.Ordinal)); // that one was there
        Assert.Equal("321", File.ReadAllText(Path.Combine(Launcher, "Client-Version.txt")));
    });

    /// <summary>--no-update: a new version is there, and nobody is asked for it; the player logs in with the files he has, and nobody exchanges one while he plays.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("--no-update")]
    [InlineData("--NO-UPDATE")]
    public void WithoutAnUpdateNoServerIsAsked(string argument) => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        var program = Make(server);
        bool others = true, shown = true;
        Play(program, Presses, IsIn, Now(client =>
        {
            shown = Screen(client) is { SaysUpdate: true };
            using var alone = new EnbUpdateLocks(Own).TryAlone();
            others = alone is not null;
        }));
        Assert.Equal(0, Run(program, argument));
        Assert.Equal((false, false), (others, shown));
        Assert.Empty(_web.Asked);
        Assert.Equal("first a", File.ReadAllText(Path.Combine(Game, "Data/client/ini/a.ini")));
        Assert.Equal("320", File.ReadAllText(Path.Combine(Launcher, "Client-Version.txt")));
        Assert.Single(program.Lines, static l => l.Contains("no server is asked", StringComparison.Ordinal));
        Assert.Empty(program.Told); // it is no argument of the login, which would refuse it
        Assert.Empty(program.Again);
    });

    /// <summary>What an update that was cut off has left is put right without a server too.</summary>
    [Fact]
    public void WhatWasCutOffIsPutRightWithoutAServer()
    {
        Install("320", s_first);
        Serve("Client", "321", s_second);
        Put(Path.Combine(Own, "placing.txt"), B("""{"Own":"1","Looked":"320","Net7":null,"OfGame":false,"OfLauncher":false,"Targets":[],"New":[]}"""));
        _patience = TimeSpan.Zero; // it goes on with what is there, as behind a client that did not end
        using var update = Update(static _ => { });
        update.AsksTheServer = false;
        update.Start();
        Assert.True(SpinWait.SpinUntil(() => update.Result is not null, TimeSpan.FromSeconds(30)));
        Assert.False(update.IsBroken);
        Assert.Empty(_web.Asked);
    }

    /// <summary>Whoever makes places for the program, as every test does, asks no server; and without a folder of its own Next does not update.</summary>
    [Fact]
    public void OnlyTheProgramItselfAsksTheServer()
    {
        Assert.Null(new EnbHostPlaces().Update(null!, "", "", static _ => { }));
        var said = new List<string>();
        Assert.Null(EnbHostUpdate.Real(null!, "", null, said.Add));
        Assert.Single(said);
    }

}
