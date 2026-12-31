using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sound effect object WWAudio's Create_Sound_Effect 009EFEC0 (on the audio manager DAT_00C404D8) hands
/// back, as the text sound list drives it through its vtable: the slots 006BD270 / 006BD420 / 006BD060 call. The object
/// is <see cref="EnbLibrarySound"/>.</summary>
public abstract class EnbAudioSoundEffect
{
    /// <summary>vt+0xF0(value) (006BD270 passes 0.5f).</summary>
    public abstract void VtF0(float value);
    /// <summary>vt+0xE4(value) (006BD270 passes 1).</summary>
    public abstract void VtE4(int value);
    /// <summary>vt+0xD4(value) (006BD270 passes the pair's +4 dword).</summary>
    public abstract void VtD4(float value);
    /// <summary>vt+0x94(value) (006BD270 passes 1).</summary>
    public abstract void Vt94(int value);
    /// <summary>vt+0xA0(value) (006BD420 / 006BD060 pass 1).</summary>
    public abstract void VtA0(int value);
    /// <summary>The reference count of the object's +0x10 part: +0x14 - 1, at 0 that part's vt[0].</summary>
    public abstract void ReleaseRef();
    /// <summary>The same count + 1 (+0x14, as the avatar object's copy 0077C8F0 does for its +0x2E8).</summary>
    public abstract void AddRef();
}

/// <summary>One 0x10-byte entry of the text sound list (AllocateMemory(0x10) in 006BD270; +0 is never written).</summary>
public sealed class EnbTextSoundEntry
{
    /// <summary>+4: the sound effect (null once released).</summary>
    public EnbAudioSoundEffect? Sound;
    /// <summary>+8: the milliseconds left (__ftol(the pair's +8 * 1000.0f)).</summary>
    public int Remaining;
    /// <summary>+0xC: timeGetTime() when last stamped.</summary>
    public uint Time;
}

/// <summary>The argument 006BD270 takes by value (0xC bytes on the caller's stack: a StringClass name, the dword +4 and
/// the float +8, as the style's pairs +0x68 / +0x74 / +0x80 lay them out); the callee frees the name (009CF4B0).</summary>
public struct EnbTextSoundArgument
{
    /// <summary>+0: the name.</summary>
    public EnbStringClass Name;
    /// <summary>+4 / +8.</summary>
    public float A, B;

    public EnbTextSoundArgument() => Name = new EnbStringClass();
}

/// <summary>DAT_00BE67B4: the interface text sounds (0x18 bytes, made in RunClient 00526DE0 at 00527478 with the
/// constructor 006BCFB0, destroyed at 005277BC with 006BD060). A DynamicVectorClass of entry pointers with its own vtable
/// 00AFEA18 (vt+8 Resize 006BD850 and vt+0x10 ID 006BD930, both the plain DynamicVectorClass steps). The text element
/// plays its style's pair sounds through it (006D60C0, 006CD180, 006CD6F0) and the glyph build 006D64C0 runs its
/// countdown 006BD420. Port only: nothing creates it yet.</summary>
public sealed class EnbTextSoundList
{
    /// <summary>DAT_00BE67B4.</summary>
    public static EnbTextSoundList? Instance;

    /// <summary>009EFEC0(DAT_00C404D8, name): WWAudio's Create_Sound_Effect; the bytes are the name's 0-terminated text.</summary>
    public static Func<ReadOnlySpan<byte>, EnbAudioSoundEffect?> CreateSoundEffect = EnbSoundLibraryCalls.CreateSoundEffect;

    /// <summary>timeGetTime (the import at 00C44340): milliseconds. Tests give another.</summary>
    public static Func<uint> TimeGetTime = EnbNext.RetailMath.EnbSystemTimer.TimeGetTime;

    /// <summary>00AE73B4: 1000.0f.</summary>
    private const float Thousand = 1000f;

    /// <summary>+4..+0x14: the vector (+4 Vector, +8 VectorMax, +0xC IsValid, +0xD IsAllocated, +0x10 ActiveCount,
    /// +0x14 GrowthStep).</summary>
    public readonly EnbDynamicVectorClass<EnbTextSoundEntry?> Entries = new();

    /// <summary>006BCFB0 (thunk 0040C027): +4 = 0, +8 = 0, +0xC = 1, +0xD = 0, the vtable 00AFEA18, +0x14 = 10, +0x10 =
    /// 0 (the vector's own defaults).</summary>
    public EnbTextSoundList()
    {
    }

