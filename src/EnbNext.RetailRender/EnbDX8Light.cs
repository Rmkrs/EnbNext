using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>D3DLIGHT8, 0x68 bytes: what 009261C0 builds and 00926460 copies (0x1A dwords per light into
/// 00BFFCA8 + i*0x68) before device +0xB0. Colors are D3DCOLORVALUE (r, g, b, a).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbDX8Light
{
    /// <summary>+0x00 D3DLIGHTTYPE (retail writes 3, directional).</summary>
    public uint Type;
    /// <summary>+0x04</summary>
    public Vector4 Diffuse;
    /// <summary>+0x14</summary>
    public Vector4 Specular;
    /// <summary>+0x24</summary>
    public Vector4 Ambient;
    /// <summary>+0x34</summary>
    public Vector3 Position;
    /// <summary>+0x40</summary>
    public Vector3 Direction;
    /// <summary>+0x4C</summary>
    public float Range;
    /// <summary>+0x50</summary>
    public float Falloff;
    /// <summary>+0x54</summary>
    public float Attenuation0;
    /// <summary>+0x58</summary>
    public float Attenuation1;
    /// <summary>+0x5C</summary>
    public float Attenuation2;
    /// <summary>+0x60</summary>
    public float Theta;
    /// <summary>+0x64</summary>
    public float Phi;
}
