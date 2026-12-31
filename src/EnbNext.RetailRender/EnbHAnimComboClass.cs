namespace EnbNext.RetailRender;

/// <summary>HAnimComboClass (0x18 bytes) is itself the DynamicVectorClass of entry pointers (00931630: no block, size 0, valid, not owned, count 0, growth step 10, vtable 00B10ED0 over the vector base 00B10EE8). The RSL
/// render object's +0xC4 is one, which 00462180 makes on the first anim state and adds the states' +0x2C combo data to
/// (00931D10).</summary>
public sealed class EnbHAnimComboClass
{
    /// <summary>The vector (+0x04 the block, +0x08 its size, +0x10 the count, +0x14 the step).</summary>
    public readonly EnbDynamicVectorClass<EnbHAnimComboEntry> Entries = new();
    /// <summary>+0x10.</summary>
    public int Count => Entries.Count;

    /// <summary>00931630: the empty vector.</summary>
    public EnbHAnimComboClass() { }

    /// <summary>00931660(count) (ConstructUiAnimationController in the database): the empty vector, sized to count through
    /// vt+8, then count times an entry of the pool 00C00708 made by 00931350(0) and added. An entry the vector refuses is
    /// lost, as in retail.</summary>
    public EnbHAnimComboClass(int count)
    {
        Entries.Resize(count);
        for (; count != 0; count--) Add(EnbHAnimComboEntryPool.Allocate(false));
    }

    /// <summary>00931C00(i): entry i's animation (**(+4)[i]).</summary>
    public EnbHAnimClass? GetAnim(int index) => Entries[index].Anim;
    /// <summary>00931BA0(i, animation) (RET 8; raw): entry i's animation: the new one counted, the old one released. No pivot map is made.</summary>
    public void SetAnim(int index, EnbHAnimClass? anim) => Entries[index].SetAnim(anim);
    /// <summary>00931C10(i, frame) (RET 8; decompile): entry i's frame, the old one its previous frame.</summary>
    public void SetFrame(int index, float frame)
    {
        var entry = Entries[index];
        entry.PrevFrame = entry.Frame;
        entry.Frame = frame;
    }
    /// <summary>00931C70(i, weight) (RET 8; decompile): entry i's weight.</summary>
    public void SetWeight(int index, float weight) => Entries[index].Weight = weight;
    /// <summary>00931C30(i): entry i's frame.</summary>
    public float GetFrame(int index) => Entries[index].Frame;
    /// <summary>00931C60(i): entry i's previous frame.</summary>
    public float GetPrevFrame(int index) => Entries[index].PrevFrame;
    /// <summary>00931C40(i, frame): entry i's previous frame set.</summary>
    public void SetPrevFrame(int index, float frame) => Entries[index].PrevFrame = frame;
    /// <summary>00931C90(i): entry i's weight.</summary>
    public float GetWeight(int index) => Entries[index].Weight;

    /// <summary>00931D10(entry): the vector's Add of the pointer. Full: only an own block or none, with a growth step
    /// above 0, grows (vt+8 = 00931F70, size + step); otherwise the entry is dropped without a word.</summary>
    public void Add(EnbHAnimComboEntry entry) => Entries.Add(entry);

    /// <summary>00931D60(entry): i = the vector's vt+0x10 (ID 00932020: the index of the pointer, -1 when absent); i not -1
    /// and below the count -&gt; the count - 1 and the pointers after i moved down one. The slot past the new count keeps
    /// its pointer.</summary>
    public void Delete(EnbHAnimComboEntry? entry) => Entries.DeleteValue(entry!);

