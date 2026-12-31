using System.Diagnostics;
using System.Globalization;
using EnbNext.Rendering;
using Silk.NET.OpenAL;

namespace EnbNext.App;

/// <summary>The intro movie on platforms without the retail Bink codec host.
/// FFmpeg decodes the installed Bink file: video as RGB565 frames paced to the
/// movie's frame rate (as BinkWait paces them), audio as PCM16 played on a
/// short-lived OpenAL device with the intro volume and focus mute.</summary>
internal sealed class FfmpegVideoDecoder : IEnbRetailVideoDecoder
{
    private readonly Process _video;
    private readonly Stream _pixels;
    private readonly int _width, _height, _frameBytes;
    private readonly uint _rate, _divisor, _total;
    private readonly Stopwatch _clock = new();
    private readonly MovieAudio? _audio;
    private uint _shown;
    // Pictures are read into kept buffers: catch-up frames overwrite each other, and neither the published picture
    // nor the last whole one read is written (a stream that ends mid-frame leaves the last whole one intact).
    private readonly byte[]?[] _pictures = new byte[3][];
    private int _published = -1;
    private ulong _revision;
    private EnbRetailVideoFrame? _last;
    private bool _ended, _disposed;

    /// <param name="quiet">Asked with each picture: nothing is to be heard now, because another window is in front and the player wants that, or at all.</param>
    public FfmpegVideoDecoder(EnbRetailVideoEntry entry, bool enableAudio, CancellationToken lifetime, Action<string>? diagnostic, Func<bool> quiet)
    {
        string file = EnbNext.Installation.EnbPathCase.Resolve(Path.GetFullPath(entry.File));
        if (!File.Exists(file)) throw new IOException("The intro movie is not installed.");
        var probe = Run("ffprobe", ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,r_frame_rate:format=duration", "-of", "default=nw=1", file]);
        string Field(string name) => probe.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..] ?? "";
        if (!int.TryParse(Field("width"), out _width) || !int.TryParse(Field("height"), out _height) || _width <= 0 || _height <= 0)
            throw new InvalidDataException("FFmpeg did not report the movie size.");
        string[] rate = Field("r_frame_rate").Split('/');
        if (rate.Length != 2 || !uint.TryParse(rate[0], out _rate) || !uint.TryParse(rate[1], out _divisor) || _rate == 0 || _divisor == 0)
            throw new InvalidDataException("FFmpeg did not report the movie frame rate.");
        _total = double.TryParse(Field("duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && seconds > 0
            ? (uint)Math.Round(seconds * _rate / _divisor) : uint.MaxValue;
        _frameBytes = checked(_width * _height * 2);
        _video = Start("ffmpeg", ["-v", "error", "-nostdin", "-i", file, "-map", "0:v:0", "-f", "rawvideo", "-pix_fmt", "rgb565le", "pipe:1"], diagnostic);
        _pixels = _video.StandardOutput.BaseStream;
        if (enableAudio && Environment.GetEnvironmentVariable("ENB_AUDIO_SILENT") != "1")
            _audio = new MovieAudio(file, entry.Volume, lifetime, diagnostic, quiet);
    }

    public EnbRetailVideoFrame Poll()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_clock.IsRunning) _clock.Start();
        _audio?.Update(_clock.Elapsed);
        if (_ended || _shown >= _total) return Frame(null, true);
        // Frames due so far, the first immediately; catch up by skipping.
        uint due = (uint)Math.Min(uint.MaxValue, Math.Floor(_clock.Elapsed.TotalSeconds * _rate / _divisor) + 1);
        // A frame not due yet shows the last picture: the last frame itself.
        if (_shown >= due) return _last ?? Frame(null, false);
        int whole = -1;
        while (_shown < due)
        {
            int target = 0;
            while (target == _published || target == whole) target++;
            var next = _pictures[target] ??= new byte[_frameBytes];
            try { lock (next) _pixels.ReadExactly(next); }
            catch (EndOfStreamException) { _ended = true; break; }
            whole = target; _shown++;
        }
        if (whole < 0) return Frame(null, true);
        _published = whole;
        return _last = Frame(_pictures[whole], false, ++_revision);
    }

