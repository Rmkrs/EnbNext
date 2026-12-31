using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sounds by name as the client asks for them, on the mixer without an output. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRslSoundCreateTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];
    private readonly IEnbAnimationEventHook? _hook = EnbAnimationEventTable.Hook;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _create = EnbRslSoundSystem.Create;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _load = EnbRslSoundSystem.LoadAudioResource;
    private readonly Func<ReadOnlySpan<byte>, EnbAudioSoundEffect?> _effect = EnbTextSoundList.CreateSoundEffect;
    private readonly IEnbDebugAudioSamples? _voices = EnbMainViewDebugOverlay.AudioManager;

    public EnbRslSoundCreateTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        _rig.Files["tone.wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes("[Warp]\r\nSoundFilename=tone.wav\r\nSoundMinDopplerShift=.5\r\nSoundMaxDopplerShift=2\r\nSoundLoopCount=0\r\n" +
            "[Talk]\r\nSoundFilename=tone.wav\r\nSoundType=2\r\n");
        EnbSoundLibrary.Startup();
        _e = EnbWWAudio.Engine;
    }

    public void Dispose()
    {
        EnbSoundLibrary.PlaysFiles = false;
        EnbSoundLibrary.Shutdown();
        _rig.Dispose();
        EnbAnimationEventTable.Hook = _hook;
        EnbRslSoundSystem.Create = _create;
        EnbRslSoundSystem.LoadAudioResource = _load;
        EnbTextSoundList.CreateSoundEffect = _effect;
        EnbMainViewDebugOverlay.AudioManager = _voices;
    }

    private int Loudest(int milliseconds)
    {
        int frames = milliseconds * 441 / 10;
        fixed (short* p = _mix) _miles.Mix(p, frames);
        _rig.Time += (uint)milliseconds;
        int most = 0;
        for (int i = 0; i < frames * 2; i++) most = Math.Max(most, Math.Abs((int)_mix[i]));
        return most;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneSoundIsAllThatItsHoldersAskFor(bool doppler)
    {
        bool before = EnbSound3D.IsDopplerOn;
        EnbSound3D.IsDopplerOn = doppler;
        try
        {
            IEnbRslSound sound = EnbRslSoundSystem.Create("warp"u8, EnbMatrix3D.Identity, 0, 1f)!;
            var slot = (IEnbGameObjectEffectSlot)sound;       // a game object keeps it in its slots
            EnbAudibleSound* s = ((EnbLibrarySound)sound).Sound;
            Assert.False(slot.IsActive() || sound.IsPlaying());
            var at = EnbMatrix3D.Identity;
            at.M14 = 20f;
            sound.SetTransform(at);
            slot.Activate(1);
            Assert.True(slot.IsActive() && sound.IsPlaying());
            for (int i = 0; i < 4; i++)
            {
                at.M14 += 4f;
                sound.SetTransform(at);
                EnbWWAudioClass.OnFrameUpdate(_e, 16);
                Loudest(16);
                Assert.True(_miles.AIL_3D_sample_playback_rate(s->Handle->Vt->Get3DSample(s->Handle)) > 10000);
            }
            Assert.True(Loudest(100) > 1000);
            Assert.Equal("tone.wav"u8.ToArray(), ((IEnbDebugAudioSample)sound).Name.ToArray());
            sound.AddRef();
            slot.SetEnding(1);
            slot.Deactivate();
            Assert.False(slot.IsActive() || sound.IsPlaying());
            sound.SlotE4(1);
            Assert.Equal(1, s->LoopCount);
            slot.ReleaseRef();
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            Assert.Equal(2, s->Base.Counted.RefCount);        // mine and the scene's, which goes 2000 ms later
            sound.Release();
        }
        finally { EnbSound3D.IsDopplerOn = before; }
    }

    [Fact]
    public void ANameThatIsNotThereIsSilentUnlessFilesArePlayed()
    {
        Assert.True(EnbRslSoundSystem.LoadAudioResource("tone.wav"u8, 1) == null && EnbRslSoundSystem.Create("tone.wav"u8, EnbMatrix3D.Identity, 1, 1f) == null);
        EnbSoundLibrary.PlaysFiles = true;                    // the scripted movie view
        IEnbRslSound flat = EnbRslSoundSystem.LoadAudioResource("tone.wav\0x"u8, 1)!, placed = EnbRslSoundSystem.Create("tone.wav"u8, EnbMatrix3D.Identity, 1, 1f)!;
        Assert.True(flat.IsPlaying() && placed.IsPlaying());
        Assert.True(Loudest(50) > 1000);
        flat.SlotA0(1);
        flat.Release();
        ((IEnbGameObjectEffectSlot)placed).Deactivate();
        placed.Release();
        Assert.Null(EnbRslSoundSystem.LoadAudioResource(default, 1));
        Assert.Null(EnbRslSoundSystem.LoadAudioResource("missing.wav"u8, 1));
    }

    [Fact]
    public void SpeechGoesTheWayOfSpeech()
    {
        IEnbRslSound talk = EnbRslSoundSystem.LoadAudioResource("TALK"u8, 1)!;
        Assert.True(EnbSoundLibrary.IsDialogPlaying);
        Assert.Equal(2, ((EnbLibrarySound)talk).Sound->SoundType);
        Assert.Null(EnbRslSoundSystem.LoadAudioResource("talk"u8, 1));
        talk.Release();
        EnbSoundLibrary.StopDialog();
        Assert.Null(EnbRslSoundSystem.LoadAudioResource("talk"u8, 2));   // it plays; the one who asked may not keep it
        Assert.True(EnbSoundLibrary.IsDialogPlaying);
    }

    private sealed class Model : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
        public override EnbMatrix3D GetBoneTransform(int index) => EnbMatrix3D.Identity;
        public override void ValidateTransform() { }
    }

    [Fact]
    public void EachCallReachesItsSlot()
    {
        var at = EnbMatrix3D.Identity;
        at.M14 = 20f;
        var placed = (EnbLibrarySound)EnbRslSoundSystem.Create("warp"u8, at, 0, 2f)!;
        EnbAudibleSound* s = placed.Sound;
        Assert.Equal((2400f, 20f), (s->DropOffRadius, s->Transform.M14));     // twice the 1200 of the definition
        at.M14 = 44f;
        placed.SetTransform(at);
        Assert.Equal(44f, s->Transform.M14);
        at.M14 = 5000f;
        placed.SetTransform(at);                                              // out of reach: it plays only when that is asked
        placed.Slot6C(0);
        Assert.True(placed.IsActive() && !placed.IsPlaying());
        placed.Slot70();
        placed.Slot6C(1);
        Assert.True(placed.IsActive() && placed.IsPlaying());
        placed.Slot70();
        var model = new Model();
        placed.Attach(model, 3);
        Assert.True(s->Base.AttachedObject.Get<EnbRenderObjClass>() == model && s->Base.AttachedBone == 3);
        placed.Attach(null, -1);
        placed.Release();

        var flat = (EnbLibrarySound)EnbRslSoundSystem.LoadAudioResource("warp"u8, 0)!;
        s = flat.Sound;
        flat.VtF0(0.4f);
        Assert.Equal(0.4f, s->Priority);
        flat.Slot6C(1);
        Assert.True(flat.IsActive() && flat.IsPlaying());
        flat.SlotA4(50);
        Assert.Equal(50u, s->Vt->GetPlace(s));
        flat.SlotAC(300);
        Assert.Equal((2, 300), (s->Fade, s->FadeTime));
        flat.Slot70();
        flat.Release();
    }

    [Fact]
    public void SoundsThatNobodyKeepsLeaveNothing()
    {
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);                                    // from here on at once
        var root = new EnbPivotClass();
        root.Transform = EnbMatrix3D.Identity;
        void Round()
        {
            EnbAnimationEventTable.Hook!.Play("warp", root);
            EnbAnimationEventTable.Hook.Load("talk");
            EnbSoundLibrary.PlaysFiles = true;
            EnbRslSoundSystem.LoadAudioResource("tone.wav"u8, 0)!.Release();
            EnbRslSoundSystem.Create("tone.wav"u8, EnbMatrix3D.Identity, 0, 1f)!.Release();
            EnbSoundLibrary.PlaysFiles = false;
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            EnbSoundLibrary.StopDialog();
            EnbSoundLibrary.StopAll();
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
        }
        Round();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        for (int i = 0; i < 20; i++) Round();
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
    }

    [Fact]
    public void AnAnimationEventAndTheTextsAndTheDebugViewReachTheEngine()
    {
        var root = new EnbPivotClass();
        root.Transform = EnbMatrix3D.Identity;
        EnbAnimationEventTable.Hook!.Play("warp", root);
        Assert.Equal((1, 1), (_e->Playlists[0].ActiveCount, _e->Scene == null ? 0 : 1));
        Assert.True(Loudest(50) > 1000);
        Assert.Contains(Enumerable.Range(0, 16), i => EnbMainViewDebugOverlay.AudioManager!.Get3DSample(i) is { } v && v.Name.SequenceEqual("tone.wav"u8));
        EnbSoundLibrary.StopAll();
        EnbAnimationEventTable.Hook.Load(new string('a', 300));    // no sound, and no harm
        EnbAnimationEventTable.Hook.Load("talk");
        Assert.True(EnbSoundLibrary.IsDialogPlaying);
        EnbSoundLibrary.StopDialog();

        EnbAudioSoundEffect text = EnbTextSoundList.CreateSoundEffect("tone.wav\0"u8)!;
        EnbAudibleSound* s = ((EnbLibrarySound)text).Sound;
        text.VtF0(0.5f);
        text.VtE4(1);
        text.VtD4(0.25f);
        text.Vt94(1);
        Assert.Equal((0.5f, 1, 0.25f, 1), (s->Priority, s->LoopCount, s->Volume, s->State));
        IEnbDebugAudioSamples voices = EnbMainViewDebugOverlay.AudioManager!;
        Assert.Equal((16, 16), (voices.Sample2DCount, voices.Sample3DCount));
        Assert.Contains(Enumerable.Range(0, 16), i => voices.Get2DSample(i) is { } v && v.Name.SequenceEqual("tone.wav"u8));
        Assert.Null(voices.Get3DSample(16));
        text.AddRef();
        text.ReleaseRef();
        text.VtA0(1);
        Assert.Equal(0, s->State);
        text.ReleaseRef();
        Assert.Null(EnbTextSoundList.CreateSoundEffect("missing.wav\0"u8));

        IEnbAudioCache cache = new EnbEngineAudioCache();
        Assert.NotEqual(0u, _e->BufferBytes);
        cache.Flush();
        Assert.Equal(0u, _e->BufferBytes);
        cache.MuteForPresentation();
        Assert.True(_e->IsRenderGateSet);
        cache.RestoreAfterPresentation();
        cache.ResumeBankSounds();
        Assert.False(_e->IsRenderGateSet);
    }
}
