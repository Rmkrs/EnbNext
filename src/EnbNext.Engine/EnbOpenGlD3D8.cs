using EnbNext.RetailRender;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>IDirect3D8 semantics over the GL context, for the calls the device create tail 00921EF0 and the caps object
/// 009B0160 make: the display mode, the adapter identifier and the format checks, each answered from what the GL
/// adapter (EnbOpenGlDX8Device / EnbOpenGlDX8Texture) actually implements.</summary>
public sealed class EnbOpenGlD3D8(EnbGlApi gl, IEnbDX8Device? device = null) : IEnbD3D8
{
    /// <summary>The references: 1 for the maker.</summary>
    internal uint References { get; private set; } = 1;
    internal void AddRef() => References++;
    /// <summary>vt+8 Release. It owns nothing: the GL context is the host's.</summary>
    public uint Release() => --References;

    /// <summary>D3DFMT_X8R8G8B8: the window's format.</summary>
    public const uint DisplayFormat = 22;

    /// <summary>vt+0x20 GetAdapterDisplayMode: the window's format, X8R8G8B8.</summary>
    public uint GetAdapterDisplayMode(uint adapter) => DisplayFormat;

    /// <summary>vt+0x18 GetAdapterModeCount: 0, the GL context offers no exclusive full-screen display modes.</summary>
    public uint GetAdapterModeCount(uint adapter) => 0;

    /// <summary>vt+0x1C EnumAdapterModes: no modes, so nothing to enumerate (an all-zero mode, as D3D8 leaves the out
    /// block on D3DERR_INVALIDCALL).</summary>
    public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;

    /// <summary>vt+0x30 CheckDepthStencilMatch: a 32-bit colour target goes with every depth format CheckDeviceFormat
    /// offers.</summary>
    public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat)
        => renderTargetFormat is EnbOpenGlDX8Texture.A8R8G8B8 or EnbOpenGlDX8Texture.X8R8G8B8 && EnbOpenGlDX8Texture.IsDepth(depthStencilFormat);

    /// <summary>vt+0x34 GetDeviceCaps: the caps of the context's device (D3D_OK).</summary>
    public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps)
    {
        caps = device!.GetDeviceCaps();
        return 0;
    }

    /// <summary>vt+0x3C CreateDevice: the GL context has one device, the one this object came from (D3D_OK).</summary>
    public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? created)
    {
        created = device!;
        (device as EnbOpenGlDX8Device)?.SetBackBufferSize(parameters);
        return 0;
    }

    /// <summary>vt+0x14 GetAdapterIdentifier: VendorId from GL_VENDOR (NVIDIA 0x10DE, ATI / AMD 0x1002, Intel 0x8086, any
    /// other 0), DeviceId 0, an empty driver name and driver version 0, so 009B0160 / 009B2540 class the card by its vendor
    /// as retail would and pick no device-specific workaround. D3D_OK: the GL context always has its one adapter.</summary>
    public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier)
    {
        identifier = new() { Driver = "", DriverVersionLow = 0, VendorId = VendorId(gl.Vendor), DeviceId = 0 };
        return 0;
    }

    /// <summary>The PCI vendor id of a GL_VENDOR string.</summary>
    public static uint VendorId(string? vendor)
    {
        if (vendor is null) return 0;
        if (vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return 0x10DE;
        if (vendor.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return 0x8086;
        // "ATI Technologies Inc." / "Advanced Micro Devices, Inc." / "AMD" (not "ati" inside "Corporation").
        if (vendor.StartsWith("ATI", StringComparison.Ordinal) || vendor.Contains("AMD", StringComparison.Ordinal)
            || vendor.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase)) return 0x1002;
        return 0;
    }

    /// <summary>vt+0x28 CheckDeviceFormat: usage 0 (a 2D or cube texture) is supported exactly for the formats EnbOpenGlDX8Texture lays
    /// out, V8U8 (the bump format) as a 2D one alone, the DXT ones when the context has them (<see cref="HasCompressed"/>); usage 2 (depth-stencil) for the depth
    /// formats it lays out; usage 1 (render target) for a 2D texture in the formats whose results are D3D8's
    /// (<see cref="EnbOpenGlDX8Texture.IsTarget"/>).</summary>
    public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
    {
        if (usage == EnbOpenGlDX8Texture.UsageDepthStencil) return EnbOpenGlDX8Texture.IsDepth(checkFormat);
        if (usage == EnbOpenGlDX8Texture.UsageRenderTarget) return resourceType == 3 && EnbOpenGlDX8Texture.IsTarget(checkFormat);
        if (usage != 0) return false;
        if (!EnbOpenGlDX8Texture.IsSupported(checkFormat) || checkFormat == EnbOpenGlDX8Texture.V8U8 && resourceType != 3) return false;
        if (!EnbOpenGlDX8Texture.IsCompressed(checkFormat) || HasCompressed(checkFormat)) return true;
        Interlocked.Exchange(ref CompressedMissing, null)?.Invoke();
        return false;
    }

    /// <summary>The host hears once that a DXT format is missing: every desktop card has them, and without them each texture is unpacked, four to eight times as large.</summary>
    public static Action? CompressedMissing;

    /// <summary>The driver takes the blocks of this DXT format. A desktop driver has one name for all of them; ANGLE, which the client runs on, has only one for each: DXT1, DXT3 and DXT5 (DXT2 is given to GL as DXT3 and DXT4 as DXT5).</summary>
    private bool HasCompressed(uint format)
        => gl.ContextInfo.Extensions.Contains(S3tcExtension) || gl.ContextInfo.Extensions.Contains(format switch
        {
            EnbOpenGlDX8Texture.Dxt1 => Dxt1Extension,
            EnbOpenGlDX8Texture.Dxt2 or EnbOpenGlDX8Texture.Dxt3 => Dxt3Extension,
            _ => Dxt5Extension,
        });

    public const string Dxt1Extension = "GL_EXT_texture_compression_dxt1", Dxt3Extension = "GL_ANGLE_texture_compression_dxt3", Dxt5Extension = "GL_ANGLE_texture_compression_dxt5";

    /// <summary>The extension with all the DXT uploads.</summary>
    public const string S3tcExtension = "GL_EXT_texture_compression_s3tc";
}
