using System.Diagnostics;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Installation;
using EnbNext.Net7;
using EnbNext.Net7.Gameplay;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using SDL;

namespace EnbNext.App;

/// <summary>The window of the program round the client's: what is asked and told before the client is there and behind it.</summary>
internal interface IEnbProgramWindow : IDisposable
{
    IEnbHostSurface Surface { get; }
    /// <summary>The graphics card and its driver.</summary>
    string Card { get; }
    void SetIcon(string path);
    /// <summary>The player reads it before anything goes on.</summary>
    void Message(string title, string text);
    /// <summary>The player chooses a folder; null: he does not.</summary>
    string? AskFolder();
}

/// <summary>What the program takes from the PC it runs on. The tests have places of their own for all of it.</summary>
internal sealed class EnbHostPlaces
{
    /// <summary>With --logs the client runs in a second process (<see cref="EnbHostDump"/>): a number is the end of that one.</summary>
    public Func<string?, string[], Action<string>, int?> Dump { get; init; } = static (folder, args, log) => EnbHostDump.Run(folder, args, log);
    /// <summary>From here on an exception nobody catches leaves its word: to the log, and the file in the folder of the crashes.</summary>
    public Action<Action<string>, Action, string?> CatchFaults { get; init; } = static (log, flush, folder) =>
    {
        CrashFile.Install(folder);
        UnhandledFaults.Install(log, flush);
    };
    /// <summary>Null: the log of the session, which is on the disk only with --logs.</summary>
    public Action<string>? Log { get; init; }
    /// <summary>The code of the client is prepared beside its start, and not in the middle of play.</summary>
    public Action Prepare { get; init; } = EnbCodePrewarm.Start;
    public string Preferences { get => _preferences(); init => _preferences = () => value; }
    private readonly Func<string> _preferences = static () => EnbStartupPreferencesFile.DefaultPath;
    public string? CrashFolder { get => _crashes(); init => _crashes = () => value; }
    private readonly Func<string?> _crashes = static () => CrashFile.DefaultFolder;
    /// <summary>The thumbnails of the game's textures, which are worked out once.</summary>
    public string? ThumbnailFolder { get => _thumbnails(); init => _thumbnails = () => value; }
    private readonly Func<string?> _thumbnails = static () => EnbThumbnailFiles.DefaultFolder;
    /// <summary>The player's texture packs; null: there are none.</summary>
    public string? TexturePacks { get => _packs(); init => _packs = () => value; }
    private readonly Func<string?> _packs = static () => EnbTextureOverridePack.ConfiguredDirectory;
    /// <summary>Where the chat is written when the player wants that: his documents.</summary>
    public string ChatLogs { get => _chat(); init => _chat = () => value; }
    private readonly Func<string> _chat = static () => EnbNext.Installation.EnbOwnPlaces.InDocuments("Chat logs");
    /// <summary>Where a session is written down with --record; not in his documents, which can lie in a cloud.</summary>
    public string Recordings { get => _recordings(); init => _recordings = () => value; }
    private readonly Func<string> _recordings = static () => EnbNext.Installation.EnbOwnPlaces.Of("recordings");
    /// <summary>The player's own music.</summary>
    public string Music { get => _music(); init => _music = () => value; }
    private readonly Func<string> _music = static () => EnbMusicPlayer.DefaultFolder;
    /// <summary>A folder is shown to the player.</summary>
    public Action<string> ShowFolder { get; init; } = static folder => Process.Start(OperatingSystem.IsWindows() ? new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true } : new ProcessStartInfo("xdg-open") { ArgumentList = { folder } })?.Dispose();
    public Func<EnbStartupPreferences, IEnbProgramWindow> Open { get; init; } = static kept => new EnbProgramWindow(kept);
    public Func<EnbInstalledAssetPaths?> Installation { get; init; } = static () => EnbInstalledAssetLocator.TryLocate();
    /// <summary>The folder of the Net-7 launcher, with its data.</summary>
    public Func<string?> Launcher { get; init; } = static () => EnbInstallDiscovery.FindLauncher();
    /// <summary>What is kept of the two folders.</summary>
    public Action<Func<EnbInstallSettings, EnbInstallSettings>> KeepFolders { get; init; } = static change => change(EnbInstallSettings.Load()).Save();
    public Func<EnbInstalledAssetPaths, string> PlayerFolder { get; init; } = static paths => paths.ClientOutputDirectory;
    public Func<EnbInstalledAssetPaths, string> PictureFolder { get; init; } = static paths => Path.Combine(Path.GetDirectoryName(paths.ClientExecutablePath)!, "Screenshots");
    public Func<EnbInstalledAssetPaths, string?> OwnFolder { get; init; } = static paths => EnbOwnPlaces.OfGame(paths.RootDirectory);
    /// <summary>One of <see cref="EnbHostProgram.Servers"/>.</summary>
    public Func<string, Net7ServerOptions> Server { get; init; } = static name => new Net7ServerOptions { Host = name };
    /// <summary>A secret the player has saved, by its key; null: there is none.</summary>
    public Func<string, string?> Secret { get; init; } = static key => new AccountSecretStore().ReadAsync(key).GetAwaiter().GetResult();
    /// <summary>It is kept there; null: it is forgotten.</summary>
    public Action<string, string?> KeepSecret { get; init; } = static (key, value) => (value is null ? new AccountSecretStore().DeleteAsync(key) : new AccountSecretStore().WriteAsync(key, value)).GetAwaiter().GetResult();
    /// <summary>The accounts the player has saved, without their passwords.</summary>
    public string Accounts { get => _accounts(); init => _accounts = () => value; }
    private readonly Func<string> _accounts = static () => SavedAccountStore.DefaultPath;
    /// <summary>The groups the player has saved.</summary>
    public string Groups { get => _groups(); init => _groups = () => value; }
    private readonly Func<string> _groups = static () => SavedGroupStore.DefaultPath;
    /// <summary>One more client beside this one, for another member of a group.</summary>
    public Func<string[], Process?> StartClient { get; init; } = static args =>
    {
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new IOException("Client executable path unavailable.")) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add(typeof(EnbHostPlaces).Assembly.Location);
        foreach (string argument in args) info.ArgumentList.Add(argument);
        return Process.Start(info) ?? throw new IOException("The client process could not be started.");
    };
    /// <summary>The site of Net-7, where the player's accounts stand.</summary>
    public Func<Net7SiteAccounts> Site { get; init; } = static () => new Net7SiteAccounts();
    /// <summary>How a server is.</summary>
    public Func<string, CancellationToken, Task<Net7ServerStatus>> Ask { get; init; } = Net7ServerStatusClient.CheckAsync;
    /// <summary>A page in the browser of the player.</summary>
    public Action<Uri> Browse { get; init; } = static page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    /// <summary>The way of the reports to the developer, their address, and where one waits that could not be sent.</summary>
    public Func<HttpClient> Reports { get; init; } = static () => new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    public string ReportAddress { get; init; } = EnbLagReport.UploadAddress;
    public string ReportsWaiting { get; init; } = EnbHostReports.WaitingFolder;
    public Func<DiscordPresenceClient> Discord { get; init; } = static () => new DiscordPresenceClient();
    /// <summary>What makes the pages in the game; null: there are none.</summary>
    public Func<IEnbHostSurface, IEnbPageSource?> Pages { get; init; } = static surface => surface is SdlHostSurface own ? new EnbCefPages(own.Window) : null;
    public Func<EnbHostSound?> StartSound { get; init; } = static () => EnbHostSound.Start(AppContext.BaseDirectory, Environment.GetEnvironmentVariable);
    /// <summary>The font of Next's own windows.</summary>
    public Func<IEnbModernTextRenderer> Font { get; init; } = static () => new SdlModernTextRenderer();
    /// <summary>A word to the player when there is no window any more.</summary>
    public Action<string, string> Tell { get; init; } = static (title, text) =>
    {
        unsafe { EnbHostProgram.Say(title, text, (a, b) => SDL3.SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, a, b, null), Console.Error); }
    };
    /// <summary>The update of the game's files, for the game, the launcher and Next's own folder; null: none. Whoever makes places has none, so that no test asks a real server: the one of the program is in <see cref="EnbHostProgram.Run"/>.</summary>
    public Func<EnbInstalledAssetPaths, string, string?, Action<string>, EnbGameUpdate?> Update { get; init; } = static (_, _, _, _) => null;
    /// <summary>The program once more, with the same arguments.</summary>
    public Action<string[]> StartAgain { get; init; } = static args => Process.Start(EnbHostDump.Again(Environment.ProcessPath, Environment.GetCommandLineArgs()[0], args))?.Dispose();
    /// <summary>For tests: another server, pages of the browser of their own, something that listens.</summary>
    public Func<EnbHostSetup, EnbHostSetup>? Change { get; init; }
    /// <summary>For tests: the client before its start.</summary>
    public Action<EnbHostClient>? Made { get; init; }
    /// <summary>The end of the process, whatever stands still in it: the end took longer than it may.</summary>
    public Action<int> Quit { get; init; } = EnbHostProgram.Quit;
    /// <summary>A variable of the environment.</summary>
    public Func<string, string?> Variable { get; init; } = Environment.GetEnvironmentVariable;
}

