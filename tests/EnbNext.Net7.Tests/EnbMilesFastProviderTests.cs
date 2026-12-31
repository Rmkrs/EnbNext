using System.Runtime.InteropServices;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The 3D provider. Expected values by hand from what Miles does.</summary>
public sealed unsafe class EnbMilesFastProviderTests : IDisposable
{
    private const int Frames = 1000;
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly byte* _file = (byte*)NativeMemory.AllocZeroed(44 + Frames * 2);
    private readonly nint _driver, _provider, _listener;

    public EnbMilesFastProviderTests()
    {
        // 16-bit mono at 8000 Hz, every frame 16384.
        "RIFF"u8.CopyTo(new Span<byte>(_file, 4)); *(int*)(_file + 4) = 36 + Frames * 2;
        "WAVEfmt "u8.CopyTo(new Span<byte>(_file + 8, 8)); *(int*)(_file + 16) = 16;
        *(short*)(_file + 20) = 1; *(short*)(_file + 22) = 1; *(int*)(_file + 24) = 8000; *(int*)(_file + 28) = 16000;
        *(short*)(_file + 32) = 2; *(short*)(_file + 34) = 16;
        "data"u8.CopyTo(new Span<byte>(_file + 36, 4)); *(int*)(_file + 40) = Frames * 2;
        new Span<short>(_file + 44, Frames).Fill(16384);

        var format = new EnbMilesWaveFormat { SamplesPerSecond = 8000 };
        nint driver, next = 0, provider;
        byte* name;
        Assert.Equal(0, _miles.AIL_waveOutOpen(&driver, null, -1, &format));
        _driver = driver;
        Assert.Equal(1, _miles.AIL_enumerate_3D_providers(&next, &provider, &name));
        Assert.Equal("Miles Fast 2D Positional Audio", Marshal.PtrToStringAnsi((nint)name));
        _provider = provider;
        Assert.Equal(0, _miles.AIL_enumerate_3D_providers(&next, &provider, &name));
        Assert.Equal(0, _miles.AIL_open_3D_provider(_provider));
        _listener = _miles.AIL_open_3D_listener(_provider);
    }

    public void Dispose()
    {
        _miles.AIL_close_3D_provider(_provider);
        _miles.AIL_waveOutClose(_driver);
        NativeMemory.Free(_file);
    }

    private nint Playing()
    {
        nint s = _miles.AIL_allocate_3D_sample_handle(_provider);
        Assert.Equal(1, _miles.AIL_set_3D_sample_file(s, _file));
        _miles.AIL_set_3D_sample_volume(s, 100);
        _miles.AIL_set_3D_sample_distances(s, 100, 10);
        _miles.AIL_start_3D_sample(s);
        return s;
    }

    private (int Left, int Right) Heard()
    {
        short* output = stackalloc short[2];
        _miles.Mix(output, 1);
        return (output[0], output[1]);
    }

    [Theory]
    // Gain at volume 100: weight 128 -> 1600 -> 12800 of 16384. Straight ahead is pan 63, 90 of 180 degrees: 63 and 64 both weigh 128.
    [InlineData(0, 0, 5, 12800, 12800)]
    [InlineData(5, 0, 0, 0, 12800)]
    [InlineData(-5, 0, 0, 12800, 0)]
    [InlineData(5, 0, 5, 6400, 12800)]      // 45 degrees: 0.70703 of 1 is 45.006 degrees, 31.75 of 127, so pan 127 - 32 = 95; left 32 -> 64 -> 800
    [InlineData(0, 0, 20, 6400, 6400)]      // twice as far is 6.02 dB less: 100 / 1.995 = 50.1 -> volume 50 -> 800
    [InlineData(0, 0, 40, 3200, 3200)]      // 100 / 3.981 = 25.1 -> 25 -> 400
    [InlineData(0, 0, -40, 2176, 2176)]     // behind: 25 * 71 / 100 = 17 -> 272
    [InlineData(0, 0, -5, 9088, 9088)]      // behind: 100 * 71 / 100
    [InlineData(0, 20, 0, 6400, 6400)]      // twice as far, straight up
    [InlineData(4, 0, 3, 5400, 12800)]      // side 0.8 is step 1843, 36.89 degrees, 26.03 of 127: rounded up 27, pan 100; left 27 -> 54 -> 675
    [InlineData(0, 0, 100, 1280, 1280)]     // at the maximum it is heard: 19.93 dB, 10.08 -> 10 -> 160
    [InlineData(0, 0, 100.5, 0, 0)]         // and behind it not
    public void DistanceAndSideGiveTheGains(float x, float y, float z, int left, int right)
    {
        nint s = Playing();
        _miles.AIL_set_3D_position(s, x, y, z);
        Assert.Equal((left, right), Heard());
    }

    [Fact]
    public void TheListenerMovesAndTurnsAllSamples()
    {
        nint s = Playing();
        _miles.AIL_set_3D_position(s, 100, 0, 5);   // 100.1 away
        Assert.Equal((0, 0), Heard());
        _miles.AIL_set_3D_position(_listener, 100, 0, 0);
        Assert.Equal((12800, 12800), Heard());
        _miles.AIL_set_3D_orientation(_listener, 3, 0, 0, 0, 2, 0);   // looking along x: what is at +z is on the left
        Assert.Equal((12800, 0), Heard());
    }

    [Fact]
    public void RightIsUpCrossFace()
    {
        nint s = Playing();
        _miles.AIL_set_3D_position(s, 0, 5, 0);
        _miles.AIL_set_3D_orientation(_listener, 1, 0, 0, 0, 0, 1);   // looking along x with z up: z cross x is y
        Assert.Equal((0, 12800), Heard());
    }

