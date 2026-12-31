using System.Globalization;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>SoundSceneClass 009F93F0. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundSceneTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly bool _doppler = EnbSound3D.IsDopplerOn;
    private readonly EnbWWAudioClass* _engine;
    private readonly EnbSoundSceneClass* _scene;
    private uint _now = 5000;

    public EnbSoundSceneTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        EnbSoundDelayedRelease.StartOver();
        EnbMiles.Device = _miles;
        EnbSoundClock.Restart(() => _now);
        EnbSoundClock.Now();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        _engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        for (nint i = 41; i < 45; i++) _engine->SampleHandles3D.Add(i);
        EnbSound3D.IsDopplerOn = false;
        var memory = EnbRetailHeap.AllocateMemory<EnbSoundSceneClass>();
        new Span<byte>(memory, sizeof(EnbSoundSceneClass)).Fill(0xCD);
        _scene = EnbSoundSceneClass.Construct(memory);
        _engine->Scene = _scene;
        _miles.Answers["AIL_3D_sample_length"] = 44100;
    }

    public void Dispose()
    {
        _engine->Scene = null;
        _scene->Vt->ScalarDeletingDestructor(_scene, 1);
        EnbSoundDelayedRelease.StartOver();
        for (int i = 0; i < 3; i++) _engine->Playlists[i].ActiveCount = 0;
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbSound3D.IsDopplerOn = _doppler;
        EnbSoundClock.Restart(null);
        EnbW3DAssetManager.Instance = _assets;
        EnbMiles.Device = _before;
        CultureInfo.CurrentCulture = _culture;
    }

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

    // At a place, with a radius, playing for ever.
    private static EnbSound3D* New(float x, float y, float z, float radius)
    {
        EnbSound3D* s = EnbSound3D.Construct(EnbRetailHeap.AllocateMemory<EnbSound3D>());
        EnbSoundBufferClass* b = NewBuffer();
        s->Base.Vt->SetBuffer(&s->Base, b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        s->Base.Vt->SetLoopCount(&s->Base, 0);
        Move(s, x, y, z);
        O(s)->Vt->SetDropOffRadius(O(s), radius);
        return s;
    }

    private static EnbSoundSceneObj* O(EnbSound3D* s) => &s->Base.Base;
    private static void Move(EnbSound3D* s, float x, float y, float z)
    {
        var p = new Vector3(x, y, z);
        O(s)->Vt->SetPosition(O(s), &p);
    }
    private static void Add(EnbSound3D* s, bool start = false) => O(s)->Vt->AddToScene(O(s), start);
    private static void Remove(EnbSound3D* s) => O(s)->Vt->RemoveFromScene(O(s));
    private static void Release(EnbSound3D* s) => EnbSoundSceneObj.ReleaseRef(O(s));
    private void Listen(float x, float y, float z)
    {
        var p = new Vector3(x, y, z);
        _scene->Vt->SetListenerPosition(_scene, &p);
    }
    private void Frame() => _scene->Vt->OnFrameUpdate(_scene, 16);
    // What the engine's frame does with those that play (009F1150).
    private static void Step(EnbSound3D* s) => O(s)->Vt->OnFrameUpdate(O(s), 16);

    private static List<nint> In(EnbHeapMultiList* list)
    {
        List<nint> found = [];
        for (EnbHeapMultiListNode* n = list->Sentinel.Next; n != &list->Sentinel; n = n->Next) found.Add((nint)n->Object);
        return found;
    }
    private List<nint> Heard => In(&_scene->Audible);
    private void Due(uint milliseconds)
    {
        _now += milliseconds;
        EnbSoundDelayedRelease.ReleaseDue();
    }

    [Fact]
    public void ANewSceneHasAListenerAndItsExtents()
    {
        Assert.Equal((new Vector3(-500f), new Vector3(500f), false), (_scene->Least, _scene->Greatest, _scene->IsBatchMode));
        Assert.Equal(1, _scene->Listener->Base.Counted.RefCount);
        Assert.True(_scene->Listener->Base.Vt->AsListener3D(&_scene->Listener->Base) == _scene->Listener);
        Assert.True(_scene->Vt->GetSecondListener(_scene) == null);
        EnbGridCullSystem grid = EnbSoundSceneClass.CullingOf(_scene).Moving;
        Assert.Equal((new Vector3(-500f), 100f), (grid.Origin, grid.MaxObjectExtent));
        Vector3 least = new(-1000f, -2000f, -100f), greatest = new(1000f, 2000f, 100f), at;
        _scene->Vt->SetExtents(_scene, &least, &greatest);
        Assert.Equal((least, greatest, least), (_scene->Least, _scene->Greatest, grid.Origin));
        Listen(3, 4, 5);
        _scene->Vt->GetListenerPosition(_scene, &at);
        Assert.Equal(new Vector3(3, 4, 5), at);
        EnbMatrix3D m = EnbMatrix3D.Identity with { M14 = 7f }, back;
        _scene->Vt->SetListenerTransform(_scene, &m);
        _scene->Vt->GetListenerTransform(_scene, &back);
        Assert.Equal(m, back);
        _miles.Take();
        _scene->Vt->InitializeListener(_scene);
        Assert.Empty(_miles.Take());   // it never has a handle
    }

    [Fact]
    public void OneInReachStartsAtOnceAndOneOutOfReachOnlyWhenAsked()
    {
        Listen(10, 0, 0);
        EnbSound3D* near = New(10, 3, 0, 5), edge = New(10, 5, 0, 5), far = New(100, 0, 0, 5);
        Add(near);
        Assert.Equal((1, false, 2), (near->Base.State, near->Base.IsCulled, near->Base.Base.Counted.RefCount - 1));   // the wrapper and the playlist
        Assert.Equal(10f, near->Base.ListenerTransform.M14);
        Assert.True(near->Base.Handle != null);
        Add(edge);                     // as far as its radius is not in reach here
        Assert.Equal((0, true), (edge->Base.State, edge->Base.IsCulled));
        Add(far, true);
        Assert.Equal((1, true), (far->Base.State, far->Base.IsCulled));
        Assert.True(far->Base.Handle == null);
        Assert.Equal([(nint)near], Heard);
        Assert.Equal([(nint)far, (nint)edge, (nint)near], In(&_scene->Moving));
        Add(near);                     // it is there
        Assert.Equal(3, In(&_scene->Moving).Count);
        Frame();                       // for the frame it is in reach
        Assert.Equal((false, 0f), (edge->Base.IsCulled, edge->Base.RuntimePriority));
        Assert.Equal([(nint)edge, (nint)near], Heard);
        _scene->IsBatchMode = true;
        EnbSound3D* later = New(10, 0, 0, 5);
        Add(later);
        Assert.Equal((0, true), (later->Base.State, later->Base.IsCulled));
        foreach (nint s in new[] { (nint)near, (nint)edge, (nint)far, (nint)later }) { Remove((EnbSound3D*)s); Release((EnbSound3D*)s); }
        Assert.Empty(In(&_scene->Moving));
    }

    [Fact]
    public void EachFrameLooksWhatIsInReach()
    {
        EnbSound3D* a = New(4, 0, 0, 10), still = New(0, 40, 0, 10);
        still->Vt->SetStatic(still, true);
        Listen(1000, 0, 0);
        Add(a, true);
        Add(still, true);
        Assert.Equal([(nint)still], In(&_scene->Static));
        Frame();
        Assert.Empty(Heard);
        Listen(0, 0, 0);
        Frame();
        Assert.Equal([(nint)a], Heard);
        Assert.Equal((false, 0.6f, 0f), (a->Base.IsCulled, a->Base.RuntimePriority, a->Base.ListenerTransform.M14));   // 1 - 4 / 10
        Assert.True(a->Base.Handle != null && still->Base.Handle == null);
        // 3, 4, 12 far. The third side takes the place of the middle one when that is less: 12 + 4 * 11 / 32 + 4 / 4 = 14.375
        Listen(1, 36, 12);
        O(still)->Vt->SetDropOffRadius(O(still), 20);
        Move(still, 4, 40, 0);
        Step(still);                   // tells the scene that it moved
        Frame();
        Assert.Equal([(nint)still], Heard);
        Assert.Equal((true, 0f), (a->Base.IsCulled, a->Base.RuntimePriority));
        Assert.True(a->Base.Handle == null && a->Base.State == 1);   // without a voice it goes on
        Assert.Equal(1f - 14.375f / 20f, still->Base.RuntimePriority);
        Assert.Equal((1f, 36f, 12f), (still->Base.ListenerTransform.M14, still->Base.ListenerTransform.M24, still->Base.ListenerTransform.M34));
        Listen(4, 40, 0);
        Frame();
        Assert.Equal(1f, still->Base.RuntimePriority);
        Move(a, 4, 40, 1);
        Frame();
        Assert.Equal([(nint)still], Heard);   // the scene does not know yet
        Step(a);
        Frame();
        Assert.Equal([(nint)a, (nint)still], Heard);
        O(a)->Vt->SetDropOffRadius(O(a), 0.5f);
        Step(a);
        Frame();
        Assert.Equal([(nint)still], Heard);
        Remove(a); Remove(still);
        Assert.Empty(Heard);
        Release(a); Release(still);
    }

    [Fact]
    public void TheNearerListenerIsTheSoundsOwn()
    {
        EnbSound3D* a = New(0, 0, 0, 100), b = New(50, 0, 0, 100), c = New(-90, 0, 0, 30), d = New(100, 0, 0, 50), half = New(25, 0, 0, 100);
        EnbListener3D* second = EnbListener3D.Construct(EnbRetailHeap.AllocateMemory<EnbListener3D>());
        EnbAudibleSound* other = &second->Base.Base;
        var place = new Vector3(60, 0, 0);
        other->Base.Vt->SetPosition(&other->Base, &place);
        Listen(-10, 0, 0);
        foreach (nint s in new[] { (nint)a, (nint)b, (nint)c, (nint)d, (nint)half }) Add((EnbSound3D*)s, true);
        _scene->Vt->SetSecondListener(_scene, other);
        Assert.True(_scene->Vt->GetSecondListener(_scene) == other);
        Assert.Equal(2, other->Base.Counted.RefCount);
        Frame();
        Assert.Equal((-10f, 60f, 60f, -10f), (a->Base.ListenerTransform.M14, b->Base.ListenerTransform.M14, d->Base.ListenerTransform.M14, half->Base.ListenerTransform.M14));
        Assert.Equal((true, false, false), (c->Base.IsCulled, d->Base.IsCulled, a->Base.IsCulled));
        Assert.Equal(4, Heard.Count);
        Assert.Equal(EnbAudibleInfo.TotalCount, EnbAudibleInfo.FreeCount);
        _scene->Vt->SetSecondListener(_scene, other);   // counted before the old one is released
        Assert.Equal(2, other->Base.Counted.RefCount);
        _scene->Vt->SetSecondListener(_scene, null);
        Assert.Equal(1, other->Base.Counted.RefCount);
        Frame();
        Assert.Equal((-10f, true), (b->Base.ListenerTransform.M14, d->Base.IsCulled));
        EnbSoundSceneObj.ReleaseRef(&other->Base);
        foreach (nint s in new[] { (nint)a, (nint)b, (nint)c, (nint)d, (nint)half }) { Remove((EnbSound3D*)s); Release((EnbSound3D*)s); }
    }

    [Fact]
    public void OneThatLeavesStopsAndItsReferenceGoesTwoSecondsLater()
    {
        EnbSound3D* s = New(1, 0, 0, 10);
        Add(s);
        uint id = O(s)->Id;
        EnbSoundCullObj wrapper = O(s)->Vt->GetCullingWrapper(O(s))!;
        Assert.True(wrapper.Sound == s);
        _engine->Playlists[0].ActiveCount = 0;   // as the engine's frame does with one that stopped
        O(s)->Counted.RefCount--;
        Release(s);
        Assert.Equal(1, O(s)->Counted.RefCount);
        Remove(s);                     // the last reference is the wrapper's, so it still lives here
        Assert.Equal((0, 1), (s->Base.State, O(s)->Counted.RefCount));
        Assert.True(O(s)->Scene == null && O(s)->Vt->GetCullingWrapper(O(s)) == null && wrapper.Sound == null && wrapper.CullLink == null);
        Assert.Equal(0, EnbSoundSceneClass.CullingOf(_scene).Moving.ObjectCount);
        Assert.Empty(Heard);
        Due(1999);
        Assert.True(EnbSoundSceneObj.InTable(id, out _) == O(s));
        _miles.Take();
        Due(1);
        Assert.True(EnbSoundSceneObj.InTable(id, out _) == null);
        // Its destructor calls Miles: on the thread of the delayed release that lock comes before the others.
        string[] calls = [.. _miles.Take().Where(c => c.Contains("lock"))];
        Assert.Equal("AIL_lock()", calls[0]);
        Assert.Equal("AIL_lock_mutex()", calls[1]);
        Assert.Equal("AIL_unlock_mutex()", calls[^2]);
        Assert.Equal("AIL_unlock()", calls[^1]);
    }

    [Theory]
    [InlineData(0, 1)]     // the last two of the list (it has the newest first)
    [InlineData(1, 2)]     // two in the middle
    [InlineData(2, 3)]     // the first two
    [InlineData(0, 3)]     // the ends
    public void TwoThatGoOutOfReachInOneFrameAreBothCulled(int one, int other)
    {
        var sounds = new nint[4];
        for (int i = 0; i < 4; i++) Add((EnbSound3D*)(sounds[i] = (nint)New(i, 0, 0, 50)));
        Assert.Equal([.. sounds.Reverse()], Heard);
        foreach (int i in new[] { one, other })
        {
            Move((EnbSound3D*)sounds[i], 300, 0, 0);
            Step((EnbSound3D*)sounds[i]);
        }
        Frame();
        for (int i = 0; i < 4; i++)
        {
            var s = (EnbSound3D*)sounds[i];
            bool gone = i == one || i == other;
            Assert.Equal((gone, gone, 1), (s->Base.IsCulled, s->Base.Handle == null, s->Base.State));
            Assert.Equal(!gone, Heard.Contains(sounds[i]));
        }
        foreach (nint s in sounds) { Remove((EnbSound3D*)s); Release((EnbSound3D*)s); }
    }

    [Fact]
    public void OneThatLeavesWithoutAStopPlaysOn()
    {
        EnbSound3D* s = New(1, 0, 0, 10);
        Add(s);
        _scene->Vt->RemoveSound(_scene, &s->Base, false);
        Assert.Equal((1, 0), (s->Base.State, _engine->CompletedSounds.ActiveCount));
        Assert.True(s->Base.Handle != null && O(s)->Vt->GetCullingWrapper(O(s)) == null);
        Assert.Empty(Heard);
        Assert.Empty(In(&_scene->Moving));
        O(s)->Scene = null;
        s->Vt->SetStatic(s, true);
        Add(s);
        _scene->Vt->RemoveStaticSound(_scene, &s->Base, false);
        Assert.Equal((1, 0), (s->Base.State, _engine->CompletedSounds.ActiveCount));
        Assert.Empty(In(&_scene->Static));
        O(s)->Scene = null;
        s->Base.Vt->Stop(&s->Base, true);
        Release(s);
    }

    [Fact]
    public void OneInReachThatIsNotInTheSceneIsHeardButNotKept()
    {
        EnbSound3D* s = New(200, 0, 0, 10);
        _scene->Vt->AddSound(_scene, &s->Base, false);   // the scene is told, the sound does not know it (vt+0x6C would write its +0x18)
        Assert.False(O(s)->Vt->IsInScene(O(s)));
        Listen(200, 0, 0);
        Frame();
        Assert.False(s->Base.IsCulled);
        Assert.Empty(Heard);
        O(s)->Scene = _scene;
        Frame();
        Assert.Equal([(nint)s], Heard);
        Remove(s);
        Release(s);
    }

    [Fact]
    public void AFlushTakesTheStaticOnesFirstAndTheOldestOfEach()
    {
        EnbSound3D* a = New(1, 0, 0, 10), b = New(2, 0, 0, 10), c = New(3, 0, 0, 10), d = New(4, 0, 0, 10);
        c->Vt->SetStatic(c, true);
        d->Vt->SetStatic(d, true);
        foreach (nint s in new[] { (nint)a, (nint)b, (nint)c, (nint)d }) Add((EnbSound3D*)s);
        _scene->Vt->Flush(_scene);
        List<nint> stopped = [];
        for (int i = 0; i < _engine->CompletedSounds.ActiveCount; i++) stopped.Add(_engine->CompletedSounds.Vector[i]);
        Assert.Equal([(nint)c, (nint)d, (nint)a, (nint)b], stopped);
        Assert.Empty(In(&_scene->Moving));
        Assert.Empty(In(&_scene->Static));
        Assert.Equal((0, 0), (EnbSoundSceneClass.CullingOf(_scene).Moving.ObjectCount, EnbSoundSceneClass.CullingOf(_scene).Static.ObjectCount));
        Assert.Equal(3, O(a)->Counted.RefCount);   // its own, the playlist's, the one that goes in two seconds
        Assert.True(O(a)->Scene == _scene);
        foreach (nint s in new[] { (nint)a, (nint)b, (nint)c, (nint)d }) { ((EnbSound3D*)s)->Base.Base.Scene = null; Release((EnbSound3D*)s); }
    }

    [Fact]
    public void ALifeInTheSceneMakesOnlyItsWrapper()
    {
        EnbSoundBufferClass* buffer = NewBuffer();
        _miles.Recording = false;
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);   // from here on a release is done at once
        void Round()
        {
            EnbSound3D* s = EnbSound3D.Construct(EnbRetailHeap.AllocateMemory<EnbSound3D>());
            s->Base.Vt->SetBuffer(&s->Base, buffer);
            s->Base.Vt->SetLoopCount(&s->Base, 0);
            O(s)->Vt->SetDropOffRadius(O(s), 20f);
            Add(s, true);
            for (int i = 0; i < 40; i++)
            {
                _now += 16;
                Move(s, i, 0, 0);
                Frame();
                Step(s);
            }
            Remove(s);
            _engine->CompletedSounds.ActiveCount = 0;
            _engine->Playlists[0].Delete(0);
            Release(s);                // the playlist's
            Release(s);
            EnbSoundSceneObj.ReleaseObjects();
        }
        Round();
        long at = GC.GetAllocatedBytesForCurrentThread();
        EnbSound3D* one = New(0, 0, 0, 1);
        at = GC.GetAllocatedBytesForCurrentThread();
        var wrapper = new EnbSoundCullObj(&one->Base);
        long size = GC.GetAllocatedBytesForCurrentThread() - at;
        Release(one);
        Release(one);
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int live = EnbManagedHandles.Live;
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        at = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - at;
        Assert.Equal(500 * size, bytes);
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        Assert.Equal(live, EnbManagedHandles.Live);
        EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
        GC.KeepAlive(wrapper);
    }
}
