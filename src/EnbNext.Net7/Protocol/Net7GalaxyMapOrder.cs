using System.Collections;
using System.Runtime.InteropServices;

namespace EnbNext.Net7.Protocol;

/// <summary>Observable traversal order of the galaxy's retained hash tables.
/// 00835DD0 requests 100 buckets; 0083AAA0/007AED00 round to 193.
/// Insertions prepend; 0083C0A0/007B2700 rehash by moving each old head.
/// This order affects the first system child and shared label consumers. One order is the table as one map version
/// holds it: its keys in traversal order in native memory, which with the bucket count is the whole table (each key's
/// chain is key % BucketCount). Map versions share an order until a command changes its membership; a retain then
/// applies the removals and insertions to this order in a kept native table (Net7RetailHashOrder) and keeps the
/// result as the new version's order.</summary>
public sealed unsafe class Net7GalaxyMapOrder : IReadOnlyList<uint>
{
    private readonly uint* _keys;
    public uint BucketCount { get; }
    public int Count { get; }
    /// <summary>The keys in traversal order (this order itself).</summary>
    public IReadOnlyList<uint> Keys => this;
    public static Net7GalaxyMapOrder Empty { get; } = new(193);

    private Net7GalaxyMapOrder(uint bucketCount){BucketCount=bucketCount;}
    private Net7GalaxyMapOrder(Net7RetailHashOrder table)
    {
        BucketCount=table.BucketCount;Count=table.Count;
        if(Count==0)return;
        _keys=(uint*)NativeMemory.Alloc((nuint)Count,sizeof(uint));
        table.CopyKeysTo(new Span<uint>(_keys,Count));
    }
    ~Net7GalaxyMapOrder()=>NativeMemory.Free(_keys);

    // Reads keep this order alive past the load of its keys: the finalizer frees them.
    public uint this[int index]
    {
        get
        {
            if((uint)index>=(uint)Count)throw new ArgumentOutOfRangeException(nameof(index));
            uint key=_keys[index];GC.KeepAlive(this);return key;
        }
    }

    public Enumerator GetEnumerator()=>new(this);
    IEnumerator<uint> IEnumerable<uint>.GetEnumerator()=>GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    public struct Enumerator(Net7GalaxyMapOrder order):IEnumerator<uint>
    {
        private int _index=-1;
        public readonly uint Current{get{uint key=order._keys[_index];GC.KeepAlive(order);return key;}}
        readonly object IEnumerator.Current=>Current;
        public bool MoveNext()=>++_index<order.Count;
        public void Reset()=>_index=-1;
        public readonly void Dispose(){}
    }

    public Net7GalaxyMapOrder Retain(IEnumerable<uint> orderedKeys)
    {
        var incoming=Incoming();
        foreach(uint key in orderedKeys)incoming.Add(key);
        return RetainIncoming(incoming);
    }

    /// <summary><see cref="Retain(IEnumerable{uint})"/> over the records' keys, read in place.</summary>
    public Net7GalaxyMapOrder Retain<T>(IReadOnlyList<T> records,Func<T,uint> key)
    {
        var incoming=Incoming();
        for(int i=0;i<records.Count;i++)incoming.Add(key(records[i]));
        return RetainIncoming(incoming);
    }

    // The incoming keys, their membership and the table a changed membership is applied in, kept per thread: retains
    // run one at a time on the packet thread, and an unchanged membership returns this order without allocating.
    [ThreadStatic] private static List<uint>? t_incoming;
    [ThreadStatic] private static Net7RetailHashOrder? t_admitted;
    [ThreadStatic] private static Net7RetailHashOrder? t_order;
    private static List<uint> Incoming(){var incoming=t_incoming??=[];incoming.Clear();return incoming;}
    private Net7GalaxyMapOrder RetainIncoming(List<uint> incoming)
    {
        var admitted=t_admitted??=new Net7RetailHashOrder();
        admitted.Clear();
        try
        {
            foreach(uint key in incoming)admitted.AppendExisting(key);
            // The same membership keeps the same order: nothing is removed or inserted.
            if(admitted.Count==Count)
            {
                bool same=true;
                for(int i=0;i<Count && same;i++)same=admitted.Contains(_keys[i]);
                if(same)return this;
            }
            var order=t_order??=new Net7RetailHashOrder(BucketCount);
            order.Reset(BucketCount);
            try
            {
                // Removals keep the remaining chain order; insertions prepend, growing as the table fills.
                for(int i=0;i<Count;i++)if(admitted.Contains(_keys[i]))order.AppendExisting(_keys[i]);
                foreach(uint key in incoming)order.Add(key);
                return new(order);
            }
            finally{order.Clear();}
        }
        finally{admitted.Clear();incoming.Clear();GC.KeepAlive(this);}
    }
}
