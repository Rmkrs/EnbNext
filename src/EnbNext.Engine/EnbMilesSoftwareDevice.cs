using System.Runtime.InteropServices;

namespace EnbNext.Engine;

/// <summary>An own sound library with the calls of IEnbMilesDevice, in front of one software mixer. This part: the library, the WAVE
/// head, the driver and its samples. It is our own code; its behaviour is Miles'. What says "use" comes from how the client uses the
/// answer, "assumed" from nowhere.</summary>
public sealed unsafe partial class EnbMilesSoftwareDevice
{
    /// <summary>AIL_lock, and held by each call that changes a sample and while one piece is mixed; its holder may take it again.
    /// Whoever holds it never waits for the mixing thread, because the client makes most of its calls between AIL_lock and
    /// AIL_unlock. The mixing thread waits for it, and decodes and reads files without it.</summary>
    private readonly object _lock = new();
    /// <summary>AIL_lock_mutex: a buffer released under it is not being mixed. A lock of its own, because the delayed release
    /// (009FBA30) and the mixing thread take it by itself. Taken after _lock, never before it: the delayed release has _lock too, because
    /// a sound it destructs calls this library.</summary>
    private readonly object _mutex = new();
    private readonly int[] _preferences = new int[64];
    private byte* _error;
    private EnbMilesSample* _samples;
    private byte* _driver;
    private int _rate;
    private int* _sums;
    private int _sumFrames;
    [ThreadStatic] private static bool t_mixing;

    /// <summary>The volume of the output that AIL_waveOutOpen opens, 1 for the client; null opens none, and the owner calls Mix.</summary>
    public float? OutputGain { get; init; }
    internal EnbOpenAlMilesDevice? Output { get; private set; }
    /// <summary>Tests: another output for the rate.</summary>
    internal Func<EnbMilesSoftwareDevice, int, EnbOpenAlMilesDevice>? OutputOf { get; init; }

    private volatile bool _silent;
    /// <summary>The host's: what is mixed is not heard. All sounds run on.</summary>
    internal bool Silent { get => _silent; set => _silent = value; }

    public int AIL_startup() => 1;

    /// <summary>Assumed: all handles end here, as the process does not start the library twice.</summary>
    public void AIL_shutdown() => AIL_waveOutClose((nint)_driver);

    /// <summary>Answers the value before it. The client changes only 0xF and 0x12, and neither changes this mixer.</summary>
    public int AIL_set_preference(uint number, int value)
    {
        if (number >= _preferences.Length) return 0;
        int before = _preferences[number];
        _preferences[number] = value;
        return before;
    }

    public byte* AIL_last_error()
    {
        if (_error == null) _error = (byte*)NativeMemory.AllocZeroed(128);
        return _error;
    }

    private void SetError(string text)
    {
        byte* at = AIL_last_error();
        int n = Math.Min(text.Length, 127);
        for (int i = 0; i < n; i++) at[i] = (byte)text[i];
        at[n] = 0;
    }

    public void AIL_lock() => Monitor.Enter(_lock);
    public void AIL_unlock() => Monitor.Exit(_lock);
    public void AIL_lock_mutex() => Monitor.Enter(_mutex);
    public void AIL_unlock_mutex() => Monitor.Exit(_mutex);
    public int AIL_background() => t_mixing ? 1 : 0;
    /// <summary>Nothing to do: the mixing thread serves itself.</summary>
    public void AIL_serve() { }
    /// <summary>This library gives no timer handles.</summary>
    public void AIL_stop_timer(nint timer) { }
    public void AIL_release_timer_handle(nint timer) { }

    public int AIL_WAV_info(void* data, EnbMilesSoundInfo* info) => EnbMilesMixer.WavInfo((byte*)data, info, long.MaxValue);

    // ---- The driver. ----

