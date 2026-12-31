using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>D3DPRESENT_PARAMETERS, 0x34 bytes (32-bit retail: the window handle is a dword), held at 00C005B8 and passed
/// to device +0x38 Reset by 00921C50 / 00924890.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbDX8PresentParameters
{
    /// <summary>+0x00</summary>
    public uint BackBufferWidth;
    /// <summary>+0x04</summary>
    public uint BackBufferHeight;
    /// <summary>+0x08 D3DFORMAT</summary>
    public uint BackBufferFormat;
    /// <summary>+0x0C</summary>
    public uint BackBufferCount;
    /// <summary>+0x10 D3DMULTISAMPLE_TYPE</summary>
    public uint MultiSampleType;
    /// <summary>+0x14 D3DSWAPEFFECT</summary>
    public uint SwapEffect;
    /// <summary>+0x18 HWND (a dword in the 32-bit client)</summary>
    public uint DeviceWindow;
    /// <summary>+0x1C BOOL</summary>
    public int Windowed;
    /// <summary>+0x20 BOOL</summary>
    public int EnableAutoDepthStencil;
    /// <summary>+0x24 D3DFORMAT</summary>
    public uint AutoDepthStencilFormat;
    /// <summary>+0x28</summary>
    public uint Flags;
    /// <summary>+0x2C</summary>
    public uint FullScreenRefreshRateInHz;
    /// <summary>+0x30</summary>
    public uint FullScreenPresentationInterval;
}
