using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Client.Models;
using EnbNext.Installation;

namespace EnbNext.Setup;

/// <summary>The installer behind its window.</summary>
public sealed partial class SetupHost : ISetup
{
    /// <summary>In a folder that this installer has made, with the names of what it has put there (<see cref="SetupMark"/>): that it may take away again, and nothing else.</summary>
    internal const string Mark = "EnbNext-setup.json";
    private const string GameName = "Earth & Beyond", Output = "Data/client/output/", Pictures = "release/Screenshots/";
    private const string Unfinished = ".enbnext-new", Before = ".enbnext-old";
    // What Net-7's files take beside the old ones until all of them are there, and something for the disk itself.
    private const long ForFiles = 800L << 20;
    // EnbNext, packed and unpacked.
    private const long ForNext = 900L << 20;
    private const string Server = "sunrise.net-7.org";

    private readonly SetupPlaces _places;
    private readonly SetupLog _log;
    private readonly HttpClient _http;
    private readonly Lock _gate = new();
    private readonly Dictionary<SetupStep, StepView> _steps = [];
    private FileStream? _alone;
    private SetupProgress? _progress;
    private CancellationTokenSource? _stop;
    private Action? _stopsToo;
    private GameAccountView[] _accounts = [];
    private bool? _isModern;
    private bool _hasLook, _skips;
    private string _launcher;
    private bool _isChecked;
    private NextRelease? _release;
    private Net7SiteAccounts? _site;
    private long _told;
    private string? _chosen;
    private string[] _left = [], _others = [];

    internal SetupHost(SetupPlaces places)
    {
        _places = places;
        _log = new SetupLog(Path.Combine(places.Setup, "setup.log"), places.Local);
        _http = new HttpClient(places.Handler()) { Timeout = Timeout.InfiniteTimeSpan };
        _launcher = places.Net7;
        foreach (var step in Enum.GetValues<SetupStep>()) _steps[step] = new(step, StepState.Looking);
    }

    /// <summary>The one of this PC.</summary>
    /// <param name="package">A package of EnbNext on this PC in place of the newest release; for trying.</param>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static ISetup Create(string? package = null) => new SetupHost(SetupPlaces.Real(package));

    public event Action? Changed;
    public string DefaultGameFolder => _places.DefaultGame;
    public string LogFile => _log.Path;

    public SetupView Now
    {
        get
        {
            lock (_gate)
                return new([.. _steps.Values.OrderBy(static s => s.Step)], _progress, _steps[SetupStep.Next].State is StepState.Ready or StepState.Old or StepState.Unchecked && _steps[SetupStep.GameFiles].State is StepState.Ready or StepState.Unchecked, _accounts, _isModern, _hasLook, _skips);
        }
    }

    private StepView this[SetupStep step]
    {
        get { lock (_gate) return _steps[step]; }
        set { lock (_gate) _steps[step] = value; }
    }

    private void Tell(SetupProgress progress)
    {
        lock (_gate)
        {
            bool isOther = _progress is not { } last || last.Work != progress.Work || last.CanStop != progress.CanStop;
            _progress = progress;
            if (!isOther && Stopwatch.GetElapsedTime(_told).TotalMilliseconds < 150) return;
            _told = Stopwatch.GetTimestamp();
        }

        Changed?.Invoke();
    }