    /// <summary>0 when it opened (use: 009EF140). The handle points at zeroed memory, because 009EF140 reads the dword at +0xA8
    /// (notes) and must find 0. The output is always 16-bit stereo; of the format only the rate counts.</summary>
    public int AIL_waveOutOpen(nint* driver, nint* waveOut, int deviceId, EnbMilesWaveFormat* format)
    {
        if (waveOut != null) *waveOut = 0;
        if (driver != null) *driver = 0;
        if (_driver != null || format == null || format->SamplesPerSecond is < 4000 or > 192000)
        {
            SetError("The sound output could not be opened");
            return 1;
        }
        _rate = (int)format->SamplesPerSecond;
        _sumFrames = 4096;
        _sums = (int*)NativeMemory.Alloc((nuint)_sumFrames * 2 * sizeof(int));
        _driver = (byte*)NativeMemory.AllocZeroed(0x200);
        if (driver != null) *driver = (nint)_driver;
        if (OutputOf is { } other) Output = other(this, _rate);
        else if (OutputGain is { } gain) Output = new EnbOpenAlMilesDevice(this, _rate, gain);
        return 0;
    }

    public void AIL_waveOutClose(nint driver)
    {
        if (driver == 0 || driver != (nint)_driver) return;
        // With AIL_lock held the thread is not waited for: it finds that it was stopped and ends by itself.
        Output?.Stop(wait: !Monitor.IsEntered(_lock));
        Output = null;
        lock (_lock)
        {
            CloseStreams();
            while (_samples != null) FreeSample(_samples);
            NativeMemory.Free(_sums);
            NativeMemory.Free(_driver);
            _sums = null;
            _driver = null;
        }
    }

    /// <summary>The next piece of all that plays, 16-bit stereo at the driver's rate. Allocates nothing.</summary>
    public void Mix(short* output, int frames, EnbOpenAlMilesDevice? owner = null)
    {
        t_mixing = true;
        try
        {
            MixPieces(output, frames, owner);
            if (_silent) new Span<short>(output, frames * 2).Clear();
        }
        finally { t_mixing = false; }
    }

    private void MixPieces(short* output, int frames, EnbOpenAlMilesDevice? owner)
    {
        while (frames > 0)
        {
            int piece = Math.Min(frames, 1024);
            FillStreams(owner);
            lock (_lock)
            lock (_mutex)
            {
                Feed3DSamples();
                if (_driver == null || owner is { Stopped: true }) { new Span<short>(output, frames * 2).Clear(); break; }
                new Span<int>(_sums, piece * 2).Clear();
                for (EnbMilesSample* s = _samples; s != null; s = s->Next) EnbMilesMixer.Add(s, _sums, piece, _rate);
                AddStreams(piece);
                EnbMilesMixer.Clip(_sums, output, piece * 2);
            }
            output += piece * 2;
            frames -= piece;
        }
    }

    // ---- The samples. The handle is the sample's address; 0 and -1 are no handle. ----

    private const int MostSamples = 64;   // preference 1; the 3D provider takes its own out of them when it is opened

    public nint AIL_allocate_sample_handle(nint driver)
    {
        if (driver == 0 || driver != (nint)_driver) return 0;
        lock (_lock)
        {
            int count = 0;
            for (EnbMilesSample* s = _samples; s != null; s = s->Next) count += 1 - s->Is3D;
            if (count >= MostSamples - _provider3DSamples) { SetError("Out of sample handles."); return 0; }
            var made = (EnbMilesSample*)NativeMemory.AllocZeroed((nuint)sizeof(EnbMilesSample));
            Reset(made);
            made->Next = _samples;
            _samples = made;
            return (nint)made;
        }
    }

    public void AIL_release_sample_handle(nint sample)
    {
        lock (_lock)
            { EnbMilesSample* s = Find(sample); if (s != null) FreeSample(s); }
    }

    private EnbMilesSample* Find(nint sample)
    {
        if (sample is 0 or -1) return null;
        EnbMilesSample* s = _samples;
        while (s != null && (nint)s != sample) s = s->Next;
        return s;
    }

