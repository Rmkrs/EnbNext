using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>Retail's multi-list node, 0x14 bytes, taken from the node pool 00C1E1C0: +0x00 the previous node of the list
/// (also the free-list link while pooled), +0x04 the next node of the list, +0x08 the next node of the object's chain,
/// +0x0C the object, +0x10 the list.</summary>
public sealed class EnbMultiListNode
{
    /// <summary>+0x00: the previous node of the list; the next free node while the node sits in the pool.</summary>
    public EnbMultiListNode? Prev;
    /// <summary>+0x04: the next node of the list.</summary>
    public EnbMultiListNode? Next;
    /// <summary>+0x08: the next node on the object's chain.</summary>
    public EnbMultiListNode? ChainNext;
    /// <summary>+0x0C: the object.</summary>
    public IEnbMultiListObject? Object;
    /// <summary>+0x10: the list the node links the object into.</summary>
    public object? List;
}

/// <summary>Retail's own node pool for multi-list nodes: free head 00C1E1C0, block chain 00C1E1C4, free count 00C1E1C8,
/// total count 00C1E1CC, the allocator spin lock 00C1E1D0. A block (0x1404 bytes) holds its chain link and 0x100 nodes;
/// blocks are never returned.</summary>
public static class EnbMultiListNodePool
{
    /// <summary>One 0x1404-byte block: +0 the link to the previous block, then 0x100 nodes.</summary>
    private sealed class Block
    {
        public Block? Link;
        public readonly EnbMultiListNode[] Nodes = new EnbMultiListNode[0x100];
    }

    private static readonly object SpinLock = new();
    private static EnbMultiListNode? s_free;
    private static Block? s_blocks;

    /// <summary>00C1E1C8: nodes on the free list.</summary>
    public static int FreeCount { get; private set; }

    /// <summary>00C1E1CC: nodes in every block.</summary>
    public static int TotalCount { get; private set; }

    /// <summary>The inline allocate of 009D1040 / 009D1160: with the free list empty a new block is linked to the block
    /// chain and its 0x100 nodes are chained through +0 (the last one null), both counts + 0x100; then the free head is
    /// taken, the free count - 1, and its five words cleared.</summary>
    public static EnbMultiListNode Allocate()
    {
        EnbMultiListNode node;
        lock (SpinLock)
        {
            if (s_free is null)
            {
                var block = new Block { Link = s_blocks };
                s_blocks = block;
                var nodes = block.Nodes;
                for (int i = 0; i < nodes.Length; i++) nodes[i] = new EnbMultiListNode();
                for (int i = 0; i < nodes.Length - 1; i++) nodes[i].Prev = nodes[i + 1];
                nodes[^1].Prev = null;
                s_free = nodes[0];
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            node = s_free;
            s_free = node.Prev;
            FreeCount--;
        }
        node.Next = null;
        node.Prev = null;
        node.ChainNext = null;
        node.Object = null;
        node.List = null;
        return node;
    }

    /// <summary>The inline free of 009D13A0 / 009D1430 / 009D0F50: the node pushed on the free list (+0 the old head), the
    /// free count + 1. The other words are left as they were.</summary>
    public static void Free(EnbMultiListNode node)
    {
        lock (SpinLock)
        {
            node.Prev = s_free;
            FreeCount++;
            s_free = node;
        }
    }
}

/// <summary>MultiListObjectClass (vtable 00AE84DC; reset to 00AE80E4 by 009D0F50): an object that can sit on
/// multi-lists keeps the head of its node chain (its +4) itself.</summary>
public interface IEnbMultiListObject
{
    /// <summary>+4: the first node of the object's chain (null when the object is on no list).</summary>
    EnbMultiListNode? MultiListHead { get; set; }
}

/// <summary>Retail's intrusive doubly linked list with a sentinel node inside the list (+4), as the scene keeps its four
/// lists (+0x38 / +0x50 / +0x68 / +0x80): head insert 009D1040, tail insert 009D1160, insert behind a member 009D1270,
/// unlink 009D13A0, pop 009D1430.
/// Every walk starts at sentinel.Next (+4 of the sentinel) and follows the next links. Every link is also pushed on
/// the object's own chain (its +4), which 009D0F50 walks to unlink the object from every list; the nodes come from
/// the node pool 00C1E1C0.</summary>
public sealed class EnbMultiListClass<T> where T : class, IEnbMultiListObject
{
    private readonly EnbMultiListNode _sentinel;

