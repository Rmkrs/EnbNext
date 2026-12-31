using System.Globalization;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Sound3DClass 009F76A0 and the engine's 3D voices 009F15E0. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSound3DTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly bool _doppler = EnbSound3D.IsDopplerOn;
    private readonly EnbWWAudioClass* _engine;
    private uint _now = 5000;

    public EnbSound3DTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;   // floats in the calls
        EnbSoundDelayedRelease.StartOver();
        EnbMiles.Device = _miles;
        EnbSoundClock.Restart(() => _now);
        EnbSoundClock.Now();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        _engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        _engine->SampleHandles3D.Add(41);
        _engine->SampleHandles.Add(21);
        EnbSound3D.IsDopplerOn = true;
        s_log.Clear();
    }

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbSound3D.IsDopplerOn = _doppler;
        EnbSoundClock.Restart(null);
        EnbW3DAssetManager.Instance = _assets;
        EnbMiles.Device = _before;
        CultureInfo.CurrentCulture = _culture;
    }

    private static readonly List<string> s_log = [];

    // A real buffer; its numbers are put in, its file is some bytes.
    private static EnbSoundBufferClass* NewBuffer()
    {
        EnbSoundBufferClass* b = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        b->Buffer = EnbRetailHeap.AllocateMemory(64);
        b->Length = 64;
        b->Duration = 1000;
        b->Rate = 22050;
        b->Bits = 16;
        b->Channels = 1;
        b->Format = 1;
        return b;
    }

    private static EnbSound3D* New()
    {
        var s = EnbRetailHeap.AllocateMemory<EnbSound3D>();
        new Span<byte>(s, sizeof(EnbSound3D)).Fill(0xCD);
        return EnbSound3D.Construct(s);
    }

    private EnbSound3D* NewWith()
    {
        _miles.Answers["AIL_3D_sample_length"] = 44100;   // 1000 ms
        EnbSound3D* s = New();
        EnbSoundBufferClass* b = NewBuffer();
        s->Base.Vt->SetBuffer(&s->Base, b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        _miles.Take();
        return s;
    }

    private void At(uint milliseconds) => _now = 5000 + milliseconds;
    private static void Release(EnbSound3D* s) => EnbSoundSceneObj.ReleaseRef(&s->Base.Base);
    private static EnbSoundSceneObjVt* Obj(EnbSound3D* s) => &s->Vt->Base.Base;
    private string[] Calls() => [.. _miles.Take().Where(c => c is not ("AIL_lock()" or "AIL_unlock()"))];

    private static EnbMatrix3D Shifted(float x, float y, float z) => EnbMatrix3D.Identity with { M14 = x, M24 = y, M34 = z };

    private static void Listen(EnbSound3D* s, EnbMatrix3D m) => Obj(s)->SetListenerTransform(&s->Base.Base, &m);
    private static void Move(EnbSound3D* s, float x, float y, float z)
    {
        var p = new Vector3(x, y, z);
        Obj(s)->SetPosition(&s->Base.Base, &p);
    }
    private static bool Frame(EnbSound3D* s) => Obj(s)->OnFrameUpdate(&s->Base.Base, 16);

    [Fact]
    public void ANewOneHasRetailsValuesAndSlots()
    {
        EnbSound3DVt table;
        Assert.Equal(105 * 8, sizeof(EnbSound3DVt));
        Assert.Equal((0x184 / 4 * 8, 0x198 / 4 * 8), ((int)((byte*)&table.SetVelocity - (byte*)&table), (int)((byte*)&table.SetMaxVolumeRadius - (byte*)&table)));
        EnbSound3D* s = New();
        EnbAudibleSound* a = &s->Base;
        Assert.Equal((2, 0f, 0.5f, 0f, 1f), (a->Vt->GetClassNumber(a), a->Vt->GetPriority(a), a->Vt->PeekPriority(a), s->Vt->GetMaxVolumeRadius(s), s->Vt->GetOuterRadius(s)));
        Assert.True(s->Vt->IsAutoVelocity(s) && !s->Vt->IsStatic(s) && !s->HasPlace);
        Assert.True(Obj(s)->AsSound3D(&a->Base) == s && Obj(s)->AsAudibleSound(&a->Base) == s && Obj(s)->AsSoundPseudo3D(&a->Base) == null && Obj(s)->AsListener3D(&a->Base) == null);
        Assert.Equal((0u, 0u, 0f, 0f, 0f, Vector3.Zero, Vector3.Zero), (s->LastUpdate, s->LastListenerUpdate, s->MinPitchFactor, s->MaxPitchFactor, s->DopplerFactor, s->Velocity, s->ListenerVelocity));
        a->IsCulled = false;
        Assert.Equal(0.5f, a->Vt->GetPriority(a));   // one that is not heard has none
        s->Vt->SetStatic(s, true);
        s->Vt->SetAutoVelocity(s, false);
        Assert.True(s->Vt->IsStatic(s) && !s->Vt->IsAutoVelocity(s));
        uint id = a->Base.Id;
        Assert.True(EnbSoundSceneObj.InTable(id, out _) == &a->Base);
        Release(s);
        Assert.True(EnbSoundSceneObj.InTable(id, out _) == null);
    }

    [Fact]
    public void TheFirstPlaceIsAlsoTheOneBeforeAndAnEqualOneIsNotTaken()
    {
        EnbSound3D* s = New();
        Move(s, 1, 2, 3);
        Assert.Equal((Shifted(1, 2, 3), Shifted(1, 2, 3), true), (s->Base.Transform, s->Base.PreviousTransform, s->HasPlace));
        Move(s, 4, 2, 3);
        Assert.Equal((Shifted(4, 2, 3), Shifted(1, 2, 3)), (s->Base.Transform, s->Base.PreviousTransform));
        s->Base.IsDirty = false;
        Move(s, 4, 2, 3);
        Assert.False(s->Base.IsDirty);
        Assert.Equal(Shifted(1, 2, 3), s->Base.PreviousTransform);
        EnbMatrix3D m = Shifted(9, 9, 9);
        Obj(s)->SetTransform(&s->Base.Base, &m);   // by the whole transform the one before stays
        Assert.Equal((m, Shifted(1, 2, 3), true), (s->Base.Transform, s->Base.PreviousTransform, s->Base.IsDirty));
        s->Base.IsDirty = false;
        Obj(s)->SetTransform(&s->Base.Base, &m);
        Assert.False(s->Base.IsDirty);
        m.M33 = 2;
        Obj(s)->SetTransform(&s->Base.Base, &m);
        Assert.True(s->Base.IsDirty);
        Release(s);

        s = New();
        Obj(s)->SetTransform(&s->Base.Base, &m);
        Assert.Equal((m, m, true), (s->Base.Transform, s->Base.PreviousTransform, s->HasPlace));
        Release(s);
    }

    [Fact]
    public void ItsVoiceIsA3DSampleAndGetsAllOfItAsTheListenerHearsIt()
    {
        _engine->EffectsLevel = 0.5f;
        EnbSound3D* s = NewWith();
        EnbAudibleSound* a = &s->Base;
        a->Vt->SetVolume(a, 0.5f);
        a->Vt->SetLoopCount(a, 2);
        a->Vt->SetPitchFactor(a, 2f);
        Obj(s)->SetDropOffRadius(&a->Base, 300f);
        s->Vt->SetMaxVolumeRadius(s, 20f);
        // The sound turned and set in front of a listener that looks along the world's y axis.
        var at = new EnbMatrix3D { M11 = 1, M22 = 0, M23 = -1, M32 = 1, M33 = 0, M14 = 6, M24 = 107, M34 = 3 };
        Obj(s)->SetTransform(&a->Base, &at);
        Listen(s, new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1, M14 = 10, M24 = 100, M34 = 1 });
        Assert.True(a->Vt->Play(a, true));
        Assert.Equal((1, true), (a->State, a->Handle == null));   // it is culled still
        Assert.Empty(Calls());
        Obj(s)->CullSound(&a->Base, false);
        string[] calls = [.. Calls().Select(c => c.Replace("-0,", "0,").Replace("-0)", "0)"))];
        Assert.Equal("AIL_3D_user_data(41, 0)", calls[0]);
        Assert.StartsWith("AIL_set_3D_sample_file(41, ", calls[1]);
        // In his eyes 7 ahead, 4 to the left, 2 up: Miles' (-left, up, ahead). His rows: ahead (0,1,0), left (-1,0,0), up (0,0,1).
        Assert.Equal([
            "AIL_set_3D_sample_volume(41, 63)", "AIL_set_3D_sample_loop_count(41, 2)", "AIL_set_3D_sample_distances(41, 300, 20)",
            "AIL_set_3D_sample_effects_level(41, 0.5)", "AIL_set_3D_position(41, -4, 2, 7)", "AIL_set_3D_orientation(41, 1, 0, 0, 0, 0, -1)",
            "AIL_set_3D_sample_playback_rate(41, 44100)", "AIL_start_3D_sample(41)", "AIL_set_3D_sample_loop_count(41, 2)",
            "AIL_set_3D_sample_offset(41, 0)", $"AIL_set_3D_user_data(41, 0, {(nint)s})"], [.. calls.Where(c => !c.Contains("length") && !c.Contains("_file") && !c.StartsWith("AIL_3D"))]);
        Obj(s)->SetDropOffRadius(&a->Base, 200f);
        s->Vt->SetMaxVolumeRadius(s, 1f);
        s->Vt->SetMaxVolumeRadius(s, 0.5f);
        Assert.Equal(["AIL_set_3D_sample_distances(41, 200, 20)", "AIL_set_3D_sample_distances(41, 200, 1)", "AIL_set_3D_sample_distances(41, 200, 1)"], Calls());
        Assert.Equal(0.5f, s->Vt->GetMaxVolumeRadius(s));
        a->Vt->Stop(a, true);
        EnbSoundSceneObj.ReleaseRef(&a->Base);
        _engine->Playlists[0].ActiveCount = 0;
        Release(s);
    }

    [Fact]
    public void NearItsEndItGetsSofter()
    {
        EnbSound3D* s = NewWith();
        EnbAudibleSound* a = &s->Base;
        a->Vt->SetMilesHandle(a, 41);
        a->Vt->SetVolume(a, 0.8f);
        s->Vt->SetAutoVelocity(s, false);
        Obj(s)->SetDropOffRadius(&a->Base, 100f);
        float At(float x, float y, float z)
        {
            a->CurrentVolume = 0.123f;
            Move(s, x, y, z);
            Frame(s);
            return a->CurrentVolume;
        }
        Listen(s, Shifted(1, 0, 0));
        Assert.Equal(0.8f, At(51, 0, 0));
        Assert.Equal(0.8f, At(1, -84.9f, 0));
        Assert.Equal((1f - 5f / 15f) * 0.8f, At(1, 0, 90));
        Assert.Equal(0f, At(101, 0, 0));
        Assert.Equal(0.123f, At(102, 0, 0));       // farther: left as it is, the scene takes it out
        // The longest side + 0.34375 of the middle one + 0.25 of the shortest. When the middle side is found last, it counts for the shortest one too.
        float right = (1f - (74f + 37f * 0.34375f + 18.5f * 0.25f - 85f) / 15f) * 0.8f, twice = (1f - (74f + 37f * 0.34375f + 37f * 0.25f - 85f) / 15f) * 0.8f;
        Assert.Equal((right, right, twice), (At(75, 37, -18.5f), At(38, 74, 18.5f), At(75, 18.5f, 37)));
        Assert.Equal((twice, twice, twice), (At(19.5f, 74, 37), At(38, 18.5f, 74), At(19.5f, -37, 74)));
        Obj(s)->SetDropOffRadius(&a->Base, 0f);
        Assert.Equal(0.123f, At(5, 5, 5));
        Release(s);
    }

    [Fact]
    public void TheListenersVelocityIsHisWayOverTheTime()
    {
        EnbSound3D* s = New();
        At(100);
        Listen(s, Shifted(10, 20, 30));
        Assert.Equal((new Vector3(10, 20, 30), 100u), (s->ListenerVelocity, s->LastListenerUpdate));   // the first time: over 1 ms
        At(150);
        Listen(s, Shifted(20, 20, 25));
        Assert.Equal((new Vector3(0.02f * 10f, 0f, 0.02f * -5f), 150u), (s->ListenerVelocity, s->LastListenerUpdate));
        At(200);
        Listen(s, Shifted(20, 20, 25));   // stands still: nothing is taken, the velocity stays
        Assert.Equal((new Vector3(0.02f * 10f, 0f, 0.02f * -5f), 150u), (s->ListenerVelocity, s->LastListenerUpdate));
        EnbSound3D.IsDopplerOn = false;
        Listen(s, Shifted(0, 0, 0));
        Assert.Equal((new Vector3(0.02f * 10f, 0f, 0.02f * -5f), Shifted(0, 0, 0)), (s->ListenerVelocity, s->Base.ListenerTransform));
        Release(s);
    }

    [Fact]
    public void ItsVelocityIsItsWaySinceTheLastFrame()
    {
        EnbSound3D* s = New();
        Move(s, 0, 0, 0);          // where it is: not taken as its first place
        Assert.False(s->HasPlace);
        s->Base.Transform.M14 = 3;   // as the derived class sets it, without having a place before: no way, no velocity
        At(50);
        Frame(s);
        Assert.Equal(Vector3.Zero, s->Velocity);
        Move(s, 1, 0, 0);
        At(100);
        Frame(s);
        Assert.Equal((100u, Vector3.Zero), (s->LastUpdate, s->Velocity));
        Move(s, 6, 0, -10);
        At(120);
        Frame(s);
        Assert.Equal((new Vector3(5 * 0.05f, 0, -10 * 0.05f), 120u, Shifted(6, 0, -10)), (s->Velocity, s->LastUpdate, s->Base.PreviousTransform));
        Frame(s);   // it stands still: the velocity stays
        Assert.Equal(new Vector3(5 * 0.05f, 0, -10 * 0.05f), s->Velocity);
        Move(s, 9, 0, 0);
        Frame(s);   // no time has gone by
        Assert.Equal(Vector3.Zero, s->Velocity);
        Vector3 v;
        s->Velocity = new Vector3(1, 2, 3);
        s->Vt->GetVelocity(s, &v);
        Assert.Equal(new Vector3(1, 2, 3), v);
        foreach (bool option in new[] { true, false })
        {
            EnbSound3D.IsDopplerOn = option;
            s->AutoVelocity = !option;
            Move(s, option ? 7 : 8, 0, 0);
            At(option ? 200u : 300u);
            Frame(s);
            Assert.Equal((new Vector3(1, 2, 3), option ? 200u : 300u), (s->Velocity, s->LastUpdate));
        }
        Release(s);
    }

    // The pitch it gets with these limits after a velocity (0.85 of it is kept) at 100 ahead of a listener that stands still.
    private float Pitch(Vector3 velocity, float factor, float milliseconds, float current = 1f, float least = 0.1f, float most = 10f)
    {
        EnbSound3D* s = NewWith();
        s->Base.Vt->SetMilesHandle(&s->Base, 41);
        Move(s, 100, 0, 0);
        s->DopplerFactor = factor;
        s->MinPitchFactor = least;
        s->MaxPitchFactor = most;
        s->Base.PitchFactor = current;
        s->Vt->SetVelocity(s, &velocity, milliseconds);
        float pitch = s->Base.PitchFactor;
        Release(s);
        return pitch;
    }

    [Fact]
    public void ThePitchFollowsTheSpeedTowardTheListener()
    {
        const float forever = 1e6f;
        // Toward him with 0.4: 0.85 * 0.4 of 3.4 is a tenth, so 3.4 / 3.06; away 3.4 / 3.74. 1 / sqrt in 00447C40 is an estimate that is good to 1e-6.
        Assert.Equal(1f / 0.9f, Pitch(new Vector3(-0.4f, 0, 0), 1f, forever), 0.00001f);
        Assert.Equal(1f / 1.1f, Pitch(new Vector3(0.4f, 0, 0), 1f, forever), 0.00001f);
        Assert.Equal(1f, Pitch(new Vector3(0, 5f, 0), 1f, forever), 0.00001f);          // across
        Assert.Equal(1f / 0.8f, Pitch(new Vector3(-0.4f, 0, 0), 2f, forever), 0.00001f);  // the game's factor
        Assert.Equal(1f / 0.9f, Pitch(new Vector3(-0.4f, 0.4f, 0), 1f, forever), 0.00001f);  // aslant: only the part toward him
        Assert.Equal(3.4f, Pitch(new Vector3(-100f, 0, 0), 1f, forever));                 // as fast as sound: over 1
        Assert.Equal(0.5f, Pitch(new Vector3(100f, 0, 0), 1f, forever));
        Assert.Equal(1.05f, Pitch(new Vector3(-0.4f, 0, 0), 1f, forever, most: 1.05f));
        Assert.Equal(0.95f, Pitch(new Vector3(0.4f, 0, 0), 1f, forever, least: 0.95f));
        // A step of 0.05 * 0.03003003 a millisecond.
        float step = 20f * 0.05f * BitConverter.UInt32BitsToSingle(0x3CF6018A);
        Assert.Equal(1f + step, Pitch(new Vector3(-100f, 0, 0), 1f, 20f));
        Assert.Equal(1f - step, Pitch(new Vector3(100f, 0, 0), 1f, 20f));
        Assert.Equal(0f, Pitch(new Vector3(-100f, 0, 0), 1f, 20f, least: 0f, most: 0f));   // as the constructor leaves the limits
    }

    [Fact]
    public void AVelocityIsSmoothedOnlyWithAHandle()
    {
        EnbSound3D* s = NewWith();
        Move(s, 100, 0, 0);
        var v = new Vector3(-0.4f, 0, 0);
        s->Vt->SetVelocity(s, &v, 10f);
        Assert.Equal(v, s->Velocity);
        s->Base.Vt->SetMilesHandle(&s->Base, 41);
        s->ListenerVelocity = new Vector3(0.1f, 0, 0);
        v.X = -0.7f;
        s->Vt->SetVelocity(s, &v, 10f);
        // Straight toward him: the listener's velocity comes off, 0.85 of that and 0.15 of the last one.
        Assert.Equal(-0.8f * 0.85f - 0.4f * 0.15f, s->Velocity.X, 0.00001f);
        // He runs away faster than it follows: 0.4 a millisecond farther. Kept is the way times the cosine toward him, which is -1.
        float last = s->Velocity.X;
        s->ListenerVelocity = new Vector3(-0.5f, 0, 0);
        v.X = -0.1f;
        s->Vt->SetVelocity(s, &v, 10f);
        Assert.Equal(-0.4f * 0.85f + last * 0.15f, s->Velocity.X, 0.00001f);
        Release(s);
    }

    [Fact]
    public void ANewPlayStartsTheTimeOfItsWay()
    {
        EnbSound3D* s = New();
        At(400);
        s->Base.Vt->Play(&s->Base, true);
        Assert.Equal(400u, s->LastUpdate);
        At(500);
        s->Base.Vt->Play(&s->Base, true);
        Assert.Equal(400u, s->LastUpdate);
        s->Base.Vt->Stop(&s->Base, true);
        Release(s);
        Release(s);
        _engine->Playlists[0].ActiveCount = 0;
    }

    // ---- The scene, by its table ----

    private static EnbSound3D* s_updated;

    private static EnbSoundSceneClass* NewScene()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundSceneVt>(typeof(EnbSound3DTests));
        t->AddStaticSound = &AddStatic;
        t->RemoveStaticSound = &RemoveStatic;
        t->AddSound = &Add;
        t->RemoveSound = &Remove;
        t->UpdateSound = &Update;
        var scene = EnbRetailHeap.AllocateMemory<EnbSoundSceneClass>();
        scene->Vt = t;
        return scene;
    }

    private static void AddStatic(EnbSoundSceneClass* self, EnbAudibleSound* s, bool start) => s_log.Add($"add static {start}");
    private static void RemoveStatic(EnbSoundSceneClass* self, EnbAudibleSound* s, bool stop) => s_log.Add($"remove static {stop}");
    private static void Add(EnbSoundSceneClass* self, EnbAudibleSound* s, bool start) => s_log.Add($"add {start} {s->Base.Scene == null}");
    private static void Remove(EnbSoundSceneClass* self, EnbAudibleSound* s, bool stop) => s_log.Add($"remove {stop}");
    private static void Update(EnbSoundSceneClass* self, EnbSoundCullObj? wrapper) => s_log.Add($"update {(nint)wrapper!.Sound - (nint)s_updated}");

    [Fact]
    public void TheSceneTakesItAmongTheMovingOnesAndIsToldWhenItMoved()
    {
        EnbSoundSceneClass* scene = NewScene();
        _engine->Scene = scene;
        EnbSound3D* s = New();
        EnbSoundSceneObj* o = &s->Base.Base;
        Obj(s)->AddToScene(o, true);
        Obj(s)->AddToScene(o, true);
        Assert.Equal(["add True True"], s_log);   // it knows the scene only after that
        Frame(s);
        Assert.Single(s_log);                      // no wrapper yet
        s_updated = s;
        o->CullingWrapper.Set(new EnbSoundCullObj(&s->Base));
        o->Counted.RefCount--;   // the wrapper's
        Frame(s);
        Frame(s);
        Assert.Equal(["add True True", "update 0"], s_log);
        Move(s, 1, 1, 1);
        Frame(s);
        Assert.Equal(3, s_log.Count);
        Obj(s)->RemoveFromScene(o);
        Assert.True(o->Scene == null && o->CullingWrapper.IsNull);
        s->Vt->SetStatic(s, true);
        Obj(s)->AddToScene(o, false);
        Obj(s)->RemoveFromScene(o);
        Obj(s)->RemoveFromScene(o);
        Assert.Equal(["remove True", "add static False", "remove static True"], s_log[3..]);
        Release(s);
        EnbRetailHeap.FreeMemory(scene);
    }

    // ---- The engine's 3D voices ----

    [Fact]
    public void AnyOtherSoundCanLoseItsVoiceToAHigherPriority()
    {
        _engine->SampleHandles3D.Add(42);
        EnbSound3D* low = New(), high = New(), s = New();
        foreach (nint p in new[] { (nint)low, (nint)high, (nint)s }) ((EnbSound3D*)p)->Base.IsCulled = false;
        low->Base.Priority = 0.2f;
        low->Base.SoundType = 0;   // a 2D voice of music stays its own, a 3D one does not
        high->Base.Priority = 0.8f;
        _miles.AIL_set_3D_user_data(42, 0, (nint)high);
        Assert.Equal(41, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        _miles.AIL_set_3D_user_data(41, 0, (nint)low);
        Assert.Equal(41, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        s->Base.Priority = 0.1f;
        Assert.Equal(-1, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        s->Base.SoundType = 2;     // nor does the type help
        Assert.Equal(-1, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        s->Base.Group = high->Base.Group = 5;
        s->Base.GroupLimit = 1;
        s->Base.RuntimePriority = 1f;
        Assert.Equal(42, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        _engine->IsDialogOn = false;
        Assert.Equal(-1, EnbWWAudioClass.Take3DSampleHandle(_engine, &s->Base));
        Release(low); Release(high); Release(s);
    }

    [Fact]
    public void AMovingSoundTakesNothingFromTheGcHeap()
    {
        EnbSound3D* s = NewWith();
        s->DopplerFactor = 1f;
        s->MaxPitchFactor = 2f;
        s->Base.IsCulled = false;
        s->Base.LoopCount = 0;
        s->Base.Vt->Play(&s->Base, true);
        _miles.Recording = false;
        uint time = 0;
        void Round()
        {
            At(time += 16);
            Move(s, time % 90, 3, time % 7);
            Listen(s, Shifted(0, time % 5, 0));
            Frame(s);
        }
        Round();
        EnbAllocations.None(1000, () => Round());
        s->Base.Vt->Stop(&s->Base, true);
        Release(s);
        Release(s);
        _engine->Playlists[0].ActiveCount = 0;
    }
}
