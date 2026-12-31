using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The engine's driver, its 3D provider and their voices. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbWWAudioDeviceTests : IDisposable
{
    private readonly RecordingMilesDevice _miles = new() { Samples = 3 };
    private readonly EnbWWAudioRig _rig;
    private readonly void* _driver = NativeMemory.AllocZeroed(0x200);
    private readonly List<nint> _names = [];

    public EnbWWAudioDeviceTests()
    {
        _miles.Answers["AIL_waveOutOpen.driver"] = (nint)_driver;
        _rig = new EnbWWAudioRig(_miles);
    }

    public void Dispose()
    {
        _rig.Dispose();
        foreach (nint name in _names) Marshal.FreeHGlobal(name);
        NativeMemory.Free(_driver);
    }

    private void Provider(nint id, string name, int open = 0)
    {
        _names.Add(Marshal.StringToHGlobalAnsi(name));
        _miles.Providers.Add((id, _names[^1], open));
    }

    private (nint Id, float Level) Taken(params (string Name, int Open)[] providers)
    {
        _miles.Providers.Clear();
        for (int i = 0; i < providers.Length; i++) Provider(i + 1, providers[i].Name, providers[i].Open);
        EnbWWAudioClass* e = _rig.Start();
        var taken = (e->Provider, e->EffectsLevel);
        _rig.End();
        EnbSoundDelayedRelease.StartOver();
        return taken;
    }

    [Fact]
    public void TheProviderIsTakenByItsName()
    {
        Assert.Equal((2, 0f), Taken(("Something", 0), ("Miles Fast 2D Positional Audio", 0), ("Dolby Surround", 0), ("Aureal A3D", 0)));
        Assert.Equal((3, 0f), Taken(("Something", 0), ("Dolby Surround", 0), ("Aureal A3D", 0)));
        Assert.Equal((2, 0f), Taken(("Something", 0), ("Dolby Surround", 0), ("RSX", 0)));
        Assert.Equal((1, 0f), Taken(("Something", 0), ("RSX", 0)));   // none of them: the first
        // The name is asked for "eax" in small letters.
        Assert.Equal((2, 0f), Taken(("Miles Fast 2D", 0), ("Creative Labs EAX (TM)", 0)));
        Assert.Equal((2, 1f), Taken(("Miles Fast 2D", 0), ("DirectSound3D with eax", 0)));
        Assert.Equal((1, 0f), Taken(("Miles Fast 2D", 0), ("DirectSound3D Hardware Support", 8)));   // one that does not open is not in the list
        Assert.Equal((0, 0f), Taken(("DirectSound3D Hardware Support", 8)));
    }

    [Fact]
    public void ItsVoicesAreTakenOnceAndItsSpeakersSet()
    {
        Provider(7, "Miles Fast 2D Positional Audio");
        _rig.Registry.Values["speaker type"] = 3;
        EnbWWAudioClass* e = _rig.Start();
        string[] calls = _miles.Take();
        Assert.Equal((3, 3, 16, 3), (e->SampleHandles3D.ActiveCount, e->SampleHandles.ActiveCount, e->MostSamples3D, e->MostSamples));
        Assert.Equal(["AIL_open_3D_provider(7)", "AIL_close_3D_provider(7)", "AIL_open_3D_provider(7)"], [.. calls.Where(c => c.Contains("_3D_provider("))]);
        Assert.Equal(["AIL_set_3D_speaker_type(7, 0)", "AIL_set_3D_speaker_type(7, 3)"], [.. calls.Where(c => c.Contains("speaker"))]);
        Assert.Equal(16, calls.Count(c => c == "AIL_allocate_3D_sample_handle(7)"));
        Assert.DoesNotContain(calls, c => c.Contains("listener"));   // the client asks for no listener of Miles (EnbListener3D)
        Assert.Equal(["AIL_set_3D_user_data(201, 0, 0)", "AIL_set_3D_user_data(202, 0, 0)", "AIL_set_3D_user_data(203, 0, 0)"], [.. calls.Where(c => c.Contains("set_3D_user"))]);
    }

    [Fact]
    public void ADriverThatIsOpenedAgainGivesTheFlatSoundsTheirVoiceBack()
    {
        Provider(7, "Miles Fast 2D Positional Audio");
        EnbWWAudioClass* e = _rig.Start();
        EnbAudibleSound* flat = EnbAudibleSound.Construct(EnbRetailHeap.AllocateMemory<EnbAudibleSound>());
        EnbSoundBufferClass* buffer = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        (buffer->Rate, buffer->Bits, buffer->Channels) = (44100, 16, 1);
        flat->Vt->SetBuffer(flat, buffer);
        EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
        var placed = (EnbAudibleSound*)EnbSound3D.Construct(EnbRetailHeap.AllocateMemory<EnbSound3D>());
        placed->Vt->SetBuffer(placed, buffer);
        placed->IsCulled = false;
        flat->Vt->SetLoopCount(flat, 0);
        placed->Vt->SetLoopCount(placed, 0);
        flat->Vt->Play(flat, true);
        placed->Vt->Play(placed, true);
        Assert.True(flat->Handle != null && placed->Handle != null);
        Assert.True(EnbWWAudioClass.SoundOfVoice(e, 0, false) == flat && EnbWWAudioClass.SoundOfVoice(e, 0, true) == placed);
        Assert.True(EnbWWAudioClass.SoundOfVoice(e, 1, false) == null && EnbWWAudioClass.SoundOfVoice(e, 3, false) == null && EnbWWAudioClass.SoundOfVoice(e, -1, true) == null);
        _miles.Take();
        _miles.UserData.Clear();
        _miles.UserData[(101, 0)] = (nint)flat;
        _miles.UserData[(201, 0)] = (nint)placed;
        EnbWWAudioClass.Initialize(e, "x");
        Assert.True(flat->Handle != null && flat->State == 1);      // at once
        Assert.True(placed->Handle == null && placed->State == 1);  // with the next voice that is given
        string[] calls = _miles.Take();
        Assert.Contains("AIL_start_sample(101)", calls);
        int held = 0;
        foreach (string c in calls)
        {
            held += c == "AIL_lock()" ? 1 : c == "AIL_unlock()" ? -1 : 0;
            Assert.True(held >= 0);
        }
        Assert.Equal(0, held);
        flat->Vt->Stop(flat, true);
        placed->Vt->Stop(placed, true);
        EnbSoundSceneObj.ReleaseRef(&flat->Base);
        EnbSoundSceneObj.ReleaseRef(&placed->Base);
    }
}
