using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The bridge's interface mesh (the bridge's +8; 0x74, constructor 005B8120, vtable 00AF31DC; the ui mesh source
/// 00B8200C): +0x1C its model (a reference held), +0x2C the 0x18 HAnimComboClass 00931630 makes, +0x30 its own list
/// (<see cref="EnbBridgeMeshList"/>), +0x4C the entry vector (VectorClass of list pointers, vtable 00AF31FC), +0x5C the
/// flag vector (VectorClass of bytes, vtable 00AF31E0), +0x6C the entry count, +0x70.</summary>
public sealed partial class EnbBridgeInterfaceMesh
{
    /// <summary>+4: the observers (a DynamicVectorClass of observer pointers, vtable 00AEA984; 0049E890(2): 2 slots,
    /// growth step 2); the bridge registers itself in its constructor 0053B040.</summary>
    public readonly EnbDynamicVectorClass<IEnbBridgeMeshObserver?> Observers04 = EnbDynamicVectorClass<IEnbBridgeMeshObserver?>.Sized(2);
    /// <summary>+0x20: the view-interface list (vtable 00AF321C; +0x24 its head, +0x28 its tail).</summary>
    public readonly EnbViewInterfaceList Chain20 = new();
    /// <summary>+0x1C: the model the asset manager's Create_Render_Obj (vt+0x14) gave for the name.</summary>
    public EnbRenderObjClass? Model1C;
    /// <summary>+0x2C: the 0x18 HAnimComboClass (00931630: vtable 00B10ED0, growth step 10).</summary>
    public EnbHAnimComboClass? HAnimCombo2C;
    /// <summary>+0x30: the mesh's own list (head sentinel +0x34, tail +0x40).</summary>
    public readonly EnbBridgeMeshList List30 = new();
    /// <summary>+0x4C: the entries (+0x50 the array, +0x54 its size, +0x58 valid, +0x59 allocated).</summary>
    public readonly EnbBridgeVector<EnbBridgeMeshList?> Entries4C = new();
    /// <summary>+0x5C: one byte per entry (+0x60 the array, +0x64 its size, +0x68 valid, +0x69 allocated).</summary>
    public readonly EnbBridgeVector<byte> Flags5C = new();
    /// <summary>+0x6C: the entry count.</summary>
    public int Count6C;
    /// <summary>+0x70.</summary>
    public int Field70;

    /// <summary>005B8120(this, name, count) (thiscall), with the 0x74 AllocateMemory of its callers: 0049E890(+4, 2),
    /// +0x1C = 0, +0x20 (vtable 00AF321C) +0x24..+0x2C = 0, the +0x30 list (its head +0x34 and tail +0x40, the tail
    /// linked after the head), +0x4C / +0x5C empty vectors (valid 1, allocated 0), +0x6C = +0x70 = 0, then
    /// 005B8850(name, count).</summary>
    public EnbBridgeInterfaceMesh(string? name, int count) => Load(name, count);

    /// <summary>005B8640 (fastcall), the destructor: 005B8850(0, 0); the +0x5C and +0x4C vectors cleared (005BB080 /
    /// 005BAE50: an own array freed, allocated 0, size 0); the +0x30 list destroyed (its members unlinked, then the tail and
    /// the head); the +0x24 chain's nodes returned to the view-interface node pool (AcquireAllocatorSpinLock on
    /// ViewInterfaceNodeAllocatorLock, each node onto FreeViewInterfaceNodeHead, the free count + 1), +0x28 = +0x24 = 0;
    /// then 0049E950 on +4: while it has observers, the last one's vt+4(+4) (each detaches itself; a count that did not drop
    /// -&gt; ReportAssertionFailure("num &gt; Observers.Count" 00B72C38, 00B72C54, 0x66) and on), then its array freed when
    /// own, +0xD = 0, +8 = 0.</summary>
    public void Destroy()
    {
        Load(null, 0);
        Flags5C.Clear();
        Entries4C.Clear();
        List30.Destruct();
        var node = Chain20.Head4;
        while (node is not null)
        {
            var next = node.Next0;
            EnbBridgeMeshPoolNode.Free(node);
            node = next;
        }
        Chain20.Tail8 = null;
        Chain20.Head4 = null;
        var observers = Observers04;
        int count;
        while ((count = observers.ActiveCount) != 0)
        {
            observers[count - 1]!.Detach(observers);
            if (count <= observers.ActiveCount)
                EnbRetailReport.ReportAssertionFailure(0x00B72C38, 0x00B72C54, 0x66);
        }
        observers.VectorDestruct();
    }

