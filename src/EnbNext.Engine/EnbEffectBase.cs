using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client effect object's base (vtable 00B0002C; constructor 006E6710): the members MarkEffectTreeForRemoval
/// 006E6E30 reads and writes and those the base constructor sets. +0x20 the client (its +0x10BC the frame start time), +0x24
/// the start time, +0x28 the duration, +0x2C the cycle time, +0x4C the scene and +0x50 the camera SClientRegisterEffect
/// 00727780 gives it (006E74B0 / 006E6ED0), +0x5C the first child (StartLink), +0x60 the next sibling (NextLink), +0x7C the
/// flags (4 = marked for removal; the low two bits the state, 1 = in its scene). The SClient effect hash node is its +4
/// subobject (EnbEffectHashNode); +0x30 the id the hash keys it by.</summary>
public partial class EnbEffectBase : EnbEffectHashNode
{
    /// <summary>+0x30: the effect id (SClientRegisterEffect 00727780 copies it into the node's +0x14).</summary>
    public uint Id;
    /// <summary>+0x20</summary>
    public IEnbGameObjectClient? Client;
    /// <summary>+0x24</summary>
    public uint StartTime;
    /// <summary>+0x28</summary>
    public uint Duration;
    /// <summary>+0x2C</summary>
    public uint CycleTime;
    /// <summary>+0x34: the SFX name (006E9490: a heap copy of the definition's SFX; 006E6710 zeroes it).</summary>
    public EnbNext.RetailMath.EnbHeapArray<byte> Sfx;
    /// <summary>+0x38: the sound 006E70F0 makes, counted; 006E7330 lets it go (006E6710: 0).</summary>
    public unsafe EnbAudibleSound* Sound;
    /// <summary>+0x3C: TriggerSFXRadius squared (006E9490, with +0x7C bit 8).</summary>
    public float SfxRadiusSquared;
    /// <summary>+0x40 / +0x44: TriggerSFXMinElapsedTime / TriggerSFXMaxElapsedTime in milliseconds (truncated).</summary>
    public uint SfxMinElapsed, SfxMaxElapsed;
    /// <summary>+0x48: the client's +0x10BC when the SFX trigger was set.</summary>
    public uint SfxTime;
    /// <summary>+0x4C: the scene (MainView vt+0x64, the game scene, as ProcessObjectToObjectEffectPacket 00735280 passes
    /// it to client vt+0x48); 006E74B0 holds a reference.</summary>
    public IEnbSceneClass? Scene { get; private set; }
    /// <summary>+0x50: the camera (MainView vt+0x7C, as 00735280 passes it); 006E6ED0 holds a reference.</summary>
    public EnbRefCountClass? Camera { get; private set; }
    /// <summary>+0x54 (006E6710: -1)</summary>
    public int Int54 = -1;
    /// <summary>+0x58 (006E6710: -1)</summary>
    public int Int58 = -1;
    /// <summary>+0x5C</summary>
    public EnbEffectBase? StartChild;
    /// <summary>+0x60</summary>
    public EnbEffectBase? NextSibling;
    /// <summary>+0x64 (006E6710: 0)</summary>
    public uint Word64;
    /// <summary>+0x68 (006E6710: 1.0f)</summary>
    public float Float68 = 1f;
    /// <summary>+0x6C, +0x70, +0x74 (006E6710: 0)</summary>
    public float Float6C, Float70, Float74;
    /// <summary>+0x78 (006E6710: 1.0f)</summary>
    public float Float78 = 1f;
    /// <summary>+0x7C</summary>
    public uint Flags;