    /// <summary>009318E0: from the last entry down, each one that is not shared (+0x14 == 0) has its animation released
    /// (+4 - 1) and then its pivot map (+0x1C - 1) and goes back to the 0x18 free list (C00708, count C00710 + 1, under
    /// the spin lock C00718); then the count (+0x10) = 0. Shared entries (the anim states' own +0x2C data) are only
    /// dropped from the vector. The block, its size and its pointers stay.</summary>
    public void ClearEntries()
    {
        for (int i = Entries.Count - 1; i >= 0; i--)
        {
            var entry = Entries[i];
            if (entry is null || entry.Shared) continue;
            entry.Release();
            EnbHAnimComboEntryPool.Free(entry);
        }
        Entries.ActiveCount = 0;
    }

    /// <summary>009317C0 (the destructor body): the loop of <see cref="ClearEntries"/>, count = 0, the vtable back to
    /// the vector base 00B10EE8, the pointer array freed when the vector allocated it (+0xD), +0xD = 0 and the size (+8) =
    /// 0. The caller frees the 0x18 object.</summary>
    public void Destroy()
    {
        ClearEntries();
        Entries.VectorDestruct();
    }

    /// <summary>00931970 (asm 00931970..00931B99): count 0 -> true. n = the smallest pivot count (vt+0x34) of the entries'
    /// animations (each read twice, as the asm calls it twice; 100000 left or no entries -> 0); every entry with a pivot
    /// map (+0x10) -> all mapped, none -> none mapped. None mapped: sum = 0.0f (00AE7244) + the weight (+0xC) of every
    /// entry with an animation, each FADD a float; sum == 0.0 (FCOM 00AF5D88, NaN too) or |(float)(sum - 1.0 (00AE9AA0))|
    /// not above 1e-4f (00AE7840) -> true; else s = 1.0f (00AE7240) / sum as a float and every such weight = weight * s.
    /// Mixed -> false. All mapped: for each pivot b from 1 below n: sum = weight * map[b] + sum over the entries with an
    /// animation, and with the same tests passed each such map (referenced + 1 around it) gets map[b] = s * map[b]. True.</summary>
    public bool Normalize()
    {
        int n = Entries.Count;
        if (n == 0) return true;
        bool allMapped = true;
        bool noneMapped = true;
        int pivots = 100000;
        for (int i = 0; i < n; i++)
        {
            if (pivots >= Entries[i].Anim!.GetNumPivots()) pivots = Entries[i].Anim!.GetNumPivots();
            bool mapped = !Entries[i].PivotMap.IsNull;
            allMapped &= mapped;
            noneMapped &= !mapped;
        }
        if (pivots == 100000) pivots = 0;
        if (noneMapped)
        {
            float sum = 0f;
            for (int i = 0; i < n; i++)
                if (Entries[i].Anim is not null) sum += Entries[i].Weight;
            if (!NeedsScale(sum)) return true;
            float scale = 1f / sum;
            for (int i = 0; i < n; i++)
            {
                var entry = Entries[i];
                if (entry.Anim is not null) entry.Weight = entry.Weight * scale;
            }
            return true;
        }
        if (!allMapped) return false;
        for (int b = 1; b < pivots; b++)
        {
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                var entry = Entries[i];
                if (entry.Anim is not null) sum = entry.Weight * entry.PivotMap.Weights[b] + sum;
            }
            if (!NeedsScale(sum)) continue;
            float scale = 1f / sum;
            for (int i = 0; i < n; i++)
            {
                var entry = Entries[i];
                if (entry.Anim is null) continue;
                var map = entry.PivotMap;
                map.AddRef();
                map.Weights[b] = scale * map.Weights[b];
                map.ReleaseRef();
            }
        }
        return true;
    }

    /// <summary>The two tests of 00931970: FCOM double 0.0 with C3 set (equal or unordered) skips; then FSUB double 1.0 at
    /// 24-bit precision stored as a float, its sign cleared, FCOMP 1e-4f with C0 or C3 (below, equal or unordered)
    /// skips.</summary>
    private static bool NeedsScale(float sum)
    {
        if (sum == 0f || float.IsNaN(sum)) return false;
        float distance = MathF.Abs(sum - 1f);
        return distance > BitConverter.UInt32BitsToSingle(0x38D1B717);
    }
}

