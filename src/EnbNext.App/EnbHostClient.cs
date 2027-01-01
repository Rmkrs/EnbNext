using System.Diagnostics;
using EnbNext.Assets;
using EnbNext.Host.Sdl;
using EnbNext.Net7;
using EnbNext.Net7.Gameplay;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using SDL;
using SkiaSharp;
using EnbNext.Installation;

namespace EnbNext.App;

/// <summary>The window as the ported client's program needs it; <see cref="SdlHostSurface"/> is the real one.</summary>
internal interface IEnbHostSurface
{
    IEnbMessageWindow Messages { get; }
    IEnbDisplayWindow Display { get; }
    IEnbCardWindow Card { get; }
    bool Poll(out SDL_Event e);
    /// <summary>The next event that is there already; Windows is asked for none.</summary>
    bool Take(out SDL_Event e) => Poll(out e);
    /// <summary>Who has a turn again and again, from inside <see cref="Poll"/>, while Windows holds that in a loop of its own: the player holds the title or an edge of the window, or its menu is open.</summary>
    Action? Held { set { } }
    /// <summary>That loop ends, where Windows lets it: moving, sizing and the menu.</summary>
    void LetGo() { }
    /// <summary>It is the window the player is in.</summary>
    bool Front { get; }
    /// <summary>The picture is complete and is shown, with the first one the window too.</summary>
    void Present();
    /// <summary>The window is there from here on, with its place, its size and its state, and the player sees it with the first picture that is for him. <paramref name="quiet"/>: it comes without the front and without the keys.</summary>
    void Open(bool quiet) { }
    /// <summary>The pictures are not for the player yet.</summary>
    bool Waits { get => false; set { } }
    /// <summary>Over the other windows, without the keys: there is something to read.</summary>
    void Above() { }
    void Hide();
    /// <summary>The player wants to close the window: whoever waits for the card stops waiting.</summary>
    bool CloseRequested();
    /// <summary>The window as it is shown, from any thread; null: <see cref="Read"/> takes the picture.</summary>
    Func<SKBitmap>? Capture { get; }
    SKBitmap Read();
}

/// <summary>Something of Next's own that has its turn behind the client's and hears of each session (reports, Discord, the way back to the server). What one throws costs that turn of its own.</summary>
internal interface IEnbHostFeature // one that is an IEnbOwnCommands too hears what the player types
{
    /// <summary>The options of a character were read just now; nobody has asked them yet.</summary>
    void OptionsRead(EnbOptionsManager options, EnbPlayerFolder player) { }
    /// <summary>A session begins, before its first turn.</summary>
    void Session(EnbSClient client) { }
    /// <summary>It ends; its client is still whole, and the graphics are there.</summary>
    void Leaves(EnbSClient client) { }
    /// <summary>The client begins to end: what is the player's goes to the disk now, before the window is hidden and before anything that could stand still.</summary>
    void Keep(TimeSpan limit) { }
    /// <summary>Before the client's turn, behind the messages of the window.</summary>
    void Before(EnbKernel kernel) { }
    /// <summary>Behind it, and before anybody asks whether the client ends.</summary>
    void Behind(EnbKernel kernel) { }
    /// <summary>The client ends; what still has to go out has until then.</summary>
    void End(TimeSpan limit) { }
    /// <summary>An event of the window, before the pages and the game have it. True: it is for neither.</summary>
    bool Takes(in SDL_Event e) => false;
    /// <summary>It has something to draw over the whole picture.</summary>
    bool Draws => false;
    /// <summary>What the client's device had set is kept by the caller.</summary>
    void Draw(EnbGlApi gl, int width, int height) { }
    /// <summary>What it has on the card goes, for another context comes or the client ends; true: the context is lost already.</summary>
    void LeaveCard(bool lost) { }
}

/// <summary>The pages of the browser over the picture.</summary>
internal interface IEnbHostPages
{
    IEnbBrowserLinks? Links { get; }
    /// <summary>One is there.</summary>
    bool Any { get; }
    /// <summary>The pages over the whole picture; what the client's device had set is kept by the caller.</summary>
    void Draw(EnbGlApi gl, int width, int height);
    /// <summary>Another context comes; true: this one is lost already. The next picture has all it needs again.</summary>
    void LeaveCard(bool lost);
    /// <summary>True: the event was for a page.</summary>
    bool Handle(in SDL_Event e);
    void Pump();
    /// <summary>The client has ended: the pages go, and what makes them. False: that has not come to its end in that time, and is left behind.</summary>
    bool End(TimeSpan limit);
}

