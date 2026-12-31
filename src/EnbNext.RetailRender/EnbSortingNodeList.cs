namespace EnbNext.RetailRender;

/// <summary>The sorting renderer's intrusive node list (0xC bytes: +4 head, +8 tail; the nodes link through +0 next,
/// +4 prev, +8 owner): the free list 00C0B700 and the sorting list 00C0B728.</summary>
public sealed class EnbSortingNodeList
{
    /// <summary>+4: the first node.</summary>
    public EnbSortingNode? Head;
    /// <summary>+8: the last node.</summary>
    public EnbSortingNode? Tail;

    /// <summary>00984B60(list, node): the node linked in front of the head (owner = the list; an empty list gets it as
    /// head and tail with both links cleared).</summary>
    public void PushHead(EnbSortingNode node)
    {
        node.Owner = this;
        var head = Head;
        if (head is not null)
        {
            node.Owner = head.Owner;
            node.Next = head;
            node.Prev = head.Prev;
            if (head.Prev is not null) head.Prev.Next = node;
            head.Prev = node;
            if (node.Owner!.Head == head) node.Owner.Head = node;
            Head = node;
            return;
        }
        Tail = node;
        Head = node;
        node.Next = null;
        node.Prev = null;
    }

    /// <summary>00982C50's tail insertion: owner = the list; an empty list gets the node as head and tail with both
    /// links cleared; otherwise it goes after the tail (owner = the tail's owner, prev = the tail, next = the tail's
    /// next) and becomes the tail.</summary>
    public void AddTail(EnbSortingNode node)
    {
        node.Owner = this;
        var tail = Tail;
        if (tail is null)
        {
            Head = node;
            Tail = node;
            node.Next = null;
            node.Prev = null;
            return;
        }
        node.Prev = tail;
        node.Owner = tail.Owner;
        node.Next = tail.Next;
        if (tail.Next is not null) tail.Next.Prev = node;
        tail.Next = node;
        if (node.Owner!.Tail == tail) node.Owner.Tail = node;
        Tail = node;
    }

    /// <summary>00982C50's insertion in front of a linked node: next = it, owner = its owner, prev = its prev (whose next
    /// becomes the node), its prev = the node, and the owner's head moves when it was the head.</summary>
    public static void InsertBefore(EnbSortingNode node, EnbSortingNode before)
    {
        node.Next = before;
        node.Owner = before.Owner;
        node.Prev = before.Prev;
        if (before.Prev is not null) before.Prev.Next = node;
        before.Prev = node;
        if (node.Owner!.Head == before) node.Owner.Head = node;
    }

    /// <summary>00984AC0(node): nothing without an owner; the owner's head: owner cleared, the head moved to its next (and
    /// that node's prev cleared, or the tail cleared when none); the owner's tail: owner cleared, the tail moved to its
    /// prev (and that node's next cleared, or the head cleared when none); otherwise the neighbours linked past it and
    /// the owner cleared. The node's own next / prev are left as they were. SortingRendererFlush 00984120 inlines the
    /// same three cases (00984BC0 for the head, 00984C50 for the tail).</summary>
    public static void Unlink(EnbSortingNode node)
    {
        var owner = node.Owner;
        if (owner is null) return;
        if (owner.Head == node)
        {
            node.Owner = null;
            var next = node.Next;
            owner.Head = next;
            if (next is null) owner.Tail = null;
            else next.Prev = null;
        }
        else if (owner.Tail == node)
        {
            node.Owner = null;
            var prev = node.Prev;
            owner.Tail = prev;
            if (prev is null) owner.Head = null;
            else prev.Next = null;
        }
        else
        {
            if (node.Next is not null) node.Next.Prev = node.Prev;
            if (node.Prev is not null) node.Prev.Next = node.Next;
            node.Owner = null;
        }
    }
}