    public EnbMultiListClass()
    {
        _sentinel = new EnbMultiListNode();
        _sentinel.Prev = _sentinel;
        _sentinel.Next = _sentinel;
    }

    /// <summary>Whether no node but the sentinel is linked (sentinel.Next is the sentinel).</summary>
    public bool IsEmpty => _sentinel.Next == _sentinel;

    /// <summary>The sentinel node (the list's +4): its +0 is the last node, its +4 (the list's +8) the first.</summary>
    public EnbMultiListNode Sentinel => _sentinel;

    /// <summary>00494E10 (thunk 004065B9), a list constructed in a stack frame, in its order: the sentinel's +8, +4, +0,
    /// +0xC and +0x10 cleared; the vtable 00AEA78C (the caller then stores its own); the sentinel's +0 and +4 pointed at
    /// the sentinel; its +0xC and +8 cleared again. Run at the entry of a function whose frame slot (one static list per
    /// retail function) stands for retail's stack list: nodes a former call left on object chains stay there, as on
    /// retail's reused stack memory. Its destructor 009D0FE0 only stores the vtable 00AEA78C.</summary>
    public void ResetAsConstructed()
    {
        _sentinel.ChainNext = null;
        _sentinel.Next = null;
        _sentinel.Prev = null;
        _sentinel.Object = null;
        _sentinel.List = null;
        _sentinel.Prev = _sentinel;
        _sentinel.Next = _sentinel;
        _sentinel.Object = null;
        _sentinel.ChainNext = null;
    }

    /// <summary>Whether the item is linked in this list: a node of the item's chain names this list.</summary>
    public bool Contains(T item) => EnbMultiListObject.FindOnChain(item, this, out _) is not null;

    /// <summary>009D1040(item, onlyOnce): with onlyOnce and a node of the item's chain already naming this list, false.
    /// Otherwise a pool node: +0xC the item, pushed on the item's chain, linked after the sentinel (+0 the sentinel,
    /// +4 the old first, the old first's +0 and the sentinel's +4 the node), +0x10 this list; true.</summary>
    public bool AddHead(T item, bool onlyOnce = true)
    {
        if (onlyOnce && Contains(item)) return false;
        var node = EnbMultiListNodePool.Allocate();
        node.Object = item;
        node.ChainNext = item.MultiListHead;
        item.MultiListHead = node;
        node.Prev = _sentinel;
        var first = _sentinel.Next!;
        node.Next = first;
        first.Prev = node;
        node.Prev.Next = node;
        node.List = this;
        return true;
    }

    /// <summary>009D1160(item, onlyOnce): as 009D1040, linked before the sentinel (+4 the sentinel, +0 the old last, the
    /// sentinel's +0 and the old last's +4 the node).</summary>
    public bool AddTail(T item, bool onlyOnce = true)
    {
        if (onlyOnce && Contains(item)) return false;
        var node = EnbMultiListNodePool.Allocate();
        node.Object = item;
        node.ChainNext = item.MultiListHead;
        item.MultiListHead = node;
        var last = _sentinel.Prev!;
        node.Next = _sentinel;
        node.Prev = last;
        _sentinel.Prev = node;
        node.Prev.Next = node;
        node.List = this;
        return true;
    }

    /// <summary>009D1270(item, after, onlyOnce): with onlyOnce and a node of the item's chain already naming this list, false.
    /// The node of <paramref name="after"/>'s chain that names this list is looked for from its chain head; retail reads each
    /// node's +0x10 before it tests the node for null, so an "after" that is on no list, or on others only, is a null read.
    /// Then a pool node as in 009D1040, linked behind that node (+0 it, +4 its next, the next's +0 and its +4 the node);
    /// true.</summary>
    public bool AddAfter(T item, T after, bool onlyOnce = true)
    {
        if (onlyOnce && Contains(item)) return false;
        var before = after.MultiListHead!;
        while (before.List != this) before = before.ChainNext!;
        var node = EnbMultiListNodePool.Allocate();
        node.Object = item;
        node.ChainNext = item.MultiListHead;
        item.MultiListHead = node;
        node.Prev = before;
        var next = before.Next!;
        node.Next = next;
        next.Prev = node;
        node.Prev.Next = node;
        node.List = this;
        return true;
    }

