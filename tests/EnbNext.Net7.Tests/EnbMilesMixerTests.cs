using System.Runtime.InteropServices;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The software mixer. The expected values are worked out here by hand from the gain rule and the public IMA ADPCM
/// rule, not by the mixer's functions. No sound device is opened.</summary>
public sealed unsafe class EnbMilesMixerTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private const int FileRoom = 65536;
    private readonly byte* _files = (byte*)NativeMemory.AllocZeroed(FileRoom);
    private int _filesUsed;
    private readonly nint _driver;

    public EnbMilesMixerTests()
    {
        var format = new EnbMilesWaveFormat { FormatTag = 1, Channels = 2, SamplesPerSecond = 8000, BitsPerSample = 16 };
        nint driver;
        Assert.Equal(0, _miles.AIL_waveOutOpen(&driver, null, -1, &format));
        _driver = driver;
    }

    public void Dispose()
    {
        _miles.AIL_waveOutClose(_driver);
        NativeMemory.Free(_files);
    }

    private (nint File, int Size) Wave(int format, int channels, int bits, int rate, int blockSize, byte[] data)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + data.Length); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)format); w.Write((short)channels); w.Write(rate);
        w.Write(rate * blockSize); w.Write((short)blockSize); w.Write((short)bits);
        w.Write("data"u8); w.Write(data.Length); w.Write(data);
        byte[] all = stream.ToArray();
        Assert.True(_filesUsed + all.Length <= FileRoom);
        nint p = (nint)(_files + _filesUsed);
        _filesUsed += all.Length + 15 & ~15;
        Marshal.Copy(all, 0, p, all.Length);
        return (p, all.Length);
    }

    private nint Sample((nint File, int Size) wave)
    {
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        _miles.AIL_init_sample(s);
        Assert.Equal(1, _miles.AIL_set_named_sample_file(s, null, (void*)wave.File, wave.Size, 0));
        return s;
    }

    private nint Mono16(int rate, params short[] frames) =>
        Sample(Wave(1, 1, 16, rate, 2, MemoryMarshal.AsBytes<short>(frames).ToArray()));

    private short[] Mix(int frames)
    {
        short[] output = new short[frames * 2];
        fixed (short* p = output) _miles.Mix(p, frames);
        return output;
    }

    private short[] Right(int frames) => [.. Mix(frames).Where((_, i) => i % 2 == 1)];

    [Theory]
    // Volume, pan, and 16384 through the gain: pan 64 weighs 128 on the right (127*128/8 = 2032, so 2047) and 63 -> 128 on the left.
    [InlineData(127, 64, 16384, 16384)]   // 2047 on both sides is taken as 1
    [InlineData(127, 0, 16376, 0)]        // on one side it is not: 16384 * 2047 / 2048
    [InlineData(100, 64, 12800, 12800)]   // 100*128/8 = 1600
    [InlineData(100, 0, 12800, 0)]
    [InlineData(100, 127, 0, 12800)]
    [InlineData(100, 10, 12800, 2000)]    // 20*100/8 = 250
    [InlineData(3, 1, 384, 0)]            // 2*3/8 = 0
    public void VolumeAndPanGiveTheTwoGains(int volume, int pan, int left, int right)
    {
        nint s = Mono16(8000, 16384, 16384);
        _miles.AIL_set_sample_volume(s, volume);
        _miles.AIL_set_sample_pan(s, pan);
        _miles.AIL_start_sample(s);
        Assert.Equal([(short)left, (short)right], Mix(1));
    }

    [Fact]
    public void TheSumOfAllSamplesIsHeldAtTheEnds()
    {
        for (int i = 0; i < 3; i++) _miles.AIL_start_sample(Mono16(8000, 30000, -30000));
        Assert.Equal([32767, 32767, -32768, -32768, 0, 0], Mix(3));
    }

    [Fact]
    public void HalfTheRateGivesTheFramesBetween()
    {
        nint s = Mono16(4000, 0, 2048, 4096);
        _miles.AIL_start_sample(s);
        // Lines from the frame before (silence at first) to the next one, so it is one frame late and the last frame itself is not reached.
        Assert.Equal([0, 0, 0, 1024, 2048, 3072, 0], Right(7));
    }

    [Fact]
    public void TheLoopCountIsTheNumberOfPassesAndZeroIsForEver()
    {
        nint s = Mono16(8000, 2048, 4096);
        _miles.AIL_set_sample_loop_count(s, 2);
        _miles.AIL_start_sample(s);
        Assert.Equal([2048, 4096, 2048, 4096, 0, 0], Right(6));
        _miles.AIL_set_sample_loop_count(s, 0);
        _miles.AIL_start_sample(s);
        Assert.Equal(4096, Right(10000)[9999]);
    }

    [Fact]
    public void StopAndEndKeepThePlaceAndResumeGoesOn()
    {
        nint s = Mono16(8000, 2048, 4096, 6144);
        _miles.AIL_start_sample(s);
        Assert.Equal([2048], Right(1));
        _miles.AIL_stop_sample(s);
        Assert.Equal([0], Right(1));
        _miles.AIL_resume_sample(s);
        Assert.Equal([4096], Right(1));
        _miles.AIL_end_sample(s);
        Assert.Equal([0], Right(1));
        _miles.AIL_resume_sample(s);   // one that is done goes on too
        Assert.Equal([6144, 0], Right(2));
    }

    [Fact]
    public void ThePositionIsInMillisecondsAndLeavesItPlaying()
    {
        short[] ramp = [.. Enumerable.Range(0, 800).Select(i => (short)(i * 16))];
        nint s = Mono16(8000, ramp);
        _miles.AIL_start_sample(s);
        _miles.AIL_set_sample_ms_position(s, 50);
        int total, current;
        _miles.AIL_sample_ms_position(s, &total, &current);
        Assert.Equal((100, 50), (total, current));
        Assert.Equal([6400], Right(1));   // frame 400
    }

    [Fact]
    public void EightBitsHaveTheirMiddleAt128()
    {
        nint s = Sample(Wave(1, 2, 8, 8000, 2, [128, 0, 192, 128]));
        _miles.AIL_start_sample(s);
        // 0 and -32768, then 16384 and 0.
        Assert.Equal([0, -32768, 16384, 0], Mix(2));
    }

    [Fact]
    public void AdpcmIsDecodedBlockByBlock()
    {
        // Two mono blocks of 8 bytes: value and index, then the codes 7, 0, 8, 0, 0, 0, 0, 0 (low half first).
        // Index 0, step 7: code 7 adds 0+7+3+1 = 11, index 8 (step 16); code 0 adds 2, index 7 (step 14); code 8 takes 1, index 6 (13);
        // then code 0 adds 1 (13), 1 (12), 1 (11), 1 (10), 1 (9).
        byte[] block = [0, 8, 0, 0, 0x07, 0x08, 0, 0];
        nint s = Sample(Wave(0x11, 1, 4, 8000, 8, [.. block, .. block]));
        _miles.AIL_start_sample(s);
        int[] decoded = [2048, 2059, 2061, 2060, 2061, 2062, 2063, 2064, 2065];
        short[] once = [.. decoded.Select(v => (short)v)];
        Assert.Equal([.. once, .. once, 0], Right(19));
    }

    [Fact]
    public void AStereoAdpcmBlockHasFourBytesOfEachChannelInTurnAndACutGroupIsNotRead()
    {
        // Heads 1000 and 2000 with index 0 (step 7), then the left channel's four bytes and the right one's. The first code is 4:
        // 7 + (7 >> 3) = 7 on the left, 12 (4 with the sign) takes 7 on the right; index 2 (step 9), and each code 0 after it
        // adds step >> 3 = 1 and takes the index one down.
        byte[] block = [0xE8, 3, 0, 0, 0xD0, 7, 0, 0, 0x04, 0, 0, 0, 0x0C, 0, 0, 0];
        nint s = Sample(Wave(0x11, 2, 4, 8000, 24, [.. block, 0x77, 0x77, 0x77, 0x77]));   // half a group more
        _miles.AIL_start_sample(s);
        int[] left = [1000, 1007, 1008, 1009, 1009, 1009, 1009, 1009, 1009], right = [2000, 1993, 1994, 1995, 1995, 1995, 1995, 1995, 1995];
        short[] expected = [.. left.Zip(right, (l, r) => new[] { (short)l, (short)r }).SelectMany(p => p), 0, 0];
        Assert.Equal(expected, Mix(10));
    }

    [Fact]
    public void ACutFileIsReadToItsOwnEnd()
    {
        var wave = Wave(1, 1, 16, 8000, 2, [1, 0, 2, 0, 3, 0, 4, 0]);
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal(1, _miles.AIL_set_named_sample_file(s, null, (void*)wave.File, 48, 0));   // two of its four frames
        int total;
        _miles.AIL_set_sample_playback_rate(s, 1000);
        _miles.AIL_sample_ms_position(s, &total, null);
        Assert.Equal(2, total);
        Assert.Equal(0, _miles.AIL_set_named_sample_file(s, null, (void*)wave.File, 30, 0));   // cut inside its format
        EnbMilesSoundInfo info;
        *(int*)(wave.File + 4) = 37;   // a chunk is looked for below the number in the head: the data starts at 36
        Assert.Equal(1, _miles.AIL_WAV_info((void*)wave.File, &info));
        Assert.Equal(8u, info.DataLength);   // what the chunk says
        *(int*)(wave.File + 4) = 36;
        Assert.Equal(0, _miles.AIL_WAV_info((void*)wave.File, &info));
    }

    [Fact]
    public void TheHeadOfAWaveIsReadAndOtherMemoryIsNot()
    {
        var wave = Wave(0x11, 1, 4, 22050, 8, new byte[16]);
        EnbMilesSoundInfo info;
        Assert.Equal(1, _miles.AIL_WAV_info((void*)wave.File, &info));
        Assert.Equal((0x11, 16u, 22050u, 4, 1, 18u, 8u), (info.Format, info.DataLength, info.Rate, info.Bits, info.Channels, info.Samples, info.BlockSize));
        Assert.Equal(wave.File + 44, (nint)info.DataPointer);
        *(byte*)wave.File = (byte)'X';   // RIFF is not looked at, WAVE is
        Assert.Equal(1, _miles.AIL_WAV_info((void*)wave.File, &info));
        *(byte*)(wave.File + 8) = (byte)'X';
        Assert.Equal(0, _miles.AIL_WAV_info((void*)wave.File, &info));
        nint s = _miles.AIL_allocate_sample_handle(_driver);
        Assert.Equal(0, _miles.AIL_set_named_sample_file(s, null, (void*)wave.File, wave.Size, 0));
    }

    [Fact]
    public void TheDriverReadsZeroAtA8AndGivesHandlesUntilItHasNoMore()
    {
        Assert.Equal(0, *(int*)(_driver + 0xA8));
        var handles = new HashSet<nint>();
        for (nint h; (h = _miles.AIL_allocate_sample_handle(_driver)) != 0;) Assert.True(handles.Add(h));
        Assert.Equal(64, handles.Count);
        nint one = handles.First();
        _miles.AIL_release_sample_handle(one);
        Assert.NotEqual(0, _miles.AIL_allocate_sample_handle(_driver));
        Assert.Equal(0, _miles.AIL_allocate_sample_handle(0));
    }

    [Fact]
    public void MixingAllocatesNothing()
    {
        byte[] data = new byte[64];
        nint s = Sample(Wave(0x11, 1, 4, 11025, 8, data));
        _miles.AIL_set_sample_loop_count(s, 0);
        _miles.AIL_start_sample(s);
        short[] output = new short[2048];
        fixed (short* p = output)
        {
            _miles.Mix(p, 1024);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) _miles.Mix(p, 1024);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