    /// <summary>The writers' common tail (005B95E0 and the rest): the item's +0x18 = the entry; its +4 node unlinked when
    /// both its links are set, then linked after the entry list's tail's previous (+0x50[entry] +0x18), before the tail.</summary>
    private T Queue<T>(T item, int entry) where T : EnbBridgeMeshItem
    {
        item.Entry18 = entry;
        var list = Entries4C.Vector![entry]!;
        EnbIniListNode.LinkAfter(list.Tail.Prev!, item.Node04);
        return item;
    }

    /// <summary>005B8DF0(key, name, cycle, deleteSelf, reverse, start, end) (thiscall RET 0x1C, thunk 0040D62A): a 0x30
    /// animation request by name (ConstructUiMeshAnimationRequest 00413A66), +0x1C = the key, its +4 unlinked when both
    /// links are set, then linked after the own list's head (+0x34: its next +0x38).</summary>
    public EnbBridgeMeshAnimationItem QueueOwnAnimation(int key, string? name, byte cycle, byte deleteSelf, byte reverse,
        int start, int end)
    {
        var item = EnbBridgeMeshAnimationItem.Construct(this, name, cycle, deleteSelf, reverse, start, end);
        item.Key1C = key;
        EnbIniListNode.LinkAfter(List30.Head, item.Node04);
        return item;
    }

    /// <summary>QueueUiMeshAnimation 005B8EE0(entry, key, name, cycle, deleteSelf, reverse, start, end) (thiscall RET 0x20,
    /// thunk 004110F9): a 0x30 animation request by name (00413A66), +0x18 = the entry, +0x1C = the key, queued on the
    /// entry as the other writers.</summary>
    public EnbBridgeMeshAnimationItem QueueAnimation(int entry, int key, string? name, byte cycle, byte deleteSelf,
        byte reverse, int start, int end)
    {
        var item = EnbBridgeMeshAnimationItem.Construct(this, name, cycle, deleteSelf, reverse, start, end);
        item.Key1C = key;
        return Queue(item, entry);
    }

    /// <summary>005B8FF0(entry, key, anim, cycle, deleteSelf, reverse, start, end) (thiscall RET 0x20): a 0x30 animation
    /// request with the animation (005DCF00), +0x18 = the entry, +0x1C = the key, queued on the entry.</summary>
    public EnbBridgeMeshAnimationItem QueueAnimation(int entry, int key, EnbHAnimClass? anim, byte cycle, byte deleteSelf,
        byte reverse, int start, int end)
    {
        var item = EnbBridgeMeshAnimationItem.Construct(this, anim, cycle, deleteSelf, reverse, start, end);
        item.Key1C = key;
        return Queue(item, entry);
    }

    /// <summary>005B9A20(key, flag) (thiscall RET 8): each node of the +0x20 list from its head (+0x24): its object's
    /// vt+0x5C equal to the key -&gt; its vt+0x40(flag == 0).</summary>
    public void ShowChainObjects(int key, byte flag)
    {
        for (var node = Chain20.Head4; node is not null; node = node.Next0)
            if (node.View4!.Slot5C() == key) node.View4!.Slot40(flag == 0);
    }

