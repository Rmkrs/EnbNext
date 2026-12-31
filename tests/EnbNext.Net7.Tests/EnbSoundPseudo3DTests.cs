using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>SoundPseudo3DClass 009FF910. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundPseudo3DTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly bool _doppler = EnbSound3D.IsDopplerOn;
    private readonly EnbWWAudioClass* _engine;
    private uint _now = 5000;

    public EnbSoundPseudo3DTests()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbMiles.Device = _miles;
        EnbSoundClock.Restart(() => _now);
        EnbSoundClock.Now();
        _engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        _engine->SampleHandles.Add(21);
        _engine->SampleHandles3D.Add(41);
        EnbSound3D.IsDopplerOn = true;
    }

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbSound3D.IsDopplerOn = _doppler;
        EnbSoundClock.Restart(null);
        EnbMiles.Device = _before;
    }

    private EnbSoundPseudo3D* New(bool buffer = true)
    {
        var s = EnbRetailHeap.AllocateMemory<EnbSoundPseudo3D>();
        new Span<byte>(s, sizeof(EnbSoundPseudo3D)).Fill(0xCD);
        EnbSoundPseudo3D.Construct(s);
        if (!buffer) return s;
        EnbSoundBufferClass* b = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        b->Duration = 1000;
        _miles.Answers["AIL_sample_ms_position.total"] = 1000;
        Sound(s)->Vt->SetBuffer(Sound(s), b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        _miles.Take();
        return s;
    }

    private static EnbAudibleSound* Sound(EnbSoundPseudo3D* s) => &s->Base.Base;
    private static EnbSoundSceneObj* Obj(EnbSoundPseudo3D* s) => &s->Base.Base.Base;
    private static void Release(EnbSoundPseudo3D* s) => EnbSoundSceneObj.ReleaseRef(Obj(s));
    private string[] Calls() => [.. _miles.Take().Where(c => c is not ("AIL_lock()" or "AIL_unlock()"))];
    private static EnbMatrix3D Shifted(float x, float y, float z) => EnbMatrix3D.Identity with { M14 = x, M24 = y, M34 = z };

    [Fact]
    public void ItIsBothKindsAndHasRetailsSlots()
    {
        EnbSoundPseudo3DVt table;
        Assert.Equal((109 * 8, 0x1A8 / 4 * 8), (sizeof(EnbSoundPseudo3DVt), (int)((byte*)&table.UpdateVolumeAt - (byte*)&table)));
        EnbSoundPseudo3D* s = New(false);
        EnbSoundSceneObjVt* v = Obj(s)->Vt;
        Assert.True(v->AsSound3D(Obj(s)) == s && v->AsSoundPseudo3D(Obj(s)) == s && v->AsAudibleSound(Obj(s)) == s && v->AsListener3D(Obj(s)) == null);
        Assert.Equal((4, 0f), (Sound(s)->Vt->GetClassNumber(Sound(s)), Sound(s)->Vt->GetPriority(Sound(s))));
        Release(s);
    }

    [Fact]
    public void PlacesAreTakenAsTheyComeAndNothingIsKeptOfTheLast()
    {
        EnbSoundPseudo3D* s = New(false);
        EnbSoundSceneObjVt* v = Obj(s)->Vt;
        EnbMatrix3D m = Shifted(1, 2, 3);
        Sound(s)->IsDirty = false;
        v->SetTransform(Obj(s), &m);
        Assert.Equal((m, EnbMatrix3D.Identity, true, false), (Sound(s)->Transform, Sound(s)->PreviousTransform, Sound(s)->IsDirty, s->Base.HasPlace));
        Sound(s)->IsDirty = false;
        v->SetTransform(Obj(s), &m);
        Assert.True(Sound(s)->IsDirty);
        Sound(s)->IsDirty = false;
        var p = new System.Numerics.Vector3(4, 5, 6);
        v->SetPosition(Obj(s), &p);
        Assert.Equal((Shifted(4, 5, 6), EnbMatrix3D.Identity, true), (Sound(s)->Transform, Sound(s)->PreviousTransform, Sound(s)->IsDirty));
        Sound(s)->IsDirty = false;
        v->SetListenerTransform(Obj(s), &m);
        v->SetDropOffRadius(Obj(s), 70f);
        s->Vt->Base.SetMaxVolumeRadius(&s->Base, 30f);
        Assert.Equal((m, 70f, 30f, false), (Sound(s)->ListenerTransform, v->GetDropOffRadius(Obj(s)), s->Vt->Base.GetMaxVolumeRadius(&s->Base), Sound(s)->IsDirty));
        Assert.Equal((0u, System.Numerics.Vector3.Zero), (s->Base.LastListenerUpdate, s->Base.ListenerVelocity));   // no Doppler for it
        Assert.Empty(_miles.Take());
        Release(s);
    }

    [Fact]
    public void ItsVoiceAndItsBufferGoWithIt()
    {
        EnbSoundBufferClass* b = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        EnbSoundPseudo3D* s = New(false);
        EnbAudibleSound* a = Sound(s);
        a->Vt->SetBuffer(a, b);
        Assert.Equal(2, b->Counted.RefCount);
        a->Vt->SetMilesHandle(a, 21);
        Assert.Equal(3, b->Counted.RefCount);   // the handle holds it too
        Calls();
        Release(s);
        Assert.Contains("AIL_set_sample_user_data(21, 0, 0)", Calls());
        _now += 5000;
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(1, b->Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void ItsVoiceIsA2DSampleWithTheVolumeOfItsDistance()
    {
        EnbSoundPseudo3D* s = New();
        EnbAudibleSound* a = Sound(s);
        EnbMatrix3D m = Shifted(40, 0, 0);
        Obj(s)->Vt->SetTransform(Obj(s), &m);
        Obj(s)->Vt->SetDropOffRadius(Obj(s), 70f);
        s->Vt->Base.SetMaxVolumeRadius(&s->Base, 10f);
        a->IsCulled = false;
        a->Vt->Play(a, false);   // it asks for a voice all the same: it is heard
        string[] calls = Calls();
        Assert.Equal("AIL_sample_user_data(21, 0)", calls[0]);
        Assert.Contains("AIL_set_sample_volume(21, 127)", calls);        // the base's, then its own: half of 127
        Assert.Equal(["AIL_set_sample_volume(21, 63)", "AIL_start_sample(21)"], calls[^2..]);
        Assert.True(a->Handle->Vt->As2DHandle(a->Handle) != null);
        a->Vt->UpdateVolume(a);
        Assert.Equal(["AIL_set_sample_volume(21, 63)"], Calls());
        a->Vt->Stop(a, true);
        _engine->Playlists[0].ActiveCount = 0;
        Release(s);
        Release(s);
    }

    [Fact]
    public void TheVolumeFallsInALineBetweenTheTwoRadii()
    {
        EnbSoundPseudo3D* s = New();
        EnbAudibleSound* a = Sound(s);
        a->Vt->SetMilesHandle(a, 21);
        a->CurrentVolume = 0.8f;
        _engine->EffectVolume = 0.5f;
        a->DropOffRadius = 60f;
        s->Base.MaxVolumeRadius = 20f;
        int Volume(float distance)
        {
            Calls();
            s->Vt->UpdateVolumeAt(s, distance);
            string call = Assert.Single(Calls());
            return int.Parse(call["AIL_set_sample_volume(21, ".Length..^1]);
        }
        // 0.8 * 0.5 * 127 = 50.8 in full.
        Assert.Equal((50, 50, 38, 25, 0, 0), (Volume(0), Volume(20), Volume(30), Volume(40), Volume(60), Volume(1000)));
        s->Base.MaxVolumeRadius = 60f;   // no room between them: 0 / 0 is no number at 60 only when farther than it
        Assert.Equal((50, 0), (Volume(60), Volume(61)));
        a->DropOffRadius = 50f;          // the wrong way round: farther than the inner one it is louder than full, held at full
        Assert.Equal(50, Volume(65));
        a->Vt->FreeMilesHandle(a);
        Calls();
        s->Vt->UpdateVolumeAt(s, 1f);
        s->Vt->UpdateDistance(s);
        s->Vt->UpdatePan(s);
        Assert.Empty(Calls());
        Release(s);
    }

    [Fact]
    public void ThePanFollowsTheAngleFromTheListenersFace()
    {
        EnbSoundPseudo3D* s = New();
        EnbAudibleSound* a = Sound(s);
        a->Vt->SetMilesHandle(a, 21);
        int Pan(float x, float y, float z)
        {
            EnbMatrix3D m = Shifted(x + 100, y, z);
            Obj(s)->Vt->SetTransform(Obj(s), &m);
            Calls();
            s->Vt->UpdatePan(s);
            string call = Assert.Single(Calls());
            return int.Parse(call["AIL_set_sample_pan(21, ".Length..^1]);
        }
        EnbMatrix3D listener = Shifted(100, 0, 0);   // looks along x, y is his left, z up
        Obj(s)->Vt->SetListenerTransform(Obj(s), &listener);
        // (0.5 - 0.5 * sin) * 127, chopped: 63.5 ahead, 0 left, 127 right, 18.6 and 108.4 half way.
        Assert.Equal((63, 0, 127, 18, 108), (Pan(10, 0, 0), Pan(0, 10, 0), Pan(0, -10, 0), Pan(10, 10, 0), Pan(10, -10, 0)));
        Assert.Equal((63, 18, 108, 63, 63), (Pan(-10, 0, 0), Pan(-10, 10, 0), Pan(-10, -10, 0), Pan(0, 0, 10), Pan(0, 0, 0)));
        listener = new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1, M14 = 100 };   // now along y: his left is -x
        Obj(s)->Vt->SetListenerTransform(Obj(s), &listener);
        Assert.Equal((63, 0, 127), (Pan(0, 10, 0), Pan(-10, 0, 0), Pan(10, 0, 0)));
        Release(s);
    }

    [Fact]
    public void AFrameSetsVolumeAndPanAndDoesTheRestOfThe3DSound()
    {
        EnbSoundPseudo3D* s = New();
        EnbAudibleSound* a = Sound(s);
        a->Vt->SetMilesHandle(a, 21);
        a->DropOffRadius = 100f;
        EnbMatrix3D m = Shifted(50, 0, 0);
        Obj(s)->Vt->SetTransform(Obj(s), &m);
        Calls();
        _now += 30;
        Assert.True(Obj(s)->Vt->OnFrameUpdate(Obj(s), 16));
        // At the end the place of a 3D sample is set all the same: a 2D handle gives 0 for it, which Miles does not know.
        string[] calls = Calls();
        Assert.Equal(["AIL_set_sample_volume(21, 63)", "AIL_set_sample_pan(21, 63)"], calls[..2]);
        Assert.Equal((4, true, true), (calls.Length, calls[2].StartsWith("AIL_set_3D_position(0, "), calls[3].StartsWith("AIL_set_3D_orientation(0, ")));
        m.M14 = 60;
        Obj(s)->Vt->SetTransform(Obj(s), &m);
        _now += 30;
        Obj(s)->Vt->OnFrameUpdate(Obj(s), 16);
        // It has no place before the last one (+0x138 stays 0), so its way gives no velocity and the pitch stays.
        Assert.Equal((60u, m, 1f, System.Numerics.Vector3.Zero), (s->Base.LastUpdate, a->PreviousTransform, a->PitchFactor, s->Base.Velocity));
        a->Vt->FreeMilesHandle(a);
        Calls();
        Obj(s)->Vt->OnFrameUpdate(Obj(s), 16);
        Assert.Empty(Calls());
        Release(s);
    }

    [Fact]
    public void AMovingOneTakesNothingFromTheGcHeap()
    {
        EnbSoundPseudo3D* s = New();
        EnbAudibleSound* a = Sound(s);
        a->IsCulled = false;
        a->LoopCount = 0;
        s->Base.MaxPitchFactor = 2f;
        a->Vt->Play(a, true);
        _miles.Recording = false;
        uint i = 0;
        void Round()
        {
            _now += 16;
            i++;
            EnbMatrix3D m = Shifted(i % 50, i % 7, 0);
            Obj(s)->Vt->SetTransform(Obj(s), &m);
            Obj(s)->Vt->OnFrameUpdate(Obj(s), 16);
        }
        Round();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Round());
        a->Vt->Stop(a, true);
        _engine->Playlists[0].ActiveCount = 0;
        Release(s);
        Release(s);
    }
}
