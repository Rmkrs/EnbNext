using System.Runtime.CompilerServices;

namespace EnbNext.RetailMath;

/// <summary>An array of plain values that one object owns: a block of the retail heap (AllocateMemory(count * size), FreeMemory), where retail keeps the pointer in the object and the
/// count beside it. A copy of this struct is a copy of the pointer. An index is tested against the length, which retail does not do; without a block the length is 0.</summary>
[CollectionBuilder(typeof(EnbHeapArray), nameof(EnbHeapArray.Create))]
public unsafe struct EnbHeapArray<T> where T : unmanaged
{
    private T* _data;
    private int _length;

    /// <summary>The pointer is null.</summary>
    public readonly bool IsNull => _data == null;
    public readonly int Length => _length;
    public readonly Span<T> Span => new(_data, _length);

    public readonly ref T this[int i] => ref this[(uint)i];

    public readonly ref T this[uint i]
    {
        get
        {
            if (i >= (uint)_length) throw new IndexOutOfRangeException();
            return ref _data[i];
        }
    }

    /// <summary>The old block freed and a new one, all 0 (retail leaves what the memory held).</summary>
    public void Make(int count)
    {
        uint bytes = checked((uint)count * (uint)sizeof(T));
        Free();
        _data = (T*)EnbRetailHeap.AllocateMemory(bytes);
        _length = count;
        Span.Clear();
    }

    public void Make(uint count) => Make(checked((int)count));

    /// <summary>A block of its own with the first count values of another.</summary>
    public void CopyFrom(EnbHeapArray<T> from, uint count)
    {
        var values = from.Span[..checked((int)count)];
        Make(count);
        values.CopyTo(Span);
    }

    /// <summary>A block with these values in the place of the old one.</summary>
    public void Assign(ReadOnlySpan<T> values)
    {
        Make(values.Length);
        values.CopyTo(Span);
    }

    public void Free()
    {
        if (_data != null) EnbRetailHeap.FreeMemory(_data);
        _data = null;
        _length = 0;
    }

    public readonly Span<T> AsSpan(int start) => Span[start..];
    public readonly T[] ToArray() => Span.ToArray();
    public readonly Span<T>.Enumerator GetEnumerator() => Span.GetEnumerator();
    public static implicit operator Span<T>(EnbHeapArray<T> array) => array.Span;
    public static implicit operator ReadOnlySpan<T>(EnbHeapArray<T> array) => array.Span;
}

/// <summary>Builds an array from its values.</summary>
public static class EnbHeapArray
{
    public static EnbHeapArray<T> Create<T>(ReadOnlySpan<T> values) where T : unmanaged
    {
        var array = new EnbHeapArray<T>();
        array.Make(values.Length);
        values.CopyTo(array.Span);
        return array;
    }
}