    // One thing at a time, on a thread of its own; what goes wrong is a kind of fault and a line in the log.
    private Task<SetupFault> OneAsync(SetupStep step, SetupWork work, Func<CancellationToken, Task> does, bool looksAfter = true)
    {
        CancellationTokenSource stop;
        lock (_gate)
        {
            if (_stop is not null) return Task.FromResult(SetupFault.Another);
            _stop = stop = new();
            _progress = new(step, work);
            _steps[step] = _steps[step] with { Fault = SetupFault.None };
        }

        Changed?.Invoke();
        return Task.Run(async () =>
        {
            var fault = SetupFault.None;
            string? file = null;
            try
            {
                if (work != SetupWork.Looking && !BeAlone()) throw new SetupException(SetupFault.Another, "Another window of the installer is open.");
                await does(stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                fault = FaultOf(ex, stop.IsCancellationRequested);
                file = (ex as SetupException)?.File;
                if (fault == SetupFault.Line && !_places.HasNetwork()) fault = SetupFault.Offline;
                _log.Say(fault == SetupFault.Stopped ? $"{step}: stopped." : $"{step}: {fault}: {(fault == SetupFault.Other ? ex : ex.Message)}");
            }

            if (looksAfter)
                try { Look(); }
                catch (Exception ex) { _log.Say("Looking: " + ex); }
            var (full, lacks) = fault == SetupFault.Space ? WhereRoomLacks(step) : (null, 0);
            lock (_gate)
            {
                _steps[step] = _steps[step] with { Fault = fault, FullDrive = full, Lacks = lacks, WrongFile = file };
                (_progress, _stop, _stopsToo) = (null, null, null);
            }

            stop.Dispose();
            Changed?.Invoke();
            return fault;
        });
    }

    private bool BeAlone()
    {
        if (_alone is not null) return true;
        Directory.CreateDirectory(_places.Setup);
        try { _alone = new FileStream(Path.Combine(_places.Setup, "setup.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (IOException ex) when (EnbUpdateLocks.IsHeld(ex)) { return false; }
        return true;
    }

    private static SetupFault FaultOf(Exception fault, bool stopped) => fault switch
    {
        SetupException known => known.Fault,
        OperationCanceledException when stopped => SetupFault.Stopped,
        _ when Download.IsOfTheLine(fault) => SetupFault.Line,
        IOException held when EnbUpdateLocks.IsHeld(held) => SetupFault.Held,
        IOException when (fault.HResult & 0xFFFF) is 39 or 112 => SetupFault.Space,
        InvalidDataException => SetupFault.Damaged,
        UnauthorizedAccessException or System.Security.SecurityException => SetupFault.Rights,
        _ => SetupFault.Other,
    };

    public void Stop()
    {
        lock (_gate)
        {
            if (_progress is not { CanStop: true }) return;
            _ = _stop?.CancelAsync();
            _stopsToo?.Invoke();
        }
    }

    // ---- looking

    public async Task LookAsync() => await OneAsync(SetupStep.Game, SetupWork.Looking, _ => Task.CompletedTask).ConfigureAwait(false);

    // One that is still being put in place is none yet.
    private static bool IsGame(string folder) => !File.Exists(Path.Combine(folder + Unfinished, Mark)) && EnbInstalledAssetLocator.TryResolveRoot(folder) is not null;

    // The game has a folder of its own, so that nothing else ever lies between its files.
    private static string PlaceIn(string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return Path.GetFileName(folder).Equals(GameName, StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(folder, Mark)) || IsGame(folder) ? folder : Path.Combine(folder, GameName);
    }

    private bool MayWriteGame(string folder) => _places.MayWrite(Path.Combine(folder, "release", "client.exe"));

    private EnbInstallSettings Kept()
    {
        try { return EnbInstallSettings.Load(_places.Settings); }
        catch (InvalidDataException) { return new(); }
    }

    private void Look()
    {
        var kept = Kept();
        string[] games = [.. new[] { kept.EarthAndBeyondFolder }.Concat(_places.Games()).Append(_places.DefaultGame).OfType<string>().Where(static f => f.Length > 0 && IsGame(f)).Select(static f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f))).Distinct(StringComparer.OrdinalIgnoreCase)];
        string? game = Array.Find(games, MayWriteGame), from = game is null ? games.FirstOrDefault() : null;
        string folder = game ?? _places.DefaultGame;
        _others = [.. games.Where(f => !f.Equals(folder, StringComparison.OrdinalIgnoreCase))];
        _launcher = LauncherOf(kept);
        var now = this[SetupStep.GameFiles];
        if (now.Folder != folder) _isChecked = false;
        this[SetupStep.Game] = game is null
            ? new(SetupStep.Game, StepState.Missing, folder, Bytes: from is null ? _places.Demo.Length : 0, From: from)
            : new(SetupStep.Game, StepState.Ready, folder, IsOurs: SetupMark.Read(folder) is { IsRemoved: false });
        this[SetupStep.GameFiles] = game is null ? new(SetupStep.GameFiles, StepState.Waits, folder) : LookAtFiles(folder);
        string? version = VersionOf(_places.Next);
        this[SetupStep.Next] = new(SetupStep.Next, version is null ? StepState.Missing : NextRelease.IsOther(version, _release?.Version ?? version) ? StepState.Old : StepState.Ready, _places.Next, version, _release?.Version, version is null || NextRelease.IsOther(version, _release?.Version ?? version) ? _release?.Length ?? 0 : 0);
        var accounts = ReadAccounts();
        lock (_gate)
        {
            _accounts = accounts;
            _isModern = version is null ? null : LookOfNext();
            _hasLook = File.Exists(_places.Preferences);
            _skips = File.Exists(_places.Skips);
        }

        this[SetupStep.Account] = new(SetupStep.Account, accounts.Length > 0 ? StepState.Ready : StepState.Missing);
    }

    private string LauncherOf(EnbInstallSettings kept)
    {
        foreach (string? folder in new[] { kept.Net7Folder, _places.Launcher() })
            if (EnbInstallDiscovery.IsLauncherFolder(folder) && _places.MayWrite(Path.Combine(folder!, "bin", "cdata.dat"))) return Path.GetFullPath(folder!);
        return _places.Net7;
    }

    // By the list of the last time and the lengths alone: that takes a moment. Every checksum is for the check and the repair.
    private StepView LookAtFiles(string game)
    {
        byte[]? text = Read(Path.Combine(_launcher, "Client-FileList.txt")), version = Read(Path.Combine(_launcher, "Client-Version.txt"));
        string? number = version is null ? null : System.Text.Encoding.Latin1.GetString(version).Trim();
        if (text is null || EnbUpdateFile.Parse(text) is not { } list || !EnbInstallDiscovery.IsLauncherFolder(_launcher)) return new(SetupStep.GameFiles, StepState.Missing, game);
        int files = 0;
        long bytes = 0;
        foreach (var file in list)
        {
            var there = new FileInfo(Path.Combine(game, file.Path));
            if (file.IsPage || there.Exists && (there.Length == file.Length || EnbGameUpdate.IsWritten(file.Path))) continue; // nobody needs a page to play
            files++;
            bytes += file.Length;
        }

        if (files == 0 && _places.Missing(Path.Combine(game, "release", "client.exe")) is not null) (files, bytes) = (1, new FileInfo(Path.Combine(game, "release", "client.exe")).Length);
        if (files > 0) _isChecked = false;
        return new(SetupStep.GameFiles, files > 0 ? StepState.Broken : _isChecked ? StepState.Ready : StepState.Unchecked, game, number, Bytes: bytes, Files: files);
    }

    private static byte[]? Read(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (Exception fault) when (fault is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    private static string? VersionOf(string folder)
    {
        string program = Path.Combine(folder, "EnbNext.exe");
        if (!File.Exists(program)) return null;
        string version = FileVersionInfo.GetVersionInfo(program).ProductVersion ?? "";
        int end = version.IndexOf('+');
        return end < 0 ? version : version[..end];
    }

    private bool? LookOfNext()
    {
        try
        {
            if (EnbWholeFile.Read(_places.Preferences) is not { } text || JsonNode.Parse(text) is not JsonObject all) return false;
            return all["QuickSetup"]?["Wish"]?.GetValue<string>() is { } wish ? wish == "Modern" : all["QualityOfLife"]?["ModernUi"]?.GetValue<bool>() ?? false;
        }
        catch (Exception fault) when (fault is JsonException or InvalidOperationException or FormatException || EnbDisk.IsOfTheDisk(fault)) { return null; }
    }

    private GameAccountView[] ReadAccounts()
    {
        var store = new SavedAccountStore(_places.Accounts);
        try { store.Load(); }
        catch (Exception fault) when (fault is JsonException or InvalidDataException || EnbDisk.IsOfTheDisk(fault)) { return []; }
        return [.. store.Accounts.Where(static a => SavedAccountStore.Same(a.Server, Server)).Select(ViewOf)];
    }

    private static GameAccountView ViewOf(SavedGameAccount account) => new(account.Login, [.. account.Characters.OrderBy(static c => c.Slot).Select(static c => c.Name)]);

    public Task<FolderView> LookAtFolderAsync(string folder) => Task.Run(() => LookAtFolder(folder));

    private FolderView LookAtFolder(string folder)
    {
        long needs = _places.Demo.Unpacked + ForFiles, free = 0;
        FolderView Say(FolderAnswer answer) => new(answer, needs, free, folder);
        try
        {
            if (File.Exists(folder)) return Say(FolderAnswer.NotAPlace);
            folder = PlaceIn(folder);
            string root = Path.GetPathRoot(folder)!, windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (root.StartsWith(@"\\", StringComparison.Ordinal) || windows.Length > 0 && IsBelow(folder, windows) || IsBelow(folder, _places.Own) || IsBelow(folder, _places.Next)) return Say(FolderAnswer.NotAPlace);
            string drive = _places.DriveOf(folder);
            free = _places.FreeOn(drive);
            // What is downloaded, and EnbNext, go to the player's own files, on whatever drive those are.
            string own = _places.DriveOf(_places.Setup);
            long there = (this[SetupStep.Game].From is null ? Download.Rest(DemoFile, _places.Demo.Length) : 0) + (VersionOf(_places.Next) is null ? ForNext : 0);
            bool isOne = own.Equals(drive, StringComparison.OrdinalIgnoreCase);
            if (isOne) needs += there;
            if (File.Exists(folder)) return Say(FolderAnswer.NotAPlace);
            if (IsGame(folder)) return Say(MayWriteGame(folder) ? FolderAnswer.HasGame : FolderAnswer.HasGameWithoutRights);
            if (Directory.Exists(folder) && !File.Exists(Path.Combine(folder, Mark)) && Directory.EnumerateFileSystemEntries(folder).Any()) return Say(FolderAnswer.NotEmpty);
            if (!MayMake(folder)) return Say(FolderAnswer.Rights);
            if (free < needs) return Say(FolderAnswer.Space) with { FullDrive = NameOf(drive), Lacks = needs - free };
            return !isOne && _places.FreeOn(own) is var left && left < there ? Say(FolderAnswer.Space) with { FullDrive = NameOf(own), Lacks = there - left } : Say(FolderAnswer.Fine);
        }
        catch (Exception fault) when (fault is ArgumentException or NotSupportedException or PathTooLongException or DriveNotFoundException) { return Say(FolderAnswer.NotAPlace); }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { return Say(FolderAnswer.Rights); }
    }

    private static string NameOf(string drive) => Path.TrimEndingDirectorySeparator(drive).TrimEnd('\\');

    // The disk said that it is full, or it was seen before: which one, and by how much as far as that can be known.
    private (string? Drive, long Lacks) WhereRoomLacks(SetupStep step)
    {
        try
        {
            if (step == SetupStep.Game && LookAtFolder(_chosen ?? _places.DefaultGame) is { FullDrive: { } full, Lacks: var bytes }) return (full, bytes);
            var (drive, needs) = step == SetupStep.Next ? (_places.DriveOf(_places.Next), ForNext) : (_places.DriveOf(this[SetupStep.Game].Folder ?? _places.DefaultGame), ForFiles);
            return (NameOf(drive), Math.Max(0, needs - _places.FreeOn(drive)));
        }
        catch (Exception fault) when (fault is ArgumentException || EnbDisk.IsOfTheDisk(fault)) { return (null, 0); }
    }

    private static bool IsBelow(string folder, string above) => (folder + Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(above)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    // An empty folder beside where it will be, gone at once.
    private static bool MayMake(string folder)
    {
        string? at = folder;
        while (!Directory.Exists(at)) at = Path.GetDirectoryName(at) ?? throw new DirectoryNotFoundException();
        string trial = Path.Combine(at, "enbnext-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(trial);
            Directory.Delete(trial);
            return true;
        }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { return false; }
    }

    // ---- the steps

    public Task<SetupFault> DoAsync(SetupStep step, SetupChoice choice) => step switch
    {
        SetupStep.Game => OneAsync(step, SetupWork.Checking, stop => MakeGameAsync(choice, stop)),
        SetupStep.GameFiles => OneAsync(step, SetupWork.Checking, async stop =>
        {
            try { BringUpToDate(null, stop); }
            catch (SetupException fault) when (fault.Fault == SetupFault.TooNew && _places.Package is null && VersionOf(_places.Next) is not null)
            {
                // Whether there is the newer EnbNext that it needs.
                try { _release = await NextRelease.AskAsync(_http, _places.Release, _places.Answer, stop).ConfigureAwait(false); }
                catch (SetupException none) { _log.Say(none.Message); }
                throw;
            }
        }),
        SetupStep.Next => OneAsync(step, SetupWork.Asking, stop => PutNextAsync(choice, stop)),
        _ => Task.FromResult(SetupFault.Other),
    };

    private string DemoFile => Path.Combine(_places.Setup, "eandb_demo.exe");

    private async Task MakeGameAsync(SetupChoice choice, CancellationToken stop)
    {
        Look();
        var now = this[SetupStep.Game];
        var place = LookAtFolder(_chosen = choice.GameFolder ?? now.Folder ?? _places.DefaultGame);
        string folder = place.Folder!, made = folder + Unfinished;
        // All of it was there, and only the last move was not done or not ended.
        if (place.Answer != FolderAnswer.NotAPlace && File.Exists(Path.Combine(made, Mark)))
        {
            PlaceGame(made, folder);
            return;
        }

        _log.Say($"Game: {folder}: {place.Answer}, {place.Free >> 20} MB are free, {place.Needs >> 20} are needed.");
        if (place.Answer == FolderAnswer.HasGame)
        {
            Keep(k => k with { EarthAndBeyondFolder = folder });
            return;
        }

        if (place.Answer != FolderAnswer.Fine) throw new SetupException(place.Answer switch { FolderAnswer.Space => SetupFault.Space, FolderAnswer.NotEmpty => SetupFault.NotEmpty, _ => SetupFault.Rights }, "The game cannot be put there.");
        if (now.From is null)
        {
            if (!choice.Agreed) throw new SetupException(SetupFault.NotAgreed, "The download was not agreed to.");
            await new Download(_http, _places.Answer, _places.Again, _log.Say).FetchAsync(_places.DemoAddress, DemoFile, _places.Demo.Length, _places.Demo.Sha256, (work, done, keeps) => Tell(new(SetupStep.Game, work, done, _places.Demo.Length, Keeps: keeps)), stop).ConfigureAwait(false);
        }

        Erase(made); // what one that was cut off has left
        try
        {
            if (now.From is { } from) TakeOver(from, made, stop);
            else
            {
                long done = 0;
                int files = 0;
                using var package = new FileStream(DemoFile, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
                try { _places.Demo.Unpack(package, made, n => Tell(new(SetupStep.Game, SetupWork.Unpacking, done += n, _places.Demo.Unpacked, ++files, _places.Demo.Files.Count)), stop); }
                catch (InvalidDataException) when (!stop.IsCancellationRequested)
                {
                    package.Dispose();
                    File.Delete(DemoFile); // the next time it is fetched anew
                    throw;
                }
            }

            stop.ThrowIfCancellationRequested();
        }
        catch
        {
            try { Erase(made); }
            catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say("Game: what was begun could not be taken away: " + fault.Message); }
            throw;
        }

        var demo = _places.Demo.Files.Select(static f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        new SetupMark([.. Walk(made).Select(e => NameIn(made, e)).Where(n => demo.Contains(n) || !IsHis(n))]).Write(made);
        PlaceGame(made, folder);
    }

    private static string NameIn(string folder, FileSystemInfo entry) => Path.GetRelativePath(folder, entry.FullName).Replace('\\', '/');

    // What the player makes with the original client or with EnbNext in the folder of the game.
    private static bool IsHis(string name) => name.StartsWith(Output, StringComparison.OrdinalIgnoreCase) || name.StartsWith(Pictures, StringComparison.OrdinalIgnoreCase);

    // With the mark in it the new folder is whole, and from here on nothing of it is lost: cut off, it is gone on with. The mark goes last.
    private void PlaceGame(string made, string folder)
    {
        Tell(new(SetupStep.Game, SetupWork.Placing, CanStop: false));
        if (!Directory.Exists(folder)) Patiently(() => Directory.Move(made, folder));
        else
        {
            // Something was left there when a game was removed. What the player made stays as it is, and what is none of the game's is not touched.
            var files = Walk(made).Select(e => NameIn(made, e)).Where(static n => n != Mark).ToArray();
            foreach (string inner in files.SelectMany(FoldersOf).Distinct(StringComparer.OrdinalIgnoreCase))
                if (new DirectoryInfo(Path.Combine(folder, inner)) is { Exists: true, LinkTarget: not null }) throw new SetupException(SetupFault.NotEmpty, "A link lies where a folder of the game comes: " + inner);
            foreach (string name in files)
            {
                string from = Path.Combine(made, name), to = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                if (IsHis(name) && File.Exists(to)) Delete(from);
                else Patiently(() => File.Move(from, to, true));
            }

            File.Move(Path.Combine(made, Mark), Path.Combine(folder, Mark), true);
            TryErase(made);
        }

        Directory.CreateDirectory(Path.Combine(folder, "Data", "client", "mixfiles"));
        Keep(k => k with { EarthAndBeyondFolder = folder });
        _log.Say("Game: it is there.");
    }

    // "a/b/c.txt": "a/b" and "a".
    private static IEnumerable<string> FoldersOf(string name)
    {
        for (int i = name.LastIndexOf('/'); i > 0; i = name.LastIndexOf('/', i - 1)) yield return name[..i];
    }

    // Out of a game that lies where nobody may write: the files that are right by the demo's table or stand in Net-7's list, which the next step holds against the list; and what the player has made himself.
    private void TakeOver(string from, string to, CancellationToken stop)
    {
        var demo = _places.Demo.Files.ToDictionary(static f => f.Path, StringComparer.OrdinalIgnoreCase);
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "release/client.exe", "Data/client/ini/basset.ini" };
        foreach (string launcher in new[] { _places.Launcher(), _launcher }.OfType<string>())
            if (Read(Path.Combine(launcher, "Client-FileList.txt")) is { } text && EnbUpdateFile.Parse(text) is { } list) foreach (var file in list) listed.Add(file.Path);
        string[] names = [.. demo.Keys.Union(listed, StringComparer.OrdinalIgnoreCase).Where(n => File.Exists(Path.Combine(from, n)))];
        long all = names.Sum(n => new FileInfo(Path.Combine(from, n)).Length), done = 0;
        int count = 0;
        Directory.CreateDirectory(Path.Combine(to, "Data", "client", "mixfiles"));
        foreach (string name in names)
        {
            stop.ThrowIfCancellationRequested();
            string source = Path.Combine(from, name), target = Path.Combine(to, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            uint crc = Copy(source, target);
            long length = new FileInfo(target).Length;
            if (!listed.Contains(name) && (demo[name].Length != length || demo[name].Crc != crc)) File.Delete(target);
            Tell(new(SetupStep.Game, SetupWork.Unpacking, done += length, all, ++count, names.Length));
        }

        foreach (string? place in new[] { from, _places.Shadow(from) })
        {
            string output = Path.Combine(place ?? from, "Data", "client", "output");
            if (!Directory.Exists(output)) continue;
            foreach (string file in Directory.EnumerateFiles(output))
            {
                string name = "Data/client/output/" + Path.GetFileName(file);
                if (demo.ContainsKey(name) || listed.Contains(name)) continue;
                string target = Path.Combine(to, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                Copy(file, target);
            }
        }

        _log.Say($"Game: {names.Length} files are taken from {from}, which stays as it is.");
    }

    private static uint Copy(string source, string target)
    {
        uint crc = 0;
        byte[] bytes = new byte[1 << 20];
        using (var read = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1))
        using (var write = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            for (int n; (n = read.Read(bytes)) > 0;)
            {
                write.Write(bytes, 0, n);
                crc = EnbUpdateFile.CrcOf(bytes.AsSpan(0, n), crc);
            }

        File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
        return crc;
    }

    private void Keep(Func<EnbInstallSettings, EnbInstallSettings> change)
    {
        using var alone = EnbWholeFile.Alone(_places.Settings);
        change(Kept()).Save(_places.Settings);
    }

    // The updater of EnbNext itself, as a repair: every file against the list of the server. With <paramref name="found"/> it only looks and says how much is wrong.
    private void BringUpToDate(Action<int, long>? found, CancellationToken stop)
    {
        Look();
        var now = this[SetupStep.GameFiles];
        if (now.State == StepState.Waits) throw new SetupException(SetupFault.Other, "There is no game yet.");
        string game = now.Folder!;
        Directory.CreateDirectory(_launcher);
        using var update = new EnbGameUpdate(new EnbUpdatePlaces
        {
            Game = game,
            Launcher = _launcher,
            Own = EnbOwnPlaces.OfGame(_places.Local, game)!,
            Server = () => new EnbUpdateServer(_places.Updates, _places.Handler(), () => _places.Answer, _log.Say),
            Missing = _places.Missing,
            LargeFirst = true,
            Others = _others,
            RetailRuns = () => EnbUpdatePlaces.IsRetailRunning(game),
            May = found is null ? null : (files, bytes) =>
            {
                found(files, bytes);
                return false;
            },
        }, _log.Say) { AsksTheServer = false };
        update.Loaded();
        // A repair comes behind a start, and this one asks nobody.
        update.Start();
        Wait(update, null, stop);
        update.AsksTheServer = true;
        lock (_gate) _stopsToo = () => _ = Task.Run(() => update.End(TimeSpan.Zero));
        stop.ThrowIfCancellationRequested();
        if (!update.Repair()) throw new SetupException(SetupFault.Runs, "The repair could not begin: " + update.Result?.Why);
        var result = Wait(update, SetupStep.GameFiles, stop);
        _isChecked = result is { End: EnbUpdateEnd.Nothing or EnbUpdateEnd.Placed };
        if (found is not null && result.End is EnbUpdateEnd.Cancelled or EnbUpdateEnd.Nothing && !stop.IsCancellationRequested) return;
        if (!_isChecked)
            throw new SetupException(result switch
            {
                { End: EnbUpdateEnd.Stopped or EnbUpdateEnd.Cancelled } => SetupFault.Stopped,
                { End: EnbUpdateEnd.TooNew } => SetupFault.TooNew,
                { End: EnbUpdateEnd.Unreachable } or { Fault: EnbUpdateFault.Line } => SetupFault.Line,
                { Fault: EnbUpdateFault.Wrong } => SetupFault.WrongFile,
                { Fault: EnbUpdateFault.Plays } => SetupFault.Runs,
                { End: EnbUpdateEnd.Held } => SetupFault.Held,
                { Fault: EnbUpdateFault.Space } => SetupFault.Space,
                { Fault: EnbUpdateFault.Rights } => SetupFault.Rights,
                _ => SetupFault.Other,
            }, result.Why ?? result.End.ToString()) { File = result.File };
        Keep(k => k with { EarthAndBeyondFolder = game, Net7Folder = _launcher });
        if (SetupMark.Read(game) is { IsRemoved: false } mark) new SetupMark([.. mark.Files.Union(OfNet7(), StringComparer.OrdinalIgnoreCase)]).Write(game);
        File.Delete(DemoFile); // the game is whole
    }

    private IEnumerable<string> OfNet7() => Read(Path.Combine(_launcher, "Client-FileList.txt")) is { } text && EnbUpdateFile.Parse(text) is { } list ? list.Select(static f => f.Path.Replace('\\', '/')) : [];

    private EnbUpdateResult Wait(EnbGameUpdate update, SetupStep? step, CancellationToken stop)
    {
        EnbUpdateResult? result;
        while ((result = update.Result) is null)
        {
            if (step is { } shown)
            {
                var (files, bytes, doing) = (update.Files, update.Bytes, update.Doing);
                Tell(new(shown, doing switch { EnbGameUpdate.Work.Fetches => SetupWork.Downloading, EnbGameUpdate.Work.Places => SetupWork.Placing, _ => SetupWork.Checking }, bytes.Done, bytes.Of, files.Done, files.Of, doing != EnbGameUpdate.Work.Places, doing == EnbGameUpdate.Work.Fetches));
            }

            stop.WaitHandle.WaitOne(stop.IsCancellationRequested ? 0 : 50);
            if (stop.IsCancellationRequested) Thread.Sleep(20);
        }

        return result;
    }

    private async Task PutNextAsync(SetupChoice choice, CancellationToken stop)
    {
        string zip;
        if (_places.Package is { } own) zip = own;
        else
        {
            _release = await NextRelease.AskAsync(_http, _places.Release, _places.Answer, stop).ConfigureAwait(false);
            zip = Path.Combine(_places.Setup, _release.Name);
            await new Download(_http, _places.Answer, _places.Again, _log.Say).FetchAsync(_release.Address, zip, _release.Length, _release.Sha256, (work, done, keeps) => Tell(new(SetupStep.Next, work, done, _release.Length, Keeps: keeps)), stop).ConfigureAwait(false);
        }

        string folder = _places.Next, made = folder + Unfinished;
        PutBack(folder);
        Erase(made);
        try { PlaceNext(zip, folder, made, stop); }
        finally { TryErase(made); }

        if (_places.Package is null) File.Delete(zip);
        if (!File.Exists(_places.Preferences)) EnbWholeFile.Write(_places.Preferences, new JsonObject { ["QuickSetup"] = new JsonObject { ["Wish"] = choice.IsModern ? "Modern" : "Original" } }.ToJsonString());
        string program = Path.Combine(folder, "EnbNext.exe");
        Enter(program);
        foreach (string place in choice.DesktopShortcut ? new[] { _places.StartMenu, _places.Desktop } : [_places.StartMenu])
            try { _places.Shortcut(Link(place), program, "Earth & Beyond"); }
            catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say("There is no shortcut in " + place + ": " + fault.Message); } // it can be played without
        _log.Say("EnbNext " + VersionOf(folder) + " is there.");
    }

    private void PlaceNext(string zip, string folder, string made, CancellationToken stop)
    {
        using (var package = ZipFile.OpenRead(zip))
        {
            long all = package.Entries.Sum(static e => e.Length), done = 0;
            int files = 0;
            string root = Path.GetFullPath(made) + Path.DirectorySeparatorChar;
            foreach (var entry in package.Entries)
            {
                stop.ThrowIfCancellationRequested();
                string to = Path.GetFullPath(Path.Combine(made, entry.FullName));
                if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The package leads out of its folder.");
                if (entry.Name.Length == 0) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                entry.ExtractToFile(to, true);
                Tell(new(SetupStep.Next, SetupWork.Unpacking, done += entry.Length, all, ++files, package.Entries.Count));
            }
        }

        // The package has all of it in one folder.
        string inner = File.Exists(Path.Combine(made, "EnbNext.exe")) ? made : Directory.GetDirectories(made).FirstOrDefault(static d => File.Exists(Path.Combine(d, "EnbNext.exe"))) ?? throw new InvalidDataException("There is no EnbNext.exe in the package.");
        stop.ThrowIfCancellationRequested();
        Tell(new(SetupStep.Next, SetupWork.Placing, CanStop: false));
        if (_places.Runs(folder)) throw new SetupException(SetupFault.Runs, "EnbNext runs.");
        new SetupMark([.. Walk(inner).Select(e => NameIn(inner, e))]).Write(inner);
        if (Directory.Exists(folder)) Patiently(() => Directory.Move(folder, folder + Before));
        try { Patiently(() => Directory.Move(inner, folder)); }
        finally { PutBack(folder); }
    }

    private static string Link(string folder) => Path.Combine(folder, "EnbNext.lnk");

    private string Uninstaller => Path.Combine(_places.Setup, "EnbNext-Setup.exe");

    private void Enter(string program)
    {
        if (_places.Program is not { } mine) return;
        if (!Path.GetFullPath(mine).Equals(Path.GetFullPath(Uninstaller), StringComparison.OrdinalIgnoreCase))
            try { File.Copy(mine, Uninstaller, true); }
            catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault) && File.Exists(Uninstaller)) { _log.Say("The installer of before stays for the removal: " + fault.Message); }
        _places.Entry(new Dictionary<string, object>
        {
            ["DisplayName"] = "EnbNext",
            ["DisplayVersion"] = VersionOf(_places.Next) ?? "",
            ["DisplayIcon"] = program,
            ["Publisher"] = "EnbNext",
            ["InstallLocation"] = _places.Next,
            ["UninstallString"] = $"\"{Uninstaller}\" --remove",
            ["EstimatedSize"] = (int)(SizeOf(_places.Next) >> 10),
            ["NoModify"] = 1,
            ["NoRepair"] = 1,
        });
    }

    // The EnbNext of before: where there is no new one it comes back; else what was of it goes, and what the player has put there comes along.
    private void PutBack(string folder)
    {
        string old = folder + Before;
        if (!Directory.Exists(old)) return;
        if (!Directory.Exists(folder))
        {
            Patiently(() => Directory.Move(old, folder));
            return;
        }

        try
        {
            var known = SetupMark.Read(old)?.Files.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            foreach (var entry in Walk(old).ToArray())
            {
                string name = NameIn(old, entry), to = Path.Combine(folder, name);
                if (entry is FileInfo && (name == Mark || known.Contains(name) || File.Exists(to))) Delete(entry.FullName);
                else if (!Path.Exists(to))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    if (entry is FileInfo) File.Move(entry.FullName, to);
                    else Directory.Move(entry.FullName, to);
                }
            }

            Erase(old);
        }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say("The EnbNext of before could not be taken away yet: " + fault.Message); }
    }

    public Task<SetupFault> CheckAsync() => OneAsync(SetupStep.GameFiles, SetupWork.Checking, async stop =>
    {
        int files = 0;
        long bytes = 0;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? first = null;
        Look();
        // Each of the two servers is asked, whatever becomes of the other. The releases are no matter of the game.
        bool hasGame = this[SetupStep.GameFiles].State != StepState.Waits;
        if (hasGame)
            try { BringUpToDate((n, size) => (files, bytes) = (n, size), stop); }
            catch (Exception fault) when (!stop.IsCancellationRequested) { first = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault); }
        if (_places.Package is null)
            try { _release = await NextRelease.AskAsync(_http, _places.Release, _places.Answer, stop).ConfigureAwait(false); }
            catch (Exception fault) when (!stop.IsCancellationRequested)
            {
                if (hasGame) _log.Say("The releases: " + fault.Message);
                else first = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault);
            }

        Look();
        if (files > 0) this[SetupStep.GameFiles] = this[SetupStep.GameFiles] with { State = StepState.Broken, Files = files, Bytes = bytes };
        first?.Throw();
    }, looksAfter: false);

