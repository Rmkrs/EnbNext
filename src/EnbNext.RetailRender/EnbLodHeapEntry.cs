namespace EnbNext.RetailRender;

/// <summary>An entry of the predictive LOD optimizer's heaps (8 bytes; element constructor LAB_0096F520): the object
/// (+0) and its key (+4).</summary>
public struct EnbLodHeapEntry
{
    /// <summary>+0</summary>
    public EnbRenderObjClass? Obj;
    /// <summary>+4</summary>
    public float Key;
}
