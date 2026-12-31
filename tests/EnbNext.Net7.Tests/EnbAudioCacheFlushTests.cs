using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sound of an effect (006E70F0, 006E7330) and the engine's table of buffers when a sector is left (009EF0B0), on the mixer without an output. Expected
/// values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAudioCacheFlushTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;

    public EnbAudioCacheFlushTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["sound volume"] = 100;
        _rig.Files["tone.wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes("[Hum]\r\nSoundFilename=tone.wav\r\nSoundLoopCount=0\r\n[Ping]\r\nSoundFilename=tone.wav\r\n");
        _e = _rig.Start();
        EnbSoundLibrary.LoadLibraries();
    }

    public void Dispose()
    {
        _rig.Dispose();
        EnbSoundLibrary.Shutdown();
    }

    private sealed class Effect() : EnbEffectBase(null, 1, 0, 0, 0)
    {
        public readonly List<Vector3> Asked = [];
        public override Vector3 PlaceFor(Vector3 p)
        {
            Asked.Add(p);
            return new Vector3(p.X + 10f, 2f, 3f);
        }
    }

    private static Effect New(string name, EnbCameraClass camera, bool flat = false)
    {
        var effect = new Effect();
        effect.Sfx.Assign(Encoding.ASCII.GetBytes(name + "\0"));
        effect.SetCamera(camera);
        if (flat) effect.Flags |= 0x10;
        return effect;
    }

    private static EnbCameraClass Camera(float x)
    {
        var camera = new EnbCameraClass();
        Move(camera, x);
        return camera;
    }
    private static void Move(EnbCameraClass camera, float x)
    {
        var at = EnbMatrix3D.Identity;
        at.M14 = x;
        camera.SetTransform(at);
    }

    [Fact]
    public void ASoundWithAPlaceGoesWithTheEffectAndEndsWithIt()
    {
        EnbCameraClass camera = Camera(100f);
        Effect effect = New("hum", camera);
        effect.PlaySound();
        EnbAudibleSound* s = effect.Sound;
        Assert.True(s->Base.Vt->AsSound3D(&s->Base) != null && s->Base.Vt->IsInScene(&s->Base) && s->State == 1);
        Assert.Equal((110f, 2f, 3f), (s->Transform.M14, s->Transform.M24, s->Transform.M34));
        Move(camera, 200f);
        effect.MoveSound();
        Assert.Equal(210f, s->Transform.M14);
        Move(camera, 300f);
        EnbHeapRefCountClass.AddRef(&s->Base.Counted);
        effect.ReleaseSound();                         // it loops for ever: its place once more, then out of the scene
        Assert.Equal([new Vector3(100, 0, 0), new Vector3(200, 0, 0), new Vector3(300, 0, 0)], effect.Asked);
        Assert.True(effect.Sound == null && s->Transform.M14 == 310f && !s->Base.Vt->IsInScene(&s->Base) && s->State == 0);
        EnbHeapRefCountClass.ReleaseRef(&s->Base.Counted);
        effect.ReleaseSound();
        effect.MoveSound();                            // nothing is there
        Assert.Equal(3, effect.Asked.Count);
    }

    [Fact]
    public void ASoundWithAnEndPlaysOnWithoutTheEffect()
    {
        Effect effect = New("ping", Camera(0f));
        effect.PlaySound();
        EnbAudibleSound* s = effect.Sound;
        EnbHeapRefCountClass.AddRef(&s->Base.Counted);
        int references = s->Base.Counted.RefCount;
        effect.ReleaseSound();
        Assert.True(effect.Sound == null && s->State == 1 && s->Base.Vt->IsInScene(&s->Base));
        Assert.Equal((references - 1, 1), (s->Base.Counted.RefCount, effect.Asked.Count));
        s->Base.Vt->RemoveFromScene(&s->Base);
        EnbHeapRefCountClass.ReleaseRef(&s->Base.Counted);
    }

    [Fact]
    public void AFlatSoundHasNoPlaceAndTheNextOneTakesItsTurn()
    {
        Effect effect = New("hum", Camera(0f), flat: true);
        effect.PlaySound();
        EnbAudibleSound* first = effect.Sound;
        Assert.True(first->Base.Vt->AsSound3D(&first->Base) == null && first->State == 1);
        effect.MoveSound();
        EnbHeapRefCountClass.AddRef(&first->Base.Counted);
        effect.PlaySound();                            // again: the one before ends
        Assert.True(effect.Sound != first && effect.Sound->State == 1 && first->State == 0);
        Assert.Empty(effect.Asked);
        EnbHeapRefCountClass.ReleaseRef(&first->Base.Counted);
        effect.Sfx.Assign("nothing of that name\0"u8);
        effect.PlaySound();
        Assert.True(effect.Sound == null);
        effect.Sfx.Assign([0]);
        effect.PlaySound();
        effect.Sfx.Free();
        effect.PlaySound();
        Assert.True(effect.Sound == null);
        effect.SetCamera(null);                        // without a camera the sound stays where it was made
        effect.Sfx.Assign("hum\0"u8);
        effect.Flags = 0;
        effect.PlaySound();
        Assert.Equal((0f, 1), (effect.Sound->Transform.M14, effect.Sound->State));
        effect.ReleaseSound();
    }

    private uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private void Frames(int count)
    {
        short[] mix = new short[1470];
        for (int i = 0; i < count; i++)
        {
            _rig.Time += 16;
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            fixed (short* p = mix) _miles.Mix(p, 735);
        }
    }

    // The delayed release has a thread, which looks every two to three seconds of the real clock. The test moves the client's clock and looks itself.
    private void ReleaseWhatWaited()
    {
        _rig.Time += 2000;
        EnbSoundDelayedRelease.ReleaseDue();
    }

    private void PlayTwoHundred(EnbCameraClass camera)
    {
        uint start = Blocks;
        for (int i = 0; i < 200; i++)
        {
            Effect effect = New(i % 4 == 3 ? "hum" : "ping", camera, flat: i % 5 == 4);
            effect.PlaySound();
            Assert.True(effect.Sound != null);
            Frames(3);
            effect.MoveSound();
            effect.ReleaseSound();
            effect.Delete();
            Frames(2);
        }
        Frames(20);          // the sound lasts 100 ms
        Assert.True(Blocks > start);         // the last ones wait
        ReleaseWhatWaited(); // the sounds that left the scene; each leaves its buffer to the next look
        ReleaseWhatWaited();
        EnbWWAudioClass.FlushBuffers(_e);        // the end of the sector: a buffer that some sound still counts would stay
    }

    /// <summary>A placed sound that is over holds blocks for two seconds more (009FA760 gives it to the delayed release), its buffer for two after that; then nothing is left.</summary>
    [Fact]
    public void TwoHundredEffectsWithSoundLeaveNoBlockAndNoHandle()
    {
        EnbCameraClass camera = Camera(0f);
        PlayTwoHundred(camera);          // the lists get their room
        int handles = EnbManagedHandles.Live;
        uint blocks = Blocks;
        PlayTwoHundred(camera);
        Assert.Equal(blocks, Blocks);
        Assert.Equal(handles, EnbManagedHandles.Live);
    }

    [Fact]
    public void EachKindOfEffectKnowsItsPlace()
    {
        var p = new Vector3(3f, 4f, 0f);
        Assert.Equal(default, new EnbEffectBase(null, 1, 0, 0, 0).PlaceFor(p));
        foreach (Type type in new[] { typeof(EnbAttachEffectObject), typeof(EnbPassEffect), typeof(EnbRObjEffect), typeof(EnbWarpEffect), typeof(EnbRenderStateEffect), typeof(EnbSoundEffect) })
        {
            var e = (EnbEffectSourceObjectBase)RuntimeHelpers.GetUninitializedObject(type);
            var at = EnbMatrix3D.Identity;
            at.M14 = 7f;
            at.M24 = 8f;
            at.M34 = 9f;
            e.SourceTransform = at;
            Assert.Equal(new Vector3(7, 8, 9), e.PlaceFor(p));
        }
        foreach (Type type in new[] { typeof(EnbLineEffectObject), typeof(EnbParticleJetEffect), typeof(EnbRenderObjectEffect) })
        {
            var e = (EnbEffectObjectBase)RuntimeHelpers.GetUninitializedObject(type);
            (e.SourceX, e.SourceY, e.SourceZ, e.TargetX, e.TargetY, e.TargetZ) = (0f, 0f, 0f, 10f, 0f, 0f);
            Vector3 place = e.PlaceFor(p);                 // a line's point that is nearest
            Assert.Equal(type == typeof(EnbRenderObjectEffect) ? 10f : 3f, place.X, 5);
            Assert.Equal((0f, 0f), (place.Y, place.Z));
        }
    }

    [Fact]
    public void TheMainViewsFlushEmptiesTheTableAndASoundKeepsItsBuffer()
    {
        EnbAudibleSound* s = EnbSoundLibrary.Load("hum"u8, 1);
        EnbSoundBufferClass* buffer = s->Buffer;
        Assert.Equal((3, 8864u), (buffer->Counted.RefCount, _e->BufferBytes));     // the table, the sound, its voice
        var cache = new EnbEngineAudioCache();
        cache.Flush();
        Assert.Equal((2, 0u), (buffer->Counted.RefCount, _e->BufferBytes));
        Assert.True(s->Buffer == buffer && s->State == 1);
        s->Vt->Stop(s, true);
        EnbHeapRefCountClass.ReleaseRef(&s->Base.Counted);
        _rig.End();
        cache.Flush();                      // before the engine is there, and after it
        cache.MuteForPresentation();
        cache.ResumeBankSounds();
    }
}