/// <summary>HAnimComboDataClass (0x18): +0x00 the animation (a reference), +0x04 the frame, +0x08 the previous frame,
/// +0x0C the weight, +0x10 the pivot map (a reference, its count at map +0x1C), +0x14 the shared byte.</summary>
public sealed class EnbHAnimComboEntry
{
    public EnbHAnimClass? Anim;
    public float Frame, PrevFrame, Weight;
    public EnbPivotWeightMap PivotMap;
    /// <summary>+0x14.</summary>
    public bool Shared;
    /// <summary>+0 while the entry is on the free list 00C00708: the next free entry.</summary>
    internal EnbHAnimComboEntry? NextFree;

    public EnbHAnimComboEntry() { }

    /// <summary>00931350(shared): +0 / +4 / +8 / +0x10 = 0, +0xC = 1.0f, +0x14 = shared.</summary>
    public EnbHAnimComboEntry(bool shared) => Construct(shared);

    /// <summary>00931350 on an entry that exists (one of the pool 00C00708): every word written.</summary>
    internal void Construct(bool shared)
    {
        Anim = null;
        Frame = 0f;
        PrevFrame = 0f;
        PivotMap = default;
        Weight = 1f;
        Shared = shared;
    }

    /// <summary>009313B0(source): with a source, its animation (reference + 1, +4) and pivot map (reference + 1, +0x1C)
    /// taken, then its frame, previous frame and weight (the old ones are not released; +0x14 is kept). Without one: 0,
    /// 0, 0, 0 and weight 1.0f.</summary>
    public void Copy(EnbHAnimComboEntry? source)
    {
        if (source is not null)
        {
            if (source.Anim is not null) source.Anim.RefCount++;
            Anim = source.Anim;
            if (!source.PivotMap.IsNull) source.PivotMap.AddRef();
            PivotMap = source.PivotMap;
            Frame = source.Frame;
            PrevFrame = source.PrevFrame;
            Weight = source.Weight;
            return;
        }
        Anim = null;
        PivotMap = default;
        Frame = 0f;
        PrevFrame = 0f;
        Weight = 1f;
    }

    /// <summary>00931410 (the destructor): the animation released (+4 - 1; vt+0 at 0), then the pivot map (+0x1C - 1;
    /// its RefCountClass part's vt+0 at 0). Neither pointer is cleared.</summary>
    public void Release()
    {
        if (Anim is not null) Anim.ReleaseRef();
        if (!PivotMap.IsNull) PivotMap.ReleaseRef();
    }

    /// <summary>00931490(anim): the new one referenced (+4 + 1), the old one released, +0 = anim.</summary>
    public void SetAnim(EnbHAnimClass? anim)
    {
        if (anim is not null) anim.RefCount++;
        if (Anim is not null) Anim.ReleaseRef();
        Anim = anim;
    }

    /// <summary>009314F0: the pivot map released (+0x1C - 1); no animation -> +0x10 = 0. Else n = the animation's vt+0x34
    /// (its pivot count), a new 0x20 map (009320F0(0, 0), +0x14 = 10, +0x10 = 0, +0x1C = 1, vtables 00AE7F8C /
    /// 00AE7F80) to +0x10, resized to n (vt+8(n, 0)), and per pivot i Add 1.0f when the animation's vt+0x38(i)
    /// (Is_Node_Motion_Present) is true, else 0.0f.</summary>
    public void BuildDefaultPivotMap()
    {
        if (!PivotMap.IsNull) PivotMap.ReleaseRef();
        if (Anim is null)
        {
            PivotMap = default;
            return;
        }
        int count = Anim.GetNumPivots();
        var map = new EnbPivotWeightMap();
        PivotMap = map;
        map.Resize(count);
        for (int i = 0; i < count; i++)
            map.Add(Anim.IsNodeMotionPresent(i) ? 1f : 0f);
    }
}
