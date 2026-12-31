namespace EnbNext.RetailRender;

/// <summary>CullSystemClass (008C8E70, vtable 00B0C630): +0x04 the head of the collection a collect fills (linked through
/// the objects' +0x24).</summary>
public abstract class EnbCullSystemClass
{
    /// <summary>+0x04.</summary>
    public EnbCullableClass? CollectionHead;

    /// <summary>008C8E70: an empty collection.</summary>
    protected EnbCullSystemClass() => CollectionHead = null;

    /// <summary>008C8EB0 Get_First_Collected_Object: +0x04.</summary>
    public EnbCullableClass? GetFirstCollectedObject() => CollectionHead;

    /// <summary>008C8EC0 Get_Next_Collected_Object(obj): obj +0x24, null for no object.</summary>
    public static EnbCullableClass? GetNextCollectedObject(EnbCullableClass? obj) => obj?.NextCollected;

    /// <summary>008C8F10 Reset_Collection: +0x04 = null.</summary>
    public void ResetCollection() => CollectionHead = null;

    /// <summary>vt+0x14 Update_Culling(obj).</summary>
    public abstract void UpdateCulling(EnbCullableClass obj);
}
