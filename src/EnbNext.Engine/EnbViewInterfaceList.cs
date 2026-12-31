using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An object a view-interface list holds (its class is not ported; the slots the bridge mesh's 005B9A20 calls).</summary>
public interface IEnbViewInterfaceObject
{
    /// <summary>vt+0x5C(): its key.</summary>
    int Slot5C();
    /// <summary>vt+0x40(flag).</summary>
    void Slot40(bool flag);
}

/// <summary>The view-interface list (a singly linked list over the view-interface node pool; vtable 00AF321C, 13
/// slots): +4 the head node, +8 the tail node. The bridge interface mesh holds one at +0x20. Type: +0xC.</summary>
public sealed class EnbViewInterfaceList
{
    /// <summary>+4</summary>
    public EnbBridgeMeshPoolNode? Head4;
    /// <summary>+8</summary>
    public EnbBridgeMeshPoolNode? Tail8;

    /// <summary>FreeMemory of the scalar deleting destructor.</summary>
    public bool Freed { get; private set; }

    /// <summary>vt+0 = 005BA550(flags): each node back to the pool (00430450), +8 = +4 = 0; flags bit 0 -&gt; freed.</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        var node = Head4;
        while (node is not null)
        {
            var next = node.Next0;
            EnbBridgeMeshPoolNode.Free(node);
            node = next;
        }
        Tail8 = null;
        Head4 = null;
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>vt+4 = 005BA5F0(list): the list's head none -&gt; 0. Else the first value through vt+8 (AddHead), then each
    /// following value in a pool node (00430370) linked after the previous one (the tail is not moved); 1.</summary>
    public bool CopyFrom(EnbViewInterfaceList list)
    {
        var from = list.Head4;
        if (from is null) return false;
        EnbBridgeMeshPoolNode? previous = null;
        for (; from is not null; from = from.Next0)
        {
            EnbBridgeMeshPoolNode? node;
            if (previous is null)
            {
                AddHead(from.View4);
                node = Head4;
            }
            else
            {
                node = EnbBridgeMeshPoolNode.Allocate();
                node.Next0 = null;
                node.Value4 = from.Value4;
                node.Next0 = previous.Next0;
                previous.Next0 = node;
            }
            previous = node;
        }
        return true;
    }

    /// <summary>vt+8 = 005BA680(value): no value -&gt; 0. A pool node (inline 00430370) with +4 the value, +0 = the head,
    /// the head = it, the tail = it when none; 1.</summary>
    public bool AddHead(IEnbViewInterfaceObject? value)
    {
        if (value is null) return false;
        var node = EnbBridgeMeshPoolNode.Allocate();
        node.Value4 = value;
        node.Next0 = null;
        node.Next0 = Head4;
        Head4 = node;
        if (Tail8 is null) Tail8 = node;
        return true;
    }

    /// <summary>vt+0xC = 005BA800(list): the list's head none -&gt; 0; else each value through vt+0x10 (AddTail); 1.</summary>
    public bool AddTailList(EnbViewInterfaceList list)
    {
        var node = list.Head4;
        if (node is null) return false;
        do
        {
            AddTail(node.View4);
            node = node.Next0;
        } while (node is not null);
        return true;
    }

    /// <summary>vt+0x10 = 005BA840(value): no value -&gt; 0. A pool node with the value; no head -&gt; head = tail = it,
    /// else the tail's next = it and the tail = it; 1.</summary>
    public bool AddTail(IEnbViewInterfaceObject? value)
    {
        if (value is null) return false;
        var node = EnbBridgeMeshPoolNode.Allocate();
        node.Value4 = value;
        node.Next0 = null;
        if (Head4 is null)
        {
            Tail8 = node;
            Head4 = node;
        }
        else
        {
            Tail8!.Next0 = node;
            Tail8 = node;
        }
        return true;
    }

    /// <summary>vt+0x14 = 005BA9C0: no head -&gt; 0. The head = its next (none -&gt; the tail = 0), the old head's value
    /// returned and its node back to the pool.</summary>
    public IEnbViewInterfaceObject? RemoveHead()
    {
        var node = Head4;
        if (node is null) return null;
        var next = node.Next0;
        Head4 = next;
        if (next is null) Tail8 = null;
        var value = node.View4;
        EnbBridgeMeshPoolNode.Free(node);
        return value;
    }

    /// <summary>vt+0x18 = 005BAA00: no head -&gt; 0; v = the tail's value; vt+0x1C(v) true -&gt; v, else 0.</summary>
    public IEnbViewInterfaceObject? RemoveTail()
    {
        if (Head4 is null) return null;
        var value = Tail8!.View4;
        return Remove(value) ? value : null;
    }

    /// <summary>vt+0x1C = 005BAA30(value): no value or no head -&gt; false. The head's value -&gt; vt+0x14 (RemoveHead) not
    /// 0. Else the node before the first with the value (from the head); found -&gt; unlinked (the tail = the one before
    /// when it was the tail), back to the pool, true; else false.</summary>
    public bool Remove(IEnbViewInterfaceObject? value)
    {
        if (value is null || Head4 is not { } before) return false;
        if (before.Value4 == value) return RemoveHead() is not null;
        for (var at = before.Next0; at is not null && at.Value4 != value; at = at.Next0) before = at;
        var node = before.Next0;
        if (node is not null && node.Value4 == value)
        {
            before.Next0 = node.Next0;
            if (node == Tail8) Tail8 = before;
            EnbBridgeMeshPoolNode.Free(node);
            return true;
        }
        return false;
    }

    /// <summary>vt+0x20 = 005BAAC0: each node back to the pool, +8 = +4 = 0.</summary>
    public void RemoveAll()
    {
        var node = Head4;
        if (node is not null)
        {
            do
            {
                var next = node.Next0;
                EnbBridgeMeshPoolNode.Free(node);
                node = next;
            } while (node is not null);
        }
        Tail8 = null;
        Head4 = null;
    }

    /// <summary>vt+0x24 = 005BAB10(value, before): no value -&gt; false. No before, no head or the head's value is before
    /// -&gt; vt+8 (AddHead). Else the node p before the first whose value is before; found -&gt; a pool node with the value
    /// linked after p, true; else false.</summary>
    public bool InsertBefore(IEnbViewInterfaceObject? value, IEnbViewInterfaceObject? before)
    {
        if (value is null) return false;
        if (before is null || Head4 is not { } p || p.Value4 == before) return AddHead(value);
        for (var at = p.Next0; at is not null && at.Value4 != before; at = at.Next0) p = at;
        var next = p.Next0;
        if (next is not null && next.Value4 == before)
        {
            var node = EnbBridgeMeshPoolNode.Allocate();
            node.Value4 = value;
            node.Next0 = null;
            node.Next0 = p.Next0;
            p.Next0 = node;
            return true;
        }
        return false;
    }

    /// <summary>vt+0x28 = 005BABD0(value, after): no value -&gt; 0. No after or no head -&gt; vt+8 (AddHead). The first node
    /// with the value after (none -&gt; 0); the tail -&gt; vt+0x10 (AddTail); else a pool node with the value linked after
    /// it; 1.</summary>
    public bool InsertAfter(IEnbViewInterfaceObject? value, IEnbViewInterfaceObject? after)
    {
        if (value is null) return false;
        if (after is null || Head4 is not { } at) return AddHead(value);
        while (at.Value4 != after)
        {
            at = at.Next0!;
            if (at is null) return false;
        }
        if (at == Tail8) return AddTail(value);
        var node = EnbBridgeMeshPoolNode.Allocate();
        node.Value4 = value;
        node.Next0 = null;
        node.Next0 = at.Next0;
        at.Next0 = node;
        return true;
    }

    /// <summary>vt+0x2C = 005BAC90: the head is none.</summary>
    public bool IsEmpty() => Head4 is null;

    /// <summary>vt+0x30 = 005BACB0: the nodes counted from the head.</summary>
    public int Count()
    {
        int n = 0;
        for (var node = Head4; node is not null; node = node.Next0) n++;
        return n;
    }
}
