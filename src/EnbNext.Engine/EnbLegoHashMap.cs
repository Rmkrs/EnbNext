namespace EnbNext.Engine;

/// <summary>The string-keyed hash the Lego node keeps its children in (+0xC; the SGI hashtable of the retail STL):
/// +8..+0x10 the bucket vector, +0x14 the count. 0072F5C0(n) sizes the buckets to the first prime of the table
/// 00B02E88..00B02EF8 not below n (none: DAT_00B02EF4); a key hashes by HashSharedStringTimesFive 004115EF (h = h * 5 +
/// the signed char) modulo the bucket count (00730090). An insert (00731070) first grows (00731930: count + 1 above the
/// bucket count -> the next prime, every chain moved node by node from its head onto the head of its new bucket), then
/// finds the key (CompareSharedStrings: the same bytes and length) or puts a new node at the head of its bucket.
/// Iteration (0072E990 begin, then the chain, then the next non-empty bucket by the key's own bucket 0072F900 / 00730090)
/// walks the buckets in order and each chain from its head; 00730E00 empties it (each node destroyed from the head).</summary>
public sealed class EnbLegoHashMap<TValue> where TValue : class
{
    /// <summary>00B02E88..00B02EF4: the 28 bucket counts (read from client.exe).</summary>
    private static readonly uint[] Primes =
    [
        0x35, 0x61, 0xC1, 0x185, 0x301, 0x607, 0xC07, 0x1807, 0x3001, 0x6011, 0xC005, 0x1800D, 0x30005, 0x60019,
        0xC0001, 0x180005, 0x30000B, 0x60000D, 0xC00005, 0x1800013, 0x3000005, 0x6000017, 0xC000013, 0x18000005,
        0x30000059, 0x60000005, 0xC0000001, 0xFFFFFFFB,
    ];

    private sealed class Node(string key, TValue value)
    {
        public Node? Next;
        public readonly string Key = key;
        public TValue Value = value;
    }

    // Retail makes the buckets with the map, on its own heap. Here they lie on the GC heap, and most maps never hold anything (each part of a ship has two): they come with the first entry.
    private Node?[] _buckets = [];
    private readonly uint _first;

    /// <summary>+0x14</summary>
    public int Count { get; private set; }

    /// <summary>The bucket count.</summary>
    public int BucketCount => _buckets.Length == 0 ? (int)_first : _buckets.Length;

    /// <summary>0072F5C0(hint) (the constructor 00729FC0 passes 0x64).</summary>
    public EnbLegoHashMap(uint hint = 0x64) => _first = NextPrime(hint);

    /// <summary>The lower bound of the prime table (00414367 LowerBoundUInt32); past the end: DAT_00B02EF4.</summary>
    public static uint NextPrime(uint n)
    {
        foreach (uint p in Primes)
            if (p >= n) return p;
        return Primes[^1];
    }

    /// <summary>HashSharedStringTimesFive 004115EF: h = h * 5 + (signed char) per byte up to the first NUL.</summary>
    public static uint Hash(string key)
    {
        int h = 0;
        foreach (char c in key)
        {
            if (c == '\0') break;
            h = unchecked(h * 5 + (sbyte)(byte)c);
        }
        return unchecked((uint)h);
    }

    /// <summary>HashSharedStringTimesFive 004115EF over a C string's bytes: h = h * 5 + (signed char) per byte up to the
    /// first NUL.</summary>
    public static uint Hash(ReadOnlySpan<byte> key)
    {
        int h = 0;
        foreach (byte c in key)
        {
            if (c == 0) break;
            h = unchecked(h * 5 + (sbyte)c);
        }
        return unchecked((uint)h);
    }

    private uint Bucket(string key, uint count) => Hash(key) % count;

    private static bool SameBytes(string key, ReadOnlySpan<byte> bytes)
    {
        if (key.Length != bytes.Length) return false;
        for (int i = 0; i < bytes.Length; i++)
            if (key[i] != bytes[i]) return false;
        return true;
    }

    /// <summary>00731930(hint): grows to the next prime when hint is above the bucket count, moving each chain from its
    /// head onto the head of its new bucket.</summary>
    private void Resize(uint hint)
    {
        if (_buckets.Length == 0) _buckets = new Node?[_first];
        uint old = (uint)_buckets.Length;
        if (hint <= old) return;
        uint n = NextPrime(hint);
        if (n <= old) return;
        var next = new Node?[n];
        for (int b = 0; b < old; b++)
        {
            while (_buckets[b] is { } first)
            {
                uint i = Bucket(first.Key, n);
                _buckets[b] = first.Next;
                first.Next = next[i];
                next[i] = first;
            }
        }
        _buckets = next;
    }

    /// <summary>00731070: grow for count + 1, then the node whose key has the same bytes and length, else a new node (value
    /// from create) at the head of its bucket.</summary>
    public TValue GetOrAdd(string key, Func<TValue> create)
    {
        Resize((uint)Count + 1);
        uint i = Bucket(key, (uint)_buckets.Length);
        for (var n = _buckets[i]; n is not null; n = n.Next)
            if (string.Equals(n.Key, key, StringComparison.Ordinal)) return n.Value;
        var node = new Node(key, create()) { Next = _buckets[i] };
        _buckets[i] = node;
        Count++;
        return node.Value;
    }

