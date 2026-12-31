using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>AudibleSoundClass 009FCA50. Expected calls and values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAudibleSoundTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly EnbWWAudioClass* _engine;
    private readonly EnbDX8Wrapper _dx8 = EnbMainViewOptionsApplyTests.Dx8();
    private uint _now = 5000;

    public EnbAudibleSoundTests()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbMiles.Device = _miles;
        EnbSoundClock.Restart(() => _now);
        EnbSoundClock.Now();   // 0 at 5000
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        _engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        _engine->SampleHandles.Add(21);
        _engine->DialogVolume = 0.5f;
        _engine->CinematicVolume = 0.25f;
        s_events.Clear();
    }

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbSoundClock.Restart(null);
        EnbW3DAssetManager.Instance = _assets;
        EnbMiles.Device = _before;
    }

    // ---- A buffer that only has what the sound asks for. ----

    private static readonly EnbSoundBufferClassVt* s_bufferTable = BufferTable();
    private static readonly byte* s_name = (byte*)System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi("a.wav");

    private static EnbSoundBufferClassVt* BufferTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundBufferClassVt>(typeof(EnbAudibleSoundTests));
        t->Counted.DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        t->Counted.ScalarDeletingDestructor = &DeleteBuffer;
        t->GetRawBuffer = &Raw;
        t->GetRawLength = &Length;
        t->GetFileName = &Name;
        t->GetDuration = &Duration;
        t->GetRate = &Rate;
        t->GetBits = &Bits;
        t->IsStreaming = &Streams;
        return t;
    }

    private static void* DeleteBuffer(EnbHeapRefCountClass* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static void* Raw(EnbSoundBufferClass* b) => (void*)0x1234;
    private static uint Length(EnbSoundBufferClass* b) => 999;
    private static byte* Name(EnbSoundBufferClass* b) => s_name;
    private static uint Duration(EnbSoundBufferClass* b) => b->Duration;
    private static uint Rate(EnbSoundBufferClass* b) => 22050;
    private static uint Bits(EnbSoundBufferClass* b) => 16;
    private static bool Streams(EnbSoundBufferClass* b) => b->Format == 77;

    private EnbSoundBufferClass* NewBuffer(uint duration = 1000, bool stream = false)
    {
        var b = EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>();
        *b = new EnbSoundBufferClass { Duration = duration, Format = stream ? 77u : 1u };
        b->Counted.Vt = (EnbHeapRefCountClassVt*)s_bufferTable;
        b->Counted.RefCount = 1;
        _miles.Answers["AIL_sample_ms_position.total"] = (nint)duration;
        _miles.Answers["AIL_stream_ms_position.total"] = (nint)duration;
        return b;
    }

    private static EnbAudibleSound* New()
    {
        var s = EnbRetailHeap.AllocateMemory<EnbAudibleSound>();
        new Span<byte>(s, sizeof(EnbAudibleSound)).Fill(0xCD);
        return EnbAudibleSound.Construct(s);
    }

    private EnbAudibleSound* NewWith(uint duration = 1000, bool stream = false)
    {
        EnbAudibleSound* s = New();
        EnbSoundBufferClass* b = NewBuffer(duration, stream);
        s->Vt->SetBuffer(s, b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        _miles.Take();
        return s;
    }

    private void At(uint milliseconds) => _now = 5000 + milliseconds;
    private static void Release(EnbAudibleSound* s) => EnbSoundSceneObj.ReleaseRef(&s->Base);

    // The calls without the lock pairs, which another test looks at.
    private string[] Calls() => [.. _miles.Take().Where(c => c is not ("AIL_lock()" or "AIL_unlock()"))];

    // ---- An observer ----

    private static readonly List<string> s_events = [];
    private static void Started(EnbSoundObserver* self, EnbSoundSceneObj* s) => s_events.Add("started at " + ((EnbAudibleSound*)s)->Place);
    private static void Ended(EnbSoundObserver* self, EnbSoundSceneObj* s) => s_events.Add("ended in state " + ((EnbAudibleSound*)s)->State + " scene " + (s->Scene != null));

    private static EnbSoundObserver* Observe(EnbAudibleSound* s)
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundObserverVt>(typeof(EnbAudibleSoundTests));
        t->OnSoundStarted = &Started;
        t->OnSoundEnded = &Ended;
        EnbSoundObserver* o = EnbRetailHeap.AllocateMemory<EnbSoundObserver>();
        o->Vt = t;
        o->Sounds.Construct();
        s->Vt->Base.RegisterObserver(&s->Base, 3, o);
        return o;
    }

    [Fact]
    public void ANewSoundHasRetailsValuesAndEverySlotButTheSixThatAreNotReached()
    {
        EnbAudibleSound* s = New();
        EnbAudibleSoundVt* v = s->Vt;
        EnbSoundSceneObj* o = &s->Base;
        Assert.Equal((1, 1, 0, 0u, 0, 0), (v->GetClassNumber(s), v->GetSoundType(s), v->GetState(s), v->GetStartTime(s), v->GetChannel(s), s->Fade));
        Assert.Equal((0.5f, 0.5f, 0f, 1f, 1f, 0.5f), (v->GetPriority(s), v->PeekPriority(s), v->GetRuntimePriority(s), v->GetVolume(s), s->Volume, v->GetPan(s)));
        Assert.Equal((1, 0, 4, -1, 0u, 0u), (v->GetLoopCount(s), v->GetLoopsLeft(s), s->GroupLimit, s->Group, v->GetDuration(s), v->GetPlace(s)));
        Assert.Equal((0f, 1f, 1f), (v->GetStartOffset(s), v->GetPitchFactor(s), v->Base.GetDropOffRadius(o)));
        Assert.True(v->Base.IsSoundCulled(o) && v->IsDirty(s) && !v->IsPlaying(s) && v->Base.AsAudibleSound(o) == s && v->Base.AsSound3D(o) == null);
        Assert.True(v->GetHandle(s) == null && v->PeekBuffer(s) == null && v->GetBuffer(s) == null && v->GetFileName(s) == null && v->GetPlaybackRate(s) == 0);
        Assert.Equal((EnbMatrix3D.Identity, EnbMatrix3D.Identity, EnbMatrix3D.Identity), (s->Transform, s->PreviousTransform, s->ListenerTransform));
        nint* slots = (nint*)v;
        Assert.Equal([0x12C, 0x130, 0x134, 0x138, 0x13C, 0x140], Enumerable.Range(0, 95).Where(i => slots[i] == 0).Select(i => i * 4));
        Release(s);
    }

    [Fact]
    public void TheSettersKeepWhatRetailKeeps()
    {
        EnbAudibleSound* s = New();
        EnbAudibleSoundVt* v = s->Vt;
        foreach ((float given, float kept) in new[] { (0.25f, 0.25f), (1f, 1f), (3f, 1f), (0f, 0f), (-2f, 0f), (float.NaN, 0f), (float.PositiveInfinity, 1f), (float.NegativeInfinity, 0f) })
        {
            v->SetPan(s, given);
            v->SetPriority(s, given);
            v->SetVolume(s, given);
            Assert.Equal((kept, kept, kept, kept), (s->Pan, s->Priority, s->Volume, s->CurrentVolume));
        }
        v->SetVolume(s, 0.5f);
        v->SetCurrentVolume(s, 0.125f);
        Assert.Equal((0.5f, 0.125f), (s->Volume, s->CurrentVolume));
        v->UpdateVolume(s);
        Assert.Equal(0.5f, s->CurrentVolume);
        v->SetSoundType(s, 3); v->SetChannel(s, 9); v->SetRuntimePriority(s, 7f); v->SetStartOffset(s, 2f); v->SetPitchFactor(s, 3f); v->SetLoopCount(s, 5);
        Assert.Equal((3, 9, 7f, 2f, 3f, 5), (v->GetSoundType(s), v->GetChannel(s), v->GetRuntimePriority(s), v->GetStartOffset(s), v->GetPitchFactor(s), v->GetLoopCount(s)));
        v->SetDirty(s, false);
        v->Base.SetDropOffRadius(&s->Base, 40f);
        Assert.Equal((40f, true), (v->Base.GetDropOffRadius(&s->Base), v->IsDirty(s)));
        Assert.Empty(Calls());   // no handle
        Release(s);
    }

    [Fact]
    public void TheVolumeOfTheTypeComesOnTop()
    {
        EnbAudibleSound* s = New();
        _engine->MusicVolume = 0.75f;
        _engine->EffectVolume = 0.375f;
        s->CurrentVolume = 0.5f;
        float Real(int type) { s->SoundType = type; return s->Vt->GetRealVolume(s); }
        Assert.Equal((0.375f, 0.1875f, 0.25f, 0.125f, 0.5f), (Real(0), Real(1), Real(2), Real(3), Real(4)));
        Release(s);
    }

    [Fact]
    public void ATransformKeepsTheOneBeforeAPositionDoesNot()
    {
        EnbAudibleSound* s = New();
        EnbSoundSceneObj* o = &s->Base;
        var m = new EnbMatrix3D { M11 = 1, M12 = 2, M13 = 3, M14 = 4, M21 = 5, M22 = 6, M23 = 7, M24 = 8, M31 = 9, M32 = 10, M33 = 11, M34 = 12 };
        s->IsDirty = false;
        s->Vt->Base.SetTransform(o, &m);
        Assert.Equal((m, EnbMatrix3D.Identity, true), (s->Transform, s->PreviousTransform, s->IsDirty));
        EnbMatrix3D first = m;
        m.M11 = 30;
        s->Vt->Base.SetTransform(o, &m);
        Assert.Equal((m, first), (s->Transform, s->PreviousTransform));
        var p = new Vector3(20, 21, 22);
        s->IsDirty = false;
        s->Vt->Base.SetPosition(o, &p);
        EnbMatrix3D got;
        s->Vt->Base.GetTransform(o, &got);
        m.M14 = 20; m.M24 = 21; m.M34 = 22;
        Assert.Equal((m, first, true), (got, s->PreviousTransform, s->IsDirty));
        Vector3 at;
        s->Vt->Base.GetPosition(o, &at);
        Assert.Equal(p, at);
        s->Vt->Base.SetListenerTransform(o, &m);
        Assert.Equal(m, s->ListenerTransform);
        Release(s);
    }

    [Fact]
    public void ASoundThatPlaysGetsAVoiceTheBufferAndAllThatIsSet()
    {
        EnbAudibleSound* s = NewWith();
        EnbSoundObserver* observer = Observe(s);
        s->Vt->SetPan(s, 0.3f);
        s->Vt->SetVolume(s, 0.7f);
        s->Vt->SetPitchFactor(s, 1.5f);
        s->Vt->SetLoopCount(s, 3);
        s->Vt->SetStartOffset(s, 0.2505f);
        At(100);
        Assert.True(s->Vt->Play(s, true));
        Assert.Equal([
            "AIL_sample_user_data(21, 0)",
            "AIL_init_sample(21)", $"AIL_set_named_sample_file(21, a.wav, {0x1234}, 999, 0)", "AIL_sample_ms_position(21)",
            "AIL_set_sample_volume(21, 0)", "AIL_set_sample_pan(21, 38)", "AIL_set_sample_loop_count(21, 3)", "AIL_set_sample_playback_rate(21, 33075)",
            "AIL_set_sample_ms_position(21, 0)", "AIL_set_sample_volume(21, 88)", $"AIL_set_sample_user_data(21, 0, {(nint)s})",
            "AIL_start_sample(21)", "AIL_set_sample_ms_position(21, 250)"], Calls());
        Assert.Equal((1, 3, 250u, unchecked(100u - 250u)), (s->State, s->LoopsLeft, s->Place, s->StartTime));   // the place counts from its start
        Assert.Equal(["started at 250"], s_events);
        Assert.Equal((2, 1, (nint)s), (s->Base.Counted.RefCount, _engine->Playlists[0].ActiveCount, _engine->Playlists[0].Vector[0]));
        Assert.True(s->Vt->IsPlaying(s));

        Assert.True(s->Vt->Play(s, true));   // plays already: nothing starts again
        Assert.Empty(Calls());
        Assert.Single(s_events);

        Assert.True(s->Vt->Stop(s, true));
        Assert.Equal(["AIL_stop_sample(21)", "AIL_set_sample_user_data(21, 0, 0)", "AIL_end_sample(21)"], Calls());
        Assert.Equal((0, 0u, 0u, 1), (s->State, s->Place, s->StartTime, _engine->CompletedSounds.ActiveCount));
        Assert.True(s->Handle == null);
        Assert.False(s->Vt->Stop(s, true));
        Assert.Equal(1, _engine->CompletedSounds.ActiveCount);
        EnbSoundSceneObj.ReleaseRef(&s->Base);   // the playlist's
        _engine->Playlists[0].ActiveCount = 0;
        Release(s);
        Assert.Equal(0, observer->Sounds.ActiveCount);
        observer->Sounds.Destruct();
        EnbRetailHeap.FreeMemory(observer);
    }

    [Fact]
    public void AStreamingBufferGetsAStreamHandle()
    {
        _engine->Driver = 77;
        _miles.Answers["AIL_open_stream_by_sample"] = 31;
        EnbAudibleSound* s = NewWith(stream: true);
        s->Vt->Play(s, true);
        string[] calls = Calls();
        Assert.Contains("AIL_open_stream_by_sample(77, 21, a.wav, 0)", calls);
        Assert.Contains("AIL_start_stream(31)", calls);
        Assert.True(s->Handle->Vt->AsStreamHandle(s->Handle) != null);
        s->Vt->Stop(s, false);
        Assert.Equal(0, _engine->CompletedSounds.ActiveCount);   // not asked to leave the playlist
        Assert.Contains("AIL_close_stream(31)", Calls());
        Drop(s);
    }

    private void Drop(EnbAudibleSound* s)
    {
        for (int i = 0; i < _engine->Playlists[0].ActiveCount; i++) Release((EnbAudibleSound*)_engine->Playlists[0].Vector[i]);
        _engine->Playlists[0].ActiveCount = 0;
        _engine->CompletedSounds.ActiveCount = 0;
        Release(s);
    }

    [Fact]
    public void WithoutAVoiceItPlaysAllTheSameAndGetsOneWhenItIsHeard()
    {
        EnbAudibleSound* s = NewWith();
        _engine->SampleHandles.ActiveCount = 0;
        Assert.True(s->Vt->Play(s, false));
        Assert.Equal((1, true), (s->State, s->Handle == null));
        Assert.Empty(Calls());
        _engine->SampleHandles.ActiveCount = 1;
        At(400);
        s->Vt->Base.CullSound(&s->Base, false);   // heard now: it goes on where it would be
        Assert.Equal((400u, true), (s->Place, s->Handle != null));
        string[] calls = Calls();
        Assert.Equal(["AIL_set_sample_loop_count(21, 1)", "AIL_start_sample(21)", "AIL_set_sample_loop_count(21, 1)", "AIL_set_sample_ms_position(21, 400)"], calls[6..10]);
        s->Vt->Base.CullSound(&s->Base, false);
        Assert.Empty(Calls());
        s->Vt->Base.CullSound(&s->Base, true);
        Assert.Equal(["AIL_set_sample_user_data(21, 0, 0)", "AIL_end_sample(21)"], Calls());
        Assert.Equal((1, true, true), (s->State, s->Handle == null, s->IsCulled));
        s->Vt->AllocateMilesHandle(s);
        Calls();
        s->Vt->AllocateMilesHandle(s);   // has one
        Assert.Empty(Calls());
        s->Vt->SetMilesHandle(s, -1);    // none: the old one goes
        Assert.Equal((2, true), (Calls().Length, s->Handle == null));
        s->Vt->SetMilesHandle(s, -1);
        s->IsCulled = false;
        s->Vt->Base.CullSound(&s->Base, false);   // one that was heard already does not ask again
        Assert.True(s->Handle == null);
        s->Vt->Stop(s, true);
        Drop(s);
    }

    [Fact]
    public void WhileTheRenderGateIsSetOnlyMusicPlays()
    {
        _engine->IsRenderGateSet = true;
        EnbAudibleSound* s = NewWith(), music = NewWith();
        music->Vt->SetSoundType(music, 0);
        s->LoopCount = 4;
        s->Place = 9;
        At(50);
        Assert.True(s->Vt->Play(s, true));
        Assert.Equal((2, 50u, 4, 0u, 1), (s->State, s->StartTime, s->LoopsLeft, s->Place, _engine->Playlists[0].ActiveCount));
        Assert.Empty(Calls());
        music->Vt->Play(music, true);
        Assert.Equal((1, 2), (music->State, _engine->Playlists[0].ActiveCount));
        s->Vt->Stop(s, true);
        music->Vt->Stop(music, true);
        Release(music);
        Drop(s);
    }

    [Fact]
    public void PauseGivesTheVoiceBackAndResumeGoesOnThere()
    {
        EnbAudibleSound* s = NewWith();
        Assert.False(s->Vt->Pause(s));
        Assert.False(s->Vt->Resume(s));
        s->Vt->Play(s, true);
        Assert.False(s->Vt->Resume(s));
        Calls();
        At(300);
        Assert.True(s->Vt->Pause(s));
        Assert.Equal((2, 300u, true), (s->State, s->Place, s->Handle == null));
        Assert.Equal(["AIL_set_sample_user_data(21, 0, 0)", "AIL_end_sample(21)"], Calls());
        Assert.False(s->Vt->Pause(s));
        At(5000);
        Assert.True(s->Vt->Resume(s));
        Assert.Equal((1, 300u, 4700u), (s->State, s->Place, s->StartTime));
        string[] calls = Calls();
        Assert.Equal(["AIL_start_sample(21)", "AIL_set_sample_ms_position(21, 300)"], calls[^2..]);
        s->Vt->Stop(s, true);
        Drop(s);
    }

    [Fact]
    public void APlaceBehindTheEndIsNotTaken()
    {
        EnbAudibleSound* s = NewWith();
        s->Vt->Seek(s, 999);
        Assert.Equal((999u, 0u), (s->Place, s->StartTime));   // stopped: only the place
        s->Vt->Seek(s, 1000);
        Assert.Equal(999u, s->Place);
        s->Vt->SetPlaceFactor(s, 0.5f);
        Assert.Equal(500u, s->Place);
        s->Vt->SetPlace(s, 7);
        Assert.Equal(7u, s->Place);
        s->Vt->Play(s, true);
        Calls();
        At(100);
        s->Vt->Seek(s, 600);
        Assert.Equal((600u, unchecked(100u - 600u)), (s->Place, s->StartTime));
        Assert.Equal(["AIL_set_sample_ms_position(21, 600)"], Calls());
        s->Vt->Stop(s, true);
        Drop(s);
    }

    [Fact]
    public void ItEndsAfterItsLastPassByTheClock()
    {
        EnbAudibleSound* s = NewWith();
        EnbSoundObserver* observer = Observe(s);
        s->Vt->SetLoopCount(s, 5);
        s->Vt->Play(s, true);
        bool Frame(uint at) { At(at); return s->Vt->Base.OnFrameUpdate(&s->Base, 16); }
        Assert.True(Frame(1000));
        Assert.Equal((1000u, 5, 0u), (s->Place, s->LoopsLeft, s->StartTime));   // at the end is not behind it
        Frame(1001);
        Assert.Equal((1u, 4, 1000u), (s->Place, s->LoopsLeft, s->StartTime));
        Frame(4500);   // a long frame: three passes at once
        Assert.Equal((500u, 1, 4000u, 1), (s->Place, s->LoopsLeft, s->StartTime, s->State));
        EnbSoundSceneClass* scene = NewScene();
        s->Base.Scene = scene;
        s->Base.CullingWrapper.Set(new EnbSoundCullObj(s));
        s->Base.Counted.RefCount--;   // the wrapper's
        s_events.Clear();
        Assert.True(Frame(5001));
        Assert.Equal(["remove static True state 0", "ended in state 0 scene False"], s_events);
        Assert.True(s->Base.CullingWrapper.IsNull);
        Assert.Equal((0, 1), (s->State, _engine->CompletedSounds.ActiveCount));
        Frame(9000);
        Assert.Equal((0u, 2), (s->Place, s_events.Count));
        EnbRetailHeap.FreeMemory(scene);
        s->Vt->Base.RemoveObserver(&s->Base);
        observer->Sounds.Destruct();
        EnbRetailHeap.FreeMemory(observer);
        Drop(s);
    }

    [Fact]
    public void WithoutAnEndThePlaceStandsStillInTheFrames()
    {
        EnbAudibleSound* s = NewWith();
        s->Vt->SetLoopCount(s, 0);
        s->Vt->Play(s, true);
        At(2500);
        s->Vt->Base.OnFrameUpdate(&s->Base, 16);
        Assert.Equal((0u, 1), (s->Place, s->State));
        s->Vt->UpdatePlayPosition(s);   // when it gets a handle
        Assert.Equal((500u, 0, 1, 2000u), (s->Place, s->LoopsLeft, s->State, s->StartTime));
        s->Vt->Stop(s, true);
        Drop(s);
    }

    private void Step(EnbAudibleSound* s, uint milliseconds)
    {
        _dx8.SetSyncTime(_dx8.TextureClock + milliseconds);
        s->Vt->Base.OnFrameUpdate(&s->Base, milliseconds);
    }

    [Fact]
    public void AFadeRunsByTheFrameTimeAndTheOneOutStopsTheSound()
    {
        EnbAudibleSound* s = NewWith(100000);
        s->Vt->SetVolume(s, 0.8f);
        s->Vt->FadeIn(s, 400);
        Assert.Equal((1, 0f, 0.8f, 1), (s->State, s->CurrentVolume, s->Volume, s->Fade));
        Step(s, 100);
        Assert.Equal(0.25f * 0.8f, s->CurrentVolume);
        Step(s, 50);
        Assert.Equal((250, 0.375f * 0.8f), (s->FadeLeft, s->CurrentVolume));
        Step(s, 1000);
        Assert.Equal((0, 0.8f, 0, 1), (s->FadeLeft, s->CurrentVolume, s->Fade, s->State));

        s->Vt->FadeOut(s, 300);
        Assert.Equal((2, 0.8f), (s->Fade, s->CurrentVolume));
        Step(s, 100);
        Assert.Equal((float)(200.0 / 300) * 0.8f, s->CurrentVolume);
        Assert.Equal(1, s->State);
        Step(s, 200);
        Assert.Equal((0, 0f, 0), (s->Fade, s->CurrentVolume, s->State));

        s->Vt->FadeIn(s, 0);   // no time: 0 / 0 is taken as 0, so it is loud at once
        Step(s, 0);
        Assert.Equal((0.8f, 0), (s->CurrentVolume, s->Fade));
        s->Vt->Stop(s, true);
        Drop(s);
    }

    private static void ToldOfAStop(EnbAudibleSound* s, nint user) => s_events.Add("told");

    [Fact]
    public void ANewBufferStartsASoundThatPlaysAgainAndTheOldOneGoesLater()
    {
        EnbSoundBufferClass* first = NewBuffer(), second = NewBuffer(3000);
        EnbAudibleSound* s = New();
        s->Vt->SetBuffer(s, first);
        Assert.Equal((2, 1000u), (first->Counted.RefCount, s->Duration));
        s->Vt->Play(s, true);
        At(200);
        Calls();
        _engine->StopCallbacks.Add(new EnbSoundStopCallback { Function = &ToldOfAStop });
        s->Vt->SetBuffer(s, second);
        Assert.Empty(s_events);
        Assert.Equal((3, 3, 3000u, 1, 200u), (first->Counted.RefCount, second->Counted.RefCount, s->Duration, s->State, s->StartTime));   // the 2D handles and the delayed release hold one each
        string[] calls = Calls();
        Assert.Equal(("AIL_stop_sample(21)", "AIL_start_sample(21)"), (calls[0], calls[^1]));
        Assert.Equal((0, 1), (_engine->CompletedSounds.ActiveCount, _engine->Playlists[0].ActiveCount));   // not out of the playlist for it
        EnbSoundBufferClass* asked = s->Vt->GetBuffer(s);
        Assert.True(asked == second && s->Vt->PeekBuffer(s) == second);
        Assert.Equal(4, second->Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&asked->Counted);
        s->Vt->SetBuffer(s, null);
        Assert.True(s->Buffer == null);
        Assert.Equal(3000u, s->Duration);
        s->Vt->Stop(s, true);
        Drop(s);
        EnbSoundDelayedRelease.Stop(10000);
        Assert.Equal((1, 1), (first->Counted.RefCount, second->Counted.RefCount));
        EnbHeapRefCountClass.ReleaseRef(&first->Counted);
        EnbHeapRefCountClass.ReleaseRef(&second->Counted);
    }

    [Fact]
    public void WithAHandleMilesIsAskedAndTold()
    {
        EnbAudibleSound* s = NewWith();
        s->Vt->SetMilesHandle(s, 21);
        Calls();
        _miles.Answers["AIL_sample_volume"] = 64;
        _miles.Answers["AIL_sample_pan"] = 127;
        _miles.Answers["AIL_sample_playback_rate"] = 4711;
        Assert.Equal((64 * 0.0078740157f, 1f, 4711), (s->Vt->GetVolume(s), s->Vt->GetPan(s), s->Vt->GetPlaybackRate(s)));
        Assert.Equal((64 * 0.0078740157f, 1f), (s->CurrentVolume, s->Pan));   // kept
        Calls();
        s->Vt->SetPlaybackRate(s, 1234);
        s->Vt->SetPitchFactor(s, 0.3333f);
        s->Vt->SetPan(s, 0.999f);
        s->Vt->SetLoopCount(s, 0);
        s->SoundType = 2;
        s->Vt->SetVolume(s, 0.999f);
        Assert.Equal(["AIL_set_sample_playback_rate(21, 1234)", "AIL_set_sample_playback_rate(21, 7349)", "AIL_set_sample_pan(21, 126)", "AIL_set_sample_loop_count(21, 0)", "AIL_set_sample_volume(21, 63)"], Calls());
        Release(s);
        Assert.Equal(["AIL_set_sample_user_data(21, 0, 0)", "AIL_end_sample(21)"], Calls());
    }

    [Fact]
    public void AChannelThatIsNotToBeHadMeansNoPlay()
    {
        EnbAudibleSound* a = NewWith(), b = NewWith(), c = NewWith();
        a->Vt->SetChannel(a, 1); b->Vt->SetChannel(b, 1); c->Vt->SetChannel(c, 1);
        a->Vt->SetPriority(a, 0.9f);
        c->Vt->SetPriority(c, 1f);
        Assert.True(a->Vt->Play(a, true));
        Assert.False(b->Vt->Play(b, true));
        Assert.Equal((0, 1), (b->State, _engine->Playlists[0].ActiveCount));
        Assert.True(c->Vt->Play(c, true));
        Assert.Equal((0, 1, (nint)c), (a->State, c->State, _engine->LogicalChannels.Vector[0]));
        Assert.Equal((nint)a, _engine->CompletedSounds.Vector[0]);
        c->Vt->Stop(c, true);
        Assert.Equal(0, _engine->LogicalChannels.Vector[0]);
        Release(b);
        Release(c);
        Drop(a);
    }

    [Fact]
    public void TheOldBufferGoesAfterTwoSeconds()
    {
        EnbSoundBufferClass* b = NewBuffer(), other = NewBuffer();
        EnbAudibleSound* s = New();
        s->Vt->SetBuffer(s, b);
        At(100);
        s->Vt->SetBuffer(s, null);
        At(2099);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(2, b->Counted.RefCount);
        At(2100);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(1, b->Counted.RefCount);
        s->Vt->SetBuffer(s, other);
        Release(s);   // so too when the sound goes
        At(4099);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(2, other->Counted.RefCount);
        At(4100);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(1, other->Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        EnbHeapRefCountClass.ReleaseRef(&other->Counted);
    }

    // ---- The scene, by its table ----

    private static EnbSoundSceneClass* NewScene()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundSceneVt>(typeof(EnbAudibleSoundTests));
        t->AddStaticSound = &AddStatic;
        t->RemoveStaticSound = &RemoveStatic;
        var scene = EnbRetailHeap.AllocateMemory<EnbSoundSceneClass>();
        scene->Vt = t;
        return scene;
    }

    private static void AddStatic(EnbSoundSceneClass* self, EnbAudibleSound* s, bool start) => s_events.Add($"add static {start} {s->Base.Scene == self}");
    private static void RemoveStatic(EnbSoundSceneClass* self, EnbAudibleSound* s, bool stop) => s_events.Add($"remove static {stop} state {s->State}");

    [Fact]
    public void ItGoesAmongTheStaticSoundsOnce()
    {
        Assert.Equal((26 * 8, 0x38 / 4 * 8, 0x64 / 4 * 8), (sizeof(EnbSoundSceneVt), Slot(t => &t->AddStaticSound), Slot(t => &t->CollectAudibleSounds)));
        EnbAudibleSound* s = New();
        s->Vt->Base.AddToScene(&s->Base, true);   // no scene
        Assert.False(s->Vt->Base.IsInScene(&s->Base));
        EnbSoundSceneClass* scene = NewScene();
        _engine->Scene = scene;
        s->Vt->Base.AddToScene(&s->Base, true);
        s->Vt->Base.AddToScene(&s->Base, false);
        Assert.Equal(["add static True True"], s_events);
        s->Vt->Base.RemoveFromScene(&s->Base);
        s->Vt->Base.RemoveFromScene(&s->Base);
        Assert.Equal(["add static True True", "remove static True state 0"], s_events);
        Assert.False(s->Vt->Base.IsInScene(&s->Base));
        Release(s);
        EnbRetailHeap.FreeMemory(scene);
    }

    private delegate void* SlotOf(EnbSoundSceneVt* t);
    private static int Slot(SlotOf slot)
    {
        EnbSoundSceneVt table;
        return (int)((byte*)slot(&table) - (byte*)&table);
    }

    [Fact]
    public void EveryLockIsGivenBack()
    {
        EnbAudibleSound* s = NewWith();
        s->Vt->SetChannel(s, 200);          // no such channel: the way out in the middle
        Assert.False(s->Vt->Play(s, true));
        s->Vt->SetChannel(s, 0);
        s->Vt->Play(s, true);
        s->Vt->Pause(s); s->Vt->Pause(s);
        s->Vt->Resume(s); s->Vt->Resume(s);
        s->Vt->Seek(s, 1); s->Vt->Seek(s, 100000);
        s->Vt->GetPan(s); s->Vt->SetPan(s, 0); s->Vt->GetVolume(s); s->Vt->SetVolume(s, 0); s->Vt->SetPriority(s, 0); s->Vt->SetLoopCount(s, 1);
        s->Vt->SetPitchFactor(s, 1); s->Vt->GetPlaybackRate(s); s->Vt->SetPlaybackRate(s, 1);
        s->Vt->Stop(s, true); s->Vt->Stop(s, true);
        Drop(s);
        int held = 0;
        foreach (string c in _miles.Take())
        {
            if (c == "AIL_lock()") held++;
            else if (c == "AIL_unlock()") held--;
            else Assert.True(held > 0, c);   // no call of Miles without it
            Assert.True(held >= 0);
        }
        Assert.Equal(0, held);
    }

    // ---- The proof ----

    private sealed class Model : EnbRenderObjClass
    {
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetBoneIndex(ReadOnlySpan<char> name) => 0;
        public override EnbMatrix3D GetBoneTransform(int index) => default;
        public override void ValidateTransform() { }
    }

    [Fact]
    public void ASoundsWholeLifeTakesNothingFromTheGcHeapAndGivesTheRetailHeapBack()
    {
        var model = new Model();
        EnbSoundBufferClass* buffer = NewBuffer();
        uint time = 0;
        _miles.Recording = false;
        void Round()
        {
            EnbAudibleSound* s = New();
            s->Vt->SetBuffer(s, buffer);
            s->Vt->Base.AttachToBone(&s->Base, model, -1);
            s->Vt->FadeIn(s, 50);
            for (int i = 0; i < 60; i++)
            {
                At(time += 20);
                s->Vt->Base.ApplyAutoPosition(&s->Base);
                Step(s, 20);
            }
            Assert.True(s->State == 0);   // over by itself after 1000 ms
            // What the engine's frame does with a sound that is over (009F0C50).
            _engine->CompletedSounds.ActiveCount = 0;
            _engine->Playlists[0].Delete(0);
            Release(s);
            s->Vt->Play(s, true);
            s->Vt->FadeOut(s, 30);
            Step(s, 40);
            _engine->CompletedSounds.ActiveCount = 0;
            _engine->Playlists[0].Delete(0);
            Release(s);
            Release(s);
            EnbSoundSceneObj.ReleaseObjects();
        }
        // The delayed release runs on a thread of its own: stopped, it releases at once.
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);
        Round();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int live = EnbManagedHandles.Live, count = buffer->Counted.RefCount;
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        EnbAllocations.None(1000, () => Round());
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        Assert.Equal((live, count, 1, 1), (EnbManagedHandles.Live, buffer->Counted.RefCount, count, model.RefCount));
        EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
    }
}