/// <summary>The program of the ported client round its loop: from the arguments to the exit code. Program.Main calls it, and nobody else (EnbHostLoopTests.TheProgramStartsThePortedClient): it asks the real server how it is, and logs in there. <para>Quitting
/// takes two seconds from the player's word until the window is gone and the process has ended: <see cref="EnbHostClient.End"/> gives each of its steps what is left of them, and what cannot be given a limit, a driver of the graphics or of the sound that does
/// not answer, is cut off here.</para></summary>
internal static class EnbHostProgram
{
    /// <summary>The servers there are, as on the earlier client's login screen.</summary>
    internal static readonly string[] Servers = [Net7ServerOptions.DefaultHost, "ptr.net-7.org", "dev.net-7.org"];

    /// <summary>What a tool sets for a replay without a window.</summary>
    internal const string OldReplay = "ENB_DIAG_OFFSCREEN_REPLAY";

    private static readonly Uri s_accounts = new("https://www.net-7.org/");

    /// <param name="all">All arguments as they came.</param>
    /// <returns>The exit code: 0, or 1 when it could not start or go on.</returns>
    public static int Run(string[] all, EnbHostPlaces? places = null)
    {
        places ??= new EnbHostPlaces { Update = EnbHostUpdate.Real };
        string[] args = DiagnosticFiles.Take(all);
        using var session = new SessionDiagnosticLog(DiagnosticFiles.Directory);
        var log = places.Log ?? (line => session.Append(FormattableString.Invariant($"[{DateTime.UtcNow:HH:mm:ss.fff}] {line}{Environment.NewLine}")));
        // A replay that nobody sees and that asks nobody: there is none here, so there is no client either.
        if (!string.IsNullOrEmpty(places.Variable(OldReplay)))
        {
            log(OldReplay + " is set: this program has no replay without a window, and does not start.");
            return 1;
        }

        if (places.Dump(DiagnosticFiles.Directory, all, log) is { } code) return code;
        EnbHostConsole.Into(DiagnosticFiles.Directory);
        // Whole collections run beside the game; one that stops it comes only when the memory is short.
        var off = EnbHostProxySwitches.Take(ref args, log);
        bool asks = EnbHostUpdate.Take(ref args, log);
        var recording = NextRecording.Take(ref args) ? new NextRecording(places.Recordings, log) : null;
        using var box = recording is null ? new NextBlackBox(log) : null;
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        places.CatchFaults(log, session.Flush, places.CrashFolder);
        EnbThreadFaults.Report = (what, fault) => log($"CONTAINED FAULT ({what}): {fault}");
        places.Prepare();
        IEnbProgramWindow? window = null;
        EnbHostClient? client = null;
        EnbGameUpdate? update = null;
        Exception? fatal = null;
        try
        {
            var preferences = new EnbStartupPreferencesFile(places.Preferences, log);
            window = places.Open(preferences.Read());
            CrashFile.Card = window.Card;
            log("SDL presentation: " + window.Card);
            window.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Icon", "EnbNext.png"));
            if (FindFolders(window, places) is { } folders)
            {
                // Before anything of the game is read, and beside it.
                update = places.Update(folders.Game, folders.Launcher, places.OwnFolder(folders.Game), log);
                if (update is not null) update.AsksTheServer = asks;
                update?.Start();
                client = Make(window.Surface, folders.Game, folders.Launcher, StartupLogin.Parse(args), preferences, log, places, update, off, asks, recording ?? box!.Recording, box);
                places.Made?.Invoke(client);
                client.Start();
                client.Run();
            }
        }
        catch (EnbHostStartGivenUpException) { log("The window was closed during the first start."); }
        catch (Exception fault)
        {
            fatal = fault;
        }

        int result = fatal is null ? 0 : 1;
        End(client, window, session, log, result, places, client is null ? update : null);
        EnbThreadFaults.Report = null;
        if (fatal is not null) Tell("EnbNext could not continue", fatal, places, log);
        else if (client?.Reason is { } reason) places.Tell("EnbNext", reason);
        else if (client is { StartsAnew: true })
        {
            try { places.StartAgain(all); }
            catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
            {
                log("The new start: " + fault.GetType().Name);
                places.Tell("EnbNext", "The game has been updated. Please start EnbNext again.");
            }
        }

        return result;
    }

