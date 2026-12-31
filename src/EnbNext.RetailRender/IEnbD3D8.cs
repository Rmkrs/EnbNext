namespace EnbNext.RetailRender;

/// <summary>The IDirect3D8 object (Direct3DCreate8(0x78) in 009211C0), as the device create 00921EF0 and the caps object
/// 009B0160 call it. An adapter outside the wall implements it.</summary>
public interface IEnbD3D8
{
    /// <summary>vt+8 Release (D3DX 008E3754 releases the object device vt+0x18 gave it): the new reference count.</summary>
    uint Release();
    /// <summary>vt+0x14 GetAdapterIdentifier(adapter, flags, D3DADAPTER_IDENTIFIER8*): the result code, the identifier written
    /// into the caller's block (00921EF0 passes flags 2 and BFF838, which it zeroed, and gives up when the code is negative).</summary>
    int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier);
    /// <summary>vt+0x28 CheckDeviceFormat(adapter, device type, adapter format, usage, D3DRESOURCETYPE, format): true when
    /// the result code is not negative (009B18C0 / 009B1A70 / 009B1C20).</summary>
    bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat);
    /// <summary>vt+0x20 GetAdapterDisplayMode(adapter, D3DDISPLAYMODE*): the display mode's D3DFORMAT, the only field its
    /// callers read (the mode set 00923070 copies it into BackBufferFormat; the device create tail takes it).</summary>
    uint GetAdapterDisplayMode(uint adapter);
    /// <summary>vt+0x18 GetAdapterModeCount(adapter) (009243A0).</summary>
    uint GetAdapterModeCount(uint adapter);
    /// <summary>vt+0x1C EnumAdapterModes(adapter, mode, D3DDISPLAYMODE*) (009243A0, which does not read the result code).</summary>
    EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode);
    /// <summary>vt+0x30 CheckDepthStencilMatch(adapter, device type, adapter format, render-target format, depth format):
    /// true when the result code is not negative (009244A0).</summary>
    bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat);
    /// <summary>vt+0x34 GetDeviceCaps(adapter, device type, D3DCAPS8*): the result code (00921EF0 gives up when negative).</summary>
    int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps);
    /// <summary>vt+0x3C CreateDevice(adapter, device type, focus window, behaviour flags, D3DPRESENT_PARAMETERS*,
    /// IDirect3DDevice8**): the result code (00921EF0).</summary>
    int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device);
}

/// <summary>The D3DADAPTER_IDENTIFIER8 fields 009B0160 reads (the 0x42C-byte block at BFF838).</summary>
public readonly record struct EnbD3DAdapterIdentifier
{
    /// <summary>+0x000 Driver (512 chars).</summary>
    public string Driver { get; init; }
    /// <summary>+0x400: the low word of DriverVersion.</summary>
    public ushort DriverVersionLow { get; init; }
    /// <summary>+0x408 VendorId.</summary>
    public uint VendorId { get; init; }
    /// <summary>+0x40C DeviceId.</summary>
    public uint DeviceId { get; init; }
}

/// <summary>The D3DCAPS8 fields the caps object reads (GetDeviceCaps, device vt+0x1C, into caps +8); each property names
/// its D3DCAPS8 offset (caps-object offset = 8 + that).</summary>
public readonly record struct EnbD3DCaps8
{
    /// <summary>0x00 DeviceType (CheckDeviceFormat's device type in 009B18C0).</summary>
    public uint DeviceType { get; init; }
    /// <summary>0x04 AdapterOrdinal (CheckDeviceFormat's adapter in 009B18C0).</summary>
    public uint AdapterOrdinal { get; init; }
    /// <summary>0x0C Caps2.</summary>
    public uint Caps2 { get; init; }
    /// <summary>0x1C DevCaps.</summary>
    public uint DevCaps { get; init; }
    /// <summary>0x24 RasterCaps.</summary>
    public uint RasterCaps { get; init; }
    /// <summary>0x3C TextureCaps.</summary>
    public uint TextureCaps { get; init; }
    /// <summary>0x40 TextureFilterCaps.</summary>
    public uint TextureFilterCaps { get; init; }
    /// <summary>0x58 MaxTextureWidth.</summary>
    public uint MaxTextureWidth { get; init; }
    /// <summary>0x5C MaxTextureHeight.</summary>
    public uint MaxTextureHeight { get; init; }
    /// <summary>0x60 MaxVolumeExtent (D3DX 008E3754).</summary>
    public uint MaxVolumeExtent { get; init; }
    /// <summary>0x68 MaxTextureAspectRatio (D3DX 008E3754).</summary>
    public uint MaxTextureAspectRatio { get; init; }
    /// <summary>0x90 TextureOpCaps.</summary>
    public uint TextureOpCaps { get; init; }
    /// <summary>0x98 MaxSimultaneousTextures.</summary>
    public uint MaxSimultaneousTextures { get; init; }
    /// <summary>0xC4 VertexShaderVersion.</summary>
    public uint VertexShaderVersion { get; init; }
    /// <summary>0xCC PixelShaderVersion.</summary>
    public uint PixelShaderVersion { get; init; }
}
