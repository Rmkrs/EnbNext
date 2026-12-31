using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frame of the engine, its playlists, its buffers and the sounds it makes, on the mixer without an output: what would be heard is looked at in
/// the mix. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbWWAudioPlaylistTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];

    public EnbWWAudioPlaylistTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        _rig.Files["tone.wav"] = Tone(1, 4410);          // 100 ms
        _rig.Files["wide.wav"] = Tone(2, 4410);
        _rig.Files["long.wav"] = Tone(1, 44100);         // 88244 bytes: a stream in two dimensions, not in three
        _rig.Files["longer.wav"] = Tone(1, 110250);
        _rig.Files["speech.mp3"] = EnbMilesStreamTests.Speech("jenquai-seeker-1.mp3");
        _rig.Files["broken.wav"] = [1, 2, 3];
        _e = _rig.Start();
    }

    public void Dispose() => _rig.Dispose();

    internal static byte[] Tone(int channels, int frames)
    {
        var data = new short[frames * channels];
        for (int i = 0; i < data.Length; i++) data[i] = (short)(MathF.Sin(i / channels * 0.1f) * 12000f);
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + data.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(44100);
        w.Write(44100 * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16); w.Write("data"u8); w.Write(data.Length * 2);
        w.Write(MemoryMarshal.AsBytes<short>(data));
        return stream.ToArray();
    }

    private EnbAudibleSound* Effect(string name)
    {
        fixed (byte* n = Encoding.ASCII.GetBytes(name + "\0")) return EnbWWAudioClass.CreateSoundEffect(_e, n);
    }
    private EnbSound3D* Placed(string name, int kind = 2)
    {
        fixed (byte* n = Encoding.ASCII.GetBytes(name + "\0")) return EnbWWAudioClass.Create3DSound(_e, n, kind);
    }
    private EnbAudibleSound* Again(EnbAudibleSound* s, string name)
    {
        Release(s);
        return Effect(name);
    }
    private static void Release(EnbAudibleSound* s) => EnbSoundSceneObj.ReleaseRef(&s->Base);

    // So many milliseconds of the mix; the loudest value in it.
    private int Loudest(int milliseconds)
    {
        int frames = milliseconds * 441 / 10;
        fixed (short* p = _mix) _miles.Mix(p, frames);
        _rig.Time += (uint)milliseconds;
        int most = 0;
        for (int i = 0; i < frames * 2; i++) most = Math.Max(most, Math.Abs((int)_mix[i]));
        return most;
    }
    private void Frame(uint milliseconds = 16) => EnbWWAudioClass.OnFrameUpdate(_e, milliseconds);

    [Fact]
    public void ASoundIsMadeHeardAndLetGo()
    {
        EnbAudibleSound* s = Effect("tone.wav");
        Assert.Equal((100u, 1), (s->Buffer->Duration, s->Vt->GetClassNumber(s)));
        Assert.Equal(0, Loudest(10));
        s->Vt->Play(s, true);
        Assert.InRange(Loudest(50), 11000, 12100);
        Frame();
        Assert.Equal((1, 1), (s->State, _e->Playlists[0].ActiveCount));
        Loudest(60);
        Frame();                      // it is over: it stops in this frame and leaves the playlist in the next
        Assert.Equal((0, 1, 1), (s->State, _e->CompletedSounds.ActiveCount, _e->Playlists[0].ActiveCount));
        Assert.Equal(2, s->Base.Counted.RefCount);
        Frame();
        Assert.Equal((0, 0, 1), (_e->CompletedSounds.ActiveCount, _e->Playlists[0].ActiveCount, s->Base.Counted.RefCount));
        s->Vt->Play(s, true);
        s->Vt->Stop(s, true);
        s->Vt->Play(s, true);         // stopped and started in one frame: it stays
        Frame();
        Assert.Equal((1, 1), (s->State, _e->Playlists[0].ActiveCount));
        Release(s);
        Loudest(120);
        Frame();
        Frame();                      // the playlist's was the last reference
        Assert.Equal(0, _e->Playlists[0].ActiveCount);
        Assert.Equal(0, _rig.Open);
    }

    [Fact]
    public void ABufferIsLoadedOnceAndStreamsAreReadWhileTheyPlay()
    {
        EnbAudibleSound* a = Effect("tone.wav"), b = Effect("TONE.WAV");
        Assert.True(a->Buffer == b->Buffer);
        EnbAudibleSound* capitals = Effect("WIDE.WAV"), small = Effect("wide.wav");
        Assert.True(capitals->Buffer == small->Buffer);
        EnbWWAudioClass.FlushBuffers(_e);
        Release(capitals);
        Release(small);
        a = Again(a, "tone.wav");
        b = Again(b, "TONE.WAV");
        Assert.Equal((3, 8864u), (a->Buffer->Counted.RefCount, _e->BufferBytes));   // two sounds and the table
        EnbAudibleSound* stream = Effect("long.wav");
        Assert.True(stream->Buffer->Vt->IsStreaming(stream->Buffer));
        Assert.Equal(0, _rig.Open);
        stream->Vt->Play(stream, true);
        Assert.Equal(1, _rig.Open);
        Assert.InRange(Loudest(200), 11000, 12100);
        stream->Vt->Stop(stream, true);
        Assert.Equal(0, _rig.Open);                // closed with its voice, not when the garbage collector comes
        EnbAudibleSound* speech = Effect("speech.mp3");
        Assert.Equal("speech.mp3", Marshal.PtrToStringAnsi((nint)speech->Vt->GetFileName(speech)));
        speech->Vt->Play(speech, true);
        Assert.True(Loudest(1000) > 1000);
        Assert.InRange(speech->Duration, 10000u, 40000u);
        Assert.True(Effect("missing.wav") == null && EnbWWAudioClass.CreateSoundEffect(_e, null) == null);
        EnbAudibleSound* broken = Effect("broken.wav");
        broken->Vt->Play(broken, true);            // it is made, and silent
        Assert.Equal(0u, broken->Duration);
        EnbWWAudioClass.FlushBuffers(_e);
        Assert.Equal((2, 0u), (a->Buffer->Counted.RefCount, _e->BufferBytes));
        EnbAudibleSound* c = Effect("tone.wav");
        Assert.True(c->Buffer != a->Buffer);
        foreach (nint s in new[] { (nint)a, (nint)b, (nint)c, (nint)stream, (nint)speech, (nint)broken }) Release((EnbAudibleSound*)s);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PlayAStream()
    {
        EnbAudibleSound* s = Effect("long.wav");
        s->Vt->Play(s, true);
        Loudest(50);
        Assert.Contains(_rig.Given, w => w.IsAlive);
        s->Vt->Stop(s, true);
        Release(s);
        Frame();
    }

    [Fact]
    public void TheFileOfAStreamIsForgotten()
    {
        PlayAStream();
        PlayAStream();
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.DoesNotContain(_rig.Given, w => w.IsAlive);
    }

    [Fact]
    public void AFileThatDoesNotCloseIsReportedAndForgotten()
    {
        var before = EnbProblemReports.Told;
        var log = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        EnbProblemReports.Told = (what, detail) => log[what] = detail;
        try
        {
            _rig.CloseThrows = true;
            PlayAStreamThatLoads();
            _rig.CloseThrows = false;
            Assert.Single(log);
            PlayAStreamThatLoads();
            for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            Assert.DoesNotContain(_rig.Given, w => w.IsAlive);
        }
        finally { EnbProblemReports.Told = before; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PlayAStreamThatLoads()
    {
        bool throws = _rig.CloseThrows;
        _rig.CloseThrows = false;                 // the buffer of a stream looks into its file first
        EnbAudibleSound* s = Effect("long.wav");
        s->Vt->Play(s, true);
        Assert.True(Loudest(50) > 10000);
        _rig.CloseThrows = throws;
        s->Vt->Stop(s, true);
        _rig.CloseThrows = false;
        Release(s);
        Frame();
        _rig.CloseThrows = throws;
    }

    [Fact]
    public void ASoundWithAPlaceGoesOnTheSampleThatTakesIt()
    {
        EnbSound3D* mono = Placed("tone.wav"), wide = Placed("wide.wav"), whole = Placed("long.wav"), stream = Placed("longer.wav"), four = Placed("tone.wav", 4),
            speech = Placed("speech.mp3"), none = Placed("missing.wav");
        nint[] all = [(nint)mono, (nint)wide, (nint)whole, (nint)stream, (nint)four, (nint)speech, (nint)none];
        bool[] flat = [.. all.Select(p => ((EnbSoundSceneObj*)p)->Vt->AsSoundPseudo3D((EnbSoundSceneObj*)p) != null)];
        Assert.Equal([false, true, false, true, true, true, true], flat);
        Assert.True(none->Base.Buffer == null && !whole->Base.Buffer->Vt->IsStreaming(whole->Base.Buffer) && stream->Base.Buffer->Vt->IsStreaming(stream->Base.Buffer));
        Assert.False(speech->Base.Buffer->Vt->IsStreaming(speech->Base.Buffer));   // 87398 bytes, played from memory
        byte[] packed = Tone(1, 4410);
        packed[20] = 0x11;             // ADPCM of one channel, 4 bits, blocks of 0x200 bytes: Miles does not place that itself
        packed[32] = 0;
        packed[33] = 2;
        packed[34] = 4;
        _rig.Files["packed.wav"] = packed;
        EnbSound3D* p11 = Placed("packed.wav");
        Assert.Equal((0x11u, 1u), (p11->Base.Buffer->Vt->GetFormat(p11->Base.Buffer), p11->Base.Buffer->Vt->GetChannels(p11->Base.Buffer)));
        Assert.True(p11->Base.Base.Vt->AsSoundPseudo3D(&p11->Base.Base) != null);
        Release(&p11->Base);
        // Heard where the listener is, and not out of reach.
        foreach (nint p in new[] { (nint)mono, (nint)four, (nint)speech })
        {
            var s = (EnbSound3D*)p;
            s->Base.Vt->Base.SetDropOffRadius(&s->Base.Base, 100f);
            s->Vt->SetMaxVolumeRadius(s, 50f);
            var place = new Vector3(5, 0, 0);
            s->Base.Vt->Base.SetPosition(&s->Base.Base, &place);
            s->Base.Vt->SetLoopCount(&s->Base, 0);
            s->Base.Vt->Base.AddToScene(&s->Base.Base, true);
            Frame();
            Assert.True(Loudest(600) > 1000, $"{s->Base.Buffer->Length}");
            place = new Vector3(400, 0, 0);
            s->Base.Vt->Base.SetPosition(&s->Base.Base, &place);
            Frame();
            Frame();
            Assert.True(s->Base.Handle == null && s->Base.State == 1);
            Loudest(100);
            Assert.Equal(0, Loudest(100));
            s->Base.Vt->Base.RemoveFromScene(&s->Base.Base);
            Frame();
        }
        foreach (nint p in all) EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)p);
    }

    [Fact]
    public void AFreeVoiceGoesToTheHighestPriorityWhoseGroupHasRoom()
    {
        EnbAudibleSound* first = Effect("tone.wav"), low = Effect("tone.wav"), high = Effect("tone.wav"), culled = Effect("tone.wav"), grouped = Effect("tone.wav");
        nint[] all = [(nint)first, (nint)high, (nint)low, (nint)culled, (nint)grouped];
        foreach (nint p in all) ((EnbAudibleSound*)p)->Vt->SetLoopCount((EnbAudibleSound*)p, 0);
        low->Priority = 0.2f;
        high->Priority = 0.6f;
        low->GroupLimit = 1;                    // it is in no group, as others that play
        culled->Priority = 0.7f;
        grouped->Priority = 0.8f;
        first->Group = grouped->Group = 5;
        grouped->GroupLimit = 1;
        first->Vt->Play(first, true);
        foreach (nint p in all[1..])
        {
            ((EnbAudibleSound*)p)->Vt->Play((EnbAudibleSound*)p, false);
            ((EnbAudibleSound*)p)->IsCulled = p == (nint)culled;
        }
        EnbAudibleSound* over = Effect("tone.wav");
        over->Vt->Play(over, true);
        Frame();
        Assert.True(high->Handle == null);      // nothing ended
        over->Vt->Stop(over, true);
        Frame();
        Assert.True(high->Handle != null && low->Handle == null && culled->Handle == null && grouped->Handle == null);
        first->Vt->Stop(first, true);           // now its group has room
        Frame();
        Assert.True(grouped->Handle != null && low->Handle == null);
        grouped->Vt->Stop(grouped, true);
        Frame();
        Assert.True(low->Handle != null);       // no group has no limit
        EnbWWAudioClass.FlushPlaylists(_e);
        Assert.Equal((0, 0), (_e->Playlists[0].ActiveCount, high->State));
        foreach (nint p in all) Release((EnbAudibleSound*)p);
        Release(over);
    }

    [Fact]
    public void OfTwoThatWaitWithOnePriorityTheFirstGetsTheVoice()
    {
        EnbAudibleSound* over = Effect("tone.wav"), first = Effect("tone.wav"), second = Effect("tone.wav");
        over->Vt->Play(over, true);
        first->Vt->Play(first, false);
        second->Vt->Play(second, false);
        first->IsCulled = second->IsCulled = false;
        over->Vt->Stop(over, true);
        Frame();
        Assert.True(first->Priority == second->Priority && first->Handle != null && second->Handle == null);
        EnbWWAudioClass.FlushPlaylists(_e);
        Release(over);
        Release(first);
        Release(second);
    }

    [Fact]
    public void AFileOfExactlyTheLimitIsNoStream()
    {
        _rig.Files["limit.wav"] = Tone(1, 9978);
        _rig.Files["above.wav"] = Tone(1, 9979);
        Assert.Equal((20000, 20002), (_rig.Files["limit.wav"].Length, _rig.Files["above.wav"].Length));
        EnbAudibleSound* limit = Effect("limit.wav"), above = Effect("above.wav");
        Assert.False(limit->Buffer->Vt->IsStreaming(limit->Buffer));
        Assert.True(above->Buffer->Vt->IsStreaming(above->Buffer));
        Release(limit);
        Release(above);
    }

    [Fact]
    public void TheNamesOfTheBuffersGoWithTheTable()
    {
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);   // from here on at once, on this thread
        int names = EnbRuntimeHeap.LiveOfThread;
        EnbAudibleSound* a = Effect("tone.wav"), b = Effect("wide.wav");
        Assert.Equal(names + 4, EnbRuntimeHeap.LiveOfThread);   // the table's and each buffer's own
        Release(a);
        Release(b);
        EnbWWAudioClass.FlushBuffers(_e);
        Assert.Equal(names, EnbRuntimeHeap.LiveOfThread);
    }

    [Fact]
    public void AGroupIsCountedAmongTheVoicesOfItsKind()
    {
        EnbAudibleSound* flat = Effect("tone.wav"), over = Effect("tone.wav");
        EnbSound3D* placed = Placed("tone.wav");
        flat->Vt->SetLoopCount(flat, 0);
        flat->Group = placed->Base.Group = 9;
        placed->Base.GroupLimit = 1;
        flat->Vt->Play(flat, true);
        over->Vt->Play(over, true);
        placed->Base.Vt->Play(&placed->Base, true);
        Assert.True(placed->Base.Handle == null);   // culled as long as it is in no scene
        placed->Base.IsCulled = false;
        over->Vt->Stop(over, true);
        Frame();
        Assert.True(placed->Base.Handle != null);
        // One of the stopped ones that plays again all the same stays in its playlist.
        _e->CompletedSounds.Add((nint)flat);
        Frame();
        Assert.Equal((1, 2, 0), (flat->State, _e->Playlists[0].ActiveCount, _e->CompletedSounds.ActiveCount));
        EnbWWAudioClass.FlushPlaylists(_e);
        Release(flat);
        Release(over);
        Release(&placed->Base);
    }

    [Fact]
    public void AFlushTakesThemOutOfTheSceneAndAFrameReleasesTheirObjects()
    {
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);   // from here on at once
        EnbSound3D* s = Placed("tone.wav");
        var data = new Data();
        s->Base.Base.Vt->SetUserData(&s->Base.Base, data, 1);
        Assert.Equal(2, data.RefCount);
        s->Base.Vt->SetLoopCount(&s->Base, 0);
        s->Base.Base.Vt->AddToScene(&s->Base.Base, true);
        Frame();
        Assert.True(s->Base.Base.Vt->IsInScene(&s->Base.Base));
        EnbWWAudioClass.FlushPlaylists(_e);
        Assert.False(s->Base.Base.Vt->IsInScene(&s->Base.Base));
        Assert.Equal(1, s->Base.Base.Counted.RefCount);
        Release(&s->Base);
        Assert.Equal(2, data.RefCount);
        Frame();
        Assert.Equal(1, data.RefCount);
    }

    private sealed class Data : EnbRefCountClass;

    [Fact]
    public void BehindTheGateOnlyMusicPlaysAndTheRestWaits()
    {
        EnbAudibleSound* music = Effect("tone.wav"), effect = Effect("tone.wav");
        music->SoundType = 0;
        _e->IsRenderGateSet = true;
        music->Vt->Play(music, true);
        effect->Vt->Play(effect, true);
        Assert.Equal((1, 2), (music->State, effect->State));
        EnbWWAudioClass.LeaveRenderGate(_e);
        Assert.Equal((1, 1, false), (music->State, effect->State, _e->IsRenderGateSet));
        Assert.True(effect->Handle != null);
        EnbWWAudioClass.FlushPlaylists(_e);
        Release(music);
        Release(effect);
    }

    [Fact]
    public void TheFrameUsesItsOwnTimeForAFade()
    {
        EnbAudibleSound* s = Effect("tone.wav");
        s->Vt->SetLoopCount(s, 0);
        EnbDX8Wrapper dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        s->Vt->FadeOut(s, 100);
        s->Vt->Play(s, true);
        (uint now, uint before) = (dx8.TextureClock, dx8.PreviousTextureClock);
        (dx8.PreviousTextureClock, dx8.TextureClock) = (1000, 1050);
        EnbWWAudioClass.OnFrameUpdate(_e, 0);
        Assert.Equal((50, 0.5f), (s->FadeLeft, s->CurrentVolume));
        EnbWWAudioClass.OnFrameUpdate(_e, 0);
        Assert.Equal(0, s->State);
        (dx8.TextureClock, dx8.PreviousTextureClock) = (now, before);
        Release(s);
    }

    [Fact]
    public void AFrameWithSoundsTakesNothingFromTheGcHeap()
    {
        var sounds = new nint[12];
        for (int i = 0; i < sounds.Length; i++)
        {
            EnbSound3D* s = Placed(i % 3 == 0 ? "wide.wav" : "tone.wav");
            sounds[i] = (nint)s;
            s->Base.Vt->SetLoopCount(&s->Base, 0);
            s->Base.Vt->Base.SetDropOffRadius(&s->Base.Base, 30f);
            s->Base.Vt->Base.AddToScene(&s->Base.Base, true);
        }
        float at = 0;
        void Round()
        {
            at += 0.7f;
            _rig.Time += 16;
            for (int i = 0; i < sounds.Length; i++)
            {
                var s = (EnbSound3D*)sounds[i];
                var place = new Vector3(MathF.Sin(at + i) * 60f, i, 0);   // in and out of reach
                s->Base.Vt->Base.SetPosition(&s->Base.Base, &place);
            }
            Frame();
        }
        for (int i = 0; i < 50; i++) Round();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, Round);
        EnbWWAudioClass.FlushPlaylists(_e);
        foreach (nint s in sounds) EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)s);
        Assert.True(heap->GetUsedBlocks() > 0);
    }

    [Fact]
    public void ManySoundsComeAndGoAndTheHeapIsAsBefore()
    {
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);   // from here on at once
        void Round()
        {
            EnbAudibleSound* a = Effect("tone.wav");
            EnbSound3D* b = Placed("wide.wav");
            b->Base.Vt->Base.SetDropOffRadius(&b->Base.Base, 30f);
            b->Base.Vt->Base.AddToScene(&b->Base.Base, true);
            a->Vt->Play(a, true);
            Frame();
            _rig.Time += 150;
            Frame();
            Frame();
            Release(a);
            Release(&b->Base);
            Frame();
        }
        Round();
        Assert.Equal((0, 0), (_e->Playlists[0].ActiveCount, _e->CompletedSounds.ActiveCount));
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int live = EnbManagedHandles.Live;
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        for (int i = 0; i < 200; i++) Round();
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        Assert.Equal((live, 0), (EnbManagedHandles.Live, _rig.Open));
    }
}
