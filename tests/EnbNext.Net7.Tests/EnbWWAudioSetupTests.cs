using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the tests of the whole engine share: files in memory, a registry, and the globals put back.</summary>
internal sealed unsafe class EnbWWAudioRig : IDisposable
{
    internal sealed class Hive : IEnbRegistryHive, IEnbRegistryKey
    {
        public readonly Dictionary<string, int> Values = [];
        public readonly List<string> Paths = [];
        public IEnbRegistryKey? Create(string path) { Paths.Add(path); return this; }
        public IEnbRegistryKey? Open(string path, uint access) => this;
        public bool TryQueryDword(string name, out int value) => Values.TryGetValue(name, out value);
        public void Close() { }
    }

    /// <summary>A file of the factory; it counts those that are open.</summary>
    private sealed class MemoryFile(EnbWWAudioRig rig, string name, byte[]? bytes) : IEnbFileClass
    {
        private int _at;
        public bool IsOpen { get; private set; }
        public bool IsAvailable(int forced) => bytes != null;
        public int Open(int mode)
        {
            if (bytes == null) return 0;
            if (!IsOpen) Interlocked.Increment(ref rig.Open);
            IsOpen = true;
            _at = 0;
            return 1;
        }
        public int Read(Span<byte> buffer)
        {
            int n = Math.Clamp(bytes!.Length - _at, 0, buffer.Length);
            bytes.AsSpan(_at, n).CopyTo(buffer);
            _at += n;
            return n;
        }
        public int Seek(int offset, int origin) => _at = Math.Clamp(offset + (origin == 0 ? 0 : origin == 2 ? bytes!.Length : _at), 0, bytes!.Length);
        public int Write(ReadOnlySpan<byte> buffer) => throw new NotSupportedException();
        public int Tell() => _at;
        public int Size() => bytes?.Length ?? 0;
        public void Close()
        {
            if (IsOpen) Interlocked.Decrement(ref rig.Open);
            IsOpen = false;
            if (rig.CloseThrows) throw new IOException("The file does not close.");
        }
        public uint GetDateTime() => 0;
        public string FileName() => name;
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? file) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
    }

    private sealed class Factory(EnbWWAudioRig rig) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name)
        {
            rig.Asked.Add(name);
            var file = new MemoryFile(rig, name, rig.Files.GetValueOrDefault(name));
            rig.Given.Add(new WeakReference(file));
            return file;
        }
        public void ReturnFile(IEnbFileClass file) => Assert.False(file.IsOpen);
    }

    public readonly Dictionary<string, byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Asked = [];
    /// <summary>The files it gave: none may stay when all sounds are gone.</summary>
    public readonly List<WeakReference> Given = [];
    public int Open;
    public bool CloseThrows;
    public readonly Hive Registry = new();
    public uint Time = 5000;
    public EnbWWAudioClass* Engine;

    private readonly IEnbMilesDevice _device = EnbMiles.Device;
    private readonly IEnbRegistryHive? _hive = EnbRegistryClass.LocalMachine;
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;

    public EnbWWAudioRig(IEnbMilesDevice device)
    {
        EnbSoundDelayedRelease.StartOver();
        EnbSoundClock.Restart(() => Time);
        EnbSoundClock.Now();
        EnbMiles.Device = device;
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new Factory(this));
        EnbRegistryClass.LocalMachine = Registry;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        EnbWWAudioClass.SetDisabled(null);
    }

    public EnbWWAudioClass* Make(bool disabled = false)
    {
        Engine = EnbRetailHeap.AllocateMemory<EnbWWAudioClass>();
        new Span<byte>(Engine, sizeof(EnbWWAudioClass)).Fill(0xCD);
        return EnbWWAudioClass.Construct(Engine, disabled);
    }

    public EnbWWAudioClass* Start()
    {
        Make();
        EnbWWAudioClass.Initialize(Engine, "Software\\Game");
        return Engine;
    }

    public void End()
    {
        if (Engine == null) return;
        EnbWWAudioClass.Destruct(Engine);
        EnbRetailHeap.FreeMemory(Engine);
        Engine = null;
    }

    public void Dispose()
    {
        End();
        EnbSoundDelayedRelease.StartOver();
        EnbSoundClock.Restart(null);
        EnbMiles.Device = _device;
        EnbGameFiles.StartOver();
        EnbRegistryClass.LocalMachine = _hive;
        EnbW3DAssetManager.Instance = _assets;
        EnbWWAudioClass.SetDisabled(null);
    }
}