    /// <summary>The base constructor 006E6710(client, id, start, duration, cycle) (thiscall), in its order: the node's +8
    /// / +0xC (effect +8 / +0xC) = 0, the node id (+0x18) = -1, the node's vtable 00B0005C, the node's +0xC (effect
    /// +0x10) = the node, the node flags (+0x1C) = 4; +0x20 = client, +0x24 = start, +0x2C = cycle, +0x30 = id;
    /// +0x34..+0x50 = 0, +0x54 / +0x58 = -1, +0x5C..+0x64 = 0, +0x68 = 1.0f, +0x6C..+0x74 = 0, +0x78 = 1.0f, +0x7C = 0;
    /// the vtable 00B0002C. The duration: no cycle or a duration of -1 -> +0x28 = duration; a duration of 0 -> the cycle;
    /// else (duration / cycle) * cycle, plus the cycle when that is below the duration (unsigned). Then the node's +0x10
    /// (effect +0x14) = this and +0x7C &amp;= ~3.</summary>
    public EnbEffectBase(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime)
    {
        Next = null;
        Prev = null;
        Key = 0xFFFFFFFFu;
        Self = this;
        HashFlags = 4;
        Client = client;
        StartTime = startTime;
        CycleTime = cycleTime;
        Id = id;
        Flags = 0;
        uint cycle = CycleTime;
        if (cycle == 0 || duration == 0xFFFFFFFFu) Duration = duration;
        else if (duration == 0) Duration = cycle;
        else
        {
            uint whole = duration / cycle * cycle;
            Duration = whole;
            if (whole < duration) Duration = unchecked(whole + cycle);
        }
        Record = this;
        Flags &= ~3u;
    }

    /// <summary>vt+0x10 (006E5420 in the base 00B0002C and in 00B0009C: XOR EAX,EAX; 006E4880 in the source-object
    /// effects: the effect itself): what 006E9490 asks before its TrackSource / GoAwayWhenSourceDoes branch and what
    /// 006E78A0 links a unary effect through.</summary>
    protected internal virtual EnbEffectSourceObjectBase? Slot10() => null;

    /// <summary>vt+0x14: the base's 006E4860 gives 0; the object base's 006E5440 gives the effect itself (006E9490 then
    /// reads the track and go-away flags).</summary>
    protected internal virtual EnbEffectBase? Slot14() => null;

    /// <summary>vt+0 with 1: each class's scalar deleting destructor (its destructor, then FreeMemory with bit 0): the
    /// destructor chain <see cref="Destruct"/>; the memory is the runtime's.</summary>
    public void Delete() => Destruct();

    /// <summary>The base destructor 006E6930 (fastcall; thunk 0040AA65), in its order: the vtable 00B0002C; +0x4C released (+4
    /// - 1, vt+0 at 0) and 0; +0x50 the same; +0x34 freed and 0 when set; the first child (+0x5C), then the next sibling
    /// (+0x60), each when set: in state 1 (+0x7C &amp; 3) 006E7330 and its vt+0x20, then its vt+0(1); the +4 hash node (vtable
    /// 00AE7D54) unlinked when both its links are set (the previous node's next = the next, the next node's previous = the
    /// previous, both 0); the vtable 00AF0DD0. +0x5C / +0x60 keep their values.</summary>
    protected internal virtual void Destruct()
    {
        Scene?.ReleaseRef();
        Scene = null;
        Camera?.ReleaseRef();
        Camera = null;
        Sfx.Free();
        DestructLinked(StartChild);
        DestructLinked(NextSibling);
        if (Next is { } next && Prev is { } prev)
        {
            prev.Next = next;
            next.Prev = prev;
            Prev = null;
            Next = null;
        }
    }

    /// <summary>006E6A90: an effect that runs is stopped, then it is deleted.</summary>
    public static void End(EnbEffectBase effect) => DestructLinked(effect);

    private static void DestructLinked(EnbEffectBase? effect)
    {
        if (effect is null) return;
        if ((effect.Flags & 3) == 1)
        {
            effect.ReleaseSound();
            effect.Deactivate();
        }
        effect.Delete();
    }

