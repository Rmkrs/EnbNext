using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A node of a group's std::list of gadgets (0xC bytes: +0 next, +4 previous, +8 the gadget); the list's sentinel
/// has none. Managed: it holds a gadget. A node taken out keeps its links, as retail's freed one does until the block is
/// given again: an iterator that stands on it goes on from there. Type: +0xC.</summary>
public sealed class EnbGadgetNode
{
    internal EnbGadgetNode Next;
    internal EnbGadgetNode Previous;
    internal readonly EnbGadget? Gadget;

    internal EnbGadgetNode(EnbGadget? gadget)
    {
        Next = Previous = this;
        Gadget = gadget;
    }

    internal void InsertBefore(EnbGadgetNode at)
    {
        Next = at;
        Previous = at.Previous;
        at.Previous = this;
        Previous.Next = this;
    }

    internal void Unlink()
    {
        Previous.Next = Next;
        Next.Previous = Previous;
    }
}

/// <summary>The gadgets of one group in the order they get the mouse: the std::list (+4 the sentinel, +8 the size), here
/// with the map entry it lies in (0x14 bytes in retail: +0 the next in the bucket, +4 the group). The front and the rear group
/// are fields of the manager and in no bucket. Type: +0x14.</summary>
public sealed class EnbGadgetGroup
{
    internal EnbGadgetGroup? Next;
    internal nuint Key;
    internal readonly EnbGadgetNode End = new(null);

    /// <summary>+8 of the list: how many.</summary>
    public int Count { get; internal set; }
}

/// <summary>A node of the manager's std::list of group lists (0xC bytes; +8 the address of the group's list). Managed: the
/// list it names holds managed gadgets. Type: +0xC.</summary>
public sealed class EnbGadgetGroupNode
{
    internal EnbGadgetGroupNode Next;
    internal EnbGadgetGroupNode Previous;
    internal readonly EnbGadgetGroup? Group;

    internal EnbGadgetGroupNode(EnbGadgetGroup? group)
    {
        Next = Previous = this;
        Group = group;
    }

    internal void InsertBefore(EnbGadgetGroupNode at)
    {
        Next = at;
        Previous = at.Previous;
        at.Previous = this;
        Previous.Next = this;
    }

    internal void Unlink()
    {
        Previous.Next = Next;
        Next.Previous = Previous;
    }
}

/// <summary>The gadget list manager (0x4C bytes, constructor 006611B0, gadget_list_manager.cpp): a view's +0x2C. +0 the groups
/// from front to rear, +0xC the map from a group's key to its list, +0x24 the front group and +0x30 the rear one of every window,
/// +0x3C the gadgets under the mouse. Its nodes, entries and lists are managed: they hold gadgets. Type: +0x4C.</summary>
public sealed class EnbGadgetListManager
{
    /// <summary>00B8CB7C: gadget_list_manager.cpp.</summary>
    private const uint File = 0x00B8CB7C;

    /// <summary>+4: the sentinel of the groups.</summary>
    internal readonly EnbGadgetGroupNode End00 = new(null);
    /// <summary>+8: how many groups are in the list.</summary>
    public int GroupCount { get; private set; }
    /// <summary>+0x14..+0x1C: the buckets (00AF9C0C the STL's counts, the first not below 100).</summary>
    private EnbGadgetGroup?[] _buckets = new EnbGadgetGroup?[EnbSignalMap.BucketCount(100)];
    /// <summary>+0x20: the entries. One stays when its last gadget goes (006617E0 takes only the group's node out of the list): a
    /// new window at the address of a freed one finds it again, and the destructor frees them.</summary>
    public uint EntryCount { get; private set; }
    /// <summary>+0x24: the flag 0x1000's gadgets.</summary>
    public readonly EnbGadgetGroup Front24 = new();
    /// <summary>+0x30: the flag 0x2000's.</summary>
    public readonly EnbGadgetGroup Rear30 = new();
    /// <summary>+0x3C: the gadgets under the mouse, front first (0065F780).</summary>
    public EnbStdVector<EnbGadget> UnderMouse3C = new();

    /// <summary>006611B0: the front group, then the rear one.</summary>
    public EnbGadgetListManager()
    {
        new EnbGadgetGroupNode(Front24).InsertBefore(End00);
        new EnbGadgetGroupNode(Rear30).InsertBefore(End00);
        GroupCount = 2;
    }

