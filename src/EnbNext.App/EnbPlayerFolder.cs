using System.Security.Cryptography;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>The files the client keeps for the player (options, keys, shortcuts, chat, notes, cameras, the log, the name of the last login), where retail has them: data/client/output of the installation. Retail and Next share them: what is changed in the one is there in
/// the other. So a file is retail's own, to the letter: nothing stands in it, or beside it, that retail does not write itself; what only Next has goes to Next's own settings. <para>Retail writes such a file in place, and lets nobody else open it meanwhile. Here a file is
/// written beside it and takes its place, so nobody ever sees half a one. One that is empty or has only zeros (what a lost write leaves) counts as not there.</para> <para>One that another program holds (retail that writes, a backup, a scanner) is waited for, long at the
/// start of the client, shortly in play; what the client goes on without is marked as never read, for as long as it runs, and is never written as a whole: only what is no longer as the client began goes into the file (<see cref="BeganWith"/>); where nobody knows how it
/// began, what the file has stays. A write that cannot be done is tried again until the end of the client.</para> <para>Several clients at once, retail among them: a write goes on top of what another one wrote since this one read the file (<see cref="EnbIniMerge"/>).
/// Retail itself does not do so: it writes all it has in memory. The options, the keys and the shortcuts gain less by it: the ported code reads their file anew right before each write, as retail's does, and then puts in all it has; so of a value that both have the last
/// one who writes wins, and only what this client does not have stays. The game does not wait for the disk: until a write is there, or when it cannot be done, this client reads its own from memory.</para></summary>
internal sealed class EnbPlayerFolder : IEnbFileFactory
{
    // Ours alone: the clean-up must find no file of anybody else.
    private const string Unfinished = ".enbnext-tmp";
    private const int Tries = 20;
    private static readonly TimeSpan LongAgo = TimeSpan.FromDays(1), AtStart = TimeSpan.FromSeconds(5), InPlay = TimeSpan.FromMilliseconds(40), Again = TimeSpan.FromSeconds(2), OtherClients = TimeSpan.FromSeconds(1);
    internal static readonly TimeSpan ClockStep = TimeSpan.FromMilliseconds(50);

    internal enum Found { Nothing, Whole, Held }
    private enum Basis
    {
        /// <summary>What the client read, or wrote last.</summary>
        Read,
        /// <summary>It had the installation's.</summary>
        Installation,
        /// <summary>It never looked: what it writes is all it wants to change.</summary>
        Unasked,
        /// <summary>The file was there and could not be read: what it writes is mostly what it began with instead. It may have read the file since (the port does so before each write), but what it has in memory is not from there.</summary>
        NeverRead,
    }
    private static int s_writes;

    /// <summary>What this client changed: the bytes, and what they were made from.</summary>
    private sealed record Change(byte[] Bytes, byte[]? From, Basis Basis);

    private readonly IEnbFileFactory _installation;
    private readonly Action<Action> _post;
    private readonly string _mutex;
    private readonly object _gate = new();
    // One write at a time, of the writer's thread or of the end of the client: the later value is the one that stays. Taken before _gate, never in it.
    private readonly object _writing = new();
    // What the disk does not have yet.
    private readonly Dictionary<string, Change> _waiting = new(StringComparer.OrdinalIgnoreCase);
    // What the client read or wrote last; null: the installation's.
    private readonly Dictionary<string, byte[]?> _known = new(StringComparer.OrdinalIgnoreCase);
    // What the client had in memory instead of a file that was never read, as it would write it; then what it wrote last.
    private readonly Dictionary<string, byte[]> _began = new(StringComparer.OrdinalIgnoreCase);
    // What a file had, and its date and size then: as long as those stay it is not opened again.
    private readonly Dictionary<string, ((DateTime, long) Stamp, byte[]? Bytes)> _seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _neverRead = new(StringComparer.OrdinalIgnoreCase), _told = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<Action> _later;
    private volatile bool _inPlay;

    /// <summary>A file that could not be read or written now: its name and why, once until it goes again. From any thread.</summary>
    public Action<string, Exception>? Failed { get; init; }

    public string Directory { get; }

    /// <summary>For tests: a file here was opened to be read.</summary>
    internal Action<string>? Opened { get; set; }
    /// <summary>For tests: a write is on the disk, beside the file.</summary>
    internal Action<string>? Written { get; set; }
    /// <summary>For tests: a write is ready and has not taken the place of the file yet.</summary>
    internal Action<string>? Replacing { get; set; }

