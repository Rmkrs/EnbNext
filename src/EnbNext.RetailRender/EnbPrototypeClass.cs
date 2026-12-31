namespace EnbNext.RetailRender;

/// <summary>PrototypeClass: the bucket chain at +0x04 and the slots Get_Name vt+0x04, Get_Class_ID vt+0x08 and Create
/// vt+0x0C (called by 0091D370 / 0091D4B0).</summary>
public abstract class EnbPrototypeClass
{
    /// <summary>+0x04: the asset manager's bucket chain.</summary>
    public EnbPrototypeClass? NextInBucket;

    /// <summary>Its object is being made (EnbW3DAssetManager.MakeObject). Not in retail.</summary>
    internal bool BeingMade;

    /// <summary>vt+0x04.</summary>
    public abstract string? GetName();
    /// <summary>vt+0x08.</summary>
    public abstract int GetClassId();
    /// <summary>vt+0x0C.</summary>
    public abstract EnbRenderObjClass Create();

    /// <summary>vt+0 with 1 (the scalar deleting destructor), as Free_Assets 0048F2C0 calls it on each prototype.</summary>
    public abstract void Destroy();
}