    /// <summary>00661430, the destructor: the front and the rear group out of the list; a group left is asserted ("GroupLists.empty()"
    /// 00B8CB64, line 0x37); then all storage freed.</summary>
    public void Destroy()
    {
        TakeOut(Front24);
        TakeOut(Rear30);
        if (GroupCount != 0) EnbRetailReport.ReportAssertionFailure(0x00B8CB64, File, 0x37);
        UnderMouse3C.Tidy();
        Clear(Rear30);
        Clear(Front24);
        foreach (ref var bucket in _buckets.AsSpan()) bucket = null;
        EntryCount = 0;
        End00.Next = End00.Previous = End00;
        GroupCount = 0;
    }

    private static void Clear(EnbGadgetGroup group)
    {
        group.End.Next = group.End.Previous = group.End;
        group.Count = 0;
    }

    /// <summary>list::remove on the groups; the last node taken out.</summary>
    private EnbGadgetGroupNode? TakeOut(EnbGadgetGroup group)
    {
        EnbGadgetGroupNode? taken = null;
        for (var node = End00.Next; node != End00; node = node.Next)
        {
            if (node.Group != group) continue;
            node.Unlink();
            GroupCount--;
            taken = node;
        }
        return taken;
    }

    /// <summary>00661F60(group) -&gt; its list, made when there is none. (Retail makes an empty list with its map entry on the stack for every call
    /// and frees it again; nothing of it is seen.)</summary>
    private EnbGadgetGroup FindOrAdd(nuint key)
    {
        EnsureCapacity(EntryCount + 1);
        nuint bucket = key % (uint)_buckets.Length;
        for (var group = _buckets[bucket]; group is not null; group = group.Next)
            if (group.Key == key) return group;
        var added = new EnbGadgetGroup { Key = key, Next = _buckets[bucket] };
        _buckets[bucket] = added;
        EntryCount++;
        return added;
    }

    /// <summary>00662A80(count): more entries than buckets: the next count of the STL, every entry to the front of its new
    /// bucket.</summary>
    private void EnsureCapacity(uint count)
    {
        uint old = (uint)_buckets.Length;
        if (old >= count) return;
        uint size = EnbSignalMap.BucketCount(count);
        if (old >= size) return;
        var buckets = new EnbGadgetGroup?[size];
        for (uint i = 0; i < old; i++)
        {
            while (_buckets[i] is { } group)
            {
                _buckets[i] = group.Next;
                nuint to = group.Key % size;
                group.Next = buckets[to];
                buckets[to] = group;
            }
        }
        _buckets = buckets;
    }

    /// <summary>00661610(group): its list to the front, behind the front group of every window; true. False for a group without gadgets
    /// or one that is there already.</summary>
    public bool BringToFront(nuint key)
    {
        var group = FindOrAdd(key);
        if (group.Count == 0) return false;
        if (End00.Next.Next.Group == group) return false;
        // 00661667 frees the node and 0066168A asks for one of the same size with nothing in between: the heap gives that very
        // block. The node is managed (it names the list of managed gadgets), so it goes back itself (managed-exceptions.md).
        var node = TakeOut(group) ?? new EnbGadgetGroupNode(group);
        node.InsertBefore(End00.Next.Next);
        GroupCount++;
        return true;
    }

    /// <summary>00661B40(list): a group's list behind the front group.</summary>
    private void AddGroup(EnbGadgetGroup group)
    {
        new EnbGadgetGroupNode(group).InsertBefore(End00.Next.Next);
        GroupCount++;
    }

