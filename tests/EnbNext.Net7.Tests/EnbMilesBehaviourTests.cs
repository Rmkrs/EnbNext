using System.Runtime.InteropServices;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The mixer behaves as Miles does. Each expected value is worked out by hand from a fact of Miles
/// itself, with the address in Mss32.dll the fact was read at.</summary>
public sealed unsafe class EnbMilesBehaviourTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly byte* _files = (byte*)NativeMemory.AllocZeroed(65536);
    private readonly nint _driver;
    private int _used;

    public EnbMilesBehaviourTests()
    {
        var format = new EnbMilesWaveFormat { SamplesPerSecond = 8000 };
        nint driver;
        Assert.Equal(0, _miles.AIL_waveOutOpen(&driver, null, -1, &format));
        _driver = driver;
    }

    public void Dispose()
    {
        _miles.AIL_waveOutClose(_driver);
        NativeMemory.Free(_files);
    }

    private nint Wave(int format, int channels, int bits, int rate, int blockSize, ReadOnlySpan<byte> data, uint fact = 0)
    {
        byte* p = _files + _used;
        void Text(int at, string text) { for (int i = 0; i < 4; i++) p[at + i] = (byte)text[i]; }
        Text(0, "RIFF"); *(int*)(p + 4) = 48 + data.Length; Text(8, "WAVE");
        Text(12, "fmt "); *(int*)(p + 16) = 16; *(short*)(p + 20) = (short)format; *(short*)(p + 22) = (short)channels; *(int*)(p + 24) = rate;
        *(int*)(p + 28) = rate * blockSize; *(short*)(p + 32) = (short)blockSize; *(short*)(p + 34) = (short)bits;
        Text(36, fact != 0 ? "fact" : "junk"); *(int*)(p + 40) = 4; *(uint*)(p + 44) = fact;
        Text(48, "data"); *(int*)(p + 52) = data.Length;
        data.CopyTo(new Span<byte>(p + 56, data.Length));
        _used += 56 + data.Length + 15 & ~15;
        return (nint)p;
    }

    private nint Mono(int rate, params short[] frames)
    {
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal(1, _miles.AIL_set_named_sample_file(s, null, (void*)Wave(1, 1, 16, rate, 2, MemoryMarshal.AsBytes<short>(frames)), 56 + frames.Length * 2, 0));
        return s;
    }

    private short[] Right(int frames)
    {
        short[] output = new short[frames * 2];
        fixed (short* p = output) _miles.Mix(p, frames);
        return [.. output.Where((_, i) => i % 2 == 1)];
    }

    [Fact]
    public void ANewSampleHasTheDefaults()   // 21113FE0, 21101260
    {
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal((127, 64, 11025, 1), (_miles.AIL_sample_volume(s), _miles.AIL_sample_pan(s), _miles.AIL_sample_playback_rate(s), _miles.AIL_sample_loop_count(s)));
        _miles.AIL_set_sample_volume(s, 300);
        _miles.AIL_set_sample_pan(s, -4);
        Assert.Equal((127, 0), (_miles.AIL_sample_volume(s), _miles.AIL_sample_pan(s)));   // 21114100
        _miles.AIL_set_sample_user_data(s, 2, 9);
        _miles.AIL_init_sample(s);
        Assert.Equal((64, 9), (_miles.AIL_sample_pan(s), _miles.AIL_sample_user_data(s, 2)));
    }

    [Fact]
    public void WithoutASampleOnlyTheLoopCountIsMinusOneAndNoPlaceIsWritten()   // 21114420, 21114920
    {
        int total = 5, current = 6;
        _miles.AIL_sample_ms_position(0, &total, &current);
        Assert.Equal((0, 0, 0, -1, 5, 6), (_miles.AIL_sample_volume(0), _miles.AIL_sample_pan(0), _miles.AIL_sample_playback_rate(0), _miles.AIL_sample_loop_count(0), total, current));
    }

    [Fact]
    public void TheSumIsRoundedDownOnce()   // 2111E27D adds, 2111E3E7 shifts by 11
    {
        for (int i = 0; i < 2; i++)
        {
            nint s = Mono(8000, 1, -1);
            _miles.AIL_set_sample_volume(s, 100);   // 1600
            _miles.AIL_start_sample(s);
        }
        // 2 * 1600 = 3200 is 1.56, and -1.56 goes down to -2. Each alone would be 0 and -1.
        Assert.Equal([1, -2], Right(2));
    }

    [Fact]
    public void AHigherRateIsAveraged()   // 2111B4E2, 2111A972
    {
        nint s = Mono(16000, 1000, 2000, 4000, 6000, 8000, 10000);
        _miles.AIL_start_sample(s);
        // Each output frame covers two frames, one late: (0 + 1000) / 2, (2000 + 4000) / 2, (6000 + 8000) / 2; the 10000 has no partner.
        Assert.Equal([500, 3000, 7000, 0], Right(4));
        s = Mono(16000, 16384, 16384, 16384, 16384);
        _miles.AIL_set_sample_volume(s, 100);
        _miles.AIL_start_sample(s);
        // The gain is 1600 * 0x10020 / 0x20000 = 800.39, so 800: 16384 * 800 / 2048, then twice that.
        Assert.Equal([6400, 12800, 0], Right(3));
    }

    [Fact]
    public void TheGainOfAHigherRateIsTakenFrom0x10020()   // 2111B4E2
    {
        nint s = Mono(12000, 16384, 16384, 16384, 16384, 16384, 16384, 16384, 16384);
        _miles.AIL_set_sample_volume(s, 100);   // 1600: 0x10020 * 1600 / 0x18000 = 1067.2, from 0x10000 it is 1066.7
        _miles.AIL_start_sample(s);
        Assert.Equal([4268, 12804, 12804], Right(3));   // half a frame, then one and a half: 24576 * 1067 >> 11
    }

    [Fact]
    public void AnUnevenHigherRateWeighsTheFramesByWhatIsCovered()
    {
        nint s = Mono(12000, 4096, 8192, 4096, 0);
        _miles.AIL_start_sample(s);
        // 1.5 frames each. First: half of 4096 (the frame before is silence), at 0x8000000 / 0x18000 = 1365 of 2048: 2048 * 1365 >> 11 = 1365.
        // Second: the other half of 4096 and the whole 8192 (and nothing of the next): 10240 * 1365 >> 11 = 6825.
        // Third: the frame before is 4096 and counts whole, and half of the 0: 4096 * 1365 >> 11 = 2730.
        Assert.Equal([1365, 6825, 2730, 0], Right(4));
    }

    [Fact]
    public void ARateThatIsNearlyTheOutputsIsPlayedAsItIs()   // 21112360, preference 0 = 131
    {
        _miles.AIL_start_sample(Mono(8016, 1000, 2000));   // 65667 = 65536 + 131
        Assert.Equal([1000, 2000, 0], Right(3));
        _miles.AIL_start_sample(Mono(8017, 1000, 2000));   // 65675: 139 / 65536 of 1000 is 2, * 2043 >> 11 = 1
        Assert.Equal(1, Right(1)[0]);
    }

    [Fact]
    public void ALoopGoesOnBetweenItsLastAndItsFirstFrame()   // 21112180 keeps the frame before
    {
        nint s = Mono(4000, 2048, 4096);
        _miles.AIL_set_sample_loop_count(s, 2);
        _miles.AIL_start_sample(s);
        Assert.Equal([0, 1024, 2048, 3072, 4096, 3072, 2048, 3072, 0], Right(9));
    }

    [Fact]
    public void TheLoopCountIsCountedDownAndAStartDoesNotSetItBack()   // 21112180, 21114490
    {
        nint s = Mono(8000, 10, 20);
        _miles.AIL_set_sample_loop_count(s, 3);
        _miles.AIL_start_sample(s);
        Assert.Equal([10, 20, 10], Right(3));
        Assert.Equal(2, _miles.AIL_sample_loop_count(s));
        Assert.Equal([20, 10, 20, 0], Right(4));
        Assert.Equal(1, _miles.AIL_sample_loop_count(s));
        _miles.AIL_start_sample(s);
        Assert.Equal([10, 20, 0], Right(3));
    }

    [Theory]
    [InlineData(801, 100)]   // 100.125
    [InlineData(804, 100)]   // 100.5 goes to the even one
    [InlineData(812, 102)]   // 101.5
    public void MillisecondsAreRoundedToTheNearest(int frames, int milliseconds)   // 21114920
    {
        int total;
        _miles.AIL_sample_ms_position(Mono(8000, new short[frames]), &total, null);
        Assert.Equal(milliseconds, total);
    }

    [Fact]
    public void ThePlaceMovesWithTheRateAndOneBehindTheEndEndsTheSound()   // 21114A20, 211143B0
    {
        nint s = Mono(8000, [.. Enumerable.Range(0, 800).Select(i => (short)i)]);
        _miles.AIL_start_sample(s);
        _miles.AIL_set_sample_playback_rate(s, 4000);
        int total, current;
        _miles.AIL_set_sample_ms_position(s, 50);
        _miles.AIL_set_sample_playback_rate(s, 8000);
        _miles.AIL_sample_ms_position(s, &total, &current);
        Assert.Equal((100, 25), (total, current));
        Assert.Equal([200], Right(1));
        _miles.AIL_set_sample_ms_position(s, 5000);
        Assert.Equal([0], Right(1));
        _miles.AIL_set_sample_ms_position(s, 0);
        Assert.Equal([0, 0], Right(2));   // it is done
    }

    [Fact]
    public void AdpcmCountsItsBlocks()   // 21114920, 21114A20, 21114C60
    {
        byte[] block = [0, 8, 0, 0, 0x07, 0x08, 0, 0];   // 9 frames; the first is 2048
        nint file = Wave(0x11, 1, 4, 8000, 8, [.. block, .. block, .. block]);
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal(1, _miles.AIL_set_named_sample_file(s, null, (void*)file, 80, 0));
        int total, current;
        _miles.AIL_start_sample(s);
        Right(10);   // the first block and the head of the second: 12 bytes
        _miles.AIL_sample_ms_position(s, &total, &current);
        Assert.Equal((3, 2), (total, current));   // 8000 * 8 / 9 = 7111 bytes a second: 3.38 and 1.69
        _miles.AIL_set_sample_ms_position(s, 2);  // 14.2 bytes: the third block is the nearest
        Assert.Equal([2048, 2059], Right(2));
        Assert.Equal(7, Right(8).Count(v => v != 0));
        EnbMilesSoundInfo info;
        Assert.Equal(1, _miles.AIL_WAV_info((void*)file, &info));
        Assert.Equal(27u, info.Samples);
        Assert.Equal(1, _miles.AIL_WAV_info((void*)Wave(0x11, 1, 4, 8000, 8, block, fact: 5), &info));
        Assert.Equal(5u, info.Samples);
        Assert.Equal(1, _miles.AIL_WAV_info((void*)Wave(1, 2, 16, 8000, 4, new byte[16]), &info));
        Assert.Equal(8u, info.Samples);   // of both channels
    }

    //
    [Theory]
    [InlineData(0x11, 2, 4, 22050, 1)]
    [InlineData(0x11, 60, 4, 22050, 0)]    // 4 << 30 is 0 in 32 bits, and that was divided by
    [InlineData(0x11, 124, 4, 22050, 0)]
    [InlineData(0x11, 0, 4, 22050, 0)]
    [InlineData(0x11, 1, 16, 22050, 0)]
    [InlineData(1, 3, 16, 22050, 0)]
    [InlineData(1, 1, 12, 22050, 0)]
    [InlineData(1, 1, 0, 22050, 0)]
    [InlineData(1, 1, 16, 0, 0)]
    [InlineData(1, 1, 16, -1, 0)]
    [InlineData(1, 1, 16, 1000000, 0)]
    [InlineData(1, 1, 16, 96000, 1)]
    [InlineData(0x55, 2, 0, 44100, 1)]     // MP3 in a WAVE file has no bits: its head is read, but it is not played from memory
    public void AHeadThatNoSoundHasIsRefused(int format, int channels, int bits, int rate, int answer)
    {
        nint file = Wave(format, channels, bits, rate, 512, new byte[1024]);
        EnbMilesSoundInfo info;
        Assert.Equal(answer, _miles.AIL_WAV_info((void*)file, &info));
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal(format == 0x55 ? 0 : answer, _miles.AIL_set_named_sample_file(s, null, (void*)file, 56 + 1024, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void ARateNoSoundHasCostsNoMoreThanItsBound(int rate)
    {
        nint s = Mono(8000, 100, 200, 300);
        _miles.AIL_set_sample_loop_count(s, 0);
        _miles.AIL_set_sample_playback_rate(s, rate);
        _miles.AIL_start_sample(s);
        Right(1);
        // At most 256 frames of the sound for one of the output: 1000 of the output pass the end at most 256 * 1000 / 3 times.
        _miles.AIL_set_sample_loop_count(s, 100000);
        Right(1000);
        Assert.InRange(_miles.AIL_sample_loop_count(s), 100000 - 256 * 1000 / 3 - 1, 100000);
    }

    [Fact]
    public void ChangingTheRateWhileItPlaysAllocatesNothing()
    {
        nint s = Mono(8000, new short[400]);
        _miles.AIL_set_sample_loop_count(s, 0);
        _miles.AIL_start_sample(s);
        short[] output = new short[2048];
        fixed (short* p = output)
        {
            _miles.Mix(p, 1024);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) { _miles.AIL_set_sample_playback_rate(s, 4000 + i * 200); _miles.Mix(p, 1024); }
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