    /// <summary>vt+8(out, p): where the effect is for somebody at p: for the classes with a line its point nearest to p, for the others the place where it stands. The base's 006E6870 (also in 00B00060, 00B0009C and
    /// 00B00238) gives the origin and leaves p.</summary>
    public virtual System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => default;

    // 00941E60 of the camera +0x50, then vt+8 with it: the place of a sound with a place.
    private unsafe void SetPlace(EnbSoundSceneObj* sound)
    {
        if (Camera is not EnbRenderObjClass camera) return;
        camera.ValidateTransform();
        ref readonly EnbMatrix3D at = ref camera.Transform;
        System.Numerics.Vector3 place = PlaceFor(new System.Numerics.Vector3(at.M14, at.M24, at.M34));
        sound->Vt->SetPosition(sound, &place);
    }

    /// <summary>006E6C8F .. 006E6CC5 of the frame 006E6AD0: a sound with a place stays with the effect.</summary>
    public unsafe void MoveSound()
    {
        if (Sound == null) return;
        var placed = (EnbSoundSceneObj*)Sound->Base.Vt->AsSound3D(&Sound->Base);
        if (placed != null) SetPlace(placed);
    }

    /// <summary>006E70F0 (fastcall): the sound before is let go; the name +0x34 is made without a place (+0x7C bit 4) or with one and
    /// plays, that with a place in the scene. The question to the client before it (vt+0x1C, 00726900) is always answered with 0 by the
    /// sclient.</summary>
    public unsafe void PlaySound()
    {
        ReleaseSound();
        if (Sfx.Length > 0 && Sfx[0] != 0)
        {
            ReadOnlySpan<byte> name = Sfx;
            EnbMatrix3D nowhere = EnbMatrix3D.Identity;
            Sound = (Flags >> 4 & 1) != 0 ? EnbSoundLibrary.Load(name, 0) : (EnbAudibleSound*)EnbSoundLibrary.Create(name, &nowhere, 0, 1f);
        }
        if (Sound == null) return;
        var placed = (EnbSoundSceneObj*)Sound->Base.Vt->AsSound3D(&Sound->Base);
        if (placed == null)
        {
            Sound->Vt->Play(Sound, true);
            return;
        }
        SetPlace(placed);
        placed->Vt->AddToScene(placed, true);
    }

    /// <summary>006E7330 (fastcall; thunk 0040373D): a sound that loops for ever ends here, one with a place gets that of the effect
    /// once more and leaves the scene; one with an end plays on without the effect. Then it is released.</summary>
    public unsafe void ReleaseSound()
    {
        if (Sound == null) return;
        if (Sound->Vt->GetLoopCount(Sound) == 0)
        {
            var placed = (EnbSoundSceneObj*)Sound->Base.Vt->AsSound3D(&Sound->Base);
            if (placed == null) Sound->Vt->Stop(Sound, true);
            else
            {
                SetPlace(placed);
                placed->Vt->RemoveFromScene(placed);
            }
        }
        EnbNext.RetailMath.EnbHeapRefCountClass.ReleaseRef(&Sound->Base.Counted);
        Sound = null;
    }

    /// <summary>vt+0x18: what the effect does when it enters its scene (006E74B0 calls it after a new scene in state 1).
    /// The base vtable 00B0002C's slot (thunk 00407086 -&gt; 006E68A0) is a bare RET: nothing.</summary>
    protected internal virtual void Activate() { }

    /// <summary>vt+0x1C: the per-frame update. The base vtable 00B0002C's slot (thunk 00402BFD -&gt; 006E68C0) is a bare
    /// RET: nothing.</summary>
    protected internal virtual void Update() { }