    /// <summary>005B8B40(name) (thiscall RET 4): +0x1C vt+0x70 (Get_Sub_Object_By_Name, the result referenced); found -&gt;
    /// it. Else strdup of the name; its first '.' with a byte after it: cut there, p = +0x1C vt+0x70(the part before); p
    /// set: +0x1C = p for the recursion on the part after, p released, +0x1C restored; the copy freed (RuntimeHeapFree); the
    /// recursion's result or 0.</summary>
    public EnbRenderObjClass? FindSubObject(string name)
    {
        var found = Model1C!.GetSubObjectByName(name);
        if (found is not null) return found;
        int dot = name.IndexOf('.');
        if (dot < 0 || dot + 1 >= name.Length) return null;
        var parent = Model1C.GetSubObjectByName(name.AsSpan(0, dot));
        if (parent is null) return null;
        var saved = Model1C;
        Model1C = parent;
        var result = FindSubObject(name[(dot + 1)..]);
        Model1C.ReleaseRef();
        Model1C = saved;
        return result;
    }

    /// <summary>005B9D80(name, texture) (thiscall RET 8): 005B8B40(name); none -&gt; ReportAssertionFailure(00B78C78,
    /// 00B8200C, 0x1BE) and on; 00495FD0(it, texture, 0) (<see cref="EnbClientAvatarObject.ReplaceMaterialTexture"/>); it
    /// released (a null one faults as in retail).</summary>
    public void SetSubObjectTexture(string name, EnbTextureClass? texture)
    {
        var robj = FindSubObject(name);
        if (robj is null) EnbRetailReport.ReportAssertionFailure(0x00B78C78, 0x00B8200C, 0x1BE);
        EnbClientAvatarObject.ReplaceMaterialTexture(robj, texture, 0);
        robj!.ReleaseRef();
    }

    /// <summary>005B9FB0(name, flag) (thiscall RET 8): 005B8B40(name); none -&gt; ReportAssertionFailure(00B78C78, 00B8200C,
    /// 0x1CD) and return; else its vt+0x184(flag) (Set_Hidden), released.</summary>
    public void SetSubObjectHidden(string name, byte flag)
    {
        var robj = FindSubObject(name);
        if (robj is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, 0x00B8200C, 0x1CD);
            return;
        }
        robj.SetHidden(flag != 0);
        robj.ReleaseRef();
    }

    /// <summary>005BA270(name) (cdecl): LoadAudioResource 0043ED30(name, 2); the result not kept.</summary>
    public static void PlaySound(ReadOnlySpan<byte> name) => EnbRslSoundSystem.LoadAudioResource(name, 2);

    /// <summary>005B92B0 (fastcall): +0x1C's vt+0x38 (RemoveFromScene).</summary>
    public void RemoveModelFromScene() => Model1C!.RemoveFromScene();

    /// <summary>005B9290(scene) (thiscall RET 4): +0x1C's vt+0x34 (AddToScene) with the scene.</summary>
    public void AddModelToScene(IEnbSceneClass scene) => Model1C!.AddToScene(scene);

    /// <summary>005B9930(key) (thiscall RET 4), in the asm order: per entry i below +0x6C (read again each pass): the node
    /// = the entry's head's next, none when its next is 0; while a node: the following node = its next when that and its
    /// next are set, else none; the item = its +0xC; key -1 or the item's +0x1C == key (read before the item's null test),
    /// and an item: its vt+0(1).</summary>
    public void DeleteItems(int key)
    {
        for (int i = 0; i < Count6C; i++)
        {
            var node = Entries4C.Vector![i]!.Head.Next!;
            EnbIniListNode? at = node.Next is not null ? node : null;
            while (at is not null)
            {
                var next = at.Next;
                if (next is null || next.Next is null) next = null;
                var item = ((EnbBridgeMeshMemberNode)at).Item0C;
                at = next;
                if ((key == -1 || item!.Key1C == key) && item is not null)
                    item.ScalarDeletingDestructor();
            }
        }
    }

    /// <summary>005B8850(this, name, count) (thiscall RET 8), in the asm order. A model: its vt+0x38 (RemoveFromScene),
    /// released, +0x1C = 0; the +0x2C combo destroyed (009317C0) and freed, +0x2C = 0; per entry i below +0x6C: while
    /// the entry's head's next is a member (its next set), the member's +0xC object vt+0(1); the entry vt+0(1)
    /// (005BA5C0: 005B8260, freed), +0x50[i] = 0, +0x60[i] = 0; the same member walk over the own list (+0x38); +0x6C =
    /// +0x70 = 0. Then a name: +0x1C = the asset manager (DAT_00BFAEE0) vt+0x14(name); none ->
    /// ReportFailIfTriggered("!InterfaceMesh" 00B7A284, 00B8200C, 0x65); else +0x2C = a new 00931630, +0x6C = count,
    /// +0x4C vt+8(count, 0) and +0x5C vt+8(count, 0) (005BAD70 / 005BAFA0), then per i a new 0x1C list (head and tail
    /// sentinels, the tail linked after the head, vtable 00AF3218) into +0x50[i], +0x60[i] = 0.</summary>
    public void Load(string? name, int count)
    {
        if (Model1C is { } model)
        {
            model.RemoveFromScene();
            model.ReleaseRef();
            var combo = HAnimCombo2C;
            Model1C = null;
            if (combo is not null)
                combo.Destroy();
            HAnimCombo2C = null;
            for (int i = 0; i < Count6C; i++)
            {
                var entry = Entries4C.Vector![i];
                entry!.DeleteMembers();
                entry?.Destruct();
                Entries4C.Vector[i] = null;
                Flags5C.Vector![i] = 0;
            }
            List30.DeleteMembers();
            Count6C = 0;
            Field70 = 0;
        }
        if (name is null) return;
        Model1C = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
        if (Model1C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7A284, 0x00B8200C, 0x65);
            return;
        }
        HAnimCombo2C = new EnbHAnimComboClass();
        Count6C = count;
        Entries4C.Resize(count, null);
        Flags5C.Resize(count, null);
        for (int i = 0; i < Count6C; i++)
        {
            Entries4C.Vector![i] = new EnbBridgeMeshList();
            Flags5C.Vector![i] = 0;
        }
    }
}

