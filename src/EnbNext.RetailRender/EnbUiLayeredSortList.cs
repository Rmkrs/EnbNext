// Next's own, no type of retail's: the player has moved a window and made it larger or smaller. A place p of the screen (0 to 1 across and down) is seen at p * scale + (x, y).
using EnbUiPlace = (float X, float Y, float Scale);

namespace EnbNext.RetailRender;

/// <summary>The 0x74 UI layered sort list 006DA930 makes for the MainView UI view 006DA4D0 (its +0x9C), vtable 00AFF314 over
/// the static-sort base 00AFF324: +4 the current UI's sub-list, +8 the base layer and +0xC the bottom layer (two 0x34C
/// sub-lists, <see cref="EnbUiSortSubList"/>), +0x10 the UI vector of counted sub-list pointers (allocator byte, +0x14..+0x1C),
/// +0x20 the UI map (UI -&gt; counted sub-list), +0x38 the render-object map (top container -&gt; counted sub-list), +0x50
/// the last top container and +0x54 the last sub-list (counted), +0x58 the picture-in-picture map, +0x70 the
/// picture-in-picture polygon budget. Vtable 00AFF314: vt+0 006DADB0 (the scalar deleting destructor over 006DB010), vt+4
/// 006DB2C0 (<see cref="Add"/>), vt+8 006DACF0 (empty). Installed as the static-sort list (00919070) it routes each added
/// object to the sub-list of its UI.</summary>
public sealed class EnbUiLayeredSortList : EnbStaticSortListClass
{
    /// <summary>DAT_00BE67E0: 006DC5F0's only reference (a read; no writer in the image), 0 in .bss. Set, every object goes
    /// to the base layer +8.</summary>
    public static bool AllToBaseLayer;

    /// <summary>+4: the sub-list of the UI being built (counted).</summary>
    public EnbUiSortSubList? Current;
    /// <summary>+8: the base layer (counted); the last entry of <see cref="Layers"/>.</summary>
    public EnbUiSortSubList? BaseLayer;
    /// <summary>+0xC: the bottom layer (counted); the first entry of <see cref="Layers"/>.</summary>
    public EnbUiSortSubList? BottomLayer;
    /// <summary>+0x10 (+0x14..+0x1C): the sub-lists in render order, each holding a count.</summary>
    public readonly EnbStdVector<EnbUiSortSubList?> Layers = new();
    /// <summary>+0x20: the UI map (006DD4F0, hint 100), each value holding a count.</summary>
    public readonly EnbStlHashMap<object, EnbUiSortSubList> UiMap = new(100);
    /// <summary>+0x38: the render-object map (006DD770, hint 100), keyed by a top container, each value holding a count.</summary>
    public readonly EnbStlHashMap<EnbRenderObjClass, EnbUiSortSubList> RenderObjMap = new(100);
    /// <summary>+0x50: the top container 006DC5F0 last found in <see cref="RenderObjMap"/>.</summary>
    public EnbRenderObjClass? LastRoot;
    /// <summary>+0x54: the sub-list 006DC5F0 last chose (counted); "LastInterface".</summary>
    public EnbUiSortSubList? LastSubList;
    /// <summary>+0x58: the picture-in-picture map (006DD9F0, hint 100); its values are plain pointers.</summary>
    public readonly EnbStlHashMap<object, EnbUiPipScene> PipScenes = new(100);
    /// <summary>+0x70: the picture-in-picture polygon budget.</summary>
    public float PipPolyBudget;

    private const uint File = 0x00B929C8;

    /// <summary>Not in retail: which interface (+0x32C of its sub-list) is not drawn, for Next has one of its own in its place; null: none.</summary>
    public static Func<object, bool>? Replaced;

    /// <summary>Not in retail: the window of which the objects go into the base or the bottom layer now, which several share and which so know none (+0x32C is empty); null: nobody's, or one with a layer of its own.</summary>
    public object? Sharing;

    /// <summary>Not in retail: this object is not drawn, for its window is <see cref="Replaced"/>, on its own layer or on a shared one.</summary>
    public bool IsLeftOut(EnbRenderObjClass obj)
    {
        SelectSubList(obj);
        return LastSubList is { } list && (IsReplaced(list) || IsSharedOut(list));
    }

    /// <summary>Not in retail: whose the object is that lies in a shared layer; null: nobody's.</summary>
    public object? SharerOf(EnbRenderObjClass obj)
    {
        SelectSubList(obj);
        return LastSharer();
    }

