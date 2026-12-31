namespace EnbNext.RetailRender;

/// <summary>The abstract static-sort list base (vtable 00AFF324: vt+0 00408530, the destructor; vt+4 and vt+8 009CCD10,
/// the pure-call stub). DAT_00BFAE6C (the static-sort list 00919000 adds into and WW3DRenderScene renders) holds any of its
/// kinds: the 0x324 list 0097CF10 makes (<see cref="EnbStaticSortList"/>), the 0x34C UI sub-list built on it
/// (<see cref="EnbUiSortSubList"/>) and the 0x74 UI layered list 006DA930 makes (<see cref="EnbUiLayeredSortList"/>), each
/// installed by 00919070. The base has only its vtable at +0.</summary>
public abstract class EnbStaticSortListClass
{
    /// <summary>FreeMemory of the scalar deleting destructor: the object is gone in retail; nothing may use it after.</summary>
    public bool Freed { get; private set; }

    /// <summary>vt+4: Add(obj, level).</summary>
    public abstract void Add(EnbRenderObjClass obj, uint level);

    /// <summary>vt+8: the render of what was added (rinfo).</summary>
    public abstract void RenderBuckets(ref EnbRenderInfoClass rinfo, EnbMeshRenderer renderer);

    /// <summary>vt+0 (flags): the kind's destructor body (<see cref="Destruct"/>), then FreeMemory when (flags &amp; 1).</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        Destruct();
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>The kind's destructor body, in retail's order; the base's own (00AFF324 written back) does nothing more.</summary>
    protected virtual void Destruct() { }
}