/// <summary>The 0x1C list 005B8850 builds per entry (vtable 00AE8014 then 00AF3218; the mesh's own +0x30 is one): +4 the
/// head sentinel (+8 next, +0xC previous), +0x10 the tail sentinel (+0x14 next, +0x18 previous), both vtable 00AE7D54;
/// the tail linked after the head (0048A0E0 first: an unlink when both its links are set).</summary>
public sealed class EnbBridgeMeshList
{
    /// <summary>+4.</summary>
    public readonly EnbIniListNode Head = new();
    /// <summary>+0x10.</summary>
    public readonly EnbIniListNode Tail = new();

    public EnbBridgeMeshList() => EnbIniListNode.LinkAfter(Head, Tail);

    /// <summary>005B8850's member walk: while the head's next has its next set (a member, not the tail), the member's
    /// +0xC object vt+0(1) (its destructor unlinks it); the head's next read again each time.</summary>
    public void DeleteMembers()
    {
        while (Head.Next is { Next: not null } node)
        {
            if (((EnbBridgeMeshMemberNode)node).Item0C is { } item)
                item.ScalarDeletingDestructor();
        }
    }

    /// <summary>005B8260 (the destructor body; vtable back to 00AE8014): while the head's next has both links set, it is
    /// unlinked (its previous's next = its next, its next's previous = its previous, both cleared); then the tail and the
    /// head (vtable 00AE7D54) each unlinked when both its links are set.</summary>
    public void Destruct()
    {
        while (Head.Next is { Next: not null, Prev: not null } node)
            Unlink(node);
        Unlink(Tail);
        Unlink(Head);
    }

    private static void Unlink(EnbIniListNode node)
    {
        if (node.Next is null || node.Prev is null) return;
        node.Prev.Next = node.Next;
        node.Next.Prev = node.Prev;
        node.Prev = null;
        node.Next = null;
    }
}

/// <summary>A member node of <see cref="EnbBridgeMeshList"/>: +4 next, +8 previous, +0xC its object.</summary>
public class EnbBridgeMeshMemberNode : EnbIniListNode
{
    /// <summary>+0xC.</summary>
    public EnbBridgeMeshItem? Item0C;
}

