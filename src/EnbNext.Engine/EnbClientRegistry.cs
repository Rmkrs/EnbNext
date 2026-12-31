using System.Runtime.CompilerServices;

namespace EnbNext.Engine;

/// <summary>The node by which an object is in one of the client's registries (retail: 0x1C bytes inside the object, the game
/// object's at +0x60, vtable 00B00764). In the port the object's class derives from it, so node and object are one
/// allocation. A sentinel is a bare node.</summary>
public class EnbClientRegistryNode<T> : IEnbClientObjectListNode where T : class
{
    /// <summary>+4</summary>
    public EnbClientRegistryNode<T>? NextNode;
    /// <summary>+8</summary>
    public EnbClientRegistryNode<T>? PreviousNode;
    /// <summary>+0x10: the object the node stands for; none in a sentinel.</summary>
    public T? NodeObject;
    /// <summary>+0x14: the id the registry knows it by (-1 until it is added).</summary>
    public uint NodeId = uint.MaxValue;
    /// <summary>+0x18: 1 the first node of its bucket, 2 the last, 4 from the constructor, 0x18 and 0x40 set by the insert, 0x20
    /// delete the node when it is taken out.</summary>
    public uint NodeFlags = 4;

    /// <summary>0048A0E0 (the destructor of the node has it inline too): a node with both links is taken out of its list and its
    /// links are cleared; any other is left as it is.</summary>
    public static void Unlink(EnbClientRegistryNode<T> node)
    {
        if (node.NextNode is null || node.PreviousNode is null) return;
        node.PreviousNode.NextNode = node.NextNode;
        node.NextNode.PreviousNode = node.PreviousNode;
        node.PreviousNode = null;
        node.NextNode = null;
    }

    /// <summary>vt+0(1), called for a node with flag 0x20. An object that is its own node deletes itself here.</summary>
    protected internal virtual void DeleteNode() => Unlink(this);

    IEnbClientObjectListNode? IEnbClientObjectListNode.Next => NextNode;
    IEnbMainViewGameObject? IEnbClientObjectListNode.Object => NodeObject as IEnbMainViewGameObject;
}

/// <summary>A registry of the client (ClientBaseCtor 00726100 makes four: the game objects +0x1C, the effects +0x444, the influence
/// objects +0x86C, the items +0xC94): a list between two sentinels and 0x101 buckets over it. A bucket points at its first node;
/// the others of the bucket follow that one in the list, up to the node with flag 2. Offsets are the registry's own. (00726100),
/// (007274D0, 00727600), (0048A060, 0048A0E0, 0048A120, raw 00726C60, 00727070).</summary>
public sealed class EnbClientRegistry<T> where T : class
{
    /// <summary>0x101 buckets.</summary>
    public const uint BucketCount = 0x101;

    [InlineArray((int)BucketCount)]
    private struct BucketArray
    {
        private EnbClientRegistryNode<T>? _first;
    }

    /// <summary>+4: the head sentinel; its next (+8) is the first node.</summary>
    public readonly EnbClientRegistryNode<T> Head = new();
    /// <summary>+0x10: the tail sentinel; it has no next.</summary>
    public readonly EnbClientRegistryNode<T> Tail = new();
    /// <summary>+0x1C</summary>
    private BucketArray _buckets;
    /// <summary>+0x420: the nodes.</summary>
    public int Count;
    /// <summary>+0x424: the buckets in use.</summary>
    public int UsedBuckets;

    /// <summary>ConstructClientRegistrySentinelList, then the buckets and the counts 0.</summary>
    public EnbClientRegistry()
    {
        Head.NextNode = Tail;
        Tail.PreviousNode = Head;
    }

    /// <summary>The start of a walk (client +0x24): the first node, or null for an empty list. A walk goes on with
    /// <see cref="EnbClientRegistryNode{T}.NextNode"/> while the node it finds has a next itself (the tail has none).</summary>
    public EnbClientRegistryNode<T>? First
    {
        get
        {
            var node = Head.NextNode!;
            return node.NextNode is null ? null : node;
        }
    }

    /// <summary>00728450: the node after this one, null at the tail (a node without both links).</summary>
    public static EnbClientRegistryNode<T>? Next(EnbClientRegistryNode<T> node)
    {
        var next = node.NextNode;
        return next is null || next.NextNode is null || next.PreviousNode is null ? null : next;
    }

    /// <summary>The search all look-ups have inline (00727070): from the bucket's first node to the one of the id, up to the node
    /// with flag 2. The first node of an id that is there twice.</summary>
    public EnbClientRegistryNode<T>? Find(uint id)
    {
        var node = _buckets[(int)(id % BucketCount)];
        if (node is null) return null;
        while (node.NodeId != id)
        {
            if ((node.NodeFlags & 2) != 0) return null;
            node = node.NextNode!;
        }
        return node;
    }

    /// <summary>The insert (inline in 007274D0): the id and the flags 0x40 and 0x18 set. The first of its bucket goes to the
    /// head of the list and gets flags 1 and 2; any other goes behind the bucket's first and takes flag 2 from it when that had it. An
    /// id that is there already is not looked for.</summary>
    public void Insert(EnbClientRegistryNode<T> node, uint id)
    {
        node.NodeId = id;
        node.NodeFlags |= 0x40;
        node.NodeFlags |= 0x18;
        int bucket = (int)(id % BucketCount);
        var first = _buckets[bucket];
        EnbClientRegistryNode<T>.Unlink(node);
        var before = first ?? Head;
        node.PreviousNode = before;
        node.NextNode = before.NextNode;
        if (before.NextNode is not null) before.NextNode.PreviousNode = node;
        before.NextNode = node;
        if (first is null)
        {
            node.NodeFlags |= 3;
            _buckets[bucket] = node;
            UsedBuckets++;
        }
        else if ((first.NodeFlags & 2) != 0)
        {
            first.NodeFlags &= ~2u;
            node.NodeFlags |= 2;
        }
        Count++;
    }

    /// <summary>The destructor 007284B0: the first node out, as <see cref="Remove"/> does it, until only the two sentinels are left. A node with
    /// flag 0x20 is deleted; the objects of the others are not.</summary>
    public void RemoveAll()
    {
        while (First is { } node) Remove(node);
    }

    /// <summary>The removal (inline in 00727600 and 00726C60; 007572E0 and 007290F0 are the other registries' own): the first node
    /// of a bucket hands the bucket and flag 1 to the next node, or empties the bucket when it is the last too; a last node hands
    /// flag 2 to the one before it. Then the flags 0x18 cleared, the node unlinked, or with flag 0x20 deleted, and the
    /// count - 1.</summary>
    public void Remove(EnbClientRegistryNode<T> node)
    {
        uint flags = node.NodeFlags;
        if ((flags & 1) != 0)
        {
            int bucket = (int)(node.NodeId % BucketCount);
            if ((flags & 2) != 0)
            {
                node.NodeFlags = flags & ~3u;
                _buckets[bucket] = null;
                UsedBuckets--;
            }
            else
            {
                node.NodeFlags = flags & ~1u;
                var next = Next(node);
                _buckets[bucket] = next;
                next!.NodeFlags |= 1;
            }
        }
        else if ((flags & 2) != 0)
        {
            node.NodeFlags = flags & ~2u;
            node.PreviousNode!.NodeFlags |= 2;
        }
        flags = node.NodeFlags;
        node.NodeFlags = flags & ~0x18u;
        if ((flags & 0x20) == 0) EnbClientRegistryNode<T>.Unlink(node);
        else node.DeleteNode();
        Count--;
    }
}