    /// <summary>006C8B80 / 006C8DF0 (find_or_insert of the key with a null value: grow for count + 1, the node whose key
    /// has the same bytes and length, else a new node at the head of its bucket), then the value stored into the node's
    /// +0x14 by the caller (006C1500 / LoadInterfaceLayoutIni 006C52B0).</summary>
    public void Set(string key, TValue value)
    {
        Resize((uint)Count + 1);
        uint i = Bucket(key, (uint)_buckets.Length);
        for (var n = _buckets[i]; n is not null; n = n.Next)
        {
            if (!string.Equals(n.Key, key, StringComparison.Ordinal)) continue;
            n.Value = value;
            return;
        }
        _buckets[i] = new Node(key, value) { Next = _buckets[i] };
        Count++;
    }

    /// <summary>006C8F20(key) (erase by key): the bucket's head kept aside; the chain after it walked, each node with the
    /// key (CompareSharedStringRangeToBuffer equal) unlinked and freed, the count lowered; then the head itself checked
    /// (the same bytes and length) and unlinked the same way. Returns the nodes erased.</summary>
    public int EraseKey(string key)
    {
        if (Count == 0) return 0;
        uint i = Bucket(key, (uint)_buckets.Length);
        var first = _buckets[i];
        int erased = 0;
        if (first is null) return erased;
        var prev = first;
        var cur = first.Next;
        while (cur is not null)
        {
            if (string.Equals(cur.Key, key, StringComparison.Ordinal))
            {
                prev.Next = cur.Next;
                cur = prev.Next;
                erased++;
                Count--;
            }
            else
            {
                prev = cur;
                cur = cur.Next;
            }
        }
        if (!string.Equals(first.Key, key, StringComparison.Ordinal)) return erased;
        _buckets[i] = first.Next;
        Count--;
        return erased + 1;
    }

    /// <summary>00730D40 / 00730FB0 (erase): the node with exactly this key unlinked from its bucket chain (nothing when
    /// there is none) and the count lowered; the value is not destroyed here (the caller has taken it).</summary>
    public bool Remove(string key)
    {
        if (Count == 0) return false;
        uint i = Bucket(key, (uint)_buckets.Length);
        Node? prev = null;
        for (var n = _buckets[i]; n is not null; prev = n, n = n.Next)
        {
            if (!string.Equals(n.Key, key, StringComparison.Ordinal)) continue;
            if (prev is null) _buckets[i] = n.Next;
            else prev.Next = n.Next;
            Count--;
            return true;
        }
        return false;
    }

    /// <summary>0072EAD0 / 0072EA00 / 0072F000 / 0072F0D0: the node with exactly this name and length, or none.</summary>
    public TValue? Find(string key)
    {
        if (Count == 0) return null;
        for (var n = _buckets[Bucket(key, (uint)_buckets.Length)]; n is not null; n = n.Next)
            if (string.Equals(n.Key, key, StringComparison.Ordinal)) return n.Value;
        return null;
    }

    /// <summary>The same find with the key as the bytes of a C string (each byte one Latin-1 character): the bucket of its
    /// hash, the chain compared by bytes and length.</summary>
    public TValue? Find(ReadOnlySpan<byte> key)
    {
        if (Count == 0) return null;
        for (var n = _buckets[Hash(key) % (uint)_buckets.Length]; n is not null; n = n.Next)
            if (SameBytes(n.Key, key)) return n.Value;
        return null;
    }

    /// <summary>The iteration order: buckets ascending, each chain from its head. Every Lego node walks its map each frame (0072A700), so the walk is a
    /// struct, as retail's iterator lies on the stack: the bucket and the node.</summary>
    public Walk Entries() => new(this);

    /// <summary>The walk over the entries.</summary>
    public struct Walk
    {
        private readonly EnbLegoHashMap<TValue> _map;
        private Node? _node;
        private int _nextBucket;

        internal Walk(EnbLegoHashMap<TValue> map) => _map = map;

        public readonly Walk GetEnumerator() => this;

        public readonly KeyValuePair<string, TValue> Current => new(_node!.Key, _node.Value);

        public bool MoveNext()
        {
            _node = _node?.Next;
            while (_node is null)
            {
                if (_nextBucket >= _map._buckets.Length) return false;
                _node = _map._buckets[_nextBucket++];
            }
            return true;
        }
    }

    /// <summary>00730E00: per bucket in order, each node from the head destroyed (destroy(value)), the bucket emptied;
    /// the count 0. The bucket vector keeps its size.</summary>
    public void Clear(Action<TValue>? destroy)
    {
        for (int b = 0; b < _buckets.Length; b++)
        {
            var n = _buckets[b];
            while (n is not null)
            {
                var next = n.Next;
                destroy?.Invoke(n.Value);
                n = next;
            }
            _buckets[b] = null;
        }
        Count = 0;
    }
}
