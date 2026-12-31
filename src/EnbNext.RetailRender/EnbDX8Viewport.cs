using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>D3DVIEWPORT8, 0x18 bytes: built by 00945440 as six dwords (X, Y, Width, Height by ftol; MinZ/MaxZ from camera
/// +0xBC/+0xC0) and set through 00924E00 (device +0xA0).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbDX8Viewport
{
    /// <summary>+0x00</summary>
    public uint X;
    /// <summary>+0x04</summary>
    public uint Y;
    /// <summary>+0x08</summary>
    public uint Width;
    /// <summary>+0x0C</summary>
    public uint Height;
    /// <summary>+0x10</summary>
    public float MinZ;
    /// <summary>+0x14</summary>
    public float MaxZ;
}