    private EnbRetailVideoFrame Frame(byte[]? pixels, bool complete, ulong revision = 0) =>
        new(_width, _height, Math.Max(1, _shown), _total == uint.MaxValue ? _shown : _total, _rate, _divisor, pixels, complete) { PixelRevision = revision };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _audio?.Dispose();
        try { if (!_video.HasExited) _video.Kill(); } catch (InvalidOperationException) { }
        _video.Dispose();
    }

    private static Process Start(string program, string[] arguments, Action<string>? diagnostic)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        Process process;
        try { process = Process.Start(start) ?? throw new IOException("FFmpeg could not be started."); }
        catch (System.ComponentModel.Win32Exception)
        { throw new IOException("Playing the intro movie needs FFmpeg (install the ffmpeg package)."); }
        process.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 } message) diagnostic?.Invoke("FFmpeg: " + message); };
        process.BeginErrorReadLine();
        return process;
    }

    private static string Run(string program, string[] arguments)
    {
        using var process = Start(program, arguments, null);
        string output = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(10000)) { process.Kill(); throw new IOException("FFmpeg did not finish reading the movie."); }
        return output;
    }

    /// <summary>The soundtrack, streamed from FFmpeg into a short OpenAL buffer queue and started at the video
    /// clock's position: about three seconds of samples are held at a time, not the whole track.</summary>
    private sealed class MovieAudio : IDisposable
    {
        private const int SampleRate = 44100, BytesPerFrame = 4;
        // A quarter second per buffer: four queued on the device and at most eight read ahead of it.
        private const int ChunkBytes = SampleRate * BytesPerFrame / 4;
        private const int DeviceBuffers = 4;
        private readonly System.Threading.Channels.Channel<(byte[] Data, int Length)> _chunks =
            System.Threading.Channels.Channel.CreateBounded<(byte[] Data, int Length)>(
                new System.Threading.Channels.BoundedChannelOptions(8) { SingleReader = true, SingleWriter = true });
        private readonly CancellationTokenSource _stop;
        private readonly float _gain;
        private readonly Action<string>? _diagnostic;
        private readonly Func<bool> _quiet;
        private ALContext? _alc;
        private AL? _al;
        private unsafe Device* _device;
        private unsafe Context* _context;
        private uint _source;
        private readonly uint[] _buffers = new uint[DeviceBuffers];
        private readonly Stack<uint> _free = new(DeviceBuffers);
        private long _skip;
        private bool _started, _failed;

        public MovieAudio(string file, int volume, CancellationToken lifetime, Action<string>? diagnostic, Func<bool> quiet)
        {
            _quiet = quiet;
            _gain = Math.Clamp(volume / 32768f, 0f, 1f);
            _diagnostic = diagnostic;
            _stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            var writer = _chunks.Writer;
            var stop = _stop.Token;
            _ = Task.Run(() => ReadAsync(file, writer, stop, diagnostic));
        }

        private static async Task ReadAsync(string file, System.Threading.Channels.ChannelWriter<(byte[] Data, int Length)> writer,
            CancellationToken stop, Action<string>? diagnostic)
        {
            Exception? failure = null;
            try
            {
                using var process = Start("ffmpeg", ["-v", "error", "-nostdin", "-i", file, "-map", "0:a:0", "-f", "s16le", "-ac", "2", "-ar", "44100", "pipe:1"], diagnostic);
                try
                {
                    var stream = process.StandardOutput.BaseStream;
                    while (true)
                    {
                        byte[] chunk = System.Buffers.ArrayPool<byte>.Shared.Rent(ChunkBytes);
                        // Only the last chunk can be short; it ends on a whole sample frame.
                        int length = await stream.ReadAtLeastAsync(chunk.AsMemory(0, ChunkBytes), ChunkBytes, throwOnEndOfStream: false, stop);
                        length -= length % BytesPerFrame;
                        if (length == 0) { System.Buffers.ArrayPool<byte>.Shared.Return(chunk); break; }
                        await writer.WriteAsync((chunk, length), stop);
                    }
                }
                finally { try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or InvalidOperationException) { failure = ex; }
            writer.TryComplete(failure);
        }

        public unsafe void Update(TimeSpan position)
        {
            if (_failed) return;
            try
            {
                var reader = _chunks.Reader;
                if (!_started)
                {
                    if (!reader.TryPeek(out _))
                    {
                        if (reader.Completion.IsCompleted)
                        {
                            _failed = true;
                            if (reader.Completion.Exception is { } error) throw error;
                        }
                        return;
                    }
                    _started = true;
                    _alc = ALContext.GetApi(soft: true);
                    _al = AL.GetApi(soft: true);
                    _device = _alc.OpenDevice("");
                    if (_device == null) throw new IOException("No audio output device.");
                    _context = _alc.CreateContext(_device, null);
                    if (_context == null || !_alc.MakeContextCurrent(_context)) throw new IOException("No audio context.");
                    for (int i = 0; i < DeviceBuffers; i++) _free.Push(_buffers[i] = _al.GenBuffer());
                    _source = _al.GenSource();
                    // The soundtrack starts where the video clock is: the samples before it are dropped as they arrive.
                    _skip = (long)(position.TotalSeconds * SampleRate) * BytesPerFrame;
                }
                var al = _al!;
                al.GetSourceProperty(_source, GetSourceInteger.BuffersProcessed, out int processed);
                while (processed-- > 0) { uint released = 0; al.SourceUnqueueBuffers(_source, 1, &released); _free.Push(released); }
                while (_free.Count > 0 && reader.TryRead(out var chunk))
                {
                    int offset = 0;
                    if (_skip > 0) { offset = (int)Math.Min(_skip, chunk.Length); _skip -= offset; }
                    if (offset < chunk.Length)
                    {
                        uint buffer = _free.Pop();
                        fixed (byte* data = chunk.Data) al.BufferData(buffer, BufferFormat.Stereo16, data + offset, chunk.Length - offset, SampleRate);
                        al.SourceQueueBuffers(_source, 1, &buffer);
                    }
                    System.Buffers.ArrayPool<byte>.Shared.Return(chunk.Data);
                }
                al.SetSourceProperty(_source, SourceFloat.Gain, Gain());
                al.GetSourceProperty(_source, GetSourceInteger.BuffersQueued, out int queued);
                al.GetSourceProperty(_source, GetSourceInteger.SourceState, out int state);
                if (queued > 0 && state != (int)SourceState.Playing) al.SourcePlay(_source);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or AggregateException or DllNotFoundException)
            {
                _failed = true;
                _diagnostic?.Invoke("Intro audio unavailable (" + ex.GetBaseException().Message + "); continuing video.");
                Release();
            }
        }

        private float Gain() => _quiet() ? 0f : _gain;

        private unsafe void Release()
        {
            if (_al is not null && _alc is not null && _context != null && _alc.MakeContextCurrent(_context))
            {
                if (_source != 0) { _al.SourceStop(_source); _al.DeleteSource(_source); }
                foreach (uint buffer in _buffers) if (buffer != 0) _al.DeleteBuffer(buffer);
            }
            _source = 0;
            Array.Clear(_buffers);
            _free.Clear();
            if (_alc is not null)
            {
                _alc.MakeContextCurrent(null);
                if (_context != null) _alc.DestroyContext(_context);
                if (_device != null) _alc.CloseDevice(_device);
            }
            _context = null; _device = null;
            _al?.Dispose(); _alc?.Dispose(); _al = null; _alc = null;
        }

        public void Dispose()
        {
            _stop.Cancel();
            Release();
            while (_chunks.Reader.TryRead(out var chunk)) System.Buffers.ArrayPool<byte>.Shared.Return(chunk.Data);
            _stop.Dispose();
        }
    }
}
