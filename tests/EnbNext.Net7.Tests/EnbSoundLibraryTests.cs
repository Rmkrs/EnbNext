using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The library's data and the sounds made from it, on the mixer without an output. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundLibraryTests : IDisposable
{
    private const string Ini = """
        [Before]
        SoundFilename=tone.wav
        [SOUND_DEFAULTS]
        Default_DropOffRadius=300
        Default_MaxVolRadius=100
        Default_Priority=.5
        Default_Volume=.25
        Default_MaxInstances=2
        Default_Dialog_Volume=.75
        [Laser Fire]
        SoundLoopCount=0
        SoundVolume=.5
        SoundMinVolumeShift=.2
        SoundMaxVolumeShift=.1
        SoundPitch=1.5
        SoundMinPitchShift=.25
        SoundMaxPitchShift=.5
        SoundMinDopplerShift=.5
        SoundMaxDopplerShift=2
        SoundDopplerTweak=.3
        SoundMaxInstances=7
        SoundPriority=.7
        SoundType=0
        SoundSecsBetweenCalls=.5
        [Laser Fire\Files]
        tone.wav=1
        low.wav=0
        NULL=2
        long.wav=3
        [laser fire]
        SoundFilename=never.wav
        [Quiet]
        SoundFilename=NULL.wav
        [Plain]
        SoundFilename=tone.wav
        SoundDropOffRadius=200
        SoundMaxVolRadius=50
        [Speech]
        SoundFilename=speech.mp3
        SoundSecsBetweenCalls=.7
        SoundType=2
        [Nothing\Files]
        low.wav=0
        [Nothing]
        SoundVolume=1
        """;

    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];
    private readonly (float, float, float, float, float, int) _defaults = Defaults;

    public EnbSoundLibraryTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        _rig.Files["tone.wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        _rig.Files["long.wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        _rig.Files["speech.mp3"] = EnbMilesStreamTests.Speech("jenquai-seeker-1.mp3");
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes(Ini.ReplaceLineEndings("\r\n") + "\r\n");
        _rig.Files["footsteps.ini"] = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, 32).Select(i => $"[Surface{i}]\r\nSoundWalking=walk{i}\r\n")));
        EnbSoundLibrary.Startup();
        _e = _rig.Engine = EnbWWAudio.Engine;
    }

    public void Dispose()
    {
        EnbSoundLibrary.Shutdown();
        _rig.Engine = null;
        EnbWWAudioClass.OwnFiles = null;
        Defaults = _defaults;
        _rig.Dispose();
    }

    private static (float, float, float, float, float, int) Defaults
    {
        get => (EnbSoundDefinition.DefaultDropOffRadius, EnbSoundDefinition.DefaultMaxVolumeRadius, EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultVolume,
            EnbSoundDefinition.DefaultDialogVolume, EnbSoundDefinition.DefaultMaxInstances);
        set => (EnbSoundDefinition.DefaultDropOffRadius, EnbSoundDefinition.DefaultMaxVolumeRadius, EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultVolume,
            EnbSoundDefinition.DefaultDialogVolume, EnbSoundDefinition.DefaultMaxInstances) = value;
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

    private static void Release(EnbAudibleSound* s) => EnbSoundSceneObj.ReleaseRef(&s->Base);

    [Fact]
    public void SoundsIniGivesTheDefinitions()
    {
        Assert.Equal((1200f, 400f, 0.9f, 0.8f, 0.8f, 4), _defaults);
        Assert.Equal((300f, 100f, 0.5f, 0.25f, 0.75f, 2), Defaults);
        Assert.Equal(6, EnbSoundLibrary.Count);          // the second [laser fire] is refused
        EnbSoundDefinition* d = EnbSoundLibrary.Find("before"u8);
        Assert.Equal((1200f, 400f, 0.9f, 0.8f, 4), (d->DropOffRadius, d->MaxVolumeRadius, d->Priority, d->Volume, d->MaxInstances));
        Assert.Equal((1, 0, 1, 1f, 1f, 1f, 0.1f, 0u), (d->LoopCount, d->TotalWeight, d->SoundType, d->Pitch, d->MinDopplerShift, d->MaxDopplerShift, d->DopplerTweak, d->Delay));
        d = EnbSoundLibrary.Find("lASER fIRE\0 and more"u8);
        Assert.Equal("LASER FIRE", d->Name.ToString());
        Assert.Equal((0, 0.5f, 0.2f, 0.1f, 1.5f, 0.25f, 0.5f), (d->LoopCount, d->Volume, d->MinVolumeShift, d->MaxVolumeShift, d->Pitch, d->MinPitchShift, d->MaxPitchShift));
        Assert.Equal((0.5f, 2f, 0.3f, 7, 0.7f, 0, 500u), (d->MinDopplerShift, d->MaxDopplerShift, d->DopplerTweak, d->MaxInstances, d->Priority, d->SoundType, d->Delay));
        Assert.Equal((300f, 100f), (d->DropOffRadius, d->MaxVolumeRadius));
        Assert.Equal((3, 6), (d->Files.Count, d->TotalWeight));
        Assert.Equal([("tone.wav", 1), ("", 2), ("long.wav", 3)], [.. Enumerable.Range(0, 3).Select(i => (d->Files.First[i].Name.ToString(), d->Files.First[i].Weight))]);
        Assert.Equal(700u, EnbSoundLibrary.Find("speech"u8)->Delay);      // 0.7f * 1000 is 699.99999 before it is rounded to a float
        d = EnbSoundLibrary.Find("nothing"u8);
        Assert.Equal((1, 0), (d->Files.Count, d->TotalWeight));
        Assert.True(EnbSoundDefinition.ChooseFile(d) == null && EnbSoundLibrary.Find("missing"u8) == null);
        Assert.Equal("walk31\0"u8.ToArray(), EnbFootstepSounds.Walking[31]);
        EnbSoundLibrary.ReloadLibraries();
        Assert.Equal((6, 300f), (EnbSoundLibrary.Count, EnbSoundLibrary.Find("before"u8)->DropOffRadius));   // the defaults were changed for good
        EnbSoundLibrary.Shutdown();
        Assert.True(EnbWWAudio.Engine == null && EnbSoundLibrary.Count == 0 && EnbFootstepSounds.Walking[31] == null);
    }

    [Fact]
    public void ReadAgainItLeavesNothingOnTheHeap()
    {
        EnbSoundLibrary.ReloadLibraries();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        for (int i = 0; i < 3; i++) EnbSoundLibrary.ReloadLibraries();
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
    }

    [Fact]
    public void TheWeightsChooseTheFile()
    {
        EnbSoundDefinition* d = EnbSoundLibrary.Find("laser fire"u8);
        var same = new EnbRandom2Class(0) { Index1 = EnbGameRandom.Bdadc8.Index1, Index2 = EnbGameRandom.Bdadc8.Index2, Table = EnbGameRandom.Bdadc8.Table };
        var seen = new HashSet<string?>();
        for (int i = 0; i < 100; i++)
        {
            int pick = same.Pick(1, 6);
            string? file = System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)EnbSoundDefinition.ChooseFile(d));
            Assert.Equal(pick == 1 ? "tone.wav" : pick <= 3 ? null : "long.wav", file);
            seen.Add(file);
        }
        Assert.Equal(3, seen.Count);
        int at = EnbGameRandom.Bdadc8.Index1;
        EnbSoundDefinition.ChooseFile(EnbSoundLibrary.Find("plain"u8));
        Assert.Equal(at, EnbGameRandom.Bdadc8.Index1);   // without weights nothing is drawn
    }

    [Fact]
    public void TheMapGrowsAndFindsAll()
    {
        EnbSoundDefinitionMap map = default;
        map.Construct();
        Assert.Equal((193, 0), (map.BucketCount, map.Count));
        EnbHeapString name = default;
        for (int i = 1; i <= 400; i++)
        {
            name.AssignManaged($"SOUND {i}");
            EnbSoundDefinition* d = EnbSoundDefinition.Construct(EnbRetailHeap.AllocateMemory<EnbSoundDefinition>(), "x"u8);
            d->LoopCount = i;
            *map.Place(&name) = d;
            Assert.Equal(i <= 193 ? 193 : i <= 389 ? 389 : 769, map.BucketCount);
        }
        for (int i = 1; i <= 400; i++)
        {
            name.AssignManaged($"SOUND {i}");
            Assert.Equal(i, map.Find(&name)->LoopCount);
            Assert.Equal(i, (*map.Place(&name))->LoopCount);
        }
        Assert.Equal(400, map.Count);
        name.AssignManaged("SOUND");
        Assert.True(map.Find(&name) == null);
        name.Destruct();
        map.Clear();
        Assert.Equal((769, 0), (map.BucketCount, map.Count));
        EnbRetailHeap.FreeMemory(map.Buckets);
    }

    [Fact]
    public void ASoundOfTheLibraryIsHeard()
    {
        EnbSoundDefinition* plain = EnbSoundLibrary.Find("plain"u8);
        EnbAudibleSound* s = EnbSoundDefinition.Create(plain, 0);
        Assert.Equal((0, (nint)plain, 2, 0.25f, 0.5f, 1, 1, 200f), (s->State, s->Group, s->GroupLimit, s->Volume, s->Priority, s->LoopCount, s->SoundType, s->DropOffRadius));
        Assert.Equal(0, Loudest(20));
        Release(s);
        s = EnbSoundDefinition.Create(plain, 1);
        Assert.Equal(1, s->State);
        Assert.InRange(Loudest(50), 2500, 3100);
        s->Vt->Stop(s, true);
        Release(s);
        Loudest(100);
        Assert.Equal(0, Loudest(20));
        Assert.True(EnbSoundDefinition.Create(plain, 2) == null);
        Assert.InRange(Loudest(50), 2500, 3100);
        Loudest(100);
        EnbWWAudioClass.OnFrameUpdate(_e, 16);
        EnbWWAudioClass.OnFrameUpdate(_e, 16);
        Assert.Equal(0, _e->Playlists[0].ActiveCount);
        Assert.True(EnbSoundDefinition.Create(EnbSoundLibrary.Find("nothing"u8), 1) == null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlacedSoundIsHeardWithDopplerToo(bool doppler)
    {
        bool before = EnbSound3D.IsDopplerOn;
        EnbSound3D.IsDopplerOn = doppler;
        try
        {
            EnbSoundDefinition* d = EnbSoundLibrary.Find("laser fire"u8);
            d->TotalWeight = 0;          // the first file
            d->MinVolumeShift = d->MaxVolumeShift = d->MinPitchShift = d->MaxPitchShift = 0f;
            d->SoundType = 1;
            var at = EnbMatrix3D.Identity;
            at.M14 = 30f;
            EnbSound3D* s = EnbSoundDefinition.Create(d, &at, 1, 2f);
            Assert.Equal((600f, 200f, 0.75f, 3f, 0.3f), (s->Base.DropOffRadius, s->MaxVolumeRadius, s->MinPitchFactor, s->MaxPitchFactor, s->DopplerFactor));
            Assert.Equal((true, 7, (nint)d, 0.7f, 0), (s->AutoVelocity, s->Base.GroupLimit, s->Base.Group, s->Base.Priority, s->Base.LoopCount));
            for (int i = 0; i < 3; i++)
            {
                at.M14 += 5f;            // it moves away
                s->Base.Base.Vt->SetTransform(&s->Base.Base, &at);
                EnbWWAudioClass.OnFrameUpdate(_e, 16);
                Loudest(16);
            }
            Assert.True(Loudest(200) > 1000);
            Assert.True(EnbSoundDefinition.Create(d, &at, 1, 1f) == null);   // not twice in half a second
            s->Base.Base.Vt->RemoveFromScene(&s->Base.Base);
            Release(&s->Base);
            s = EnbSoundDefinition.Create(EnbSoundLibrary.Find("plain"u8), &at, 0, 1f);
            Assert.False(s->AutoVelocity);                                   // both shifts are 1
            Assert.Equal((0, false), (s->Base.State, s->Base.Base.Vt->IsInScene(&s->Base.Base)));
            Release(&s->Base);
        }
        finally { EnbSound3D.IsDopplerOn = before; }
    }

    [Fact]
    public void TheDelayHoldsOverTheWrapOfTheTimer()
    {
        EnbSoundDefinition* d = EnbSoundLibrary.Find("laser fire"u8);
        d->TotalWeight = 0;
        uint now = 0;
        bool Made()
        {
            EnbAudibleSound* s = EnbSoundDefinition.Create(d, 0);
            if (s == null) return false;
            Release(s);
            return true;
        }
        EnbTimerOrigin.Reset(() => now);
        try
        {
            EnbTimerOrigin.GetMilliseconds();
            (d->Delay, d->NextTime, now) = (500, 0xFFFFFF00, 0xFFFFFEFF);
            Assert.False(Made());
            now = 0xFFFFFF00;
            Assert.True(Made());
            Assert.Equal(0xF4u, d->NextTime);      // behind the wrap
            now = 0xFFFFFFF0;
            Assert.False(Made());                  // the greater number is the earlier time
            now = 0xF3;
            Assert.False(Made());
            now = 0xF4;
            Assert.True(Made());

            (d->NextTime, now) = (0xFFFFFFF0, 5);
            Assert.True(Made());                   // and the smaller one the later
            (d->NextTime, now) = (0, 0x7FFFFFFF);
            Assert.True(Made());
            (d->NextTime, now) = (0, 0x80000000);
            Assert.False(Made());
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    [Fact]
    public void ARandomShiftIsHalfTheRangeAtHalfTheRandom()
    {
        EnbSoundDefinition* d = EnbSoundLibrary.Find("laser fire"u8);
        d->TotalWeight = 0;
        d->Delay = 0;
        EnbCrtRand before = EnbCrtRand.Shared;
        try
        {
            EnbCrtRand.Shared = new EnbCrtRand();
            var same = new EnbCrtRand();
            for (int i = 0; i < 20; i++)
            {
                double volume = (same.Next() & 0xFFF) / 4095.0, pitch = (same.Next() & 0xFFF) / 4095.0;
                EnbAudibleSound* s = EnbSoundDefinition.Create(d, 0);
                Assert.Equal(0.3 + volume * 0.3, s->Volume, 5);
                Assert.Equal(1.25 + pitch * 0.75, s->PitchFactor, 5);
                Assert.Equal((0, 0, 0.7f), (s->LoopCount, s->SoundType, s->Priority));
                Release(s);
            }
        }
        finally { EnbCrtRand.Shared = before; }
    }

    [Fact]
    public void TheNineSpeechesOfNextPlayBesideRetails()
    {
        string? root = AppContext.BaseDirectory;
        while (root != null && !Directory.Exists(Path.Combine(root, "src", "EnbNext.App"))) root = Path.GetDirectoryName(root);
        EnbNextSounds.Add(Path.Combine(root!, "src", "EnbNext.App"));
        Assert.Equal(6 + 9, EnbSoundLibrary.Count);
        foreach (string name in new[] { "terran-scout", "progen-privateer", "jenquai-seeker" })
        {
            for (int part = 1; part <= 3; part++)
            {
                EnbSoundDefinition* d = EnbSoundLibrary.Find(Encoding.ASCII.GetBytes(EnbNextSounds.Name(name, part)));
                EnbAudibleSound* s = EnbSoundDefinition.Create(d, 1);
                Assert.Equal((0.8f, 1f, 1, 2), (s->Volume, s->Priority, s->LoopCount, s->SoundType));
                Assert.True(Loudest(1000) > 1000, name + part);
                Assert.InRange(s->Duration, 5000u, 60000u);
                s->Vt->Stop(s, true);
                Release(s);
                Loudest(100);
            }
        }
        EnbAudibleSound* retail = EnbSoundDefinition.Create(EnbSoundLibrary.Find("speech"u8), 1);   // the game's files are found still
        Assert.True(Loudest(1000) > 300);
        retail->Vt->Stop(retail, true);
        Release(retail);
    }

    [Fact]
    public void ReadAgainNextsSpeechesAreThereWhenTheyWereBefore()
    {
        EnbSoundLibrary.ReloadLibraries();
        Assert.Equal(6, EnbSoundLibrary.Count);
        string? root = AppContext.BaseDirectory;
        while (root != null && !Directory.Exists(Path.Combine(root, "src", "EnbNext.App"))) root = Path.GetDirectoryName(root);
        EnbNextSounds.Add(Path.Combine(root!, "src", "EnbNext.App"));
        for (int i = 0; i < 2; i++)
        {
            EnbSoundLibrary.ReloadLibraries();
            Assert.Equal(6 + 9, EnbSoundLibrary.Count);
        }
        EnbAudibleSound* s = EnbSoundDefinition.Create(EnbSoundLibrary.Find("enbnext:audio/character-creation/jenquai-seeker-3.mp3"u8), 1);
        Assert.True(Loudest(1000) > 300);
        s->Vt->Stop(s, true);
        Release(s);
    }

    [Fact]
    public void ALifeOfSoundsLeavesNothingOnEitherHeap()
    {
        EnbSoundDefinition* d = EnbSoundLibrary.Find("plain"u8);
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);   // from here on at once
        Life(d);
        Life(d);
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++) Life(d);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(blocks, heap->GetUsedBlocks());
        // Two file objects with their names for the 2D sounds and the culling wrapper of the placed one (managed-exceptions.md); it has its buffer already.
        Assert.InRange(bytes / 20, 0, 800);
    }

    private void Life(EnbSoundDefinition* d)
    {
        var at = EnbMatrix3D.Identity;
        EnbAudibleSound* flat = EnbSoundDefinition.Create(d, 1);
        EnbSound3D* placed = EnbSoundDefinition.Create(d, &at, 1, 1f);
        Assert.True(EnbSoundDefinition.Create(d, 2) == null);
        for (int i = 0; i < 12; i++)
        {
            at.M14 = i * 10f;
            placed->Base.Base.Vt->SetTransform(&placed->Base.Base, &at);
            if (i == 3) flat->Vt->FadeOut(flat, 50);
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            fixed (short* p = _mix) _miles.Mix(p, 705);
            _rig.Time += 16;
        }
        placed->Base.Base.Vt->RemoveFromScene(&placed->Base.Base);
        Release(flat);
        Release(&placed->Base);
        for (int i = 0; i < 3; i++) EnbWWAudioClass.OnFrameUpdate(_e, 16);
        _rig.Time += 3000;
        EnbWWAudioClass.OnFrameUpdate(_e, 16);
    }
}
