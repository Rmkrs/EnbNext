using System.Text;

namespace EnbNext.App;

// Incremental transcript survives navigation and failed login attempts.
internal sealed class SessionDiagnosticLog : IDisposable
{
    private readonly object _sync = new();
    // One transcript write at a time; the lines are taken under _sync, so Append never waits for the disk.
    private readonly object _transcriptWriteGate = new();
    private readonly StringBuilder _pending = new();
    private readonly Timer _timer;
    private bool _disposed;
    /// <summary>The transcript file, or null when diagnostic files are not written (no --logs).</summary>
    public string? Path { get; }
    public string? Error { get; private set; }

    public SessionDiagnosticLog(string? directory)
    {
        Path = directory is null ? null : System.IO.Path.Combine(directory, $"session-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.log");
        _timer = new(_ => FlushContained(), null, 1000, 1000);
    }
    // On the timer's and the pool's threads an exception would end the process; Error says it once, until a write works again.
    private void FlushContained()
    {
        try { Flush(); }
        catch (Exception ex) { lock (_sync) Error = ex.Message; }
    }
    public void Append(string line) { lock (_sync) if (!_disposed) _pending.Append(line); }
    public void Flush()
    {
        lock (_transcriptWriteGate)
        {
            string text;
            lock (_sync)
            {
                if (_disposed) return;
                // Without --logs nothing is kept: the transcript is dropped, not stored.
                if (Path is null) { _pending.Clear(); return; }
                text = _pending.Length == 0 ? "" : _pending.ToString();
                _pending.Clear();
            }
            if (text.Length != 0)
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
                File.AppendAllText(Path, text, Encoding.UTF8);
                lock (_sync) Error = null;
            }
            catch (Exception ex)
            {
                // The lines not written go back before those appended meanwhile.
                lock (_sync)
                {
                    Error = ex.Message;
                    _pending.Insert(0, text);
                    if (_pending.Length > 1024 * 1024) _pending.Remove(0, _pending.Length - 1024 * 1024);
                }
            }
        }
    }
    public void Dispose()
    {
        // The write gate is taken before _sync, in the order Flush takes them.
        lock (_transcriptWriteGate) lock (_sync) { if (_disposed) return; Flush(); _disposed = true; }
        _timer.Dispose();
    }
}
