using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The mixer's output thread without a device: the mix goes on by the clock.</summary>
public sealed unsafe class EnbOpenAlMilesDeviceTests
{
    /// <summary>An emergency brake, not a measure: other runs beside this one can take the whole machine.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    internal static nint OpenDriver(EnbMilesSoftwareDevice miles)
    {
        var format = new EnbMilesWaveFormat { SamplesPerSecond = 44100 };
        nint driver;
        Assert.Equal(0, miles.AIL_waveOutOpen(&driver, null, -1, &format));
        return driver;
    }

    internal static void WaitForPieces(EnbOpenAlMilesDevice output, long pieces)
    {
        var patience = System.Diagnostics.Stopwatch.StartNew();
        while (output.PiecesMixed < pieces)
        {
            Assert.True(patience.Elapsed < Patience, $"{output.PiecesMixed} pieces");
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void WithoutAnOutputTheMixGoesOnByTheClock()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        var time = System.Diagnostics.Stopwatch.StartNew();
        using (var output = new EnbOpenAlMilesDevice(miles, 44100, openDevice: false))
        {
            Assert.False(output.HasOutput);
            WaitForPieces(output, 10);
            // 10 pieces of 1024 frames are 232 ms: never faster than the clock.
            Assert.True(time.ElapsedMilliseconds >= 230, $"{time.ElapsedMilliseconds} ms");
        }
        miles.AIL_waveOutClose(driver);
    }

    [Fact]
    public void TheOutputIsStoppedByACallerThatHoldsTheLock()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        EnbOpenAlMilesDevice? output = null;
        var client = new Thread(() =>
        {
            miles.AIL_lock();
            output = new EnbOpenAlMilesDevice(miles, 44100, openDevice: false);   // as AIL_waveOutOpen does
            Thread.Sleep(100);   // the thread has something to mix by now, and waits
            output.Stop(wait: false);   // as AIL_waveOutClose does
            miles.AIL_waveOutClose(driver);
            miles.AIL_unlock();
        }) { IsBackground = true };
        client.Start();
        Assert.True(client.Join(Patience), "The caller waits for ever.");
        output!.Dispose();
    }

    /// <summary>An output that plays by the test's time, and can go away and come back.</summary>
    private sealed class FakeOutput : IEnbMixOutput
    {
        public volatile bool There = true, NewDefault;
        public volatile int Opened, Closed, Asked, Time;   // Time in pieces: one is 1/8 s at 8192 Hz
        public readonly ManualResetEventSlim Gate = new(true);
        private int _start, _queued;

        public volatile int Readings, ReadingsAtFirst;
        public double Seconds() { Readings++; return Time / 8.0; }

        public bool Open(int rate, int pieces, int pieceFrames)
        {
            if (Asked == 0) ReadingsAtFirst = Readings;
            Asked++;
            if (!Gate.Wait(Patience * 3)) return false;
            if (!There) return false;
            (_start, _queued) = (Time, 0);
            Opened++;
            return true;
        }
        public int Free() => There ? Math.Min(EnbOpenAlMilesDevice.Pieces, EnbOpenAlMilesDevice.Pieces - _queued + Time - _start) : -1;
        public void Queue(short* piece) => _queued++;
        public void Play() { }
        public volatile bool Breaks;
        public bool FollowDefault() { if (Breaks) { Breaks = false; throw new NotSupportedException("The driver is gone."); } if (!NewDefault) return true; NewDefault = false; return false; }
        public void Close() => Closed++;
    }

