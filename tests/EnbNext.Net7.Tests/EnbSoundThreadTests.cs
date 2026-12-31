using System.Text;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What goes wrong on a thread of the sound ends that sound and nothing else, and the sound needs no graphics host.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundThreadTests : IDisposable
{
    private readonly Action<string, string>? _before = EnbProblemReports.Told;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _log = [];        // each kind of problem once

    public EnbSoundThreadTests() => EnbProblemReports.Told = (what, detail) => _log[what] = detail;
    public void Dispose() => EnbProblemReports.Told = _before;

    private static EnbAudibleSound* Effect(EnbWWAudioClass* e, string name)
    {
        fixed (byte* n = Encoding.ASCII.GetBytes(name + "\0")) return EnbWWAudioClass.CreateSoundEffect(e, n);
    }

    private static readonly nint s_driver = (nint)System.Runtime.InteropServices.NativeMemory.AllocZeroed(0x200);

    private static RecordingMilesDevice Recording()
    {
        var miles = new RecordingMilesDevice { Samples = 4 };
        miles.Answers["AIL_waveOutOpen.driver"] = s_driver;
        return miles;
    }

    private static EnbAudibleSound* Playing(int kind)
    {
        EnbAudibleSound* s = kind switch
        {
            0 => EnbAudibleSound.Construct(EnbRetailHeap.AllocateMemory<EnbAudibleSound>()),
            _ => (EnbAudibleSound*)EnbSoundPseudo3D.Construct(EnbRetailHeap.AllocateMemory<EnbSoundPseudo3D>()),
        };
        EnbSoundBufferClass* buffer = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        (buffer->Rate, buffer->Bits, buffer->Channels) = (44100, 16, 1);
        s->Vt->SetBuffer(s, buffer);
        EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
        s->IsCulled = false;
        s->Vt->SetLoopCount(s, 0);
        s->Vt->Play(s, true);
        return s;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ASoundWhoseDestructionThrowsTakesNothingAlong(int kind)
    {
        RecordingMilesDevice miles = Recording();
        using var rig = new EnbWWAudioRig(miles);
        EnbWWAudioClass* e = rig.Start();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint Round(bool throws)
        {
            miles.UserData.Clear();
            EnbAudibleSound* good = Playing(kind), bad = Playing(kind);   // the one released last is the first of the list
            Assert.True(good->Handle != null && bad->Handle != null);
            foreach (nint p in new[] { (nint)good, (nint)bad })
            {
                e->Playlists[0].ActiveCount = 0;                         // as if nobody but the release had it
                ((EnbAudibleSound*)p)->Base.Counted.RefCount = 1;
            }
            miles.EndThrows = throws ? bad->Handle->Vt->GetSample(bad->Handle) : 0;
            miles.Take();
            EnbSoundDelayedRelease.StartOver();
            EnbSoundDelayedRelease.Release(&good->Base.Counted, 100000);
            EnbSoundDelayedRelease.Release(&bad->Base.Counted, 100000);
            EnbSoundDelayedRelease.Stop(10000);
            Assert.Equal(2, miles.Take().Count(c => c.StartsWith("AIL_end_sample(")));
            return heap->GetUsedBlocks();
        }
        uint blocks = Round(false);
        Assert.Empty(_log);
        Assert.Equal(blocks, Round(true));
        Assert.Single(_log);
        Assert.Equal(blocks, Round(false));
        miles.EndThrows = 0;
    }

    [Fact]
    public void ADueReleaseThatThrowsLeavesTheListWhole()
    {
        RecordingMilesDevice miles = Recording();
        using var rig = new EnbWWAudioRig(miles);
        EnbWWAudioClass* e = rig.Start();
        miles.UserData.Clear();
        EnbAudibleSound* bad = Playing(0);
        e->Playlists[0].ActiveCount = 0;
        bad->Base.Counted.RefCount = 1;
        EnbSoundBufferClass* after = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        EnbHeapRefCountClass.AddRef(&after->Counted);
        miles.EndThrows = bad->Handle->Vt->GetSample(bad->Handle);
        EnbSoundDelayedRelease.Release(&after->Counted, 0);
        EnbSoundDelayedRelease.Release(&bad->Base.Counted, 0);
        rig.Time += 10;
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal((1, 1), (after->Counted.RefCount, _log.Count));
        Assert.True(EnbSoundDelayedRelease.LinksHold());
        miles.EndThrows = 0;
        EnbHeapRefCountClass.ReleaseRef(&after->Counted);
    }

    [Fact]
    public void TheGraphicsHostEndsAndComesBackWhileStreamsPlayAndClose()
    {
        var miles = new EnbMilesSoftwareDevice();
        using var rig = new EnbWWAudioRig(miles);
        rig.Registry.Values["sound volume"] = 100;
        rig.Files["long.wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100 * 3);
        rig.Files["other.wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100 * 3);
        short[] mix = new short[4410 * 2];
        int Loudest()
        {
            fixed (short* p = mix) miles.Mix(p, 4410);
            rig.Time += 100;
            return mix.Max(v => Math.Abs((int)v));
        }
        EnbWWAudioClass* e = rig.Start();
        EnbAudibleSound* stays = Effect(e, "long.wav");
        stays->Vt->Play(stays, true);
        for (int i = 0; i < 3; i++)
        {
            EnbAudibleSound* closes = Effect(e, "other.wav");
            closes->Vt->SetLoopCount(closes, 0);
            closes->Vt->Play(closes, true);
            Assert.Equal(2, rig.Open);
            IEnbFileFactory files = EnbGameFiles.Factory;
            var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
            using (new EnbRetailStaticMeshes(files, device))
            {
                Assert.True(Loudest() > 1000);
                EnbWWAudioClass.OnFrameUpdate(e, 0);
            }
            EnbW3DAssetManager.Instance = null;             // between the two hosts
            e->Playlists[0].ActiveCount--;                  // the last one in: only the release has it
            Assert.Equal((nint)closes, e->Playlists[0].Vector[e->Playlists[0].ActiveCount]);
            closes->Base.Counted.RefCount = 1;
            EnbSoundDelayedRelease.StartOver();
            EnbSoundDelayedRelease.Release(&closes->Base.Counted, 100000);
            EnbSoundDelayedRelease.Stop(10000);             // destructed, and its file closed, on that thread
            Assert.Equal(1, rig.Open);
            Assert.True(Loudest() > 1000);
            stays->Vt->FadeOut(stays, 100000);
            EnbWWAudioClass.OnFrameUpdate(e, 0);            // no host, no time: the fade waits
            Assert.Equal((100000, 1), (stays->FadeLeft, stays->State));
            EnbAudibleSound* made = Effect(e, "long.wav");  // and a sound can be made
            Assert.True(made != null && made->Buffer != null);
            EnbSoundSceneObj.ReleaseRef(&made->Base);
        }
        Assert.Empty(_log);
        stays->Vt->Stop(stays, true);
        EnbSoundSceneObj.ReleaseRef(&stays->Base);
        Assert.Equal(0, rig.Open);
    }

    private static int s_reads;
    private static byte[] s_wave = [];
    private static int s_at;
    private static uint Open(byte* name, nint* handle) { *handle = 7; s_at = 0; return 1; }
    private static void Close(nint handle) { }
    private static int Seek(nint handle, int offset, uint origin) => s_at = offset + (origin == 1 ? s_at : origin == 2 ? s_wave.Length : 0);
    private static uint Read(nint handle, void* to, uint bytes)
    {
        if (s_at > 60000) { s_reads++; throw new IOException("The disk is gone."); }
        int n = Math.Min((int)bytes, s_wave.Length - s_at);
        s_wave.AsSpan(s_at, n).CopyTo(new Span<byte>(to, n));
        s_at += n;
        return (uint)n;
    }

    [Fact]
    public void AStreamWhoseFileFailsEndsAndTheOthersPlayOn()
    {
        s_wave = EnbWWAudioPlaylistTests.Tone(1, 100000);
        s_reads = 0;
        var miles = new EnbMilesSoftwareDevice();
        miles.AIL_startup();
        miles.AIL_set_file_callbacks(&Open, &Close, &Seek, &Read);
        var format = new EnbMilesWaveFormat { FormatTag = 1, Channels = 2, SamplesPerSecond = 44100, AverageBytesPerSecond = 176400, BlockAlign = 4, BitsPerSample = 16 };
        nint driver;
        Assert.Equal(0, miles.AIL_waveOutOpen(&driver, null, 0, &format));
        nint sample = miles.AIL_allocate_sample_handle(driver), tone = miles.AIL_allocate_sample_handle(driver), stream;
        byte[] steady = EnbWWAudioPlaylistTests.Tone(1, 4410);
        fixed (byte* name = "x.wav\0"u8, bytes = steady)
        {
            stream = miles.AIL_open_stream_by_sample(driver, sample, name, 0);
            Assert.NotEqual(0, stream);
            miles.AIL_set_stream_loop_count(stream, 0);     // for ever, but for the failure
            miles.AIL_start_stream(stream);
            Assert.Equal(1, miles.AIL_set_named_sample_file(tone, name, bytes, steady.Length, 0));
            miles.AIL_set_sample_loop_count(tone, 0);
            miles.AIL_start_sample(tone);
            short[] mix = new short[4410 * 2];
            fixed (short* p = mix) for (int i = 0; i < 40; i++) miles.Mix(p, 4410);
            Assert.True(mix.Max(v => Math.Abs((int)v)) > 5000);
            Assert.Equal((1, 1, 1), (miles.AIL_stream_loop_count(stream), s_reads, _log.Count));   // not read again
            miles.AIL_close_stream(stream);
            miles.AIL_waveOutClose(driver);
        }
    }
}
