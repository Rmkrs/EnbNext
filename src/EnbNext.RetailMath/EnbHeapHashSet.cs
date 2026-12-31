namespace EnbNext.RetailMath;

/// <summary>A node of <see cref="EnbHeapHashSet"/> (8 bytes in retail).</summary>
public unsafe struct EnbHeapHashSetNode
{
    /// <summary>+0: the next one of its bucket.</summary>
    public EnbHeapHashSetNode* Next;
    /// <summary>+4</summary>
    public uint Value;
}

/// <summary>The hash_set of numbers of STLport on the retail heap (0x18 bytes in retail; 006541F0..00654790, 00689550): each number once, in the bucket of its rest by the number of buckets, which is one of a
/// list of primes.</summary>
public unsafe struct EnbHeapHashSet
{
    // 00AFC91C, 00AF8ED0: 28 primes.
    private static ReadOnlySpan<uint> Primes =>
    [
        53, 97, 193, 389, 769, 1543, 3079, 6151, 12289, 24593, 49157, 98317, 196613, 393241, 786433, 1572869, 3145739, 6291469, 12582917, 25165843, 50331653, 100663319, 201326611, 402653189,
        805306457, 1610612741, 3221225473, 4294967291,
    ];

    /// <summary>+4: the buckets.</summary>
    public EnbHeapVector<nint> Buckets;
    /// <summary>+0x14: how many numbers there are.</summary>
    public int Count;

    private static uint BucketsFor(uint count)
    {
        foreach (uint prime in Primes)
            if (prime >= count) return prime;
        return Primes[^1];
    }

    /// <summary>For <paramref name="count"/> numbers, empty (inline in 00688410 with 100).</summary>
    public void Construct(uint count)
    {
        Buckets.Construct();
        Count = 0;
        AddBuckets((int)BucketsFor(count));
    }

    private void AddBuckets(int count)
    {
        Buckets.Reserve(count);
        for (int i = 0; i < count; i++) Buckets.Append(0);
    }

    /// <summary>All numbers out; the buckets stay (inline in 00688870).</summary>
    public void Clear()
    {
        for (var bucket = Buckets.First; bucket != Buckets.Last; bucket++)
        {
            for (var node = (EnbHeapHashSetNode*)*bucket; node != null;)
            {
                var next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = next;
            }
            *bucket = 0;
        }
        Count = 0;
    }

    /// <summary>The destructor (inline in 006886D0).</summary>
    public void Destruct()
    {
        Clear();
        Buckets.Destruct();
    }

    /// <summary>The number is in it (inline in 00688B90).</summary>
    public readonly bool Contains(uint value)
    {
        if (Buckets.Count == 0) return false;
        for (var node = (EnbHeapHashSetNode*)Buckets[(int)(value % (uint)Buckets.Count)]; node != null; node = node->Next)
            if (node->Value == value) return true;
        return false;
    }

    /// <summary>00654590(Count + 1), then 006544C0(value): to the front of its bucket; false when it is there already.</summary>
    public bool Insert(uint value)
    {
        Grow((uint)Count + 1);
        ref nint bucket = ref Buckets[(int)(value % (uint)Buckets.Count)];
        for (var node = (EnbHeapHashSetNode*)bucket; node != null; node = node->Next)
            if (node->Value == value) return false;
        bucket = (nint)NewNode(value, (EnbHeapHashSetNode*)bucket);
        Count++;
        return true;
    }

    private static EnbHeapHashSetNode* NewNode(uint value, EnbHeapHashSetNode* next)
    {
        var node = EnbRetailHeap.AllocateMemory<EnbHeapHashSetNode>();
        node->Next = next;
        node->Value = value;
        return node;
    }

    // 00654590: more buckets when there are more numbers than those; the nodes move, each to the front of its new bucket.
    private void Grow(uint count)
    {
        if (count <= (uint)Buckets.Count) return;
        uint size = BucketsFor(count);
        if (size <= (uint)Buckets.Count) return;
        EnbHeapHashSet wider = default;
        wider.Buckets.Construct();
        wider.AddBuckets((int)size);
        for (var bucket = Buckets.First; bucket != Buckets.Last; bucket++)
        {
            for (var node = (EnbHeapHashSetNode*)*bucket; node != null;)
            {
                var next = node->Next;
                ref nint into = ref wider.Buckets[(int)(node->Value % size)];
                node->Next = (EnbHeapHashSetNode*)into;
                into = (nint)node;
                node = next;
            }
        }
        Buckets.Destruct();
        Buckets = wider.Buckets;
    }

    /// <summary>The numbers of another one instead of its own, bucket for bucket and in their order (00688870 with 00689550).</summary>
    public void Assign(ref readonly EnbHeapHashSet other)
    {
        Clear();
        Buckets.Clear();
        AddBuckets(other.Buckets.Count);
        for (int i = 0; i < other.Buckets.Count; i++)
        {
            EnbHeapHashSetNode* last = null;
            for (var from = (EnbHeapHashSetNode*)other.Buckets[i]; from != null; from = from->Next)
            {
                var node = NewNode(from->Value, null);
                if (last == null) Buckets[i] = (nint)node;
                else last->Next = node;
                last = node;
            }
        }
        Count = other.Count;
    }
}
