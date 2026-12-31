using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client's avatar hash map +0x1394 (param_1 + 0x4E5): retail's own SGI hashtable of uint keys. +8..+0x10
/// the bucket vector, +0x14 the count; a node (0xC, 00759030) +0 the next, +4 the key, +8 the avatar object. The
/// constructor's 007569D0(0x64) (in ClientBaseCtor 00726100) sizes the buckets to the lower bound of the prime table
/// 00B03198..00B03204 (past the end: DAT_00B03204), 0xC1 null buckets. A key's bucket is key % the bucket count
/// (00756D10).</summary>
public sealed class EnbClientAvatarMap
{
    /// <summary>00B03198..00B03204: the 28 bucket counts (read from client.exe).</summary>
    private static readonly uint[] Primes =
    [
        0x35, 0x61, 0xC1, 0x185, 0x301, 0x607, 0xC07, 0x1807, 0x3001, 0x6011, 0xC005, 0x1800D, 0x30005, 0x60019,
        0xC0001, 0x180005, 0x30000B, 0x60000D, 0xC00005, 0x1800013, 0x3000005, 0x6000017, 0xC000013, 0x18000005,
        0x30000059, 0x60000005, 0xC0000001, 0xFFFFFFFB,
    ];

    /// <summary>A node (0xC bytes): +0 the next in the bucket, +4 the key, +8 the avatar object (null allowed; 007511A0
    /// skips it).</summary>
    public sealed class Node
    {
        public Node? Next;
        public uint Key;
        public EnbClientAvatarObject? Avatar;
    }

    private EnbStdVector<Node?> _buckets = new();

    /// <summary>+0x14</summary>
    public int Count { get; private set; }

    /// <summary>00756D10: end - begin of the bucket vector (0 without storage).</summary>
    public int BucketCount => _buckets.Count;

    public EnbClientAvatarMap() => _buckets.Insert(0, (int)LowerBound(0x64), null);

    /// <summary>LowerBoundUInt32 over 00B03198..00B03208; past the end: DAT_00B03204.</summary>
    private static uint LowerBound(uint n)
    {
        foreach (uint p in Primes)
            if (p >= n) return p;
        return Primes[^1];
    }

    /// <summary>ManagedObjectHashMapBegin 007567B0 (thunk 0040A88F): the head of the first non-empty bucket, or none.</summary>
    public Node? Begin()
    {
        for (int i = 0; i < _buckets.Count; i++)
            if (_buckets[i] is { } head) return head;
        return null;
    }

    /// <summary>ManagedObjectHashMapIteratorAdvance 00757680 (thunk 004137E6): the next in the chain; at its end the next
    /// non-empty bucket after the node's own (key % the bucket count), or none.</summary>
    public Node? Advance(Node node)
    {
        if (node.Next is { } next) return next;
        uint b = node.Key % (uint)_buckets.Count;
        while (true)
        {
            b++;
            if (b >= (uint)_buckets.Count) return null;
            if (_buckets[(int)b] is { } head) return head;
        }
    }

    /// <summary>The node with the key, or none (0074C3B0's first walk of key % the bucket count).</summary>
    public Node? Find(uint key)
    {
        for (var n = _buckets[(int)(key % (uint)_buckets.Count)]; n is not null; n = n.Next)
            if (n.Key == key) return n;
        return null;
    }

    /// <summary>00759660(hint) (thunk in 0074C3B0): when hint is above the bucket count, n = the prime table's lower bound
    /// of it; when n is above the bucket count, a new vector of n null buckets, each old bucket's chain moved node by node
    /// from its head onto the head of key % n, the old vector freed.</summary>
    private void Resize(uint hint)
    {
        uint old = (uint)_buckets.Count;
        if (hint <= old) return;
        uint n = LowerBound(hint);
        if (n <= old) return;
        var next = new EnbStdVector<Node?>();
        next.Insert(0, (int)n, null);
        var to = next.AsWritableSpan();
        var from = _buckets.AsWritableSpan();
        for (int b = 0; b < old; b++)
        {
            while (from[b] is { } first)
            {
                int i = (int)(first.Key % n);
                from[b] = first.Next;
                first.Next = to[i];
                to[i] = first;
            }
        }
        _buckets = next;
    }

    /// <summary>0074C3B0 from its insert on: 00759660(count + 1), then the node with the key in key % the bucket count,
    /// else a new node (00759030: next 0, the key, the value 0) at the head of that bucket and the count + 1; then the
    /// node's +8 = avatar.</summary>
    public Node Set(uint key, EnbClientAvatarObject? avatar)
    {
        Resize((uint)Count + 1);
        int i = (int)(key % (uint)_buckets.Count);
        var buckets = _buckets.AsWritableSpan();
        Node? node = null;
        for (var n = buckets[i]; n is not null; n = n.Next)
        {
            if (n.Key != key) continue;
            node = n;
            break;
        }
        if (node is null)
        {
            node = new Node { Key = key, Next = buckets[i] };
            buckets[i] = node;
            Count++;
        }
        node.Avatar = avatar;
        return node;
    }