    /// <param name="directory">EnbInstalledAssetPaths.ClientOutputDirectory. Made with the first write.</param>
    /// <param name="installation">Where a file is read from that is not here: the game's defaults.</param>
    /// <param name="post">Runs a write, in the order they come; by default on the thread for files (EnbFileWriteQueue), which the end of the process waits for.</param>
    /// <param name="later">Runs it some seconds later, on any thread; by default a timer.</param>
    public EnbPlayerFolder(string directory, IEnbFileFactory installation, Action<Action>? post = null, Action<Action>? later = null)
    {
        Directory = Path.GetFullPath(directory);
        _installation = installation;
        _post = post ?? EnbFileWriteQueue.Post;
        _later = later ?? (static work => _ = Task.Delay(Again).ContinueWith(_ => work(), TaskScheduler.Default));
        _mutex = "EnbNext-player-" + Hash(Directory);       // all clients of the player
        CleanUp();
    }

    internal static string Hash(string path)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)), 0, 4);

    /// <summary>Whether it is the name of a file and no more: only such a one is ever kept here.</summary>
    internal static bool IsPlain(string name) => name.Length > 0 && name.AsSpan().IndexOfAny("/\\:*?\"<>|") < 0 && name.AsSpan().Trim(". ").Length == name.Length;

    // The name as the client gives it, which is retail's; where capitals make another file, the one that is there.
    private string PathOf(string name) => Path.Combine(Directory, OperatingSystem.IsWindows() ? name : NameThere(name));

    private string NameThere(string name)
    {
        try
        {
            foreach (string path in System.IO.Directory.EnumerateFiles(Directory))
                if (name.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) return Path.GetFileName(path);
        }
        catch (Exception ex) when (IsOfTheDisk(ex)) { }
        return name;
    }

    /// <summary>For what is read: the player's own file, or null, and then the installation's is read.</summary>
    internal IEnbFileClass? Find(string name)
    {
        if (!IsPlain(name)) return null;
        var own = Own(name);
        lock (_gate) _known[name] = own;
        return own is null ? null : new EnbBytesFile(name, own, null);
    }

    /// <summary>For what the port writes (EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles). A name with a folder in it cannot be opened: nothing goes anywhere else.</summary>
    public IEnbFileClass? GetFile(string name)
    {
        if (!IsPlain(name)) return new EnbBytesFile(name, null, null);
        return new EnbBytesFile(name, null, Write, read => { lock (_gate) _known[name] = read; }, () => Own(name));
    }

    public void ReturnFile(IEnbFileClass file) => file.Close();

    /// <summary>The window is there: from now on a file that is held keeps a frame only for a moment.</summary>
    public void WindowIsThere() => _inPlay = true;

    /// <summary>Behind the reading of a file into something that writes all it has (the options): when the file could not be read, this is what the client begins with, its defaults or the installation's. Else nothing is done.</summary>
    /// <param name="save">Writes it as it will be written later.</param>
    public void BeganWith(string name, Action<IEnbFileFactory> save)
    {
        lock (_gate) if (!_neverRead.Contains(name)) return;
        var copy = new Copy();
        save(copy);
        if (copy.Bytes is { } bytes) lock (_gate) _began[name] = bytes;
    }

    private sealed class Copy : IEnbFileFactory
    {
        public byte[]? Bytes;
        public IEnbFileClass? GetFile(string name) => new EnbBytesFile(name, null, (_, bytes) => Bytes = bytes);
        public void ReturnFile(IEnbFileClass file) => file.Close();
    }

    /// <summary>What this client sees: what still waits, else what is on the disk; null: the installation's.</summary>
    internal byte[]? Own(string name)
    {
        lock (_gate) if (_waiting.TryGetValue(name, out var waiting)) return waiting.Bytes;
        bool held = !LookOnce(name, PathOf(name), _inPlay ? InPlay : AtStart, out byte[]? bytes, out var why);
        lock (_gate)
        {
            if (held)
            {
                // What the client has had of it is better than nothing.
                if (_known.TryGetValue(name, out byte[]? had) && had is not null) return had;
                _neverRead.Add(name);
            }
        }
        if (held) Tell(name, why!);
        return bytes;
    }

    /// <summary>What this client sees, for one who must know whether there is a file: one that is held, and of which the client never had anything, throws instead of being none. null: there is none.</summary>
    /// <param name="late">It could not be read before and is read now: from here on it counts as any other file, so what the client has in memory instead has to be read again.</param>
    internal byte[]? OwnOrHeld(string name, out bool late)
    {
        late = false;
        bool never;
        lock (_gate)
        {
            never = _neverRead.Contains(name);
            if (_waiting.TryGetValue(name, out var waiting))
                return never ? throw new IOException(name + " could not be read yet.") : waiting.Bytes;
        }
        if (!never)
        {
            byte[]? own = Own(name);
            lock (_gate) if (!_neverRead.Contains(name)) return own;
            throw new IOException(name + " is held by another program.");
        }
        if (!LookOnce(name, PathOf(name), _inPlay ? InPlay : AtStart, out byte[]? bytes, out var why)) throw new IOException(name + " is held by another program.", why);
        lock (_gate)
        {
            _neverRead.Remove(name);
            _known[name] = bytes;
        }
        late = true;
        return bytes;
    }

    // Retail's save asks for the file anew at each piece it writes, and goes on when it is refused: what it wrote until then is not in the file (009C8BD0, 009C8C70, 009E6510). So the file is opened as seldom as can be: once for each change.
    // The question for its date and size keeps nobody out.
    // False: held. No bytes: nothing is there, or nothing whole.
    private bool LookOnce(string name, string path, TimeSpan patience, out byte[]? bytes, out Exception? why)
    {
        why = null;
        var stamp = Stamp(path);
        lock (_gate)
            if (_seen.TryGetValue(name, out var seen) && seen.Stamp == stamp)
            {
                bytes = seen.Bytes;
                return true;
            }
        var asked = DateTime.UtcNow;
        if (Look(path, patience, out bytes, out why, Opened) == Found.Held) return false;
        // The clock of the files goes in steps: one that was written just now can be written once more and have the same date.
        if (stamp != default && asked - stamp.Item1 > ClockStep)
            lock (_gate) _seen[name] = (stamp, bytes);
        return true;
    }

    // Bytes only of a whole one. Open for no longer than the reading takes: retail cannot write while anybody has the file open.
    internal static Found Look(string path, TimeSpan patience, out byte[]? bytes, out Exception? why, Action<string>? opened = null)
    {
        bytes = null;
        why = null;
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                byte[] all;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    opened?.Invoke(path);
                    all = new byte[file.Length];
                    file.ReadExactly(all);
                }
                if (all.AsSpan().IndexOfAnyExcept((byte)0) < 0) return Found.Nothing;
                bytes = all;
                return Found.Whole;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return Found.Nothing; }
            catch (Exception ex) when (IsOfTheDisk(ex)) { why = ex; }
            if (since.Elapsed >= patience) return Found.Held;
            Thread.Sleep(5);
        }
    }

    private void Tell(string name, Exception why)
    {
        lock (_gate) if (!_told.Add(name)) return;
        Failed?.Invoke(name, why);
    }

    internal static readonly TimeSpan Scanned = TimeSpan.FromMilliseconds(200);

    /// <summary>A scanner opens each new file as soon as it is closed. It would have it open behind the move too, and retail, which lets nobody else open a file it writes, would be refused as long (measured: up to 17 ms; behind this wait one).</summary>
    internal static void UntilFree(string path, TimeSpan patience)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (true)
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return;
            }
            catch (Exception ex) when (IsOfTheDisk(ex))
            {
                if (since.Elapsed >= patience) return; // the move goes all the same
                Thread.Sleep(1);
            }
    }

    internal static bool IsOfTheDisk(Exception ex) => ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;

    /// <summary>The whole file as this client wants it: only what it changes goes in.</summary>
    internal void Write(string name, byte[] bytes)
    {
        if (bytes.Length == 0) return;      // opened, and nothing written
        lock (_gate)
        {
            // On top of a change that waits it is one change with that.
            if (_waiting.TryGetValue(name, out var before)) _waiting[name] = before with { Bytes = bytes };
            else if (_neverRead.Contains(name)) _waiting[name] = new(bytes, _began.GetValueOrDefault(name), Basis.NeverRead);
            else _waiting[name] = _known.TryGetValue(name, out var read) ? new(bytes, read, read is null ? Basis.Installation : Basis.Read) : new(bytes, null, Basis.Unasked);
            _known[name] = bytes;
        }
        _post(() => CommitOrLater(name));
    }

    // False: not now; it waits on.
    private bool Commit(string name)
    {
        lock (_writing) return CommitAlone(name);
    }

    private bool CommitAlone(string name)
    {
        Change? change;
        lock (_gate) if (!_waiting.TryGetValue(name, out change)) return true;       // went with one before it
        for (int i = 0; ; i++)
            try
            {
                Commit(name, change);
                break;
            }
            catch (TimeoutException ex)
            {
                Tell(name, ex);
                return false;
            }
            catch (Exception ex) when (IsOfTheDisk(ex))
            {
                if (i < Tries)
                {
                    Thread.Sleep(5);
                    continue;
                }
                Tell(name, ex);
                return false;
            }
        lock (_gate)
        {
            byte[]? from = change.Bytes;
            if (change.Basis == Basis.NeverRead)
            {
                if (change.From is null) from = null;
                else _began[name] = from;
            }
            if (ReferenceEquals(_waiting[name], change)) _waiting.Remove(name);
            else _waiting[name] = new(_waiting[name].Bytes, from, change.Basis == Basis.NeverRead ? Basis.NeverRead : Basis.Read);     // written meanwhile
            _told.Remove(name);
        }
        return true;
    }

    private void CommitOrLater(string name)
    {
        if (!Commit(name)) _later(() => _post(() => CommitOrLater(name)));
    }

    /// <summary>At the end of the client, behind its last write: what still waits is tried again until it is there or the time is over. False: something is not on the disk.</summary>
    public bool Finish(TimeSpan limit)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            string[] names;
            lock (_gate) names = [.. _waiting.Keys];
            bool all = true;
            foreach (string name in names) all &= Commit(name);
            if (all) return true;
            if (since.Elapsed >= limit) return false;
        }
    }

    private void Commit(string name, Change change)
    {
        string path = PathOf(name);
        System.IO.Directory.CreateDirectory(Directory);
        using var one = new Mutex(false, _mutex);
        try
        {
            if (!one.WaitOne(OtherClients)) throw new TimeoutException("Another client writes and does not come to an end.");
        }
        catch (AbandonedMutexException) { }     // a client ended in the middle: the file is the old one, whole
        try
        {
            var stamp = Stamp(path);
            if (!LookOnce(name, path, TimeSpan.Zero, out byte[]? now, out var why)) throw new IOException("Another program holds it.", why);
            // A page of the captain's log (player%d_log-%d.ini) is one text, whose lines have numbers: two texts put together would be neither. The last one that is written stays, whole.
            bool ini = name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) && !name.Contains("_log-", StringComparison.OrdinalIgnoreCase);
            // Nothing says what of it is the player's change.
            if (!ini && now is not null && change.Basis == Basis.NeverRead) throw new IOException("It was never read.");
            var installed = now is null || change.Basis is Basis.Installation or Basis.NeverRead ? FromInstallation(name) : null;
            var from = change.Basis is Basis.Installation or Basis.NeverRead ? change.From ?? installed : change.From;
            byte[] bytes = ini ? EnbIniMerge.Apply(from, change.Bytes, now ?? installed, change.Basis == Basis.NeverRead) : change.Bytes;
            string unfinished = $"{path}.{Environment.ProcessId}-{Interlocked.Increment(ref s_writes)}{Unfinished}";
            try
            {
                using (var file = new FileStream(unfinished, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes);
                    file.Flush(true);
                }
                Written?.Invoke(unfinished);
                UntilFree(unfinished, Scanned);
                Replacing?.Invoke(name);
                // Retail knows nothing of the mutex: what it wrote meanwhile is read first.
                if (Stamp(path) != stamp) throw new IOException("It was written meanwhile.");
                File.Move(unfinished, path, true);
            }
            catch
            {
                try { File.Delete(unfinished); } catch (Exception ex) when (IsOfTheDisk(ex)) { }
                throw;
            }
        }
        finally { one.ReleaseMutex(); }
    }

    private byte[]? FromInstallation(string name)
    {
        if (_installation.GetFile(name) is not { } file) return null;
        try
        {
            // The game looks for its files in this folder too, behind all others: the player's own file is no default.
            if (!file.IsAvailable(0) || Directory.Equals(Path.GetDirectoryName(Path.GetFullPath(file.FileName())), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) || file.Open(1) == 0) return null;
            byte[] bytes = new byte[file.Size()];
            return bytes[..file.Read(bytes)];
        }
        finally
        {
            file.Close();
            _installation.ReturnFile(file);
        }
    }

    internal static (DateTime, long) Stamp(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
    }

    // What a client that ended halfway left; not what another one writes now.
    private void CleanUp()
    {
        try
        {
            if (!System.IO.Directory.Exists(Directory)) return;
            foreach (string path in System.IO.Directory.GetFiles(Directory, "*" + Unfinished))
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > LongAgo) File.Delete(path);
        }
        catch (Exception ex) when (IsOfTheDisk(ex)) { }
    }
}
