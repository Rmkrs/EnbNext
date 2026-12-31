namespace EnbNext.Assets;

/// <summary>
/// The write times of a set of files, read on a background timer: a check the game makes while playing (other clients'
/// settings, the shared preferences) asks no file system on the game thread. It learns only whether any of the files was
/// written since it last looked, or was written so recently that the time may still move.
/// </summary>
public sealed class EnbFileStampWatch : IDisposable
{
    private sealed class Snapshot(string?[] paths, long fingerprint, bool recent)
    {
        public readonly string?[] Paths = paths;
        public readonly long Fingerprint = fingerprint;
        public readonly bool Recent = recent;
    }
    // A file written within this long is read again: a coarse file-system clock can give a second write the same time.
    private static readonly TimeSpan SettledAge = TimeSpan.FromSeconds(3);
    private readonly Timer _timer;
    private string?[] _paths = [];
    private Snapshot? _last;
    private int _reading;

    public EnbFileStampWatch(int periodMilliseconds = 250) => _timer = new(_ => Read(), null, 0, periodMilliseconds);

    /// <summary>The files to watch; the same array (by reference) keeps the watch, another starts it again.</summary>
    public void Watch(string?[] paths) { if (!ReferenceEquals(Volatile.Read(ref _paths), paths)) Volatile.Write(ref _paths, paths); }

    /// <summary>True when the files have been read for exactly <paramref name="paths"/>, none changed since the last call
    /// that answered false, and none was written in the last few seconds. False otherwise: the caller then reads them itself.</summary>
    public bool Unchanged(string?[] paths, ref long seen)
    {
        var last = Volatile.Read(ref _last);
        if (last is null || !ReferenceEquals(last.Paths, paths)) return false;
        if (!last.Recent && last.Fingerprint == seen) return true;
        seen = last.Fingerprint;
        return false;
    }

    private void Read()
    {
        if (Interlocked.Exchange(ref _reading, 1) != 0) return;
        try
        {
            var paths = Volatile.Read(ref _paths);
            long fingerprint = paths.Length;
            bool recent = false;
            var settled = DateTime.UtcNow - SettledAge;
            foreach (var path in paths)
            {
                DateTime written;
                try { written = path is null ? default : File.GetLastWriteTimeUtc(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                { written = DateTime.MaxValue; }
                fingerprint = unchecked(fingerprint * 1_000_003 + written.Ticks);
                if (written > settled) recent = true;
            }
            var last = _last;
            if (last is null || !ReferenceEquals(last.Paths, paths) || last.Fingerprint != fingerprint || last.Recent != recent)
                Volatile.Write(ref _last, new Snapshot(paths, fingerprint, recent));
        }
        finally { Volatile.Write(ref _reading, 0); }
    }

    public void Dispose() => _timer.Dispose();
}
