using System.Runtime.CompilerServices;

namespace EnbNext.RetailMath;

/// <summary>A node of <see cref="EnbHeapStringMap{T}"/>: +0x00 the next in the bucket, +0x04 the name, +0x14 the value.</summary>
public unsafe struct EnbHeapStringMapNode<T> where T : unmanaged
{
    public EnbHeapStringMapNode<T>* Next;
    public EnbHeapString Name;
    public T Value;
}

/// <summary>The hash map by std::string that retail's files have each for their own values (0x18 bytes; the gutter colours: 0070D150 looks up, 0070D6D0
/// finds or adds, 0070D860 grows, 0070D280 the bucket). The hash is 0042DB00, the capitals count. Nodes and buckets are on the retail heap; a new node stands
/// first in its bucket. A map is never copied.</summary>
public unsafe struct EnbHeapStringMap<T> where T : unmanaged
{
    /// <summary>+0x08 .. +0x10, a vector.</summary>
    private EnbHeapStringMapNode<T>** _buckets;
    private int _bucketCount;

    /// <summary>+0x14: the entries.</summary>
    public int Count { get; private set; }

    /// <summary>The buckets now.</summary>
    public readonly int Buckets => _bucketCount;

    // The STL's bucket counts.
    private static ReadOnlySpan<uint> Primes =>
    [
        53, 97, 193, 389, 769, 1543, 3079, 6151, 12289, 24593, 49157, 98317, 196613, 393241, 786433, 1572869, 3145739, 6291469, 12582917, 25165843, 50331653,
        100663319, 201326611, 402653189, 805306457, 1610612741, 3221225473, 4294967291,
    ];

    /// <summary>The first of them from <paramref name="count"/> on; <see cref="EnbHeapIntHashMap{T}"/> has the same.</summary>
    internal static int PrimeFor(uint count)
    {
        foreach (uint prime in Primes)
            if (prime >= count) return (int)prime;
        return (int)Primes[^1];
    }

    private static EnbHeapStringMapNode<T>** NewBuckets(int count)
    {
        var buckets = (EnbHeapStringMapNode<T>**)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(void*)));
        new Span<nint>(buckets, count).Clear();
        return buckets;
    }

    /// <summary>An empty map: 193 buckets, the first of the counts from 100 on.</summary>
    public void Construct()
    {
        _bucketCount = PrimeFor(100);
        _buckets = NewBuckets(_bucketCount);
        Count = 0;
    }

    /// <summary>A map that lives as long as the program, for a static field.</summary>
    public static EnbHeapStringMap<T>* NewStatic(Type owner)
    {
        var map = (EnbHeapStringMap<T>*)RuntimeHelpers.AllocateTypeAssociatedMemory(owner, sizeof(EnbHeapStringMap<T>));
        map->Construct();
        return map;
    }

    private static uint BucketOf(EnbHeapString* name, int count) => (uint)name->HashTimesFive() % (uint)count;

    /// <summary>0070D150: the value of the name, or null.</summary>
    public readonly T* Find(EnbHeapString* name)
    {
        for (var node = _buckets[BucketOf(name, _bucketCount)]; node != null; node = node->Next)
            if (node->Name.Compare(in *name) == 0) return &node->Value;
        return null;
    }

    /// <summary>The value of a name given as text; it lies in a string of its own for the look-up, as retail's callers make one.</summary>
    public readonly T* Find(ReadOnlySpan<byte> text)
    {
        EnbHeapString name = default;
        name.Construct();
        fixed (byte* bytes = text) name.Assign(bytes, (uint)text.Length);
        T* value = Find(&name);
        name.Destruct();
        return value;
    }

    /// <summary>0070D6D0: the value of the name; when there is none, a new one, all 0. The map grows before it looks (0070D860).</summary>
    public T* FindOrAdd(EnbHeapString* name)
    {
        Grow(Count + 1);
        uint bucket = BucketOf(name, _bucketCount);
        for (var node = _buckets[bucket]; node != null; node = node->Next)
            if (node->Name.Compare(in *name) == 0) return &node->Value;
        var added = EnbRetailHeap.AllocateMemory<EnbHeapStringMapNode<T>>();
        added->Name.ConstructCopy(in *name);
        added->Value = default;
        added->Next = _buckets[bucket];
        _buckets[bucket] = added;
        Count++;
        return &added->Value;
    }

    /// <summary>As <see cref="Find(ReadOnlySpan{byte})"/>.</summary>
    public T* FindOrAdd(ReadOnlySpan<byte> text)
    {
        EnbHeapString name = default;
        name.Construct();
        fixed (byte* bytes = text) name.Assign(bytes, (uint)text.Length);
        T* value = FindOrAdd(&name);
        name.Destruct();
        return value;
    }

    /// <summary>begin() (007FA6D0 for the options): the first node of the first bucket that has one; null without any.</summary>
    public readonly EnbHeapStringMapNode<T>* First() => FirstFrom(0);

    /// <summary>The iterator's step: the next node of the bucket, else of the next one that has any.</summary>
    public readonly EnbHeapStringMapNode<T>* Next(EnbHeapStringMapNode<T>* node)
        => node->Next != null ? node->Next : FirstFrom(BucketOf(&node->Name, _bucketCount) + 1);

    private readonly EnbHeapStringMapNode<T>* FirstFrom(uint bucket)
    {
        for (; bucket < (uint)_bucketCount; bucket++)
            if (_buckets[bucket] != null) return _buckets[bucket];
        return null;
    }

    // 0070D860: more entries than buckets: the next count, and every node into its new bucket, a bucket's first node first.
    private void Grow(int count)
    {
        if (count <= _bucketCount) return;
        int room = PrimeFor((uint)count);
        if (room <= _bucketCount) return;
        var buckets = NewBuckets(room);
        for (int i = 0; i < _bucketCount; i++)
        {
            while (_buckets[i] != null)
            {
                var node = _buckets[i];
                _buckets[i] = node->Next;
                uint to = BucketOf(&node->Name, room);
                node->Next = buckets[to];
                buckets[to] = node;
            }
        }
        EnbRetailHeap.FreeMemory(_buckets);
        _buckets = buckets;
        _bucketCount = room;
    }

    /// <summary>0070AD70: all nodes let go, bucket by bucket; the buckets stay. <paramref name="destruct"/> ends a value that owns something.</summary>
    public void Clear(delegate*<T*, void> destruct = null)
    {
        for (int i = 0; i < _bucketCount; i++)
        {
            for (var node = _buckets[i]; node != null;)
            {
                var next = node->Next;
                if (destruct != null) destruct(&node->Value);
                node->Name.Destruct();
                EnbRetailHeap.FreeMemory(node);
                node = next;
            }
            _buckets[i] = null;
        }
        Count = 0;
    }

    /// <summary>The destructor: the nodes and the buckets.</summary>
    public void Destruct(delegate*<T*, void> destruct = null)
    {
        Clear(destruct);
        EnbRetailHeap.FreeMemory(_buckets);
        _buckets = null;
        _bucketCount = 0;
    }
}