/// <summary>What the program gives the ported client: places, the server, the player's choices. Nothing here is made before it is used.</summary>
internal sealed record EnbHostSetup
{
    public required EnbRetailFileResolver Files { get; init; }
    public required string ClientExecutable { get; init; }
    /// <summary>The folder with the packages; null (tests): no thumbnails.</summary>
    public string? MixFiles { get; init; }
    /// <summary>EnbInstalledAssetPaths.ClientOutputDirectory: the player's files, shared with retail.</summary>
    public required string PlayerFolder { get; init; }
    /// <summary>Screenshots, beside client.exe.</summary>
    public required string PictureFolder { get; init; }
    /// <summary>tutorial.dat beside client.exe: retail makes it when a character enters the game (006AD3E0). Only read here; Next keeps the same in its startup.json.</summary>
    public required string TutorialFile { get; init; }
    /// <summary>EnbOwnPlaces.OfGame.</summary>
    public string? OwnFolder { get; init; }
    /// <summary>EnbThumbnailFiles.DefaultFolder: what is worked out of the packages of the game; null: worked out at each start.</summary>
    public string? ThumbnailFolder { get; init; }
    /// <summary>The window of the member of a group that the arguments name; null: he has none of his own yet, or there is none.</summary>
    public EnbCharacterDisplayPreferences? Place { get; init; }
    /// <summary>The first client of a group has started this one: the player is in that one.</summary>
    public bool StartedByGroup { get; init; }
    /// <summary>--record: the sessions of this client are written down (<see cref="NextRecording"/>).</summary>
    public NextRecording? Recording { get; init; }
    /// <summary>The last minutes, which <see cref="Recording"/> fills then; null with --record.</summary>
    public NextBlackBox? Box { get; init; }
    /// <summary>EnbTextureOverridePack.ConfiguredDirectory, and the pack the player chose.</summary>
    public string? TexturePacks { get; init; }
    public required Net7ServerOptions Server { get; init; }
    /// <summary>For tests, whose server has the login of before only: a network of their own, with who hears of its faults and who knows the place of the ship. Null: the one of the program, over <see cref="Server"/>.</summary>
    internal Func<Action<Exception>, EnbHostNetwork.ShipPlace, EnbHostNetwork>? Network { get; init; }
    public Net7CDataCatalog? Data { get; init; }
    public ReadOnlyMemory<byte> GalaxyMap { get; init; }
    public required EnbStartupPreferencesFile Preferences { get; init; }
    public required Action<string> Log { get; init; }
    /// <summary>--logs: retail's reports are told too.</summary>
    public bool Logs { get; init; }
    /// <summary>The sound of the client, started when it is asked for (<see cref="EnbHostSound"/>).</summary>
    public required Func<EnbHostSound?> StartSound { get; init; }
    /// <summary>The film of the start by its name, or null; null for all of it: the player does not want one, or somebody is logged in by an argument.</summary>
    public Func<string, IEnbHostFilm?>? Films { get; init; }
    /// <summary>A login by the launch arguments, with the saved password of its account; the array is cleared behind its use.</summary>
    public EnbHostLaunch? Launch { get; init; }
    public Func<char[]>? LaunchPassword { get; init; }
    /// <summary>The update of the game's files; null: there is none.</summary>
    public EnbHostUpdate? Update { get; init; }
    /// <summary>The group this client has started, or belongs to.</summary>
    public EnbHostGroupLaunch? Group { get; init; }
    public Action? AccountPage { get; init; }
    public Func<Action<bool>, Action, IEnbHostPages>? MakePages { get; init; }
    public IEnbClipboard? Clipboard { get; init; }
    /// <summary>Ctrl+Shift+F12; false: nothing opened.</summary>
    public Func<bool> Developer { get; init; } = static () => false;
    /// <summary>What Next has of its own on the login screen.</summary>
    public Func<EnbHostNetwork, EnbHostWindow, EnbHostLogin>? Login { get; init; }
    /// <summary>The next own things, made with the client.</summary>
    public Func<EnbHostClient, IEnbHostFeature[]>? Features { get; init; }
    /// <summary>CrashFile.DefaultFolder; null: an end without a word is not told.</summary>
    public string? CrashFolder { get; init; }
}

/// <summary>The ported client in its window, from the start to the end: the kernel's turn asks here for the messages (<see cref="IEnbKernelSystem"/>), and what the host does besides has its place before and behind the turn. A turn that throws is told and the next one comes;
/// when it is always so, the login does (<see cref="EnbHostFaults"/>). An event, a step of the host or one of Next's own things that throws costs itself. <para>There is one way out, <see cref="End"/>: every step of it is tried by itself, and whatever waits gets what is left
/// of the two seconds it may take in all; a driver that does not answer is cut off by the program round it (<see cref="EnbHostProgram"/>).</para></summary>
internal sealed unsafe class EnbHostClient : IEnbClientHost, IEnbKernelSystem, IEnbOwnCommands, IEnbHostPlayer, IEnbRecordedHost
{
    /// <summary>From the player's word until the window is gone and the program has ended: the files first, then the goodbye to the server.</summary>
    internal static readonly TimeSpan MostEnd = TimeSpan.FromSeconds(2);
    // Nobody waits longer than this, so that there is time for what is no waiting: the card, the window, the process.
    private static readonly TimeSpan s_mostWait = TimeSpan.FromSeconds(1.7);
    // For writing, while the window still stands there: a disk that is slower has the rest of the two seconds.
    internal TimeSpan ForTheDisk { get; set; } = TimeSpan.FromSeconds(0.25);
    // Between two turns, about every 8 MB.
    private const long YoungBytes = 8 << 20;

    private readonly IEnbHostSurface _surface;
    private readonly EnbHostSetup _setup;
    private readonly EnbHostMessages _messages;
    private readonly EnbHostWindow _window;
    private readonly EnbHostKeys _keys;
    private readonly EnbHostCard _card;
    private readonly EnbHostPace _pace;
    private Type? _frontType;
    private string? _frontName;
    private readonly EnbHostFaults _faults;
    private readonly EnbHostFilms? _films;
    private readonly EnbHostScreenshots _pictures;
    private readonly EnbHostTextures _textures;
    private readonly EnbHostFiles _files;
    private readonly IEnbHostPages? _pages;
    private readonly EnbClientStart _client;
    private readonly EnbHostWayBack _wayBack;
    private readonly EnbHostReconnect _reconnect;
    private readonly IEnbOwnCommands[] _commands;
    private readonly IEnbHostFeature[] _features;
    private readonly EnbHostLogin? _login;
    private bool _hadLogin;
    private EnbHostLaunch? _launch;
    private readonly (string Name, Action Do)[] _before, _behind;
    private readonly HashSet<(string, Type)> _told = [];
    private readonly Action _turn, _after;
    private readonly Action<EnbGlApi> _drawPages, _drawOver;
    private readonly Func<bool> _closing;
    private EnbHostSound? _sound;
    private EnbHostSilentEnd? _silent;
    private EnbNextScenePicture? _scene;
    private EnbOpenGlDX8Device? _device;
    private readonly Action<EnbGlApi> _brighten;
    private readonly Action _brightens, _putsBack;
    private EnbOpenGlFrameQueue.Scope _frame;
    private EnbSClient? _session;
    private EnbStartupPreferences _kept;
    private long _nextKeep, _youngAt;
    private bool _frameEntered, _ended, _waits;
    private long _waitsUntil;

