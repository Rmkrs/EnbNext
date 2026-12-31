namespace EnbNext.RetailMath;

/// <summary>A node of <see cref="EnbHeapIntHashMap{T}"/>: +0x00 the next in the bucket, +0x04 the number, +0x08 the value.</summary>
public unsafe struct EnbHeapIntHashMapNode<T> where T : unmanaged
{
    public EnbHeapIntHashMapNode<T>* Next;
    public uint Key;
    public T Value;
}

/// <summary>The STL's hash map by a number that retail's files have each for their own values (0x18 bytes; the data of a station has three: 0069A5D0, 0069A7D0 and 0069A9D0 grow, 00699090, 0069A300, 0069A430 and 00699330 find or add, 00699460,
/// 006995B0 and 006998A0 find). A number is its own hash. Nodes and buckets are on the retail heap; a new node stands first in its bucket. A map is never copied.</summary>
public unsafe struct EnbHeapIntHashMap<T> where T : unmanaged
{
    /// <summary>+0x08 .. +0x10, a vector.</summary>
    private EnbHeapIntHashMapNode<T>** _buckets;
    private uint _bucketCount;

    /// <summary>+0x14: the entries.</summary>
    public int Count { get; private set; }

    /// <summary>The buckets now.</summary>
    public readonly int Buckets => (int)_bucketCount;

    private static EnbHeapIntHashMapNode<T>** NewBuckets(uint count)
    {
        var buckets = (EnbHeapIntHashMapNode<T>**)EnbRetailHeap.AllocateMemory(count * (uint)sizeof(void*));
        new Span<nint>(buckets, (int)count).Clear();
        return buckets;
    }

    /// <summary>An empty map with the first of the STL's counts of buckets from <paramref name="room"/> on: 53 for 0, 193 for 100.</summary>
    public void Construct(uint room)
    {
        _bucketCount = (uint)EnbHeapStringMap<int>.PrimeFor(room);
        _buckets = NewBuckets(_bucketCount);
        Count = 0;
    }

    /// <summary>find: the value of the number, or null.</summary>
    public readonly T* Find(uint key)
    {
        for (var node = _buckets[key % _bucketCount]; node != null; node = node->Next)
            if (node->Key == key) return &node->Value;
        return null;
    }

    /// <summary>operator[]: the value of the number; when there is none, a new one, all 0. The map grows before it looks.</summary>
    public T* FindOrAdd(uint key)
    {
        Grow((uint)Count + 1);
        uint bucket = key % _bucketCount;
        for (var node = _buckets[bucket]; node != null; node = node->Next)
            if (node->Key == key) return &node->Value;
        var added = EnbRetailHeap.AllocateMemory<EnbHeapIntHashMapNode<T>>();
        added->Key = key;
        added->Value = default;
        added->Next = _buckets[bucket];
        _buckets[bucket] = added;
        Count++;
        return &added->Value;
    }

    /// <summary>begin() (006993F0, 00699540, 00699830): the first node of the first bucket that has one; null without any.</summary>
    public readonly EnbHeapIntHashMapNode<T>* First() => FirstFrom(0);

    /// <summary>The iterator's step: the next node of the bucket, else of the next one that has any.</summary>
    public readonly EnbHeapIntHashMapNode<T>* Next(EnbHeapIntHashMapNode<T>* node) => node->Next != null ? node->Next : FirstFrom(node->Key % _bucketCount + 1);

    private readonly EnbHeapIntHashMapNode<T>* FirstFrom(uint bucket)
    {
        for (; bucket < _bucketCount; bucket++)
            if (_buckets[bucket] != null) return _buckets[bucket];
        return null;
    }

    // 0069A5D0: more entries than buckets: the next count, and every node into its new bucket, a bucket's first node first.
    private void Grow(uint count)
    {
        if (count <= _bucketCount) return;
        uint room = (uint)EnbHeapStringMap<int>.PrimeFor(count);
        if (room <= _bucketCount) return;
        var buckets = NewBuckets(room);
        for (uint i = 0; i < _bucketCount; i++)
        {
            while (_buckets[i] != null)
            {
                var node = _buckets[i];
                _buckets[i] = node->Next;
                uint to = node->Key % room;
                node->Next = buckets[to];
                buckets[to] = node;
            }
        }
        EnbRetailHeap.FreeMemory(_buckets);
        _buckets = buckets;
        _bucketCount = room;
    }

    /// <summary>The destructor: the nodes and the buckets. What the values hold is the owner's.</summary>
    public void Destruct()
    {
        for (uint i = 0; i < _bucketCount; i++)
        {
            for (var node = _buckets[i]; node != null;)
            {
                var next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = next;
            }
        }
        EnbRetailHeap.FreeMemory(_buckets);
        _buckets = null;
        _bucketCount = 0;
        Count = 0;
    }
}
