using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A sound of the engine as the managed objects of the game hold it: the state of a render object, the slots of a game object, the avatar, the texts of the
/// interface, the debug view. Retail has the pointer in their fields; each of the calls is one slot of its vtable, and the count is the sound's own (+0x14), so
/// this object has none and may be dropped with the last reference it stands for.
/// <para>One is made only for a sound that somebody keeps; a sound that is played and let go (mode 2) needs none.</para></summary>
public sealed unsafe class EnbLibrarySound : EnbAudioSoundEffect, IEnbRslSound, IEnbGameObjectEffectSlot, IEnbDebugAudioSample
{
    private readonly EnbAudibleSound* _sound;

    private EnbLibrarySound(EnbAudibleSound* sound) => _sound = sound;

    /// <summary>Null for null.</summary>
    public static EnbLibrarySound? Of(EnbAudibleSound* sound) => sound == null ? null : new EnbLibrarySound(sound);

    /// <summary>The sound itself.</summary>
    public EnbAudibleSound* Sound => _sound;

    private EnbSoundSceneObj* Placed => &_sound->Base;

    // vt+0x3C, +0x5C, +0x6C, +0x70, +0x74
    public void SetTransform(in EnbMatrix3D transform)
    {
        EnbMatrix3D m = transform;
        Placed->Vt->SetTransform(Placed, &m);
    }
    public void Attach(EnbRenderObjClass? renderObject, int index) => Placed->Vt->AttachToBone(Placed, renderObject, index);
    public void Slot6C(int value) => Placed->Vt->AddToScene(Placed, value != 0);
    public void Activate(int value) => Slot6C(value);
    public void Slot70() => Placed->Vt->RemoveFromScene(Placed);
    public void Deactivate() => Slot70();
    public bool IsActive() => Placed->Vt->IsInScene(Placed);

    // vt+0x94, +0xA0, +0xA4, +0xA8, +0xAC, +0xC0, +0xC4, +0xCC, +0xD4, +0xDC, +0xE4, +0xF0
    public int GetState() => _sound->Vt->GetState(_sound);
    public void Play(bool handle) => _sound->Vt->Play(_sound, handle);
    public void SetPan(float pan) => _sound->Vt->SetPan(_sound, pan);
    public int GetLoopCount() => _sound->Vt->GetLoopCount(_sound);
    public override void Vt94(int value) => _sound->Vt->Play(_sound, value != 0);
    public override void VtA0(int value) => _sound->Vt->Stop(_sound, value != 0);
    public void SlotA0(int value) => VtA0(value);
    public void SetEnding(int value) => VtA0(value);
    public void SlotA4(int value) => _sound->Vt->Seek(_sound, (uint)value);
    public void SlotAC(int value) => _sound->Vt->FadeOut(_sound, value);
    public ReadOnlySpan<byte> Name => MemoryMarshal.CreateReadOnlySpanFromNullTerminated(_sound->Vt->GetFileName(_sound));
    public bool IsPlaying() => _sound->Vt->IsPlaying(_sound);
    public override void VtD4(float value) => _sound->Vt->SetVolume(_sound, value);
    public override void VtE4(int value) => _sound->Vt->SetLoopCount(_sound, value);
    public void SlotE4(uint once) => VtE4((int)once);
    public override void VtF0(float value) => _sound->Vt->SetPriority(_sound, value);

    // The part at +0x10.
    public override void AddRef() => EnbHeapRefCountClass.AddRef(&_sound->Base.Counted);
    public override void ReleaseRef() => EnbHeapRefCountClass.ReleaseRef(&_sound->Base.Counted);
    public void Release() => ReleaseRef();
}

/// <summary>What the rest of the client asks of the sound: 0043EFE0 and 0043ED30, WWAudio's own 009EFEC0 for the texts, the animation events (00BDAC40, vtable
/// 00AE74EC) and the voices for the debug view.</summary>
internal sealed unsafe class EnbSoundLibraryCalls : IEnbAnimationEventHook, IEnbDebugAudioSamples
{
    private static readonly EnbSoundLibraryCalls s_calls = new();