    public EnbHostClient(IEnbHostSurface surface, EnbHostSetup setup)
    {
        (_surface, _setup) = (surface, setup);
        _kept = Fulfilled(setup.Preferences);
        _launch = setup.Launch;
        if (setup.Group is { } group) group.LogIn = LogIn;
        _window = new EnbHostWindow(surface.Display, _kept, static () => Environment.TickCount64);
        _window.Taken = setup.Preferences.Took;
        _messages = new EnbHostMessages(surface.Messages, EnbNext.RetailMath.EnbSystemTimer.TimeGetTime, surface.Front);
        _keys = new EnbHostKeys(IsBound, _window.ToggleFullScreen, setup.Developer);
        if (setup.Films is { } films) _films = new EnbHostFilms(films, setup.Log);
        _textures = new EnbHostTextures(setup.TexturePacks);
        _pages = setup.MakePages?.Invoke(_messages.ShowOverPage, _messages.LetGo);
        _card = new EnbHostCard(surface.Card, _kept.GraphicsAdapter, () => _films is { Playing: true }, action => Contain("the graphics card", action), setup.Log, GiveUp, static () => Environment.TickCount64,
            Owners());
        _pace = new EnbHostPace(() => _client!.Kernel?.Front04 is EnbGameTask, () => surface.Front, () => _window.Preferences.ForegroundFpsLimit, () => _window.Preferences.BackgroundFpsLimit, Stopwatch.GetTimestamp, SdlGameWindow.SleepUntil);
        _faults = new EnbHostFaults(setup.Log, BackToLogin, _card.Explains);
        _pictures = new EnbHostScreenshots(setup.PictureFolder, surface.Capture, surface.Read, fault => setup.Log("A picture of the screen could not be made: " + fault), () => _device?.Brightness);
        _files = new EnbHostFiles(setup.Files, setup.PlayerFolder, setup.OwnFolder, failed: (name, fault) => setup.Log($"The file {name} of the player: {fault.Message}"), textures: _textures);
        EnbHostNetwork.ShipPlace ship = (matrix, speed) => World!.Ship.Read(matrix, speed);
        Network = setup.Network?.Invoke(_faults.NetworkFailed, ship) ?? new EnbHostNetwork(setup.Server) { Failed = _faults.NetworkFailed, Data = setup.Data, GalaxyMap = setup.GalaxyMap, Ship = ship };
        _login = setup.Login?.Invoke(Network, _window);
        World = new EnbClientWorld(Network)
        {
            NextLogin = _login,
            HasDoneTutorial = () => _window.Preferences.IntroductoryTutorialCompleted || EnbTutorialManager.FileExists(setup.TutorialFile),
            KeepTutorial = done => _window.Change(p => p with { IntroductoryTutorialCompleted = done }),
            AccountPage = setup.AccountPage,
            LoginMade = LoginMade,
            SessionMade = SessionMade,
            SessionEnds = SessionEnds,
            Failed = (what, fault) => Tell(what, fault),
        };
        _client = new EnbClientStart(this);
        _reconnect = new EnbHostReconnect(Network, setup.Log);
        // A login that ended because the server is gone is followed by another one; only that of the arguments ends the client.
        _wayBack = new EnbHostWayBack(name => World.MakeLogin(EnbLoginTask.ModeLogin, name), _reconnect, byArguments: () => _launch is { Ended: true, EndsClient: true });
        _features = [.. _login is null ? [] : new IEnbHostFeature[] { _login }, .. setup.Update is null ? [] : new IEnbHostFeature[] { setup.Update }, .. setup.Recording is null ? [] : new IEnbHostFeature[] { setup.Recording }, .. setup.Features?.Invoke(this) ?? []];
        _commands = [_reconnect, .. _features.OfType<IEnbOwnCommands>()];
        if (setup.Recording is { } recording) recording.Host = this;
        _closing = IsClosing;
        _turn = DoTurn;
        _after = () => Do(_behind!);
        _drawOver = DrawOver;
        _brighten = gl => Brightness.Draw(gl, _surface.Display.PixelWidth, _surface.Display.PixelHeight, _device!.Brightness!);
        Action<EnbGlApi> putBack = gl => Brightness.PutBack(gl);
        _putsBack = () => EnbRetailHost.DrawPlain(_surface.Card.Gl, putBack);
        _brightens = () => EnbRetailHost.DrawPlain(_surface.Card.Gl, _brighten);
        _drawPages = gl => _pages!.Draw(gl, _surface.Display.PixelWidth, _surface.Display.PixelHeight);
        _before = [("the window", StepWindow), ("its size", TakeSize), ("the pages", PumpPages), ("the sound", TellSound), ("the way back", () => _wayBack.Before(Kernel!)), .. _features.Select(f => (f.GetType().Name, (Action)(() => f.Before(Kernel!)))), ("the login by the arguments", LogInLater)];
        _behind = [("what the player changes", SeeChanges), ("the end of the game", HideAtItsEnd), ("the launch", StepLaunch), ("a new start", StartAnew), ("/reconnect", () => _reconnect.Turn(Kernel!)), ("the way back", () => _wayBack.Behind(Kernel!)), .. _features.Select(f => (f.GetType().Name, (Action)(() => f.Behind(Kernel!)))), ("the ship", TellShip), ("the picture's name", TellPicture), ("the choices", Keep), ("the player's files", TellFiles)];
    }

    // Who has something of its own on the card and has to be told of another context (all that keeps a GL object or an EnbGlApi):
    //  - the device with every texture, buffer and program behind it, and so the texture packs, the thumbnails, the pictures of Next's windows (EnbOwnSurface) and of the Modern UI: EnbRetailHost.Renew, which EnbHostCard calls itself;
    //  - the queue of the frames: it belongs to the context, and the window ends it with that (SdlGameWindow);
    //  - the film (its decoder), the better graphics and the pages of the browser: here.
    //
    private EnbHostCardOwner[] Owners()
    {
        List<EnbHostCardOwner> all = [new(lost => _scene?.LeaveCard(lost), () => _scene?.OnCard(_surface.Card.Gl)), new(LeaveCard, static () => { })];
        if (_films is { } films) all.Add(films.OnCard);
        if (_pages is { } pages) all.Add(new(pages.LeaveCard, static () => { }));
        return [.. all];
    }