    // Everything counts into the one limit, the window and its device too.
    private static void End(EnbHostClient? client, IEnbProgramWindow? window, SessionDiagnosticLog session, Action<string> log, int result, EnbHostPlaces places, EnbGameUpdate? update)
    {
        var over = new ManualResetEventSlim();
        var guard = new Thread(() =>
        {
            if (over.Wait(EnbHostClient.MostEnd)) return;
            // It is no crash, and the next start shall not take it for one.
            try { log("SHUTDOWN: cut off after two seconds, at " + (client?.CutOff() ?? "the window")); }
            catch (Exception) { }
            places.Quit(result);
        }) { IsBackground = true, Name = "the end within two seconds" };
        guard.Start();
        try
        {
            client?.End();
            // The client has ended its own; this one never got as far.
            update?.End(TimeSpan.FromSeconds(1));
            update?.Dispose();
            window?.Dispose();
        }
        catch (Exception fault) { log("SHUTDOWN: the window: " + fault); }
        try { session.Flush(); }
        catch (Exception) { }
        over.Set();
    }

    /// <summary>At once, without a word to anything in the process: an ordered end could wait for the very thing that stands still.</summary>
    internal static void Quit(int code)
    {
        if (OperatingSystem.IsWindows()) TerminateProcess(-1, (uint)code);
        else ExitNow(code);
    }

    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern int TerminateProcess(nint process, uint code);
    [DllImport("libc", EntryPoint = "_exit", ExactSpelling = true)] private static extern void ExitNow(int code);

