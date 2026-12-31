using System.Buffers.Binary;
using System.Diagnostics;
using EnbNext.Rendering;

namespace EnbNext.App;

/// <summary>Owns one hidden x86 codec process and its pipe lifetime.</summary>
internal sealed class RetailBinkDecoder : IEnbRetailVideoDecoder
{
    private readonly Process _process;
    private readonly Stream _input, _output;
    private bool _disposed;
    private readonly CancellationToken _lifetime;
    private readonly NextFilmVolume _volume;
    private readonly byte[] _command = new byte[4];
    private int _level;
    // The response header, the read deadline and two picture buffers are kept for the movie (retail 00A162F0 keeps
    // one RGB565 image that every due frame is copied into). A picture is written into the buffer the last
    // published frame does not hold; the renderer copies a frame before the next one is published.
    private readonly byte[] _header = new byte[36];
    private readonly byte[]?[] _pictures = new byte[2][];
    private int _nextPicture;
    private ulong _revision;
    private EnbRetailVideoFrame? _last;
    private CancellationTokenSource? _timeout;
    internal EnbRetailVideoFrame Metadata { get; }

    public RetailBinkDecoder(string codecPath, EnbRetailVideoEntry entry, bool enableAudio, CancellationToken lifetime, Action<string>? diagnostic, NextFilmVolume volume)
    {
        _lifetime = lifetime;
        _volume = volume;
        var (level, muted) = volume.Now();
        _level = level;
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "EnbNext.BinkHost.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(Path.GetFullPath(codecPath)); start.ArgumentList.Add(Path.GetFullPath(entry.File));
        start.ArgumentList.Add(enableAudio && Environment.GetEnvironmentVariable("ENB_AUDIO_SILENT") != "1" ? "1" : "0");
        start.ArgumentList.Add(entry.Volume.ToString(System.Globalization.CultureInfo.InvariantCulture));
        start.ArgumentList.Add(muted?"1":"0");
        start.ArgumentList.Add(level.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _process = Process.Start(start) ?? throw new IOException("Unable to start the installed video codec.");
        _process.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 } message) diagnostic?.Invoke(message); };
        _process.BeginErrorReadLine();
        _input = _process.StandardInput.BaseStream; _output = _process.StandardOutput.BaseStream;
        try { Metadata = ReadFrame(); }
        catch { Dispose(); throw; }
    }

    public EnbRetailVideoFrame Poll()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var (level, muted) = _volume.Now();
        int length = Command(_command, _level, level, muted);
        _level = level;
        _input.Write(_command, 0, length); _input.Flush(); return ReadFrame();
    }

    /// <summary>What the codec's process is told for one picture: another level first ('V' and two bytes, the low one first), then the picture, heard ('P') or not ('M').</summary>
    internal static int Command(Span<byte> to, int before, int level, bool muted)
    {
        int at = 0;
        if (level != before)
        {
            to[at++] = (byte)'V';
            BinaryPrimitives.WriteUInt16LittleEndian(to[at..], (ushort)level);
            at += 2;
        }
        to[at++] = (byte)(muted ? 'M' : 'P');
        return at;
    }

    private EnbRetailVideoFrame ReadFrame()
    {
        byte[] header = _header; Read(header);
        uint At(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(offset));
        if (At(0) != 0x314b4245 || At(4) > 3) throw new InvalidDataException("Invalid video codec response.");
        if (At(4) == 3) throw new IOException("The installed Bink codec could not open the movie.");
        int width = checked((int)At(8)), height = checked((int)At(12)), bytes = checked((int)At(32));
        if (width <= 0 || height <= 0 || At(24) == 0 || At(28) == 0 ||
            (bytes != 0 && bytes != checked(width * height * 2)) || (At(4) == 1) != (bytes != 0))
            throw new InvalidDataException("Invalid video frame metadata.");
        var last = _last;
        if (bytes == 0)
        {
            // A frame that is not due yet shows the last picture: an unchanged response is the last frame itself.
            if (last is not null && last.Width == width && last.Height == height && last.CurrentFrame == At(20) && last.TotalFrames == At(16) &&
                last.FrameRate == At(24) && last.FrameRateDivisor == At(28) && last.Complete == (At(4) == 2)) return last;
            return _last = new(width, height, At(20), At(16), At(24), At(28), last?.Rgb565, At(4) == 2) { PixelRevision = last?.PixelRevision ?? 0 };
        }
        int index = _nextPicture;
        var pixels = _pictures[index];
        if (pixels is null || pixels.Length != bytes) _pictures[index] = pixels = new byte[bytes];
        lock (pixels) Read(pixels);
        _nextPicture = index ^ 1;
        return _last = new(width, height, At(20), At(16), At(24), At(28), pixels, At(4) == 2) { PixelRevision = ++_revision };
    }

    private void Read(byte[] buffer)
    {
        // A crashed or hung external decoder must not stall view teardown.
        var timeout = _timeout;
        if (timeout is null || !timeout.TryReset()) { timeout?.Dispose(); _timeout = timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime); }
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var read = _output.ReadExactlyAsync(buffer, timeout.Token);
            if (read.IsCompleted) read.GetAwaiter().GetResult(); else read.AsTask().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException ex) { throw new IOException("Video codec stopped responding.", ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // EOF closes Bink normally. A terminated helper can reject the buffered
        // pipe's final flush; that must not prevent handle/process reclamation.
        try { _input.Dispose(); } catch (IOException) { }
        try { _output.Dispose(); } catch (IOException) { }
        try
        {
            if (!_process.WaitForExit(1000))
            {
                try { _process.Kill(); } catch (InvalidOperationException) when (_process.HasExited) { }
                _process.WaitForExit();
            }
        }
        finally { _process.Dispose(); _timeout?.Dispose(); _timeout = null; }
    }
}
