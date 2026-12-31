using System.Reflection;
using EnbNext.App;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The sound of the ported client. No output is opened here: nothing is audible.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostSoundTests
{
    private static FieldInfo Only => typeof(EnbHostSound).GetField("s_only", BindingFlags.NonPublic | BindingFlags.Static)!;

    // A process has one start; each test is one.
    private static void With(bool muted, Action<EnbHostSound, EnbMilesSoftwareDevice> body, EnbMilesSoftwareDevice? mixer = null)
    {
        using var audio = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        var (device, own, only) = (EnbMiles.Device, EnbWWAudioClass.OwnFiles, Only.GetValue(null));
        audio.Files["sounds.ini"] = "[a_sound]\r\nSoundFilename=hum.wav\r\nSoundType=0\r\n"u8.ToArray();
        Only.SetValue(null, null);
        try
        {
            using var sound = EnbHostSound.Start(AppContext.BaseDirectory, mixer ?? new EnbMilesSoftwareDevice(), muted)!;
            Assert.NotNull(sound);
            Assert.NotSame(device, EnbMiles.Device);
            body(sound, (EnbMilesSoftwareDevice)EnbMiles.Device);
        }
        finally
        {
            Only.SetValue(null, only);
            EnbWWAudioClass.OwnFiles = own;
            EnbMiles.Device = device;
        }
    }

    [Fact]
    public void ItStartsOnceWithTheClientsSoundsAndNexts()
        => With(muted: false, (sound, mixer) =>
        {
            Assert.True(EnbWWAudio.Engine != null);
            Assert.True(EnbSoundLibrary.Find("a_sound"u8) != null);
            Assert.Equal(10, EnbSoundLibrary.Count);
            Assert.True(EnbSoundLibrary.Find(System.Text.Encoding.ASCII.GetBytes(EnbNextSounds.Name("terran-scout", 2))) != null);
            Assert.Null(EnbHostSound.Start(AppContext.BaseDirectory, new EnbMilesSoftwareDevice(), false));
            Assert.Same(mixer, EnbMiles.Device);
            Assert.Null(mixer.OutputGain);
            Assert.Null(mixer.Output);
            sound.Dispose();
            Assert.True(EnbWWAudio.Engine == null);
            Assert.Equal(0, EnbSoundLibrary.Count);
            sound.Dispose();
            Assert.Null(EnbHostSound.Start(AppContext.BaseDirectory, new EnbMilesSoftwareDevice(), false)); // nor after the end
        });

    [Fact]
    public void BehindAnotherWindowItIsQuietWhenThePlayerWantsItSo()
        => With(muted: false, (sound, mixer) =>
        {
            foreach (var (front, quiet, silent) in new[] { (true, false, false), (true, true, false), (false, false, false), (false, true, true), (true, true, false) })
            {
                sound.Front(front, quiet);
                Assert.Equal(silent, mixer.Silent);
            }
        });

    [Fact]
    public void AMutedProcessStaysSo()
        => With(muted: true, (sound, mixer) =>
        {
            Assert.True(mixer.Silent);
            sound.Front(true, false);
            Assert.True(mixer.Silent);
        });

    // The two switches. No output is opened: the mixer that would is only looked at (nothing calls AIL_waveOutOpen while the sound is switched off, as by -NOAUDIO).
    [Theory]
    [InlineData(null, null, 1f, false)]
    [InlineData("1", null, null, false)]
    [InlineData(null, "1", 1f, true)]
    [InlineData("0", "0", 1f, false)]
    public void TheSwitchesOfTodaysClient(string? silent, string? mute, float? gain, bool muted)
    {
        using var audio = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        var (device, own, only) = (EnbMiles.Device, EnbWWAudioClass.OwnFiles, Only.GetValue(null));
        Only.SetValue(null, null);
        EnbWWAudioClass.SetDisabled(true);
        try
        {
            using var sound = EnbHostSound.Start(AppContext.BaseDirectory, name => name switch { "ENB_AUDIO_SILENT" => silent, "ENB_AUDIO_MUTE_OUTPUT" => mute, _ => null })!;
            var mixer = (EnbMilesSoftwareDevice)EnbMiles.Device;
            Assert.Null(mixer.Output);
            Assert.Equal(gain, mixer.OutputGain);
            Assert.Equal(muted, mixer.Silent);
        }
        finally
        {
            EnbWWAudioClass.SetDisabled(false);
            Only.SetValue(null, only);
            EnbWWAudioClass.OwnFiles = own;
            EnbMiles.Device = device;
        }
    }

    private sealed class Card : IEnbMixOutput
    {
        public volatile bool There = true;
        public volatile int Asked, Opened, Closed, Time; // Time in eighths of a second
        public readonly ManualResetEventSlim Answers = new(true);
        public double Seconds() => Time / 8.0;
        public bool Open(int rate, int pieces, int pieceFrames)
        {
            Asked++;
            Answers.Wait();
            if (There) Opened++;
            return There;
        }
        public int Free() => There ? 0 : -1;
        public void Queue(short* piece) { }
        public void Play() { }
        public bool FollowDefault() => true;
        public void Close() => Closed++;
    }

    private static void WaitFor(Func<bool> what, string text)
    {
        var patience = System.Diagnostics.Stopwatch.StartNew();
        while (!what())
        {
            Assert.True(patience.Elapsed < EnbOpenAlMilesDeviceTests.Patience, text);
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void WithoutACardAndWithOneThatGoesAwayTheSoundsRunOn()
    {
        var card = new Card { There = false };
        With(muted: false, (sound, mixer) =>
        {
            var output = mixer.Output!;
            void Later(int time)
            {
                long mixed = output.PiecesMixed;
                card.Time += time;
                WaitFor(() => output.PiecesMixed > mixed, "The sounds stand still.");
            }
            WaitFor(() => card.Asked > 0, "No card is asked for.");
            Later(4);
            Assert.False(output.HasOutput);
            card.There = true;
            WaitFor(() => { card.Time++; Thread.Sleep(5); return output.HasOutput; }, "A card that comes later is not taken.");
            card.There = false;
            WaitFor(() => !output.HasOutput, "The loss was not seen.");
            Later(4);
            card.There = true;
            WaitFor(() => { card.Time++; Thread.Sleep(5); return output.HasOutput; }, "It is not taken again.");
            Assert.Equal((2, 1), (card.Opened, card.Closed));
        }, new EnbMilesSoftwareDevice { OutputOf = (mixer, rate) => new EnbOpenAlMilesDevice(mixer, rate, card, card.Seconds) });
        WaitFor(() => card.Closed == 2, "The card is not let go at the end.");
    }

    [Fact]
    public void ADriverThatNeverAnswersDoesNotKeepTheClientFromEnding()
    {
        var card = new Card();
        card.Answers.Reset();
        EnbOpenAlMilesDevice? output = null;
        try
        {
            With(muted: false, (sound, mixer) =>
            {
                output = mixer.Output!;
                WaitFor(() => card.Asked == 1, "No card is asked for.");
                // The end on a thread of its own, so that this test ends too when it does not.
                Exception? fault = null;
                var end = new Thread(() => { try { sound.Dispose(); } catch (Exception e) { fault = e; } }) { IsBackground = true };
                end.Start();
                bool ended = end.Join(EnbOpenAlMilesDeviceTests.Patience);
                if (!ended) card.Answers.Set();
                Assert.True(ended, "The client waits for the driver.");
                Assert.Null(fault);
                Assert.True(EnbWWAudio.Engine == null);
                Assert.Null(mixer.Output);
            }, new EnbMilesSoftwareDevice { OutputOf = (mixer, rate) => new EnbOpenAlMilesDevice(mixer, rate, card, card.Seconds) });
        }
        finally { card.Answers.Set(); }
        // It answers after all, when what it mixed from is gone long since: the card is closed and the thread ends.
        output!.Dispose();
        Assert.Equal((1, 1), (card.Opened, card.Closed));
    }

    // The engine closes the driver between AIL_lock and AIL_unlock, and then nobody waits for the thread; anybody else waits a second.
    [Fact]
    public void NorDoesACloseWithoutTheLock()
    {
        var card = new Card();
        card.Answers.Reset();
        EnbOpenAlMilesDevice? output = null;
        var miles = new EnbMilesSoftwareDevice { OutputOf = (mixer, rate) => output = new EnbOpenAlMilesDevice(mixer, rate, card, card.Seconds) };
        try
        {
            nint driver = EnbOpenAlMilesDeviceTests.OpenDriver(miles);
            WaitFor(() => card.Asked == 1, "No card is asked for.");
            var end = new Thread(() => miles.AIL_waveOutClose(driver)) { IsBackground = true };
            end.Start();
            Assert.True(end.Join(EnbOpenAlMilesDeviceTests.Patience), "The caller waits for the driver.");
            Assert.Null(miles.Output);
        }
        finally { card.Answers.Set(); }
        output!.Dispose();
        Assert.Equal((1, 1), (card.Opened, card.Closed));
        Assert.Equal(0, output.PiecesMixed);
    }

    [Fact]
    public void ASilentMixRunsOn()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver, wave;
        var format = new EnbMilesWaveFormat { FormatTag = 1, Channels = 2, SamplesPerSecond = 44100, BitsPerSample = 16, BlockAlign = 4 };
        Assert.Equal(0, miles.AIL_waveOutOpen(&driver, &wave, -1, &format));
        try
        {
            nint sample = miles.AIL_allocate_sample_handle(driver);
            // One second of a wave that is never 0: 16 bit, one channel.
            byte[] file = new byte[44 + 88200];
            using (var to = new BinaryWriter(new MemoryStream(file)))
            {
                to.Write("RIFF"u8); to.Write(file.Length - 8); to.Write("WAVEfmt "u8); to.Write(16); to.Write((short)1); to.Write((short)1); to.Write(44100); to.Write(88200); to.Write((short)2); to.Write((short)16);
                to.Write("data"u8); to.Write(88200);
                for (int i = 0; i < 44100; i++) to.Write((short)8000);
            }
            short* piece = stackalloc short[2048];
            bool Heard()
            {
                new Span<short>(piece, 2048).Fill(5);
                miles.Mix(piece, 1024);
                var all = new ReadOnlySpan<short>(piece, 2048);
                Assert.DoesNotContain((short)5, all.ToArray());
                return all.IndexOfAnyExcept((short)0) >= 0;
            }
            fixed (byte* p = file)
            {
                miles.AIL_init_sample(sample);
                Assert.NotEqual(0, miles.AIL_set_named_sample_file(sample, null, p, file.Length, 0));
                miles.AIL_start_sample(sample);
                Assert.True(Heard());
                int total, before, after;
                miles.AIL_sample_ms_position(sample, &total, &before);
                miles.Silent = true;
                for (int i = 0; i < 10; i++) Assert.False(Heard());
                miles.AIL_sample_ms_position(sample, &total, &after);
                Assert.InRange(after - before, 200, 260); // ten pieces of 23 ms
                miles.Silent = false;
                Assert.True(Heard());
                miles.AIL_release_sample_handle(sample);
            }
        }
        finally { miles.AIL_waveOutClose(driver); }
    }
}
