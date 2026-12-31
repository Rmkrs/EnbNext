namespace EnbNext.RetailRender;

/// <summary>The MSVC 6 std::vector of references to managed objects, its storage a managed array (plain data:
/// EnbNext.RetailMath.EnbHeapVector): begin (+4), end (+8) and the end of the storage (+0xC). Insert(pos, n, value) is
/// _Insert_n as 0047DE10 (0x20-byte elements) and 0047E150 (16-bit elements) have it, and as 0047C6A0 inlines it for
/// one element at the end: with room (n not above capacity - count) in place; else new storage (AllocateMemory
/// 004E9CB0) of count + max(count, n) elements (n when there is no storage), the elements before pos, the n copies, the
/// elements from pos, the old storage freed (004E9D10). 0075E700 is the same _Insert_n for the 8-byte dazzle candidates
/// (operator new 0041066D, delete 00412B7A; 0075DEE0 calls it through 00413FA7 as Insert(end, 1, entry)): new storage
/// of count + max(count, n) (n without storage), so 1, 2, 4, 8, ...</summary>
public sealed class EnbStdVector<T>
{
    private T[]? _items;

    /// <summary>end - begin.</summary>
    public int Count { get; private set; }

    /// <summary>The storage's end - begin (0 without storage).</summary>
    public int Capacity => _items?.Length ?? 0;

    /// <summary>operator[]: begin[index] without a check, as retail's std::vector reads it (an index past end reads the
    /// storage; past the storage, the read faults).</summary>
    // Past the storage retail would read the adjacent heap bytes; no caller passes such an index.
    public T this[int index] => _items![index];

    public ReadOnlySpan<T> AsSpan() => _items is null ? [] : _items.AsSpan(0, Count);

    /// <summary>The destructor's _Tidy (as EffectBoneNameChainDtor 00418633 -> 00843DB0 runs it on a name vector): the
    /// elements destroyed, the storage freed, begin / end / the storage end 0.</summary>
    public void Tidy()
    {
        _items = null;
        Count = 0;
    }

    /// <summary>[begin, end) in place, for the algorithms retail runs on the vector's own storage (the dazzle sorts
    /// 0075EA60 / 0075EC20).</summary>
    public Span<T> AsWritableSpan() => _items is null ? [] : _items.AsSpan(0, Count);

    /// <summary>erase(first, last) as 0075DEE0 inlines it on the dazzle candidates: the elements from last copied down to
    /// first (0075E9F0), the tail destroyed (0075E6E0: nothing for plain entries), end = the copy's end; the storage is
    /// kept, so it only grows.</summary>
    public void Erase(int first, int last)
    {
        // No range check in retail's erase.
        if (first == last) return;
        Array.Copy(_items!, last, _items!, first, Count - last);
        Count -= last - first;
    }

    public void Insert(int pos, int n, T value)
    {
        // No range check in retail's _Insert_n.
        if (n <= Capacity - Count)
        {
            Array.Copy(_items!, pos, _items!, pos + n, Count - pos);
            _items.AsSpan(pos, n).Fill(value);
            Count += n;
            return;
        }
        int grow = _items is null || Count <= n ? n : Count;
        var items = new T[(_items is null ? 0 : Count) + grow];
        if (_items is not null)
        {
            Array.Copy(_items, 0, items, 0, pos);
            Array.Copy(_items, pos, items, pos + n, Count - pos);
        }
        items.AsSpan(pos, n).Fill(value);
        _items = items;
        Count += n;
    }

    /// <summary>insert(pos, value) as 0047D440 has it for the 16-byte std::string elements (copy 00433700, assign
    /// 0047EB50, copy back 0047ED00, uninitialised copy 0047E480 / 0047E4D0, destroy 00432C30, size 0047D640): with room
    /// the elements from pos moved up one and value put at pos; else new storage of count + max(count, 1) elements (1
    /// without storage) with the elements before pos, value, the rest; the result is pos (begin + pos in the new
    /// storage). MSVC 6 strings are reference-counted copy-on-write, so a copy is the same text: a C# string.</summary>
    public int Insert(int pos, T value)
    {
        Insert(pos, 1, value);
        return pos;
    }

    /// <summary>operator= as 00843E80 has it for the bone-name chain (16-byte shared strings): the same vector -&gt;
    /// nothing. More elements than the storage holds: the old ones destroyed (00433A10), the storage freed and new storage
    /// of exactly the source's count with the copies (0047E480). More than the count but room: the first count assigned
    /// (SharedStringAssignSubstring), the rest copied in (00433700). Otherwise the source's elements assigned and the tail
    /// destroyed. end = begin + the source's count; the storage is otherwise kept.</summary>
    public void Assign(EnbStdVector<T> source)
    {
        if (ReferenceEquals(this, source)) return;
        int n = source.Count;
        if (Count < n && Capacity < n)
        {
            var items = new T[n];
            Array.Copy(source._items!, items, n);
            _items = items;
            Count = n;
            return;
        }
        if (n != 0) Array.Copy(source._items!, 0, _items!, 0, n);
        if (Count > n) Array.Clear(_items!, n, Count - n);
        Count = n;
    }

    /// <summary>The copy constructor as 0077C8F0 inlines it for its dword vector (+0x2A4): storage of exactly the source's
    /// count (end - begin; 0 without storage, a negative count 0: AllocateMemory(0) still gives storage), the elements
    /// copied one by one (0078A890), end and the storage end at the copy's end.</summary>
    public static EnbStdVector<T> CopyOf(EnbStdVector<T> source)
    {
        var copy = new EnbStdVector<T> { _items = new T[source.Count] };
        source.AsSpan().CopyTo(copy._items);
        copy.Count = source.Count;
        return copy;
    }

    /// <summary>Insert(end, 1, value): every call 0047C6A0 makes.</summary>
    public void PushBack(T value) => Insert(Count, 1, value);
}