    private static readonly Predicate<IEnbHostFeature> s_draws = static feature => feature.Draws;

    internal EnbOpenGlBrightness Brightness { get; } = new();

    private void DrawOver(EnbGlApi gl)
    {
        foreach (var feature in _features) if (feature.Draws) feature.Draw(gl, _surface.Display.PixelWidth, _surface.Display.PixelHeight);
    }

    private void LeaveCard(bool lost)
    {
        Contain("the brightness", () => Brightness.Deinitialize(lost ? null : _surface.Card.Gl));
        foreach (var feature in _features) Contain(feature.GetType().Name, () => feature.LeaveCard(lost));
    }

    public EnbHostNetwork Network { get; }
    public EnbClientWorld World { get; }
    bool IEnbClientHost.TutorialCompleted => World.TutorialCompleted;
    public EnbHostWindow Window => _window;
    /// <summary>It is the window the player is in.</summary>
    public bool Front => _surface.Front;
    /// <summary>The server of this session, the name of the account and that of the character; the account's is told to nobody.</summary>
    public string Server => Network.Host;
    /// <summary>What stands behind the login screen.</summary>
    internal EnbHostLogin? Login => _login;
    public string AccountName { get; private set; } = "";
    public string CharacterName { get; private set; } = "";
    public ulong Account { get; private set; }
    public ulong Character { get; private set; }
    public string CharacterClass { get; private set; } = "";
    public int CharacterLevel { get; private set; }
    public int PerSecond => _pace.PerSecond;
    internal EnbHostSilentEnd? Silent => _silent;
    /// <summary>The login by the arguments.</summary>
    public EnbHostLaunch? Launch => _launch;
    /// <summary>"/reconnect" is on its way: a login in it is none of the player's.</summary>
    internal bool IsReconnecting => _reconnect.Active;
    public (Guid Group, Guid Member)? Launched => _setup.Group?.Launched;
    public bool LeadsLaunch => _setup.Group?.Launch is not null;
    public EnbHostCard Card => _card;
    internal EnbHostScreenshots Pictures => _pictures;
    public EnbHostTextures Textures => _textures;
    /// <summary>What a turn was made of, for the reports about lag.</summary>
    public EnbTurnMarks Marks { get; } = new();
    public EnbKernel? Kernel => _client.Kernel;
    /// <summary>The client of the session, while there is one.</summary>
    public EnbSClient? Session => (Kernel?.Front04 as EnbGameTask)?.Client78;

    // ---- the start

    /// <summary>All of RunClient up to its first turn. When it throws, <see cref="End"/> is still to be called, as always.</summary>
    public void Start()
    {
        uint thread = EnbHostSilentEnd.ThisThread;
        _silent = EnbHostSilentEnd.Begin(_setup.CrashFolder, () => EnbHostSilentEnd.IsHeldByTheTitle(thread) || _films is { Playing: true });
        _faults.Listen(_setup.Logs);
        EnbObjectFaults.Failed = (what, fault) => _setup.Log(what + " " + fault);
        EnbOwnInterface.Failed = (window, fault) => _setup.Log($"The window {window.GetType().Name} was closed: {fault}");
        _files.Give();
        Contain("the texture pack", () => _textures.Select(_kept.TexturePack ?? (_kept.TextureOverrides ? null : "")));
        EnbClipboard.Host = _setup.Clipboard;
        EnbSClient.Screenshots = _pictures;
        EnbClientStart.OptionsRead = options =>
        {
            _files.Player.BeganWith(options.FileName, writing => options.Save(_files, writing));
            foreach (var feature in _features) Contain(feature.GetType().Name, () => feature.OptionsRead(options, _files.Player));
            // How loud the film of the next start is.
            _window.Change(p => p with { SoundSettingsOwner = (uint)EnbHostLaunch.NumberOf((ulong)options.Player78) });
        };
        if (_setup.Place is { } place) _window.OpenAs(place);
        else _window.Open();
        _surface.Waits = _waits = _setup.StartedByGroup;
        _waitsUntil = Environment.TickCount64 + (long)MostWait.TotalMilliseconds;
        _surface.Open(_waits);
        Network.Begin();
        _client.Start();
        Kernel!.Marks = Marks;
        _files.Player.WindowIsThere();
        _surface.Held = TurnWhileHeld;
    }

    IEnbFileFactory IEnbClientHost.Files => _files;
    IEnbInputHost IEnbClientHost.Input => _messages;
    IEnbKernelSystem IEnbClientHost.System => this;
    IEnbFilmPlayer? IEnbClientHost.Films => _films;
    IEnbBrowserLinks? IEnbClientHost.Browser => _pages?.Links;

    void IEnbClientHost.StartGraphics()
    {
        var display = _surface.Display;
        var first = FirstStart = new EnbHostFirstStart(_surface, HearEarly, static () => Environment.TickCount64);
        EnbThumbnailManager.Made = () => first.Step(_surface.Card.Gl);
        try
        {
            if (_setup.MixFiles is not null) first.Begin(_surface.Card.Gl, _setup.ThumbnailFolder);
            if (!EnbRetailHost.Start(_surface.Card.Gl, _files, _setup.ClientExecutable, _setup.MixFiles, display.PixelWidth, display.PixelHeight, _setup.ThumbnailFolder)) throw new InvalidOperationException(EnbRetailHost.Diagnostic);
        }
        finally
        {
            EnbThumbnailManager.Made = null;
            first.End(_surface.Card.Gl);
        }

        EnbNextRenderSettings.Read(EnbRegistryClass.LocalMachine);
        _surface.Card.Gl.UseProgram(EnbRetailHost.Program);
        _card.Watch();
        var device = (EnbOpenGlDX8Device)EnbRetailHost.Current!.Dx8.Device;
        device.Shown = Shown;
        _device = device;
        _scene = new EnbNextScenePicture(_surface.Card.Gl, device) { Options = _kept.EnhancedGraphics ?? EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default, Told = Say };
    }

