using System.Runtime.CompilerServices;

namespace EnbNext.RetailMath;

/// <summary>WWLib's DynamicVectorClass of plain data as a part of an object (0x18 bytes: +0 vtable, +4 the elements, +8 the room,
/// +0xC valid, +0xD the elements are its own block, +0x10 the count, +0x14 the growth step), its block on the retail heap. Each element
/// type has its own vtable in retail, all with the same bodies, so the port calls them directly. The bodies read here: 00AEA50C (0048A3F0
/// Resize, 00489C00 Clear), 00AEA478 (0048A9E0, 0048AAC0 Add), 00B0C720, 0045CF20 (the weights of a pivot map), 008D4F90 and 008D4C90 (the
/// keys of a curve), 0047E9A0 over 0047E770 (points). A field of its owner: Construct where the owner's constructor runs, Destruct where its
/// destructor runs, and never <c>a = b</c>: both would own the block. A new place is not written, except by the element's constructor
/// where retail's compiler runs one over a new block (<c>construct</c>).</summary>
public unsafe struct EnbHeapDynamicVector<T> where T : unmanaged
{
    /// <summary>+4</summary>
    public T* Vector;
    /// <summary>+8</summary>
    public int VectorMax;
    /// <summary>+0xC</summary>
    public bool IsValid;
    /// <summary>+0xD</summary>
    public bool IsAllocated;
    /// <summary>+0x10</summary>
    public int ActiveCount;
    /// <summary>+0x14</summary>
    public int GrowthStep;

    /// <summary>A constructed vector, for a field of a managed object or a static.</summary>
    public static EnbHeapDynamicVector<T> Empty
    {
        get
        {
            EnbHeapDynamicVector<T> v = default;
            v.Construct();
            return v;
        }
    }

    /// <summary>The constructor with (0, null), inline everywhere: empty, valid, growth step 10.</summary>
    public void Construct()
    {
        Vector = null;
        VectorMax = 0;
        IsValid = true;
        IsAllocated = false;
        GrowthStep = 10;
        ActiveCount = 0;
    }

    /// <summary>+0x10.</summary>
    public readonly int Count => ActiveCount;

    /// <summary>The element at i, tested against the room (retail reads on).</summary>
    public readonly ref T this[int i] => ref All[i];

    /// <summary>The elements in use.</summary>
    public readonly Span<T> Entries => new(Vector, ActiveCount);

    /// <summary>The whole block.</summary>
    public readonly Span<T> All => new(Vector, VectorMax);

    /// <summary>VectorClass's destructor part (0048AC10, 0045B160, 008D3C40): its own block freed, the room 0; the count is left.</summary>
    public void Destruct()
    {
        if (Vector != null && IsAllocated)
        {
            EnbRetailHeap.FreeMemory(Vector);
            Vector = null;
        }
        IsAllocated = false;
        VectorMax = 0;
    }

    /// <summary>vt+0xC Clear (00489C00, 008D4C90): the count 0, then as the destructor.</summary>
    public void Clear()
    {
        ActiveCount = 0;
        Destruct();
    }

    /// <summary>vt+8 Resize (0048A3F0; the caller's array is null at every ported call): size 0 clears. A size below 0 cannot be made: false.
    /// Else a new block, the elements both have room for copied, the old block freed when it was its own; the count cut to the new
    /// room.</summary>
    public bool Resize(int size, delegate*<T*, void> construct)
    {
        if (size == 0) Clear();
        else
        {
            if (size < 0)
            {
                IsValid = true;
                return false;
            }
            var fresh = (T*)EnbRetailHeap.AllocateMemory(checked((uint)size * (uint)sizeof(T)));
            if (construct != null)
                for (int i = 0; i < size; i++) construct(fresh + i);
            IsValid = true;
            if (Vector != null)
            {
                int kept = size < VectorMax ? size : VectorMax;
                for (int i = 0; i < kept; i++) fresh[i] = Vector[i];
                if (IsAllocated)
                {
                    EnbRetailHeap.FreeMemory(Vector);
                    Vector = null;
                }
            }
            Vector = fresh;
            VectorMax = size;
            IsAllocated = true;
        }
        if (VectorMax < ActiveCount) ActiveCount = VectorMax;
        return true;
    }

    /// <summary>Resize for an element without a constructor.</summary>
    public bool Resize(int size) => Resize(size, null);

    // The room test Add and Insert have inline: a vector over a given array does not grow, nor one without a growth step.
    private bool HasRoom(delegate*<T*, void> construct)
    {
        if (ActiveCount < VectorMax) return true;
        if (!IsAllocated && VectorMax != 0) return false;
        return GrowthStep > 0 && Resize(GrowthStep + VectorMax, construct);
    }

    /// <summary>The place of the next element, the count one higher; false without room.</summary>
    public bool Next(out int index, delegate*<T*, void> construct)
    {
        index = -1;
        if (!HasRoom(construct)) return false;
        index = ActiveCount++;
        return true;
    }

    /// <summary>0048AAC0 Add: to the end; false without room.</summary>
    public bool Add(T value, delegate*<T*, void> construct)
    {
        if (!Next(out int index, construct)) return false;
        Vector[index] = value;
        return true;
    }

    /// <summary>Add for an element without a constructor.</summary>
    public bool Add(T value) => Add(value, null);

    /// <summary>The add step 00974050 / 009741E0 / 00974220: as <see cref="Next"/>, but a full vector over a given array grows too;
    /// -1 when it does not grow (retail's null, which its callers write through).</summary>
    public int UninitializedAdd()
    {
        if (VectorMax <= ActiveCount && (GrowthStep < 1 || !Resize(GrowthStep + VectorMax))) return -1;
        return ActiveCount++;
    }

    /// <summary>Insert (inline in 008D46F0 and 008D6900): an index outside 0..count does nothing.</summary>
    public bool Insert(int index, T value)
    {
        if (index < 0 || ActiveCount < index) return false;
        if (!HasRoom(null)) return false;
        if (index < ActiveCount)
            Buffer.MemoryCopy(Vector + index, Vector + index + 1, (long)(VectorMax - index - 1) * sizeof(T), (long)(ActiveCount - index) * sizeof(T));
        Vector[index] = value;
        ActiveCount++;
        return true;
    }

    /// <summary>Delete (inline in 008D47C0, 008D69C0, 00484810): the elements behind it move one down.</summary>
    public void Delete(int index)
    {
        if (index >= ActiveCount) return;
        ActiveCount--;
        for (int i = index; i < ActiveCount; i++) Vector[i] = Vector[i + 1];
    }

    /// <summary>The assignment (inline in 008D4560): room, elements and count of the other in a new block.</summary>
    public void Assign(ref EnbHeapDynamicVector<T> other)
    {
        if (!Unsafe.AreSame(ref this, ref other))
        {
            Clear();
            VectorMax = other.VectorMax;
            if (VectorMax == 0)
            {
                Vector = null;
                IsAllocated = false;
            }
            else
            {
                Vector = (T*)EnbRetailHeap.AllocateMemory(checked((uint)VectorMax * (uint)sizeof(T)));
                IsAllocated = true;
                for (int i = 0; i < VectorMax; i++) Vector[i] = other.Vector[i];
            }
        }
        ActiveCount = other.ActiveCount;
        GrowthStep = other.GrowthStep;
    }
}
