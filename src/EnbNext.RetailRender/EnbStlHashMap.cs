using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>One 0xC-byte node of a UI layered list map (AllocateMemory(0xC) in 006DC0A0): +0 the next node of the bucket,
/// +4 the key, +8 the value.</summary>
public sealed class EnbStlHashMapNode<TKey, TValue> where TKey : class
{
    /// <summary>+0</summary>
    public EnbStlHashMapNode<TKey, TValue>? Next;
    /// <summary>+4; null while it is in no map.</summary>
    public TKey Key = null!;
    /// <summary>+8</summary>
    public TValue? Value;
    /// <summary>Not in retail: whose window the object of this entry belongs to while it lies in a layer that several share (<see cref="EnbUiLayeredSortList.SharerOf"/>); null: nobody's, or one with a layer of its own.</summary>
    internal object? Sharer;
}

/// <summary>The SGI STL hash_map with pointer keys the UI layered list (006DA930) holds three of (+0x20 the UI map,
/// +0x38 the render-object map, +0x58 the picture-in-picture map): +0 / +1 the hash and equality bytes, +2 / +4 the
/// allocator bytes, +8..+0x10 the bucket vector, +0x14 the element count. A bucket is a singly linked chain, newest first;
/// a key hashes as its address modulo the bucket count (006DD940). As for the lit scene's map
/// (<see cref="EnbLightEnvironmentMap"/>) the port has no addresses and takes the runtime's identity hash of the key,
/// which places the nodes in other buckets but changes no find, insert or erase result; the clear walks the buckets only
/// to release values and free nodes, and a release that deletes a value calls only that value's own destructor.</summary>
public sealed class EnbStlHashMap<TKey, TValue> where TKey : class
{
    private EnbStlHashMapNode<TKey, TValue>?[] _buckets;

    /// <summary>+0x14</summary>
    public int Count;

    /// <summary>006DE400 / 006DE6D0 / 006DE9A0: (end - begin) / 4, 0 without storage.</summary>
    public int BucketCount => _buckets.Length;

    /// <summary>006DD4F0 / 006DD770 / 006DD9F0 (map, hint, the hash and equality bytes): the bytes, the vector empty, the
    /// count 0; n = the first prime of 00AFF270 not below the hint (lower_bound inline, 193 for 100); storage for n buckets
    /// reserved and n null buckets inserted at the end (006DE430 / 006DE700 / 006DE9D0); the count 0.</summary>
    public EnbStlHashMap(uint hint)
    {
        uint n = EnbStlHashPrimes.Installed.UiListBucketCount(hint);
        _buckets = new EnbStlHashMapNode<TKey, TValue>?[n];
        Count = 0;
    }

    /// <summary>The key retail takes from the pointer (see the type).</summary>
    public static uint KeyOf(TKey key) => (uint)RuntimeHelpers.GetHashCode(key);

    /// <summary>find 006DD940(key): the chain of bucket key % count walked to the first node with that key (pointer
    /// equality); null when none (the end iterator). No storage divides by 0 (the natural exception).</summary>
    public EnbStlHashMapNode<TKey, TValue>? Find(TKey key)
    {
        var node = _buckets[KeyOf(key) % (uint)BucketCount];
        while (node is not null && !ReferenceEquals(node.Key, key)) node = node.Next;
        return node;
    }

    /// <summary>resize 006DF5E0(needed): when the bucket count is below needed, n = the first prime of 00AFF270 not below
    /// it (LowerBoundUInt32, the last for none); when n is above the bucket count, a new vector of n null buckets
    /// (006DF1C0), every old bucket emptied from its head with each node pushed onto the head of new bucket key % n, the
    /// vectors swapped and the old storage freed.</summary>
    public void Resize(uint needed)
    {
        uint old = (uint)BucketCount;
        if (old >= needed) return;
        uint n = EnbStlHashPrimes.Installed.UiListBucketCount(needed);
        if (old >= n) return;
        var buckets = new EnbStlHashMapNode<TKey, TValue>?[n];
        for (uint b = 0; b < old; b++)
        {
            var node = _buckets[b];
            while (node is not null)
            {
                uint index = KeyOf(node.Key) % n;
                _buckets[b] = node.Next;
                node.Next = buckets[index];
                buckets[index] = node;
                node = _buckets[b];
            }
        }
        _buckets = buckets;
    }