    // LastRoot is the object's top container, whose layer was just found.
    private object? LastSharer() => LastRoot is { } root ? RenderObjMap.Find(root)?.Sharer : null;
    private bool IsSharedOut(EnbUiSortSubList list) => Replaced is { } replaced && list.Interface is null && LastSharer() is { } ui && replaced(ui);

    /// <summary>Not in retail: where the player has put this interface (+0x32C of its sub-list), and how large; none: as retail has it. Null: he has moved none.</summary>
    public static Func<object, (float X, float Y, float Scale)?>? Placed;

    /// <summary>Not in retail: told of each interface (+0x32C of its sub-list) when something of it is to be drawn, right before that, from the one behind to the one in front; between two of them no scene is being drawn. Null: nobody asks.</summary>
    public static Action<object>? Before;

    private static bool IsReplaced(EnbUiSortSubList list) => Replaced is { } replaced && list.Interface is { } ui && replaced(ui);

    /// <summary>006DA930 (after the base vtable, +4 / +8 / +0xC 0, the vector empty, the three maps, +0x50 / +0x54 / +0x70
    /// 0 and the vtable 00AFF314): a new sub-list (count 1) held by a temporary counted pointer is assigned to +8 (its
    /// count + 1, the old +8 none) and the temporary released (- 1); the same for a second one into +0xC (its vector
    /// through 006DD0F0); then +0xC inserted at the vector's end (006DD1A0, a counted copy) and +8 after it (006DDF60,
    /// RefCountedPointerVectorInsertFill, one counted copy).</summary>
    public EnbUiLayeredSortList()
    {
        var first = new EnbUiSortSubList();
        Assign(ref BaseLayer, first);
        first.ReleaseRef();
        var second = new EnbUiSortSubList();
        Assign(ref BottomLayer, second);
        second.ReleaseRef();
        InsertCounted(Layers.Count, BottomLayer);
        InsertCounted(Layers.Count, BaseLayer);
    }

    /// <summary>The counted-pointer assignment retail inlines: the new one's +0x328 + 1, the old one's - 1 (at 0 its
    /// mixin's vt+0), then the store.</summary>
    private static void Assign(ref EnbUiSortSubList? slot, EnbUiSortSubList? value)
    {
        if (value is not null) value.RefCount++;
        slot?.ReleaseRef();
        slot = value;
    }

    /// <summary>A counted copy inserted into the vector (006DD1A0 / 006DDF60 for one element: the copy's +0x328 + 1; the
    /// vector's growth count + max(count, 1)). Moving the existing copies within the storage leaves their counts as they
    /// were.</summary>
    private void InsertCounted(int pos, EnbUiSortSubList? value)
    {
        if (value is not null) value.RefCount++;
        Layers.Insert(pos, 1, value);
    }

    /// <summary>RefCountedPointerVectorErase(+0x10, end - 4) on the last entry: the entry released, end - 4.</summary>
    private void EraseLast()
    {
        int last = Layers.Count - 1;
        var gone = Layers[last];
        Layers.Erase(last, last + 1);
        gone?.ReleaseRef();
    }

    /// <summary>The counted copy-down 006DB6D0 / 006DB950 inline: from index up to (not including) end, slot i = slot i + 1
    /// (the moved one + 1, the overwritten one - 1) and its +0x340 = i (signed compare). Returns where it stopped.</summary>
    private int ShiftDown(int index, int end)
    {
        var layers = Layers.AsWritableSpan();
        for (; index < end; index++)
        {
            var next = layers[index + 1];
            if (next is not null) next.RefCount++;
            layers[index]?.ReleaseRef();
            layers[index] = next;
            layers[index]!.Index = index;
        }
        return index;
    }