    /// <summary>RemoveObjectIdFromClientObjectMap 0074C530 (by decompile): the avatar of the key out of its scene (vt+0x38) and released, then every
    /// node of the key out of its chain and freed. A key that is not there, or has no avatar, changes nothing.</summary>
    public void Remove(uint key)
    {
        if (Find(key)?.Avatar is not { } avatar) return;
        avatar.RemoveFromScene();
        avatar.ReleaseRef();
        ref var first = ref _buckets.AsWritableSpan()[(int)(key % (uint)_buckets.Count)];
        for (var node = first; node?.Next is { } next;)
        {
            if (next.Key == key)
            {
                node.Next = next.Next;
                Count--;
            }
            else node = next;
        }
        if (first is null || first.Key != key) return;
        first = first.Next;
        Count--;
    }

    /// <summary>ManagedObjectHashMapClearNodes 00757700 (thunk 00408D32): per bucket in order each node from the head
    /// freed and the bucket nulled; the count 0; the bucket vector keeps its size.</summary>
    public void ClearNodes()
    {
        var buckets = _buckets.AsWritableSpan();
        for (int b = 0; b < buckets.Length; b++)
            buckets[b] = null;
        Count = 0;
    }

    /// <summary>The walk that 00745750 (a server handoff) and SClientDtorBody 00740BB0 have inline: each node's avatar vt+0x38 (RemoveFromScene)
    /// and released; then the nodes.</summary>
    public void ReleaseAll()
    {
        for (var node = Begin(); node is not null; node = Advance(node))
        {
            if (node.Avatar is not { } avatar) continue;
            avatar.RemoveFromScene();
            avatar.ReleaseRef();
        }
        ClearNodes();
    }

    /// <summary>CreateAndCacheAvatar 0074C3B0 (thunk 004023D8) on the client (id112C its +0x112C): a node with the key
    /// already there -&gt; nothing. Else a 900-byte avatar object 0077B870(data, 0, 0, 0) (<see
    /// cref="EnbClientAvatarObject"/>), put into the map (<see cref="Set"/>); when the key is the client's +0x112C,
    /// 0053B7A0 (<see cref="EnbClientBridge.SetAvatar"/>) on its +0x128C (bridge128C, read without a test) with the
    /// object's +0xF8.</summary>
    public void CreateAndCacheAvatar(uint id112C, uint key, EnbClientAvatarData? data, EnbClientBridge? bridge128C)
    {
        if (Find(key) is not null) return;
        var avatar = new EnbClientAvatarObject(data!, 0, 0, null);
        Set(key, avatar);
        if (id112C == key)
            bridge128C!.SetAvatar(avatar.AvatarData);
    }

    /// <summary>007511A0's client half: walking the map (Begin / the chain / the next non-empty
    /// bucket), each node with an object: its key pushed onto a key vector (00755E60, insert at end) and a copy of the
    /// object's AvatarData (AvatarData_CopyCtor of +0xF8 into a 0x10C allocation) onto a copy vector (00756D60, insert
    /// one at end), the count + 1. Then a second walk: each node's object vt+0x38 (RemoveFromScene) and its reference
    /// released; ManagedObjectHashMapClearNodes. Then per saved copy in order CreateAndCacheAvatar(client, key, copy),
    /// the copy's name reset and the copy freed, its slot 0; both vectors freed. The renderer and audio calls after it
    /// are EnbMainView's.</summary>
    public void Rebuild(uint id112C, EnbClientBridge? bridge128C)
    {
        int saved = 0;
        var keys = new EnbStdVector<uint>();
        var copies = new EnbStdVector<EnbClientAvatarData?>();
        for (var node = Begin(); node is not null; node = Advance(node))
        {
            if (node.Avatar is null) continue;
            keys.Insert(keys.Count, node.Key);
            copies.Insert(copies.Count, 1, EnbClientAvatarData.Copy(node.Avatar.AvatarData));
            saved++;
        }
        ReleaseAll();
        for (int i = 0; i < saved; i++)
        {
            var copy = copies[i];
            CreateAndCacheAvatar(id112C, keys[i], copy, bridge128C);
            copy?.Release();
            copies.AsWritableSpan()[i] = null;
        }
        copies.Tidy();
        keys.Tidy();
    }
}