    private static void WaitFor(Func<bool> what, string text)
    {
        var patience = System.Diagnostics.Stopwatch.StartNew();
        while (!what())
        {
            Assert.True(patience.Elapsed < Patience, text);
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void AnOutputThatGoesAndComesBackLosesNoPosition()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        var fake = new FakeOutput();
        using (var output = new EnbOpenAlMilesDevice(miles, 8192, fake, fake.Seconds))
        {
            // The mix is where the clock is, and further by what is queued while there is an output. Exact: the time is the test's.
            void To(int time, int ahead)
            {
                while (fake.Time < time)
                {
                    fake.Time++;
                    WaitFor(() => output.PiecesMixed >= fake.Time + ahead, "The mix stays behind the clock.");
                }
            }
            void Mixed(long pieces)
            {
                WaitFor(() => output.PiecesMixed >= pieces, "The mix stays behind the clock.");
                Assert.Equal(pieces, output.PiecesMixed);
            }
            Mixed(5);
            Assert.True(output.HasOutput);
            To(10, 5);
            Mixed(15);
            fake.There = false;
            WaitFor(() => !output.HasOutput, "The loss was not seen.");
            Mixed(15);          // what was queued counts as heard first
            To(15, 0);
            Mixed(15);
            To(40, 0);
            Mixed(40);
            Assert.True(fake.Asked >= 4, "It is not asked for again each second.");
            // It was asked for at 10, 18, 26 and 34 or a little later, and is at 42 at the earliest: not between these lines, for the time stands.
            int asked = fake.Asked;
            fake.Gate.Reset();  // the opening takes long
            try
            {
                fake.There = true;
                fake.Time += 8;     // within the two seconds that are made up for
                WaitFor(() => fake.Asked > asked, "It is not asked for again.");
                var client = new Thread(() => { miles.AIL_lock(); miles.AIL_unlock(); }) { IsBackground = true };
                client.Start();
                Assert.True(client.Join(Patience), "A caller waits for the opening.");
                Assert.False(output.HasOutput);
                fake.Time += 6;
            }
            finally { fake.Gate.Set(); }   // else the end of the output waits for its thread, which stands there
            WaitFor(() => output.HasOutput, "It did not come back.");
            Mixed(59);          // 54 of the clock and the queue
            Assert.Equal((2, 1), (fake.Opened, fake.Closed));
            fake.NewDefault = true;
            To(74, 0);
            WaitFor(() => fake.Opened == 3 && output.HasOutput, "The new default output is not taken.");
        }
        Assert.Equal((3, 3), (fake.Opened, fake.Closed));
        miles.AIL_waveOutClose(driver);
    }

    // An output that opens, and then 0 is lost at once, 1 throws from Queue; 2 throws from Open.
    private sealed class BadOutput(int how) : IEnbMixOutput
    {
        public volatile int Opened, Closed, Readings, Time;
        public double Seconds() { Readings++; return 100 + Time; }
        public bool Open(int rate, int pieces, int pieceFrames) { Opened++; return how == 2 ? throw new EntryPointNotFoundException("alGenSources") : true; }
        public int Free() => how == 0 ? -1 : 5;
        public void Queue(short* piece) => throw new InvalidOperationException("queue");
        public void Play() { }
        public bool FollowDefault() => true;
        public void Close() => Closed++;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AnOutputThatFailsAtOnceIsAskedForOnceASecond(int how)
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        var bad = new BadOutput(how);
        using (new EnbOpenAlMilesDevice(miles, 44100, bad, bad.Seconds))
            for (int second = 1; second <= 3; second++)
            {
                WaitFor(() => bad.Opened == second, "It is not asked for.");
                int readings = bad.Readings;
                WaitFor(() => bad.Readings > readings + 60, "The thread stands still.");   // many rounds in which the time does not move
                Assert.Equal((second, second), (bad.Opened, bad.Closed));   // one that threw while it opened is closed too
                bad.Time++;
            }
        miles.AIL_waveOutClose(driver);
    }

    [Fact]
    public void ASleepOfThePcIsSkippedAndAFailureEndsNothing()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        var fake = new FakeOutput { There = false };
        using (var output = new EnbOpenAlMilesDevice(miles, 8192, fake, fake.Seconds))
        {
            WaitFor(() => fake.Asked == 1 && fake.Readings > fake.ReadingsAtFirst + 1, "It is not asked for.");   // and the clock has started
            fake.Time += 80000;      // hours: two seconds of it are 16 pieces
            WaitFor(() => output.PiecesMixed >= 16, "The mix stays behind.");
            WaitFor(() => fake.Asked >= 2, "It is not asked for again.");
            Assert.Equal(16, output.PiecesMixed);
            fake.Time += 3;
            WaitFor(() => output.PiecesMixed >= 19, "The mix stays behind.");
            fake.There = true;
            fake.Time += 8;
            WaitFor(() => output.HasOutput, "It did not open.");
            WaitFor(() => output.PiecesMixed >= 32, "The queue is not filled.");
            fake.Breaks = true;
            fake.Time += 8;
            WaitFor(() => fake.Closed == 1 && fake.Opened == 2, "It is not opened again after a failure.");
        }
        miles.AIL_waveOutClose(driver);
    }

