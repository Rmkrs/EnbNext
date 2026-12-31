namespace EnbNext.RetailRender;

/// <summary>DynamicVectorClass&lt;T&gt; of references to managed objects, its block a managed array (plain data:
/// EnbHeapDynamicVector). WW3D DynamicVectorClass&lt;T&gt; over VectorClass&lt;T&gt; (+0 the vtable, +4 Vector, +8 VectorMax, +0xC IsValid,
/// +0xD IsAllocated, +0x10 ActiveCount, +0x14 GrowthStep), as the curve keys (vtable 00B0C6B8: vt+8 008D4F90, vt+0xC
/// 008D4C90) and the Hermite tangents (vtable 00B00528: vt+8 006F23A0 over 006F2120, vt+0xC 006F1FD0) use it. The
/// block is retail's own heap block (AllocateMemory of n elements), made only when the vector grows.</summary>
public class EnbDynamicVectorClass<T>
{
    /// <summary>+4: the block (null until the first Resize).</summary>
    public T[]? Vector;
    /// <summary>+8.</summary>
    public int VectorMax;
    /// <summary>+0xC: 1 from the constructor.</summary>
    public bool IsValid = true;
    /// <summary>+0xD: the block is the vector's own (freed on the next resize or clear).</summary>
    public bool IsAllocated;
    /// <summary>+0x10.</summary>
    public int ActiveCount;
    /// <summary>+0x14: 10 from the constructor.</summary>
    public int GrowthStep = 10;

    /// <summary>The empty vector: no block, size 0, valid, not owned, count 0, step 10.</summary>
    public EnbDynamicVectorClass() { }

    /// <summary>ActiveCount (+0x10).</summary>
    public int Count => ActiveCount;

    /// <summary>0049E890(this, size) (thiscall): +4 = 0, +8 = size, +0xC = 1, +0xD = 0; a nonzero size: a block of size
    /// made (AllocateMemory(size * 4)), +0xD = 1; +0x14 = 10, +0x10 = 0; then the growth step = size / 4 (rounded toward
    /// zero), 2 when below 2, 0x10 when above 0x10.</summary>
    public static EnbDynamicVectorClass<T> Sized(int size)
    {
        var v = new EnbDynamicVectorClass<T> { Vector = null, VectorMax = size, IsValid = true, IsAllocated = false };
        if (size != 0)
        {
            v.Vector = new T[size];
            v.IsAllocated = true;
        }
        v.GrowthStep = 10;
        v.ActiveCount = 0;
        int step = size / 4;
        if (step < 2) v.GrowthStep = 2;
        else v.GrowthStep = step > 0x10 ? 0x10 : step;
        return v;
    }

    /// <summary>vt+0x10 ID(&amp;value) (0049EE30): the first index below ActiveCount whose slot equals the value, else
    /// -1.</summary>
    public int Id(T value)
    {
        for (int i = 0; i < ActiveCount; i++)
            if (EqualityComparer<T>.Default.Equals(Vector![i], value)) return i;
        return -1;
    }

    /// <summary>The delete the observers inline (0053B310 / 0053B380): ID of the value; not -1 and below
    /// ActiveCount: ActiveCount - 1 and the slots after it moved down one.</summary>
    public void DeleteValue(T value)
    {
        int i = Id(value);
        if (i == -1 || i >= ActiveCount) return;
        ActiveCount--;
        while (i < ActiveCount)
        {
            i++;
            Vector![i - 1] = Vector[i];
        }
    }

    /// <summary>The delete by index, inline in 0098E0F0 and others: an index below ActiveCount: ActiveCount - 1 and the
    /// slots after it moved down one; the slot past the new count keeps its value.</summary>
    public void DeleteAt(int index)
    {
        if (index >= ActiveCount) return;
        ActiveCount--;
        while (index < ActiveCount)
        {
            index++;
            Vector![index - 1] = Vector[index];
        }
    }

    /// <summary>vt+0xC, then vt+8 with the size the vector had: an empty vector with a new block of its old size (inline in
    /// 0098CDD0, 00990740, 009902E0, 00991AB0 and 00991F50).</summary>
    public void ClearToSize()
    {
        int size = VectorMax;
        Clear();
        Resize(size);
    }

    /// <summary>The slot at i of the block (+4 data [i], retail's unchecked read): a slot of the spare capacity reads
    /// what was stored there, 0 when never written; no block (VectorMax 0) is retail's null read.</summary>
    public ref T this[int i] => ref Vector![i];

    /// <summary>The add 007B45D0 (and its inline copies, e.g. 00951D50 / 009BD480): full (VectorMax not above
    /// ActiveCount): only an own block or none (IsAllocated or VectorMax 0) with GrowthStep above 0 grows, through vt+8
    /// Resize(GrowthStep + VectorMax, 0); otherwise, or when that fails, false and nothing stored. Then slot ActiveCount
    /// = value, ActiveCount + 1, true.</summary>
    public bool Add(T value)
    {
        if (VectorMax <= ActiveCount)
        {
            if ((!IsAllocated && VectorMax != 0) || GrowthStep < 1) return false;
            if (!Resize(GrowthStep + VectorMax)) return false;
        }
        Vector![ActiveCount++] = value;
        return true;
    }