    // ---- the accounts

    public Task<AccountView> AskAccountsAsync(string name, string password) => AskAsync(async stop =>
    {
        _site?.Dispose();
        _site = null;
        var site = _places.Site();
        try { await site.SignInAsync(name, password, false, stop).ConfigureAwait(false); }
        catch
        {
            site.Dispose();
            throw;
        }

        return _site = site;
    });

    public Task<AccountView> AskAccountsAgainAsync() => AskAsync(_ => Task.FromResult(_site));

    private async Task<AccountView> AskAsync(Func<CancellationToken, Task<Net7SiteAccounts?>> sign)
    {
        GameAccountView[] found = [];
        var fault = await OneAsync(SetupStep.Account, SetupWork.Asking, async stop =>
        {
            SavedGameAccount[] roster;
            try { roster = await (await sign(stop).ConfigureAwait(false) ?? throw new SiteSignedOutException()).ReadAsync(stop).ConfigureAwait(false); }
            catch (SiteSignedOutException)
            {
                _site?.Dispose();
                _site = null;
                throw new SetupException(SetupFault.Refused, "The site did not take the login.");
            }
            catch (IOException) when (!stop.IsCancellationRequested) { throw new SetupException(SetupFault.Line, "The site did not answer as it does."); }

            found = [.. roster.Select(ViewOf)];
            if (roster.Length == 0) return;
            using var alone = EnbWholeFile.Alone(_places.Accounts);
            var store = new SavedAccountStore(_places.Accounts);
            store.Load();
            store.Save(SavedAccountStore.Preview(store.Accounts, Server, roster, describeChanges: false).Accounts);
        }).ConfigureAwait(false);
        return new(fault, fault == SetupFault.None ? found : []);
    }

