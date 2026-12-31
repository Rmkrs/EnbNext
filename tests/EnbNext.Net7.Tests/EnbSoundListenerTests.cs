using System.Globalization;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Listener3DClass 00A02C30. Expected calls by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundListenerTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly bool _doppler = EnbSound3D.IsDopplerOn;
    private readonly EnbWWAudioClass* _engine;

    public EnbSoundListenerTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        EnbSoundDelayedRelease.StartOver();
        EnbMiles.Device = _miles;
        EnbSoundClock.Restart(() => 5000);
        _engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        _engine->SampleHandles3D.Add(41);
    }

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbSound3D.IsDopplerOn = _doppler;
        EnbSoundClock.Restart(null);
        EnbMiles.Device = _before;
        CultureInfo.CurrentCulture = _culture;
    }

    private static EnbListener3D* New()
    {
        var s = EnbRetailHeap.AllocateMemory<EnbListener3D>();
        new Span<byte>(s, sizeof(EnbListener3D)).Fill(0xCD);
        return EnbListener3D.Construct(s);
    }

    private string[] Calls() => [.. _miles.Take().Where(c => c is not ("AIL_lock()" or "AIL_unlock()"))];

    [Fact]
    public void ItNeverPlaysAndHasNoRadii()
    {
        EnbListener3DVt table;
        Assert.Equal((107 * 8, 0x1A4 / 4 * 8), (sizeof(EnbListener3DVt), (int)((byte*)&table.OnEnterScene - (byte*)&table)));
        EnbListener3D* s = New();
        EnbAudibleSound* a = &s->Base.Base;
        EnbSoundSceneObj* o = &a->Base;
        Assert.True(o->Vt->AsListener3D(o) == s && o->Vt->AsSound3D(o) == s && o->Vt->AsAudibleSound(o) == s && o->Vt->AsSoundPseudo3D(o) == null);
        a->State = 1;
        a->Duration = 100;
        a->Vt->Seek(a, 5);
        Assert.Equal((3, 0, false, 0u), (a->Vt->GetClassNumber(a), a->Vt->GetState(a), a->Vt->IsPlaying(a), a->Place));
        Assert.False(a->Vt->Pause(a) || a->Vt->Stop(a, true));
        a->State = 2;
        Assert.False(a->Vt->Resume(a));
        a->State = 0;
        o->Vt->SetDropOffRadius(o, 9f);
        s->Vt->Base.SetMaxVolumeRadius(&s->Base, 9f);
        Assert.Equal((0f, 0f, 1f, 0f), (o->Vt->GetDropOffRadius(o), s->Vt->Base.GetMaxVolumeRadius(&s->Base), a->DropOffRadius, s->Base.MaxVolumeRadius));
        a->Vt->AllocateMilesHandle(a);
        s->Vt->OnEnterScene(s);
        Assert.True(a->Handle == null);   // it does not take one
        Assert.Empty(_miles.Take());
        EnbSoundSceneObj.ReleaseRef(o);
    }

    [Fact]
    public void ItsHandleIsSetToTheOriginAndKeptUntilItGoes()
    {
        EnbListener3D* s = New();
        EnbAudibleSound* a = &s->Base.Base;
        a->Vt->SetMilesHandle(a, 7);
        Assert.True(a->Handle == null);   // as any sound it needs a buffer for that
        EnbSoundBufferClass* b = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        a->Vt->SetBuffer(a, b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        a->Vt->SetMilesHandle(a, 7);
        Assert.Equal(["AIL_set_3D_position(7, 0, 0, 0)", "AIL_set_3D_orientation(7, 0, 0, 1, 0, 1, 0)", $"AIL_set_3D_user_data(7, 0, {(nint)s})"], Calls());
        s->Vt->OnLeaveScene(s);
        a->Vt->FreeMilesHandle(a);
        Assert.True(a->Handle != null);
        Assert.Empty(_miles.Take());
        EnbSoundSceneObj.ReleaseRef(&a->Base);
        Assert.Equal(["AIL_set_3D_user_data(7, 0, 0)", "AIL_end_3D_sample(7)"], Calls());
    }

    [Fact]
    public void ItsOwnMoveHasNoDoppler()
    {
        EnbSound3D.IsDopplerOn = true;
        EnbListener3D* s = New();
        EnbSoundSceneObj* o = &s->Base.Base.Base;
        for (int i = 1; i < 4; i++)
        {
            EnbMatrix3D m = EnbMatrix3D.Identity with { M14 = i };
            o->Vt->SetTransform(o, &m);
            Assert.True(o->Vt->OnFrameUpdate(o, 16));
            Assert.Equal((System.Numerics.Vector3.Zero, m), (s->Base.Velocity, s->Base.Base.PreviousTransform));
        }
        EnbSoundSceneObj.ReleaseRef(o);
    }
}