    /// <summary>006BD270(argument by value) (thiscall, RET 0xC): with a non-empty name (REPNE SCASB): a 0x10 entry; +4
    /// = 009EFEC0(DAT_00C404D8, name); with a sound: its vt+0xF0(0.5f), vt+0xE4(1), vt+0xD4(+4 of the argument),
    /// vt+0x94(1); +8 = __ftol(B * 1000.0f) (FMUL 00AE73B4); B below 0.0f (FCOMP 00AE7244, unordered counting as
    /// below): the sound released (+0x10 count), +4 = 0 and the entry freed; else the entry appended (room: slot
    /// ActiveCount; full: with IsAllocated or VectorMax 0 and a GrowthStep above 0, vt+8 Resize(VectorMax + GrowthStep,
    /// 0) first, no room left -> not appended) and +0xC = timeGetTime either way. No sound: the entry freed. Last the
    /// argument's name freed (009CF4B0).</summary>
    public void Play(ref EnbTextSoundArgument argument)
    {
        ref var name = ref argument.Name;
        if (EnbStringClass.StrLen(name.Bytes) != 0)
        {
            var entry = new EnbTextSoundEntry();
            var sound = CreateSoundEffect(name.Bytes);
            entry.Sound = sound;
            if (sound != null)
            {
                sound.VtF0(0.5f);
                entry.Sound!.VtE4(1);
                entry.Sound!.VtD4(argument.A);
                entry.Sound!.Vt94(1);
                entry.Remaining = (int)EnbX87.Ftol(argument.B * Thousand);
                if (argument.B >= 0f)
                {
                    var v = Entries;
                    int max = v.VectorMax;
                    if (v.ActiveCount < max) v.Vector![v.ActiveCount++] = entry;
                    else if ((v.IsAllocated || max == 0) && v.GrowthStep > 0 && v.Resize(v.GrowthStep + max))
                        v.Vector![v.ActiveCount++] = entry;
                    entry.Time = TimeGetTime();
                }
                else
                {
                    entry.Sound!.ReleaseRef();
                    entry.Sound = null;
                }
            }
        }
        name.Free();
    }

    /// <summary>006BD420 (fastcall): from ActiveCount - 1 (read once) down to 0, each entry: now = timeGetTime, the
    /// elapsed now - +0xC, +0xC = now; +8 below 60000 loses the elapsed; +8 below 0: the sound (when set) gets
    /// vt+0xA0(1) and is released, +4 = 0; the entry's index (vt+0x10 ID) removed (ActiveCount - 1, the later entries
    /// moved down one) and the entry freed.</summary>
    public void Update()
    {
        var v = Entries;
        int i = v.ActiveCount;
        while (--i > -1)
        {
            var entry = v.Vector![i];
            if (entry == null) continue;
            uint now = TimeGetTime();
            uint then = entry.Time;
            entry.Time = now;
            if (entry.Remaining < 60000) entry.Remaining -= (int)(now - then);
            if (entry.Remaining < 0)
            {
                Drop(entry);
            }
        }
    }

    /// <summary>The destructor 006BD060 (thunk 0040E7FF): every entry from the last down stopped, released, removed and
    /// freed as in 006BD420 but without the time test; ActiveCount = 0; the base vtable 00AFEA34; an own block freed;
    /// IsAllocated 0; VectorMax 0.</summary>
    public void Destroy()
    {
        var v = Entries;
        int i = v.ActiveCount;
        while (--i > -1)
        {
            var entry = v.Vector![i];
            if (entry != null) Drop(entry);
        }
        v.ActiveCount = 0;
        v.VectorDestruct();
    }

    /// <summary>The shared tail of 006BD420 / 006BD060: the sound stopped (vt+0xA0(1)) and released, +4 = 0; vt+0x10
    /// ID(entry) (006BD930: the first slot below ActiveCount holding it, else -1); a found index below ActiveCount:
    /// ActiveCount - 1 and the entries above it moved down one; the entry freed.</summary>
    private void Drop(EnbTextSoundEntry entry)
    {
        var v = Entries;
        if (entry.Sound != null)
        {
            entry.Sound.VtA0(1);
            entry.Sound!.ReleaseRef();
            entry.Sound = null;
        }
        int index = -1;
        for (int k = 0; k < v.ActiveCount; k++)
        {
            if (ReferenceEquals(v.Vector![k], entry))
            {
                index = k;
                break;
            }
        }
        if (index != -1 && index < v.ActiveCount)
        {
            int count = --v.ActiveCount;
            while (index < count)
            {
                index++;
                v.Vector![index - 1] = v.Vector![index];
            }
        }
    }
}
