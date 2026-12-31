namespace EnbNext.RetailRender;

/// <summary>CullableClass (008C8D70, vtable 00B0C628): +0x04 the reference count (1), +0x08 the cull link (the system's
/// per-object record, null until a system adds the object), +0x0C the cull box (centre (0,0,0), extent (1,1,1)), +0x24
/// the next object in its system's collection. vt+4 (00401AA5 -> 00463410 for the render object's cullable) runs
/// 008C8DC0, which only restores the base vtable: no destructor body.</summary>
public class EnbCullableClass : EnbRefCountClass
{
    /// <summary>+0x08.</summary>
    public EnbCullLinkClass? CullLink;
    /// <summary>+0x0C..+0x20.</summary>
    public EnbAABoxClass CullBox = new() { Center = System.Numerics.Vector3.Zero, Extent = System.Numerics.Vector3.One };
    /// <summary>+0x24.</summary>
    public EnbCullableClass? NextCollected;

    /// <summary>008C8DD0 Set_Cull_Box(box, justLoaded): the six floats copied; unless justLoaded, a linked object (+8) whose
    /// link has a system (+4) asks it to re-cull (system vt+0x14 Update_Culling).</summary>
    public void SetCullBox(in EnbAABoxClass box, bool justLoaded = false)
    {
        CullBox = box;
        if (!justLoaded && CullLink?.System is { } system) system.UpdateCulling(this);
    }
}

/// <summary>The cull link an object's +0x08 points at: +0x04 the system holding the object (the rest belongs to that system).</summary>
public class EnbCullLinkClass
{
    /// <summary>+0x04.</summary>
    public EnbCullSystemClass? System;
}

/// <summary>The render object's cullable (0x30, vtable 00AE871C over CullableClass) 00462690 makes: +0x28 the render
/// object, +0x2C the projection target (null until 00462530).</summary>
public sealed class EnbRenderObjCullable : EnbCullableClass
{
    /// <summary>+0x28.</summary>
    public EnbRenderObjClass Owner;
    /// <summary>+0x2C.</summary>
    public EnbProjectionTarget? ProjectionTarget;

    /// <summary>The construction in 00462690: 008C8D70, +0x28 = the object, +0x2C = null.</summary>
    public EnbRenderObjCullable(EnbRenderObjClass owner)
    {
        Owner = owner;
        ProjectionTarget = null;
    }
}