    private void FreeSample(EnbMilesSample* sample)
    {
        DetachStreams(sample);
        if (_samples == sample) _samples = sample->Next;
        else
        {
            EnbMilesSample* before = _samples;
            while (before->Next != sample) before = before->Next;
            before->Next = sample->Next;
        }
        NativeMemory.Free(sample->Decoded);
        NativeMemory.Free(sample);
    }

    // Volume 127 (preference 2), pan 64, 11025 Hz, one pass. The user data stays.
    private static void Reset(EnbMilesSample* s)
    {
        s->Status = EnbMilesSample.Done;
        s->Data = null;
        s->DataLength = s->Frames = s->Frame = s->BehindFrames = 0;
        s->Resampler = default;
        s->Rate = 11025;
        s->Volume = 127;
        s->Pan = 64;
        s->Loops = 1;
        EnbMilesMixer.SetGains(s);
    }

    public void AIL_init_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            if (s == null) return;
            LetMp3Go(s);
            Reset(s);
        }
    }

    /// <summary>A whole file in the caller's memory: 1, or 0 when it is none this mixer plays. A type name that ends in .mp3 makes it an MP3, whatever is in
    /// it; of all others the head says what they are. (An MP3 inside a WAVE file, tag 0x55, is not played; the installation has none.)</summary>
    public int AIL_set_named_sample_file(nint sample, byte* fileType, void* file, int fileSize, int block)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            if (s == null) return 0;
            if (IsMp3Name(fileType)) return SetMp3(s, fileType, (byte*)file, fileSize);
            EnbMilesSoundInfo info;
            if (fileSize < 12 || EnbMilesMixer.WavInfo((byte*)file, &info, fileSize) == 0)
            {
                SetError("Unknown file type.");
                return 0;
            }
            long left = (byte*)file + fileSize - (byte*)info.DataPointer;
            uint bytes = (uint)Math.Clamp((long)info.DataLength, 0, Math.Max(left, 0));
            uint frames = EnbMilesMixer.FrameCount(info.Format, info.Channels, info.Bits, info.BlockSize, bytes);
            if (frames == 0) { SetError("Unsupported wave file format."); return 0; }
            // What it does stays: a sample that plays goes on with the new sound.
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) { s->Status = mp3->Status; s->Loops = mp3->Passes; }
            LetMp3Go(s);
            s->Data = (byte*)info.DataPointer;
            s->DataLength = bytes;
            s->Format = info.Format;
            s->Channels = info.Channels;
            s->Bits = info.Bits;
            s->BlockSize = info.BlockSize;
            s->Frames = frames;
            s->Frame = 0;
            s->Resampler = default;
            s->Rate = (int)info.Rate;
            if (info.Format == EnbMilesMixer.ImaAdpcm)
            {
                s->FramesPerBlock = EnbMilesMixer.AdpcmFrames(info.BlockSize, info.Channels);
                s->DecodedBlock = uint.MaxValue;
                uint room = s->FramesPerBlock * (uint)info.Channels;
                if (room > s->DecodedRoom)
                {
                    s->Decoded = (short*)NativeMemory.Realloc(s->Decoded, room * sizeof(short));
                    s->DecodedRoom = room;
                }
            }
            return 1;
        }
    }

    /// <summary>From the beginning. The passes are those that are left: a sample that looped to its end plays once.</summary>
    public void AIL_start_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) { mp3->Seek(0); mp3->Status = EnbMilesSample.Playing; return; }
            if (s == null || s->Data == null || s->DataLength == 0) return;
            s->Frame = 0;
            s->Resampler.Fetched = 0;
            s->Status = EnbMilesSample.Playing;
        }
    }

    public void AIL_stop_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) { if (mp3->Status == EnbMilesSample.Playing) mp3->Status = EnbMilesSample.Stopped; }
            else if (s != null && s->Status == EnbMilesSample.Playing) s->Status = EnbMilesSample.Stopped;
        }
    }

    /// <summary>One that is done goes on from its place too.</summary>
    public void AIL_resume_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) mp3->Status = EnbMilesSample.Playing;
            else if (s != null && (s->Status == EnbMilesSample.Stopped || s->Status == EnbMilesSample.Done && s->Data != null)) s->Status = EnbMilesSample.Playing;
        }
    }

    public void AIL_end_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) mp3->Status = EnbMilesSample.Done;
            else if (s != null) s->Status = EnbMilesSample.Done;
        }
    }

    public void AIL_set_sample_pan(nint sample, int pan)
    {
        lock (_lock)
            { EnbMilesSample* s = Find(sample); if (s != null) { s->Pan = Math.Clamp(pan, 0, 127); EnbMilesMixer.SetGains(s); } }
    }

    public int AIL_sample_pan(nint sample) { lock (_lock) { EnbMilesSample* s = Find(sample); return s != null ? s->Pan : 0; } }

    public void AIL_set_sample_volume(nint sample, int volume)
    {
        lock (_lock)
            { EnbMilesSample* s = Find(sample); if (s != null) { s->Volume = Math.Clamp(volume, 0, 127); EnbMilesMixer.SetGains(s); } }
    }

    public int AIL_sample_volume(nint sample) { lock (_lock) { EnbMilesSample* s = Find(sample); return s != null ? s->Volume : 0; } }

    public void AIL_set_sample_loop_count(nint sample, int count)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) mp3->Passes = count;
            else if (s != null) s->Loops = count;
        }
    }

    /// <summary>The passes left, 0 for ever, -1 without a sample.</summary>
    public int AIL_sample_loop_count(nint sample) { lock (_lock) { EnbMilesSample* s = Find(sample); return s != null ? LoopsOf(s) : -1; } }

    /// <summary>Whether it plays does not change. A place behind the end ends the pass.</summary>
    public void AIL_set_sample_ms_position(nint sample, int milliseconds)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) mp3->SetMilliseconds(milliseconds);
            else if (s != null) EnbMilesMixer.SetBytePosition(s, (uint)(long)Math.Max(Math.Round(EnbMilesMixer.BytesPerSecond(s) * (double)milliseconds * 0.001), 0));
        }
    }

    /// <summary>Both at the rate it plays at now; the place counts what is mixed, not what is heard. Nothing is written without a sample.</summary>
    public void AIL_sample_ms_position(nint sample, int* total, int* current)
    {
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            if (s == null) return;
            // An MP3: by the bit rate of its first frame, tags and all (21114920 asks the decoder), as in a stream.
            EnbMilesStream* mp3 = Mp3Of(s);
            if (mp3 != null) { mp3->Milliseconds(total, current); return; }
            uint second = EnbMilesMixer.BytesPerSecond(s);
            if (total != null) *total = EnbMilesMixer.Milliseconds(s->DataLength, second);
            if (current != null) *current = EnbMilesMixer.Milliseconds(EnbMilesMixer.BytePosition(s), second);
        }
    }

    public void AIL_set_sample_user_data(nint sample, uint index, nint value)
    {
        lock (_lock)
            { EnbMilesSample* s = Find(sample); if (index < 8 && s != null) s->UserData[index] = value; }
    }

    public nint AIL_sample_user_data(nint sample, uint index)
    {
        lock (_lock) { EnbMilesSample* s = Find(sample); return index < 8 && s != null ? (nint)s->UserData[index] : 0; }
    }

    public void AIL_set_sample_playback_rate(nint sample, int rate)
    {
        lock (_lock)
            { EnbMilesSample* s = Find(sample); if (s != null) s->Rate = rate; }
    }

    public int AIL_sample_playback_rate(nint sample) { lock (_lock) { EnbMilesSample* s = Find(sample); return s != null ? s->Rate : 0; } }
}