    /// <summary>vt+0xC 006E6F10(duration) (thiscall, RET 4; the slot of 00B0009C, 00B00284 and the source-object vtables): no
    /// cycle (+0x2C) or a duration of -1 -&gt; +0x28 = duration; 0 -&gt; the cycle; else (duration / cycle) * cycle, plus the
    /// cycle when that is below the duration. Then a first child (+0x5C) with +0x7C bit 5 (PassDurationToStartLink) gets its
    /// vt+0xC with the same duration.</summary>
    public virtual void SetDuration(uint duration)
    {
        uint cycle = CycleTime;
        if (cycle == 0 || duration == 0xFFFFFFFFu) Duration = duration;
        else if (duration == 0) Duration = cycle;
        else
        {
            uint whole = duration / cycle * cycle;
            Duration = whole;
            if (whole < duration) Duration = unchecked(whole + cycle);
        }
        if (StartChild is { } child && ((Flags >> 5) & 1) != 0)
            child.SetDuration(duration);
    }

    /// <summary>vt+0x20: what the effect does when it leaves its scene (006E74B0 calls it before a new scene in state 1).
    /// The base vtable 00B0002C's slot (also 00B00060's, 00B0009C's and 00B000F0's) is 006E68E0 (thunk 00408DA0): a bare
    /// RET.</summary>
    protected internal virtual void Deactivate()
    {
    }

    /// <summary>006E74B0(scene) (thiscall, RET 4; thunk 0040BF50), in the asm order: the same scene as +0x4C -> nothing.
    /// State 1 (+0x7C &amp; 3): vt+0x20, the new scene +4 + 1, the old one +4 - 1 (vt+0 at 0), +0x4C = the new one, vt+0x18.
    /// Any other state: the same without vt+0x20 / vt+0x18.</summary>
    public void SetScene(IEnbSceneClass? scene)
    {
        if (ReferenceEquals(scene, Scene)) return;
        if ((Flags & 3) == 1)
        {
            Deactivate();
            scene?.AddRef();
            Scene?.ReleaseRef();
            Scene = scene;
            Activate();
            return;
        }
        scene?.AddRef();
        Scene?.ReleaseRef();
        Scene = scene;
    }

    /// <summary>006E6ED0(camera) (thiscall, RET 4; thunk 0040AAB5): the new camera +4 + 1, the old one +4 - 1 (vt+0 at 0),
    /// +0x50 = the new one. No test for the same object, as retail.</summary>
    public void SetCamera(EnbRefCountClass? camera)
    {
        camera?.AddRef();
        Camera?.ReleaseRef();
        Camera = camera;
    }

    /// <summary>MarkEffectTreeForRemoval 006E6E30 (fastcall; thunk 0040F20E), for this node and each next sibling in turn:
    /// elapsed = client +0x10BC - +0x24 (unsigned). Below 0x80000000: no cycle (+0x2C 0) or elapsed 0xFFFFFFFF -> +0x28 =
    /// elapsed; elapsed 0 -> +0x28 = the cycle; else +0x28 = (elapsed / cycle) * cycle, plus the cycle when that is below
    /// elapsed. From 0x80000000: +0x28 = the cycle (0 without one). Then +0x7C |= 4 and a first child is marked the same
    /// way (recursively). The client is read without a test.</summary>
    public void MarkTreeForRemoval()
    {
        EnbEffectBase? node = this;
        do
        {
            var client = node.Client!;
            uint elapsed = unchecked(client.Time10BC - node.StartTime);
            if (elapsed < 0x80000000u)
            {
                uint cycle = node.CycleTime;
                if (cycle == 0 || elapsed == 0xFFFFFFFFu) node.Duration = elapsed;
                else if (elapsed == 0) node.Duration = cycle;
                else
                {
                    uint whole = elapsed / cycle * cycle;
                    node.Duration = whole;
                    if (whole < elapsed) node.Duration = unchecked(whole + cycle);
                }
            }
            else if (node.CycleTime == 0) node.Duration = 0;
            else node.Duration = node.CycleTime;
            node.Flags |= 4;
            node.StartChild?.MarkTreeForRemoval();
            node = node.NextSibling;
        } while (node is not null);
    }
}
