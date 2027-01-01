using System.Diagnostics;
using System.Security.Cryptography;
using EnbNext.Installation;
using EnbNext.RetailRender;

namespace EnbNext.App;

internal enum EnbUpdateEnd
{
    /// <summary>The files are those of the server.</summary>
    Nothing,
    /// <summary>Somebody plays: another time.</summary>
    Skipped,
    /// <summary>New files are in place.</summary>
    Placed,
    /// <summary>No answer, or none that says anything: the player plays with what he has, as with the launcher.</summary>
    Unreachable,
    /// <summary>Another program holds one of the files (the launcher at work): nothing was replaced, and he plays with what he has.</summary>
    Held,
    /// <summary>The update brings a client.exe that this Next cannot read from: nothing of it was put in place.</summary>
    TooNew,
    /// <summary>There is an update and it could not be had: nothing was replaced, and nothing is noted.</summary>
    Failed,
    /// <summary>The client ends.</summary>
    Stopped,
    /// <summary>The player stopped a repair while it still checked: nothing was changed.</summary>
    Cancelled,
}

/// <summary>Why an update failed, as far as the player can do something about it.</summary>
internal enum EnbUpdateFault { None, Line, /* the server has another file than its own list says */ Wrong, Rights, Space, Other, /* a repair alone: another client, or Retail's, is open */ Plays }

/// <param name="StartAnew">Something under Data or release is another one than this process read.</param>
/// <param name="ReadAgain">cdata.dat or GalaxyMap.dat is.</param>
/// <param name="Why">For the player.</param>
/// <param name="Tell">He has not been told of this version yet.</param>
/// <param name="Repaired">The files that a repair has replaced or brought back.</param>
/// <param name="File">The name of the one that is not right at the server (<see cref="EnbUpdateFault.Wrong"/>).</param>
internal sealed record EnbUpdateResult(EnbUpdateEnd End, bool StartAnew = false, bool ReadAgain = false, string? Why = null, bool Tell = false, EnbUpdateFault Fault = EnbUpdateFault.None, int Repaired = 0, string? File = null)
{
    /// <summary>The one place that says who may log in behind an update. One that failed keeps nobody out; he plays with the files he has, is told why it failed, and the next start tries again. Files that are half old and half new keep everybody out until they are put right: <see cref="EnbGameUpdate.Play"/>.</summary>
    internal bool LetsIn => !StartAnew && End != EnbUpdateEnd.Stopped;
}

/// <summary>What Next keeps of the updates of one installation, in its own folder.</summary>
/// <param name="Told">The version with a client.exe that does not fit of which the player has read.</param>
/// <param name="Net7">The version of the launcher's own list that cdata.dat and GalaxyMap.dat were held against. The launcher's own number is never written: it would believe that its proxy is new too.</param>
/// <param name="Placed">Goes up each time files of the game are exchanged, and <paramref name="Data"/> when the launcher's two are: a client that waited, or stands at the login, sees by it that what it read is old.</param>
/// <param name="Given">Files that were gone and were fetched again, at <paramref name="GivenAt"/> (ticks): a scanner that takes one away each time would make the client start anew for ever.</param>
/// <param name="Theirs">The checksums that the launcher's list had for these two the last time: what it says the same again is nothing new.</param>
internal sealed record EnbUpdateNotes(string? Told = null, string? Net7 = null, int Placed = 0, int Data = 0, string[]? Given = null, long GivenAt = 0, uint[]? Theirs = null);

/// <summary>Where things are; in tests all of them made up.</summary>
internal sealed class EnbUpdatePlaces
{
    /// <summary>The folder that has Data and release.</summary>
    public required string Game { get; init; }
    /// <summary>The launcher's; null: it is not installed.</summary>
    public string? Launcher { get; init; }
    /// <summary>EnbOwnPlaces.OfGame.</summary>
    public required string Own { get; init; }
    public required Func<EnbUpdateServer> Server { get; init; }
    /// <summary>Retail's client of this installation runs.</summary>
    public Func<bool> RetailRuns { get; init; } = static () => false;
    /// <summary>The free bytes of the disk that has a folder.</summary>
    public Func<string, long> Room { get; init; } = static folder =>
    {
        // A folder of another computer has no letter; what is full there says so while it is written.
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; }
        catch (ArgumentException) { return long.MaxValue; }
    };
    /// <summary>How long a client waits at its start for one that exchanges files.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>How long the server is asked for versions and lists while a login waits for it. Who does not want to log in yet costs nothing.</summary>
    public TimeSpan Check { get; init; } = TimeSpan.FromSeconds(8);
    public Func<DateTime> Now { get; init; } = static () => DateTime.UtcNow;
    /// <summary>The first piece of a client.exe that is not as Next needs it; null: it fits.</summary>
    public Func<string, string?> Missing { get; init; } = EnbClientPieces.Missing;
    public string KnownClient { get; init; } = EnbClientPieces.TracedSha256;
    /// <summary>Asked by a repair when it knows how many files are wrong and how many bytes they have; false: nothing is fetched. Null: all of them are.</summary>
    public Func<int, long, bool>? May { get; init; }
    /// <summary>The large files are fetched first, and not in the order of the list: so it can be said early how long all of it takes.</summary>
    public bool LargeFirst { get; init; }
    /// <summary>Other folders with this game: a file that is there as the list says is copied and not fetched. They are only read.</summary>
    public IReadOnlyList<string> Others { get; init; } = [];
    /// <summary>For tests: a file is about to take its place.</summary>
    public Action<string>? Placing { get; init; }

    /// <summary>A program "client" that lies in the game's folder; one whose place cannot be asked counts too.</summary>
    internal static bool IsRetailRunning(string game)
    {
        if (!OperatingSystem.IsWindows()) return false;
        bool runs = false;
        foreach (var process in Process.GetProcessesByName("client"))
            using (process)
                try { runs |= process.MainModule?.FileName is not { } file || file.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { runs |= ex is not InvalidOperationException; } // it has just ended
        return runs;
    }
}