    /// <summary>The active slots 0..ActiveCount-1 in order (walked by value; no allocation in foreach).</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>Walks the active slots.</summary>
    public struct Enumerator
    {
        private readonly EnbDynamicVectorClass<T> _vector;
        private int _index;
        internal Enumerator(EnbDynamicVectorClass<T> vector) { _vector = vector; _index = -1; }
        public readonly T Current => _vector.Vector![_index];
        public bool MoveNext() => ++_index < _vector.ActiveCount;
        public void Reset() => _index = -1;
        public readonly void Dispose() { }
    }

    /// <summary>vt+8 Resize(n, 0) (008D4F90; 006F23A0 over 006F2120 for the tangents, the same steps): n 0 -&gt; vt+0xC (Clear). Else
    /// IsValid cleared, a block of n made (a negative n asks AllocateMemory for more than the 32-bit heap holds, which gives 0: IsValid set
    /// again and false, ActiveCount left), IsValid set; with an old block its first min(n, VectorMax) entries copied and, when it was the
    /// vector's own, dropped; Vector the block, VectorMax n, IsAllocated set. Then ActiveCount clamped to VectorMax. True. Render2DClass's
    /// 2-, 4- and 8-byte forms 00973F70 (vtable 00B125C8), 0095B430 (00B11D54) and 00974090 take the same steps (only the element size and
    /// copy width differ).</summary> <summary>The VectorClass destructor part 008D3C40 / 006F1250 / 006F2490 inline: the vector freed and 0
    /// when set and owned (+0x19 / +0xD), the owned flag 0, VectorMax 0; ActiveCount is not touched.</summary>
    public void VectorDestruct()
    {
        if (Vector is not null && IsAllocated) Vector = null;
        IsAllocated = false;
        VectorMax = 0;
    }

    public bool Resize(int n)
    {
        if (n == 0)
        {
            Clear();
        }
        else
        {
            IsValid = false;
            if (n < 0)
            {
                IsValid = true;
                return false;
            }
            var block = new T[n];
            IsValid = true;
            if (Vector is not null)
            {
                int keep = n < VectorMax ? n : VectorMax;
                if (keep > 0) Array.Copy(Vector, block, keep);
                if (IsAllocated) Vector = null;
            }
            Vector = block;
            VectorMax = n;
            IsAllocated = true;
        }
        if (VectorMax < ActiveCount) ActiveCount = VectorMax;
        return true;
    }

    /// <summary>vt+0xC Clear (008D4C90 / 006F1FD0): ActiveCount 0; an own block dropped (Vector null); IsAllocated
    /// cleared; VectorMax 0. A block the vector does not own stays in Vector.</summary>
    public void Clear()
    {
        ActiveCount = 0;
        if (Vector is not null && IsAllocated) Vector = null;
        IsAllocated = false;
        VectorMax = 0;
    }

    /// <summary>The assignment inline in 00990450 / 00990740 (the caller tests for itself first): vt+0xC; VectorMax the
    /// source's; 0: no block and not owned; else a new own block with every slot of the source's block, the spare ones
    /// too; then ActiveCount and GrowthStep the source's.</summary>
    public void Assign(EnbDynamicVectorClass<T> source)
    {
        Clear();
        VectorMax = source.VectorMax;
        if (VectorMax == 0)
        {
            Vector = null;
            IsAllocated = false;
        }
        else
        {
            Vector = new T[VectorMax];
            IsAllocated = true;
            Array.Copy(source.Vector!, Vector, VectorMax);
        }
        ActiveCount = source.ActiveCount;
        GrowthStep = source.GrowthStep;
    }

    /// <summary>The insert step 008D3E40 / 008D6400 run inline: index below 0 or above ActiveCount -&gt; false. Full
    /// (VectorMax not above ActiveCount): a block it does not own (VectorMax not 0) or GrowthStep below 1 -&gt; false;
    /// vt+8 Resize(GrowthStep + VectorMax) false -&gt; false. Entries index..ActiveCount-1 moved up one (memmove); slot index
    /// = value; ActiveCount + 1. True.</summary>
    public bool Insert(int index, in T value)
    {
        if (index < 0 || ActiveCount < index) return false;
        if (VectorMax <= ActiveCount)
        {
            if (!IsAllocated && VectorMax != 0) return false;
            if (GrowthStep < 1) return false;
            if (!Resize(GrowthStep + VectorMax)) return false;
        }
        if (index < ActiveCount) Array.Copy(Vector!, index, Vector!, index + 1, ActiveCount - index);
        Vector![index] = value;
        ActiveCount++;
        return true;
    }
}
