namespace EnbNext.RetailRender;

/// <summary>The sound object an RSL sound state holds at +0x34 (made by 0043EFE0 from the sound name; reference counted
/// at its +0x10 sub-object: +0x14 the count, the sub-object's vt+0 on 0). Only the slots the sound state calls.</summary>
public interface IEnbRslSound
{
    /// <summary>vt+0x3C(transform): the host's +0x1C transform.</summary>
    void SetTransform(in EnbMatrix3D transform);
    /// <summary>vt+0x6C(1).</summary>
    void Slot6C(int value);
    /// <summary>vt+0x70().</summary>
    void Slot70();
    /// <summary>vt+0xA0(1).</summary>
    void SlotA0(int value);
    /// <summary>vt+0xA4(0).</summary>
    void SlotA4(int value);
    /// <summary>vt+0xAC(fade): the stop with a fade-out (the station ambient player's 00435FA0 with a nonzero fade).</summary>
    void SlotAC(int value);
    /// <summary>vt+0xC4(): whether it still plays (AL).</summary>
    bool IsPlaying();
    /// <summary>vt+0xE4(once): 1 with RS_DONT_LOOP_SOUND, else the RS_ACTIVATE_NEXT bit.</summary>
    void SlotE4(uint once);
    /// <summary>The +0x10 sub-object's count +0x14 decremented, its vt+0 on 0.</summary>
    void Release();
    /// <summary>The +0x10 sub-object's count +0x14 incremented (the avatar's 007861B0 keeps the sound it loads).</summary>
    void AddRef();

    // What only the ambient sounds call; a stand-in without them is a sound that has no place of its own.
    /// <summary>vt+0x5C(render object, bone).</summary>
    void Attach(EnbRenderObjClass? renderObject, int bone) { }
    /// <summary>vt+0x94(give it a handle): what was loaded without playing plays.</summary>
    void Play(bool handle) { }
    /// <summary>vt+0xA8(): 0 stopped.</summary>
    int GetState() => IsPlaying() ? 1 : 0;
    /// <summary>vt+0xCC(0 left .. 1 right).</summary>
    void SetPan(float pan) { }
    /// <summary>vt+0xDC(): 0 for ever.</summary>
    int GetLoopCount() => 1;
}

/// <summary>The game's sound creation 0043EFE0(name, transform, mode, volume) (cdecl, through the thunk 0040D7B5), the
/// audio engine, which the walled renderer does not contain (the renderer ends at this call): the host installs it
/// (EnbSoundLibraryCalls, from 0043E8D0). Before that no name is known, so there is no sound: 004405D0 finds nothing in
/// an empty library.</summary>
public static class EnbRslSoundSystem
{
    /// <summary>0043EFE0(name, transform, mode, volume): the sound object, or null. The name is the retail char* as its
    /// bytes (the text up to its 0 or the span's end; a null pointer is the empty span), so no caller makes a string.
    /// The RSL sound state (0045FB40) passes (+0x30, an identity matrix on its stack, 0, 1.0f); the footsteps 00442930
    /// / 004428E0 pass (the table's name, the transform, 2, 1.0f).</summary>
    public static Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> Create = static (_, _, _, _) => null;

    /// <summary>LoadAudioResource 0043ED30(name, mode) (cdecl, thunk 00411B99): the sound object of the name, or null. The
    /// name as in <see cref="Create"/>. The avatar's 007861B0 passes (the tutorial line's speech name, 1); the bridge
    /// mesh's 005BA270 passes (the item's name, 2).</summary>
    public static Func<ReadOnlySpan<byte>, int, IEnbRslSound?> LoadAudioResource = static (_, _) => null;

    /// <summary>The name's length: up to its 0, or the span's end (the empty span is the null char*).</summary>
    public static int Length(ReadOnlySpan<byte> name)
    {
        int n = name.IndexOf((byte)0);
        return n < 0 ? name.Length : n;
    }

    /// <summary>The name's text up to its 0 (the host stand-in only).</summary>
    public static string Text(ReadOnlySpan<byte> name) => System.Text.Encoding.Latin1.GetString(name[..Length(name)]);
}

/// <summary>The RSL sound state (0x3C, vtable 00AE821C; made by 0045B3E0 -> 0045F390, copied by 0045F5B0, destroyed by
/// 0045F4A0 / 0045F6C0): the message state (+0x2C) with +0x30 the SOUND name, +0x34 the sound object and +0x38 whether
/// the sound has been started (0045FC50).</summary>
public sealed class EnbRenderStateSound : EnbRenderStateMessage
{
    /// <summary>+0x30: the SOUND name (a copy of the C string with its 0), or 0.</summary>
    public byte[]? SoundName;
    /// <summary>+0x34: the sound object (0045FB40).</summary>
    public IEnbRslSound? Sound;
    /// <summary>+0x38: set once 0045FC50 has positioned and started the sound.</summary>
    public bool Started;

    /// <summary>0045F390(id, link, flags, sound, message): 0045D840(id, link, flags, message); +0x30 / +0x34 = 0,
    /// +0x38 = 0; flags |= 0x8000; with a name, +0x30 = a copy of it.</summary>
    public EnbRenderStateSound(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, string? soundName, int message)
        : base(owner, id, linkId, flags, message)
    {
        SoundName = null;
        Sound = null;
        Started = false;
        Flags |= DefinitionSound;
        if (soundName is null) return;
        SoundName = System.Text.Encoding.Latin1.GetBytes(soundName + "\0");
    }

