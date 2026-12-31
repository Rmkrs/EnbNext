using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The first part of the engine object: 009F4A70, 009F4B30, 009F0D90, 009F0E90, 009F1360. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbWWAudioListsTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new();
    private readonly IEnbMilesDevice _before = EnbMiles.Device;
    private readonly EnbWWAudioClass* _engine;
    private readonly List<nint> _sounds = [];

    public EnbWWAudioListsTests()
    {
        EnbMiles.Device = _miles;
        _engine = EnbRetailHeap.AllocateMemory<EnbWWAudioClass>();
        new Span<byte>(_engine, sizeof(EnbWWAudioClass)).Fill(0xCD);
        EnbWWAudioClass.ConstructFields(_engine);
        s_log.Clear();
        s_gone = 0;
    }

    public void Dispose()
    {
        foreach (nint s in _sounds) EnbRetailHeap.FreeMemory((void*)s);
        EnbWWAudioClass.DestructFields(_engine);
        EnbRetailHeap.FreeMemory(_engine);
        EnbMiles.Device = _before;
    }

    // ---- A sound with the slots the engine calls. Its count reaching 0 is only written down. ----

    private static readonly List<string> s_log = [];
    private static int s_gone;
    private static readonly EnbAudibleSoundVt* s_table = MakeTable();
    private static readonly EnbHeapRefCountClassVt* s_counted = MakeCounted();

    private static EnbAudibleSoundVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAudibleSoundVt>(typeof(EnbWWAudioListsTests));
        t->GetSoundType = &TypeOf;
        t->GetPriority = &PriorityOf;
        t->GetRuntimePriority = &RuntimeOf;
        t->GetLoopCount = &LoopsOf;
        t->Stop = &Stop;
        t->FreeMilesHandle = &FreeHandle;
        return t;
    }

    private static EnbHeapRefCountClassVt* MakeCounted()
    {
        var t = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbWWAudioListsTests));
        t->DeleteThis = &Gone;
        return t;
    }

    private static void Gone(EnbHeapRefCountClass* self) => s_gone++;
    private static int TypeOf(EnbAudibleSound* s) => s->SoundType;
    private static float PriorityOf(EnbAudibleSound* s) => s->Priority;
    private static float RuntimeOf(EnbAudibleSound* s) => s->RuntimePriority;
    private static int LoopsOf(EnbAudibleSound* s) => s->LoopCount;
    private static bool Stop(EnbAudibleSound* s, bool remove)
    {
        s_log.Add($"stop {s->State} {remove} channel {EnbWWAudio.Engine->LogicalChannels.Vector[4]} count {s->Base.Counted.RefCount}");
        return true;
    }
    private static void FreeHandle(EnbAudibleSound* s) => s_log.Add($"free {s->State}");

    // The name of a sound is its State here.
    private EnbAudibleSound* New(int name, float priority = 0.5f, float runtime = 0f, int type = 1, int group = -1, int limit = 4)
    {
        var s = EnbRetailHeap.AllocateMemory<EnbAudibleSound>();
        *s = new EnbAudibleSound { State = name, Priority = priority, RuntimePriority = runtime, SoundType = type, Group = group, GroupLimit = limit, LoopCount = 1 };
        s->Base.Listed.Vt = s_table;
        s->Base.Counted.Vt = s_counted;
        s->Base.Counted.RefCount = 1;
        _sounds.Add((nint)s);
        return s;
    }

    private static int CountOf(EnbAudibleSound* s) => s->Base.Counted.RefCount;

    [Fact]
    public void TheTableHasRetailsSlots()
    {
        Assert.Equal(95 * 8, sizeof(EnbAudibleSoundVt));
        EnbAudibleSoundVt table;
        EnbAudibleSoundVt* t = &table;
        int At(void* slot) => (int)((byte*)slot - (byte*)t);
        Assert.Equal(0x88 / 4 * 8, At(&t->GetClassNumber));
        Assert.Equal(0xA0 / 4 * 8, At(&t->Stop));
        Assert.Equal(0xD8 / 4 * 8, At(&t->UpdateVolume));
        Assert.Equal(0xDC / 4 * 8, At(&t->GetLoopCount));
        Assert.Equal(0xE8 / 4 * 8, At(&t->GetPriority));
        Assert.Equal(0xF4 / 4 * 8, At(&t->GetRuntimePriority));
        Assert.Equal(0x108 / 4 * 8, At(&t->SetPitchFactor));
        Assert.Equal(0x134 / 4 * 8, At(&t->FollowSound));
        Assert.Equal(0x158 / 4 * 8, At(&t->FreeMilesHandle));
        Assert.Equal(0x178 / 4 * 8, At(&t->OnPassEnd));
    }

    [Fact]
    public void ANewEngineHasAHundredFreeChannelsAndPlaysAllTypes()
    {
        Assert.True(EnbWWAudio.Engine == _engine);
        Assert.Equal(100, _engine->LogicalChannels.ActiveCount);
        for (int i = 0; i < 100; i++) Assert.Equal(0, _engine->LogicalChannels.Vector[i]);
        Assert.Equal((1f, 1f), (_engine->MusicVolume, _engine->EffectVolume));
        Assert.True(_engine->IsMusicOn && _engine->IsDialogOn && _engine->IsCinematicOn && _engine->AreEffectsOn && _engine->IsSoundOn && !_engine->IsRenderGateSet);
        Assert.Equal(0f, _engine->EffectsLevel);
        Assert.Equal((0, 0, 0), (_engine->CurrentPlaylist, _engine->StopCallbacks.Count, (int)_engine->Driver));
        for (int i = 0; i < 3; i++) Assert.Equal(0, _engine->Playlists[i].ActiveCount);
    }

    [Fact]
    public void ItsListsGoWithIt()
    {
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        EnbWWAudioClass* engine = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        try
        {
            engine->SampleHandles.Add(11);
            engine->SampleHandles3D.Add(31);
            engine->CompletedSounds.Add(1);
            for (int i = 0; i < 3; i++) engine->Playlists[i].Add(1);
            EnbWWAudioClass.DestructFields(engine);
            EnbRetailHeap.FreeMemory(engine);
            Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        }
        finally { EnbWWAudio.Engine = _engine; }
    }

    [Fact]
    public void AChannelGoesToTheSoundWithAtLeastThePriority()
    {
        EnbAudibleSound* a = New(1), b = New(2, 0.4f), c = New(3);
        Assert.False(EnbWWAudioClass.TakeLogicalChannel(_engine, a, 0));
        Assert.False(EnbWWAudioClass.TakeLogicalChannel(_engine, a, 101));
        Assert.False(EnbWWAudioClass.TakeLogicalChannel(_engine, null, 5));
        Assert.Equal(1, CountOf(a));

        Assert.True(EnbWWAudioClass.TakeLogicalChannel(_engine, a, 5));
        Assert.Equal((2, (nint)a), (CountOf(a), _engine->LogicalChannels.Vector[4]));
        Assert.False(EnbWWAudioClass.TakeLogicalChannel(_engine, b, 5));   // a's is higher
        Assert.Equal((2, 1), (CountOf(a), CountOf(b)));
        Assert.Empty(s_log);

        Assert.True(EnbWWAudioClass.TakeLogicalChannel(_engine, c, 5));    // the same priority is enough
        Assert.Equal(["stop 1 True channel 0 count 2"], s_log);             // out of the channel first, stopped, then released
        Assert.Equal((1, 2, (nint)c), (CountOf(a), CountOf(c), _engine->LogicalChannels.Vector[4]));

        EnbWWAudioClass.LeaveLogicalChannel(_engine, a, 5);                 // not its channel any more
        EnbWWAudioClass.LeaveLogicalChannel(_engine, c, 6);
        EnbWWAudioClass.LeaveLogicalChannel(_engine, c, 0);
        EnbWWAudioClass.LeaveLogicalChannel(_engine, c, 101);
        EnbWWAudioClass.LeaveLogicalChannel(_engine, null, 5);
        Assert.Equal(2, CountOf(c));
        EnbWWAudioClass.LeaveLogicalChannel(_engine, c, 5);
        Assert.Equal((1, (nint)0), (CountOf(c), _engine->LogicalChannels.Vector[4]));

        // The last channel; its own sound again: stopped and taken anew. One without a number for its priority gives way.
        Assert.True(EnbWWAudioClass.TakeLogicalChannel(_engine, a, 100));
        Assert.True(EnbWWAudioClass.TakeLogicalChannel(_engine, a, 100));
        Assert.Equal(2, CountOf(a));
        a->Priority = float.NaN;
        Assert.True(EnbWWAudioClass.TakeLogicalChannel(_engine, b, 100));
        Assert.Equal((1, 2, 0), (CountOf(a), CountOf(b), s_gone));
    }

    [Fact]
    public void ASoundIsInThePlaylistOnceAndCountedOnce()
    {
        EnbAudibleSound* a = New(1), b = New(2);
        EnbWWAudioClass.AddToPlaylist(_engine, null);
        EnbWWAudioClass.AddToPlaylist(_engine, a);
        EnbWWAudioClass.AddToPlaylist(_engine, a);
        EnbWWAudioClass.AddToPlaylist(_engine, b);
        Assert.Equal((2, 2, 2), (_engine->Playlists[0].ActiveCount, CountOf(a), CountOf(b)));
        _engine->CurrentPlaylist = 2;
        EnbWWAudioClass.AddToPlaylist(_engine, a);
        Assert.Equal((1, 0, 3), (_engine->Playlists[2].ActiveCount, _engine->Playlists[1].ActiveCount, CountOf(a)));
    }

    private static void Told(EnbAudibleSound* s, nint user) => s_log.Add($"told {s->State} {user}");
    private static void ToldAndRemoved(EnbAudibleSound* s, nint user)
    {
        s_log.Add($"last {s->State} {user}");
        EnbWWAudio.Engine->StopCallbacks.Count = 0;
    }

    [Fact]
    public void AStoppedSoundWaitsForTheFrameUpdateAndTheCallbacksAreTold()
    {
        EnbAudibleSound* a = New(1), b = New(2), other = New(3), endless = New(4);
        endless->LoopCount = 0;
        _engine->StopCallbacks.Add(new EnbSoundStopCallback { Function = &Told, User = 7 });
        _engine->StopCallbacks.Add(default);
        _engine->StopCallbacks.Add(new EnbSoundStopCallback { Function = &ToldAndRemoved, User = 8 });
        _engine->StopCallbacks.Add(new EnbSoundStopCallback { Function = &Told, User = 9 });
        EnbWWAudioClass.AddToPlaylist(_engine, a);
        _engine->CurrentPlaylist = 1;
        EnbWWAudioClass.AddToPlaylist(_engine, b);
        EnbWWAudioClass.AddToPlaylist(_engine, endless);
        _engine->CurrentPlaylist = 0;

        Assert.False(EnbWWAudioClass.RemoveFromPlaylist(_engine, null));
        Assert.True(EnbWWAudioClass.RemoveFromPlaylist(_engine, b));   // in a list that is not the current one
        Assert.Equal(["told 2 7", "last 2 8"], s_log);                   // the number of callbacks is read again each time
        Assert.Equal((1, (nint)b, 2, 2), (_engine->CompletedSounds.ActiveCount, _engine->CompletedSounds.Vector[0], CountOf(b), _engine->Playlists[1].ActiveCount));

        s_log.Clear();
        _engine->StopCallbacks.Count = 1;
        Assert.False(EnbWWAudioClass.RemoveFromPlaylist(_engine, other));   // in none, and told all the same
        Assert.Equal(["told 3 7"], s_log);
        Assert.True(EnbWWAudioClass.RemoveFromPlaylist(_engine, endless));  // one without an end is not told
        Assert.Single(s_log);
        Assert.True(EnbWWAudioClass.RemoveFromPlaylist(_engine, a));
        Assert.Equal(3, _engine->CompletedSounds.ActiveCount);

        // Played again before the frame update: no longer a stopped one, and not counted again. Only in the current list.
        _engine->CurrentPlaylist = 1;
        EnbWWAudioClass.AddToPlaylist(_engine, endless);
        Assert.Equal((2, (nint)b, (nint)a, 2), (_engine->CompletedSounds.ActiveCount, _engine->CompletedSounds.Vector[0], _engine->CompletedSounds.Vector[1], CountOf(endless)));
        EnbWWAudioClass.AddToPlaylist(_engine, endless);
        Assert.Equal((2, 2), (_engine->CompletedSounds.ActiveCount, _engine->Playlists[1].ActiveCount));
    }

    // ---- Who gets a voice ----

    private void Voices(params nint[] sounds)
    {
        _engine->SampleHandles.ActiveCount = 0;
        for (int i = 0; i < sounds.Length; i++)
        {
            _engine->SampleHandles.Add(11 + i);
            _miles.AIL_set_sample_user_data(11 + i, 0, sounds[i]);
        }
        _miles.Take();
        s_log.Clear();
    }

    private nint Take(EnbAudibleSound* s) => EnbWWAudioClass.TakeSampleHandle(_engine, s);

    [Fact]
    public void ATypeThatIsOffGetsNoVoice()
    {
        Voices(0, 0);
        for (int type = 0; type < 4; type++) Assert.Equal(11, Take(New(1, type: type)));
        Assert.Equal(-1, Take(New(1, type: 4)));
        Assert.Equal(-1, Take(New(1, type: -1)));
        _engine->IsMusicOn = false;
        Assert.Equal((-1, 11, 11, 11), (Take(New(1, type: 0)), Take(New(1)), Take(New(1, type: 2)), Take(New(1, type: 3))));
        _engine->IsMusicOn = true;
        _engine->IsDialogOn = false;
        Assert.Equal((11, 11, -1, 11), (Take(New(1, type: 0)), Take(New(1)), Take(New(1, type: 2)), Take(New(1, type: 3))));
        _engine->IsDialogOn = true;
        _engine->IsCinematicOn = false;
        Assert.Equal((11, 11, 11, -1), (Take(New(1, type: 0)), Take(New(1)), Take(New(1, type: 2)), Take(New(1, type: 3))));
        _engine->IsCinematicOn = true;
        _engine->AreEffectsOn = false;
        Assert.Equal((11, -1, 11, 11), (Take(New(1, type: 0)), Take(New(1)), Take(New(1, type: 2)), Take(New(1, type: 3))));
        _miles.Take();
        _engine->IsSoundOn = false;
        Assert.Equal(-1, Take(New(1, type: 0)));
        Assert.Empty(_miles.Take());   // Miles is not locked for that
        _engine->IsSoundOn = true;
        Assert.Equal(11, Take(New(1, type: 0)));
        string[] calls = _miles.Take();
        Assert.Equal(("AIL_lock()", "AIL_unlock()"), (calls[0], calls[^1]));
    }

    [Fact]
    public void TheFirstFreeVoiceElseTheOneWithTheLowestPriority()
    {
        EnbAudibleSound* low = New(1, 0.2f, 0.9f), lowQuiet = New(2, 0.2f, 0.3f), high = New(3, 0.8f), music = New(4, 0f, 0f, 0);
        Voices((nint)high, 0, (nint)low, 0);
        Assert.Equal(12, Take(New(9)));
        Assert.Empty(s_log);

        Voices((nint)high, (nint)low, (nint)lowQuiet, (nint)music);
        Assert.Equal(13, Take(New(9)));              // the lowest priority, then the lowest runtime priority; music keeps its own
        Assert.Equal(["free 2"], s_log);
        s_log.Clear();
        Assert.Equal(-1, Take(New(9, 0.1f)));        // all are above it
        Assert.Empty(s_log);
        Assert.Equal(-1, Take(New(9, 0.2f, 0.2f)));  // the same priority, but both are heard better
        Assert.Equal(13, Take(New(9, 0.2f, 0.3f)));  // as good is enough
        Assert.Equal(13, Take(New(9, 0f, 0f, 2)));   // a dialog takes any effect's
        lowQuiet->Priority = 99999.9f;               // no sound has that; its runtime priority counts as well
        Voices((nint)lowQuiet);
        Assert.Equal(11, Take(New(9, 0f, 0f, 2)));
        s_log.Clear();
        Voices((nint)music);
        Assert.Equal(-1, Take(New(9, 0f, 0f, 0)));
        _engine->SampleHandles.Vector[0] = 0;
        Assert.Equal(-1, Take(New(9, 0f, 0f, 0)));
        Assert.Empty(s_log);
    }

    [Fact]
    public void AGroupHasNoMoreVoicesThanItsLimit()
    {
        EnbAudibleSound* a = New(1, 0.9f, 0.6f, group: 7), b = New(2, 0.9f, 0.4f, group: 7), alone = New(3, 0.1f, 0f);
        Voices((nint)a, (nint)b, (nint)alone, 0);
        Assert.Equal(14, Take(New(9, group: 7, limit: 3)));
        Assert.Equal(12, Take(New(9, runtime: 0.5f, group: 7, limit: 2)));   // a free voice does not help
        Assert.Equal(["free 2"], s_log);
        s_log.Clear();
        Assert.Equal(-1, Take(New(9, runtime: 0.4f, group: 7, limit: 2)));   // as good is not enough here
        Assert.Equal(14, Take(New(9, runtime: 0.5f, group: 8, limit: 2)));
        Assert.Equal(12, Take(New(9, runtime: float.NaN, group: 7, limit: 2)));   // no number: the first one of the group counts, then as always
        Assert.Equal(["free 2"], s_log);
        s_log.Clear();
        Assert.Equal(14, Take(New(9, limit: 1)));                            // without a group there is nothing to count
        Assert.Equal(-1, Take(New(9, limit: 0)));                            // no voice at all
        Assert.Empty(s_log);
    }

    [Fact]
    public void AnySoundCanLoseA3DVoice()
    {
        nint Take3D(EnbAudibleSound* s) => EnbWWAudioClass.Take3DSampleHandle(_engine, s);
        EnbAudibleSound* music = New(1, 0.2f, 0.9f, 0), quieter = New(2, 0.2f, 0.3f, 3), high = New(3, 0.8f), grouped = New(4, 0.9f, 0.1f, group: 7);
        nint[] all = [(nint)high, (nint)music, (nint)quieter, (nint)grouped];
        _engine->SampleHandles.Add(11);                             // the free 2D voice is no help
        for (int i = 0; i < 4; i++) { _engine->SampleHandles3D.Add(31 + i); _miles.AIL_set_3D_user_data(31 + i, 0, all[i]); }
        _miles.Take();
        Assert.Equal(33, Take3D(New(9)));
        Assert.Equal(["free 2"], s_log);
        string[] calls = _miles.Take();
        Assert.Equal(["AIL_lock()", "AIL_3D_user_data(31, 0)", "AIL_3D_user_data(32, 0)", "AIL_3D_user_data(33, 0)", "AIL_3D_user_data(34, 0)", "AIL_unlock()"], calls);
        s_log.Clear();
        Assert.Equal(-1, Take3D(New(9, 0.1f, 5f, 2)));              // a dialog counts by its own priority here
        Assert.Equal(34, Take3D(New(9, 0f, 0.2f, group: 7, limit: 1)));
        _miles.AIL_set_3D_user_data(32, 0, 0);
        Assert.Equal(32, Take3D(New(9, 0.1f)));
        Assert.Equal(["free 4"], s_log);
        _miles.Take();
        _engine->IsDialogOn = false;
        Assert.Equal(-1, Take3D(New(9, type: 2)));
        Assert.Equal(-1, Take3D(New(9, type: 4)));
        Assert.Empty(_miles.Take());
    }

    [Fact]
    public void MilesIsLetGoWhenAnExceptionComesOutOfASound()
    {
        Voices(0);
        s_table->GetPriority = &Throws;
        try { Assert.Throws<InvalidOperationException>(() => { Take(New(1)); }); }
        finally { s_table->GetPriority = &PriorityOf; }
        Assert.Equal(["AIL_lock()", "AIL_unlock()"], _miles.Take());
    }

    private static float Throws(EnbAudibleSound* s) => throw new InvalidOperationException();

    [Fact]
    public void TheListsTakeNothingFromTheGcHeap()
    {
        EnbAudibleSound* a = New(1), b = New(2, group: 3);
        Voices((nint)b);
        _miles.Recording = false;
        void Round()
        {
            EnbWWAudioClass.AddToPlaylist(_engine, a);
            EnbWWAudioClass.RemoveFromPlaylist(_engine, a);
            EnbWWAudioClass.AddToPlaylist(_engine, a);
            EnbWWAudioClass.TakeLogicalChannel(_engine, a, 9);
            EnbWWAudioClass.LeaveLogicalChannel(_engine, a, 9);
            a->SoundType = 0;
            EnbWWAudioClass.TakeSampleHandle(_engine, a);
        }
        s_table->FreeMilesHandle = &Nothing;
        try
        {
            Round();
            EnbAllocations.None(1000, () => Round());
        }
        finally { s_table->FreeMilesHandle = &FreeHandle; }
    }

    private static void Nothing(EnbAudibleSound* s) { }
}
