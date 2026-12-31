using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>What a slot type of <see cref="EnbHeapSimpleDynVec{T}"/> does when a new block is made: retail's compiler runs the
/// slot type's constructor over the block after AllocateMemory.</summary>
public unsafe interface IEnbConstructedSlot<T> where T : unmanaged
{
    /// <summary>The constructor of one slot; what it leaves unset keeps the block's old bytes.</summary>
    static abstract void Construct(T* slot);
}

/// <summary>The shader word as a slot type: its constructor writes 0x8441B (the vectors 00B143A4 and 00B11AC8).</summary>
public static unsafe class EnbShaderSlot
{
    /// <summary>0x8441B.</summary>
    public const uint Default = 0x8441B;

    /// <summary>The constructor of one slot.</summary>
    public static void Construct(uint* slot) => *slot = Default;
}

/// <summary>SimpleDynVecClass&lt;T&gt; over plain data (0x10 bytes: vtable, +4 the block, +8 the capacity, +0xC the count) with its
/// block on the retail heap, as retail has it. The same three slots as <see cref="EnbSimpleDynVecClass{T}"/>: vt+0 the
/// destructor, vt+4 Resize, vt+8 Uninitialised_Grow. It lies inside its owner, so it is a struct (never copied with
/// <c>=</c>: use <c>ref var</c>); the owner frees it where retail's owner does. The Resize functions 0090F7B0, 0090FD50, 0090F240
/// and 00913BE0 (the primitive channels), 009637F0, 009638B0 and 00963A20 (the segment lines, the clip polygons, the decals' points),
/// 009B9300, 009B9540, 009B99D0, 009B9B70 (the decal meshes) and 009AEC60 (the shatter pieces) take the same steps; they differ in the
/// slot size and in the slot's constructor.</summary>
public unsafe struct EnbHeapSimpleDynVec<T> where T : unmanaged
{
    /// <summary>+4: null while there is no block.</summary>
    public T* Data;
    /// <summary>+8.</summary>
    public int Capacity;
    /// <summary>+0xC.</summary>
    public int Count;

    /// <summary>The slot at i (retail's unchecked read).</summary>
    public readonly ref T this[int i] => ref Data[i];

    /// <summary>The slots in use, to read them in one go.</summary>
    public readonly Span<T> Entries => new(Data, Count);

    /// <summary>vt+4 Resize(n): a size other than the capacity: below 1 the capacity 0 and the block freed; else a new block,
    /// its slots constructed (<paramref name="construct"/>, null for a type without a constructor), the first min(n, capacity)
    /// slots of the old block copied, the old block freed. Then a count above the capacity is cut to it. True.</summary>
    public bool Resize(int n, delegate*<T*, void> construct)
    {
        if (n != Capacity)
        {
            if (n < 1)
            {
                Capacity = 0;
                if (Data != null)
                {
                    EnbRetailHeap.FreeMemory(Data);
                    Data = null;
                }
            }
            else
            {
                T* block = (T*)EnbRetailHeap.AllocateMemory(checked((uint)n * (uint)sizeof(T)));
                if (construct != null)
                    for (int i = 0; i < n; i++) construct(block + i);
                if (Data != null)
                {
                    int keep = n < Capacity ? n : Capacity;
                    new ReadOnlySpan<T>(Data, keep).CopyTo(new Span<T>(block, keep));
                    EnbRetailHeap.FreeMemory(Data);
                }
                Capacity = n;
                Data = block;
            }
        }
        if (Capacity < Count) Count = Capacity;
        return true;
    }

    /// <summary>The add 00910390(value, 0), and inline with the growth 009104B0 / 00910550 / 00963CF0 / 00963DC0 / 00963E70: at
    /// capacity the new one is capacity + capacity / 4 (truncated toward zero), at least capacity + 4 (all read in the raw),
    /// through vt+4. Then the slot at the count is the value and the count goes up by one.</summary>
    public bool Add(in T value, delegate*<T*, void> construct) => Add(value, 0, construct);

    /// <summary>The append of the skin Add_Decal 009B8A10 with its growth 009BA220 / 009BA290 / 009BA2C0 / 009BA370 /
    /// 009BA4F0(minimum): as the add, the new capacity at least the minimum.</summary>
    public bool Add(in T value, int minimum, delegate*<T*, void> construct)
    {
        T kept = value;   // the value may lie in the block that goes
        if (Capacity <= Count && !Grow(minimum, construct)) return false;
        Data[Count++] = kept;
        return true;
    }

    /// <summary>The append with a minimum for a slot type without a constructor.</summary>
    public bool Add(in T value, int minimum) => Add(value, minimum, null);

    /// <summary>The growth alone (009AF0C0).</summary>
    public bool Grow(int minimum, delegate*<T*, void> construct)
    {
        int grown = Capacity / 4 + Capacity;
        if (grown <= Capacity + 4) grown = Capacity + 4;
        if (grown <= minimum) grown = minimum;
        return Resize(grown, construct);
    }

    /// <summary>The shrink 009BA250 / 009BA270 / 009BA440 (and Delete_Decal's inline copies): a count below the capacity
    /// / 4 (truncated toward zero) resizes to the count (vt+4).</summary>
    public bool Shrink(delegate*<T*, void> construct) => Count >= Capacity / 4 || Resize(Count, construct);

    /// <summary>The shrink for a slot type without a constructor.</summary>
    public bool Shrink() => Shrink(null);

    /// <summary>The memmove of Delete_Decal: count entries removed at start (only moved when start is below Count - count;
    /// signed), then Count - count.</summary>
    public void RemoveRange(int start, int count)
    {
        int behind = Count - (start + count);
        if (behind > 0) new ReadOnlySpan<T>(Data + start + count, behind).CopyTo(new Span<T>(Data + start, behind));
        Count -= count;
    }

    /// <summary>Resize for a slot type without a constructor.</summary>
    public bool Resize(int n) => Resize(n, null);

    /// <summary>The add for a slot type without a constructor.</summary>
    public bool Add(in T value) => Add(value, null);

    /// <summary>00910360 / 00910400 / 00910430(shrink): the count 0; with shrink set and capacity / 4 (truncated) above 0,
    /// vt+4(0), which frees the block.</summary>
    public void Reset(bool shrink)
    {
        Count = 0;
        if (shrink && 0 < Capacity / 4) Resize(0);
    }

    /// <summary>The destructor: the block freed and the capacity 0 (0090F5D0, 0090FC00, 0090F1F0). The count stays.</summary>
    public void Free()
    {
        if (Data != null)
        {
            EnbRetailHeap.FreeMemory(Data);
            Data = null;
        }
        Capacity = 0;
    }
}