    /// <summary>0043E8D0 sets the hook of the animation events (0090A0A0); the calls stand in the places where the callers look for them.</summary>
    public static void Install()
    {
        EnbAnimationEventTable.Hook = s_calls;
        EnbRslSoundSystem.Create = Create;
        EnbRslSoundSystem.LoadAudioResource = Load;
        EnbTextSoundList.CreateSoundEffect = CreateSoundEffect;
        EnbMainViewDebugOverlay.AudioManager = s_calls;
    }

    private static IEnbRslSound? Create(ReadOnlySpan<byte> name, EnbMatrix3D transform, int mode, float scale) =>
        EnbLibrarySound.Of((EnbAudibleSound*)EnbSoundLibrary.Create(name, &transform, mode, scale));

    // Mode 2 gives speech that plays without a count for the caller, who may not keep it: 00440280 and the others that pass 2 do not.
    private static IEnbRslSound? Load(ReadOnlySpan<byte> name, int mode)
    {
        EnbAudibleSound* sound = EnbSoundLibrary.Load(name, mode);
        return mode == 2 ? null : EnbLibrarySound.Of(sound);
    }

    /// <summary>009EFEC0 on the engine 00C404D8, which reads the name up to its 0. No sound before 0043E8D0 has made the engine: until then the client has none.</summary>
    public static EnbAudioSoundEffect? CreateSoundEffect(ReadOnlySpan<byte> name)
    {
        if (EnbWWAudio.Engine == null) return null;
        fixed (byte* text = name) return EnbLibrarySound.Of(EnbWWAudioClass.CreateSoundEffect(EnbWWAudio.Engine, text));
    }

    private const int LongestName = 0x100;

    /// <summary>vt+0, 00440280.</summary>
    public void Play(string name, in EnbPivotClass root)
    {
        Span<byte> text = stackalloc byte[LongestName];
        EnbMatrix3D at = root.Transform;
        EnbSoundLibrary.Create(text[..Latin(name, text)], &at, 2, 1f);
    }

    /// <summary>vt+4, 004402B0: it plays the sound too, without a place; it does not only load it.</summary>
    public void Load(string name)
    {
        Span<byte> text = stackalloc byte[LongestName];
        EnbSoundLibrary.Load(text[..Latin(name, text)], 2);
    }

    // The library looks at 63 characters.
    private static int Latin(string name, Span<byte> to) =>
        System.Text.Encoding.Latin1.GetBytes(name.AsSpan(0, Math.Min(name.Length, to.Length)), to);

    public int Sample2DCount => EnbWWAudio.Engine->SampleHandles.ActiveCount;
    public int Sample3DCount => EnbWWAudio.Engine->SampleHandles3D.ActiveCount;
    public IEnbDebugAudioSample? Get2DSample(int index) => EnbLibrarySound.Of(EnbWWAudioClass.SoundOfVoice(EnbWWAudio.Engine, index, false));
    public IEnbDebugAudioSample? Get3DSample(int index) => EnbLibrarySound.Of(EnbWWAudioClass.SoundOfVoice(EnbWWAudio.Engine, index, true));
}

/// <summary>What the main view asks of the engine (007511A0, 00744690). Nothing happens before 0043E8D0 has made it.</summary>
internal sealed unsafe class EnbEngineAudioCache : IEnbAudioCache
{
    /// <summary>009EF0B0.</summary>
    public void Flush()
    {
        if (EnbWWAudio.Engine != null) EnbWWAudioClass.FlushBuffers(EnbWWAudio.Engine);
    }
    /// <summary>+0x19A5 = 1. The two globals 00BB9C40 and 00BBB5D0 are not the sound's.</summary>
    public void MuteForPresentation()
    {
        if (EnbWWAudio.Engine != null) EnbWWAudio.Engine->IsRenderGateSet = true;
    }
    public void RestoreAfterPresentation() { }
    /// <summary>009F4720.</summary>
    public void ResumeBankSounds()
    {
        if (EnbWWAudio.Engine != null) EnbWWAudioClass.LeaveRenderGate(EnbWWAudio.Engine);
    }
}