/// <summary>The game's files are brought up to date by Next itself, as LaunchNet7 does it, on a thread of its own at the start of the client. The version and the list lie in the launcher's folder, where each finds the other's work. <para>What is old is said by the lists, as with the
/// launcher: a file whose line is another one than the last time is held against its new one, and written over when it is not that, whoever changed it. One whose line is the same stays as it is, also when the player changed it. A file that is missing or empty is fetched at any time. What the
/// launcher itself writes stays.</para> <para><see cref="Repair"/> is the launcher's "Reset Updates": the lists are fetched anew, and every file is held against its length and checksum, whatever was noted of it. Only what the launcher itself writes stays, which the launcher would write
/// over.</para> <para>Nothing is written into the place of a file. All that is new is fetched beside it and held against the list; when all of it is there, and nobody plays, each takes its place, the version last. Cut off before that end, also by the power, the next start puts back what was
/// there and begins again with what was fetched: so there is no half file, and no half update either.</para> <para>Whoever makes one of these reads the files of the game from then on: it is made before the first of them is read, waits as long as another client exchanges files, and puts right
/// what was cut off. <see cref="Loaded"/> says that he has read what a start reads; until then nothing is exchanged.</para></summary>
internal sealed class EnbGameUpdate : IDisposable
{
    internal const string Fetched = ".enbnext-new", Before = ".enbnext-old-";
    private const int Tries = 3;
    /// <summary>A file that is gone again so soon is not fetched another time.</summary>
    internal static readonly TimeSpan GoneAgain = TimeSpan.FromHours(1);
    // For what is written beside it: the list, folders, other programs.
    private const long Spare = 64 << 20;
    private static readonly string[] s_written = ["auth.ini", "rg_regdata.ini", "network.ini"], s_launcher = ["bin/cdata.dat", "database/GalaxyMap.dat"];

    private readonly EnbUpdatePlaces _places;
    private readonly Action<string> _log;
    private readonly EnbUpdateLocks _locks;
    private readonly EnbUpdateNotes _began;
    private readonly CancellationTokenSource _stop = new();
    private readonly string _versions;
    private Thread? _thread;
    private FileStream? _plays, _reads;
    // What this client has read was half an update.
    private bool _hasMix;
    // What was noted of an update that was cut off cannot be read: only the list of the server can say what is right now.
    private volatile bool _isUnknown;
    private const string Unknown = "An update of the game was cut off, and what EnbNext had noted of it cannot be read any more.";
    private volatile EnbUpdateResult? _result;
    private sealed record Questions(CancellationTokenSource Enough, long Since);
    private volatile Questions? _asks;
    private long _bytes, _bytesDone;
    private int _files, _filesDone;
    private volatile Work _doing;
    // What the thread does is a repair; and as long as the player may stop it, with what (under _locks).
    private volatile bool _repairs;
    private CancellationTokenSource? _cancel;

    /// <summary>Examines: a repair asks for the lists and holds every file against them.</summary>
    internal enum Work { Checks, Waits, Fetches, Places, Examines }

    /// <param name="log">From any thread.</param>
    public EnbGameUpdate(EnbUpdatePlaces places, Action<string> log)
    {
        (_places, _log) = (places, log);
        _locks = new EnbUpdateLocks(places.Own);
        BeginToRead();
        _began = Notes().Read(); // before any file of the game is read
        _versions = places.Launcher ?? places.Own;
    }

    private EnbOwnFile<EnbUpdateNotes> Notes() => new(Path.Combine(_places.Own, "updates.json"), static () => new(), _log, EnbUpdateJson.Default.Options);

