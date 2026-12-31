using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The SGI hash_map from a hash to a counted part of the galaxy map (three of them, for the systems, the sectors and the gates: 007AEA80, 007AED00, 007AEF80). A bucket is a chain, newest
/// first; the bucket is the key % the number of buckets, a prime of the list 00B057F4. What is walked comes bucket by bucket, so the order is that of the hashes, not that of the server. <see
/// cref="EnbUInt32PointerMap"/> is the same for plain pointers; the parts are managed objects, so the nodes are too.</summary>
public sealed class EnbGalaxyMapPartTable<T> where T : EnbGalaxyMapPart
{
    /// <summary>A node: +0 the next, +4 the key, +8 the part.</summary>
    public sealed class Node
    {
        internal Node? Next;
        /// <summary>+4.</summary>
        public uint Key { get; internal init; }
        /// <summary>+8, counted.</summary>
        public T? Part { get; internal set; }
    }

    /// <summary>+8.</summary>
    private Node?[] _buckets = new Node?[EnbStlHashPrimes.Installed.NextPrime(100)];

    /// <summary>+0x14.</summary>
    public int Count { get; private set; }

    /// <summary>The number of buckets.</summary>
    internal int BucketCount => _buckets.Length;

    /// <summary>007B1DE0, 007B1E50: the first node with the key, or null.</summary>
    public Node? Find(uint key)
    {
        var node = _buckets[key % (uint)_buckets.Length];
        while (node is not null && node.Key != key) node = node.Next;
        return node;
    }

    /// <summary>007B18F0, 007B1B20 and the assignment behind it: the part under its key, counted, instead of the one that was there. A new node comes to the head of its bucket.</summary>
    public void Set(uint key, T? part)
    {
        Grow(Count + 1);
        var node = Find(key);
        if (node is null)
        {
            ref var head = ref _buckets[key % (uint)_buckets.Length];
            head = node = new Node { Key = key, Next = head };
            Count++;
        }
        part?.AddRef();
        node.Part?.ReleaseRef();
        node.Part = part;
    }

    // 007B2530: every chain goes over from its head, so it is turned round.
    private void Grow(int needed)
    {
        if (_buckets.Length >= needed) return;
        uint count = EnbStlHashPrimes.Installed.NextPrime((uint)needed);
        if (_buckets.Length >= count) return;
        var buckets = new Node?[count];
        foreach (var head in _buckets)
            for (var node = head; node is not null;)
            {
                var next = node.Next;
                ref var to = ref buckets[node.Key % count];
                node.Next = to;
                to = node;
                node = next;
            }
        _buckets = buckets;
    }

    /// <summary>007B1F30, 007B1FF0: the node out of its bucket, its part let go.</summary>
    public void Erase(Node? node)
    {
        if (node is null) return;
        ref var from = ref _buckets[node.Key % (uint)_buckets.Length];
        while (from != node)
        {
            if (from is null) return;
            from = ref from.Next;
        }
        from = node.Next;
        node.Part?.ReleaseRef();
        node.Part = null;
        Count--;
    }

    /// <summary>007AEC50, 007AEED0, 007AF150: the first node of the first bucket that has one.</summary>
    public Node? First => From(0);

    /// <summary>007B0620, 007B0720, 007B0820: the node behind this one, in its bucket or in one of the next.</summary>
    public Node? After(Node node) => node.Next ?? From(node.Key % (uint)_buckets.Length + 1);

    private Node? From(uint bucket)
    {
        for (; bucket < (uint)_buckets.Length; bucket++)
            if (_buckets[bucket] is { } node) return node;
        return null;
    }
}
