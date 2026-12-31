namespace EnbNext.RetailRender;

/// <summary>MeshModelClass Bits (+0x18, geometry base 0092A0A0).</summary>
[Flags]
public enum EnbMeshModelBits : uint
{
    None = 0,
    /// <summary>0x1: set by the default constructor 00958360; its meaning is not traced.</summary>
    ConstructedBit = 0x1,
    /// <summary>0x4: 0092C680 calls vt+0x10 (recompute the normals) when set.</summary>
    RecomputeNormals = 0x4,
    /// <summary>0x10: read by Render 0093F390.</summary>
    Sort = 0x10,
    /// <summary>0x200: read by Render 0093F390.</summary>
    CameraFacing = 0x200,
    /// <summary>0x400: a skinned model. 0097AC10 sends a model with it and a vertex-influence array (+0x40) to the skin
    /// containers; Render 0093F390 skips the frustum cull for it; 00940EB0 builds the box from the sphere when bits &amp; 0xA00.</summary>
    Skin = 0x400,
    // 0x800 (read by Render 0093F390) stays unnamed until it is traced.
}