    // ---- playing and removing

    public void SkipAccount()
    {
        lock (_gate) _skips = true;
        try
        {
            Directory.CreateDirectory(_places.Setup);
            File.WriteAllBytes(_places.Skips, []);
        }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say("That the game account is known is not kept: " + fault.Message); }
    }

    public Task<SetupFault> PlayAsync(CancellationToken stop) => Task.Run(async () =>
    {
        string program = Path.Combine(_places.Next, "EnbNext.exe");
        if (!File.Exists(program)) return SetupFault.Other;
        try
        {
            using var next = _places.Start(program);
            var began = System.Diagnostics.Stopwatch.StartNew();
            while (began.Elapsed < _places.StartsWithin)
            {
                var state = next.Look();
                if (state == NextState.Stands) return SetupFault.None;
                if (state == NextState.Ended)
                {
                    _log.Say($"EnbNext ended with {next.Code} before its window was there.");
                    return SetupFault.Other;
                }

                await Task.Delay(_places.LooksEach, stop).ConfigureAwait(false);
            }

            _log.Say("EnbNext runs and has no window yet. Nobody waits for it any more.");
            return SetupFault.None;
        }
        catch (OperationCanceledException) { return SetupFault.Stopped; }
        catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            _log.Say("EnbNext did not start: " + fault.Message);
            return SetupFault.Other;
        }
    });

    private string? OurGame() => this[SetupStep.Game] is { IsOurs: true, Folder: { } folder } ? folder : null;

    public Task<RemovalView> LookAtRemovalAsync() => Task.Run(() =>
    {
        Look();
        string? game = OurGame();
        var (known, bytes, his) = (game is null ? null : KnownIn(game), 0L, false);
        if (game is not null)
            foreach (var entry in Walk(game))
            {
                string name = NameIn(game, entry);
                if (entry is not FileInfo file) continue;
                if (known!(name)) bytes += file.Length;
                else his |= IsHis(name);
            }

        return new RemovalView(SetupMark.Read(_places.Next) is null ? null : _places.Next, game, bytes, his, File.Exists(_places.Preferences) || File.Exists(_places.Accounts), [.. new[] { Path.Combine(_places.Own, "TextureOverrides"), Path.Combine(_places.Own, "recordings") }.Concat(_left).Where(Directory.Exists)]);
    });

    // What this installer has put into the game's folder, or the updater after it by Net-7's list; and what a client works out of a mixfile by itself and puts beside it.
    private Func<string, bool> KnownIn(string game)
    {
        var known = (SetupMark.Read(game)?.Files ?? []).Concat(OfNet7()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return name => known.Contains(name) || name.EndsWith(".th6", StringComparison.OrdinalIgnoreCase) && known.Contains(name[..^4] + ".mix") || name.EndsWith(EnbGameUpdate.Fetched, StringComparison.Ordinal) || OfTheUpdater(name) is { } of && known.Contains(of);
    }

    // A file that an update has fetched or put aside and that was left there.
    private static string? OfTheUpdater(string name)
    {
        foreach (string part in new[] { EnbGameUpdate.Fetched, EnbGameUpdate.Before })
            if (name.IndexOf(part, StringComparison.Ordinal) is var at and > 0) return name[..at];
        return null;
    }

    // Those files, and the folders that are empty without them. True: the folder itself is gone.
    private static bool Remove(string folder, Func<string, bool> goes)
    {
        var emptied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Walk(folder).ToArray())
        {
            string name = NameIn(folder, entry);
            if (entry is not FileInfo || name == Mark || !goes(name)) continue;
            Delete(entry.FullName);
            emptied.UnionWith(FoldersOf(name));
        }

        foreach (string inner in emptied.OrderByDescending(static n => n.Length))
            if (new DirectoryInfo(Path.Combine(folder, inner)) is { Exists: true } at && !at.EnumerateFileSystemInfos().Any()) at.Delete();
        if (new DirectoryInfo(folder).EnumerateFileSystemInfos().Any(static e => e.Name != Mark)) return false;
        Erase(folder);
        return true;
    }

    public Task<SetupFault> RemoveAsync(RemovalChoice choice) => OneAsync(SetupStep.Next, SetupWork.Removing, stop =>
    {
        Look();
        string? game = choice.Game ? OurGame() : null;
        if (_places.Runs(_places.Next) || game is not null && _places.Runs(game)) throw new SetupException(SetupFault.Runs, "EnbNext or the game runs.");
        Tell(new(SetupStep.Next, SetupWork.Removing, CanStop: false));
        stop.ThrowIfCancellationRequested(); // until here it could be stopped
        var left = new List<string>();
        PutBack(_places.Next);
        Erase(_places.Next + Unfinished);
        if (SetupMark.Read(_places.Next) is { } mark)
        {
            var known = mark.Files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!Remove(_places.Next, known.Contains))
            {
                left.Add(_places.Next);
                File.Delete(Path.Combine(_places.Next, Mark));
            }
        }

        foreach (string link in new[] { Link(_places.Desktop), Link(_places.StartMenu) }) File.Delete(link);
        if (game is not null)
        {
            var known = KnownIn(game);
            // The mark that stays with the rest says that a game may be put there again, and no more.
            if (!Remove(game, name => known(name) || choice.OwnFiles && IsHis(name)))
            {
                left.Add(game);
                new SetupMark([], IsRemoved: true).Write(game);
            }

            Erase(game + Unfinished);
            if (!choice.Settings) Keep(k => new(null, SavedAccountStore.Same(k.Net7Folder ?? "", _places.Net7) ? null : k.Net7Folder));
            Erase(_places.Net7);
        }

        _left = [.. left];
        if (choice.Settings) Forget();
        _places.Entry(null);
        foreach (string folder in Directory.GetDirectories(_places.Setup)) TryErase(folder);
        foreach (string file in Directory.GetFiles(_places.Setup)) if (!file.EndsWith(".lock", StringComparison.Ordinal) && file != _log.Path)
                try { Delete(file); }
                catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say($"{Path.GetFileName(file)} stays: {fault.Message}"); }
        _log.Say($"Removed: EnbNext{(game is null ? "" : ", the game")}{(choice.Settings ? ", the settings" : "")}.");
        return Task.CompletedTask;
    });

    // What EnbNext keeps there by itself. A pack of textures, a recording and what nobody knows stay.
    private static readonly string[] s_kept = ["characters", "all-characters", "next-keys", "modern-chat", "multibox", "groups", "Installations", "Net-7", "Cef", "Browser", "ShaderCache", "Crashes", "Logs", "Thumbnails"];

    private void Forget()
    {
        var store = new SavedAccountStore(_places.Accounts);
        try { store.Load(); }
        catch (Exception fault) when (fault is JsonException or InvalidDataException) { }
        foreach (string key in store.Accounts.Select(static a => AccountSecretStore.GameKey(a.Server, a.Login)).Append("site-login"))
            try { _places.Forget(key); }
            catch (IOException) { _log.Say("A saved password could not be forgotten."); }
        foreach (string folder in s_kept) Erase(Path.Combine(_places.Own, folder));
        foreach (string file in Directory.GetFiles(_places.Own)) if (Path.GetFileName(file).Contains(".json", StringComparison.OrdinalIgnoreCase)) Delete(file);
    }

    /// <summary>A program cannot take itself away: started out of its place to remove everything, it goes on as a copy in the temporary folder.</summary>
    /// <returns>True: the copy runs, and this one ends.</returns>
    public static bool GoesElsewhere(string[] args)
    {
        string own = EnbOwnPlaces.Of("setup"), copy = Path.Combine(Path.GetTempPath(), "EnbNext-Setup", "EnbNext-Setup.exe");
        if (!args.Contains("--remove") || Environment.ProcessPath is not { } mine || !IsBelow(Path.GetFullPath(mine), own)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        try { File.Copy(mine, copy, true); }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault) && File.Exists(copy)) { } // it runs already, and the second one says so
        Process.Start(new ProcessStartInfo(copy, args) { UseShellExecute = false })?.Dispose();
        return true;
    }

    private static long SizeOf(string folder) => Walk(folder).OfType<FileInfo>().Sum(static f => f.Length);

    // Every file below, and a link to a folder as the link that it is: what lies behind one is somebody else's.
    private static IEnumerable<FileSystemInfo> Walk(string folder)
    {
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            if (entry is DirectoryInfo { LinkTarget: null }) foreach (var inner in Walk(entry.FullName)) yield return inner;
            else yield return entry;
    }

    private static void Delete(string file)
    {
        if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, FileAttributes.Normal);
        File.Delete(file);
    }

    // A link in it goes as a link: nothing behind one is looked at.
    private static void Erase(string folder)
    {
        var at = new DirectoryInfo(folder);
        if (!at.Exists) return;
        if (at.LinkTarget is null)
        {
            foreach (string inner in Directory.GetDirectories(folder)) Erase(inner);
            foreach (string file in Directory.GetFiles(folder)) Delete(file);
        }

        Patiently(() => Directory.Delete(folder));
    }

    private void TryErase(string folder)
    {
        try { Erase(folder); }
        catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { _log.Say($"{Path.GetFileName(folder)} could not be taken away yet: {fault.Message}"); }
    }

    // A scanner has a new file for a moment.
    private static void Patiently(Action what)
    {
        for (int i = 0; ; i++)
            try
            {
                what();
                return;
            }
            catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault) && i < 40) { Thread.Sleep(50); }
    }

    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _ = _stop?.CancelAsync();
            _stopsToo?.Invoke();
        }

        for (int i = 0; i < 100 && _stop is not null; i++) await Task.Delay(50).ConfigureAwait(false);
        _site?.Dispose();
        _http.Dispose();
        _alone?.Dispose();
    }
}

