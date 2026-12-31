using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>D3DMATERIAL8, 0x44 bytes: the material a vertex material holds at +8 and EnbVertexMaterialApply 00930910
/// passes to device +0xA8. Colors are D3DCOLORVALUE (r, g, b, a).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbDX8Material
{
    /// <summary>+0x00</summary>
    public Vector4 Diffuse;
    /// <summary>+0x10</summary>
    public Vector4 Ambient;
    /// <summary>+0x20</summary>
    public Vector4 Specular;
    /// <summary>+0x30</summary>
    public Vector4 Emissive;
    /// <summary>+0x40</summary>
    public float Power;
}