    [Fact]
    public void AStoppedDriverSampleKeepsItsVolumeBeyondTheMaximum()
    {
        nint s = Playing();
        _miles.AIL_set_3D_position(s, 0, 0, 5);
        Assert.Equal((12800, 12800), Heard());
        _miles.AIL_stop_sample(s);   // the driver's sample alone, the 3D one plays on
        _miles.AIL_set_3D_position(s, 0, 0, 200);
        _miles.AIL_resume_sample(s);
        Assert.Equal((12800, 12800), Heard());
    }

    [Theory]
    [InlineData(26000, true)]     // five buffers are filled (the fifth behind frame 24576), and the first already ended the sound
    [InlineData(34000, false)]    // the sixth without a new frame of the sound ends the sample
    public void TheSixthEmptyBufferEndsTheSample(int frames, bool again)
    {
        nint s = Playing();
        short[] output = new short[50000 * 2];
        fixed (short* p = output)
        {
            _miles.Mix(p, frames);
            _miles.AIL_set_3D_sample_offset(s, 0);
            _miles.Mix(p + frames * 2, 50000 - frames);
        }
        Assert.Equal(again, output.AsSpan(frames * 2).ContainsAnyExcept((short)0));
    }

    [Fact]
    public void ASoundOf8BitsFillsABufferOf16384Frames()
    {
        *(int*)(_file + 28) = 8000; *(short*)(_file + 32) = 1; *(short*)(_file + 34) = 8;
        nint s = Playing();
        _miles.AIL_set_3D_sample_loop_count(s, 20);   // 40000 frames
        Heard();
        // 16384 frames are eight passes of 2000 and 384 frames of the ninth.
        Assert.Equal((12u, 384u), (_miles.AIL_3D_sample_loop_count(s), _miles.AIL_3D_sample_offset(s)));
    }

    [Fact]
    public void OffsetAndLengthAreBytesOfTheFile()
    {
        nint s = Playing();
        Assert.Equal(2000u, _miles.AIL_3D_sample_length(s));
        _miles.AIL_set_3D_sample_offset(s, 500);
        Assert.Equal(500u, _miles.AIL_3D_sample_offset(s));
        Heard();
        Assert.Equal(2000u, _miles.AIL_3D_sample_offset(s));   // what is in the buffer counts, and it holds 8192 frames
    }

    [Fact]
    public void ItIsFedWithTwoBuffersAndCountsItsPassesAsItIsFed()
    {
        nint s = Playing();
        _miles.AIL_set_3D_sample_loop_count(s, 20);   // 20000 frames
        Heard();
        // The first 8192 frames are eight passes and 192 frames of the ninth.
        Assert.Equal((12u, 384u), (_miles.AIL_3D_sample_loop_count(s), _miles.AIL_3D_sample_offset(s)));
        Heard();
        Assert.Equal((4u, 768u), (_miles.AIL_3D_sample_loop_count(s), _miles.AIL_3D_sample_offset(s)));
        short[] rest = new short[(20000 - 2) * 2 + 2];
        fixed (short* p = rest) _miles.Mix(p, rest.Length / 2);
        Assert.All(rest[..^2], v => Assert.Equal(12800, v));
        Assert.Equal((0, 0), (rest[^2], rest[^1]));
        Assert.Equal(1u, _miles.AIL_3D_sample_loop_count(s));
        _miles.AIL_start_3D_sample(s);   // the passes that are left: one
        Assert.Equal((12800, 12800), Heard());
        _miles.AIL_stop_3D_sample(s);
        Assert.Equal((0, 0), Heard());
        _miles.AIL_resume_3D_sample(s);
        Assert.Equal((12800, 12800), Heard());
    }

    [Fact]
    public void ANewSoundHasItsDistancesAndIsHeardFromTooFarAwayUntilSomethingMoves()
    {
        nint s = _miles.AIL_allocate_3D_sample_handle(_provider);
        Assert.Equal(1, _miles.AIL_set_3D_sample_file(s, _file));
        Assert.Equal(127, _miles.AIL_3D_sample_volume(s));
        _miles.AIL_set_3D_position(s, 0, 0, 400);   // the maximum is 200, the minimum 1: 51.86 dB, 0.32 -> 0
        _miles.AIL_set_3D_sample_distances(s, 100, 300);   // the wrong way round: 400 / 100 is 12 dB, 31.9 -> 32 -> 512
        _miles.AIL_start_3D_sample(s);
        Assert.Equal((4096, 4096), Heard());
        _miles.AIL_set_3D_sample_volume(s, 127);
        Assert.Equal((0, 0), Heard());
    }

    [Fact]
    public void UserDataBelongsToItsObjectAndTheHandlesEnd()
    {
        nint s = Playing();
        _miles.AIL_set_3D_user_data(s, 0, 7);
        _miles.AIL_set_3D_user_data(_listener, 0, 8);
        Assert.Equal((7, 8), (_miles.AIL_3D_user_data(s, 0), _miles.AIL_3D_user_data(_listener, 0)));
        int count = 1;
        while (_miles.AIL_allocate_3D_sample_handle(_provider) != 0) count++;
        Assert.Equal(16, count);
        count = 0;
        while (_miles.AIL_allocate_sample_handle(_driver) != 0) count++;
        Assert.Equal(48, count);   // the provider took its 16 out of the driver's 64
    }

    [Fact]
    public void ThereIsNoFilter()
    {
        nint next = 0, provider = 5;
        byte* name;
        Assert.Equal(0, _miles.AIL_enumerate_filters(&next, &provider, &name));
        Assert.Equal(0, provider);
        Assert.IsAssignableFrom<IEnbMilesDevice>(_miles);
    }
}
