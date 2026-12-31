using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>Retail's singly linked list (0xC bytes: vtable, +4 the head, +8 the tail) as the asset manager holds its Font3D data in
/// (+0x4058, vtable 00B10B08, nine slots). Its nodes come from the pool 00C1CD60 of all such lists. The same template as
/// EnbNext.Engine's EnbViewInterfaceList.</summary>
public sealed class EnbSList<T> where T : class
{
    /// <summary>+4.</summary>
    public EnbBridgeMeshPoolNode? Head;
    /// <summary>+8.</summary>
    public EnbBridgeMeshPoolNode? Tail;

    // The allocate inline in 0091F640 / 0091F760 (and 00430370), with the node's constructor: +4 the data, +0 0.
    private static EnbBridgeMeshPoolNode NewNode(object? data)
    {
        var node = EnbBridgeMeshPoolNode.Allocate();
        node.Value4 = data;
        node.Next0 = null;
        return node;
    }

    /// <summary>The data of a node.</summary>
    public static T DataOf(EnbBridgeMeshPoolNode node) => Unsafe.As<T>(node.Value4!);

    /// <summary>vt+4 = 0091F5D0(source): false for an empty source; else its data in front of this list's, in the source's
    /// order: the first through vt+8, each other one behind the node before it. The tail is only set by vt+8.</summary>
    public bool AddHeadList(EnbSList<T> source)
    {
        var from = source.Head;
        if (from is null) return false;
        EnbBridgeMeshPoolNode? last = null;
        for (; from is not null; from = from.Next0)
        {
            if (last is null)
            {
                AddHead(DataOf(from));
                last = Head;
            }
            else
            {
                var node = NewNode(from.Value4);
                node.Next0 = last.Next0;
                last.Next0 = node;
                last = node;
            }
        }
        return true;
    }

    /// <summary>vt+8 = 0091F640(data): false for null; else a node in front of the head; the tail too when there was none.</summary>
    public bool AddHead(T? data)
    {
        if (data is null) return false;
        var node = NewNode(data);
        node.Next0 = Head;
        Head = node;
        Tail ??= node;
        return true;
    }

    /// <summary>vt+0xC = 0091F730(source): false for an empty source; else each of its data through vt+0x10.</summary>
    public bool AddTailList(EnbSList<T> source)
    {
        var from = source.Head;
        if (from is null) return false;
        do
        {
            AddTail(DataOf(from));
            from = from.Next0;
        }
        while (from is not null);
        return true;
    }

    /// <summary>vt+0x10 = 0091F760(data): false for null; else a node behind the tail (an empty list: head and tail).</summary>
    public bool AddTail(T? data)
    {
        if (data is null) return false;
        var node = NewNode(data);
        if (Head is null) Head = node;
        else Tail!.Next0 = node;
        Tail = node;
        return true;
    }

    /// <summary>vt+0x14 = 0091F860: the head's data, its node freed (null for an empty list); the last one clears the tail.</summary>
    public T? RemoveHead()
    {
        var node = Head;
        if (node is null) return null;
        Head = node.Next0;
        if (Head is null) Tail = null;
        var data = DataOf(node);
        EnbBridgeMeshPoolNode.Free(node);
        return data;
    }

    /// <summary>vt+0x18 = 0091F8C0: the tail's data removed through vt+0x1C (which takes the first node with that data).</summary>
    public T? RemoveTail()
    {
        if (Head is null) return null;
        var data = DataOf(Tail!);
        return Remove(data) ? data : null;
    }

    /// <summary>vt+0x1C = 0091F8E0(data): false for null or an empty list; the head's data goes through vt+0x14; else the first
    /// later node with the data unlinked and freed (the tail moves to the node before it).</summary>
    public bool Remove(T? data)
    {
        if (data is null || Head is null) return false;
        var before = Head;
        if (ReferenceEquals(before.Value4, data)) return RemoveHead() is not null;
        for (var next = before.Next0; next is not null && !ReferenceEquals(next.Value4, data); next = next.Next0) before = next;
        var node = before.Next0;
        if (node is null) return false;
        before.Next0 = node.Next0;
        if (node == Tail) Tail = before;
        EnbBridgeMeshPoolNode.Free(node);
        return true;
    }

    /// <summary>vt+0x20 = 0091F970, and the destructor vt+0 = 0091F050: every node freed from the head on, head and tail 0. The
    /// data is not released.</summary>
    public void RemoveAll()
    {
        for (var node = Head; node is not null;)
        {
            var next = node.Next0;
            EnbBridgeMeshPoolNode.Free(node);
            node = next;
        }
        Tail = null;
        Head = null;
    }
}