/// <summary>What this installer has put into a folder, by name ("/" between the parts), in a file of that folder.</summary>
/// <param name="IsRemoved">All of it is gone again; what is there is somebody else's.</param>
internal sealed record SetupMark(string[] Files, bool IsRemoved = false)
{
    /// <summary>Null: there is none, or none that can be read, and then nothing there is ours.</summary>
    public static SetupMark? Read(string folder)
    {
        try
        {
            return EnbWholeFile.Read(Path.Combine(folder, SetupHost.Mark)) is { } text && JsonNode.Parse(text) is JsonObject all && all["Files"] is JsonArray files
                ? new([.. files.Select(static f => f!.GetValue<string>())], all["Removed"]?.GetValue<bool>() == true) : null;
        }
        catch (Exception fault) when (fault is JsonException or InvalidOperationException or FormatException or NullReferenceException || EnbDisk.IsOfTheDisk(fault)) { return null; }
    }

    public void Write(string folder)
    {
        var all = new JsonObject { ["Made by"] = "EnbNext", ["Files"] = new JsonArray([.. Files.Order(StringComparer.Ordinal).Select(static f => (JsonNode?)JsonValue.Create(f))]) };
        if (IsRemoved) all["Removed"] = true;
        EnbWholeFile.Write(Path.Combine(folder, SetupHost.Mark), all.ToJsonString());
    }
}

/// <summary>What the installer did, for one who asks for help. The player's own folder stands in it as %LOCALAPPDATA% and %USERPROFILE%; no name of an account and no password comes here.</summary>
internal sealed class SetupLog(string path, string local)
{
    private const long Most = 1 << 20;
    private readonly Lock _gate = new();
    private readonly string _user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public string Path => path;

    public void Say(string line)
    {
        line = line.Replace(local, "%LOCALAPPDATA%", StringComparison.OrdinalIgnoreCase);
        if (_user.Length > 3) line = line.Replace(_user, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        lock (_gate)
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                if (new FileInfo(path) is { Exists: true, Length: > Most }) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch (Exception fault) when (EnbDisk.IsOfTheDisk(fault)) { } // the log is no reason to stop
    }
}