/// <summary>The bridge mesh's queued item, the object a list member carries (its node is the item's own +4, the node's +0xC
/// the item). Base vtable 00AF3278 (vt+0 005B97B0 the scalar deleting destructor, vt+4 005B9790 = 005DCCE0(this, 1, -1) and
/// 1, vt+8 005B96B0 = 1, vt+0xC 005B96D0 = 005DCCE0(this, 2, -1), vt+0x10 005B96F0 = 0). The writers: 005B8DF0 (0x30, the
/// mesh's own list +0x30, +0x1C = the key), 005B8EE0 QueueUiMeshAnimation and 005B8FF0 (0x30), 005B95E0 (0x24, vtable
/// 00AF325C, +0x20), 005B9A70 (0x28, 00AF3290, +0x20, +0x24 a byte), 005B9BC0 (0x28, 00AF32A8, +0x20 a copied string,
/// +0x24), 005B9DF0 (0x28, 00AF32C0, +0x20 a copied string, +0x24 a byte), 005BA0B0 (0x24, 00AF32D8, +0x20 a copied
/// string): each sets +4's vtable 00AF3274, its links 0, +0x10 = the item, +0x14 = the mesh, +0x18 = +0x1C = -1, then +0x18
/// = the entry index and links +4 before the entry list's tail (the entry's +0x18).</summary>
public class EnbBridgeMeshItem
{
    public EnbBridgeMeshItem(EnbBridgeInterfaceMesh mesh)
    {
        Node04 = new EnbBridgeMeshMemberNode { Item0C = this };
        Mesh14 = mesh;
    }

    /// <summary>+4: the item's list node (+8 / +0xC its links, +0x10 the item).</summary>
    public readonly EnbBridgeMeshMemberNode Node04;
    /// <summary>+0x14: the mesh.</summary>
    public EnbBridgeInterfaceMesh Mesh14;
    /// <summary>+0x18: the entry index (-1 from the constructor).</summary>
    public int Entry18 = -1;
    /// <summary>+0x1C: the key 005B9930 compares (-1 from the constructor).</summary>
    public int Key1C = -1;

    /// <summary>FreeMemory of the scalar deleting destructor: the item is gone in retail.</summary>
    public bool Freed { get; private set; }

    /// <summary>vt+4 (the base 005B9790): 005DCCE0(this, 1, -1); true (AL 1).</summary>
    public virtual bool Run()
    {
        NotifyMesh(1);
        return true;
    }

    /// <summary>vt+8 005B96B0 (thunk 00413052)(dt): true (AL 1). The animation request's 005DD3C0 is its frame step.</summary>
    public virtual bool Slot08(float dt) => true;

    /// <summary>vt+0xC 005B96D0 (thunk 0040A303): 005DCCE0(this, 2, -1).</summary>
    public virtual void Slot0C() => NotifyMesh(2);

    /// <summary>vt+0x10 005B96F0 (thunk 00410235): 0 (the animation request's 005DCEB0 returns itself).</summary>
    public virtual EnbBridgeMeshItem? Slot10() => null;

    /// <summary>005DCCE0(this, type, -1) (thiscall RET 8), and the same tail of each vt+4 body: the event {this, type,
    /// value} on the stack (value -1, the animation request's frame event its frame); 0049EAB0(mesh +4, &amp;event): n =
    /// the observers' count (+0x10, read once); while n: n - 1, observer n's vt+0(the vector, the event).</summary>
    protected void NotifyMesh(int type, int value = -1)
    {
        var observers = Mesh14.Observers04;
        int n = observers.ActiveCount;
        while (n != 0)
        {
            n--;
            observers[n]!.Notify(observers, type, value);
        }
    }

    /// <summary>vt+0(1): the class's destructor body, then FreeMemory (005B97B0 for the base).</summary>
    public virtual void ScalarDeletingDestructor()
    {
        Destruct();
        Freed = true;
    }

    /// <summary>005B9740: the vtable back to 00AF3278, +4's to 00AE7D54; +4 unlinked when both its links are set (its
    /// previous's next = its next, its next's previous = its previous, both cleared).</summary>
    protected virtual void Destruct()
    {
        var node = Node04;
        if (node.Next is null || node.Prev is null) return;
        node.Prev.Next = node.Next;
        node.Next.Prev = node.Prev;
        node.Prev = null;
        node.Next = null;
    }
}