    /// <summary>The same, but the node is the one that lies with the key: retail takes 0xC bytes for it and gives them back, which are no managed bytes here when an object comes and goes. One that is in another map stays
    /// there, and the key gets a new one.</summary>
    public EnbStlHashMapNode<TKey, TValue> FindOrAdd(TKey key, ref EnbStlHashMapNode<TKey, TValue>? own)
    {
        if (own is null || own.Key is not null) return Find(key) ?? (own = FindOrAdd(key));
        Resize((uint)(Count + 1));
        uint index = KeyOf(key) % (uint)BucketCount;
        for (var node = _buckets[index]; node is not null; node = node.Next)
            if (ReferenceEquals(node.Key, key)) return node;
        (own.Key, own.Next) = (key, _buckets[index]);
        _buckets[index] = own;
        Count++;
        return own;
    }

    /// <summary>operator[](key) as 006DC0A0 inlines it on +0x58: resize(count + 1) (006DF5E0), bucket key % count; the
    /// first node with the key is the result; else a new node (the key, value default, next = the bucket head) becomes
    /// the head and the count + 1. The caller stores the value into the node.</summary>
    public EnbStlHashMapNode<TKey, TValue> FindOrAdd(TKey key)
    {
        Resize((uint)(Count + 1));
        uint index = KeyOf(key) % (uint)BucketCount;
        var first = _buckets[index];
        for (var node = first; node is not null; node = node.Next)
            if (ReferenceEquals(node.Key, key)) return node;
        var created = new EnbStlHashMapNode<TKey, TValue> { Key = key, Next = first };
        _buckets[index] = created;
        Count++;
        return created;
    }

    /// <summary>erase(iterator) 006DEF00 (the picture-in-picture map: no value destructor) / 006DED40 (the UI map: the
    /// pair destructor 006DD120) / inline in 006DBF40 (the render-object map: 006DD160): a null node does nothing; bucket
    /// key % count; the head being the node, the head = its next; otherwise the chain walked from the head's next (none:
    /// return) to the node, each step's next null returning with nothing erased, and the previous node's next = the node's
    /// next. Then the value destroyed, the node freed and the count - 1.</summary>
    public void Erase(EnbStlHashMapNode<TKey, TValue>? node, Action<TValue?>? destroyValue)
    {
        if (node is null) return;
        uint index = KeyOf(node.Key) % (uint)BucketCount;
        var head = _buckets[index]!;
        if (ReferenceEquals(head, node)) _buckets[index] = node.Next;
        else
        {
            var previous = head;
            var current = head.Next;
            if (current is null) return;
            while (!ReferenceEquals(current, node))
            {
                previous = current;
                current = current.Next;
                if (current is null) return;
            }
            previous.Next = node.Next;
        }
        destroyValue?.Invoke(node.Value);
        (node.Value, node.Sharer) = (default, null);
        (node.Key, node.Next) = (null!, null);
        Count--;
    }

    /// <summary>clear 006DEFA0 / 006DEE80 / 006DEE00: buckets 0 up, each chain from its head with the node's value
    /// destroyed (the pair destructor: nothing for the picture-in-picture map, the counted pointer released by 006DD160 /
    /// 006DD120 for the other two) and the node freed, the bucket set to 0; the count 0.</summary>
    public void Clear(Action<TValue?>? destroyValue)
    {
        for (int b = 0; b < BucketCount; b++)
        {
            var node = _buckets[b];
            while (node is not null)
            {
                var next = node.Next;
                destroyValue?.Invoke(node.Value);
                (node.Value, node.Sharer) = (default, null);
                (node.Key, node.Next) = (null!, null);
                node = next;
            }
            _buckets[b] = null;
        }
        Count = 0;
    }

    /// <summary>The vector's destructor 006DDC30 / 006DD9B0 / 006DD730: the storage freed, begin = end = end of storage =
    /// 0.</summary>
    public void FreeBuckets() => _buckets = [];

    /// <summary>Not in retail: each entry, in no order.</summary>
    public void Visit(Action<TKey, TValue?> found)
    {
        foreach (var first in _buckets) for (var node = first; node is not null; node = node.Next) found(node.Key, node.Value);
    }
}