    /// <summary>In a box, and where none can be shown as a line for who started it from a terminal.</summary>
    internal static void Say(string title, string text, Func<string, string, bool> shows, TextWriter errors)
    {
        if (!shows(title, text)) errors.WriteLine(title + ": " + string.Join(" ", text.Split('\n', StringSplitOptions.RemoveEmptyEntries)));
    }

    private static void Tell(string title, Exception fault, EnbHostPlaces places, Action<string> log)
    {
        log(title + ": " + fault);
        string? path = CrashFile.Write("a fatal error", fault, places.CrashFolder);
        try { places.Tell(title, fault.Message + (path is null ? "" : "\n\nDetails: " + path)); }
        catch (Exception) { }
    }

    // ---- the folders

    /// <summary>The game and the launcher, asked for when they are not found; null: the player does not choose one, and the program ends. The launcher's is asked for at once and not at the login only: without its data nobody gets into the game.</summary>
    private static (EnbInstalledAssetPaths Game, string Launcher)? FindFolders(IEnbProgramWindow window, EnbHostPlaces places)
    {
        var game = places.Installation();
        if (game is not null)
        {
            string root = game.RootDirectory;
            places.KeepFolders(kept => kept with { EarthAndBeyondFolder = root, Net7Folder = places.Launcher() ?? kept.Net7Folder });
        }

        while (game is null)
        {
            window.Message("EnbNext — game installation", "Please select your Earth & Beyond installation folder to load the login screen.");
            if (window.AskFolder() is not { } folder) return null;
            game = EnbInstalledAssetLocator.TryResolveRoot(folder);
            if (game is { } found) places.KeepFolders(kept => kept with { EarthAndBeyondFolder = found.RootDirectory });
            else window.Message("EnbNext — game installation", "That folder does not contain the installed game. Choose the Earth & Beyond folder containing release and Data.");
        }

        while (true)
        {
            if (places.Launcher() is { } launcher) return (game, launcher);
            window.Message("EnbNext — Net-7 launcher", "Please select your Net-7 folder containing bin/cdata.dat and database/GalaxyMap.dat.");
            if (window.AskFolder() is not { } folder) return null;
            if (!EnbInstallDiscovery.IsLauncherFolder(folder)) continue;
            places.KeepFolders(kept => kept with { Net7Folder = Path.GetFullPath(folder) });
            return (game, Path.GetFullPath(folder));
        }
    }