/// <summary>The engine object made, set up and ended, its volumes and the background. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbWWAudioSetupTests
{
    private static readonly nint s_fast = Marshal.StringToHGlobalAnsi("Miles Fast 2D Positional Audio");

    // FILD, FMUL 00AE72F8 (0.01f), stored: the product is not rounded before, so 43 and 60 come out one step below 0.43f and 0.6f.
    private static float Part(int percent) => (float)(percent * (double)0.01f);

    [Fact]
    public void ItOpensTheDriverAndTheOneProviderOfTheSilentDevice()
    {
        using var rig = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        EnbWWAudioClass* e = rig.Make();
        Assert.Equal((44100, 16, true, 16, 16, 20000, 200000), (e->Rate, e->Bits, e->IsStereo, e->MostSamples, e->MostSamples3D, e->StreamFrom, e->StreamFrom3D));
        Assert.True(e->Scene != null && e == EnbWWAudio.Engine && e->Driver == 0);
        EnbWWAudioClass.Initialize(e, "Software\\Game");
        Assert.Equal(["SOFTWARE\\Westwood\\WWAudio", "Software\\Game"], rig.Registry.Paths);
        Assert.True(e->Driver != 0 && e->Provider != 0 && e->Filter == -1);
        Assert.Equal((16, 16, 1, 0f), (e->SampleHandles.ActiveCount, e->SampleHandles3D.ActiveCount, e->Providers.ActiveCount, e->EffectsLevel));
        // No WWAudio.ini, nothing in the registry.
        Assert.Equal((Part(31), Part(43), Part(50), 1f), (e->MusicVolume, e->EffectVolume, e->DialogVolume, e->CinematicVolume));
        Assert.Equal((Part(31), Part(43)), (e->WantedMusicVolume, e->WantedEffectVolume));
        Assert.True(e->IsMusicOn && e->AreEffectsOn && e->IsDialogOn && e->IsCinematicOn);
        Assert.Equal(["WWAudio.ini", "Data\\WWAudio.ini"], rig.Asked);
    }

    [Fact]
    public void TheIniGivesTheDefaultsAndTheRegistryTheRest()
    {
        using var rig = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        rig.Files["WWAudio.ini"] = Encoding.ASCII.GetBytes("[Default Volume]\r\nMUSIC_VOLUME=150\r\nSOUND_VOLUME=-3\r\nDIALOG_VOLUME=20\r\nCINEMATIC_VOLUME=77\r\n");
        rig.Registry.Values["dialog volume"] = 60;
        rig.Registry.Values["cinematic volume"] = 120;
        foreach (string kind in (string[])["music", "sound", "dialog"]) rig.Registry.Values[kind + " enabled"] = 0;    // not looked at
        rig.Registry.Values["hertz"] = 22050;
        rig.Registry.Values["stereo"] = 0;
        rig.Registry.Values["bits"] = 8;
        EnbWWAudioClass* e = rig.Start();
        Assert.Equal((1f, 0f, Part(60), 1f), (e->MusicVolume, e->EffectVolume, e->DialogVolume, e->CinematicVolume));
        Assert.Equal((22050, 8, false), (e->Rate, e->Bits, e->IsStereo));
        Assert.True(e->IsMusicOn && e->AreEffectsOn && e->IsDialogOn);
        Assert.Equal(["WWAudio.ini"], rig.Asked);
        nint driver = e->Driver;
        EnbWWAudioClass.Initialize(e, "Software\\Game");   // once more: closed and opened again, the ini not read again
        Assert.Equal(["WWAudio.ini"], rig.Asked);
        Assert.Equal((16, 16, 1), (e->SampleHandles.ActiveCount, e->SampleHandles3D.ActiveCount, e->Providers.ActiveCount));
    }

    [Fact]
    public void WithoutSoundNothingIsOpened()
    {
        var miles = new RecordingMilesDevice();
        using var rig = new EnbWWAudioRig(miles);
        rig.Registry.Values["Disabled"] = 1;
        EnbWWAudioClass* e = rig.Start();
        Assert.Equal(["AIL_startup()"], [.. miles.Take().Where(c => !c.Contains("file_callbacks"))]);
        Assert.True(e->Driver == 0 && EnbWWAudioClass.IsDisabledNow(e));
        rig.Registry.Values["Disabled"] = 0;
        Assert.True(EnbWWAudioClass.IsDisabledNow(e));   // looked at once
        EnbWWAudioClass.SetDisabled(null);
        Assert.False(EnbWWAudioClass.IsDisabledNow(e));
        (byte[]?[] arguments, int count) = (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount);
        try
        {
            (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount) = (["-window\0"u8.ToArray(), "-noaudio\0"u8.ToArray()], 2);
            EnbWWAudioClass.SetDisabled(null);
            Assert.True(EnbWWAudioClass.IsDisabledNow(e));
        }
        finally { (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount) = (arguments, count); }
        rig.End();
        EnbWWAudioClass.SetDisabled(null);
        miles.Take();
        e = rig.Make(disabled: true);
        Assert.Empty(miles.Take());
        Assert.True(e->Scene == null && EnbWWAudioClass.IsDisabledNow(e));
    }

    [Fact]
    public void ADriverThatDoesNotOpenIsTriedInTwoWaysAndAtHalfTheRate()
    {
        var miles = new RecordingMilesDevice { Samples = 2 };
        miles.Answers["AIL_waveOutOpen"] = 1;
        using var rig = new EnbWWAudioRig(miles);
        EnbWWAudioClass* e = rig.Start();
        Assert.Equal([44100u, 44100u, 22050u, 22050u, 11025u, 11025u, 5512u, 5512u], miles.Rates);
        Assert.Equal((0, 0, 0), ((int)e->Driver, e->SampleHandles.ActiveCount, e->Providers.ActiveCount));
        string[] calls = [.. miles.Take().Where(c => c.StartsWith("AIL_set_preference"))];
        Assert.Equal(["AIL_set_preference(18, 0)", "AIL_set_preference(15, 0)", "AIL_set_preference(15, 1)"], calls[..3]);

        // The second way opens; and a driver whose object says 1 at +0xA8 is closed and opened in the second way too.
        int* driver = (int*)NativeMemory.AllocZeroed(0x200);
        miles.Answers["AIL_waveOutOpen"] = 0;
        miles.Answers["AIL_waveOutOpen.driver"] = (nint)driver;
        miles.Rates.Clear();
        miles.DriverOpens.Enqueue(1);
        EnbWWAudioClass.Initialize(e, "x");
        Assert.Equal([44100u, 44100u], miles.Rates);
        Assert.Equal((2, 2), (e->SampleHandles.ActiveCount, e->MostSamples));   // as many as Miles has
        Assert.Contains("AIL_set_sample_user_data(102, 0, 0)", miles.Take());
        driver[0xA8 / 4] = 1;
        miles.Rates.Clear();
        EnbWWAudioClass.Initialize(e, "x");
        Assert.Equal([44100u, 44100u], miles.Rates);
        Assert.Equal(2, miles.Take().Count(c => c == $"AIL_waveOutClose({(nint)driver})"));   // the one from before, and the emulated one
        driver[0xA8 / 4] = 0;
        rig.End();
        NativeMemory.Free(driver);
    }

    [Fact]
    public void TheEndGivesAllBackInOrder()
    {
        var miles = new RecordingMilesDevice { Samples = 2 };
        miles.Providers.Add((7, s_fast, 0));
        void* driver = NativeMemory.AllocZeroed(0x200);
        miles.Answers["AIL_waveOutOpen.driver"] = (nint)driver;
        using var rig = new EnbWWAudioRig(miles);
        rig.Start();
        EnbSoundBufferClass* waits = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        EnbHeapRefCountClass.AddRef(&waits->Counted);
        EnbSoundDelayedRelease.Release(&waits->Counted, 1000000);
        Assert.Equal(2, waits->Counted.RefCount);
        Assert.Equal((2, 3, 7), (rig.Engine->SampleHandles.ActiveCount, rig.Engine->SampleHandles3D.ActiveCount, (int)rig.Engine->Provider));
        int held = 0;
        foreach (string c in miles.Take()) held += c == "AIL_lock()" ? 1 : c == "AIL_unlock()" ? -1 : 0;
        Assert.Equal(0, held);
        rig.End();
        Assert.Equal(1, waits->Counted.RefCount);   // what still waits is released before anything else
        EnbHeapRefCountClass.ReleaseRef(&waits->Counted);
        string[] calls = miles.Take();
        foreach (string c in calls) held += c == "AIL_lock()" ? 1 : c == "AIL_unlock()" ? -1 : 0;
        Assert.Equal(0, held);
        Assert.Equal([$"AIL_release_sample_handle(101)", "AIL_release_sample_handle(102)", "AIL_release_3D_sample_handle(201)", "AIL_release_3D_sample_handle(202)",
            "AIL_release_3D_sample_handle(203)", "AIL_close_3D_provider(7)", $"AIL_waveOutClose({(nint)driver})", "AIL_shutdown()"],
            [.. calls.Where(c => c.Contains("release") || c.Contains("lose") || c.Contains("shut"))]);
        Assert.True(EnbWWAudio.Engine == null);
        NativeMemory.Free(driver);
    }

    [Fact]
    public void AWholeLifeLeavesNothing()
    {
        using var rig = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        rig.Files["WWAudio.ini"] = Encoding.ASCII.GetBytes("[Default Volume]\r\nMUSIC_VOLUME=10\r\n");
        rig.Start();
        rig.End();
        EnbSoundDelayedRelease.StartOver();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int live = EnbManagedHandles.Live, names = EnbRuntimeHeap.LiveOfThread;
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        for (int i = 0; i < 3; i++) { rig.Start(); rig.End(); }
        Assert.Equal(names, EnbRuntimeHeap.LiveOfThread);     // the name of the provider
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        Assert.Equal(live, EnbManagedHandles.Live);
        Assert.Equal(0, rig.Open);
    }

    // A sound of a type among those that play, without a buffer.
    private static EnbAudibleSound* Playing(EnbWWAudioClass* e, int type)
    {
        EnbAudibleSound* s = EnbAudibleSound.Construct(EnbRetailHeap.AllocateMemory<EnbAudibleSound>());
        s->SoundType = type;
        EnbWWAudioClass.AddToPlaylist(e, s);
        return s;
    }

    [Fact]
    public void AVolumeIsHeldAndSilentInTheBackground()
    {
        using var rig = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        EnbWWAudioClass* e = rig.Start();
        EnbAudibleSound* music = Playing(e, 0), effect = Playing(e, 1), dialog = Playing(e, 2);
        s_updated.Clear();
        EnbAudibleSoundVt table = *music->Vt;
        table.UpdateVolume = &Updated;
        foreach (nint s in new[] { (nint)music, (nint)effect, (nint)dialog }) ((EnbAudibleSound*)s)->Base.Listed.Vt = &table;
        try { Volumes(e); }
        finally
        {
            foreach (nint s in new[] { (nint)music, (nint)effect, (nint)dialog })
            {
                ((EnbAudibleSound*)s)->Base.Listed.Vt = EnbAudibleSound.Table;
                EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)s);
                EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)s);
            }
            e->Playlists[0].ActiveCount = 0;
        }
    }

    private static void Volumes(EnbWWAudioClass* e)
    {
        EnbWWAudioClass.SetMusicVolume(e, 0.25f);
        Assert.Equal((0.25f, 0.25f), (e->MusicVolume, e->WantedMusicVolume));
        EnbWWAudioClass.SetEffectVolume(e, 1.5f);
        EnbWWAudioClass.SetDialogVolume(e, -1f);
        Assert.Equal((1f, 1f, 0f), (e->EffectVolume, e->WantedEffectVolume, e->DialogVolume));
        Assert.Equal([0, 1, 2], s_updated);
        EnbWWAudioClass.SetDialogVolume(e, float.NaN);
        Assert.Equal(1f, e->DialogVolume);
        s_updated.Clear();
        EnbWWAudioClass.SetInBackground(e, true);
        Assert.Equal((0f, 0f, 0f, 1f), (e->MusicVolume, e->EffectVolume, e->DialogVolume, e->CinematicVolume));
        Assert.Equal([1, 0, 2], s_updated);
        EnbWWAudioClass.SetInBackground(e, true);
        EnbWWAudioClass.SetMusicVolume(e, 0.5f);
        EnbWWAudioClass.SetEffectVolume(e, 0.5f);
        EnbWWAudioClass.SetDialogVolume(e, 0.5f);
        Assert.Equal((0f, 0f, 0f, 3), (e->MusicVolume, e->EffectVolume, e->DialogVolume, s_updated.Count));
        EnbWWAudioClass.SetInBackground(e, false);
        EnbWWAudioClass.SetMusicVolume(e, 0.5f);
        Assert.Equal((0.5f, 0f), (e->MusicVolume, e->EffectVolume));
    }

    private static readonly List<int> s_updated = [];
    private static void Updated(EnbAudibleSound* s) => s_updated.Add(s->SoundType);
}