    /// <summary>009784B0, and inline in many users: the first object, null for an empty list.</summary>
    public T? First => _sentinel.Next == _sentinel ? null : Unsafe.As<T>(_sentinel.Next!.Object);

    /// <summary>The destructor (0097B450 and the like, inline in others): popped (009D1430) until it is empty, then 009D0FE0,
    /// which only stores the base vtable.</summary>
    public void Destruct()
    {
        while (!IsEmpty) PopFirst();
    }

    /// <summary>009D13A0(item): the first node of the item's chain naming this list is unlinked from the list and from
    /// the chain and returned to the pool; false when no node names this list.</summary>
    public bool Remove(T item)
    {
        var node = EnbMultiListObject.FindOnChain(item, this, out var before);
        if (node is null) return false;
        EnbMultiListObject.UnlinkNode(item, node, before);
        return true;
    }

    /// <summary>009D1430: null when empty; otherwise the object of the sentinel's next node is taken, the first node of
    /// its chain naming this list unlinked (as 009D13A0), and the object returned.</summary>
    public T? PopFirst()
    {
        if (_sentinel.Next == _sentinel) return null;
        var obj = _sentinel.Next!.Object!;
        var node = EnbMultiListObject.FindOnChain(obj, this, out var before);
        if (node is not null) EnbMultiListObject.UnlinkNode(obj, node, before);
        return Unsafe.As<T>(obj);
    }

    /// <summary>A walk from sentinel.Next along the next links (retail's node +4), as a value: no enumerator is
    /// allocated.</summary>
    public struct Walk
    {
        private readonly EnbMultiListNode _sentinel;
        private EnbMultiListNode _node;
        internal Walk(EnbMultiListNode sentinel) { _sentinel = sentinel; _node = sentinel; }
        /// <summary>The object of the current node.</summary>
        public readonly T Current => Unsafe.As<T>(_node.Object!);
        /// <summary>The next node; false at the sentinel.</summary>
        public bool MoveNext() { _node = _node.Next!; return _node != _sentinel; }
    }

    /// <summary>A walk positioned before the first node.</summary>
    public Walk StartWalk() => new(_sentinel);

    /// <summary>The walk, for foreach: the Walk value itself, so a foreach allocates nothing.</summary>
    public Walk GetEnumerator() => new(_sentinel);
}

/// <summary>The MultiListObjectClass side: the object's chain of list nodes (its +4).</summary>
public static class EnbMultiListObject
{
    /// <summary>Whether the object is on any multi-list (its chain head is set).</summary>
    public static bool IsListed(IEnbMultiListObject item) => item.MultiListHead is not null;

    /// <summary>009D0F50: while the chain head is set, the first chain node naming the head's list (the head itself) is
    /// unlinked from its list and the chain and returned to the node pool 00C1E1C0.</summary>
    public static void UnlinkAll(IEnbMultiListObject item)
    {
        var head = item.MultiListHead;
        while (head is not null)
        {
            EnbMultiListNode? before = null;
            for (var node = head; node is not null; node = node.ChainNext)
            {
                if (node.List == head.List)
                {
                    UnlinkNode(item, node, before);
                    break;
                }
                before = node;
            }
            head = item.MultiListHead;
        }
    }

    /// <summary>The chain search of 009D13A0 / 009D1430: the first node of the object's chain whose +0x10 is the list,
    /// with the chain node before it (null when it is the head).</summary>
    internal static EnbMultiListNode? FindOnChain(IEnbMultiListObject obj, object list, out EnbMultiListNode? before)
    {
        before = null;
        for (var node = obj.MultiListHead; node is not null; node = node.ChainNext)
        {
            if (node.List == list) return node;
            before = node;
        }
        before = null;
        return null;
    }

    /// <summary>The unlink of 009D13A0 / 009D1430 / 009D0F50: the next node's +0 gets the node's +0, the previous node's
    /// +4 the node's +4, the node taken off the object's chain (the head or the node before it), then freed to the
    /// pool.</summary>
    internal static void UnlinkNode(IEnbMultiListObject obj, EnbMultiListNode node, EnbMultiListNode? before)
    {
        node.Next!.Prev = node.Prev;
        node.Prev!.Next = node.Next;
        if (before is null) obj.MultiListHead = node.ChainNext;
        else before.ChainNext = node.ChainNext;
        EnbMultiListNodePool.Free(node);
    }
}