    // What was chosen before EnbNext was there is so from the first picture, and stands in the file before anything else reads it.
    private static EnbStartupPreferences Fulfilled(EnbStartupPreferencesFile file)
    {
        var kept = file.Read();
        if (kept.QuickSetup is not { Wish: not null } setup) return kept;
        var (done, quality, graphics) = EnbNextQuickSetup.Fulfil(setup, kept.QualityOfLife ?? new(), kept.EnhancedGraphics ?? EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default);
        var now = kept with { QuickSetup = done, QualityOfLife = done.IsModern ? quality : kept.QualityOfLife, EnhancedGraphics = done.IsModern ? graphics : kept.EnhancedGraphics };
        file.Write(now); // one that is held gets it with the next thing that changes, or at the next start
        return now;
    }

    internal EnbHostFirstStart? FirstStart { get; private set; }

    // Before there is an input: where the window is and whether it is in front. Keys and the mouse have nobody yet.
    private void HearEarly(SDL_Event e)
    {
        var type = (SDL_EventType)e.type;
        _window.Handle(type);
        if (type is SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED or SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST or SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED) _messages.Handle(in e);
    }

    void IEnbClientHost.EndGraphics()
    {
        LeaveCard(false);
        Contain("better graphics", () => _scene?.Release());
        _scene = null;
        EnbRetailHost.Stop();
    }

    // Without a sound card the client plays on in silence; a sound that cannot be started costs itself.
    void IEnbClientHost.StartSound() => Contain("the sound", () => _sound = _setup.StartSound());
    void IEnbClientHost.EndSound()
    {
        EndNetwork();
        _sound?.Dispose();
    }

    EnbKernelTask IEnbClientHost.MakeLogin() => World.MakeLogin(EnbHostLaunch.FirstMode(_setup.Launch is not null && MayLogIn ? _setup.Launch : null));

    // A login by the arguments waits for the update of the game's files as any other does, and is seen to: the login window is there meanwhile.
    private bool MayLogIn => _setup.Update?.MayLogIn() ?? true;

    private void LogInLater()
    {
        if (_setup is not { Update: not null, Launch: { Begun: false } launch } || Kernel?.Front04 is not EnbLoginTask { Mode24: EnbLoginTask.ModeLogin } login || !MayLogIn) return;
        BeginLaunch(login);
        if (launch.Active) login.SetMode(EnbLoginTask.ModeLogsIn);
    }

    /// <summary>The update has brought other files than this program has read: it ends, and the one round it starts it anew.</summary>
    public bool StartsAnew { get; private set; }

    private void StartAnew()
    {
        if (StartsAnew || _setup.Update is not { StartsAnew: true }) return;
        StartsAnew = true;
        _login?.KeepTyped();
        _messages.Close();
    }
    void IEnbClientHost.Failed(string step, Exception fault) => _setup.Log($"SHUTDOWN: {step}: {fault}");

    private void LoginMade(EnbLoginTask login)
    {
        // When it was made with the login window, for an update was still looked for, LogInLater begins it; also when that has ended since.
        if (login.Mode24 == EnbLoginTask.ModeLogsIn) BeginLaunch(login);
        bool again = _hadLogin;
        _hadLogin = true;
        if (_login is { } own) Contain("Next's own at the login", () => own.Begin(login, again));
    }

    private void BeginLaunch(EnbLoginTask login)
    {
        if (_setup.Launch is not { } launch || launch.Begun || !MayLogIn) return;
        login.KeepsLogin = Launched is not null;
        char[] password = _setup.LaunchPassword?.Invoke() ?? [];
        try { launch.Begin(login, password); }
        finally { Array.Clear(password); }
    }

    /// <summary>By itself, from the login screen, as the first of a group; the password is cleared.</summary>
    private void LogIn(EnbHostLaunch launch, char[] password)
    {
        try
        {
            if (Kernel?.Front04 is not EnbLoginTask { Mode24: EnbLoginTask.ModeLogin } login) return;
            _launch = launch;
            login.KeepsLogin = true;
            launch.Begin(login, password);
            if (launch.Active) login.SetMode(EnbLoginTask.ModeLogsIn);
        }
        finally { Array.Clear(password); }
    }

    private void SessionMade(EnbSClient client)
    {
        _session = client;
        // It is the login that makes it.
        if (Kernel?.Front04 is EnbLoginTask login) (AccountName, CharacterName, Account, Character) = (EnbHostLaunch.TextOf(login.UserName1084), EnbHostLaunch.NameOf(login, login.Slot1080), EnbHostLaunch.NumberOf(login.InfoOf(login.Slot1080)->Field20), EnbHostLaunch.NumberOf(login.InfoOf(login.Slot1080)->Field18));
        if (Kernel?.Front04 is EnbLoginTask made)
        {
            var looks = made.LooksOf(made.Slot1080);
            (CharacterClass, CharacterLevel) = (EnbNext.Client.Models.CharacterClass.ClassName((uint)looks.ReadInt32(0x10), (uint)looks.ReadInt32(0x14)), made.LevelOf(made.Slot1080));
        }

        client.ListenerFailed = (listener, fault) => Tell(listener.GetType().Name, fault);
        client.OwnCommands = this;
        client.OwnPictureChanged = () => Marks.Changed(EnbOwnChange.Picture);
        if (client.MainView1354 is { } view) view.ScenePicture = _scene;
        foreach (var feature in _features) Contain(feature.GetType().Name, () => feature.Session(client));
        // A character has a size of the window of his own (NextDisplayFile): the first picture of the game comes in this turn, and shall fill it.
        Contain("its size", TakeSize);
    }

    private void SessionEnds(EnbSClient client)
    {
        foreach (var feature in _features) Contain(feature.GetType().Name, () => feature.Leaves(client));
    }

    /// <summary>What the player typed: the first of Next's own that knows it has it. One that throws has had it too; the server never sees a command of Next's.</summary>
    bool IEnbOwnCommands.Run(ReadOnlySpan<byte> line)
    {
        foreach (var commands in _commands)
        {
            try
            {
                if (commands.Run(line)) return true;
            }
            catch (Exception fault) when (fault is not OutOfMemoryException)
            {
                Tell(commands.GetType().Name, fault);
                return true;
            }
        }

        return false;
    }