    // ---- the client

    /// <summary>The client with all the program has for it. The tests of the whole client make theirs here too, so that nothing is plugged in there only.</summary>
    internal static EnbHostClient Make(IEnbHostSurface surface, EnbInstalledAssetPaths game, string launcher, StartupLogin? login, EnbStartupPreferencesFile preferences, Action<string> log, EnbHostPlaces places, EnbGameUpdate? update = null, Net7FeatureFlags off = Net7FeatureFlags.None, bool asksForUpdates = true, NextRecording? recording = null, NextBlackBox? box = null)
    {
        EnbHostLogin? own = null;
        (Net7CDataCatalog Data, byte[] GalaxyMap) ReadLaunchers() => (Net7CDataCatalog.Load(Path.Combine(launcher, "bin", "cdata.dat")), File.ReadAllBytes(EnbPathCase.Resolve(Path.Combine(launcher, "database", "GalaxyMap.dat"))));
        var updates = update is null ? null : new EnbHostUpdate(update, done => own!.ReadAgain(ReadLaunchers, done), static () => unchecked((uint)Environment.TickCount64));
        var launchers = ReadLaunchers();
        Net7ServerOptions Way(string name) => EnbHostProxySwitches.Without(places.Server(name), off);
        var kept = preferences.Read();
        var said = new EnbHostTranscript(log);
        log = said.Say;
        var group = new EnbHostGroupLaunch(new() { Groups = places.Groups, Accounts = places.Accounts, Secret = places.Secret, Start = args => places.StartClient([.. args, .. EnbHostProxySwitches.Arguments(off), .. asksForUpdates ? Array.Empty<string>() : [EnbHostUpdate.Without]]), Logs = DiagnosticFiles.Enabled, Log = log, MayLogIn = () => updates?.MayLogIn() ?? true });
        bool whole = false, startedByGroup = login is { Error: null, Pipe.Length: > 0 };
        if (login is { Error: null, Group.Length: > 0 }) login = group.Take(login, out whole);
        login = login is null ? null : Known(login);
        string server = login is { Error: null } ? login.Server : Servers.Contains(kept.Server) ? kept.Server : Servers[0];
        var files = new EnbRetailFileResolver(Path.GetDirectoryName(game.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(game.MixFilesDirectory));
        EnbHostClient? host = null;
        EnbHostPages? pages = null;
        var source = places.Pages(surface);
        var setup = new EnbHostSetup
        {
            Files = files,
            ClientExecutable = game.ClientExecutablePath,
            TutorialFile = EnbNext.Installation.EnbPathCase.Resolve(Path.Combine(Path.GetDirectoryName(game.ClientExecutablePath)!, "tutorial.dat")),
            MixFiles = game.MixFilesDirectory,
            PlayerFolder = places.PlayerFolder(game),
            PictureFolder = places.PictureFolder(game),
            OwnFolder = places.OwnFolder(game),
            ThumbnailFolder = places.ThumbnailFolder,
            TexturePacks = places.TexturePacks,
            Server = Way(server),
            Data = launchers.Data,
            GalaxyMap = launchers.GalaxyMap,
            Update = updates,
            Preferences = preferences,
            Log = log,
            Logs = DiagnosticFiles.Enabled,
            StartSound = places.StartSound,
            Place = group.Launched is { } launched && File.Exists(SavedGroupStore.DisplayPath(places.Preferences, launched.Group, launched.Member)) ? new EnbOwnFile<EnbCharacterDisplayPreferences>(SavedGroupStore.DisplayPath(places.Preferences, launched.Group, launched.Member), static () => new(), log).Read() : null,
            StartedByGroup = startedByGroup,
            Recording = recording,
            Box = box,
            Films = login is null && kept.PlayStartupIntro ? name => MakeFilm(name, game, files, kept, surface, log) : null,
            Launch = login is null ? null : new EnbHostLaunch(login, why =>
            {
                log("LOGIN BY THE ARGUMENTS: " + why);
                group.Failed(why);
            }, endsClient: !whole),
            Group = group,
            LaunchPassword = () => PasswordOf(login, server, places, log),
            AccountPage = () => places.Browse(s_accounts),
            MakePages = source is null ? null : (pointer, letGo) => pages = new EnbHostPages(source, game.ClientExecutablePath, places.Browse, pointer, letGo, log),
            Clipboard = new SdlClipboard(),
            CrashFolder = places.CrashFolder,
            Login = (network, window) => own = new EnbHostLogin(network, Servers, server, new EnbHostLogin.Places
            {
                Accounts = places.Accounts, Selection = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(places.Preferences))!, "login-selection.json"), Secret = places.Secret, KeepSecret = places.KeepSecret, Ask = places.Ask, Server = Way,
                KeepServer = name => window.Change(p => p with { Server = name }), Log = log, Site = places.Site, ByArguments = login is not null, Update = () => updates, Groups = places.Groups, Launch = group.Start, Runs = () => group.Runs, Pressed = group.Forget,
                ByHand = () =>
                {
                    if (host?.IsReconnecting != true) group.Leave();
                },
            }),
            Features = client =>
            {
                var own = new EnbHostOwnThings(client, new NextDisplay(client.Window, surface.Display, PartsOf(client), () => client.CharacterName), Path.GetDirectoryName(Path.GetFullPath(places.Preferences))!, places.ChatLogs, places.Music, places.ShowFolder, log, client.Window.SetTitle, places.Font, source is null ? null : (page, profile, query) => pages!.Create(page, profile, query)) { Launcher = group };
                return [group, own, new EnbHostTold(client, own, surface, new() { Http = places.Reports(), Recordings = Patient(places.Reports()), Address = places.ReportAddress, Waiting = places.ReportsWaiting, Discord = places.Discord, Said = said, Box = box, Saved = places.Recordings, ShowFolder = places.ShowFolder })];
            },
        };
        return host = new EnbHostClient(surface, places.Change?.Invoke(setup) ?? setup);
    }

    // A recording has half an hour, which it counts itself (NextRecordingUpload).
    private static HttpClient Patient(HttpClient http)
    {
        http.Timeout = Timeout.InfiniteTimeSpan;
        return http;
    }

    private static NextDisplayParts PartsOf(EnbHostClient host) => new(host.Card.Choices, host.Card.AtRestart, host.Card.Choose, host.Textures.Names, () => host.Textures.Selected, host.Textures.Select, host.ShowGraphics, host.Say);

    private static StartupLogin Known(StartupLogin login) => login switch
    {
        { Error: not null } => login,
        _ when !Servers.Contains(login.Server) => StartupLogin.Refused("Unknown login server."),
        _ => login,
    };

    // As it was saved by "Remember login". The store gives a text, which cannot be cleared; the copy can, and is.
    private static char[] PasswordOf(StartupLogin? login, string server, EnbHostPlaces places, Action<string> log)
    {
        if (login is not { Error: null }) return [];
        try { return places.Secret(AccountSecretStore.GameKey(server, login.Username))?.ToCharArray() ?? []; }
        catch (Exception fault) when (fault is IOException or OperationCanceledException)
        {
            log("The saved password could not be read: " + fault.GetType().Name);
            return [];
        }
    }

    // ---- the films of the start

    /// <summary>RunClient's film (005273B0) by its name there, which counts from the folder of client.exe; null: it is not installed.</summary>
    private static EnbHostVideo? MakeFilm(string name, EnbInstalledAssetPaths game, EnbRetailFileResolver files, EnbStartupPreferences kept, IEnbHostSurface surface, Action<string> log)
    {
        string release = Path.GetDirectoryName(game.ClientExecutablePath)!, film = EnbPathCase.Resolve(Path.GetFullPath(Path.Combine(release, name)));
        if (!File.Exists(film)) return null;
        var stop = new CancellationTokenSource();
        static uint Now() => unchecked((uint)Environment.TickCount64);
        bool unheard = Environment.GetEnvironmentVariable("ENB_AUDIO_MUTE_OUTPUT") == "1";      // as EnbHostSound
        bool Quiet() => unheard || (kept.QualityOfLife?.MuteBackgroundAudio == true && !surface.Front);
        var video = new EnbRetailVideoRuntime([new(film, Volume(kept.SoundSettingsOwner))],
            entry => OperatingSystem.IsWindows() ? new RetailBinkDecoder(Path.Combine(release, "binkw32.dll"), entry, true, stop.Token, log, new NextFilmVolume(NextFilmVolume.OfThisProgram(), Quiet, static () => Environment.TickCount64)) : new FfmpegVideoDecoder(entry, true, stop.Token, log, Quiet),
            file => files.TryRead("subtitle.txt", out byte[] text, out _, out _) ? EnbRetailVideoSubtitles.Parse(text, file) : [], Now);
        var renderer = new EnbVideoRenderer(static () => OperatingSystem.IsWindows() ? new RetailVideoFont() : new PortableVideoFont());
        return new EnbHostVideo(video, renderer, () => surface.Card.Gl, () => (surface.Display.PixelWidth, surface.Display.PixelHeight), stop.Cancel, Now, log);
    }

    /// <summary>The music of the character who played last, for a film comes before anybody has chosen one; of 0x8000.</summary>
    internal static unsafe int Volume(uint? owner)
    {
        var options = owner is { } player and not 0 ? EnbOptionsManager.Load((long)EnbHostLaunch.NumberOf(player), default, EnbGameFiles.Factory) : EnbOptionsManager.WithoutChoice(default);
        try
        {
            var music = options.FindFloat("Sound_Music"u8);
            return (int)Math.Round(0x8000 * Math.Clamp((music == null ? 100f : music->Value) / 100d, 0, 1));
        }
        finally { options.Destroy(); }
    }
}

