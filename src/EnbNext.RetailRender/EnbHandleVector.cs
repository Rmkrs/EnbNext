using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>DynamicVectorClass&lt;T*&gt; (+4 the block, +8 VectorMax, +0x10 ActiveCount, +0x14 GrowthStep) of pointers retail does not count, for a
/// list that grows with what is loaded: the prototypes of the asset manager (vtable 00B10B3C, data +0x20). The steps are those of
/// <see cref="EnbDynamicVectorClass{T}"/>; the block is native, with one GC handle for each entry, made when it is added and freed when it is taken
/// out or the vector is cleared. A slot past the count is empty; retail leaves the pointer there and nothing reads it.
/// <para>Neither the block nor the handles are among those of retail's heap and of EnbManagedHandles: a manager that nobody destroyed gives them back in
/// its finalizer, at any time, and the counts of those two are compared by tests. The ordinary way is Clear.</para></summary>
public sealed unsafe class EnbHandleVector<T> where T : class
{
    private nint* _block;

    /// <summary>+8.</summary>
    public int VectorMax { get; private set; }
    /// <summary>+0x10.</summary>
    public int Count { get; private set; }
    /// <summary>+0x14: 10 from the constructor.</summary>
    public int GrowthStep = 10;

    ~EnbHandleVector() => Clear();

    /// <summary>The entry at i; none in an empty slot.</summary>
    public T? this[int i]
    {
        get
        {
            if ((uint)i >= (uint)VectorMax) throw new ArgumentOutOfRangeException(nameof(i)); // retail reads behind the block
            return _block[i] == 0 ? null : (T?)GCHandle.FromIntPtr(_block[i]).Target;
        }
    }

    /// <summary>vt+8 Resize(n): below 0 false; else a block of n with the entries that have room, those that have none given back.</summary>
    public bool Resize(int n)
    {
        if (n < 0) return false;
        var block = (nint*)NativeMemory.AllocZeroed((nuint)n, (nuint)sizeof(nint));
        for (int i = 0; i < Count; i++)
            if (i < n) block[i] = _block[i];
            else Drop(i);
        NativeMemory.Free(_block);
        _block = block;
        VectorMax = n;
        Count = Math.Min(Count, n);
        return true;
    }

    /// <summary>The add 007B45D0: full, it grows by the step; false and nothing kept when that is below 1.</summary>
    public bool Add(T value)
    {
        if (VectorMax <= Count && (GrowthStep < 1 || !Resize(GrowthStep + VectorMax))) return false;
        _block[Count++] = GCHandle.ToIntPtr(GCHandle.Alloc(value));
        return true;
    }

    /// <summary>The delete by index: the entries after it move down one.</summary>
    public void DeleteAt(int index)
    {
        if ((uint)index >= (uint)Count) return;
        Drop(index);
        Count--;
        new Span<nint>(_block + index + 1, Count - index).CopyTo(new Span<nint>(_block + index, Count - index));
        _block[Count] = 0;
    }

    /// <summary>vt+0x10 ID and the delete: the first entry that is this object.</summary>
    public void DeleteValue(T value)
    {
        for (int i = 0; i < Count; i++)
            if (ReferenceEquals(this[i], value))
            {
                DeleteAt(i);
                return;
            }
    }

    /// <summary>vt+0xC: no entries, no block.</summary>
    public void Clear()
    {
        for (int i = 0; i < Count; i++) Drop(i);
        NativeMemory.Free(_block);
        _block = null;
        Count = 0;
        VectorMax = 0;
    }

    private void Drop(int i)
    {
        if (_block[i] != 0) GCHandle.FromIntPtr(_block[i]).Free();
        _block[i] = 0;
    }

    /// <summary>The entries in order.</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>Walks the entries.</summary>
    public struct Enumerator(EnbHandleVector<T> vector)
    {
        private int _index = -1;
        public readonly T Current => vector[_index]!;
        public bool MoveNext() => ++_index < vector.Count;
    }
}