    // ---- a turn

    /// <summary>One turn. False: the client ends.</summary>
    public bool Turn()
    {
        EnbTurnParts.To(EnbTurnParts.Part.Messages);
        Marks.Begin();
        _silent?.Turn(FrontName(), EnbNext.Engine.Packets.EnbPacketFactory.LastOpcode);
        _faults.Run(_turn);
        _faults.Run(_after); // a memory that is full costs the rest of this turn
        CollectYoung();
        EnbTurnParts.To(EnbTurnParts.Part.Rest);
        _pace.Rest();
        _setup.Recording?.Picture();
        if (!_held && _heldFault is { } fault)
        {
            _heldFault = null;
            fault.Throw(); // what would have ended the client in a turn of its own
        }

        return Kernel is { IsAlive: true }; // a window that is gone ends it too (message 2)
    }

    // The question for the messages is on its way, and nothing else: only there Windows can begin a loop of its own while nothing of a turn is half done.
    private bool _asks, _held;
    private System.Runtime.ExceptionServices.ExceptionDispatchInfo? _heldFault;
    private long _waitsSince;

    // From inside the question for the messages, as long as Windows does not come back from it (a click on the title). A whole turn, but it takes the events that are there and asks Windows for none; so it never comes in here a second time.
    private void TurnWhileHeld()
    {
        if (_held || !_asks || _ended) return;
        if (_heldFault is not null || Kernel is not { IsAlive: true })
        {
            _surface.LetGo(); // again and again: in its first half second Windows does not hear it
            return;
        }

        _held = true;
        Marks.Changed(EnbOwnChange.Window);
        // Nothing may go through the loop of Windows.
        try { Turn(); }
        catch (Exception fault) { _heldFault = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault); }
        finally { _held = false; }
        Marks.Begin(); // the turn that waits is as old as the hold
    }

    private bool Ask(out SDL_Event e)
    {
        if (_held) return _surface.Take(out e);
        _asks = true;
        try { return _surface.Poll(out e); }
        finally { _asks = false; }
    }

    // Who waits for the card asks whether the window is to be closed. That is a question for the messages too, and one in which the turn is half done; so it is asked only when the card takes long, and never while Windows holds the window.
    private bool IsClosing() => !_held && Environment.TickCount64 - _waitsSince >= 250 && _surface.CloseRequested();

    // It puts the window where it was chosen to be: not while the player moves it.
    private void StepWindow()
    {
        if (!_held) _window.Step();
    }

    // The runtime forgets the name of a type with a collection and makes it anew when it is asked again: in the middle of play. So it is asked once for each kind.
    private string? FrontName()
    {
        var type = Kernel?.Front04?.GetType();
        if (type != _frontType) (_frontType, _frontName) = (type, type?.Name);
        return _frontName;
    }

    /// <summary>Until the player leaves.</summary>
    public void Run()
    {
        while (Turn()) { }
    }

    private void DoTurn()
    {
        var kernel = Kernel!;
        // Here the turn waits for room on the card, as retail's Present does at the end of the one before; and here a lost card comes back.
        var gl = _surface.Card.Gl;
        EnbTurnParts.To(EnbTurnParts.Part.Card);
        _waitsSince = Environment.TickCount64;
        if (_card.Ready()) EnbOpenGlFrameQueue.WaitForRoom(gl, _closing);
        EnbTurnParts.To(EnbTurnParts.Part.Messages);
        kernel.ProcessMessages();
        if (!kernel.IsAlive) return; // he leaves: a turn now would sleep for half a second, for there are no pictures any more
        EnbTurnParts.To(EnbTurnParts.Part.Host);
        Do(_before);
        Marks.Host();
        gl = _surface.Card.Gl; // it can be another one by now: a card that came back while the window was held
        _waitsSince = Environment.TickCount64;
        _frameEntered = !_card.IsLost && EnbOpenGlFrameQueue.TryEnter(gl, out _frame, closing: _closing);
        try { kernel.Tick(); }
        finally { EndFrame(); }
    }

    private void EndFrame()
    {
        if (!_frameEntered) return;
        _frameEntered = false;
        _frame.Dispose();
    }

    /// <summary>So long a client of a group stays unseen when neither the game nor a word to the player comes: then he shall see what is there.</summary>
    internal TimeSpan MostWait { get; set; } = TimeSpan.FromSeconds(60);

    // One that the first client of a group has started: he sees it with the loading screen, or with the reason why it cannot get there. What is drawn before that is for nobody.
    private void Appear()
    {
        bool plays = Kernel?.Front04 is EnbGameTask, says = Kernel?.Front04 is EnbLoginTask { Question34.Open7C: true };
        if (!plays && !says && Environment.TickCount64 < _waitsUntil) return;
        _surface.Waits = _waits = false;
        if (!plays) _surface.Above();
    }

    // The client's Present: whatever it has drawn is complete.
    private void Shown()
    {
        if (_card.IsLost)
        {
            EndFrame();
            return; // the client notices the loss with its first picture behind it; nobody sees that one
        }

        try
        {
            if (_pages is { Any: true }) Contain("the pages", () => EnbRetailHost.DrawPlain(_surface.Card.Gl, _drawPages));
            if (Array.Exists(_features, s_draws)) Contain("what lies over the picture", () => EnbRetailHost.DrawPlain(_surface.Card.Gl, _drawOver));
            _pictures.FrameDrawn();
            if (_device?.Brightness is not null) Contain("the brightness", _brightens); // over all of it, a film too, as the screen's ramp in retail
            EndFrame();
            if (_waits) Appear();
            EnbTurnParts.To(EnbTurnParts.Part.Present);
            _surface.Present();
            if (_device is { Brightness: not null, IsWindowCleared: false }) Contain("the brightness", _putsBack);
            EnbTurnParts.To(EnbTurnParts.Part.Host);
        }
        catch (Exception fault) when (_card.Explains(fault)) { }        // the client hears it from Present, as in retail
    }

    private void Do((string Name, Action Do)[] steps)
    {
        foreach (var (name, step) in steps)
        {
            if (_ended) return; // one of them was the end
            try { step(); }
            catch (Exception fault) when (fault is not OutOfMemoryException) { Tell(name, fault); }
        }
    }

    private void Contain(string name, Action step)
    {
        try { step(); }
        catch (Exception fault) when (fault is not OutOfMemoryException) { Tell(name, fault); }
    }

    // Once for each place and kind: some come with every turn.
    private void Tell(string name, Exception fault)
    {
        lock (_told)
            if (!_told.Add((name, fault.GetType()))) return;
        try { _setup.Log($"CONTAINED FAULT ({name}): {fault}"); }
        catch (Exception) { } // the log must never become the next fault
    }

    bool IEnbKernelSystem.DealWithMessages()
    {
        while (Ask(out var e))
        {
            try { Handle(in e); }
            catch (Exception fault) when (fault is not OutOfMemoryException) { Tell("a message of the window", fault); }
        }

        if (!_messages.CloseAsked) return _messages.QuitPosted;
        _messages.CloseAsked = false;
        // On the login's screens the player is asked; without a card nobody would see the question.
        if (Kernel?.Front04 is EnbLoginTask { Mode24: >= EnbLoginTask.ModeLogin and <= EnbLoginTask.ModeShip, View10: { } view } && !_card.IsLost) view.AskToQuit();
        else _messages.Close();
        return _messages.QuitPosted;
    }

    private void Handle(in SDL_Event e)
    {
        _setup.Recording?.Heard(in e);
        _window.Handle((SDL_EventType)e.type);
        if (EnbHostWindow.IsChange((SDL_EventType)e.type)) Marks.Changed(EnbOwnChange.Window);
        foreach (var feature in _features)
            if (feature.Takes(in e)) return;
        if (_pages is { } pages && pages.Handle(in e)) return;
        if (!_keys.Handle(in e)) _messages.Handle(in e);
    }

    /// <summary>The better graphics as they are chosen on trial.</summary>
    internal void ShowGraphics(EnbNext.Rendering.EnbEnhancedGraphicsOptions options)
    {
        if (_scene is not null) _scene.Options = options;
    }

    private EnbStartupPreferences? _seen;
    private bool _sawFocus, _sawPage;

    // What the player changes himself takes its time, and that is no lag. Here all of it but the window, which tells by its events (Handle) and while it is held (TurnWhileHeld); and the graphics options of the game, which tell when they are taken (SessionMade).
    private void SeeChanges()
    {
        if (_window.InFocusMode != _sawFocus)
        {
            _sawFocus = !_sawFocus;
            Marks.Changed(EnbOwnChange.Window);
        }

        if (!_sawPage && _pages is { Any: true })
        {
            _sawPage = true;
            Marks.Changed(EnbOwnChange.Browser);
        }

        var (before, now) = (_seen, _window.Preferences);
        if (ReferenceEquals(before, now)) return;
        _seen = now;
        if (before is null) return;
        if (before.QualityOfLife?.ModernUi != now.QualityOfLife?.ModernUi) Marks.Changed(EnbOwnChange.Interface);
        else if (PictureOf(before) != PictureOf(now)) Marks.Changed(EnbOwnChange.Picture);

        static (EnbNext.Rendering.EnbEnhancedGraphicsOptions?, string?, bool, string?, double?) PictureOf(EnbStartupPreferences of) => (of.EnhancedGraphics, of.TexturePack, of.TextureOverrides, of.GraphicsAdapter, of.UiScale);
    }

    private void TakeSize()
    {
        var display = _surface.Display;
        if (display.State != EnbWindowState.Minimized) EnbRetailHost.Resize(display.PixelWidth, display.PixelHeight);
    }

    /// <summary>A page of the browser is there, and may have the keys.</summary>
    public bool HasPage => _pages?.Any == true;
    private void PumpPages() => _pages?.Pump();
    private void TellSound() => _sound?.Front(_surface.Front, _window.Preferences.QualityOfLife?.MuteBackgroundAudio == true);
    private void TellShip() => World.Ship.Write(Session);

    // Next's own, behind retail's "*SNAP* Done!": which file it is. On the login's screens there is no chat.
    private void TellPicture()
    {
        if (_pictures.TakeSaved() is not { } name || Session is not { HasParts: true } client) return;
        client.AddChatMessage(0x17, System.Text.Encoding.Latin1.GetBytes("Saved as " + name), false);
    }

    private void StepLaunch()
    {
        if (_launch is { Active: true } launch && Kernel?.Front04 is EnbLoginTask login) launch.Step(login);
    }

    // F11 with what is held down with it.
    private bool IsBound(SDL_Keymod held) => IsBound(0x7A, held);

    public bool IsBound(byte key, SDL_Keymod held)
    {
        if (Session is not { } client || EnbControlKeysManager.Find(client) is not { } keys) return false;
        ushort flags = (ushort)(((held & SDL_Keymod.SDL_KMOD_SHIFT) != 0 ? 0x100 : 0) | ((held & SDL_Keymod.SDL_KMOD_CTRL) != 0 ? 0x200 : 0) | ((held & SDL_Keymod.SDL_KMOD_ALT) != 0 ? 0x400 : 0));
        return keys.Has(new EnbKeyChord { Key = key, Flags = flags });
    }

    // A file of his that could not be read: he hears it where he can read it.
    private void TellFiles()
    {
        if (Session is not { HasParts: true, IsLoading: false }) return;
        while (EnbNext.Installation.EnbWholeFile.TakeWord(out string? word)) Say(word!);
    }

    // What the chat can tell, when there is one.
    internal void Say(string text)
    {
        _setup.Log(text);
        if (Session is { HasParts: true } client) client.AddChatMessage(0x13, System.Text.Encoding.Latin1.GetBytes(text), false);
    }

    // The place and the choices of the window, when they have changed; a file that is held is tried again a second later.
    private void Keep()
    {
        if (_window.OnTrial || _window.ForFile == _kept || Environment.TickCount64 < _nextKeep) return;
        var now = _window.ForFile;
        if (_setup.Preferences.Write(now)) _kept = now;
        else _nextKeep = Environment.TickCount64 + 1000;
        if (_scene is not null) _scene.Options = now.EnhancedGraphics ?? EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default;
    }

    private void CollectYoung()
    {
        long made = GC.GetTotalAllocatedBytes();
        if (made - _youngAt < YoungBytes) return;
        GC.Collect(0, GCCollectionMode.Forced, blocking: false, compacting: false);
        _youngAt = GC.GetTotalAllocatedBytes();
    }

    // Every turn fails: all there is goes, and the login comes with the name.
    private void BackToLogin()
    {
        if (Kernel is not { } kernel) return;
        _session = null;
        _launch?.Leave(); // else its end would be the client's
        Contain("the tasks", kernel.LeaveAll);
        var login = World.MakeLogin(EnbLoginTask.ModeLogin);
        kernel.Add(login);
        login.Question34?.Ask("OK\0"u8, "The game hit an error and returned to the login screen.\0"u8, 0x140);
    }

    // No card for a minute.
    private void GiveUp(string why)
    {
        _setup.Log("The graphics card did not come back: " + why);
        Reason = why;
        _messages.Close();
    }

    /// <summary>Why the client ended by itself, for the player; null: he left.</summary>
    public string? Reason { get; private set; }

    // ---- the end

    /// <summary>The one end of the client, also behind a start that failed; a second call does nothing. First what is the player's goes to the disk, then the window, so that nobody looks at a picture that stands still. Nothing waits before that: whatever stands still
    /// later, a driver or a server, and is cut off, has nothing of his.</summary>
    public void End()
    {
        if (_ended) return;
        _ended = true;
        Contain("the loop of the window", () => _surface.Held = null);
        _endsOn = Environment.CurrentManagedThreadId;
        var since = Stopwatch.StartNew();
        TimeSpan Left() => since.Elapsed < s_mostWait ? s_mostWait - since.Elapsed : TimeSpan.Zero;
        // First of all: they are written in the order they come, and one of the player's files that somebody holds keeps those behind it.
        foreach (var feature in _features) Last(feature.GetType().Name, () => feature.Keep(ForTheDisk));
        Last("the player's options", () =>
        {
            if (Session?.Options is { } options) World.SaveOptions(options);
        });
        HideWindow();
        Last("Next's windows", EnbOwnInterface.CloseAll);
        Last("the frame", EndFrame);
        Last("the client", _client.End);
        EndNetwork();
        Last("the player's files", () => { if (!_files.Player.Finish(Left())) _setup.Log("SHUTDOWN: a file of the player is not written."); });
        Last("the choices of the window", () =>
        {
            while (!KeepLast())
            {
                if (Left() == TimeSpan.Zero)
                {
                    _setup.Log("SHUTDOWN: the choices of the window are not written.");
                    return;
                }

                Thread.Sleep(20);
            }
        });
        Last("the network's end", () => { if (_networkEnds?.Join(Left()) != true) _setup.Log("SHUTDOWN: the network is left behind."); });
        Last("the pages", () => { if (_pages?.End(Left()) == false) _setup.Log("SHUTDOWN: the pages of the browser are left behind."); });
        // What is Next's own has what is left of the time; the player's files and the server's goodbye do not wait for it.
        foreach (var feature in _features) Last(feature.GetType().Name, () => feature.End(Left()));
        Last("the pictures of the screen", () => { if (!_pictures.Finish(Left())) _setup.Log("SHUTDOWN: a picture of the screen is left behind."); });
        Last("the log", _faults.TellNumbers);
        Last("the log", EnbHostFaults.ListenNoMore);
        EnbObjectFaults.Failed = null;
        EnbOwnInterface.Failed = null;
        EnbClientStart.OptionsRead = null;
        EnbSClient.Screenshots = null;
        EnbClipboard.Host = null;
        _session = null;
        Last("the mark of the process", () => _silent?.Dispose()); // behind everything: an end that breaks off is found by the next start
        _step = "what is behind the client";
        if (_setup.Logs) Last("the log", () => _setup.Log(FormattableString.Invariant($"The end took {since.ElapsedMilliseconds} ms.")));
        if (since.Elapsed > MostEnd) Last("the log", () => _setup.Log(FormattableString.Invariant($"SHUTDOWN: it took {since.ElapsedMilliseconds} ms.")));
    }

    // The session is over and he leaves the game: from here on no picture comes any more, and what is left to do can take its time behind a window that has gone.
    private void HideAtItsEnd()
    {
        if (Kernel?.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.End }) HideWindow();
    }

    private bool _hidden;

    private void HideWindow()
    {
        if (_hidden) return;
        _hidden = true;
        Last("the window", () =>
        {
            _window.Cancel();
            _window.Capture();
            KeepLast();
        });
        Last("the picture", _surface.Hide);
    }

    private volatile string _step = "the beginning";

    /// <summary>From another thread: the process ends now, for this end takes too long. It is no crash for the next start to tell of. Which step has not come to its end.</summary>
    public string CutOff()
    {
        string step = _step;
        _silent?.Dispose();
        return step;
    }

    // Behind the last thing the client sends (the tasks have ended), so that the server hears at once that the player has gone; the sound, which can take a second, ends beside it. The network itself knows no limit.
    private void EndNetwork()
    {
        if (_networkEnds is not null) return;
        Last("the network's end", () =>
        {
            var thread = new Thread(() => Last("the network", Network.Dispose)) { IsBackground = true, Name = "the end of the network" };
            thread.Start();
            _networkEnds = thread;
        });
    }

    private Thread? _networkEnds;
    private int _endsOn;

    // Another client can hold the file for a moment: it is tried again behind everything that is to go.
    private bool KeepLast()
    {
        var now = _window.ForFile;
        if (now == _kept) return true;
        if (!_setup.Preferences.Write(now)) return false;
        _kept = now;
        return true;
    }

    private void Last(string step, Action action)
    {
        if (Environment.CurrentManagedThreadId == _endsOn) _step = step;
        try { action(); }
        catch (Exception fault)
        {
            try { _setup.Log($"SHUTDOWN: {step}: {fault}"); }
            catch (Exception) { }
        }
    }
}
