using System.Diagnostics;
using System.Runtime.InteropServices;
using EnbNext.App;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using SDL;
using SkiaSharp;
using Xunit.Abstractions;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;

namespace EnbNext.Net7.Tests;

/// <summary>The whole ported client in its loop, without a window: from the first turn to the last, with a server of the tests on this PC. The card answers nothing, the sound card is none, the player's folders are the tests' own.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostLoopTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-loop-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // A card that has always drawn everything already.
    [UnmanagedCallersOnly] private static int NoError() => 0;
    [UnmanagedCallersOnly] private static nint Fence(int condition, int flags) => 1;
    [UnmanagedCallersOnly] private static int Wait(nint fence, int flags, ulong time) => 0x911A;

    private static int s_deleted;
    [UnmanagedCallersOnly] private static void Delete(int count, int* names) => s_deleted += count;
    [UnmanagedCallersOnly] private static int Complete(int target) => 0x8CD5;

    /// <summary>A driver that does nothing; it has the compressed textures, as every desktop card under ANGLE.</summary>
    internal static EnbGlApi MakeGl()
    {
        var gl = MakeBare();
        gl.ContextInfo.Extensions.UnionWith([EnbOpenGlD3D8.Dxt1Extension, EnbOpenGlD3D8.Dxt3Extension, EnbOpenGlD3D8.Dxt5Extension]);
        return gl;
    }

    private static EnbGlApi MakeBare() => new(new(EnbGlProfileType.OpenGLES, 3, 0), static name => name switch
    {
        "glFenceSync" => (nint)(delegate* unmanaged<int, int, nint>)&Fence,
        "glClientWaitSync" => (nint)(delegate* unmanaged<nint, int, ulong, int>)&Wait,
        "glDeleteFramebuffers" => (nint)(delegate* unmanaged<int, int*, void>)&Delete,
        "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<int, int>)&Complete,
        "glGetError" => (nint)(delegate* unmanaged<int>)&NoError,
        _ => EnbOpenGlDX8NoAllocationTests.Resolve(name),
    });

    internal sealed class Surface : IEnbHostSurface, IEnbMessageWindow, IEnbDisplayWindow, IEnbCardWindow
    {
        public readonly Queue<SDL_Event> Events = [];
        public int Presented, Hidden, Size = 1024;
        public Action? OnPresent, OnPoll;
        public bool IsFront = true;

        public IEnbMessageWindow Messages => this;
        public IEnbDisplayWindow Display => this;
        public IEnbCardWindow Card => this;
        /// <summary>Asked by the rest behind a turn too, outside of everything that catches a fault.</summary>
        public Action? OnRest;
        public bool Front { get { OnRest?.Invoke(); return IsFront; } }
        public bool Poll(out SDL_Event e)
        {
            Polls++;
            OnPoll?.Invoke();
            return Events.TryDequeue(out e);
        }
        public int Polls, LetsGo, AsksToClose;
        public bool Take(out SDL_Event e) => Events.TryDequeue(out e);
        public Action? Held { get; set; }
        public void LetGo() => LetsGo++;
        public void Present()
        {
            Presented++;
            OnPresent?.Invoke();
            if (!Waits && Seen++ == 0) OnSeen?.Invoke();
        }
        /// <summary>How the window came, the pictures the player has seen, and how often it was laid over the others.</summary>
        public bool? OpenedQuietly;
        public int Seen, Overs;
        public Action? OnOpen, OnSeen;
        public bool Waits { get; set; }
        public void Open(bool quiet) { OpenedQuietly = quiet; OnOpen?.Invoke(); }
        public void Above() => Overs++;
        public Action? OnHide;
        public void Hide() { Hidden++; OnHide?.Invoke(); }
        public bool CloseRequested() { AsksToClose++; return false; }
        public Func<SKBitmap>? Capture => null;
        public SKBitmap Read() => new(16, 16);

        public int PixelWidth => Size;
        /// <summary>As high as a screen of 4:3, or so high.</summary>
        public int? High;
        public int PixelHeight => High ?? Size * 3 / 4;
        public float Density => 1f;
        public ulong Ticks => 0;
        public SDL_Keymod Modifiers { get; set; }
        public float X = 10f, Y = 10f;
        public void Pointer(out float x, out float y) => (x, y) = (X, Y);
        public void Warp(float x, float y) { }
        public readonly List<bool> Pointers = [];
        public void ShowPointer(bool show) => Pointers.Add(show);
        public uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers) => 0;
        public Func<ushort, uint> Native = static _ => 0;
        public uint VirtualKeyOf(ushort raw) => Native(raw);
        public uint CaretBlinkTime => 500;

        public EnbWindowState State { get; set; }
        EnbUiSize IEnbDisplayWindow.Size => new(Size, PixelHeight);
        public (int X, int Y) Position { get; set; } = (10, 20);
        public double? UiScale { get; set; }
        public double Scale => UiScale ?? 1;
        public string Title = "";
        public void SetTitle(string title) => Title = title;
        public bool Framed = true;
        public int Raised;
        public double? Thumbnail;
        public (int X, int Y, int Width, int Height) Placed;
        public void Frame(bool on) => Framed = on;
        public int TitleHeight => 0;
        public double? ThumbnailScale { set => Thumbnail = value; }
        double IEnbDisplayWindow.Density => 1;
        public void Place(int x, int y, int width, int height) => (Placed, Position) = ((x, y, width, height), (x, y));
        public void Raise() => Raised++;
        public void RefreshSize() { }
        public void SetPixelSize(int width, int height) => Size = width;
        public void SetFullScreen(bool on) => State = on ? EnbWindowState.FullScreen : EnbWindowState.Normal;
        public void Maximize() { }
        public void Restore() { }
        private static readonly SdlScreen s_screen = new((SDL_DisplayID)1, new(0, 0, 2560, 1440), new(0, 0, 2560, 1400), 2560, 1440, 1, 1);
        public SdlScreen Screen => s_screen;
        public SdlScreen[] Screens => [s_screen];
        public SdlScreen Primary => s_screen;
        public EnbDisplayChoice[]? Sizes;
        public IReadOnlyList<EnbDisplayChoice> Choices(EnbDisplayChoice current) => Sizes ?? [current];

        public bool CanSwitch => true;
        public long OnCard = 1;
        long? IEnbCardWindow.Card => OnCard;
        public bool Lost { get; set; }
        public (string Key, string Name, long Id)[] Cards() => [("one", "The card", 1), ("two", "Another", 2)];
        public void Switch(long? id) => (OnCard, Gl) = (id ?? 1, MakeGl());
        public int Refuses;
        public void Remake(long? id)
        {
            if (Refuses-- > 0) throw new InvalidOperationException("not yet");
            (OnCard, Gl, Lost) = (id ?? 1, MakeGl(), false);
        }

        public EnbGlApi Gl { get; private set; } = MakeGl();
    }

    internal sealed class Feature : IEnbHostFeature
    {
        public int Sessions, Befores, Behinds, Ends;
        public readonly List<bool> Left = [];
        public void LeaveCard(bool lost) => Left.Add(lost);
        public Action? OnBehind;
        public Action<EnbSClient>? OnSession;
        public void Session(EnbSClient client) { Sessions++; OnSession?.Invoke(client); }
        public bool WithoutKernel;
        public void Before(EnbKernel kernel) { Befores++; WithoutKernel |= kernel is null; }
        public void Behind(EnbKernel kernel) { Behinds++; WithoutKernel |= kernel is null; OnBehind?.Invoke(); }
        public Action<TimeSpan>? OnEnd;
        public void End(TimeSpan limit) { Ends++; OnEnd?.Invoke(limit); }
    }

    internal sealed class Pages : IEnbHostPages
    {
        public int Drawn, Pumped;
        public readonly List<bool> Left = [];
        public Action? OnDraw;
        public IEnbBrowserLinks? Links => null;
        public bool Any { get; set; }
        public void Draw(EnbGlApi gl, int width, int height) { Drawn++; OnDraw?.Invoke(); }
        public void LeaveCard(bool lost) => Left.Add(lost);
        public bool Handle(in SDL_Event e) => Any && e.type == (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED;
        public void Pump() => Pumped++;
        public bool End(TimeSpan limit) => true;
    }

    internal sealed class Client : IDisposable
    {
        public readonly Surface Surface = new();
        public readonly Feature Feature = new();
        public readonly EnbHostClient Host;
        public readonly List<string> Log = [];
        public readonly string Folder;

        public readonly Pages Browser = new();
        /// <summary>What the player's own browser would have shown.</summary>
        public readonly List<Uri> Outside = [];
        /// <summary>The store of the secrets of this PC, which no test ever touches; a key without a value: "notreal1".</summary>
        public readonly System.Collections.Concurrent.ConcurrentDictionary<string, string?> Secrets = new();
        public Action<string>? OnSecret;
        /// <summary>The site of Net-7, which no test ever asks.</summary>
        public readonly EnbHostImportTests.Site Site = new();
        public Action<string>? OnKept;
        /// <summary>Who was asked how he is, and what he says.</summary>
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Asked = new();
        public Func<string, CancellationToken, Task<Net7ServerStatus>> Status = static (_, _) => Task.FromResult(new Net7ServerStatus(true, 42));
        /// <summary>Another server that the player chooses.</summary>
        public Func<string, Net7ServerOptions> Other = static _ => Nowhere;
        /// <summary>A folder is shown to him: only told, nothing opens on this PC.</summary>
        public Action<string> OnShowFolder = static _ => { };
        /// <summary>What Next has of its own, as the program gives it.</summary>
        public EnbHostOwnThings Own = null!;
        public EnbHostTold Report = null!;
        public EnbHostGroupLaunch Launch = null!;
        /// <summary>The Forge and Discord, which no test ever reaches.</summary>
        public readonly EnbHostToldTests.Forge Forge = new();
        public readonly EnbHostToldTests.Friends Friends = new();
        /// <summary>The arguments of the clients that would have been started beside this one.</summary>
        public readonly List<string[]> Started = [];

        public Client(string root, Server server, Action<Client>? before = null, bool better = false, StartupLogin? login = null, Net7ServerOptions? options = null, IEnbHostSurface? window = null, EnbQualityOfLifeOptions? choices = null, IEnbHostFeature[]? features = null, IEnbPageSource? pages = null, string? thumbnails = null, string? folder = null, Action<string>? files = null, NextRecording? recording = null, Func<string, IEnbHostFilm?>? films = null, NextBlackBox? box = null, bool firstTime = false)
        {
            Folder = Directory.CreateDirectory(folder ?? Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;
            while (EnbNext.Installation.EnbWholeFile.TakeWord(out _)) { } // what a test before this one left for the player: the process is another one there
            files?.Invoke(Folder);
            var kept = new EnbStartupPreferencesFile(Path.Combine(Folder, "startup.json"), Say);
            if (folder is null || !File.Exists(Path.Combine(Folder, "startup.json"))) Assert.True(kept.Write(kept.Read() with { PlayStartupIntro = false, QualityOfLife = choices, EnhancedGraphics = better ? new(true, true) : null, QuickSetup = firstTime ? null : new(Asked: true) }));
            // The program's own function, so that nothing is plugged in here only.
            Host = EnbHostProgram.Make(window ?? Surface, EnbTestPlaces.Game()!, EnbTestPlaces.Launcher()!, login, kept, Say, new EnbHostPlaces
            {
                PlayerFolder = _ => Path.Combine(Folder, "output"), PictureFolder = _ => Path.Combine(Folder, "pictures"), CrashFolder = Path.Combine(Folder, "crashes"), Preferences = Path.Combine(Folder, "startup.json"), ChatLogs = Path.Combine(Folder, "logs"), Music = Path.Combine(Folder, "music"), ShowFolder = folder => OnShowFolder(folder), OwnFolder = _ => Path.Combine(Folder, "own"), ThumbnailFolder = thumbnails ?? EnbTestInstallation.Kept, TexturePacks = null,
                Server = name => Other(name), Secret = key => { OnSecret?.Invoke(key); return Secrets.GetValueOrDefault(key, key == "site-login" ? null : "notreal1"); }, KeepSecret = (key, value) => { Secrets[key] = value; OnKept?.Invoke(key); }, Accounts = Path.Combine(Folder, "accounts.json"), Groups = Path.Combine(Folder, "groups.json"), StartClient = args => { lock (Started) Started.Add(args); return null; }, Ask = (name, stop) => { Asked.Enqueue(name); return Status(name, stop); }, StartSound = StartSound, Browse = page => { lock (Outside) Outside.Add(page); }, Pages = _ => pages, Site = () => new Net7SiteAccounts(Site), Reports = () => new HttpClient(Forge), ReportAddress = "http://forge.invalid/reports", ReportsWaiting = Path.Combine(Folder, "reports"), Discord = Friends.Connect,
                Change = setup => ToTheTestsServer(setup, server, options) with { TutorialFile = Path.Combine(Folder, "tutorial.dat"), MakePages = pages is null ? (_, _) => Browser : setup.MakePages, Films = films, Features = client =>
                {
                    var all = setup.Features!(client);
                    Launch = all.OfType<EnbHostGroupLaunch>().Single();
                    (Own, Report) = (all.OfType<EnbHostOwnThings>().Single(), all.OfType<EnbHostTold>().Single());
                    return [.. all, Feature, .. features ?? []];
                } },
                Recordings = Path.Combine(Folder, "recordings"),
            }, recording: recording ?? box?.Recording, box: box);
            before?.Invoke(this);
            Host.Start();
        }

        // As the program makes it, over the encrypted lines, to the test's own ports and with its certificate, which no Windows knows.
        internal static EnbHostSetup ToTheTestsServer(EnbHostSetup setup, Server server, Net7ServerOptions? options) => ToTheTestsServer(setup, options ?? server.Options with { ProxyFeatures = setup.Server.ProxyFeatures });

        private static EnbHostSetup ToTheTestsServer(EnbHostSetup setup, Net7ServerOptions options) => setup with
        {
            Server = options,
            TexturePacks = null, // what the player of this PC has chosen is none of a test's business
            Clipboard = null,
            Network = (failed, ship) =>
            {
                var network = new EnbHostNetwork(options) { GlobalRest = 0, Failed = failed, Ship = ship, Data = setup.Data, GalaxyMap = setup.GalaxyMap };
                NextReconnectTests.Trust(network);
                return network;
            },
        };

        /// <summary>Until a test has said which server it means: this PC, and ports nobody listens at.</summary>
        internal static Net7ServerOptions Nowhere => new() { Host = "127.0.0.1", TicketTcpPort = 1, GlobalTcpPort = 1, MasterControlUdpPort = 1, MasterHandoffUdpPort = 1 };

        internal static EnbHostSound? StartSound()
        {
            // A process has one start of the sound; each test is one.
            typeof(EnbHostSound).GetField("s_only", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.SetValue(null, null);
            return EnbHostSound.Start(AppContext.BaseDirectory, new EnbMilesSoftwareDevice(), true);
        }

        private void Say(string text) { lock (Log) Log.Add(text); }
        /// <summary>What the log has; not that a picture took a second, which it does on a PC that has much to do.</summary>
        public string[] Told { get { lock (Log) return [.. Log.Where(static l => !l.StartsWith("STOP: ", StringComparison.Ordinal))]; } }

        /// <summary>How many seconds it waits for anything; several clients on one PC take their time.</summary>
        public int Patience { get; init; } = 60;

        public void Until(Func<bool> done, string what)
        {
            for (var since = Stopwatch.StartNew(); !done();)
            {
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(Patience), what + ": " + string.Join(" / ", Told));
                Assert.True(Host.Turn(), what + ": the client has ended: " + string.Join(" / ", Told));
            }
        }

        public EnbLoginTask Login()
        {
            Until(() => Host.Kernel!.Front04 is EnbLoginTask { Connected30: true }, "the login and its connection");
            return (EnbLoginTask)Host.Kernel!.Front04!;
        }

        public EnbSClient Enter(string account = "madeup")
        {
            var login = Login();
            fixed (byte* name = System.Text.Encoding.Latin1.GetBytes(account + "\0"), password = "notreal1\0"u8)
            {
                login.SetUserName(name);
                login.SetPassword(password);
            }

            login.SetMode(EnbLoginTask.ModeLogsIn);
            Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
            login.Slot1080 = 0;
            login.Enter();
            Until(() => Host.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector }, "the sector's server");
            return Host.Session!;
        }

        public void Dispose() => Host.End();
    }

    // The process as other tests want to find it again; the loop gives everything itself.
    internal static void Alone(Action<Server> body)
    {
        using var server = new Server();
        EnbClientWorldTests.AnswerAll(server);
        var (faults, load, report, clipboard, pictures, begin, camera, front) = (EnbNext.Engine.Packets.EnbSClientPackets.PassFaults, EnbTextureLoader.LoadFailed, EnbRetailReport.DiagnosticManager, EnbClipboard.Host, EnbSClient.Screenshots,
            EnbNext.Engine.Packets.EnbSClientPackets.LogFault, EnbCameraModes.PlayerFiles, EnbThumbnailManager.Front);
        EnbClientStartTests.Alone(new EnbClientStartTests.Host(), () =>
        {
            EnbTimerOrigin.Reset();
            EnbGameFiles.StartOver();
            try { body(server); }
            finally
            {
                (EnbNext.Engine.Packets.EnbSClientPackets.PassFaults, EnbTextureLoader.LoadFailed, EnbRetailReport.DiagnosticManager, EnbClipboard.Host, EnbSClient.Screenshots, EnbNext.Engine.Packets.EnbSClientPackets.LogFault,
                    EnbCameraModes.PlayerFiles, EnbThumbnailManager.Front) = (faults, load, report, clipboard, pictures, begin, camera, front);
                EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(30)); // here the process goes on, and so does what was still being written into the test's folder
            }
        });
    }

    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static void NothingIsThere()
    {
        Assert.True(EnbKernel.Instance is null && EnbRetailHost.Current is null && EnbClientStart.Options is null && EnbWWAudio.Engine == null);
        Assert.True(EnbObjectFaults.Failed is null && EnbOwnInterface.Failed is null && EnbSClient.Screenshots is null && EnbClientStart.OptionsRead is null && EnbTextureLoader.LoadFailed is null);
        Assert.Null(EnbWindowMessages.Head);
    }

    /// <summary>"Quit to Desktop": behind the last picture of the game the window goes at once, before its parts are taken down, and nothing waits for the lines.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGameEndsAtOnce() => Alone(server =>
    {
        using var client = new Client(_root, server);
        EnbOwnThingsTests.Enters(client).SetMode(0); // in space
        var game = (EnbGameTask)client.Host.Kernel!.Front04!;
        bool over = false;
        client.Surface.OnPresent = () =>
        {
            // What the server's answer to the goodbye makes of the task, in the picture's own turn.
            if (over) return;
            over = true;
            typeof(EnbGameTask).GetProperty("Mode68")!.SetValue(game, EnbGameTask.Mode.End);
            typeof(EnbGameTask).GetField("_endsAtA0", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(game, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 5);
        };
        client.Until(() => over, "a picture");
        Assert.Equal(1, client.Surface.Hidden);
        Assert.NotNull(client.Host.Session);
        Assert.True(client.Host.Network.Connections > 0);
        Assert.False(client.Host.Turn());
        client.Host.End();
        Assert.Equal(1, client.Surface.Hidden);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void FromTheFirstTurnToTheLast()
    {
        uint before = 0;
        for (int round = 0; round < 3; round++)
        {
            Alone(server =>
            {
                if (round == 2) before = Blocks;
                using (var client = new Client(_root, server))
                {
                    int start = client.Surface.Presented;
                    Assert.Equal(2, start); // the picture of the start, shown before anything is loaded behind it
                    client.Login();
                    client.Until(() => client.Surface.Presented > start, "the login's picture");
                    var session = client.Enter();
                    Assert.Equal("sector", server.Next(0x02).To);
                    for (int i = 0; i < 50; i++) Assert.True(client.Host.Turn());
                    Assert.Equal((1, 0), (client.Feature.Sessions, client.Feature.Ends));
                    Assert.True(client.Feature.Befores > 50 && Math.Abs(client.Feature.Befores - client.Feature.Behinds) <= 1);
                    Assert.NotNull(session.MainView1354!.ScenePicture);
                    Assert.Same(client.Host.Marks, client.Host.Kernel!.Marks);
                    Assert.NotNull(EnbClientStart.OptionsRead);
                    Assert.Empty(client.Told);
                    string crashes = Path.Combine(client.Folder, "crashes");
                    Assert.StartsWith("running-", Path.GetFileName(Assert.Single(Directory.GetFiles(crashes))));
                    client.Feature.OnEnd = _ => Assert.Single(Directory.GetFiles(crashes)); // until the last step
                    var end = Stopwatch.StartNew();
                    client.Host.End();
                    Assert.True(end.Elapsed < TimeSpan.FromSeconds(3), end.Elapsed.ToString());
                    Assert.Equal((1, 1), (client.Surface.Hidden, client.Feature.Ends));
                    client.Host.End();
                    Assert.Equal((1, 1), (client.Surface.Hidden, client.Feature.Ends));
                    Assert.Empty(client.Told);
                    Assert.Empty(Directory.GetFiles(crashes));
                    // His options lie where retail has them, the window's in Next's own file.
                    Assert.True(File.Exists(Path.Combine(client.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini")));
                    Assert.True(File.Exists(Path.Combine(client.Folder, "startup.json")));
                }

                NothingIsThere();
                if (round == 2) Assert.Equal(before, Blocks);
            });
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCrossAsksAtTheLoginAndEndsTheGameAtOnce() => Alone(server =>
    {
        using var client = new Client(_root, server);
        var login = client.Login();
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
        Assert.True(client.Host.Turn());
        Assert.True(login.Question34!.Open7C);
        Assert.True(client.Host.Turn());
        login.Question34.Close();
        client.Enter();
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
        int turns = client.Feature.Befores;
        Assert.False(client.Host.Turn());
        Assert.Equal(turns, client.Feature.Befores); // at once: the kernel has no turn more, in which it would sleep
    });

    /// <summary>The server has gone and the login says so: with the answer another login comes, and the client goes on. Only a login by the arguments that was refused ends it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AServerThatIsGoneLeadsToAnotherLogin(bool byArguments) => Alone(server =>
    {
        if (byArguments) server.Answers[0x2000] = _ => (0x2001, System.Text.Encoding.Latin1.GetBytes("Valid=FALSE\r\nreasoncode=INV-100\r\nreasontext=no\r\n"));
        using var client = new Client(_root, server, login: byArguments ? StartupLogin.ForMember("madeup", "Aaa", EnbHostProgram.Servers[0]) : null);
        var launch = client.Host.Launch;
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Connected30: true }, "the login");
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        if (byArguments) client.Until(() => launch!.Ended, "the refusal");
        else
        {
            // While nobody logs in he does not hear of a server that goes: the login has another connection.
            client.Until(() => client.Host.Network.Session is not null, "the server");
            client.Host.Network.Session!.Dispose();
            for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
            client.Until(() => login.Connected30, "another connection");
            Assert.Same(login, client.Host.Kernel.Front04);
            Assert.True(login.Mode24 == EnbLoginTask.ModeLogin && !login.Question34!.Open7C);
            login.Mode24 = EnbLoginTask.ModeError;
        }

        Assert.True(client.Host.Turn());
        login.Question34!.Close();
        login.Mode24 = EnbLoginTask.ModeEnd; // his answer
        bool more = true;
        for (int i = 0; i < 5 && more; i++) more = client.Host.Turn();
        Assert.Equal(!byArguments, more);
        if (!more) return;
        Assert.NotSame(login, client.Host.Kernel!.Front04);
        client.Enter();
    });

    /// <summary>The login ends the game ("Quit"): the kernel says so, and no window was closed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLoginEndsTheGame() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login().Mode24 = EnbLoginTask.ModeEnd;
        bool more = true;
        for (int i = 0; i < 3 && more; i++) more = client.Host.Turn();
        Assert.False(more);
    });

    /// <summary>What the port tells by itself reaches the log of the session, and a picture of the screen its folder.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThePortTellsAndPicturesReachTheirPlace() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        EnbSClient.Screenshots!.Take("ScreenShot", 1.3f, 1);
        for (int i = 0; i < 3; i++) client.Host.Turn();
        var session = client.Enter();
        var fault = new InvalidOperationException("made up");
        EnbNext.Engine.Packets.EnbSClientPackets.LogFault!(fault);
        EnbTextureLoader.LoadFailed!("a.tga", fault);
        EnbObjectFaults.Failed!("an object", fault);
        session.ListenerFailed!(this, fault);
        Assert.NotNull(EnbOwnInterface.Failed);
        Assert.Equal(4, client.Told.Length);
        Assert.All(client.Told, static line => Assert.Contains("made up", line));
        client.Host.End();
        Assert.Single(Directory.GetFiles(Path.Combine(client.Folder, "pictures")));
    });

    /// <summary>A file of the player that somebody holds until the end is told; the end waits for it no longer than its two seconds.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFileThatCannotBeWrittenIsTold() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Enter();
        string options = Path.Combine(client.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(options)!);
        using (new FileStream(options, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var end = Stopwatch.StartNew();
            client.Host.End();
            Assert.True(end.Elapsed < TimeSpan.FromSeconds(4), end.Elapsed.ToString());
        }

        Assert.Contains("SHUTDOWN: a file of the player is not written.", client.Told);
        NothingIsThere();
    });

    /// <summary>Main starts the ported client with all arguments as they came (--logs is taken out by the program itself, behind the dump).</summary>
    [Fact]
    public void TheProgramStartsThePortedClient()
    {
        static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
        string own = Path.Combine("EnbNext.App", "EnbHostClient.cs"), program = Path.Combine("EnbNext.App", "EnbHostProgram.cs");
        int looked = 0, mains = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.EndsWith(own, StringComparison.Ordinal) || file.EndsWith(program, StringComparison.Ordinal)) continue; // the program makes it, and Main calls the program:
            if (file.EndsWith(Path.Combine("EnbNext.App", "Program.cs"), StringComparison.Ordinal))
            {
                string main = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), "//.*", "");
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(main, @"\bEnbHostProgram\b"));
                Assert.Contains("return EnbHostProgram.Run(args);", main);
                Assert.DoesNotMatch(@"\bSdlApplication\b|\bDiagnosticFiles\b|\bargs\s*=[^=]", main);
                mains++;
                continue;
            }
            looked++;
            string text = File.ReadAllText(file);
            if (!text.Contains("EnbHost", StringComparison.Ordinal) && !text.Contains("EnbClientStart", StringComparison.Ordinal)) continue;
            text = System.Text.RegularExpressions.Regex.Replace(text, "//.*", "");
            // The program round the loop is not even named elsewhere, not in a text either; of the start only its options are.
            Assert.False(System.Text.RegularExpressions.Regex.IsMatch(text, @"\bEnbHostClient\b|\bEnbHostProgram\b|\bEnbHostPlaces\b|new\s+EnbClientStart\b|\bEnbClientStart\??\s+\w+\s*[=;(,)]|typeof\(EnbClientStart\)|""[^""\n]*EnbClientStart"), file);
        }

        Assert.True(looked > 500 && mains == 1, looked + " " + mains);
    }

    /// <summary>Each turn says who has it and what packet came last, for the file about a client that stands still.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientThatStandsStillCouldSayWhere() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        client.Host.Turn();
        Assert.Equal("EnbLoginTask", client.Host.Silent!.Last.Where);
        client.Enter();
        long turns = client.Host.Silent.Last.Turns;
        client.Host.Turn();
        Assert.Equal(("EnbGameTask", 0x36, turns + 1), client.Host.Silent.Last); // the way into the sector
    });

    private sealed class Lines : IEnbChatListener
    {
        public readonly List<string> All = [];
        public void Add(int kind, ref readonly EnbHeapString line)
        {
            fixed (EnbHeapString* p = &line) All.Add(kind.ToString("X") + " " + p->ToString());
        }
    }

    /// <summary>The chat says which file a picture of the screen is, once; a picture made at the login says nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChatSaysWhichFileAPictureIs() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        string pictures = Path.Combine(client.Folder, "pictures");
        EnbSClient.Screenshots!.Take("ScreenShot", 1.3f, 1);
        client.Until(() => Directory.Exists(pictures) && Directory.GetFiles(pictures).Length == 1, "the first picture");
        var lines = new Lines();
        client.Feature.OnSession = session => session.ChatListener = lines; // before its first turn
        client.Enter();
        for (int i = 0; i < 5; i++) client.Host.Turn();
        Assert.DoesNotContain(lines.All, static line => line.Contains("Saved as", StringComparison.Ordinal));
        // No picture is drawn while a sector loads, so the one the client would read is drawn by hand.
        client.Host.Pictures.Take("ScreenShot", 1.3f, 2);
        client.Host.Pictures.FrameDrawn();
        client.Until(() => lines.All.Exists(static line => line.Contains("Saved as", StringComparison.Ordinal)), "the line");
        for (int i = 0; i < 5; i++) client.Host.Turn();
        string said = Assert.Single(lines.All, static line => line.Contains("Saved as", StringComparison.Ordinal));
        string file = Path.GetFileName(Assert.Single(Directory.GetFiles(pictures, "*.jpg")));
        Assert.StartsWith("17 ", said);
        Assert.EndsWith("Saved as " + file, said);
        Assert.Empty(client.Told);
    });

    /// <summary>What throws costs itself: an event, one of Next's own things, a turn. It is told once, and the client goes on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThrowsCostsItself() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        client.Feature.OnBehind = static () => throw new InvalidOperationException("Next's own");
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Contains("CONTAINED FAULT (Feature)", Assert.Single(client.Told));
        client.Feature.OnBehind = null;
        int thrown = 0;
        client.Surface.OnPresent = () => { if (thrown++ < 3) throw new InvalidOperationException("a picture"); };
        int before = client.Feature.Behinds;
        for (int i = 0; i < 6; i++) Assert.True(client.Host.Turn());
        Assert.Equal(before + 6, client.Feature.Behinds);
        Assert.Contains("a picture", client.Told[1]);
        Assert.True(thrown > 3);
        Assert.IsType<EnbLoginTask>(client.Host.Kernel!.Front04);
    });

    /// <summary>Three seconds of turns that fail, and the player is at the login, with a word about it; nothing of the session is left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhenEveryTurnFailsTheLoginComes() => Alone(server =>
    {
        using var client = new Client(_root, server);
        var session = client.Enter();
        bool fails = true;
        client.Surface.OnPoll = () => { if (fails) throw new InvalidOperationException("each time"); };
        client.Until(() =>
        {
            if (client.Host.Kernel!.Front04 is not EnbLoginTask) return false;
            fails = false;
            return true;
        }, "the way back");
        Assert.False(session.HasParts);
        Assert.Contains(client.Told, static line => line.Contains("returning to the login screen", StringComparison.Ordinal));
        Assert.True(((EnbLoginTask)client.Host.Kernel!.Front04!).Question34!.Open7C);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        ((EnbLoginTask)client.Host.Kernel.Front04).Question34!.Close();
        client.Enter(); // and he plays on
    });

    /// <summary>Quitting takes two seconds at most, whatever waits.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheEndWaitsForNobody() => Alone(server =>
    {
        using var gate = new ManualResetEventSlim();
        var client = new Client(_root, server);
        try
        {
            client.Enter();
            client.Host.Network.Session!.Looking = gate.Wait; // the thread that sends stands still
            var end = Stopwatch.StartNew();
            client.Host.End();
            Assert.InRange(end.Elapsed.TotalSeconds, 1.0, 4.0);
            Assert.Contains("SHUTDOWN: the network is left behind.", client.Told);
            NothingIsThere();
        }
        finally
        {
            gate.Set();
            client.Dispose();
            client.Host.Network.Dispose();
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AStartThatFailsHasTheSameEnd() => Alone(server =>
    {
        Client? client = null;
        Assert.Throws<InvalidOperationException>(() => new Client(_root, server, made =>
        {
            client = made;
            made.Surface.OnPresent = static () => throw new InvalidOperationException("no window");
        }));
        client!.Host.End();
        NothingIsThere();
    });

    /// <summary>A lost card: nothing is drawn, and the client goes on when there is one again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALostCardComesBack() => Alone(server =>
    {
        using var client = new Client(_root, server);
        var login = client.Login();
        int shown = client.Surface.Presented, drawn = EnbWW3D.FrameCount;
        client.Surface.Refuses = 2;
        client.Surface.Lost = true;
        client.Until(() =>
        {
            if (!client.Surface.Lost) return true;
            Assert.Equal(shown, client.Surface.Presented);
            Assert.True(EnbWW3D.FrameCount <= drawn + 1); // retail notices it at the end of a picture, and draws none after that
            return false;
        }, "another device");
        client.Until(() => client.Surface.Presented > shown + 3, "pictures again");
        Assert.Same(login, client.Host.Kernel!.Front04);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSizeAndTheWindowsPlaceAreTaken() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        client.Surface.Size = 1600;
        client.Surface.Position = (300, 200);
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_MOVED });
        client.Until(() => client.Host.Window.Preferences.X == 300, "the place");
        Assert.Equal((1600, 1200), (EnbRetailHost.Current!.Dx8.ResolutionWidth, EnbRetailHost.Current.Dx8.ResolutionHeight));
        Assert.True(client.Host.Turn());
        Assert.Contains("300", File.ReadAllText(Path.Combine(client.Folder, "startup.json")));
    });

    /// <summary>Next's own files too, which are looked at once a second for some seconds after they were written: with a full PC the three rounds fall into that time.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ThreeHundredQuietTurnsMakeNoGarbage(bool written) => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Enter();
        for (int i = 0; i < 200; i++) client.Host.Turn();
        if (written)
        {
            // Each second, as if the PC were full.
            File.WriteAllText(Path.Combine(client.Folder, "settings-scopes.json"), "{}");
            File.Delete(Path.Combine(client.Folder, "settings-scopes.json"));
            string shared = Path.Combine(Directory.CreateDirectory(Path.Combine(client.Folder, "all-characters")).FullName, "navigation.json");
            // One that stays new for the watch, and is the same: it is read once.
            File.SetLastWriteTimeUtc(Path.Combine(client.Folder, "startup.json"), DateTime.UtcNow.AddMinutes(10));
            long made = 0;
            for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(6);)
            {
                if (since.Elapsed < TimeSpan.FromSeconds(2)) made = 0; // each file is read once behind the beginning
                foreach (string file in new[] { shared, Path.Combine(client.Folder, "all-characters", "game-options.ini"), Path.Combine(client.Folder, "all-characters", "multibox.json") }) File.WriteAllText(file, "{}");
                Thread.Sleep(5);
                long before = GC.GetAllocatedBytesForCurrentThread();
                client.Host.Turn();
                made += GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Assert.Equal(0, made);
            return;
        }

        long least = long.MaxValue;
        for (int round = 0; round < 3; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++) client.Host.Turn();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.Equal(0, least);
    });

    /// <summary>Another card, chosen or behind a loss: what Next itself has on the card goes with the old context and comes back on the new one; of a lost one nothing is asked any more.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void BetterGraphicsAndThePagesComeAlongToAnotherCard() => Alone(server =>
    {
        using var client = new Client(_root, server, better: true);
        var picture = (EnbNextScenePicture)client.Enter().MainView1354!.ScenePicture!;
        void Frame()
        {
            picture.Begin();
            Assert.True(picture.IsMade, picture.Failure);
            picture.SceneDrawn();
            picture.End();
            Assert.Null(picture.Failure);
            Assert.True(picture.HasBloom);
            Assert.Same(client.Surface.Gl, picture.Context);
        }

        Frame();
        int deleted = s_deleted;
        Assert.Null(client.Host.Card.Choose("two"));
        Assert.True(s_deleted > deleted);
        Assert.Equal(2, client.Surface.OnCard);
        Assert.False(picture.IsMade);
        Frame();
        client.Surface.Lost = true;
        deleted = s_deleted;
        client.Until(() => !client.Surface.Lost, "another device");
        Assert.False(picture.IsMade || picture.HasBloom);
        Assert.Equal(deleted, s_deleted);
        Frame();
        Assert.Equal([false, true], client.Browser.Left);
        Assert.Equal([false, true], client.Feature.Left);
        client.Host.End(); // and before the card itself goes
        Assert.Equal([false, true, false], client.Feature.Left);
        client.Host.End();
        Assert.False(picture.IsMade);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void APageIsDrawnOverEachPictureAndHasTheEventsFirst() => Alone(server =>
    {
        using var client = new Client(_root, server);
        var login = client.Login();
        Assert.True(client.Browser.Pumped > 0);
        Assert.Equal(0, client.Browser.Drawn);
        client.Browser.Any = true;
        int shown = client.Surface.Presented;
        client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
        for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
        Assert.False(login.Question34!.Open7C);
        Assert.True(client.Browser.Drawn > 0);
        Assert.Equal(client.Surface.Presented - shown, client.Browser.Drawn);
        client.Browser.OnDraw = static () => throw new InvalidOperationException("a page");
        shown = client.Surface.Presented;
        for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
        Assert.True(client.Surface.Presented > shown); // the picture is shown without it
        Assert.Contains("(the pages)", Assert.Single(client.Told));
    });

    /// <summary>A memory that is full behind the client's turn costs that turn.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFullMemoryCostsOneTurn() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        int thrown = 0;
        client.Feature.OnBehind = () => { if (thrown++ == 0) throw new OutOfMemoryException(); };
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Equal(5, thrown);
        var rests = Stopwatch.StartNew();
        for (int i = 0; i < 30; i++) client.Host.Turn();
        Assert.True(rests.Elapsed > TimeSpan.FromSeconds(0.3), rests.Elapsed.ToString()); // 60 turns a second at the login, not as many as there can be
        Assert.Contains("OutOfMemoryException", Assert.Single(client.Told));
        Assert.IsType<EnbLoginTask>(client.Host.Kernel!.Front04);
    });

    /// <summary>The end within a turn, and every step of it that can throw throws: the client, the network and the files get theirs.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheEndFromWithinATurnWhateverThrows(int where) => Alone(server =>
    {
        using var client = new Client(_root, server);
        if (where == 2) client.Login(); // there each turn has its picture
        else client.Enter();
        client.Surface.OnHide = static () => throw new InvalidOperationException("a step");
        client.Feature.OnEnd = static _ => throw new InvalidOperationException("a step");
        client.Surface.Position = (77, 88);
        if (where == 0) client.Feature.OnBehind = client.Host.End;
        else if (where == 1) client.Surface.OnPoll = client.Host.End;
        else client.Surface.OnPresent = client.Host.End;
        bool more = true;
        for (int i = 0; i < 3 && more; i++) more = client.Host.Turn();
        Assert.False(more);
        Assert.Equal((1, 1), (client.Surface.Hidden, client.Feature.Ends));
        Assert.Equal(2, client.Told.Count(static line => line.Contains("a step", StringComparison.Ordinal)));
        // In the middle of a picture the client of retail draws on after its Present: that turn fails, told like any other.
        Assert.True(client.Told.Length == (where == 2 ? 3 : 2), string.Join("\n", client.Told));
        Assert.False(client.Feature.WithoutKernel);
        Assert.DoesNotContain(client.Told, static line => line.Contains("left behind", StringComparison.Ordinal));
        Assert.Null(client.Host.Network.Session);
        Assert.Contains("77", File.ReadAllText(Path.Combine(client.Folder, "startup.json")));
        Assert.Equal(where != 2, File.Exists(Path.Combine(client.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini")));
        NothingIsThere();
    });

    /// <summary>One of Next's own things that takes all the time it is given: the server has heard before that the player has gone, his files are written, and the end is still within its two seconds.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerAndTheFilesComeBeforeWhatIsNexts() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Enter();
        while (server.Seen.TryTake(out _)) { }
        string options = Path.Combine(client.Folder, "output", $"player{EnbClientWorldTests.Avatar}_options.ini");
        var heard = new List<ushort>();
        bool written = false, gone = false;
        client.Feature.OnEnd = limit =>
        {
            while (server.Seen.TryTake(out var one, 500)) heard.Add(one.Opcode);
            (written, gone) = (File.Exists(options), client.Host.Network.Session is null);
            Thread.Sleep(limit);
        };
        var end = Stopwatch.StartNew();
        client.Host.End();
        output.WriteLine($"{end.ElapsedMilliseconds} ms; heard {string.Join(" ", heard.Select(o => o.ToString("X")))}");
        Assert.True(end.Elapsed < TimeSpan.FromSeconds(4), end.Elapsed.ToString());
        Assert.True(written && gone);
        Assert.Equal(1, client.Feature.Ends);
        Assert.NotEmpty(heard);
    });

    /// <summary>What the player changed last is written, also when another client holds the file at that moment; when it cannot be, that is told.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLastChoicesAreWritten(bool letsGo) => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Login();
        string file = Path.Combine(client.Folder, "startup.json");
        client.Host.Turn();
        if (!File.Exists(file)) File.WriteAllText(file, "{}");
        var held = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        try
        {
            client.Surface.Position = (4321, 200);
            client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_MOVED });
            client.Until(() => client.Host.Window.Preferences.X == 4321, "the place");
            client.Host.Turn(); // not written; the next try would be a second later
            var other = new Thread(() =>
            {
                Thread.Sleep(120);
                if (letsGo) held.Dispose();
            });
            other.Start();
            client.Host.End();
            other.Join();
        }
        finally { held.Dispose(); }
        Assert.Equal(letsGo, File.ReadAllText(file).Contains("4321", StringComparison.Ordinal));
        Assert.Equal(!letsGo, client.Told.Contains("SHUTDOWN: the choices of the window are not written."));
        NothingIsThere();
    });

    /// <summary>Between the loading map and space: the three pictures of which nothing is drawn are not shown, so the map stays on the screen until space is there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePicturesThatOnlyLoadAreNotShown() => Alone(server =>
    {
        using var client = new Client(_root, server);
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        for (int i = 0; i < 4; i++) client.Host.Turn();
        session.LoadingView!.BeginWithoutNames();
        int shown = client.Surface.Presented;
        Assert.True(client.Host.Turn());
        Assert.Equal(shown + 1, client.Surface.Presented);      // the map
        session.ResetLoadedMap();
        session.SetMode(0);
        for (int left = 3; left > 0; left--)
        {
            Assert.Equal(left, session.Countdown);
            Assert.True(client.Host.Turn());
        }

        Assert.Equal((0, shown + 1), (session.Countdown, client.Surface.Presented));
        Assert.True(client.Host.Turn());
        Assert.Equal(shown + 2, client.Surface.Presented);      // space
        Assert.False(EnbWW3D.MeshRenderer!.Dx8.HoldsPicture);
    });

    /// <summary>Every turn fails from the first one on, before there was a login: the one behind that is the player's too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALaunchThatNeverBeganDoesNotEndTheClient() => Alone(server =>
    {
        using var client = new Client(_root, server, login: StartupLogin.ForMember("madeup", "Aaa", EnbHostProgram.Servers[0]));
        var launch = client.Host.Launch!;
        bool fails = true;
        client.Surface.OnPoll = () => { if (fails) throw new InvalidOperationException("each time"); };
        client.Until(() =>
        {
            if (client.Host.Kernel!.Front04 is not EnbLoginTask) return false;
            fails = false;
            return true;
        }, "the login");
        Assert.True(!launch.Active && launch.Begun);
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        login.Question34!.Close();
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Equal(EnbLoginTask.ModeLogin, login.Mode24);
        Assert.Same(login, client.Host.Kernel.Front04);
    });

    /// <summary>A fault while somebody is logged in by the arguments leads to the login like any other; that login is the player's, and its answer does not end the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFaultWhileTheArgumentsLogInDoesNotEndTheClient() => Alone(server =>
    {
        server.Answers.TryRemove(0x2002, out _); // the characters do not come
        using var client = new Client(_root, server, login: StartupLogin.ForMember("madeup", "Aaa", EnbHostProgram.Servers[0]));
        var launch = client.Host.Launch!;
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Connected30: true }, "the login by the arguments");
        Assert.True(launch.Active);
        var first = client.Host.Kernel!.Front04;
        bool fails = true;
        client.Surface.OnPoll = () => { if (fails) throw new InvalidOperationException("each time"); };
        client.Until(() =>
        {
            if (ReferenceEquals(client.Host.Kernel!.Front04, first) || client.Host.Kernel.Front04 is not EnbLoginTask) return false;
            fails = false;
            return true;
        }, "the way back");
        Assert.False(launch.Active);
        var login = (EnbLoginTask)client.Host.Kernel.Front04!;
        Assert.Equal(EnbLoginTask.ModeLogin, login.Mode24);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        login.Question34!.Close();
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Same(login, client.Host.Kernel.Front04);
    });

    private static string Asked(Client client) => Asked(client.Host);
    internal static string Asked(EnbHostClient client) => (client.Kernel!.Front04 as EnbLoginTask)?.Question34 is EnbQuestionWindow { Open7C: true } question
        ? string.Join(" ", Enumerable.Range(0, 16).Select(i => question.Line(i)?.RenderObject08 as EnbInterfaceTextElementRenderObj).Where(static t => t is not null).Select(static t => EnbInstalledInterfaceRig.TextOf(t!).Trim('\0', ' '))).Trim() : "";

    /// <summary>The server is down or still starting: the player who logs in reads what it said, is still at the login, and gets in when it is there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, "Server is still starting up")]
    [InlineData(false, "Unable to reach the server.")]
    public void ThePlayerReadsWhyThereIsNoConnection(bool starting, string why) => Alone(server =>
    {
        if (starting) server.Answers[0x1000] = static _ => (0x100B, []);
        else server.ShutGlobal();
        using var client = new Client(_root, server);
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin }, "the login");
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        login.SetMode(EnbLoginTask.ModeLogsIn);
        client.Until(() => Asked(client) is { Length: > 0 } text && !text.StartsWith("Connecting to server", StringComparison.Ordinal), "the reason");
        Assert.StartsWith(why, Asked(client), StringComparison.Ordinal);
        if (starting) server.Answers[0x1000] = static _ => (0x1001, new byte[4]);
        else server.OpenGlobal();
        login.Question34!.Close();
        client.Until(() => client.Host.Kernel.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin }, "the login again");
        client.Enter();
    });

    /// <summary>Without a password the server is not asked: he reads what is missing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAPasswordHeIsAskedForIt() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin }, "the login");
        var login = (EnbLoginTask)client.Host.Kernel!.Front04!;
        fixed (byte* name = "madeup\0"u8, password = "\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        login.SetMode(EnbLoginTask.ModeLogsIn);
        client.Until(() => Asked(client) is { Length: > 0 } text && !text.StartsWith("Connecting to server", StringComparison.Ordinal), "what is missing");
        Assert.StartsWith("Please enter your login name and password.", Asked(client), StringComparison.Ordinal);
        login.Question34!.Close();
    });

    /// <summary>The player closes the client in a sector: the server hears it at once (0x1008, as the proxy says it, 0040EFC3), so his character does not stay behind. A station is a sector too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerHearsThatThePlayerHasGone() => Alone(server =>
    {
        using var client = new Client(_root, server);
        client.Enter();
        var control = client.Host.Network.Session!.Proxy.Control;
        client.Until(() => control.Forwards && control.Id != 0, "the sector");
        int id = control.Id;
        while (server.Seen.TryTake(out var one)) Assert.NotEqual(0x1008, one.Opcode);
        client.Host.End();
        Assert.Equal(id, BitConverter.ToInt32(server.Next(0x1008).Body));
    });

    /// <summary>What a real server sent in the longest stay in one sector of a recording, and when: from one handoff to the next.</summary>
    internal static List<(uint Milliseconds, ushort Outer, byte[] Body)> StayOf(string file)
    {
        const int Whole = 512; // without /POPT: what is longer comes in parts
        List<(uint Milliseconds, ushort Outer, byte[] Body)> now = [], best = [];
        bool on = false;
        EnbRecordedSessions.Play(file, (opcode, body, at) =>
        {
            // Behind the handoff the server says where the player is before it says that he can begin. The login's own packets are not a sector's.
            if (opcode is 0x36 or 0x3A)
            {
                now = [];
                on = false;
                return;
            }

            if (opcode is >= 0x100 or 0x35 or 0x6F or 0x70 or 0x71 or 0x76 or 0x01) return;
            on |= opcode == 0x05;
            byte[] frame = new byte[4 + body.Length];
            BitConverter.TryWriteBytes(frame, (ushort)frame.Length);
            BitConverter.TryWriteBytes(frame.AsSpan(2), (ushort)opcode);
            body.CopyTo(frame.AsSpan(4));
            for (int from = 0; from < frame.Length; from += Whole) now.Add((at, from == 0 ? (ushort)0x2016 : (ushort)0x201A, frame[from..Math.Min(from + Whole, frame.Length)]));
            if (on && now.Count > best.Count) best = now;
        });
        // At its end the jump into the next sector begins, and the map of that would stay for good.
        int end = best.Count * 9 / 10;
        while (end > 0 && best[end].Outer == 0x201A) end--;
        return best.GetRange(0, end);
    }

    // Each sector of a recording with a beginning, in their order; behind the first with the handoff that leads there.
    private static List<(byte[]? Handoff, List<(ushort Outer, byte[] Body)> Frames, bool Station)> SectorsOf(string file)
    {
        const int Whole = 512;
        var all = new List<(byte[]?, List<(ushort, byte[])>, bool)>();
        List<(ushort, byte[])> now = [];
        byte[]? handoff = null;
        bool begins = false, station = false;
        static byte[] FrameOf(int opcode, ReadOnlySpan<byte> body)
        {
            byte[] frame = new byte[4 + body.Length];
            BitConverter.TryWriteBytes(frame, (ushort)frame.Length);
            BitConverter.TryWriteBytes(frame.AsSpan(2), (ushort)opcode);
            body.CopyTo(frame.AsSpan(4));
            return frame;
        }

        void Close()
        {
            if (begins) all.Add((handoff, now, station));
            (now, begins, station) = ([], false, false);
        }

        EnbRecordedSessions.Play(file, (opcode, body, _) =>
        {
            if (opcode == 0x3A)
            {
                Close();
                handoff = FrameOf(0x3A, body);
                return;
            }

            if (opcode is >= 0x100 or 0x36 or 0x35 or 0x6F or 0x70 or 0x71 or 0x76 or 0x01) return;
            begins |= opcode == 0x05;
            station |= opcode == 0x4F;
            byte[] frame = FrameOf(opcode, body);
            for (int from = 0; from < frame.Length; from += Whole) now.Add((from == 0 ? (ushort)0x2016 : (ushort)0x201A, frame[from..Math.Min(from + Whole, frame.Length)]));
        });
        Close();
        return all;
    }

    /// <summary>The way over several sectors, a station among them: between two stays the server hands the player on (0x3A), the client goes to the next sector's server, shows its map and is there. It is one session all the while. In both interfaces.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWayOverSeveralSectors(bool modern)
    {
        string[] files = EnbRecordedSessions.Files();
        if (files.Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }

        var ways = files.OrderBy(static f => new FileInfo(f).Length).Select(SectorsOf).Where(static s => s.Count >= 3).Select(static s => s.Take(4).ToArray()).ToArray();
        output.WriteLine(string.Join(" | ", ways.Select(static w => string.Join(" ", w.Select(static x => (x.Station ? "S" : "") + x.Frames.Count)))));
        // Best one that goes out of a station again: from it into space.
        static bool Undocks((byte[]? Handoff, List<(ushort Outer, byte[] Body)> Frames, bool Station)[] way) => Enumerable.Range(1, way.Length - 1).Any(i => way[i - 1].Station && !way[i].Station);
        static bool Docks((byte[]? Handoff, List<(ushort Outer, byte[] Body)> Frames, bool Station)[] way) => Enumerable.Range(1, way.Length - 1).Any(i => !way[i - 1].Station && way[i].Station);
        var way = ways.OrderByDescending(static w => Undocks(w) && Docks(w)).ThenByDescending(static w => w.Any(static x => x.Station) && w.Any(static x => !x.Station)).ThenByDescending(static w => w.Min(static x => x.Frames.Count)).First();
        Alone(server =>
        {
            // One of the two is written down (--record), the other one goes into the black box: that changes nothing of them.
            string records = Environment.GetEnvironmentVariable("ENB_KEEP_RECORDING") ?? Path.Combine(_root, "recordings");
            var recording = modern ? new NextRecording(records, output.WriteLine) { Slow = TimeSpan.FromMilliseconds(.001) } : null;
            using var box = modern ? null : new NextBlackBox(output.WriteLine);
            using var client = new Client(_root, server, choices: new(ModernUi: modern, BlackBox: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, recording: recording ?? box!.Recording);
            var session = client.Enter();
            Assert.Equal(modern, client.Own.Things?.Modern is not null);
            server.Next(0x02);
            bool inside = false;
            client.Feature.OnBehind = () => inside |= session.IsInAvatarPresentation;
            var moved = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION };
            (moved.motion.x, moved.motion.y) = (321, 234);
            client.Surface.Events.Enqueue(moved);
            foreach (var (handoff, frames, station) in way)
            {
                inside = false;
                var sector = client.Host.Network.Session!.Proxy.Sector;
                if (!ReferenceEquals(handoff, way[0].Handoff))
                {
                    server.Again = null;
                    server.Quiet = false;
                    int at = sector.Cursor;
                    Server.Send(server.Place, server.Client!, (uint)sector.Id, 0x2016, handoff!, at);
                    client.Until(() => session.IsLoading && session.LoadingView is { Byte68: true }, "the map of the way");
                    client.Until(() => client.Host.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector }, "the next sector's server");
                    server.Next(0x02);
                }

                client.Until(() => sector.Forwards, "the proxy part waits for the sector");
                server.Quiet = true;
                int start = Math.Max(0, sector.Cursor);
                server.Again = number =>
                {
                    if (number >= start && number - start < frames.Count) Server.Send(server.Place, server.Client!, (uint)sector.Id, frames[number - start].Outer, frames[number - start].Body, number);
                };
                // A stay in a station ends with the second 0x4F: there he goes out.
                int goes = station ? frames.Select(static (f, i) => (f, i)).Where(static f => f.f.Outer == 0x2016 && BitConverter.ToUInt16(f.f.Body, 2) == 0x4F).Select(static f => f.i).ElementAtOrDefault(1) : 0;
                for (int i = 0; i < frames.Count; i++)
                {
                    if (goes != 0 && i == goes) client.Until(() => inside, "the station");
                    Server.Send(server.Place, server.Client!, (uint)sector.Id, frames[i].Outer, frames[i].Body, start + i);
                    if (i % 16 == 15) client.Until(() => sector.Cursor >= start + i - 16, "the frames");
                }

                int shown = client.Surface.Presented;
                client.Until(() => client.Surface.Presented - shown > 100 && !session.IsLoading && session.LoadingView is not { Byte68: true }, "the world");
                Assert.Equal(station, inside);
                Assert.Same(session, client.Host.Session);
                output.WriteLine($"{(station ? "station" : "space")}: {frames.Count} datagrams");
            }

            if (recording is not null)
            {
                // Which key it was is there only when nothing that is typed into has the keys; of one that goes to a page there is nothing.
                void Key(int place)
                {
                    var key = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_KEY_DOWN };
                    key.key.scancode = (SDL_Scancode)place;
                    client.Surface.Events.Enqueue(key);
                    for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
                }

                Assert.Null(EnbInputGadget.ActiveUI);
                Key(201);
                var local = client.Own.Things!.Modern!.Chat.Local;
                if (!local.IsOpen) local.Toggle();
                local.Desk.Type(local.Search);
                Key(202);
                local.Desk.Type(null);
                client.Browser.Any = true;
                Key(203);
                client.Browser.Any = false;
                client.Dispose();
                Assert.Equal([201u, 0u], NextRecordingTests.Read(recording.Path!).Where(static x => x.Kind == NextRecording.Kind.Event && BitConverter.ToUInt32(x.What) == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN).Select(static x => BitConverter.ToUInt32(x.What, 20)));
                byte[][] tickets = [.. way.Where(static x => x.Handoff is { Length: >= 0x44 }).Select(static x => x.Handoff![0x30..0x44])];
                NextRecordingTests.Holds(recording.Path!, way.Sum(static x => x.Frames.Count) + way.Length - 1, tickets, output);
            }
            if (box is not null)
            {
                client.Dispose();
                byte[][] tickets = [.. way.Where(static x => x.Handoff is { Length: >= 0x44 }).Select(static x => x.Handoff![0x30..0x44])];
                NextBlackBoxTests.Holds(box, [.. way.SelectMany(static x => x.Frames).Where(static f => f.Outer == 0x2016 && BitConverter.ToUInt16(f.Body) == f.Body.Length).Select(static f => f.Body)], tickets, output);
            }

            output.WriteLine("docks " + Docks(way) + ", undocks " + Undocks(way));
            Assert.True(client.Told.Length == 0, string.Join("\n", client.Told));
        });
        NothingIsThere();
    }

    /// <summary>What a real server sent, through sockets, the network of the host, the kernel's turns and the windows of the client, to a picture each turn; then the end. Nothing fails, and nothing is left: what is read once and stays (the effects of a damaged ship, the names' tables, the room of a list) can come in any playing, by the time and by chance; what leaks would leave something each time.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [Trait("Category", "Heavy")]
    public void ARecordedSessionIsPlayedThroughTheLoop(int which)
    {
        string[] files = EnbRecordedSessions.Files();
        if (files.Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }

        var stays = files.OrderByDescending(f => new FileInfo(f).Length).Take(12).Select(StayOf).OrderByDescending(r => r.Count).Skip(which).Take(1).ToArray();
        int worlds = 0;
        foreach (var stay in stays)
        {
            Assert.NotEmpty(stay);
            (uint, int) before = default;
            bool clean = false;
            for (int round = 0; round < 3 || !clean; round++)
            {
                Assert.True(round < 8, "each playing leaves something");
                Alone(server =>
                {
                    before = (Blocks, EnbManagedHandles.Live);
                    // With /EXREORDER the proxy part takes one datagram in 100 ms, and here each frame has one of its own.
                    using (var client = new Client(_root, server, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }))
                    {
                        var session = client.Enter();
                        var sector = client.Host.Network.Session!.Proxy.Sector;
                        // Before that the proxy part drops what comes, and a server that sends it once is not heard.
                        client.Until(() => sector.Forwards, "the proxy part waits for the sector");
                        server.Quiet = true;
                        int start = Math.Max(0, sector.Cursor), shown = client.Surface.Presented, turns = 0;
                        // A busy PC loses datagrams on the way here too; the client asks for them, as of the real server.
                        server.Again = number =>
                        {
                            if (number >= start && number - start < stay.Count) Server.Send(server.Place, server.Client!, (uint)sector.Id, stay[number - start].Outer, stay[number - start].Body, number);
                        };
                        var played = Stopwatch.StartNew();
                        for (int i = 0; i < stay.Count; i++)
                        {
                            Server.Send(server.Place, server.Client!, (uint)sector.Id, stay[i].Outer, stay[i].Body, start + i);
                            if (i % 16 != 15) continue;
                            for (var since = Stopwatch.StartNew(); sector.Cursor < start + i - 16; turns++)
                            {
                                Assert.True(since.Elapsed < TimeSpan.FromSeconds(120), $"{sector.Cursor} of {start + i}, loading {session.IsLoading}, front {client.Host.Kernel!.Front04?.GetType().Name}: " + string.Join(" / ", client.Told));
                                Assert.True(client.Host.Turn());
                            }
                        }

                        for (var since = Stopwatch.StartNew(); client.Surface.Presented - shown < 300 || session.LoadingView is { Byte68: true } || session.Countdown != 0; turns++)
                        {
                            Assert.True(since.Elapsed < TimeSpan.FromSeconds(120), "the world does not come");
                            client.Host.Turn();
                        }

                        var ship = session.GetPlayerObject()!.RenderObject!;
                        float* place = stackalloc float[12];
                        uint speed;
                        Assert.True(client.Host.World.Ship.Read(place, &speed));
                        Assert.Equal((ship.Transform.M14, ship.Transform.M24, ship.Transform.M34), (place[3], place[7], place[11]));
                        Assert.NotEqual((0f, 0f, 0f), (place[3], place[7], place[11]));
                        long least = long.MaxValue;
                        // Now and then an effect of the recording comes again, and that makes something (once in a second or less); the turns between make nothing. On a PC that is busy 30 turns can take that second: then until it has a quieter moment.
                        var tries = Stopwatch.StartNew();
                        for (int k = 0; k < 40 || least != 0 && tries.Elapsed < TimeSpan.FromSeconds(60); k++)
                        {
                            long had = GC.GetAllocatedBytesForCurrentThread();
                            for (int i = 0; i < 30; i++, turns++) client.Host.Turn();
                            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - had);
                        }

                        output.WriteLine($"  quiet: {least} bytes in 30 turns");
                        output.WriteLine($"{stay.Count} frames from {start}, {turns} turns, {client.Surface.Presented - shown} pictures in {played.ElapsedMilliseconds} ms, seen {sector.LastSeen}, cursor {sector.Cursor}, forwards {sector.Forwards}, loading {session.IsLoading}, player {session.GetPlayerObject() is not null}, front {client.Host.Kernel!.Front04?.GetType().Name}; told {client.Told.Length}");
                        foreach (string line in client.Told) output.WriteLine("  " + line[..Math.Min(line.Length, 900)]);
                        Assert.True(client.Told.Length == 0, string.Join("\n", client.Told));
                        Assert.Equal(0, least);
                        worlds++;
                    }

                    NothingIsThere();
                    clean = (Blocks, EnbManagedHandles.Live) == before;
                });
            }
        }

        Assert.True(worlds > 0);
    }
}
