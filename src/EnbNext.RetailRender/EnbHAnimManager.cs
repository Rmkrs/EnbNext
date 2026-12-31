namespace EnbNext.RetailRender;

/// <summary>The hashable part kept in a HashTableClass: its vtable's vt+4 gives the key, the next dword is the next entry
/// in its bucket.</summary>
public interface IEnbHashable
{
    /// <summary>The dword after the hashable's vtable: the next entry in its bucket.</summary>
    IEnbHashable? NextInHash { get; set; }

    /// <summary>vt+0x04: the key the table hashes and compares.</summary>
    string GetKey();
}

/// <summary>HAnimClass (vtable 00B12074 at +0x08 as the hashable part): +0x04 the reference count (1 when made), +0x08 the
/// hashable's vtable (its vt+4 key is the animation's name, 00986F80 -> vt+8), +0x0C the next in its hash bucket, +0x10
/// the embedded-sound bone (-1 none).</summary>
public abstract class EnbHAnimClass : EnbRefCountClass, IEnbHashable
{
    /// <summary>+0x0C: the next in its hash bucket.</summary>
    public IEnbHashable? NextInHash { get; set; }
    /// <summary>+0x10: the embedded-sound bone index, -1 from every constructor.</summary>
    public int EmbeddedSoundBone = -1;

    /// <summary>vt+0x50 = 00987000: +0x10 &gt;= 0.</summary>
    public bool HasEmbeddedSounds() => EmbeddedSoundBone >= 0;
    /// <summary>vt+0x54 = 00987010: +0x10 = bone.</summary>
    public void SetEmbeddedSoundBone(int bone) => EmbeddedSoundBone = bone;
    /// <summary>vt+0x58 = 00987020: +0x10.</summary>
    public int GetEmbeddedSoundBone() => EmbeddedSoundBone;

    /// <summary>vt+0x08: the animation's name ("tree.anim").</summary>
    public abstract string GetName();

    /// <summary>The hashable's vt+4 (00986F80): the name (vt+0x08).</summary>
    public string GetKey() => GetName();

    /// <summary>The load its manager calls (009C2EF0, 009C3DC0, 00987CC0 by its kind): 0 loaded, else 1.</summary>
    public abstract int Load(EnbChunkLoadClass loader);

    /// <summary>vt+0x10: the frame count.</summary>
    public abstract int GetNumFrames();
    /// <summary>vt+0x14: the frame rate.</summary>
    public abstract float GetFrameRate();
    /// <summary>vt+0x1C Get_Translation(out, pivot, frame).</summary>
    public abstract System.Numerics.Vector3 GetTranslation(int pivot, float frame);
    /// <summary>vt+0x24 Get_Orientation(out, pivot, frame).</summary>
    public abstract System.Numerics.Quaternion GetOrientation(int pivot, float frame);
    /// <summary>vt+0x2C Get_Transform(out, pivot, frame).</summary>
    public abstract EnbMatrix3D GetTransform(int pivot, float frame);
    /// <summary>vt+0x30 Get_Visibility(pivot, frame).</summary>
    public abstract bool GetVisibility(int pivot, float frame);
    /// <summary>vt+0x34: the pivot count.</summary>
    public abstract int GetNumPivots();
    /// <summary>vt+0x38 Is_Node_Motion_Present(pivot).</summary>
    public abstract bool IsNodeMotionPresent(int pivot);
}

/// <summary>The 0x0C-byte missing-name entry made by 00964C70 (vtable 00B1206C): +0x04 the next in its bucket, +0x08 the
/// name (a CString); its key (vt+4, 00964D60) is +0x08.</summary>
public sealed class EnbMissingAnimName(string name) : IEnbHashable
{
    /// <summary>+0x04.</summary>
    public IEnbHashable? NextInHash { get; set; }

    /// <summary>+0x08.</summary>
    public string Name = name;

    /// <summary>vt+0x04 00964D60: +0x08.</summary>
    public string GetKey() => Name;
}

/// <summary>HashTableClass (0x08 bytes, 009E53F0(count)): +0x00 the bucket count, +0x04 the buckets (heads, chained
/// through the hashable's next).</summary>
public sealed class EnbHAnimHashTable
{
    /// <summary>+0x00.</summary>
    public int BucketCount;
    /// <summary>+0x04: all null from 009E53F0.</summary>
    public IEnbHashable?[] Buckets;

    /// <summary>009E53F0(count).</summary>
    public EnbHAnimHashTable(int count)
    {
        BucketCount = count;
        Buckets = new IEnbHashable?[count];
    }