    /// <summary>006DB380(ui) (thiscall, RET 4), push a UI: null -&gt; ReportFailIfTriggered(00B8CE08, 00B929C8, 0x11D);
    /// the last entry not +8 -&gt; ReportAssertionFailure("InterfaceVector.rbegin()" 00B92A58, 0x120); the last entry
    /// erased (RefCountedPointerVectorErase); the UI already in the UI map -&gt; ReportFailIfTriggered("InterfaceMap.find"
    /// 00B92A24, 0x124) and nothing more (the base layer stays erased). Otherwise a new 0x34C sub-list (+0x32C the UI,
    /// +0x340 the count, count 1 held by a temporary, InitializePointerValue) inserted at the end (006DDF60, a counted
    /// copy), +8's +0x340 = the count and +8 inserted at the end; the UI map's FindOrAdd (a null counted value) gets the
    /// sub-list (+ 1, the old value released); the temporary released.</summary>
    public void PushInterface(object? ui)
    {
        if (ui is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CE08, File, 0x11D);
            return;
        }
        if (!ReferenceEquals(Layers[Layers.Count - 1], BaseLayer)) EnbRetailReport.ReportAssertionFailure(0x00B92A58, File, 0x120);
        EraseLast();
        if (UiMap.Find(ui) is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92A24, File, 0x124);
            return;
        }
        var sub = new EnbUiSortSubList(ui, Layers.Count);
        InsertCounted(Layers.Count, sub);
        BaseLayer!.Index = Layers.Count;
        InsertCounted(Layers.Count, BaseLayer);
        var node = UiMap.FindOrAdd(ui);
        Assign(ref node.Value, sub);
        sub.ReleaseRef();
    }

    /// <summary>006DB6D0(ui) (RET 4), the pop of a UI: null -&gt; ReportFailIfTriggered(00B8CE08, 0x140); +0x54 that UI's
    /// sub-list -&gt; released, +0x54 = 0, +0x50 = 0; not in the UI map -&gt; ReportFailIfTriggered("imt_it !=
    /// InterfaceMap.end()" 00B92AA0, 0x14A); a null value -&gt; ReportFailIfTriggered("ui_render" 00B92A90, 0x14D); else
    /// the value held (+ 1), the entries after its +0x340 copied down to count - 1 (counted, each +0x340 rewritten), the
    /// last slot released and cleared (006DD4A0) and end - 4, the map node erased (006DED40, the value released), the
    /// held value released. +4 is left as it is.</summary>
    public void PopInterface(object? ui)
    {
        if (ui is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CE08, File, 0x140);
            return;
        }
        if (LastSubList is not null && ReferenceEquals(LastSubList.Interface, ui))
        {
            LastSubList.ReleaseRef();
            LastSubList = null;
            LastRoot = null;
        }
        var node = UiMap.Find(ui);
        if (node is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92AA0, File, 0x14A);
            return;
        }
        var sub = node.Value;
        if (sub is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92A90, File, 0x14D);
            return;
        }
        sub.RefCount++;
        int last = Layers.Count - 1;
        ShiftDown(sub.Index, last);
        var tail = Layers[last];
        if (tail is not null)
        {
            tail.ReleaseRef();
            Layers.AsWritableSpan()[last] = null;
        }
        Layers.Erase(last, last + 1);
        UiMap.Erase(node, static value => value?.ReleaseRef());
        sub.ReleaseRef();
    }

    /// <summary>006DB950(ui) (RET 4), a UI raised to just under the base layer: null -&gt; ReportFailIfTriggered(00B8CE08,
    /// 0x17B); not in the UI map -&gt; ReportFailIfTriggered(00B92AA0, 0x17F); a null value -&gt; ReportFailIfTriggered(00B92A90,
    /// 0x182); else held (+ 1); the last entry not +8 -&gt; ReportAssertionFailure(00B92A58, 0x185); the last entry erased;
    /// from its +0x340 up to count - 1 the entries copied down (counted, +0x340 rewritten); the slot reached = the sub-list
    /// (+ 1, the old one - 1) with +0x340 its index; +8's +0x340 = the count and +8 inserted at the end; the hold released.</summary>
    public void RaiseInterface(object? ui)
    {
        if (ui is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CE08, File, 0x17B);
            return;
        }
        var node = UiMap.Find(ui);
        if (node is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92AA0, File, 0x17F);
            return;
        }
        var sub = node.Value;
        if (sub is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92A90, File, 0x182);
            return;
        }
        sub.RefCount++;
        if (!ReferenceEquals(Layers[Layers.Count - 1], BaseLayer)) EnbRetailReport.ReportAssertionFailure(0x00B92A58, File, 0x185);
        EraseLast();
        int index = ShiftDown(sub.Index, Layers.Count - 1);
        var layers = Layers.AsWritableSpan();
        sub.RefCount++;
        layers[index]?.ReleaseRef();
        layers[index] = sub;
        sub.Index = index;
        BaseLayer!.Index = Layers.Count;
        InsertCounted(Layers.Count, BaseLayer);
        sub.ReleaseRef();
    }

    /// <summary>006DBC00(ui) (RET 4): the previous UI (+4's +0x32C, null without +4) returned; when it is not ui, +4
    /// released and 0; for a non-null ui the UI map's bucket chain walked: none -&gt; ReportFailIfTriggered(00B92AA0,
    /// 0x1B7); found -&gt; +4 = its value (+ 1). (For a null ui retail releases the already-null +4 once more: nothing.)</summary>
    public object? SetCurrentInterface(object? ui)
    {
        var previous = Current?.Interface;
        if (!ReferenceEquals(previous, ui))
        {
            Current?.ReleaseRef();
            Current = null;
            if (ui is not null)
            {
                var node = UiMap.Find(ui);
                if (node is null)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B92AA0, File, 0x1B7);
                    return previous;
                }
                Assign(ref Current, node.Value);
            }
        }
        return previous;
    }

    /// <summary>006DBD70 (fastcall): the previous UI returned; +4 = +8 (counted).</summary>
    public object? SetCurrentToBaseLayer()
    {
        var previous = Current?.Interface;
        Assign(ref Current, BaseLayer);
        return previous;
    }

    /// <summary>006DBDE0 (fastcall): the previous UI returned; +4 = +0xC (counted).</summary>
    public object? SetCurrentToBottomLayer()
    {
        var previous = Current?.Interface;
        Assign(ref Current, BottomLayer);
        return previous;
    }

    /// <summary>006DBE50(robj) (RET 4), the writer of the render-object map +0x38: +4 null -&gt;
    /// ReportAssertionFailure("CurrentInterface" 00B92AE0, 0x1F7) and on; robj null -&gt; ReportFailIfTriggered("robj"
    /// 00B7200C, 0x1F8); a container (vt+0x48) -&gt; ReportFailIfTriggered("!robj-&gt;Get_Container()" 00B92AC4, 0x1F9);
    /// else the map's operator[] (006DCF90: resize 006DF410 to count + 1, a new node with a null value) = +4, or +8 when +4
    /// is null (counted; the old value released). The +0x50 / +0x54 cache is not touched.</summary>
    public void RegisterRoot(EnbRenderObjClass? robj)
    {
        if (Current is null) EnbRetailReport.ReportAssertionFailure(0x00B92AE0, File, 0x1F7);
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x1F8);
            return;
        }
        if (robj.GetContainer() is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92AC4, File, 0x1F9);
            return;
        }
        var node = robj is EnbInterfaceElementRenderObj element ? RenderObjMap.FindOrAdd(robj, ref element.UiSortNode) : RenderObjMap.FindOrAdd(robj);
        Assign(ref node.Value, Current is not null ? Current : BaseLayer);
        node.Sharer = node.Value!.Interface is null ? Sharing : null;
    }

    /// <summary>006DBF40(robj) (RET 4): robj null -&gt; ReportFailIfTriggered(00B7200C, 0x20C); a container -&gt;
    /// ReportFailIfTriggered(00B92AC4, 0x20D); not in the render-object map -&gt; ReportFailIfTriggered("robj_it !=
    /// RenderObjMap.end()" 00B92AF4, 0x210); else its node erased inline (the value released by 006DD160). The +0x50 /
    /// +0x54 cache is not touched.</summary>
    public void UnregisterRoot(EnbRenderObjClass? robj)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x20C);
            return;
        }
        if (robj.GetContainer() is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92AC4, File, 0x20D);
            return;
        }
        var node = RenderObjMap.Find(robj);
        if (node is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92AF4, File, 0x210);
            return;
        }
        RenderObjMap.Erase(node, static value => value?.ReleaseRef());
    }

    /// <summary>006DC0A0(scene ref, camera ref, budget, level) (RET 0x10): +4 null -&gt;
    /// ReportFailIfTriggered("CurrentInterface" 00B92B1C, 0x224) and false. Else a 0x14 entry (006DC2F0 with a counted copy
    /// of +4, the scene, the camera, the budget, the level); the picture-in-picture map's operator[] for the scene (inline:
    /// resize 006DF5E0 to count + 1, a new node at the bucket head) = the entry; the entry inserted into +4's vector as
    /// 006DCAD0 does (null -&gt; the 0x316 report); +0x70 = budget + +0x70; true.</summary>
    public bool AddPipScene(EnbSimpleSceneClass? scene, EnbCameraClass? camera, float budget, uint level)
    {
        if (Current is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92B1C, File, 0x224);
            return false;
        }
        Current.RefCount++;
        var entry = new EnbUiPipScene(Current, scene, camera, budget, level);
        var node = PipScenes.FindOrAdd(scene!);
        node.Value = entry;
        Current.AddPipScene(entry);
        PipPolyBudget = budget + PipPolyBudget;
        return true;
    }

    /// <summary>006DC380(scene ref) (RET 4): the picture-in-picture map's find (006DDBC0): none -&gt;
    /// ReportFailIfTriggered("pip_it != PIPScenes.end()" 00B92B60, 0x243) and false. The node erased (006DEF00); a null
    /// entry -&gt; ReportFailIfTriggered("pip_scene" 00B92B50, 0x249) and false; its sub-list held (+ 1); +0x70 -= its
    /// budget; a null sub-list -&gt; ReportFailIfTriggered("ui_render" 00B92A90, 0x252) and false; the entry removed from
    /// the sub-list's vector (inline 006DCD50: not found -&gt; the 0x327 report); the entry's camera, scene and sub-list
    /// released and cleared in that order, the entry freed; the hold released; true.</summary>
    public bool RemovePipScene(EnbSimpleSceneClass? scene)
    {
        var node = PipScenes.Find(scene!);
        if (node is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92B60, File, 0x243);
            return false;
        }
        var entry = node.Value;
        PipScenes.Erase(node, null);
        if (entry is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92B50, File, 0x249);
            return false;
        }
        var sub = entry.SubList;
        if (sub is not null) sub.RefCount++;
        PipPolyBudget = PipPolyBudget - entry.PolyBudget;
        if (sub is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92A90, File, 0x252);
            return false;
        }
        sub.RemovePipScene(entry);
        LetGo(entry);
        sub.ReleaseRef();
        return true;
    }

    /// <summary>The entry's camera, scene and sub-list released and cleared in that order.</summary>
    private static void LetGo(EnbUiPipScene? entry)
    {
        if (entry is null) return;
        if (entry.Camera is not null)
        {
            entry.Camera.ReleaseRef();
            entry.Camera = null;
        }
        if (entry.Scene is not null)
        {
            entry.Scene.ReleaseRef();
            entry.Scene = null;
        }
        if (entry.SubList is not null)
        {
            entry.SubList.ReleaseRef();
            entry.SubList = null;
        }
    }

    /// <summary>vt+4 006DB2C0(obj, level): 006DC5F0(obj) (<see cref="SelectSubList"/>); +0x54 null -&gt;
    /// ReportFailIfTriggered("LastInterface" 00B92A10, 00B929C8, 0xED) and nothing more; else +0x54's vt+4(obj, level)
    /// (006DC8B0).</summary>
    public override void Add(EnbRenderObjClass obj, uint level)
    {
        SelectSubList(obj);
        if (LastSubList is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92A10, File, 0xED);
            return;
        }
        if (!IsReplaced(LastSubList) && !IsSharedOut(LastSubList)) LastSubList.Add(obj, level);
    }

    /// <summary>006DB330(scene ref, camera ref) (thiscall, RET 8): each entry from +0x14 to +0x18 (the end re-read each
    /// pass) through 006DC8F0 (thunk 00401190) with the two arguments.</summary>
    public void RenderLayers(EnbSimpleSceneClass? scene, EnbCameraClass? camera)
    {
        for (int i = 0; i != Layers.Count; i++)
        {
            var layer = Layers[i]!;
            if (IsReplaced(layer)) continue;
            if (Before is { } before && layer.Interface is { } next && layer.HasSomething) before(next);
            if (Placed is not { } placed || camera is null || layer.Interface is not { } ui || placed(ui) is not { } at) layer.RenderPipLayers(scene, camera);
            else RenderPlaced(layer, scene, camera, at);
        }
    }

    // The camera sees that much more or less of the plane of the interface, so that the window lies where the player put it; the scenes in it take their part of the screen with them.
    private static void RenderPlaced(EnbUiSortSubList layer, EnbSimpleSceneClass? scene, EnbCameraClass camera, EnbUiPlace at)
    {
        camera.GetProjectionBounds(out var min, out var max);
        var size = max - min;
        camera.WholePlane = (min, max); // what is out of sight there is so here too, and no more: each piece lies in the plane where it always did
        camera.SetProjectionBounds(new(min.X - at.X / at.Scale * size.X, max.Y - (1f - at.Y) / at.Scale * size.Y), new(min.X + (1f - at.X) / at.Scale * size.X, max.Y + at.Y / at.Scale * size.Y));
        layer.Place = at;
        try { layer.RenderPipLayers(scene, camera); }
        finally
        {
            layer.Place = null;
            camera.WholePlane = null;
            camera.SetProjectionBounds(min, max);
        }
    }

    /// <summary>vt+8 006DACF0: empty (the layers render through 006DB330).</summary>
    public override void RenderBuckets(ref EnbRenderInfoClass rinfo, EnbMeshRenderer renderer) { }

    /// <summary>006DC5F0(obj), the UI of the sub-list an object goes to (+0x32C). DAT_00BE67E0 set: +0x54 = +8 (counted)
    /// and +8's UI. A null object: ReportFailIfTriggered("robj" 00B7200C, 00B929C8, 0x274) and +0x54's UI. Otherwise the
    /// top container (vt+0x48 up to the last non-null); when it is not +0x50, the render-object map's find (006DD940): found
    /// -&gt; +0x50 = it, +0x54 = the node's sub-list (counted), its UI; not found -&gt; ReportAssertionFailure("false"
    /// 00B6F5E0, 00B929C8, 0x285) and +0x54 = +8 (counted; +0x50 unchanged). Then +0x54's UI.</summary>
    public object? SelectSubList(EnbRenderObjClass? obj)
    {
        if (AllToBaseLayer)
        {
            Assign(ref LastSubList, BaseLayer);
            return BaseLayer!.Interface;
        }
        if (obj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x274);
            return LastSubList!.Interface;
        }
        var root = obj;
        for (var outer = obj.GetContainer(); outer is not null; outer = outer.GetContainer()) root = outer;
        if (!ReferenceEquals(root, LastRoot))
        {
            var node = RenderObjMap.Find(root);
            if (node is not null)
            {
                LastRoot = root;
                Assign(ref LastSubList, node.Value);
                return node.Value!.Interface;
            }
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x285);
            Assign(ref LastSubList, BaseLayer);
        }
        return LastSubList!.Interface;
    }

    /// <summary>006DB010 (from vt+0 006DADB0): the vtable 00AFF314; ReportAssertionFailure (00B929C8) when the vector is
    /// not two entries ("InterfaceVector.size() == 2" 00B929A4, 0xCE), the UI map is not empty (00B92988, 0xD2), the
    /// render-object map is not empty (00B9296C, 0xD3), the picture-in-picture map is not empty (00B92954, 0xD4) or the
    /// budget is above 00AE7840 (0.0001; FCOMP, so a NaN is not reported) (00B9292C, 0xD6); then the picture-in-picture map
    /// cleared (006DEFA0: nodes only) and its vector freed (006DDC30); +0x54 released and 0; the render-object map cleared
    /// (006DEE80, each value released by 006DD160) and freed (006DD9B0); the UI map the same (006DEE00 / 006DD120,
    /// 006DD730); every vector entry released (006DF1F0), the storage freed and +0x14..+0x1C 0; +0xC, +8, +4 released and
    /// 0; the base vtable 00AFF324.</summary>
    protected override void Destruct()
    {
        var layers = Layers.AsSpan();
        if (Layers.Capacity == 0 || layers.Length != 2)
            EnbRetailReport.ReportAssertionFailure(0x00B929A4, File, 0xCE);
        if (UiMap.Count != 0) EnbRetailReport.ReportAssertionFailure(0x00B92988, File, 0xD2);
        if (RenderObjMap.Count != 0) EnbRetailReport.ReportAssertionFailure(0x00B9296C, File, 0xD3);
        if (PipScenes.Count != 0) EnbRetailReport.ReportAssertionFailure(0x00B92954, File, 0xD4);
        if (PipPolyBudget > BitConverter.Int32BitsToSingle(0x38D1B717)) EnbRetailReport.ReportAssertionFailure(0x00B9292C, File, 0xD6);
        // Not as retail, which frees the nodes only and so keeps the camera and the scene of an entry that is still there: they are let go. A client that ends with a person in the chat's picture comes here with one,
        // for the main view lets go of its list of windows first (00741BB0) and the picture then takes nothing out.
        PipScenes.Clear(LetGo);
        PipScenes.FreeBuckets();
        LastSubList?.ReleaseRef();
        LastSubList = null;
        RenderObjMap.Clear(static value => value?.ReleaseRef());
        RenderObjMap.FreeBuckets();
        UiMap.Clear(static value => value?.ReleaseRef());
        UiMap.FreeBuckets();
        foreach (var layer in Layers.AsSpan()) layer?.ReleaseRef();
        Layers.Tidy();
        BottomLayer?.ReleaseRef();
        BottomLayer = null;
        BaseLayer?.ReleaseRef();
        BaseLayer = null;
        Current?.ReleaseRef();
        Current = null;
    }
}
