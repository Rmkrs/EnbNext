using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The handle classes over the Miles boundary and the delayed release.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundHandleTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;

    public EnbSoundHandleTests()
    {
        EnbSoundDelayedRelease.StartOver();
        s_freed = 0;
        EnbMiles.Device = _miles;
        EnbWWAudio.Engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        EnbWWAudio.Engine->Driver = 77;
    }

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        EnbSoundClock.Restart(null);
        EnbMiles.Device = _before;
        EnbWWAudioClass* engine = EnbWWAudio.Engine;
        EnbWWAudioClass.DestructFields(engine);
        EnbRetailHeap.FreeMemory(engine);
    }

    // ---- A buffer with the getters only. ----

    private static int s_freed;
    private static readonly byte* s_name = (byte*)System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi("a.wav");
    private static readonly EnbSoundBufferClassVt* s_bufferTable = BufferTable();

    private static EnbSoundBufferClassVt* BufferTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundBufferClassVt>(typeof(EnbSoundHandleTests));
        t->Counted.DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        t->Counted.ScalarDeletingDestructor = &DeleteBuffer;
        t->GetRawBuffer = &Raw;
        t->GetRawLength = &Length;
        t->GetFileName = &Name;
        t->GetRate = &Rate;
        t->GetBits = &Bits;
        return t;
    }

    private static void* DeleteBuffer(EnbHeapRefCountClass* self, byte flags)
    {
        Interlocked.Increment(ref s_freed);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static void* Raw(EnbSoundBufferClass* self) => self->Buffer;
    private static uint Length(EnbSoundBufferClass* self) => self->Length;
    private static byte* Name(EnbSoundBufferClass* self) => self->FileName;
    private static uint Rate(EnbSoundBufferClass* self) => self->Rate;
    private static uint Bits(EnbSoundBufferClass* self) => self->Bits;

    private static EnbSoundBufferClass* NewBuffer(uint rate = 22050, uint bits = 16)
    {
        var b = EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>();
        *b = new EnbSoundBufferClass { Buffer = (void*)0x1234, Length = 999, FileName = s_name, Rate = rate, Bits = bits };
        b->Counted.Vt = (EnbHeapRefCountClassVt*)s_bufferTable;
        b->Counted.RefCount = 1;
        return b;
    }

    private static EnbSoundHandleClass* New3D() => (EnbSoundHandleClass*)EnbSound3DHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSound3DHandleClass>());
    private static EnbSoundHandleClass* New2D() => (EnbSoundHandleClass*)EnbSound2DHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSound2DHandleClass>());
    private static EnbSoundHandleClass* NewStream() => (EnbSoundHandleClass*)EnbSoundStreamHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundStreamHandleClass>());

    private static void Exercise(EnbSoundHandleClass* h)
    {
        int total = -5, current = -6;
        h->Vt->StartSample(h);
        h->Vt->StopSample(h);
        h->Vt->ResumeSample(h);
        h->Vt->SetSamplePan(h, 10);
        h->Vt->GetSamplePan(h);
        h->Vt->SetSampleVolume(h, 11);
        h->Vt->GetSampleVolume(h);
        h->Vt->SetSampleLoopCount(h, 12);
        h->Vt->GetSampleLoopCount(h);
        h->Vt->SetSampleMsPosition(h, 13);
        h->Vt->GetSampleMsPosition(h, &total, &current);
        h->Vt->SetSampleUserData(h, 1, 14);
        h->Vt->GetSampleUserData(h, 1);
        h->Vt->GetSamplePlaybackRate(h);
        h->Vt->SetSamplePlaybackRate(h, 15);
        h->Vt->EndSample(h);
    }

    [Fact]
    public void WithoutAMilesHandleNothingReachesMilesAndTheAnswersAreZero()
    {
        foreach (nint p in new[] { (nint)New3D(), (nint)New2D(), (nint)NewStream() })
        {
            var h = (EnbSoundHandleClass*)p;
            Exercise(h);
            Assert.Empty(_miles.Take());
            Assert.Equal((0, 0, (nint)0, 0), (h->Vt->GetSampleVolume(h), h->Vt->GetSampleLoopCount(h), h->Vt->GetSampleUserData(h, 0), h->Vt->GetSamplePlaybackRate(h)));
            int total = -5, current = -6;
            h->Vt->GetSampleMsPosition(h, &total, &current);
            Assert.Equal((-5, -6), (total, current));
            h->Vt->ScalarDeletingDestructor(h, 1);
        }
    }

    [Fact]
    public void EachClassAnswersForItselfOnly()
    {
        var d3 = New3D(); var d2 = New2D(); var st = NewStream();
        Assert.True(d3->Vt->As3DHandle(d3) == d3 && d3->Vt->As2DHandle(d3) == null && d3->Vt->AsStreamHandle(d3) == null);
        Assert.True(d2->Vt->As3DHandle(d2) == null && d2->Vt->As2DHandle(d2) == d2 && d2->Vt->AsStreamHandle(d2) == null);
        Assert.True(st->Vt->As3DHandle(st) == null && st->Vt->As2DHandle(st) == null && st->Vt->AsStreamHandle(st) == st);
        foreach (nint p in new[] { (nint)d3, (nint)d2, (nint)st }) { var h = (EnbSoundHandleClass*)p; h->Vt->SetMilesHandle(h, 5); Assert.True(h->Vt->Slot10(h) == null); }
        Assert.Equal((5, 0, 0), (d3->Vt->Get3DSample(d3), d3->Vt->GetSample(d3), d3->Vt->GetStream(d3)));
        Assert.Equal((0, 5, 0), (d2->Vt->Get3DSample(d2), d2->Vt->GetSample(d2), d2->Vt->GetStream(d2)));
        Assert.Equal((0, 5, -1), (st->Vt->Get3DSample(st), st->Vt->GetSample(st), st->Vt->GetStream(st)));
    }

    [Fact]
    public void The2DHandleCallsTheSampleFunctions()
    {
        var h = New2D();
        h->Vt->SetMilesHandle(h, 5);
        Exercise(h);
        Assert.Equal(["AIL_start_sample(5)", "AIL_stop_sample(5)", "AIL_resume_sample(5)", "AIL_set_sample_pan(5, 10)", "AIL_sample_pan(5)",
            "AIL_set_sample_volume(5, 11)", "AIL_sample_volume(5)", "AIL_set_sample_loop_count(5, 12)", "AIL_sample_loop_count(5)",
            "AIL_set_sample_ms_position(5, 13)", "AIL_sample_ms_position(5)", "AIL_set_sample_user_data(5, 1, 14)", "AIL_sample_user_data(5, 1)",
            "AIL_sample_playback_rate(5)", "AIL_set_sample_playback_rate(5, 15)", "AIL_end_sample(5)"], _miles.Take());
        _miles.Answers["AIL_sample_ms_position.total"] = 40;
        _miles.Answers["AIL_sample_ms_position.current"] = 30;
        int total, current;
        h->Vt->GetSampleMsPosition(h, &total, &current);
        Assert.Equal((40, 30), (total, current));
    }

    [Fact]
    public void The2DHandleGivesMilesTheFileByNameBytesAndSize()
    {
        var h = New2D();
        var b = NewBuffer();
        h->Vt->Initialize(h, b);
        Assert.Empty(_miles.Take());
        h->Vt->SetMilesHandle(h, 5);
        h->Vt->Initialize(h, b);
        Assert.Equal(["AIL_init_sample(5)", $"AIL_set_named_sample_file(5, a.wav, {0x1234}, 999, 0)"], _miles.Take());
        Assert.Equal(2, b->Counted.RefCount);
        h->Vt->Initialize(h, null);
        Assert.Equal(["AIL_init_sample(5)"], _miles.Take());
        Assert.Equal(1, b->Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        Assert.Equal(1, s_freed);
    }

    [Fact]
    public void The3DHandleCallsThe3DFunctionsAndHasNoPan()
    {
        var h = New3D();
        var b = NewBuffer();
        h->Vt->SetMilesHandle(h, 6);
        h->Vt->Initialize(h, b);
        Assert.Equal([$"AIL_set_3D_sample_file(6, {0x1234})", "AIL_3D_sample_offset(6)", "AIL_3D_sample_length(6)"], _miles.Take());
        Exercise(h);
        // 16 bits * 22050 / 8 = 44100 bytes a second; 13 ms = 573 bytes, made even.
        Assert.Equal(["AIL_start_3D_sample(6)", "AIL_stop_3D_sample(6)", "AIL_resume_3D_sample(6)", "AIL_set_3D_sample_volume(6, 11)", "AIL_3D_sample_volume(6)",
            "AIL_set_3D_sample_loop_count(6, 12)", "AIL_3D_sample_loop_count(6)", "AIL_set_3D_sample_offset(6, 574)", "AIL_3D_sample_offset(6)", "AIL_3D_sample_length(6)",
            "AIL_set_3D_user_data(6, 1, 14)", "AIL_3D_user_data(6, 1)", "AIL_3D_sample_playback_rate(6)", "AIL_set_3D_sample_playback_rate(6, 15)", "AIL_end_3D_sample(6)"], _miles.Take());
        Assert.Equal(0x40, h->Vt->GetSamplePan(h));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void The3DPlaceIsCountedFromBytesWith32Bits()
    {
        var h = New3D();
        h->Vt->SetMilesHandle(h, 6);
        h->Vt->Initialize(h, NewBuffer());
        _miles.Answers["AIL_3D_sample_offset"] = 44100 + 44;          // 1000.99 ms
        _miles.Answers["AIL_3D_sample_length"] = 5_000_000;           // * 1000 = 5e9, wraps to 705032704
        int total, current;
        h->Vt->GetSampleMsPosition(h, &total, &current);
        Assert.Equal((705032704 / 44100, 1000), (total, current));
        _miles.Take();
        h->Vt->GetSampleMsPosition(h, null, &current);
        h->Vt->GetSampleMsPosition(h, &total, null);
        Assert.Equal(["AIL_3D_sample_offset(6)", "AIL_3D_sample_length(6)"], _miles.Take());
        // 100000 ms * 44100 = 4.41e9 wraps to 115032704, / 1000 = 115032 (even)
        h->Vt->SetSampleMsPosition(h, 100000);
        Assert.Equal(["AIL_set_3D_sample_offset(6, 115032)"], _miles.Take());
    }

    [Fact]
    public void TheStreamHandleOpensOnTheEnginesDriverAndClosesOnce()
    {
        var h = NewStream();
        var b = NewBuffer();
        _miles.Answers["AIL_open_stream_by_sample"] = 9;
        h->Vt->SetMilesHandle(h, 5);
        h->Vt->Initialize(h, b);
        Assert.Equal(["AIL_open_stream_by_sample(77, 5, a.wav, 0)"], _miles.Take());
        Assert.Equal((nint)9, h->Vt->GetStream(h));
        _miles.Answers["AIL_stream_loop_count"] = 3;
        Assert.Equal(0, h->Vt->GetSampleLoopCount(h));   // retail drops Miles' answer
        _miles.Take();
        Exercise(h);
        Assert.Equal(["AIL_start_stream(9)", "AIL_pause_stream(9, 1)", "AIL_pause_stream(9, 0)", "AIL_set_stream_pan(9, 10)", "AIL_stream_pan(9)",
            "AIL_set_stream_volume(9, 11)", "AIL_stream_volume(9)", "AIL_set_stream_loop_block(9, 0, -1)", "AIL_set_stream_loop_count(9, 12)", "AIL_stream_loop_count(9)",
            "AIL_set_stream_ms_position(9, 13)", "AIL_stream_ms_position(9)", "AIL_set_sample_user_data(5, 1, 14)", "AIL_sample_user_data(5, 1)",
            "AIL_stream_playback_rate(9)", "AIL_set_stream_playback_rate(9, 15)", "AIL_pause_stream(9, 1)", "AIL_close_stream(9)"], _miles.Take());
        Assert.Equal((nint)(-1), h->Vt->GetStream(h));
        h->Vt->EndSample(h);
        Assert.Empty(_miles.Take());
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AStreamMilesCannotOpenIsHandleZeroAndStillUsed()
    {
        var h = NewStream();
        h->Vt->Initialize(h, NewBuffer());
        Assert.Equal((nint)0, h->Vt->GetStream(h));
        _miles.Take();
        h->Vt->StartSample(h);
        Assert.Equal(["AIL_start_stream(0)"], _miles.Take());
    }

    [Fact]
    public void ADeletedHandleKeepsItsBufferUntilTheDelayIsOver()
    {
        var h = New2D();
        var b = NewBuffer();
        h->Vt->Initialize(h, b);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        h->Vt->ScalarDeletingDestructor(h, 1);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(["AIL_lock()", "AIL_lock_mutex()", "AIL_unlock_mutex()", "AIL_unlock()"], _miles.Take());
        Assert.Equal((0, 1), (s_freed, b->Counted.RefCount));
        EnbSoundDelayedRelease.Stop(10000);
        Assert.Equal(1, s_freed);
    }

    [Fact]
    public void OnlyWhatIsDueIsReleasedWhereverItStandsInTheList()
    {
        EnbSoundBufferClass* a = NewBuffer(), b = NewBuffer(), c = NewBuffer(), d = NewBuffer();
        EnbSoundDelayedRelease.Release(&a->Counted, 0);
        EnbSoundDelayedRelease.Release(&b->Counted, 60000);
        EnbSoundDelayedRelease.Release(&c->Counted, 0);
        EnbSoundDelayedRelease.Release(&d->Counted, 60000);
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(2, s_freed);
        Assert.Equal((1, 1), (b->Counted.RefCount, d->Counted.RefCount));
        EnbSoundDelayedRelease.Stop(10000);
        Assert.Equal(4, s_freed);
    }

    [Fact]
    public void AfterTheStopAReleaseIsDoneAtOnce()
    {
        EnbSoundDelayedRelease.Release(null, 60000);
        EnbSoundDelayedRelease.Stop(10000);
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 60000);
        Assert.Equal(1, s_freed);
        EnbSoundDelayedRelease.Release(null, 60000);
    }

    [Fact]
    public void TheThreadReleasesByItself()
    {
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 0);
        // The first wait is 2000 + rand() % 1000 with rand()'s first answer 41.
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref s_freed) == 1, 20000));
    }

    [Fact]
    public void ADeletedHandlesBufferIsDueTwoSecondsLater()
    {
        var h = New2D();
        var b = NewBuffer();
        h->Vt->Initialize(h, b);
        uint time = 500;
        EnbSoundClock.Restart(() => Volatile.Read(ref time));
        h->Vt->ScalarDeletingDestructor(h, 1);
        // Only the reference of the test is left to the buffer's own maker, so the release of the handle's does not free it.
        Volatile.Write(ref time, 2499);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(2, b->Counted.RefCount);
        Volatile.Write(ref time, 2500);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(1, b->Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void TheSoundClockCountsFromItsFirstReading()
    {
        uint time = 0xFFFFFFF0;
        EnbSoundClock.Restart(() => time);
        Assert.Equal(0u, EnbSoundClock.Now());
        time += 0x30;   // over the end of the 32 bits
        Assert.Equal(0x30u, EnbSoundClock.Now());
        Assert.Equal(0x30u, EnbSoundClock.Now());
    }

    [Fact]
    public void AReleaseInTheMiddleLeavesTheListLinkedBothWays()
    {
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 60000);
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 0);
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 60000);
        EnbSoundDelayedRelease.ReleaseDue();
        Assert.Equal(1, s_freed);
        Assert.True(EnbSoundDelayedRelease.LinksHold());
    }

    [Fact]
    public void ARoundInsideMilesOwnTimerReleasesNothing()
    {
        _miles.Answers["AIL_background"] = 1;
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 0);
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _miles.BackgroundCalls) == 1, 20000));
        EnbSoundDelayedRelease.Stop(10000);
        Assert.DoesNotContain("AIL_lock_mutex()", _miles.Take());
        Assert.Equal(1, s_freed);   // the stop released it
    }

    [Fact]
    public void AStopThatIsNotWaitedOutLeavesTheThreadReleasing()
    {
        using var inside = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        _miles.OnBackground = () => { inside.Set(); goOn.Wait(120000); };
        Thread left;
        try
        {
            EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 0);
            Assert.True(inside.Wait(60000), "Nothing was released.");
            left = (Thread)Private("s_thread").GetValue(null)!;
            EnbSoundDelayedRelease.Stop(1);
        }
        finally { goOn.Set(); }   // else the thread that releases stands there, and all that wait for it
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _miles.BackgroundCalls) >= 2, 20000));   // it woke again
        Assert.Equal(1, Volatile.Read(ref s_freed));
        EnbSoundDelayedRelease.Release(&NewBuffer()->Counted, 60000);
        Assert.Equal(1, Volatile.Read(ref s_freed));   // not stopped: a release still waits its time
        EnbSoundDelayedRelease.Stop(10000);            // the second thread, which that release started
        // The left thread reads the event again for each wait: one that is set ends it.
        Private("s_stop").SetValue(null, new AutoResetEvent(true));
        try { Assert.True(left.Join(60000), "The thread that was left does not end."); }
        finally { Private("s_stop").SetValue(null, null); }
    }

    private static System.Reflection.FieldInfo Private(string name) =>
        typeof(EnbSoundDelayedRelease).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

    [Fact]
    public void ADeletedHandleGivesItsMemoryBack()
    {
        for (int kind = 0; kind < 3; kind++)
        {
            // A freed block is the next one given for its size; another test may take it in between, so more than one try.
            bool again = false;
            for (int i = 0; i < 50 && !again; i++)
            {
                var h = kind == 0 ? New3D() : kind == 1 ? New2D() : NewStream();
                nint at = (nint)h;
                h->Vt->ScalarDeletingDestructor(h, 1);
                var next = kind == 0 ? New3D() : kind == 1 ? New2D() : NewStream();
                again = (nint)next == at;
                next->Vt->ScalarDeletingDestructor(next, 1);
            }
            Assert.True(again);
        }
    }

    [Fact]
    public void AHandlesLifeAllocatesNothingOnTheGcHeap()
    {
        _miles.Recording = false;
        var b = NewBuffer();
        Life(b);
        EnbAllocations.None(200, () => Life(b));
        Assert.Equal(1 + 3 * 201, b->Counted.RefCount);
    }

    private static void Life(EnbSoundBufferClass* b)
    {
        for (int kind = 0; kind < 3; kind++)
        {
            var h = kind == 0 ? New3D() : kind == 1 ? New2D() : NewStream();
            h->Vt->SetMilesHandle(h, 5);
            h->Vt->Initialize(h, b);
            Exercise(h);
            h->Vt->ScalarDeletingDestructor(h, 1);
        }
    }
}
