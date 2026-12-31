namespace EnbNext.RetailRender;

/// <summary>The 0x14-byte scene iterator SimpleSceneClass vt+0x14 00966370 allocates (vtable 00B12164 over the base
/// 00B12178, whose slots are all the purecall 009CCD10): +4 the scene's render list (scene + 0x38), +8 the current node,
/// byte +0x10 the onlyVisible flag (no slot reads it). Vtable 00B12164: vt+0 00966420 (the scalar deleting destructor),
/// vt+4 00966440 (<see cref="First"/>), vt+8 00966450 (<see cref="Next"/>), vt+0xC 00966460 (<see cref="IsDone"/>),
/// vt+0x10 00966480 (<see cref="CurrentItem"/>).
/// <para>Retail makes one on its heap for each picture in a window and frame, and frees it in the same call; its node is a managed object here, so it is a value on the stack.</para></summary>
public struct EnbSimpleSceneIterator
{
    /// <summary>+4: the render list walked.</summary>
    public readonly EnbMultiListClass<EnbRenderObjClass> List;
    /// <summary>+8: the current node; the list's +8 (the first node) after the constructor.</summary>
    public EnbMultiListNode Node;
    /// <summary>byte +0x10: the flag 00966370 stores; no slot of 00B12164 reads it.</summary>
    public readonly bool OnlyVisible;

    /// <summary>00966370's inline construction: +4 the list, +8 the list's +8, byte +0x10 the flag.</summary>
    public EnbSimpleSceneIterator(EnbMultiListClass<EnbRenderObjClass> list, bool onlyVisible)
    {
        List = list;
        Node = list.Sentinel.Next!;
        OnlyVisible = onlyVisible;
    }

    /// <summary>vt+4 00966440: +8 = (+4)'s +8, the first node.</summary>
    public void First() => Node = List.Sentinel.Next!;

    /// <summary>vt+8 00966450: +8 = (+8)'s +4, the next node.</summary>
    public void Next() => Node = Node.Next!;

    /// <summary>vt+0xC 00966460: +8 == (+4) + 4, the sentinel (SETZ).</summary>
    public readonly bool IsDone() => Node == List.Sentinel;

    /// <summary>vt+0x10 00966480: the node's +0xC less 0x10 (the render object holding the list object at its +0x10);
    /// null when +0xC is null.</summary>
    public readonly EnbRenderObjClass? CurrentItem() => (EnbRenderObjClass?)Node.Object;
}