    /// <summary>00661BB0(gadget, make): none: reported ("!gadget" 00B76BEC, line 0xA9), none. The rear group for the flag
    /// 0x2000, the front one for 0x1000, else its group's: an empty one goes into the list when it is to be made, else it is
    /// asserted ("add" 00B7E4E4, line 0xBC).</summary>
    private EnbGadgetGroup? GroupOf(EnbGadget? gadget, bool make)
    {
        if (gadget is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0xA9);
            return null;
        }
        if ((gadget.Flags2C >> 13 & 1) != 0) return Rear30;
        if ((gadget.Flags2C >> 12 & 1) != 0) return Front24;
        var group = FindOrAdd(gadget.Group08);
        if (group.Count != 0) return group;
        if (make) AddGroup(group);
        else EnbRetailReport.ReportAssertionFailure(0x00B7E4E4, File, 0xBC);
        return group;
    }

    /// <summary>00661700(gadget): into its group before the first gadget with a higher sort. One that stands there before that point is
    /// reported (00B8CBBC, line 0x5A) and not added again; no group is reported ("!list" 00B70D00, line 0x54).</summary>
    public void Add(EnbGadget? gadget)
    {
        var group = GroupOf(gadget, true);
        if (group is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B70D00, File, 0x54);
            return;
        }
        var at = group.End.Next;
        for (; at != group.End; at = at.Next)
        {
            if (gadget!.Sort0C < at.Gadget!.Sort0C) break;
            if (at.Gadget != gadget) continue;
            EnbRetailReport.ReportFailIfTriggered(0x00B8CBBC, File, 0x5A);
            return;
        }
        new EnbGadgetNode(gadget).InsertBefore(at);
        group.Count++;
    }

    /// <summary>006617E0(gadget): the gadgets under the mouse forgotten; out of its group (not there: asserted, 00B8CBD0, line 0x6A); a window's group
    /// without gadgets goes out of the list. No group: reported (line 0x63).</summary>
    public void Remove(EnbGadget? gadget)
    {
        var group = GroupOf(gadget, false);
        if (group is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B70D00, File, 0x63);
            return;
        }
        UnderMouse3C.Erase(0, UnderMouse3C.Count);
        int count = group.Count;
        for (var node = group.End.Next; node != group.End; node = node.Next)
        {
            if (node.Gadget != gadget) continue;
            node.Unlink();
            group.Count--;
        }
        if (count == group.Count) EnbRetailReport.ReportAssertionFailure(0x00B8CBD0, File, 0x6A);
        if (group.Count == 0 && group != Front24 && group != Rear30) TakeOut(group);
    }

    /// <summary>00661940(name): the first gadget with that name (+0x24); no name: reported ("!name" 00B74B34, line
    /// 0x76).</summary>
    public unsafe EnbGadget? FindByName(byte[]? name)
    {
        if (name is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B74B34, File, 0x76);
            return null;
        }
        int end = Array.IndexOf(name, (byte)0);
        var text = end < 0 ? name.AsSpan() : name.AsSpan(0, end);
        var at = new EnbGadgetIterator(this);
        while (at.Current() is { } gadget)
        {
            if (gadget.Name24 != null && EnbGadget.TextOf(gadget.Name24).SequenceEqual(text)) return gadget;
            at.Next();
        }
        return null;
    }

    /// <summary>00661AA0(enabled only, front) (raw): the first of the gadgets under the mouse that still is (flag 4), whose flag 0x10 is
    /// <paramref name="front"/>, enabled (vt+0x60) when asked. An empty place is reported (line 0x8A).</summary>
    public EnbGadget? FindUnderMouse(bool enabledOnly, bool front)
    {
        for (int i = 0; i < UnderMouse3C.Count; i++)
        {
            var gadget = UnderMouse3C[i];
            if (gadget is null) EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x8A);
            else if ((!enabledOnly || gadget.IsEnabled()) && (gadget.Flags2C >> 2 & 1) != 0
                && (gadget.Flags2C >> 4 & 1) != 0 == front) return gadget;
        }
        return null;
    }
}

/// <summary>The walk over a manager's gadgets, front group first (0xC bytes: +0 the manager, +4 the group's node, +8 the
/// gadget's node; 00661D20..00661E80). Type: +0xC.</summary>
public struct EnbGadgetIterator
{
    private const uint File = 0x00B8CB7C;
    private readonly EnbGadgetListManager? _manager;
    private EnbGadgetGroupNode? _group;
    private EnbGadgetNode? _gadget;

    /// <summary>00661D20(manager): at the first gadget. No manager: reported (00B8CBEC, line 0xD9).</summary>
    public EnbGadgetIterator(EnbGadgetListManager? manager)
    {
        _manager = manager;
        if (manager is null) EnbRetailReport.ReportFailIfTriggered(0x00B8CBEC, File, 0xD9);
        else NextGroup(true);
    }

    /// <summary>00661DA0(from the start): the first gadget of the next group that has one.</summary>
    private bool NextGroup(bool start)
    {
        var end = _manager!.End00;
        for (_group = start ? end.Next : _group!.Next; _group != end; _group = _group.Next)
        {
            var sentinel = _group.Group!.End;
            _gadget = sentinel.Next;
            if (_gadget != sentinel) return true;
        }
        return false;
    }

    /// <summary>00661E10: the next gadget (reported at line 0xFF without a manager).</summary>
    public void Next()
    {
        if (_manager is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CBEC, File, 0xFF);
            return;
        }
        if (_group == _manager.End00) return;
        _gadget = _gadget!.Next;
        if (_gadget == _group!.Group!.End) NextGroup(false);
    }

    /// <summary>00661E80: the gadget, none at the end (reported at line 0x10D without a manager).</summary>
    public readonly EnbGadget? Current()
    {
        if (_manager is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CBEC, File, 0x10D);
            return null;
        }
        return _group == _manager.End00 ? null : _gadget!.Gadget;
    }
}
