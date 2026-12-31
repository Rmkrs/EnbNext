namespace EnbNext.RetailRender;

/// <summary>The projection target (0x34; constructor 0045DC80, vtable 00AE80EC with the multi-list object's 00AE80E8 at
/// +8; destructor body 0045DDF0, scalar deleting destructor 0045DD90) 00462530 puts at the RSL render object's +0xCC:
/// +0x04 the reference count, +0x08 the multi-list object (+0x0C its head), +0x10 the object's cullable (referenced; its
/// +0x2C points back here), +0x14 00462530's argument, +0x18 the list of the TexProjects on this target (vtable 00AE8104,
/// sentinel +0x1C; destructor body 0045E0D0, scalar deleting destructor 0045DDC0), +0x30 the render object.</summary>
public sealed class EnbProjectionTarget : EnbRefCountClass, IEnbMultiListObject
{
    /// <summary>MultiListObjectClass +4: the head of this object's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>+0x10.</summary>
    public EnbRenderObjCullable? CullObject;
    /// <summary>+0x14: the argument 00462530 passes on (its caller is the scene's register 00495070).</summary>
    public object? Context;
    /// <summary>+0x18.</summary>
    public readonly EnbMultiListClass<EnbTexProjectClass> Projectors = new();
    /// <summary>+0x30.</summary>
    public EnbRenderObjClass Owner;

    /// <summary>0045DC80(object, cullable, context), in its order: +0x04 = 1, +0x0C = 0, +0x14 = context, +0x10 =
    /// cullable (the "CullObject != 0" assert at line 0xCF), the cullable's +0x2C = this and its count + 1, the list
    /// empty, +0x30 = object.</summary>
    public EnbProjectionTarget(EnbRenderObjClass owner, EnbRenderObjCullable cullObject, object? context)
    {
        Context = context;
        CullObject = cullObject;
        if (cullObject is null) EnbRetailReport.ReportAssertionFailure(0x00B71324, 0x00B71338, 0xCF);
        cullObject!.ProjectionTarget = this; // +0x10 read back and written through: a null one faults here, as retail
        cullObject.AddRef();
        Owner = owner;
    }

    /// <summary>vt slot 0045DF20 Add_Projector(projector): the "texProject != NULL" assert (line 0x3A); 009D1040 on
    /// +0x18 with the once flag; when linked, the projector's count (+0xD0) + 1.</summary>
    public void AddProjector(EnbTexProjectClass projector)
    {
        if (projector is null) EnbRetailReport.ReportAssertionFailure(0x00B71368, 0x00B71380, 0x3A);
        if (Projectors.AddHead(projector!)) projector!.AddRef();
    }

    /// <summary>vt slot 0045DF90 Intersects(box): the render object's bounding box (vt+0xF4) against the oriented box
    /// (008C5300).</summary>
    public bool Intersects(in EnbOBBoxClass box) => EnbOBBoxIntersection.Intersects(Owner.GetBoundingBox(), box);

    /// <summary>vt slot 0045E0B0: +0x30.</summary>
    public EnbRenderObjClass PeekRenderObject() => Owner;

    /// <summary>0045DFC0(rinfo): each projector on the list, in the walk's order, has its material pass (0093D6C0) pushed
    /// (00930FD0).</summary>
    public void PushProjectors(ref EnbRenderInfoClass rinfo)
    {
        foreach (var projector in Projectors) rinfo.PushPass(projector.PeekMaterialPass());
    }

    /// <summary>0045E030(rinfo): while the list is not empty: one projector popped (009D1430) and released at its +0xD0,
    /// then a pass popped (00931010).</summary>
    public void PopProjectors(ref EnbRenderInfoClass rinfo)
    {
        while (!Projectors.IsEmpty)
        {
            Projectors.PopFirst()?.ReleaseRef();
            rinfo.PopPass();
        }
    }

    /// <summary>vt+4 0045DD90 over 0045DDF0, in its order: the list (+0x18) popped until empty (009D1430), each projector
    /// released at its +0xD0, and destroyed (009D0FE0); the cullable (+0x10) released; the multi-list object unlinked
    /// (009D0F50).</summary>
    protected override void Destruct()
    {
        while (Projectors.PopFirst() is { } projector) projector.ReleaseRef();
        CullObject?.ReleaseRef();
        EnbMultiListObject.UnlinkAll(this);
    }
}