/// <summary>SDL's window for the program, on the card the player chose.</summary>
internal sealed class EnbProgramWindow : IEnbProgramWindow
{
    private readonly SdlGameWindow _window;
    private readonly SdlHostSurface _surface;

    public EnbProgramWindow(EnbStartupPreferences kept)
    {
        _window = Create(kept.DisplayWidth, kept.DisplayHeight, kept.GraphicsAdapter, out _);
        try { _surface = new SdlHostSurface(_window); }
        catch
        {
            _window.Dispose();
            throw;
        }
    }

    /// <summary>On the saved card; on the one the system picks when that is missing or cannot start.</summary>
    internal static SdlGameWindow Create(int width, int height, string? saved, out string? active)
    {
        active = null;
        if (OperatingSystem.IsLinux())
        {
            active = LinuxGraphicsAdapters.Apply(saved);
            return new SdlGameWindow("EnbNext", width, height, true);
        }

        if (OperatingSystem.IsWindows() && WindowsGraphicsAdapters.Find(saved) is { } card)
        {
            try
            {
                var chosen = new SdlGameWindow("EnbNext", width, height, true, card.Luid);
                active = card.Key;
                return chosen;
            }
            catch (InvalidOperationException) { }
        }

        return new SdlGameWindow("EnbNext", width, height, true);
    }

    public IEnbHostSurface Surface => _surface;
    public string Card => _window.ContextDescription;
    public void SetIcon(string path) => _window.SetIcon(path);
    public void Message(string title, string text) => _window.Message(title, text);

    public string? AskFolder()
    {
        var chosen = SdlFolderPicker.Show(_window);
        while (!chosen.IsCompleted)
        {
            while (_window.Poll(out var e))
                if ((SDL_EventType)e.type is SDL_EventType.SDL_EVENT_QUIT or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED) return null;
            Thread.Sleep(15);
        }

        return chosen.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _surface.Dispose();
        _window.Dispose();
    }
}