    /// <summary>009E5520(name): the bucket of the name's CRC (009E53A0, seed 0) &amp; count - 1 walked; the first entry whose
    /// key (vt+4) equals the name (_stricmp 00A2A9A0), else null.</summary>
    public IEnbHashable? Find(ReadOnlySpan<char> name)
    {
        for (var entry = Buckets[EnbW3DAssetManager.HashName(name) & (uint)(BucketCount - 1)]; entry is not null; entry = entry.NextInHash)
            if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(entry.GetKey(), name)) return entry;
        return null;
    }

    /// <summary>009E5470(entry): at the head of the bucket of its key's CRC.</summary>
    public void Add(IEnbHashable entry)
    {
        uint bucket = EnbW3DAssetManager.HashName(entry.GetKey()) & (uint)(BucketCount - 1);
        entry.NextInHash = Buckets[bucket];
        Buckets[bucket] = entry;
    }
}

/// <summary>The asset manager's animation manager at +0x404C (00964810): +0x00 the loaded animations and +0x04 the names
/// Get_HAnim could not load, two hash tables of 0x800 buckets (009E53F0).</summary>
public sealed class EnbHAnimManager
{
    /// <summary>+0x00.</summary>
    public EnbHAnimHashTable Animations = new(0x800);
    /// <summary>+0x04.</summary>
    public EnbHAnimHashTable MissingNames = new(0x800);

    /// <summary>00964930(loader): 0x200 -> 00964A30 (a 0x54 HRawAnimClass), 0x280 -> 00964AE0 (a 0x58 HCompressedAnimClass),
    /// 0x2C0 -> 00964980 (a 0x70 HMorphAnimClass); any other chunk 0.</summary>
    public int Load(EnbChunkLoadClass loader) => loader.CurChunkId() switch
    {
        0x200 => Add(new EnbHRawAnimClass(), loader),
        0x280 => Add(new EnbHCompressedAnimClass(), loader),
        0x2C0 => Add(new EnbHMorphAnimClass(), loader),
        _ => 0,
    };

    /// <summary>00964BB0(name): the animation of that name in +0x00 (009E5520) with its reference + 1, else null.</summary>
    public EnbHAnimClass? Get(ReadOnlySpan<char> name)
    {
        if (Animations.Find(name) is not EnbHAnimClass anim) return null;
        anim.RefCount++;
        return anim;
    }

    /// <summary>00964DA0(name): whether +0x04 holds the name (009E5520).</summary>
    public bool IsMissing(ReadOnlySpan<char> name) => MissingNames.Find(name) is not null;

    /// <summary>00964BE0: an iterator (vtable 00B10BE8) over +0x00 (009E5590 begin: bucket 0 up to the first non-empty
    /// one, the entry and its next fetched; 009E5600 the step to the fetched next, else the next non-empty bucket); each
    /// animation released (+4 - 1, at 0 vt+0) before the step; then 009E5450 nulls every bucket of +0x00. The missing
    /// names (+0x04) stay.</summary>
    public void FreeAll()
    {
        var table = Animations;
        for (int b = 0; b < table.BucketCount; b++)
        {
            var entry = table.Buckets[b];
            while (entry is not null)
            {
                var next = entry.NextInHash;
                ((EnbHAnimClass)entry).ReleaseRef();
                entry = next;
            }
        }
        for (int b = 0; b < table.BucketCount; b++) table.Buckets[b] = null;
    }

    /// <summary>00964C70(name): a new missing-name entry (0x0C) of the name added to +0x04 (009E5470).</summary>
    public void AddMissing(ReadOnlySpan<char> name) => MissingNames.Add(new EnbMissingAnimName(name.ToString()));

    /// <summary>The shared body of 00964A30 / 00964AE0 / 00964980 for a made animation: its load (vt via the loader) failing
    /// releases it and returns 1; loaded, its name (vt+8) looked up (009E5520): not found -> reference + 1, added
    /// (009E5470), reference - 1, and 0; found -> released (reference - 1) and 1.</summary>
    private int Add(EnbHAnimClass anim, EnbChunkLoadClass loader)
    {
        int failed = 1;
        try { failed = anim.Load(loader); }
        finally { if (failed != 0) anim.ReleaseRef(); } // also when the file is refused, which is not in retail
        if (failed != 0) return 1;
        if (Animations.Find(anim.GetName()) is not null)
        {
            anim.ReleaseRef();
            return 1;
        }
        anim.RefCount++;
        Animations.Add(anim);
        anim.ReleaseRef();
        return 0;
    }
}