    /// <summary>0045F5B0's copy: 0045D8C0 (00457BE0 masks the flags, so 0x8000 goes), +0x30 / +0x34 / +0x38 zero, then
    /// +0x30 a copy of the source's name when it has one.</summary>
    private EnbRenderStateSound(IEnbRenderStateOwner? owner, EnbRenderStateSound source) : base(owner, source)
    {
        SoundName = null;
        Sound = null;
        Started = false;
        if (source.SoundName is not null) SoundName = source.SoundName;
    }

    /// <summary>0045B3E0(definition, id, link, flags, message, sound): a new 0x3C state (0045F390) pushed into the
    /// definition's list (00457F60).</summary>
    public static EnbRenderStateSound Create(IEnbRenderStateOwner definition, int id, int linkId, uint flags, int message, string? soundName)
    {
        var state = new EnbRenderStateSound(definition, id, linkId, flags, soundName, message);
        state.PushInto(definition);
        return state;
    }

    /// <summary>vt+0 = 0045F4A0 over 0045F6C0: the sound released (the release below, twice as compiled), +0x30 freed,
    /// then the message / base destructor.</summary>
    public override void Destroy()
    {
        ReleaseSound();
        ReleaseSound();
        SoundName = null;
        base.Destroy();
    }

    /// <summary>vt+4 = 0045F5B0 (thunk 00417B66).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateSound(owner, this);

    /// <summary>vt+0xC = 0045FAA0 (thunk 00412E63): the sound released.</summary>
    public override void Stop() => ReleaseSound();

    /// <summary>vt+0x10 = 0045FB10 (thunk 00402DD8): 0045FB40, then whether +0x34 is set.</summary>
    public override bool Prepare()
    {
        PrepareSound();
        return Sound is not null;
    }

    /// <summary>vt+0x14 = 0045F7D0 (thunk 00402E9B): 00457E10, 0045FB40, then host vt+0x1D4(this, +0x2C, +0x34).</summary>
    public override void Activate(EnbRslRenderObjClass host)
    {
        ActivateInList();
        PrepareSound();
        host.PostStateSound(this, Message, Sound);
    }

    /// <summary>vt+0x18 = 0045F810 (thunk 0040DE2C): unless RS_ACTIVATE_NEXT (8), the sound released and 004582E0.</summary>
    public override void Deactivate(EnbRslRenderObjClass host)
    {
        if ((Flags & RsActivateNext) != 0) return;
        ReleaseSound();
        DeactivateInList();
    }

    /// <summary>vt+0x30 = 0045FC50 (thunk 00410B90): with a sound: the first time, the host's vt+0x4C, the sound's
    /// vt+0x3C(host +0x1C) and vt+0x6C(1), +0x38 = 1; then the sound's vt+0xC4: stopped -> without RS_ACTIVATE_NEXT
    /// 00457E90; with it, flags |= 5, 004584B0(host, 0, +0x20) and the sound released; still playing -> unless
    /// RS_STATIONARY (0x4000), the host's vt+0x4C and the sound's vt+0x3C(host +0x1C).</summary>
    public override void Update(EnbRslRenderObjClass host, float time)
    {
        if (Sound is null) return;
        if (!Started)
        {
            host.ValidateTransform();
            Sound.SetTransform(host.Transform);
            Sound.Slot6C(1);
            Started = true;
        }
        bool playing = Sound.IsPlaying();
        uint flags = Flags;
        if (!playing)
        {
            if ((flags & RsActivateNext) == 0)
            {
                DeactivateInList();
                return;
            }
            Flags = flags | 5;
            Finish(host, 0f, Linked);
            if (Sound is not null) ReleaseSound();
        }
        else if ((flags & RsStationary) == 0)
        {
            host.ValidateTransform();
            Sound.SetTransform(host.Transform);
        }
    }

    /// <summary>0045FB40: without a sound: none for the definition's own state (0x8000); else 0043EFE0(+0x30, a local
    /// identity matrix (0045FB62..0045FBA2: 1.0f on the diagonal, the rest 0), 0, 1.0f) to +0x34
    /// and, when made, its vt+0xE4(1 with RS_DONT_LOOP_SOUND, else the RS_ACTIVATE_NEXT bit); with one, its vt+0xA4(0);
    /// +0x38 = 0 (not on the 0x8000 return).</summary>
    public void PrepareSound()
    {
        if (Sound is null)
        {
            if ((Flags & DefinitionSound) != 0) return;
            Sound = EnbRslSoundSystem.Create(SoundName, EnbMatrix3D.Identity, 0, 1.0f);
            if (Sound is not null)
            {
                Sound.SlotE4((Flags & RsDontLoopSound) == 0 ? (Flags >> 3) & 1 : 1u);
                Started = false;
                return;
            }
        }
        else
        {
            Sound.SlotA4(0);
        }
        Started = false;
    }

    /// <summary>The release 0045FAA0 / 0045F810 / 0045FC50 / 0045F6C0 inline: with a sound, unless RS_DONT_STOP_SOUND
    /// its vt+0xA0(1) and vt+0x70(); its reference released; +0x34 = 0.</summary>
    private void ReleaseSound()
    {
        if (Sound is null) return;
        if ((Flags & RsDontStopSound) == 0)
        {
            Sound.SlotA0(1);
            Sound.Slot70();
        }
        Sound.Release();
        Sound = null;
    }
}
