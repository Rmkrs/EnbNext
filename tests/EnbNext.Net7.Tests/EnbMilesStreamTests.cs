using System.Runtime.InteropServices;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>Streams through the four file callbacks. The files are made here; expected values by hand.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMilesStreamTests : IDisposable
{
    private static byte[] s_file = [];
    private static int s_open, s_files;
    private static readonly int[] s_at = new int[4096];   // the place in each file, by its handle
    private static volatile bool s_dry;   // the file gives nothing any more

    private static uint Open(byte* name, nint* handle)
    {
        if (*name == (byte)'-') return 0;
        Interlocked.Increment(ref s_open);
        *handle = Interlocked.Increment(ref s_files);
        s_at[*handle] = 0;
        return 1;
    }
    private static void Close(nint handle)
    {
        Interlocked.Decrement(ref s_open);
        s_at[handle] = int.MinValue;
    }
    private static int Seek(nint handle, int offset, uint origin) =>
        s_at[handle] = offset + (origin == 0 ? 0 : origin == 2 ? s_file.Length : s_at[handle]);
    private static uint Read(nint handle, void* to, uint bytes)
    {
        int n = s_dry ? 0 : Math.Max(0, Math.Min((int)bytes, s_file.Length - s_at[handle]));
        if (n > 0) s_file.AsSpan(s_at[handle], n).CopyTo(new Span<byte>(to, n));
        s_at[handle] += n;
        return (uint)n;
    }

    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly nint _driver, _sample;

    public EnbMilesStreamTests()
    {
        s_open = s_files = 0;
        s_dry = false;
        var format = new EnbMilesWaveFormat { SamplesPerSecond = 8000 };
        nint driver;
        Assert.Equal(0, _miles.AIL_waveOutOpen(&driver, null, -1, &format));
        _driver = driver;
        _sample = _miles.AIL_allocate_sample_handle(driver);
        _miles.AIL_set_file_callbacks(&Open, &Close, &Seek, &Read);
    }

    public void Dispose() => _miles.AIL_waveOutClose(_driver);

    private nint OpenStream(string name = "a")
    {
        fixed (byte* p = System.Text.Encoding.ASCII.GetBytes(name + "\0"))
            return _miles.AIL_open_stream_by_sample(_driver, _sample, p, 0);
    }

    internal static byte[] Wave(int format, int channels, int bits, int rate, int blockSize, byte[] data)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(48 + data.Length); w.Write("WAVE"u8);
        w.Write("junk"u8); w.Write(3); w.Write(0);   // an odd chunk with its filler byte
        w.Write("fmt "u8); w.Write(16); w.Write((short)format); w.Write((short)channels); w.Write(rate);
        w.Write(rate * blockSize); w.Write((short)blockSize); w.Write((short)bits);
        w.Write("data"u8); w.Write(data.Length); w.Write(data);
        return stream.ToArray();
    }

    private static byte[] Ramp(int frames) =>
        Wave(1, 1, 16, 8000, 2, MemoryMarshal.AsBytes<short>([.. Enumerable.Range(0, frames).Select(Value)]).ToArray());
    private static short Value(int frame) => (short)(frame % 15000 * 2);
    // Pan 64 and volume 127 are taken as 1.
    private static short Heard(int frame) => Value(frame);

    private short[] Right(int frames)
    {
        short[] output = new short[frames * 2];
        fixed (short* p = output) _miles.Mix(p, frames);
        return [.. output.Where((_, i) => i % 2 == 1)];
    }

    [Fact]
    public void AWaveLongerThanTheRingPlaysToItsLastFrame()
    {
        s_file = Ramp(100000);
        nint s = OpenStream();
        Assert.NotEqual(0, s);
        _miles.AIL_start_stream(s);
        Assert.Equal([.. Enumerable.Range(0, 100000).Select(Heard), 0, 0, 0], Right(100003));
    }

    [Fact]
    public void ThePassesFollowEachOtherWithoutAGap()
    {
        s_file = Ramp(1500);
        nint s = OpenStream();
        _miles.AIL_start_stream(s);
        _miles.AIL_set_stream_loop_block(s, 0, -1);
        _miles.AIL_set_stream_loop_count(s, 3);
        Assert.Equal([.. Enumerable.Range(0, 4500).Select(i => Heard(i % 1500)), 0], Right(4501));
        Assert.Equal(1, _miles.AIL_stream_loop_count(s));
        _miles.AIL_start_stream(s);
        _miles.AIL_set_stream_loop_count(s, 0);
        Assert.Equal(Heard(1499), Right(150000)[149999]);
    }

    [Fact]
    public void ThePositionAndThePauseHold()
    {
        s_file = Ramp(16000);
        nint s = OpenStream();
        _miles.AIL_start_stream(s);
        _miles.AIL_set_stream_ms_position(s, 1000);
        int total, current;
        _miles.AIL_stream_ms_position(s, &total, &current);
        Assert.Equal((2000, 1000), (total, current));
        Assert.Equal([Heard(8000), Heard(8001)], Right(2));
        _miles.AIL_pause_stream(s, 1);
        Assert.Equal([0, 0], Right(2));
        _miles.AIL_pause_stream(s, 0);
        Assert.Equal([Heard(8002)], Right(1));
    }

    [Fact]
    public void AdpcmIsReadBlockByBlock()
    {
        // The block of EnbMilesMixerTests, worked out there by hand.
        byte[] block = [0, 8, 0, 0, 0x07, 0x08, 0, 0];
        s_file = Wave(0x11, 1, 4, 8000, 8, [.. block, .. block]);
        nint s = OpenStream();
        _miles.AIL_start_stream(s);
        int[] decoded = [2048, 2059, 2061, 2060, 2061, 2062, 2063, 2064, 2065];
        short[] once = [.. decoded.Select(v => (short)v)];
        Assert.Equal([.. once, .. once, 0], Right(19));
    }

    // MPEG 1 layer III, 128 kbit/s, 44100 Hz, mono, no CRC: 417 bytes a frame, 1152 samples; an empty side info is silence.
    private static byte[] SilentMp3(int frames)
    {
        byte[] file = new byte[417 * frames];
        for (int i = 0; i < frames; i++) new byte[] { 0xFF, 0xFB, 0x90, 0xC0 }.CopyTo(file, i * 417);
        return file;
    }

    // ---- An MP3 in the client's memory, as the sound of a 2D sample. ----

    private int SetSample(byte* bytes, int count, string name)
    {
        fixed (byte* n = System.Text.Encoding.ASCII.GetBytes(name + "\0")) return _miles.AIL_set_named_sample_file(_sample, n, bytes, count, 0);
    }

    // One of Next's own speeches: mono, 48 kbit/s or so; what matters is that it is a real one.
    internal static byte[] Speech(string name)
    {
        string? at = AppContext.BaseDirectory;
        while (at != null && !Directory.Exists(Path.Combine(at, "src", "EnbNext.App"))) at = Path.GetDirectoryName(at);
        return File.ReadAllBytes(Path.Combine(at!, "src", "EnbNext.App", "Assets", "Audio", "CharacterCreation", name));
    }

    [Fact]
    public void AnMp3InMemoryIsTheSameSoundAsItsStream()
    {
        s_file = Speech("jenquai-seeker-1.mp3");
        fixed (byte* bytes = s_file)
        {
            Assert.Equal(0, SetSample(bytes, s_file.Length, "a.wav"));   // by its head it is none
            Assert.Equal(1, SetSample(bytes, s_file.Length, "A.MP3"));
            int rate = _miles.AIL_sample_playback_rate(_sample), total, current;
            Assert.True(rate > 8000);
            _miles.AIL_sample_ms_position(_sample, &total, &current);
            Assert.Equal([0, 0, 0], Right(3));                           // it was not started
            _miles.AIL_start_sample(_sample);
            short[] sample = Right(16000);
            Assert.True(sample.Max() > 1000);                            // and it is heard
            _miles.AIL_sample_ms_position(_sample, null, &current);
            Assert.InRange(current, 1999, 2001);
            _miles.AIL_stop_sample(_sample);
            Assert.Equal([0, 0], Right(2));
            _miles.AIL_resume_sample(_sample);
            Assert.Contains(Right(8000), v => v != 0);
            _miles.AIL_start_sample(_sample);                            // from the beginning
            _miles.AIL_sample_ms_position(_sample, null, &current);
            Assert.Equal(0, current);
            // Not to the last bit: the place between two frames stays over a start, and the decoder gives its first frames differently after a seek.
            Assert.InRange(Right(16000).Max(), sample.Max() * 0.9, sample.Max() * 1.1);
            _miles.AIL_set_sample_ms_position(_sample, 1000);
            Assert.Contains(Right(8), v => v != 0);                      // it plays on
            _miles.AIL_sample_ms_position(_sample, null, &current);
            Assert.InRange(current, 1000, 1002);
            _miles.AIL_end_sample(_sample);
            Assert.Equal([0, 0], Right(2));
            _miles.AIL_init_sample(_sample);
            _miles.AIL_start_sample(_sample);
            Assert.Equal([0, 0], Right(2));                              // it has no sound any more
            nint s = OpenStream();
            int streamTotal;
            _miles.AIL_stream_ms_position(s, &streamTotal, null);
            Assert.Equal(streamTotal, total);
            _miles.AIL_start_stream(s);
            Assert.Equal(sample, Right(16000));
        }
        Assert.Equal(1, s_open);   // the sample opened no file
    }

    [Fact]
    public void TheDecoderOfAnMp3InMemoryGoesWithItsSound()
    {
        s_file = SilentMp3(4);
        byte[] wave = Ramp(100);
        fixed (byte* bytes = s_file) fixed (byte* pcm = wave)
        {
            for (int i = 0; i < 3; i++) SetSample(bytes, s_file.Length, "a.mp3");
            Assert.Equal(1, _miles.Decoders);        // another sound
            SetSample(pcm, wave.Length, "a.wav");
            Assert.Equal(0, _miles.Decoders);
            SetSample(bytes, s_file.Length, "a.mp3");
            _miles.AIL_init_sample(_sample);
            Assert.Equal(0, _miles.Decoders);
            SetSample(bytes, s_file.Length, "a.mp3");
            nint s = OpenStream();
            Assert.Equal(1, _miles.Decoders);        // the stream's
            _miles.AIL_close_stream(s);
            SetSample(bytes, s_file.Length, "a.mp3");
            _miles.AIL_release_sample_handle(_sample);
            Assert.Equal(0, _miles.Decoders);
        }
    }

    [Fact]
    public void AnMp3InMemoryPlaysItsPassesAndEnds()
    {
        s_file = SilentMp3(4);   // 104 ms
        byte[] wave = Ramp(100);
        fixed (byte* bytes = s_file) fixed (byte* pcm = wave)
        {
            Assert.Equal(1, SetSample(bytes, s_file.Length, "a.mp3"));
            int total, current;
            _miles.AIL_sample_ms_position(_sample, &total, null);
            Assert.Equal(104, total);                                    // 417 * 4 bytes, 16000 a second: 104.25
            _miles.AIL_set_sample_loop_count(_sample, 3);
            Assert.Equal(3, _miles.AIL_sample_loop_count(_sample));
            _miles.AIL_start_sample(_sample);
            Right(8000);
            Assert.Equal(1, _miles.AIL_sample_loop_count(_sample));
            _miles.AIL_sample_ms_position(_sample, null, &current);
            Assert.Equal(104, current);                                  // done: at the end
            _miles.AIL_set_sample_loop_count(_sample, 0);
            _miles.AIL_start_sample(_sample);
            Right(8000);
            _miles.AIL_sample_ms_position(_sample, null, &current);
            Assert.NotEqual(104, current);                               // for ever
            Assert.Equal(1, SetSample(pcm, wave.Length, "a.wav"));       // a sample that plays goes on with the new sound, and so do its passes
            Assert.Equal([Heard(0), Heard(1)], Right(2));
            Assert.Equal(0, _miles.AIL_sample_loop_count(_sample));
            Assert.Equal(0, SetSample(pcm, wave.Length, "a.mp3"));       // no frames of an MP3 in it
            _miles.AIL_release_sample_handle(_sample);
            Right(10);
        }
    }

    [Fact]
    public void AnMp3HasItsLengthAndEnds()
    {
        s_file = SilentMp3(40);
        nint s = OpenStream();
        Assert.NotEqual(0, s);
        Assert.Equal(44100, _miles.AIL_stream_playback_rate(s));
        int total, current;
        _miles.AIL_stream_ms_position(s, &total, &current);
        // By the bytes of the file and the 128000 bits of its first frame, not by its frames: 16680 * 1000 / 16000 = 1042.5, to the even one.
        Assert.Equal((1042, 0), (total, current));
        _miles.AIL_start_stream(s);
        Assert.All(Right(20000), v => Assert.Equal(0, v));
        _miles.AIL_stream_ms_position(s, &total, &current);
        Assert.Equal(total, current);
    }

    [Fact]
    public void MixingAStreamAllocatesNothing()
    {
        foreach (byte[] file in new[] { Ramp(20000), SilentMp3(40) })
        {
            s_file = file;
            nint s = OpenStream();
            _miles.AIL_start_stream(s);
            _miles.AIL_set_stream_loop_count(s, 0);
            short[] output = new short[2048];
            fixed (short* p = output)
            {
                for (int i = 0; i < 100; i++) _miles.Mix(p, 1024);
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 200; i++) _miles.Mix(p, 1024);
                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            _miles.AIL_close_stream(s);
        }
    }

    private static bool ComesBack(Action work)
    {
        var thread = new Thread(() => work()) { IsBackground = true };
        thread.Start();
        return thread.Join(60000);
    }

    [Fact]
    public void ALoopingFileThatGivesNoFramesAnyMoreEnds()
    {
        s_file = Ramp(3000);
        nint s = OpenStream();
        _miles.AIL_start_stream(s);
        _miles.AIL_set_stream_loop_count(s, 0);
        Right(10);
        s_dry = true;
        short[] last = [1];
        Assert.True(ComesBack(() => { for (int i = 0; i < 40; i++) Right(1024); last = Right(100); }), "The mix did not come back.");
        Assert.All(last, v => Assert.Equal(0, v));
        // Started again it is silent and ends again.
        _miles.AIL_set_stream_loop_count(s, 0);
        _miles.AIL_start_stream(s);
        Assert.True(ComesBack(() => Right(5000)));
        Assert.Equal(1, _miles.AIL_stream_loop_count(s));
    }

    [Fact]
    public void ACallerThatHoldsTheLockNeverWaitsForTheMixingThread()
    {
        // The client's way: AIL_lock, some stream calls, AIL_unlock, while the mixing thread runs; and the delayed release, whose thread
        // takes a lock of its own first and AIL_lock_mutex then.
        s_file = Ramp(60000);
        bool stop = false;
        object list = new();
        var mixer = new Thread(() => { short* p = stackalloc short[256]; while (!Volatile.Read(ref stop)) _miles.Mix(p, 128); }) { IsBackground = true };
        var releaser = new Thread(() => { while (!Volatile.Read(ref stop)) lock (list) { _miles.AIL_lock_mutex(); Thread.SpinWait(200); _miles.AIL_unlock_mutex(); } }) { IsBackground = true };
        var client = new Thread(() =>
        {
            for (int i = 0; i < 1500; i++)
            {
                _miles.AIL_lock();
                nint s = OpenStream();
                _miles.AIL_start_stream(s);
                _miles.AIL_set_stream_loop_count(s, 0);
                _miles.AIL_unlock();
                if (i % 3 == 0) Thread.Yield();
                _miles.AIL_lock();
                _miles.AIL_set_stream_ms_position(s, i);
                Thread.SpinWait(i % 7 * 100);
                _miles.AIL_start_stream(s);
                lock (list) { }
                _miles.AIL_close_stream(s);
                _miles.AIL_unlock();
            }
        }) { IsBackground = true };
        mixer.Start(); releaser.Start(); client.Start();
        try { Assert.True(client.Join(120000), "The client waits for ever."); }
        finally { Volatile.Write(ref stop, true); }   // else two threads run on beside all other tests
        Assert.True(mixer.Join(60000) && releaser.Join(60000), "The mix or the release waits for ever.");
        Assert.Equal(0, s_open);   // every file was closed, by the client or by the mixing thread
    }

    [Fact]
    public void APlaceSetBeforeTheStartCountsAndGoingOnStarts()
    {
        s_file = Ramp(16000);
        nint s = OpenStream();
        _miles.AIL_set_stream_ms_position(s, 500);
        _miles.AIL_start_stream(s);
        Assert.Equal([Heard(4000)], Right(1));
        _miles.AIL_start_stream(s);   // something was decoded: from the beginning
        Assert.Equal([Heard(0)], Right(1));
        _miles.AIL_close_stream(s);
        s = OpenStream();
        _miles.AIL_pause_stream(s, 0);
        Assert.Equal([Heard(0)], Right(1));
    }

    [Theory]
    [InlineData(18432, true)]    // 36864 bytes and one frame less than three buffers of 8192 and 0x3000 more: read whole
    [InlineData(18432, false)]
    public void APlaceSetInAPauseEndsItUnlessTheFileIsReadWhole(int frames, bool whole)
    {
        s_file = Ramp(whole ? frames - 1 : frames);
        nint s = OpenStream();
        _miles.AIL_start_stream(s);
        Right(1);
        _miles.AIL_pause_stream(s, 1);
        _miles.AIL_set_stream_ms_position(s, 1000);
        Assert.Equal([0], Right(1));
        _miles.AIL_pause_stream(s, 0);   // both go on from the new place, one by going on and one by a start
        Assert.Equal([Heard(8000)], Right(1));
    }

    //

    [Theory]
    [InlineData(0xFFFFFFF8u)]   // 32 bits of it lead back to the same chunk
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0x7FFFFFF0u)]
    [InlineData(5000u)]
    public void AChunkThatEndsBehindTheFileIsNoSound(uint size)
    {
        s_file = Ramp(100);
        BitConverter.TryWriteBytes(s_file.AsSpan(16), size);
        nint s = 1;
        Assert.True(ComesBack(() => s = OpenStream()), "The open did not come back.");
        Assert.Equal(0, s);
        Assert.Equal(0, s_open);
    }

    [Theory]
    [InlineData(0x11, 60, 4, 8000)]
    [InlineData(0x11, 1, 16, 8000)]
    [InlineData(1, 1, 16, 1000000)]
    [InlineData(1, 1, 16, -8000)]
    public void AStreamWithAHeadThatNoSoundHasDoesNotOpen(int format, int channels, int bits, int rate)
    {
        s_file = Wave(format, channels, bits, rate, 8, new byte[4000]);
        Assert.Equal(0, OpenStream());
        Assert.Equal(0, s_open);
    }

    private static readonly int[] s_reading = new int[4096];
    private static int s_twice, s_slow;

    private static uint SlowRead(nint handle, void* to, uint bytes)
    {
        if (Interlocked.Increment(ref s_reading[handle]) > 1) Interlocked.Increment(ref s_twice);
        Interlocked.Increment(ref s_slow);
        Thread.Sleep(2);
        int n = Math.Max(0, Math.Min((int)bytes, s_file.Length - s_at[handle]));
        if (n > 0) s_file.AsSpan(s_at[handle], n).CopyTo(new Span<byte>(to, n));
        s_at[handle] += n;
        Interlocked.Decrement(ref s_reading[handle]);
        return (uint)n;
    }

    [Fact]
    public void AfterTheDriverIsOpenedAgainTheOldThreadTouchesNoStream()
    {
        s_twice = s_slow = 0;
        s_file = Ramp(60000);
        var miles = new EnbMilesSoftwareDevice();
        nint driver = EnbOpenAlMilesDeviceTests.OpenDriver(miles);
        miles.AIL_set_file_callbacks(&Open, &Close, &Seek, &SlowRead);
        nint Play()
        {
            byte name = 0;
            nint s = miles.AIL_open_stream_by_sample(driver, miles.AIL_allocate_sample_handle(driver), &name, 0);
            miles.AIL_start_stream(s);
            miles.AIL_set_stream_loop_count(s, 0);
            return s;
        }
        var old = new EnbOpenAlMilesDevice(miles, 44100, openDevice: false);
        Play();
        while (Volatile.Read(ref s_slow) < 5) Thread.Sleep(1);
        EnbOpenAlMilesDevice? output = null;
        Assert.True(ComesBack(() =>
        {
            // The order of 009EF140, all of it under AIL_lock.
            miles.AIL_lock();
            Thread.Sleep(50);
            old.Stop(wait: false);
            miles.AIL_waveOutClose(driver);
            driver = EnbOpenAlMilesDeviceTests.OpenDriver(miles);
            for (int i = 0; i < 6; i++) Play();
            output = new EnbOpenAlMilesDevice(miles, 44100, openDevice: false);
            miles.AIL_unlock();
        }));
        EnbOpenAlMilesDeviceTests.WaitForPieces(output!, 20);
        old.Dispose();
        output!.Dispose();
        miles.AIL_waveOutClose(driver);
        Assert.Equal(0, s_twice);
        Assert.Equal(0, s_open);   // the stream closed while it was decoded gave its file back too
    }

    [Fact]
    public void BrokenFilesNeitherHangNorThrow()
    {
        byte[] adpcm = Wave(0x11, 1, 4, 44100, 64, new byte[6000]), pcm = Ramp(3000), mp3 = SilentMp3(40);
        var random = new Random(1);
        int round = 0;
        Exception? thrown = null;
        Assert.True(ComesBack(() =>
        {
            try
            {
                for (; round < 1500; round++)
                {
                    byte[] file = [.. (round % 3) switch { 0 => mp3, 1 => adpcm, _ => pcm }];
                    int changes = 1 << random.Next(0, 9);
                    for (int i = 0; i < changes; i++) file[random.Next(round % 3 == 0 ? file.Length : 60)] = (byte)random.Next(256);
                    if (random.Next(4) == 0) file = file[..random.Next(1, file.Length)];
                    s_file = file;
                    s_files = 0;
                    nint s = OpenStream();
                    if (s == 0) continue;
                    _miles.AIL_start_stream(s);
                    _miles.AIL_set_stream_loop_count(s, round % 2);
                    Right(20000);
                    _miles.AIL_set_stream_ms_position(s, random.Next(2000));
                    Right(5000);
                    _miles.AIL_close_stream(s);
                }
            }
            catch (Exception e) { thrown = e; }
        }), $"Round {round} hangs.");
        Assert.True(thrown == null, $"Round {round}: {thrown}");
        Assert.Equal(0, s_open);
    }

    [Fact]
    public void AFileThatDoesNotOpenGivesZeroAndEveryCallTakesZero()
    {
        Assert.Equal(0, OpenStream("-"));
        s_file = new byte[100];
        Assert.Equal(0, OpenStream());
        Assert.Equal(0, s_open);   // the refused file is closed again
        int total = 5, current = 6;
        _miles.AIL_start_stream(0); _miles.AIL_pause_stream(0, 1); _miles.AIL_set_stream_pan(0, 3); _miles.AIL_set_stream_volume(0, 3);
        _miles.AIL_set_stream_loop_block(0, 0, -1); _miles.AIL_set_stream_loop_count(0, 1); _miles.AIL_set_stream_ms_position(0, 1);
        _miles.AIL_set_stream_playback_rate(0, 1); _miles.AIL_stream_ms_position(0, &total, &current); _miles.AIL_close_stream(0);
        Assert.Equal((5, 6, -1, -1, -1, -1), (total, current, _miles.AIL_stream_pan(0), _miles.AIL_stream_volume(0), _miles.AIL_stream_loop_count(0), _miles.AIL_stream_playback_rate(0)));
    }

    [Fact]
    public void ClosingGivesTheFileBackAndAReleasedSampleSilencesItsStream()
    {
        s_file = Ramp(1000);
        nint s = OpenStream();
        Assert.Equal(1, s_open);
        _miles.AIL_start_stream(s);
        _miles.AIL_release_sample_handle(_sample);
        Assert.Equal([0, 0], Right(2));
        _miles.AIL_close_stream(s);
        _miles.AIL_close_stream(s);
        Assert.Equal(0, s_open);
    }
}
