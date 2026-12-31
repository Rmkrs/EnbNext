using System.Runtime.InteropServices;

namespace EnbNext.Net7.Protocol;

/// <summary>The traversal order of a retained retail hash table kept in place: the order
/// <see cref="Net7GalaxyMapOrder.Retain"/> computes, updated one insertion or removal at a time.
/// Insertions prepend to their bucket's chain; growth to the next prime moves each old head in
/// traversal order (reversing chains); removals keep the remaining chain order; buckets never shrink.
/// Bucket heads and chain nodes live in native memory, as the retail table keeps them: each node holds
/// its key and the next node of its chain, and membership is a walk of the key's chain.</summary>
public sealed unsafe class Net7RetailHashOrder
{
    private static readonly uint[] Primes = [53,97,193,389,769,1543,3079,6151,12289,24593,49157,
        98317,196613,393241,786433,1572869,3145739,6291469,12582917,25165843,50331653,
        100663319,201326611,402653189,805306457,1610612741,3221225473,4294967291];
    private const uint InitialBuckets=193;
    private struct Node { public uint Key; public int Next; }
    // Per bucket, the first node of its chain or -1.
    private int* _heads;
    // Node slots: the used ones below the high-water mark, freed ones chained from _free.
    private Node* _nodes;
    private int _nodeCapacity,_nodeHighWater,_free=-1;
    public uint BucketCount { get; private set; }
    public int Count { get; private set; }
    public Net7RetailHashOrder():this(InitialBuckets){}
    /// <summary>An empty table of the given bucket count.</summary>
    public Net7RetailHashOrder(uint bucketCount){BucketCount=bucketCount;_heads=EmptyHeads(bucketCount);}

    public bool Contains(uint key)
    {
        for(int node=_heads[key%BucketCount];node>=0;node=_nodes[node].Next)if(_nodes[node].Key==key)return true;
        return false;
    }

    /// <summary>Reads an existing table back in: appends a key at the end of its chain, without growing.</summary>
    public void AppendExisting(uint key)
    {
        int* link=&_heads[key%BucketCount];
        while(*link>=0)
        {
            if(_nodes[*link].Key==key)return;
            link=&_nodes[*link].Next;
        }
        int added=TakeNode(key);
        // The node storage may have moved: find the chain's end again.
        link=&_heads[key%BucketCount];
        while(*link>=0)link=&_nodes[*link].Next;
        *link=added;
        Count++;
    }

    /// <summary>Inserts a key not yet present at the front of its chain, growing first when the table is full.</summary>
    public void Add(uint key)
    {
        if(Contains(key))return;
        Count++;
        if(Count>BucketCount)Grow();
        int added=TakeNode(key);
        uint bucket=key%BucketCount;
        _nodes[added].Next=_heads[bucket];_heads[bucket]=added;
    }

    public void Remove(uint key)
    {
        int* link=&_heads[key%BucketCount];
        while(*link>=0)
        {
            int node=*link;
            if(_nodes[node].Key==key)
            {
                *link=_nodes[node].Next;
                _nodes[node].Next=_free;_free=node;
                Count--;
                return;
            }
            link=&_nodes[node].Next;
        }
    }

    /// <summary>Empties the table, keeping its bucket count (a retain of nothing).</summary>
    public void Clear()
    {
        new Span<int>(_heads,checked((int)BucketCount)).Fill(-1);
        _nodeHighWater=0;_free=-1;Count=0;
    }
    /// <summary>Empties the table back to its initial bucket count.</summary>
    public void Reset()=>Reset(InitialBuckets);
    /// <summary>Empties the table to the given bucket count, keeping its node storage: a table reused for one
    /// retain after another.</summary>
    public void Reset(uint bucketCount)
    {
        if(BucketCount!=bucketCount)
        {
            NativeMemory.Free(_heads);
            _heads=null;
            _heads=EmptyHeads(bucketCount);BucketCount=bucketCount;
        }
        Clear();
    }

    /// <summary>Writes the keys in traversal order: ascending bucket, then chain order.</summary>
    public void CopyKeysTo(List<uint> into)
    {
        foreach(uint key in this)into.Add(key);
    }
    /// <summary>Writes the keys in traversal order into <paramref name="into"/>, which holds <see cref="Count"/>.</summary>
    public void CopyKeysTo(Span<uint> into)
    {
        int at=0;
        foreach(uint key in this)into[at++]=key;
    }

    public Enumerator GetEnumerator()=>new(this);
    /// <summary>The keys in traversal order, walked in place.</summary>
    public struct Enumerator(Net7RetailHashOrder order)
    {
        private uint _bucket=uint.MaxValue;
        private int _node=-1;
        public readonly uint Current=>order._nodes[_node].Key;
        public bool MoveNext()
        {
            if(_node>=0)_node=order._nodes[_node].Next;
            while(_node<0&&++_bucket<order.BucketCount)_node=order._heads[_bucket];
            return _node>=0;
        }
    }

    private int TakeNode(uint key)
    {
        int node;
        if(_free>=0){node=_free;_free=_nodes[node].Next;}
        else
        {
            if(_nodeHighWater==_nodeCapacity)
            {
                int capacity=_nodeCapacity==0?16:_nodeCapacity*2;
                _nodes=(Node*)NativeMemory.Realloc(_nodes,(nuint)capacity*(nuint)sizeof(Node));
                _nodeCapacity=capacity;
            }
            node=_nodeHighWater++;
        }
        _nodes[node].Key=key;_nodes[node].Next=-1;
        return node;
    }

    private static int* EmptyHeads(uint count)
    {
        var heads=(int*)NativeMemory.Alloc(count,(nuint)sizeof(int));
        new Span<int>(heads,checked((int)count)).Fill(-1);
        return heads;
    }

    private void Grow()
    {
        uint next=BucketCount;
        foreach(uint prime in Primes)if(prime>=(uint)Count){next=prime;break;}
        int* old=_heads;uint oldCount=BucketCount;
        _heads=EmptyHeads(next);BucketCount=next;
        // Each old chain in traversal order, each node moved to the front of its new chain.
        for(uint bucket=0;bucket<oldCount;bucket++)
            for(int node=old[bucket];node>=0;)
            {
                int following=_nodes[node].Next;
                uint target=_nodes[node].Key%next;
                _nodes[node].Next=_heads[target];_heads[target]=node;
                node=following;
            }
        NativeMemory.Free(old);
    }

    ~Net7RetailHashOrder()
    {
        NativeMemory.Free(_heads);
        NativeMemory.Free(_nodes);
    }
}
