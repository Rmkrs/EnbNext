using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>DynamicVectorClass&lt;T*&gt; on the retail heap, of pointers the vector itself does not count, for a list that lives as long as one
/// call or its owner: its elements are <see cref="EnbManagedPointer"/>. The steps are those of <see cref="EnbHeapDynamicVector{T}"/>; Destruct gives the
/// handles back with the block. A field of its owner, never copied with <c>=</c>.</summary>
public unsafe struct EnbHeapPointerVector<T> where T : class
{
    private EnbHeapDynamicVector<EnbManagedPointer> _vector;

    /// <summary>A constructed vector (growth step 10).</summary>
    public static EnbHeapPointerVector<T> Empty => new() { _vector = EnbHeapDynamicVector<EnbManagedPointer>.Empty };

    /// <summary>+0x10.</summary>
    public readonly int Count => _vector.Count;
    /// <summary>+8.</summary>
    public readonly int VectorMax => _vector.VectorMax;

    /// <summary>The entry at i, tested against the count (retail reads on).</summary>
    public readonly T this[int i] => _vector.Entries[i].Get<T>()!;

    /// <summary>The add 007B45D0: to the end; false without room.</summary>
    public bool Add(T value)
    {
        if (!_vector.Next(out int at, null)) return false;
        _vector[at].Construct();
        _vector[at].Set(value);
        return true;
    }

    /// <summary>The destructor: the handles and the block given back; the objects keep their counts.</summary>
    public void Destruct()
    {
        foreach (ref var entry in _vector.Entries) entry.Clear();
        _vector.Clear();
    }
}