    [Fact]
    public void ASleepOfThePcIsSkippedWhereverItFalls()
    {
        for (int sleep = 1; sleep <= 14; sleep++)   // before the clock's reading of that number; a round has a few
        {
            var miles = new EnbMilesSoftwareDevice();
            nint driver = OpenDriver(miles);
            int readings = 0, at = sleep;
            using (var output = new EnbOpenAlMilesDevice(miles, 8192, new FakeOutput { There = false }, () => Interlocked.Increment(ref readings) >= at ? 10000 : 0))
            {
                WaitFor(() => Volatile.Read(ref readings) >= at + 8, "The clock stands still.");
                Assert.True(output.PiecesMixed <= 16, $"{output.PiecesMixed} pieces after a sleep before reading {at}");
            }
            miles.AIL_waveOutClose(driver);
        }
    }

    [Fact]
    public void NoOutputIsOpenedUnlessItIsAskedFor()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = OpenDriver(miles);
        Assert.Null(miles.Output);
        miles.AIL_waveOutClose(driver);
    }
}

/// <summary>A test that needs the PC's sound output says so when there is none.</summary>
public sealed class SoundOutputFactAttribute : FactAttribute
{
    public SoundOutputFactAttribute() { if (EnbDefaultSoundDevice.Current() == 0) Skip = "Windows has no default sound output here."; }
}

[Collection(OpenAlDeviceCollection.Name)]
public sealed unsafe class EnbOpenAlMilesLoopbackTests
{
    /// <summary>OpenAL Soft's loopback device: no sound output is used, the test takes what would be played.</summary>
    [Fact]
    public void TheOutputPlaysTheMixAsItIs()
    {
        var output = new EnbAlMixOutput(1, loopback: true);
        Assert.True(output.Open(44100, 5, 1024));
        short[] mix = new short[5 * 2048], heard = new short[5 * 2048];
        var random = new Random(3);
        for (int i = 0; i < mix.Length; i++) mix[i] = (short)random.Next(-32768, 32768);
        for (int round = 0; round < 2; round++)
        {
            Assert.Equal(5, output.Free());
            fixed (short* p = mix, q = heard)
            {
                for (int i = 0; i < 5; i++) output.Queue(p + i * 2048);
                output.Play();   // the second round starts a source that ran dry
                Assert.Equal(0, output.Free());
                output.Render(q, 5 * 1024);
            }
            // The device works in 32-bit float: the last bit may round. OpenAL Soft fades a source in over its first samples.
            for (int i = 256; i < mix.Length; i++) Assert.True(Math.Abs(mix[i] - heard[i]) <= 1, $"round {round} sample {i}: {mix[i]} heard as {heard[i]}");
            Assert.True(output.FollowDefault());
        }
        output.Close();
        var field = typeof(EnbAlMixOutput).GetField("_buffers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var names = new ReadOnlySpan<uint>(System.Reflection.Pointer.Unbox(field.GetValue(output)!), 5);
        Assert.False(names.ContainsAnyExcept(0u));   // a later opening that fails must not delete the old ones again
        Assert.True(output.Open(22050, 5, 1024));   // after a loss it opens again
        Assert.True(names.ContainsAnyExcept(0u));
        output.Close();
    }
}

/// <summary>The one test that opens the PC's output: at volume 0 and with nothing playing.</summary>
[Collection(OpenAlDeviceCollection.Name)]
[Trait("Category", "AudioDevice")]
public sealed unsafe class EnbOpenAlMilesRealDeviceTests
{
    [SoundOutputFact]
    public void TheDriverOpensAndClosesTheOutputInSilence()
    {
        var miles = new EnbMilesSoftwareDevice { OutputGain = 0 };
        nint driver = EnbOpenAlMilesDeviceTests.OpenDriver(miles);
        EnbOpenAlMilesDevice output = miles.Output!;
        // More than what is queued at the start: the pieces come back and are filled again.
        EnbOpenAlMilesDeviceTests.WaitForPieces(output, EnbOpenAlMilesDevice.Pieces + 5);
        Assert.True(output.HasOutput, "Windows has a default output, but it did not open.");
        miles.AIL_waveOutClose(driver);
        Assert.Null(miles.Output);
        long mixed = output.PiecesMixed;
        Thread.Sleep(60);
        Assert.Equal(mixed, output.PiecesMixed);
    }
}
