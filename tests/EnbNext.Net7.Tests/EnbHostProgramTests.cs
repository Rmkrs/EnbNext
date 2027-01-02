using System.Diagnostics;
using System.Reflection;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Client.Models;
using EnbNext.Installation;
using EnbNext.RetailRender;
using SDL;
using Xunit.Abstractions;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Surface = EnbNext.Net7.Tests.EnbHostLoopTests.Surface;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The program round the loop, from the arguments to the exit code, with the window, the folders and the server of the tests. (The client itself: EnbHostLoopTests, which makes it by the same function.)</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostProgramTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-program-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(30)); // here the process goes on, and so does what was still being written
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal sealed class Window : IEnbProgramWindow
    {
        public readonly Surface Of = new();
        public readonly List<string> Told = [];
        public readonly Queue<string?> Folders = [];
        public Action? OnDispose;
        public int Disposed;
        public IEnbHostSurface Surface => Of;
        public string Card => "a card of the tests";
        public void SetIcon(string path) => Assert.EndsWith("EnbNext.png", path);
        public void Message(string title, string text) => Told.Add(text);
        public string? AskFolder() => Folders.Dequeue();
        public void Dispose()
        {
            Disposed++;
            OnDispose?.Invoke();
        }
    }

    // The program with all it takes from the PC: a folder of the test, a window without one, the server of the test.
    internal sealed class Program
    {
        public readonly Window Window = new();
        public readonly List<string> Log = [], Told = [], Keys = [], Asked = [];
        public readonly List<int> Quits = [];
        public readonly string Folder;
        public EnbHostClient? Host;
        public EnbHostSetup? Setup;
        public EnbInstallSettings Folders = new();
        public Func<EnbInstalledAssetPaths?> Installation = EnbTestPlaces.Game;
        public Func<string?> Launcher = EnbTestPlaces.Launcher;
        public Func<EnbHostSetup, EnbHostSetup>? Also;
        public Action<EnbHostClient>? Made;
        public Action? OnTell;
        /// <summary>The update of the game's files; there is none.</summary>
        public Func<EnbInstalledAssetPaths, string, string?, Action<string>, EnbGameUpdate?> Update = static (_, _, _, _) => null;
        /// <summary>The program was started anew, with these arguments.</summary>
        public readonly List<string[]> Again = [];
        public string? Secret = "notreal1";
        public string? Thumbnails;
        public EnbHostPagesTests.Source? Pages;
        public int? Dump;
        public Func<string, string?> Variable = static _ => null;
        public string[]? Dumped;
        public int Opened, Prepared;
        /// <summary>The arguments of the other clients that would have been started; null: none may be.</summary>
        public List<string[]>? Started;
        /// <summary>Behind the player's word, until the program has ended.</summary>
        public readonly Stopwatch Since = new();
        private readonly Server? _server;

        public Program(string root, Server? server, bool intro = false)
        {
            _server = server;
            Folder = Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;
            Assert.True(new EnbStartupPreferencesFile(Path.Combine(Folder, "startup.json"), Say).Write(new EnbStartupPreferences { PlayStartupIntro = intro }));
        }

        private void Say(string text) { lock (Log) Log.Add(text); }
        public string[] Lines { get { lock (Log) return [.. Log]; } }

        /// <summary>One that stands where nobody asks the window any more is ended, with the process: a run of tests that hangs says nothing, and this says where.</summary>
        internal static readonly TimeSpan Longest = TimeSpan.FromMinutes(4);

        public int Run(params string[] args)
        {
            using var limit = new Timer(_ => Environment.FailFast("EnbHostProgramTests: the program does not end: " + string.Join(" / ", Lines)), null, Longest, Timeout.InfiniteTimeSpan);
            return RunIt(args);
        }

        private int RunIt(string[] args) => EnbHostProgram.Run(args, new EnbHostPlaces
        {
            Dump = (_, all, _) => { Dumped = all; return Dump; },
            CatchFaults = static (_, _, _) => { },
            Log = Say,
            Prepare = () => Prepared++,
            Pages = _ => Pages = new(),
            Reports = static () => new HttpClient(new EnbHostToldTests.Forge()),
            ReportAddress = "http://forge.invalid/reports",
            ReportsWaiting = Path.Combine(Folder, "reports"),
            Recordings = Path.Combine(Folder, "recordings"),
            Discord = new EnbHostToldTests.Friends().Connect,
            Site = static () => new Net7SiteAccounts(new EnbHostImportTests.Site()),
            Preferences = Path.Combine(Folder, "startup.json"),
            CrashFolder = Path.Combine(Folder, "crashes"),
            ChatLogs = Path.Combine(Folder, "logs"),
            Music = Path.Combine(Folder, "music"),
            Open = _ => { Opened++; return Window; },
            Installation = () => Installation(),
            Launcher = () => Launcher(),
            KeepFolders = change => Folders = change(Folders),
            PlayerFolder = _ => Path.Combine(Folder, "output"),
            PictureFolder = _ => Path.Combine(Folder, "pictures"),
            OwnFolder = _ => Path.Combine(Folder, "own"),
            ThumbnailFolder = Thumbnails ?? EnbTestInstallation.Kept,
            TexturePacks = Path.Combine(Folder, "packs"),
            Server = name => { Asked.Add(name); return Whole.Nowhere; }, // whatever goes wrong here: no request to a real server
            Secret = key => { if (key == "site-login") return null; lock (Keys) Keys.Add(key); return Secret; },
            KeepSecret = static (_, _) => { }, // never the store of this PC
            Accounts = Path.Combine(Folder, "accounts.json"),
            Groups = Path.Combine(Folder, "groups.json"),
            StartClient = args => { (Started ?? throw new InvalidOperationException("no process in a test")).Add(args); return null; },
            Ask = static (_, _) => Task.FromResult(new Net7ServerStatus(true, 42)), // nor a real server
            Browse = page => Told.Add(page.AbsoluteUri),
            StartSound = Whole.StartSound,
            Tell = (title, text) => { Told.Add(title + ": " + text); OnTell?.Invoke(); },
            Change = setup =>
            {
                Setup = setup;
                setup = Whole.ToTheTestsServer(setup, _server ?? throw new InvalidOperationException("this test has no server"), null);
                return Also?.Invoke(setup) ?? setup;
            },
            Made = client => { Host = client; Made?.Invoke(client); },
            Quit = Quits.Add,
            Variable = name => Variable(name),
            Update = (game, launcher, own, log) => Update(game, launcher, own, log),
            StartAgain = args =>
            {
                Assert.Equal(1, Window.Disposed);
                Again.Add(args);
            },
        });

        /// <summary>What happens from turn to turn: each step until it says that it is done; behind the last one the player ends the client.</summary>
        public void Play(params Func<EnbHostClient, bool>[] steps)
        {
            int at = 0;
            var since = Stopwatch.StartNew();
            Window.Of.OnPoll = () =>
            {
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(80), $"step {at}: " + string.Join(" / ", Lines)); // also before there is a kernel, and behind the last step
                if (Host?.Kernel is not { } kernel) return;
                if (at < steps.Length && steps[at](Host)) at++;
                if (at < steps.Length || Since.IsRunning) return;
                Since.Start();
                if (kernel.Front04 is EnbLoginTask login) login.Mode24 = EnbLoginTask.ModeEnd;
                else Window.Of.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
            };
        }
    }

    private static bool AtTheLogin(EnbHostClient client) => client.Kernel!.Front04 is EnbLoginTask { Connected30: true };

    private static bool LogsIn(EnbHostClient client)
    {
        if (client.Kernel!.Front04 is not EnbLoginTask { Connected30: true, Mode24: EnbLoginTask.ModeLogin } login) return false;
        fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        login.SetMode(EnbLoginTask.ModeLogsIn);
        return true;
    }

    private static bool Chooses(EnbHostClient client)
    {
        if (client.Kernel!.Front04 is not EnbLoginTask { Mode24: EnbLoginTask.ModeCharacters } login) return false;
        login.Slot1080 = 0;
        login.Enter();
        return true;
    }

    private static bool Plays(EnbHostClient client) => client.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector };

    // Two seconds are the rule (EnbHostClient.MostEnd); the rest is what a busy PC may need for the same work.
    private static readonly TimeSpan s_end = EnbHostClient.MostEnd + TimeSpan.FromSeconds(4);

    /// <summary>The end of the program from the player's word on: normal, with a server that does not take the goodbye, with a file of his that somebody holds.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("")]
    [InlineData("server")]
    [InlineData("file")]
    public void TheEndTakesTwoSecondsAtMost(string waits) => EnbHostLoopTests.Alone(server =>
    {
        using var gate = new ManualResetEventSlim();
        FileStream? held = null;
        long hidden = 0, gone = 0;
        var program = new Program(_root, server);
        program.Window.Of.OnHide = () => hidden = program.Since.ElapsedMilliseconds;
        program.Window.OnDispose = () => gone = program.Since.ElapsedMilliseconds;
        program.Play(LogsIn, Chooses, Plays, client =>
        {
            if (waits == "server") client.Network.Session!.Looking = gate.Wait;
            if (waits != "file") return true;
            string options = Path.Combine(program.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(options)!);
            held = new FileStream(options, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        });
        try
        {
            Assert.Equal(0, program.Run());
            var end = program.Since.Elapsed;
            output.WriteLine($"hidden at {hidden} ms, the window gone at {gone} ms");
            output.WriteLine($"{waits} {end.TotalMilliseconds:0} ms: {string.Join(" / ", program.Lines)}");
            Assert.InRange(end, TimeSpan.Zero, s_end);
            Assert.Equal((1, 1), (program.Window.Of.Hidden, program.Window.Disposed));
            Assert.Equal(waits == "server", program.Lines.Contains("SHUTDOWN: the network is left behind."));
            Assert.Equal(waits == "file", program.Lines.Contains("SHUTDOWN: a file of the player is not written."));
            Assert.Empty(program.Told);
            Assert.Equal(1, program.Prepared);
            Assert.Empty(Directory.GetFiles(Path.Combine(program.Folder, "crashes")));
        }
        finally
        {
            gate.Set();
            held?.Dispose();
            program.Host?.Network.Dispose();
        }
    });

    /// <summary>A driver that does not answer when its window goes: the process is ended after the two seconds, and the next start tells of no crash.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatStandsStillIsCutOff(bool within) => EnbHostLoopTests.Alone(server =>
    {
        using var gate = new ManualResetEventSlim();
        var program = new Program(_root, server);
        int marks = -1;
        string written = "", choices = "";
        void StandStill()
        {
            // Quit ends the process; here it lets the driver go on.
            while (program.Quits.Count == 0) Thread.Sleep(5);
            marks = Directory.GetFiles(Path.Combine(program.Folder, "crashes")).Length;
            // What is the player's is on the disk by now.
            written = File.ReadAllText(Path.Combine(program.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini"));
            choices = File.ReadAllText(Path.Combine(program.Folder, "startup.json"));
        }

        if (within) program.Window.Of.OnHide = StandStill;
        else program.Window.OnDispose = StandStill;
        program.Play(LogsIn, Chooses, Plays, client =>
        {
            client.Session!.Options!.FindFloat("Sound_Music"u8)->Value = 77f;
            program.Window.Of.Position = (4321, 200);
            return true;
        });
        Assert.Equal(0, program.Run());
        Assert.Equal(0, Assert.Single(program.Quits));
        Assert.Contains("77", written);
        Assert.Contains("4321", choices);
        Assert.Equal(0, marks);
        Assert.Contains("SHUTDOWN: cut off after two seconds, at " + (within ? "the picture" : "what is behind the client"), program.Lines);
        Assert.InRange(program.Since.Elapsed, TimeSpan.FromSeconds(1.9), s_end);
    });

    /// <summary>The program that only waits for the one with the dumps opens nothing and has its exit code.</summary>
    [Fact]
    public void TheProgramThatWaitsOpensNothing()
    {
        var program = new Program(_root, null) { Dump = 77 };
        Assert.Equal(77, program.Run("--username", "madeup"));
        Assert.Equal(["--username", "madeup"], program.Dumped!);
        Assert.Equal(0, program.Prepared);
        Assert.Equal(0, program.Opened);
    }

    /// <summary>A tool that asks for a replay gets no client: no second process, no window, no update, no server, and one line that says why.</summary>
    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    public void TheOldReplayStartsNothing(string value)
    {
        bool updates = false;
        var program = new Program(_root, null) { Dump = 77, Variable = name => name == "ENB_DIAG_OFFSCREEN_REPLAY" ? value : null, Update = (_, _, _, _) => { updates = true; return null; } };
        Assert.Equal(1, program.Run("--username", "madeup"));
        Assert.Contains("ENB_DIAG_OFFSCREEN_REPLAY", Assert.Single(program.Lines));
        Assert.Null(program.Dumped);
        Assert.Null(program.Host);
        Assert.Equal((0, 0, false), (program.Opened, program.Prepared, updates));
        Assert.Empty(program.Asked);
        Assert.Empty(program.Told);
    }

    /// <summary>With --logs the second process, which is the game, has to hear --logs too: it is started with the arguments as they came.</summary>
    [Fact]
    public void WithLogsTheGameHearsThemToo()
    {
        using var elsewhere = EnbTestOwnPlaces.At(_root); // the log of the session
        var program = new Program(_root, null) { Dump = 77 };
        try
        {
            Assert.Equal(77, program.Run("--logs", "--username", "madeup"));
            Assert.Equal(["--logs", "--username", "madeup"], program.Dumped!);
            Assert.True(DiagnosticFiles.Enabled);
        }
        finally { DiagnosticFiles.Take([]); }
    }

    /// <summary>Without a screen there is no box either: a line on the error output then, and none where the box is seen.</summary>
    [Fact]
    public void WithoutABoxItIsALine()
    {
        using var errors = new StringWriter();
        EnbHostProgram.Say("EnbNext could not continue", "There is no screen.\n\nDetails: a file", static (_, _) => true, errors);
        Assert.Equal("", errors.ToString());
        EnbHostProgram.Say("EnbNext could not continue", "There is no screen.\n\nDetails: a file", static (_, _) => false, errors);
        Assert.Equal("EnbNext could not continue: There is no screen. Details: a file" + Environment.NewLine, errors.ToString());
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AStartThatFailsIsToldAndLeavesItsFile() => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server);
        program.Window.Of.OnPresent = static () => throw new InvalidOperationException("made up");
        // He reads as long as he likes: the two seconds are over with the end.
        bool cut = false, later = false;
        program.OnTell = () =>
        {
            cut = program.Quits.Count > 0;
            Thread.Sleep(EnbHostClient.MostEnd + TimeSpan.FromSeconds(0.3));
            later = program.Quits.Count > 0;
        };
        Assert.Equal(1, program.Run());
        Assert.Equal(cut, later);
        Assert.Equal((1, 1), (program.Window.Of.Hidden, program.Window.Disposed));
        string told = Assert.Single(program.Told);
        Assert.StartsWith("EnbNext could not continue: ", told);
        string file = Assert.Single(Directory.GetFiles(Path.Combine(program.Folder, "crashes")));
        Assert.EndsWith(file, told);
        Assert.StartsWith("crash-", Path.GetFileName(file));
        Assert.Contains(program.Lines, static line => line.Contains("made up", StringComparison.Ordinal));
    });

    /// <summary>The folders are asked for until there is one or the player does not choose; what is found is kept.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFoldersAreAskedFor()
    {
        string wrong = Directory.CreateDirectory(Path.Combine(_root, "wrong")).FullName, root = EnbTestPlaces.Game()!.RootDirectory, launcher = EnbTestPlaces.Launcher()!;
        // He does not choose the game.
        var program = new Program(_root, null) { Installation = static () => null };
        program.Window.Folders.Enqueue(null);
        Assert.Equal(0, program.Run());
        Assert.Null(program.Host);
        Assert.Equal((1, 1), (program.Window.Told.Count, program.Window.Disposed));
        // A wrong one, the right one, and no launcher.
        program = new Program(_root, null) { Installation = static () => null, Launcher = static () => null };
        foreach (string? folder in new[] { wrong, root, wrong, null }) program.Window.Folders.Enqueue(folder);
        Assert.Equal(0, program.Run());
        Assert.Null(program.Host);
        Assert.Equal(5, program.Window.Told.Count);
        Assert.Equal((root, null), (program.Folders.EarthAndBeyondFolder, program.Folders.Net7Folder));
        // Both are chosen: the client is made. (It has no server here, so that is its end.)
        program = new Program(_root, null) { Installation = static () => null, Launcher = static () => null };
        foreach (string folder in new[] { root, launcher }) program.Window.Folders.Enqueue(folder);
        Assert.Equal(1, program.Run());
        Assert.NotNull(program.Setup);
        Assert.Equal((root, launcher), (program.Folders.EarthAndBeyondFolder, program.Folders.Net7Folder));
        // Both are found: what is found is kept, and nobody is asked.
        program = new Program(_root, null);
        Assert.Equal(1, program.Run());
        Assert.Empty(program.Window.Told);
        Assert.Equal((root, launcher), (program.Folders.EarthAndBeyondFolder, program.Folders.Net7Folder));
    }

    /// <summary>A shortcut with an account and a character: with the saved password of that account, on that server, into the game.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheArgumentsLeadIntoTheGame() => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server, intro: true);
        program.Play(Plays);
        Assert.Equal(0, program.Run("--username", "madeup", "--character", CharacterName, "--server", "ptr.net-7.org"));
        Assert.Equal("ptr.net-7.org", Assert.Single(program.Asked));
        Assert.Equal(AccountSecretStore.GameKey("ptr.net-7.org", "madeup"), Assert.Single(program.Keys));
        Assert.Null(program.Setup!.Films); // nobody waits for a film who comes by a shortcut
        Assert.Empty(program.Told);
    });

    internal const string CharacterName = "Aaa";

    /// <summary>What cannot be: he reads why, and his answer ends the client.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Unknown login server.", "notreal1", "--username", "madeup", "--character", "Aaa", "--server", "example.org")]
    [InlineData("Saved group not found.", "notreal1", "--group", "Wing")]
    [InlineData("Use saved credentials", "notreal1", "--password", "notreal1")]
    [InlineData("No saved game password", null, "--username", "madeup", "--character", "Aaa")]
    public void ALoginThatCannotBeIsToldAndEnds(string why, string? secret, params string[] args) => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server) { Secret = secret };
        string read = "";
        program.Play(client =>
        {
            if (client.Kernel!.Front04 is not EnbLoginTask { Question34: { Open7C: true } question } || !client.Launch!.Ended) return false;
            read = EnbHostLoopTests.Asked(client);
            question.Close();
            return true;
        });
        Assert.Equal(0, program.Run(args));
        Assert.StartsWith(why, read, StringComparison.Ordinal);
        Assert.Contains(Assert.Single(program.Asked), EnbHostProgram.Servers);
        Assert.Equal(secret is null ? 1 : 0, program.Keys.Count);
    });

    /// <summary>From the argument to the line: the login at the sector's server (0x2008) has a fifth byte for what is on, and none when nothing is. The other clients of a group get the same.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("", 5)]
    [InlineData("--no-popt", 4)]
    [InlineData("--NO-EXREORDER", 1)]
    [InlineData("--no-popt --no-exreorder", -1)]
    public void ASwitchOfTheProxyPartIsOffByItsArgument(string arguments, int fifth) => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server);
        program.Play(LogsIn, Chooses, Plays);
        Assert.Equal(0, program.Run(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        byte[] login = server.Seen.First(static d => d.Opcode == 0x2008).Body;
        Assert.Equal((fifth < 0 ? 4 : 5, fifth), (login.Length, login.Length == 5 ? login[4] : -1));
        string[] told = [.. program.Lines.Where(static l => l.StartsWith("The way to the server: ", StringComparison.Ordinal))];
        Assert.Equal((fifth & 1) == 0 || fifth < 0, told.Any(static l => l.Contains("/POPT is off")));
        Assert.Equal((fifth & 4) == 0 || fifth < 0, told.Any(static l => l.Contains("/EXREORDER is off")));
        Assert.Empty(program.Told); // it is no argument of the login, which would refuse it
    });

    /// <summary>In the program itself: the server that the player chooses at the login, and the other clients of the group that it was started for.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherServerAndAGroupHaveThemOffToo() => EnbHostLoopTests.Alone(server =>
    {
        var field = typeof(EnbHostNetwork).GetField("_options", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Net7FeatureFlags chosen = Net7FeatureFlags.UdpPacketOptimisation;
        var program = new Program(_root, server);
        program.Play(AtTheLogin, client =>
        {
            client.Login!.ChooseNextServer();
            chosen = ((Net7ServerOptions)field.GetValue(client.Network)!).ProxyFeatures;
            return true;
        });
        Assert.Equal(0, program.Run("--no-popt"));
        Assert.Equal(Whole.Nowhere.ProxyFeatures & ~Net7FeatureFlags.UdpPacketOptimisation, chosen);
        Assert.NotEqual(Whole.Nowhere.ProxyFeatures, chosen);

        SavedGameAccount one = new(Guid.NewGuid(), EnbHostProgram.Servers[0], "one", [new(0, "Aaa", "Terran", "Enforcer", 12)]), two = one with { Id = Guid.NewGuid(), Login = "two" };
        SavedLoginGroup wing = new(Guid.NewGuid(), "Wing", one.Server, [new(Guid.NewGuid(), one.Id, "Aaa"), new(Guid.NewGuid(), two.Id, "Aaa")]);
        program = new Program(_root, server) { Started = [] };
        File.WriteAllText(Path.Combine(program.Folder, "accounts.json"), System.Text.Json.JsonSerializer.Serialize(new[] { one, two }));
        File.WriteAllText(Path.Combine(program.Folder, "groups.json"), System.Text.Json.JsonSerializer.Serialize(new[] { wing }));
        program.Play(_ => program.Started.Count != 0);
        Assert.Equal(0, program.Run("--no-popt", "--no-update", "--group", "wing"));
        Assert.Contains("--no-popt", Assert.Single(program.Started));
        Assert.Contains("--no-update", program.Started[0]);
        Assert.DoesNotContain("--no-exreorder", program.Started[0]);
    });

    /// <summary>Another server that the player chooses has them off too, and so have the clients that this one starts for a group.</summary>
    [Fact]
    public void WhatIsOffIsOffForAll()
    {
        List<string> log = [];
        string[] args = ["--username", "madeup", "--no-popt", "--character", "Aaa"];
        var off = EnbHostProxySwitches.Take(ref args, log.Add);
        Assert.Equal(["--username", "madeup", "--character", "Aaa"], args);
        Assert.Equal(Net7FeatureFlags.UdpPacketOptimisation, off);
        Assert.Single(log);
        Assert.Equal(["--no-popt"], EnbHostProxySwitches.Arguments(off));
        Assert.Equal(["--no-popt", "--no-exreorder"], EnbHostProxySwitches.Arguments(off | Net7FeatureFlags.SectorCaching));
        Assert.Equal(Net7FeatureFlags.SectorCaching, EnbHostProxySwitches.Without(new Net7ServerOptions(), off).ProxyFeatures);
        Assert.Equal(new Net7ServerOptions().ProxyFeatures, EnbHostProxySwitches.Without(new Net7ServerOptions(), Net7FeatureFlags.None).ProxyFeatures);
        args = ["--logs"];
        Assert.Equal(Net7FeatureFlags.None, EnbHostProxySwitches.Take(ref args, log.Add));
        Assert.Single(args);
    }

    /// <summary>He closes the window in the middle of the first start: the program ends at once, says nothing to him, and the next start has whole thumbnails.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFirstStartCanBeGivenUp() => EnbHostLoopTests.Alone(server =>
    {
        string thumbnails = Path.Combine(_root, "thumbnails");
        var program = new Program(_root, server) { Thumbnails = thumbnails };
        var since = new Stopwatch();
        program.Window.Of.OnPoll = () =>
        {
            if (program.Host is not { Kernel: null } || since.IsRunning) return;
            since.Start();
            program.Window.Of.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
        };
        Assert.Equal(0, program.Run());
        Assert.InRange(since.Elapsed, TimeSpan.FromTicks(1), s_end);
        Assert.Empty(program.Told);
        Assert.Empty(program.Quits);
        Assert.Equal(1, program.Window.Disposed);
        Assert.Empty(Directory.GetFiles(Path.Combine(program.Folder, "crashes")));
        Assert.DoesNotContain(Directory.GetFiles(thumbnails), static f => !f.EndsWith(".th6", StringComparison.Ordinal) && !f.EndsWith(".key", StringComparison.Ordinal));
        Assert.Null(EnbRetailHost.Current);
        Assert.Null(EnbWW3D.MeshRenderer); // what was made went

        var again = new Program(_root, server) { Thumbnails = thumbnails };
        again.Play(AtTheLogin);
        Assert.Equal(0, again.Run());
        Assert.Empty(again.Told);
    });

    /// <summary>A store of secrets that is not there is a password that was not saved.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AStoreThatIsNotThereIsNoPassword()
    {
        EnbHostSetup? made = null;
        List<string> log = [];
        var places = new EnbHostPlaces { CrashFolder = null, ThumbnailFolder = null, TexturePacks = null, OwnFolder = static _ => null, Preferences = Path.Combine(_root, "startup.json"), Accounts = Path.Combine(_root, "accounts.json"), Groups = Path.Combine(_root, "groups.json"), Server = static _ => Whole.Nowhere, Secret = static _ => throw new IOException("madeup is not there"), KeepSecret = static (_, _) => { }, Ask = static (_, _) => Task.FromResult(default(Net7ServerStatus)), Change = setup => throw new OperationCanceledException((made = setup).ToString()?.Length.ToString()) };
        var preferences = new EnbStartupPreferencesFile(Path.Combine(_root, "startup.json"), log.Add);
        Assert.Throws<OperationCanceledException>(() => EnbHostProgram.Make(new Surface(), EnbTestPlaces.Game()!, EnbTestPlaces.Launcher()!, StartupLogin.ForMember("madeup", "Aaa", EnbHostProgram.Servers[0]), preferences, log.Add, places));
        Assert.Empty(made!.LaunchPassword!());
        Assert.DoesNotContain("madeup", Assert.Single(log)); // no name in the log
    }

    /// <summary>"/reconnect" in the chat of the whole client: the same character is in the game again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ReconnectIsPluggedIn() => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server);
        EnbSClient? first = null;
        program.Play(LogsIn, Chooses, Plays, client =>
        {
            first = client.Session;
            Assert.False(first!.OwnCommands!.Run("/nothing of Next's"u8));
            return first.OwnCommands.Run("/reconnect"u8);
        }, client => client.Session is { } session && !ReferenceEquals(session, first) && Plays(client));
        Assert.Equal(0, program.Run());
        Assert.Contains(program.Lines, static line => line.StartsWith("RECONNECT: ", StringComparison.Ordinal));
        Assert.DoesNotContain(program.Lines, static line => line.Contains("FAULT", StringComparison.Ordinal) || line.Contains("FAILED", StringComparison.Ordinal));
        // The film of the next start is as loud as the music of who played.
        Assert.Contains("\"SoundSettingsOwner\":14", File.ReadAllText(Path.Combine(program.Folder, "startup.json")).Replace(" ", ""));
    });

    /// <summary>What Next has of its own hears what the player types, one after the other; one that throws has had the line, and the server does not see it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ACommandThatThrowsCostsItself() => EnbHostLoopTests.Alone(server =>
    {
        var commands = new Commands();
        var program = new Program(_root, server) { Also = setup => setup with { Features = _ => [commands] } };
        program.Play(LogsIn, Chooses, Plays, client =>
        {
            Assert.True(client.Session!.OwnCommands!.Run("/one"u8));
            Assert.True(client.Session.OwnCommands.Run("/throws"u8));
            Assert.False(client.Session.OwnCommands.Run("hello"u8));
            return true;
        });
        Assert.Equal(0, program.Run());
        Assert.Equal(3, commands.Heard);
        Assert.Contains("CONTAINED FAULT (Commands)", Assert.Single(program.Lines, static line => line.Contains("FAULT", StringComparison.Ordinal)));
    });

    private sealed class Commands : IEnbHostFeature, IEnbOwnCommands
    {
        public int Heard;
        public bool Run(ReadOnlySpan<byte> line)
        {
            Heard++;
            if (line.SequenceEqual("/throws"u8)) throw new InvalidOperationException("made up");
            return line.SequenceEqual("/one"u8);
        }
    }

    /// <summary>The film of the start is there when the player wants it and nobody comes by an argument; it is as loud as the music of who played last. (It is not played here.)</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFilmOfTheStart() => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server, intro: true);
        IEnbHostFilm? film = null, none = null;
        program.Also = setup => setup with { Films = null };
        program.Made = client =>
        {
            film = program.Setup!.Films!(EnbFilmTask.First);
            none = program.Setup.Films("..//data//client//mixfiles//none.bik");
        };
        program.Play(AtTheLogin, client =>
        {
            Assert.Equal(0x8000 * 30 / 100f, EnbHostProgram.Volume(null), 1f);
            string file = Path.Combine(program.Folder, "output", "player4711_options.ini");
            Assert.Equal(0x8000 * 30 / 100f, EnbHostProgram.Volume((uint)EnbHostLaunch.NumberOf(4711)), 1f);
            var options = EnbOptionsManager.Load(4711, default, EnbGameFiles.Factory);
            options.FindFloat("Sound_Music"u8)->Value = 80f;
            options.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            options.Destroy();
            Assert.Equal(0x8000 * 80 / 100f, EnbHostProgram.Volume((uint)EnbHostLaunch.NumberOf(4711)), 1f);
            return true;
        });
        Assert.Equal(0, program.Run());
        Assert.NotNull(film);
        Assert.Null(none);
        film.Dispose();
        program = new Program(_root, server);
        program.Play(AtTheLogin);
        Assert.Equal(0, program.Run());
        Assert.Null(program.Setup!.Films);
    });

    // ---- what has to be plugged in

    /// <summary>What the program leaves empty, and why.</summary>
    private static readonly (string Name, string Why)[] Empty =
    [
        ("EnbHostSetup.Network", "for tests"),
        ("EnbHostSetup.Launch", "nobody comes by an argument in this test"),
        ("EnbHostSetup.Place", "nor as a member of a group"),
        ("EnbHostSetup.Update", "for tests of their own: EnbGameUpdateScreenTests"),
    ];

    /// <summary>Three ported things were found in one night that nobody had plugged in. So whatever the host can be given is given by the program, or is named here with its reason.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EveryHookOfTheHostIsGiven() => EnbHostLoopTests.Alone(server =>
    {
        var program = new Program(_root, server, intro: true) { Also = static setup => setup with { Films = null } };
        List<string> empty = [];
        program.Play(LogsIn, Chooses, Plays, client =>
        {
            foreach (var one in new object[] { program.Setup!, client.World }) Look(one, empty);
            return true;
        });
        Assert.Equal(0, program.Run());
        string unnamed = string.Join(", ", empty.Where(static name => !Empty.Any(n => n.Name == name)));
        Assert.True(unnamed.Length == 0, unnamed);
        string idle = string.Join(", ", Empty.Where(n => !empty.Contains(n.Name)).Select(static n => n.Name));
        Assert.True(idle.Length == 0, idle);
    });

    private static void Look(object one, List<string> empty)
    {
        foreach (var member in one.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!member.CanRead || !member.CanWrite || member.GetIndexParameters().Length != 0) continue;
            if (member.GetValue(one) is null or string { Length: 0 } or ReadOnlyMemory<byte> { Length: 0 }) empty.Add(one.GetType().Name + "." + member.Name);
        }
    }
}

/// <summary>The game and the launcher of the tests.</summary>
internal static class EnbTestPlaces
{
    public static EnbInstalledAssetPaths? Game() => EnbInstalledAssetLocator.TryLocate();
    public static string? Launcher() => EnbInstallDiscovery.FindLauncher();
}