/// <summary>An observer of the bridge interface mesh's +4 list (the bridge, vtable 00AEEA7C over the base 00AEEA88).</summary>
public interface IEnbBridgeMeshObserver
{
    /// <summary>vt+0(subject, event): the mesh's notification (subject the mesh's +4, the event's +4 its type).</summary>
    void Notify(EnbDynamicVectorClass<IEnbBridgeMeshObserver?>? subject, int eventType, int eventValue);
    /// <summary>vt+4(subject): the observer removes itself from the subject's list (0053B310).</summary>
    void Detach(EnbDynamicVectorClass<IEnbBridgeMeshObserver?> subject);
}

/// <summary>A pool node's object as the view-interface lists read it.</summary>
internal static class EnbBridgeMeshPoolNodeView
{
    extension(EnbBridgeMeshPoolNode node)
    {
        /// <summary>+4.</summary>
        public IEnbViewInterfaceObject? View4 => (IEnbViewInterfaceObject?)node.Value4;
    }
}

/// <summary>VectorClass (vtables 00AF31FC / 00AF31E0): +4 the array, +8 its size, +0xC valid, +0xD allocated.</summary>
public sealed class EnbBridgeVector<T>
{
    /// <summary>+4.</summary>
    public T[]? Vector;
    /// <summary>+8.</summary>
    public int VectorMax;
    /// <summary>+0xC.</summary>
    public byte IsValid = 1;
    /// <summary>+0xD.</summary>
    public byte IsAllocated;

    /// <summary>vt+0xC Clear = 005BAE50 / 005BB080: an own array freed (+4 = 0), +0xD = 0, +8 = 0.</summary>
    public void Clear()
    {
        if (Vector is not null && IsAllocated != 0) Vector = null;
        IsAllocated = 0;
        VectorMax = 0;
    }

    /// <summary>vt+8 = 005BAD70 / 005BAFA0 (thunks 0040E354 / 0040E796): size 0 -> vt+0xC (Clear) and true. Else +0xC
    /// = 0; the given array, or a new one of the size; +0xC = 1; with an array set the first min(size, old size)
    /// elements copied and the old one freed when allocated; +4 = it, +8 = the size, +0xD = (no array given);
    /// true.</summary>
    public bool Resize(int size, T[]? array)
    {
        if (size == 0)
        {
            Clear();
            return true;
        }
        if (size < 0 && array is null) // -1 from 0054B7B0: four thousand million bytes, which nobody gives (005BADAA)
        {
            IsValid = 1;
            return false;
        }
        IsValid = 0;
        var next = array ?? new T[size];
        IsValid = 1;
        if (Vector is { } old)
        {
            int n = VectorMax;
            if (size < VectorMax) n = size;
            for (int i = 0; i < n; i++) next[i] = old[i];
            if (IsAllocated != 0) Vector = null;
        }
        Vector = next;
        VectorMax = size;
        IsAllocated = array is null ? (byte)1 : (byte)0;
        return true;
    }
}

/// <summary>A node of the retail intrusive list (vtable 00AE7D54; that of an ini document is <see cref="EnbIniNode"/>): +4 next,
/// +8 previous.</summary>
public class EnbIniListNode
{
    /// <summary>+4</summary>
    public EnbIniListNode? Next;
    /// <summary>+8</summary>
    public EnbIniListNode? Prev;

    /// <summary>0048A120(this = after, node) (thiscall): a node with both links set is first unlinked (its previous's next =
    /// its next, its next's previous = its previous, both links cleared); then node.prev = after, node.next = after's
    /// next, that next's previous = node when there is one, after's next = node.</summary>
    public static void LinkAfter(EnbIniListNode after, EnbIniListNode node)
    {
        if (node.Next is not null && node.Prev is not null)
        {
            node.Prev.Next = node.Next;
            node.Next.Prev = node.Prev;
            node.Prev = null;
            node.Next = null;
        }
        node.Prev = after;
        node.Next = after.Next;
        if (after.Next is not null) after.Next.Prev = node;
        after.Next = node;
    }
}