    // One that cannot wait any longer, or cannot put right what was cut off, reads all the same: nobody logs in then, and it starts anew when it is put right.
    private void BeginToRead()
    {
        var since = Stopwatch.StartNew();
        try
        {
            while (true)
            {
                bool isLate = since.Elapsed >= _places.Patience;
                if (IsBroken && !isLate)
                {
                    using var update = _locks.TryUpdate();
                    using var alone = update is null ? null : _locks.TryAlone();
                    if (alone is not null) PutBack();
                }

                _reads = _locks.TryRead();
                _hasMix = _reads is null || IsBroken;
                if (!_hasMix || isLate || _isUnknown && _reads is not null) return; // waiting mends no journal
                Loaded();
                Thread.Sleep(20);
            }
        }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex))
        {
            _log("Updates: " + ex.Message);
            _hasMix = IsBroken;
            try { _reads ??= _locks.TryRead(); }
            catch (Exception again) when (EnbDisk.IsOfTheDisk(again)) { } // the same folder, and that is said
        }
    }

    /// <summary>The client has read what it reads at its start: its login screen is there.</summary>
    public void Loaded()
    {
        _reads?.Dispose();
        _reads = null;
    }

    /// <summary>Null as long as it is not over.</summary>
    public EnbUpdateResult? Result => _result;
    public Work Doing => _doing;
    /// <summary>False (--no-update): no server is asked. What was cut off is put right all the same, and nobody exchanges a file while this client plays.</summary>
    public bool AsksTheServer { get; set; } = true;
    public (int Done, int Of) Files => (Volatile.Read(ref _filesDone), Volatile.Read(ref _files));
    public (long Done, long Of) Bytes => (Interlocked.Read(ref _bytesDone), Interlocked.Read(ref _bytes));

    /// <summary>Also behind an update that failed ("Try again").</summary>
    public void Start()
    {
        if (_thread is { IsAlive: true }) return;
        Begin(null);
    }

    private void Begin(CancellationTokenSource? cancel)
    {
        _repairs = cancel is not null;
        _doing = Checking;
        _result = null;
        SetOut(0, 0);
        _thread = new Thread(() => Run(cancel)) { IsBackground = true, Name = "Game files", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    private Work Checking => _repairs ? Work.Examines : Work.Checks;

    /// <summary>What a start does of itself is over, and the server may be asked.</summary>
    public bool CanRepair => AsksTheServer && _result is { StartAnew: false };

    /// <summary>The player asks for it, at the login screen. Until it is over nobody logs in with this client, also when it has played before.</summary>
    /// <returns>False: it was not begun.</returns>
    public bool Repair()
    {
        // The result is there a moment before its thread is over.
        if (!CanRepair || _thread is { } last && !last.Join(100)) return false;
        var cancel = new CancellationTokenSource();
        lock (_locks)
        {
            _cancel = cancel;
            _plays?.Dispose();
            _plays = null;
        }
        Begin(cancel);
        return true;
    }

    /// <summary>As long as it still examines, or waits; from then on it goes to its end.</summary>
    public void CancelRepair()
    {
        lock (_locks) _ = _cancel?.CancelAsync();
    }

    private void Examined()
    {
        lock (_locks)
        {
            if (_cancel is { IsCancellationRequested: true }) throw new OperationCanceledException();
            _cancel = null;
        }
    }

    /// <summary>At the end of the client. What is not over by then is cut off, and the next start puts it right.</summary>
    public void End(TimeSpan limit)
    {
        _stop.Cancel();
        _thread?.Join(limit);
    }

    public void Dispose()
    {
        Loaded();
        _plays?.Dispose();
        _plays = null;
    }

    /// <summary>A login wants to begin: asked in each frame until it may. From then on this client plays, and nobody exchanges a file.</summary>
    public bool MayLogIn()
    {
        if (_plays is not null && !(_repairs && _result is null)) return true;
        if (_result is not { LetsIn: true })
        {
            // A server that takes the call and says nothing, or a letter now and then, keeps nobody out for longer.
            if (_asks is { } asks && Stopwatch.GetElapsedTime(asks.Since) >= _places.Check)
            {
                _asks = null;
                _ = asks.Enough.CancelAsync();
            }

            return false;
        }

        if (!Play()) return false;
        // Another client may have brought new files while this one stood at the login.
        var now = Notes().Read();
        if (now.Placed == _began.Placed && !_hasMix)
        {
            if (now.Data != _began.Data && _result is { ReadAgain: false } result) _result = result with { ReadAgain = true };
            return true;
        }

        _plays?.Dispose();
        _plays = null;
        _result = new(EnbUpdateEnd.Placed, StartAnew: true);
        return false;
    }

    /// <summary>For the way back to the server and all that must not wait: only for the moment in which files are exchanged.</summary>
    public bool Play()
    {
        lock (_locks)
        {
            if (_plays is not null) return true;
            try
            {
                if (_locks.TryPlay() is not { } mark) return false;
                if (!IsBroken)
                {
                    _plays = mark;
                    return true;
                }
                mark.Dispose();
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex))
            {
                _log("Updates: it cannot be said that this client plays: " + ex.Message);
                return true;
            }
        }
        PutRight();
        return false;
    }

    // Somebody was ended while he exchanged files. Whoever has the mark "playing" and sees none of the two knows that nobody does: that needs to be alone.
    /// <summary>A client is at it at this moment. For the words at the login alone.</summary>
    internal bool IsExchanged
    {
        get
        {
            try
            {
                using var update = _locks.TryUpdate();
                return update is null;
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { return false; }
        }
    }

    internal bool IsBroken => File.Exists(JournalPath) || File.Exists(PlacedPath);

    // A client that has looked already, or never looks, does that much; then it asks again whether it may play.
    private void PutRight()
    {
        if (_thread is { IsAlive: true }) return;
        _thread = new Thread(() =>
        {
            try
            {
                using var update = Mine(_stop.Token);
                using var alone = _locks.TryAlone();
                if (alone is null) return;
                PutBack();
                if (_isUnknown) _result = new(EnbUpdateEnd.Failed, Why: Unknown + " Look for updates once more: it is put right as soon as the update server answers.", Fault: EnbUpdateFault.Other);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { _result = OfTheDisk(ex); }
        }) { IsBackground = true, Name = "Game files" };
        _thread.Start();
    }

    /// <summary>The player has read that this version cannot be had with this Next.</summary>
    public void Told()
    {
        if (_result is not { End: EnbUpdateEnd.TooNew, Tell: true } result) return;
        _result = result with { Tell = false };
        Note(n => n with { Told = _tooNew });
    }

    private string? _tooNew;

    private bool Note(Func<EnbUpdateNotes, EnbUpdateNotes> change)
    {
        var notes = Notes();
        var before = notes.Read();
        for (int i = 0; i < Tries; i++) if (notes.Write(change(before))) return true;
        return false;
    }

    // ---- the thread

    private sealed class UpdateFailed(EnbUpdateFault fault, string why, string? file = null) : Exception(why)
    {
        public EnbUpdateFault Fault => fault;
        public string? File => file;
    }
    private sealed class UpdateHeld(string why) : Exception(why);

    private void Run(CancellationTokenSource? cancel)
    {
        EnbUpdateResult result;
        using var both = cancel is null ? null : CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, cancel.Token);
        try { result = Look(both?.Token ?? _stop.Token); }
        catch (OperationCanceledException) { result = new(cancel is null || _stop.IsCancellationRequested ? EnbUpdateEnd.Stopped : EnbUpdateEnd.Cancelled); }
        catch (UpdateFailed ex) { result = new(EnbUpdateEnd.Failed, Why: ex.Message, Fault: ex.Fault, File: ex.File); }
        catch (UpdateHeld ex) { result = new(EnbUpdateEnd.Held, Why: ex.Message); }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { result = OfTheDisk(ex); }
        catch (Exception ex)
        {
            // A fault of ours is no reason to keep anybody out of the game.
            _log("Updates: " + ex);
            result = cancel is null ? new(EnbUpdateEnd.Unreachable, Why: "EnbNext could not look for an update of the game.") : new(EnbUpdateEnd.Failed, Why: "EnbNext could not check the files of the game.", Fault: EnbUpdateFault.Other);
        }
        lock (_locks) if (cancel is not null) _cancel = null;
        _log($"Updates: {(cancel is null ? "" : $"the repair, {result.Repaired} files: ")}{result.End}{(result.Why is null ? "" : ", " + result.Why)}");
        _result = result;
    }

    // ERROR_HANDLE_DISK_FULL, ERROR_DISK_FULL, and ENOSPC on Linux.
    private EnbUpdateResult OfTheDisk(Exception ex)
    {
        _log("Updates: " + ex.Message);
        return ex switch
        {
            IOException held when EnbUpdateLocks.IsHeld(held) => new(EnbUpdateEnd.Held, Why: "Another program has a file of the game open."),
            IOException when (ex.HResult & 0xFFFF) is 39 or 112 or 28 => new(EnbUpdateEnd.Failed, Why: "The disk is full.", Fault: EnbUpdateFault.Space),
            UnauthorizedAccessException or System.Security.SecurityException => new(EnbUpdateEnd.Failed, Why: "EnbNext has no right to write into the folder of the game.", Fault: EnbUpdateFault.Rights),
            _ => new(EnbUpdateEnd.Failed, Why: "A file of the game could not be read or written.", Fault: EnbUpdateFault.Other),
        };
    }

    private EnbUpdateResult Look(CancellationToken stop)
    {
        bool repairs = _repairs;
        using var update = Mine(stop);
        bool isAlone;
        using (var alone = _locks.TryAlone())
        {
            isAlone = alone is not null;
            if (isAlone)
            {
                PutBack();
            }
            else if (repairs) return Others();
            else if (IsBroken) throw new UpdateFailed(EnbUpdateFault.Other, "Another client of the game is still open. Please close it.");
        }
        // Whoever had it before may have exchanged files that this client has read already.
        var notes = Notes().Read();
        bool unknown = _isUnknown;
        if (!unknown && !repairs && (notes.Placed != _began.Placed || _hasMix)) return new(EnbUpdateEnd.Placed, StartAnew: true);
        bool again = notes.Data != _began.Data;
        if (unknown)
        {
            // Nobody plays before every file is held against the server's list, as if there had been none before.
            if (!isAlone || _places.RetailRuns()) throw new UpdateFailed(EnbUpdateFault.Other, Unknown + " Please close the other clients of the game.");
            if (!AsksTheServer) throw new UpdateFailed(EnbUpdateFault.Other, Unknown + " Start EnbNext once with the updates on (without --no-update).");
        }
        if (!isAlone || !AsksTheServer || _places.RetailRuns()) return repairs ? Others() : Skip(again);
        // Every file is held against the server's list, whatever was there before.
        bool all = unknown || repairs;
        if (all) notes = notes with { Net7 = null, Theirs = [] };

        using var server = _places.Server();
        var questions = new Questions(new(), Stopwatch.GetTimestamp());
        server.Enough = questions.Enough.Token;
        if (!repairs) _asks = questions; // no login waits for it, and the player can stop it
        string version = Path.Combine(_versions, "Client-Version.txt"), listed = Path.Combine(_versions, "Client-FileList.txt");
        if (server.Version("Client", stop) is not { } said) return unknown ? throw new UpdateFailed(EnbUpdateFault.Line, Unknown + " The update server did not answer.") : new(EnbUpdateEnd.Unreachable, ReadAgain: again, Why: NoAnswer);
        string number = Name(said);
        bool isNew = all || !Same(said, Read(version));
        var had = !all && Read(listed) is { } old ? EnbUpdateFile.Parse(old) : null;
        byte[]? list = null;
        var files = had;
        if (isNew || had is null)
        {
            if (server.Files("Client", stop) is not { } got)
                return isNew && !repairs ? new(EnbUpdateEnd.Failed, ReadAgain: again, Why: "The server does not send the list of the new files.", Fault: EnbUpdateFault.Line) : new(EnbUpdateEnd.Unreachable, ReadAgain: again, Why: NoAnswer);
            (list, files) = got;
        }
        var plan = new List<Item>();
        if (repairs) SetOut(files!.Count + (_places.Launcher is null ? 0 : s_launcher.Length), files.Sum(static f => f.Length));
        Plan(files!, had, notes, plan, stop);
        var (launcher, net7, theirs) = PlanLauncher(server, notes, plan, stop);
        _asks = null;
        int repaired = 0;
        if (repairs)
        {
            if (!launcher && _places.Launcher is not null) return new(EnbUpdateEnd.Unreachable, ReadAgain: again, Why: NoAnswer);
            Examined();
            if (_places.May is not null) plan.RemoveAll(static i => i.File.IsPage); // nobody needs one, and it may be that the server has none that is right
            repaired = plan.Count;
            if (repaired > 0) _log($"Updates: {repaired} files are not as in the list: {string.Join(", ", plan.Take(20).Select(static i => i.File.Path))}{(repaired > 20 ? ", ..." : "")}");
            if (repaired > 0 && _places.May?.Invoke(repaired, plan.Sum(static i => i.File.Length)) == false) return new(EnbUpdateEnd.Cancelled, ReadAgain: again, Repaired: repaired);
        }
        if (plan.Count > 0)
        {
            if (Fetch(server, plan, number, notes, stop) is { } not) return not with { ReadAgain = again };
            if (repairs) repaired = plan.Count;
        }

        if (plan.Count > 0)
        {
            _doing = Work.Places;
            using var nobodyReads = WhenAllHaveRead(stop);
            using var alone = _locks.TryAlone();
            if (alone is null || _places.RetailRuns())
            {
                alone?.Dispose();
                return unknown ? throw new UpdateFailed(EnbUpdateFault.Other, Unknown + " Please close the other clients of the game.") : repairs ? Others() : Skip(again);
            }
            stop.ThrowIfCancellationRequested();
            // Behind everything, so that a start that is cut off finds the old ones: the list, and the version last.
            if (list is not null)
            {
                plan.Add(Text(listed, list));
                plan.Add(Text(version, said));
            }
            // Behind an unknown one whoever read files before may have read old ones, whatever is missing now.
            bool ofGame = unknown || plan.Exists(static i => i.IsRead), ofLauncher = unknown || plan.Exists(static i => i.List == "Net7");
            string[] gone = [.. plan.Where(static i => i.IsGone).Select(static i => i.File.Path)];
            if (unknown)
            {
                KeepUnknown();
                // The exchange has a journal of its own, which goes when it fails: the sign that files are mixed stands under the other name until one has succeeded.
                if (File.Exists(JournalPath)) Move(JournalPath, PlacedPath);
            }
            if (Exchange(plan, new(Guid.NewGuid().ToString("N")[..8], net7, theirs, ofGame, ofLauncher, [.. plan.Select(static i => i.Target)], [.. plan.Where(static i => !File.Exists(i.Target)).Select(static i => i.Target)])) is { } fault) return fault with { ReadAgain = again };
            _isUnknown = false;
            if (gone.Length > 0) Note(n => n with { Given = [.. GivenOf(n), .. gone], GivenAt = _places.Now().Ticks });
            Sweep(files!);
            return new(EnbUpdateEnd.Placed, ofGame, again || ofLauncher, Repaired: repaired);
        }
        // The launcher then finds that there is nothing to do.
        if (list is not null)
        {
            try
            {
                foreach (var item in new[] { Text(listed, list), Text(version, said) }) Move(item.New, item.Target);
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { _log("Updates: the version could not be written: " + ex.Message); }
        }
        if (unknown)
        {
            // All of them are those of the list. What this client and the others have read may be older.
            KeepUnknown();
            if (!Note(n => n with { Net7 = net7 ?? n.Net7, Theirs = theirs ?? n.Theirs, Placed = n.Placed + 1, Data = n.Data + 1 })) throw new IOException("What the other clients have to know could not be written.");
            File.Delete(JournalPath);
            File.Delete(PlacedPath);
            _isUnknown = false;
            return new(EnbUpdateEnd.Placed, StartAnew: true, ReadAgain: true);
        }
        if (launcher) Note(n => n with { Net7 = net7 ?? n.Net7, Theirs = theirs ?? n.Theirs });
        return new(EnbUpdateEnd.Nothing, ReadAgain: again);
    }

    private static EnbUpdateResult Others() => new(EnbUpdateEnd.Held, Why: "Another client is still open.", Fault: EnbUpdateFault.Plays);

    internal const string NoAnswer = "The update server did not answer. Nothing was changed.";

    private FileStream Mine(CancellationToken stop)
    {
        while (true)
        {
            if (_locks.TryUpdate() is { } mine)
            {
                _doing = Checking;
                return mine;
            }
            _doing = Work.Waits;
            stop.WaitHandle.WaitOne(50);
            stop.ThrowIfCancellationRequested();
        }
    }

    // His own client is one of them.
    private FileStream WhenAllHaveRead(CancellationToken stop)
    {
        while (true)
        {
            if (_locks.TryExchange() is { } mine) return mine;
            stop.WaitHandle.WaitOne(20);
            stop.ThrowIfCancellationRequested();
        }
    }

    // From now on it plays: the next one that starts skips too.
    private EnbUpdateResult Skip(bool again)
    {
        while (!Play())
        {
            _stop.Token.WaitHandle.WaitOne(20);
            _stop.Token.ThrowIfCancellationRequested();
        }
        return new(EnbUpdateEnd.Skipped, ReadAgain: again);
    }

    // ---- what is old

    /// <param name="List">"Client" or "Net7"; null: written by us.</param>
    /// <param name="IsGone">Its line is the same as before, and it is not there any more.</param>
    private sealed record Item(string Target, EnbUpdateFile File, string? List, bool IsGone = false)
    {
        public string New => Target + Fetched;
        public bool IsClient => List == "Client" && File.Path.Equals("release/client.exe", StringComparison.OrdinalIgnoreCase);
        /// <summary>The client reads such files once, at its start.</summary>
        public bool IsRead => List == "Client" && (File.Path.StartsWith("Data/", StringComparison.OrdinalIgnoreCase) || File.Path.StartsWith("release/", StringComparison.OrdinalIgnoreCase));
    }

    // auth.ini, rg_regdata.ini and network.ini, in which the launcher writes the server's name at each "Play", and its copies of them.
    internal static bool IsWritten(string path)
    {
        string name = Path.GetFileName(path);
        if (name.EndsWith(".orig", StringComparison.OrdinalIgnoreCase)) name = name[..^5];
        return s_written.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    private void Plan(List<EnbUpdateFile> files, List<EnbUpdateFile>? had, EnbUpdateNotes notes, List<Item> plan, CancellationToken stop)
    {
        var before = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        if (had is not null) foreach (var file in had) before[file.Path] = file.Crc;
        string[] given = GivenOf(notes);
        long bytes = 0;
        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            stop.ThrowIfCancellationRequested();
            if (_repairs) SetDone(i, bytes);
            bytes += file.Length;
            string target = EnbPathCase.Resolve(Path.Combine(_places.Game, file.Path));
            var there = new FileInfo(target);
            bool isMissing = !there.Exists || there.Length == 0 && file.Length > 0;
            bool isOther = !before.TryGetValue(file.Path, out uint crc) || crc != file.Crc;
            if (isMissing && !isOther && given.Contains(file.Path, StringComparer.OrdinalIgnoreCase))
            {
                _log($"Updates: {file.Path} was fetched and is gone again: it stays away for now. A program that looks for viruses may take it.");
                continue;
            }

            // What the player changed stays as long as its line is the same.
            if (!isMissing && (IsWritten(file.Path) || !isOther || there.Length == file.Length && CrcOf(target, stop) == file.Crc)) continue;
            plan.Add(new(Below(_places.Game, file.Path), file, "Client", isMissing && !isOther));
        }
        if (_repairs) SetDone(files.Count, bytes);
    }

    // All of the last hour, and not only those of the last time: two that go by turns would do the same as one.
    private string[] GivenOf(EnbUpdateNotes notes)
    {
        long since = _places.Now().Ticks - notes.GivenAt;
        return notes.Given is { } given && since >= 0 && since < GoneAgain.Ticks ? given : [];
    }

    // True: the launcher's list is another one than Next saw last. No answer here is no reason for anything.
    private (bool Looked, string? Version, uint[]? Theirs) PlanLauncher(EnbUpdateServer server, EnbUpdateNotes notes, List<Item> plan, CancellationToken stop)
    {
        if (_places.Launcher is not { } folder || server.Version("Net7", stop) is not { } said) return default;
        string number = Name(said);
        bool hasBoth = Array.TrueForAll(s_launcher, p => new FileInfo(EnbPathCase.Resolve(Path.Combine(folder, p))) is { Exists: true, Length: > 0 });
        if (number == notes.Net7 && hasBoth || server.Files("Net7", stop) is not { } got) return default;
        var theirs = new List<uint>();
        uint[] before = notes.Theirs ?? (Read(Path.Combine(folder, "Net7-FileList.txt")) is { } text && EnbUpdateFile.Parse(text) is { } last ? [.. last.Where(static f => s_launcher.Contains(f.Path, StringComparer.OrdinalIgnoreCase)).Select(static f => f.Crc)] : []);
        foreach (var file in got.Files)
        {
            if (!s_launcher.Contains(file.Path, StringComparer.OrdinalIgnoreCase)) continue;
            theirs.Add(file.Crc);
            if (_repairs) Interlocked.Increment(ref _filesDone);
            string target = Below(folder, file.Path);
            var there = new FileInfo(target);
            if (!there.Exists || there.Length == 0 && file.Length > 0 || !before.Contains(file.Crc) && (there.Length != file.Length || CrcOf(target, stop) != file.Crc)) plan.Add(new(target, file, "Net7"));
        }
        return (true, number, [.. theirs]);
    }

    // The path was looked at when the list was read; here that no link on the way leads out of the folder.
    private static string Below(string folder, string path)
    {
        string root = Path.GetFullPath(folder), at = root;
        foreach (string part in path.Split('/'))
        {
            at = EnbPathCase.Resolve(Path.Combine(at, part));
            if (new FileInfo(at) is { Exists: true, LinkTarget: not null } || new DirectoryInfo(at) is { Exists: true, LinkTarget: not null }) throw new UpdateHeld($"{at} is a link to another place, where Next does not write.");
        }
        return at;
    }

    // ---- fetching

    // Null: all of it is there. A page that the server has not as its list says goes out of the plan, for the game needs none; anything else of that kind ends it, for nothing is put in place by halves.
    private EnbUpdateResult? Fetch(EnbUpdateServer server, List<Item> plan, string number, EnbUpdateNotes notes, CancellationToken stop)
    {
        SetOut(plan.Count, plan.Sum(static i => i.File.Length));
        if (_repairs && !_places.LargeFirst) _doing = Work.Fetches; // it can be stopped no more. The installer can, and reckons from here how long it takes
        var missing = new List<Item>();
        foreach (var item in plan)
            if (IsWhole(item, stop)) Count(item.File.Length);
            else missing.Add(item);
        foreach (var disk in missing.GroupBy(static i => Path.GetPathRoot(i.Target), StringComparer.OrdinalIgnoreCase))
        {
            long needs = disk.Sum(static i => i.File.Length) + Spare, has = _places.Room(disk.First().Target);
            if (has < needs) throw new UpdateFailed(EnbUpdateFault.Space, $"There is not enough room: {(_repairs ? "the repair" : "the update")} needs {needs >> 20} megabytes on {disk.Key}, and {has >> 20} are free.");
        }
        if (_places.Others.Count > 0 && missing.RemoveAll(i => TakesFromOthers(i, stop)) is > 0 and var taken) _log($"Updates: {taken} files are taken from {string.Join(", ", _places.Others)}.");
        _doing = Work.Fetches;
        foreach (var item in _places.LargeFirst ? missing.OrderByDescending(static i => i.File.Length) : missing.AsEnumerable())
        {
            (string Why, bool IsWrong)? why = null;
            for (int i = 0; i < Tries; i++)
            {
                if (i > 0) stop.WaitHandle.WaitOne(500 * i);
                stop.ThrowIfCancellationRequested();
                long came = 0;
                Directory.CreateDirectory(Path.GetDirectoryName(item.Target)!);
                using (var into = new FileStream(item.New, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    why = server.Fetch(item.List!, item.File, into, n =>
                    {
                        came += n;
                        Interlocked.Add(ref _bytesDone, n);
                    }, stop);
                    if (why is null) into.Flush(true);
                }
                if (why is null)
                {
                    Interlocked.Add(ref _bytesDone, item.File.Length - came); // what was taken out of it does not count
                    break;
                }

                Interlocked.Add(ref _bytesDone, -came);
                _log($"Updates: {item.File.Path}: {why.Value.Why}");
            }
            if (why is var (text, isWrong))
            {
                string name = Path.GetFileName(item.File.Path);
                // One that has something else for everything has no files at the moment.
                if (!isWrong || server.Version("Client", stop) is null) throw new UpdateFailed(EnbUpdateFault.Line, $"{name} could not be fetched. {text}");
                if (!item.File.IsPage) throw new UpdateFailed(EnbUpdateFault.Wrong, $"{name} is not right at the server. {text}", name);
                _log($"Updates: {item.File.Path} is not right at the server, and stays as it is.");
                File.Delete(item.New);
                plan.Remove(item);
                Interlocked.Add(ref _bytesDone, item.File.Length);
            }
            Interlocked.Increment(ref _filesDone);
        }
        if (plan.Find(static i => i.IsClient) is not { } client) return null;
        string hash;
        using (var file = File.OpenRead(client.New)) hash = Convert.ToHexStringLower(SHA256.HashData(file));
        if (hash == _places.KnownClient || _places.Missing(client.New) is not { } piece) return null;
        _log($"Updates: the client.exe of version {number} does not fit: {piece}.");
        _tooNew = number;
        return new(EnbUpdateEnd.TooNew, Tell: _repairs || notes.Told != number);
    }

    private void SetOut(int files, long bytes)
    {
        SetDone(0, 0);
        Volatile.Write(ref _files, files);
        Interlocked.Exchange(ref _bytes, bytes);
    }

    private void SetDone(int files, long bytes)
    {
        Volatile.Write(ref _filesDone, files);
        Interlocked.Exchange(ref _bytesDone, bytes);
    }

    private void Count(long bytes)
    {
        Interlocked.Add(ref _bytesDone, bytes);
        Interlocked.Increment(ref _filesDone);
    }

    private bool TakesFromOthers(Item item, CancellationToken stop)
    {
        if (item.List != "Client") return false;
        foreach (string folder in _places.Others)
            try
            {
                var there = new FileInfo(EnbPathCase.Resolve(Path.Combine(folder, item.File.Path)));
                if (!there.Exists || there.Length != item.File.Length || CrcOf(there.FullName, stop) != item.File.Crc) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(item.Target)!);
                using (var from = new FileStream(there.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var into = new FileStream(item.New, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    from.CopyTo(into);
                    into.Flush(true);
                }

                if (!IsWhole(item, stop)) continue; // it was written to meanwhile
                Count(item.File.Length);
                return true;
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { _log($"Updates: {item.File.Path} is not taken from {folder}: {ex.Message}"); }
        return false;
    }

    private static bool IsWhole(Item item, CancellationToken stop) => new FileInfo(item.New) is { Exists: true } there && there.Length == item.File.Length && CrcOf(item.New, stop) == item.File.Crc;

    private static uint CrcOf(string path, CancellationToken stop)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        var bytes = new byte[1 << 18];
        uint crc = 0;
        for (int n; (n = file.Read(bytes)) > 0;)
        {
            stop.ThrowIfCancellationRequested();
            crc = EnbUpdateFile.CrcOf(bytes.AsSpan(0, n), crc);
        }
        return crc;
    }

    // ---- putting in place. Only for the one who is alone

    private static Item Text(string target, byte[] text)
    {
        var item = new Item(target, new(Path.GetFileName(target), EnbUpdateFile.CrcOf(text), text.Length), null);
        Write(item.New, text);
        return item;
    }

    private static void Write(string path, byte[] text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(text);
        file.Flush(true);
    }

    // An exchange. As "placing.txt" it goes on, or was cut off: whoever finds it puts back what was there. As "placed.txt" the new files count, and the notes have to say so before anybody plays.
    // Its number stands in the names of the old files, so the ones of two updates are never taken for each other.
    /// <param name="New">Those of the targets that were not there before.</param>
    internal sealed record Exchanged(string Own, string? Net7, uint[]? Theirs, bool OfGame, bool OfLauncher, string[] Targets, string[] New)
    {
        public string OldOf(string target) => target + Before + Own;
    }

    private string JournalPath => Path.Combine(_places.Own, "placing.txt");
    private string PlacedPath => Path.Combine(_places.Own, "placed.txt");
    // Old files that nobody needs, one a line.
    private string OldPath => Path.Combine(_places.Own, "old.txt");

    private sealed class UnknownExchange(string path) : IOException($"What is noted of an update that was cut off, {path}, cannot be read.");

    // One that cannot be understood is a fault of the disk, for it is written whole or not at all: nobody can say then what was there before (Look asks the server's list).
    private static Exchanged? ExchangeIn(string path)
    {
        if (Read(path) is not { } text) return null;
        try
        {
            if (System.Text.Json.JsonSerializer.Deserialize(text, EnbUpdateJson.Default.Exchanged) is { Own: not null, Targets: not null, New: not null } exchange) return exchange;
        }
        catch (System.Text.Json.JsonException) { }
        throw new UnknownExchange(path);
    }

    // All or nothing: from the moment the journal has its other name the new files count. Null: all; else why nothing.
    private EnbUpdateResult? Exchange(List<Item> plan, Exchanged exchange)
    {
        // What has to be written behind the exchange must find room, also when the disk of Next's own folder gets full meanwhile: until it is written nobody plays.
        try { Write(ReservePath, RandomNumberGenerator.GetBytes(Reserve)); }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex))
        {
            LetReserveGo();
            return OfTheDisk(ex);
        }
        EnbWholeFile.Replace(JournalPath, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(exchange, EnbUpdateJson.Default.Exchanged));
        try
        {
            foreach (var item in plan)
            {
                _places.Placing?.Invoke(item.Target);
                if (File.Exists(item.Target)) Move(item.Target, exchange.OldOf(item.Target));
                Move(item.New, item.Target);
            }
            _places.Placing?.Invoke(PlacedPath);
            Move(JournalPath, PlacedPath);
        }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex))
        {
            _log("Updates: nothing is replaced.");
            LetReserveGo();
            Restore();
            return OfTheDisk(ex);
        }
        _places.Placing?.Invoke(OldPath);
        try { Settle(); }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { _log("Updates: what was exchanged is noted later: " + ex.Message); } // until then nobody plays
        return null;
    }

    // A scanner has a new file for a moment; the launcher, or an editor, has one for longer.
    private static void Move(string from, string to)
    {
        for (int i = 0; ; i++)
            try
            {
                File.Move(from, to, true);
                return;
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex) && i < 20) { Thread.Sleep(25); }
    }

    // For the one who has "update" and is alone.
    private void PutBack()
    {
        LetReserveGo();
        try
        {
            if (Restore()) _log("Updates: the last one was cut off while its files were put in place; what was there before is back.");
            Settle();
            _isUnknown = false;
        }
        catch (UnknownExchange ex)
        {
            if (!_isUnknown) _log("Updates: " + ex.Message);
            _isUnknown = true;
        }
    }

    private const int Reserve = 1 << 20;
    private string ReservePath => Path.Combine(_places.Own, "room.tmp");
    private void LetReserveGo()
    {
        try { File.Delete(ReservePath); }
        catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { }
    }

    // Perhaps somebody can still make something of it.
    private void KeepUnknown()
    {
        foreach (string path in new[] { JournalPath, PlacedPath }) if (File.Exists(path)) File.Copy(path, path + EnbWholeFile.Damaged, true);
        _log($"Updates: every file is held against the server's list. Files of before whose names end with {Before}(number) may lie beside their places in the folder of the game.");
    }

    // True: an exchange had not come to its end, and all is as it was before it. What was fetched stays beside its place. Nothing is deleted here.
    private bool Restore()
    {
        if (ExchangeIn(JournalPath) is not { } exchange) return false;
        foreach (string target in exchange.Targets.Reverse())
        {
            string old = exchange.OldOf(target);
            bool isOld = File.Exists(old);
            // Exchanged, or one that was not there before; else it was not reached, and it is the old one, also when its new one is gone from beside it (a scanner took it).
            if (File.Exists(target) && (isOld || exchange.New.Contains(target) && !File.Exists(target + Fetched))) Move(target, target + Fetched);
            if (isOld) Move(old, target);
        }
        File.Delete(JournalPath);
        return true;
    }

    // Behind an exchange that came to its end: the notes, then the old files. Cut off anywhere it is done once more; one that is still open somewhere goes another time.
    private void Settle()
    {
        LetReserveGo();
        var old = new List<string>(Read(OldPath) is { } text ? Lines(text) : []);
        if (ExchangeIn(PlacedPath) is { } exchange)
        {
            foreach (string target in exchange.Targets)
                if (exchange.OldOf(target) is var one && File.Exists(one) && !old.Contains(one)) old.Add(one);
            EnbWholeFile.Replace(OldPath, System.Text.Encoding.UTF8.GetBytes(string.Join('\n', old)));
            if (!Note(n => n with { Net7 = exchange.Net7 ?? n.Net7, Theirs = exchange.Theirs ?? n.Theirs, Placed = n.Placed + (exchange.OfGame ? 1 : 0), Data = n.Data + (exchange.OfLauncher ? 1 : 0) })) throw new IOException("What the other clients have to know could not be written.");
            File.Delete(PlacedPath);
        }

        if (old.Count == 0) return;
        var left = new List<string>();
        foreach (string file in old)
            try
            {
                if (!File.Exists(file)) continue;
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { left.Add(file); }
        if (left.Count == 0) File.Delete(OldPath);
        else if (left.Count < old.Count) EnbWholeFile.Replace(OldPath, System.Text.Encoding.UTF8.GetBytes(string.Join('\n', left)));
    }

    private static string[] Lines(byte[] text) => System.Text.Encoding.UTF8.GetString(text).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    // What was fetched for an update that another one has overtaken.
    private void Sweep(List<EnbUpdateFile> files)
    {
        foreach (var file in files)
            try { File.Delete(EnbPathCase.Resolve(Path.Combine(_places.Game, file.Path)) + Fetched); }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { }
    }

    // ---- versions

    private static byte[]? Read(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    // Letter for letter but for upper and lower case, as the launcher: an older number is another one too.
    private static bool Same(byte[] a, byte[]? b) => b is not null && System.Text.Encoding.Latin1.GetString(a).Equals(System.Text.Encoding.Latin1.GetString(b), StringComparison.OrdinalIgnoreCase);
    private static string Name(byte[] version) => System.Text.Encoding.Latin1.GetString(version).Trim();
}

[System.Text.Json.Serialization.JsonSerializable(typeof(EnbUpdateNotes))]
[System.Text.Json.Serialization.JsonSerializable(typeof(EnbGameUpdate.Exchanged))]
internal sealed partial class EnbUpdateJson : System.Text.Json.Serialization.JsonSerializerContext;
