namespace EnbNext.RetailRender;

/// <summary>The 8-byte HLOD vector entry {+0 render object, +4 pivot}.</summary>
public struct EnbHLodSubObject
{
    /// <summary>+0.</summary>
    public EnbRenderObjClass RenderObj;
    /// <summary>+4.</summary>
    public int Pivot;
}
