namespace EnbNext.RetailRender;

/// <summary>The caps object DAT_00C006A0 (0x150 bytes), made by the device create 00921EF0 after CreateDevice: the device's
/// D3DCAPS8 and what 009B0160 derives from it, the adapter identifier and the D3D8 object's format checks. The report
/// texts +0x148 / +0x14C and the driver status +0x138 (009B1EB0) are not ported (no render reader).</summary>
public sealed class EnbDX8Caps
{
    /// <summary>+0x00: the maximum screen width a workaround sets (0 otherwise).</summary>
    public int MaxScreenWidth;
    /// <summary>+0x04: the maximum screen height a workaround sets (0 otherwise).</summary>
    public int MaxScreenHeight;
    /// <summary>+0x08: the device's D3DCAPS8 (0xD4 bytes).</summary>
    public EnbD3DCaps8 DeviceCaps;
    /// <summary>+0xDC: DevCaps has 0x10000 (HWTRANSFORMANDLIGHT).</summary>
    public bool HardwareTnL;
    /// <summary>+0xDD: any of DXT1..DXT5 is a supported texture format (009B17D0).</summary>
    public bool Dxt;
    /// <summary>+0xDE: Caps2 &amp; 0x20000 (the report's gamma support).</summary>
    public bool Gamma;
    /// <summary>+0xDF: DevCaps &amp; 0x1000000 (the report's N-patch support).</summary>
    public bool NPatches;
    /// <summary>+0xE0: TextureOpCaps bit 21 (BUMPENVMAP) (009B1620).</summary>
    public bool BumpEnvMap;
    /// <summary>+0xE1: TextureOpCaps bit 22 (BUMPENVMAPLUMINANCE) (009B1620).</summary>
    public bool BumpEnvMapLuminance;
    /// <summary>+0xE2: per WW3D format 0..24, a supported texture format (009B18C0, usage 0).</summary>
    public readonly bool[] TextureFormats = new bool[25];
    /// <summary>+0xFB: per WW3D format 0..24, a supported render-target format (009B1A70, usage 1).</summary>
    public readonly bool[] RenderTargetFormats = new bool[25];
    /// <summary>+0x114: per depth format 0..7 (009959E0), a supported depth-stencil format (009B1C20, usage 2).</summary>
    public readonly bool[] DepthFormats = new bool[8];
    /// <summary>+0x11C: RasterCaps &amp; 0x4000 (the report's z-bias support).</summary>
    public bool ZBias;
    /// <summary>+0x11D: TextureFilterCaps has 0x4000000 and 0x400 (anisotropic filtering).</summary>
    public bool Anisotropic;
    /// <summary>+0x11E: TextureOpCaps &amp; 0x20000 (MODULATEALPHA_ADDCOLOR).</summary>
    public bool ModulateAlphaAddColor;
    /// <summary>+0x11F: TextureOpCaps &amp; 0x800000 (DOTPRODUCT3).</summary>
    public bool Dot3;
    /// <summary>+0x120: TextureCaps &amp; 0x800.</summary>
    public bool TextureCaps800;
    /// <summary>+0x121: MaxTextureWidth and MaxTextureHeight above 0x7FF, TextureFilterCaps &amp; 0x100 and DevCaps &amp;
    /// 0x200 (cleared by the workaround that disables distortion effects).</summary>
    public bool Distortion;
    /// <summary>+0x122: 1 from 009B0160; cleared by the workarounds that disable multitexturing or render to texture.</summary>
    public bool Flag122;
    /// <summary>+0x123: 1 from 009B0160; cleared by the class-5 workaround (the shader apply 0093B510 gates fog on it).</summary>
    public bool Flag123;
    /// <summary>+0x124: the texture stages used (MaxSimultaneousTextures, or 1 from a workaround).</summary>
    public int MaxTextureStages;
    /// <summary>+0x128: VertexShaderVersion (009B1DC0).</summary>
    public uint VertexShaderVersion;
    /// <summary>+0x12C: PixelShaderVersion (009B1DC0).</summary>
    public uint PixelShaderVersion;
    /// <summary>+0x130: the device index within the vendor class.</summary>
    public int DeviceIndex;
    /// <summary>+0x134: the low word of the driver version.</summary>
    public int DriverBuild;
    /// <summary>+0x13C: the vendor class (1 NVidia, 2 ATI, 3 Intel, 4 S3, 5 PowerVR, 6 Matrox, 7 3Dfx, 8 3DLabs, 0 other).</summary>
    public int VendorClass;
    /// <summary>+0x140: the identifier's driver name.</summary>
    public string DriverName = "";
    /// <summary>+0x144: the D3D8 object.</summary>
    public IEnbD3D8 D3D;

    /// <summary>009AFEF0(d3d, device) then 009B0160(displayFormat, identifier): +0 / +4 = 0; +0x144 = d3d; device RS 0x99
    /// (SOFTWAREVERTEXPROCESSING) = 1 straight to the device (vt+0xC8, no cache); GetDeviceCaps (vt+0x1C) into +8 and
    /// EnbDX8CallCount + 1; DevCaps &amp; 0x10000: +0xDC = 1, RS 0x99 = 0, GetDeviceCaps again (+1); else +0xDC = 0.
    /// displayFormat is the WW3D format of the display mode (0 clears the format tables).</summary>
    public EnbDX8Caps(IEnbD3D8 d3d, EnbDX8Wrapper dx8, int displayFormat, EnbD3DAdapterIdentifier identifier)
    {
        D3D = d3d;
        var device = dx8.Device;
        device.SetRenderState(0x99, 1);
        DeviceCaps = device.GetDeviceCaps();
        dx8.CountDeviceCall();
        if ((DeviceCaps.DevCaps & 0x10000) == 0x10000)
        {
            HardwareTnL = true;
            device.SetRenderState(0x99, 0);
            DeviceCaps = device.GetDeviceCaps();
            dx8.CountDeviceCall();
        }
        Derive(displayFormat, identifier);
    }

    // 009B0160 (the report texts it builds are not ported).
    private void Derive(int displayFormat, EnbD3DAdapterIdentifier identifier)
    {
        Flag122 = true;
        Flag123 = true;
        DriverName = identifier.Driver ?? "";
        DriverBuild = identifier.DriverVersionLow;
        VendorClass = identifier.VendorId switch
        {
            0x10DE or 0x12D2 or 0x14AF => 1,
            0x1002 => 2,
            0x8086 => 3,
            0x5333 => 4,
            0x104A => 5,
            0x102B => 6,
            0x1142 or 0x109D or 0x121A => 7,
            0x104C or 0x3D3D => 8,
            _ => 0,
        };
        if (VendorClass == 0 && DriverName.Length > 0 && DriverName[0] == '3') VendorClass = 7;
        DeviceIndex = DeviceIndexOf(VendorClass, identifier.DeviceId);
        var c = DeviceCaps;
        NPatches = (c.DevCaps & 0x1000000) == 0x1000000;
        ZBias = (c.RasterCaps & 0x4000) == 0x4000;
        Gamma = (c.Caps2 & 0x20000) == 0x20000;
        ModulateAlphaAddColor = (c.TextureOpCaps & 0x20000) == 0x20000;
        Dot3 = (c.TextureOpCaps & 0x800000) == 0x800000;
        TextureCaps800 = (c.TextureCaps & 0x800) == 0x800;
        Anisotropic = (c.TextureFilterCaps & 0x4000000) != 0 && (c.TextureFilterCaps & 0x400) != 0;
        Distortion = c.MaxTextureWidth > 0x7FF && c.MaxTextureHeight > 0x7FF && (c.TextureFilterCaps & 0x100) != 0
            && (c.DevCaps & 0x200) != 0;
        CheckFormats(TextureFormats, displayFormat, 0, f => EnbDX8Wrapper.ToD3DFormat(f));
        CheckFormats(RenderTargetFormats, displayFormat, 1, f => EnbDX8Wrapper.ToD3DFormat(f));
        CheckFormats(DepthFormats, displayFormat, 2, DepthD3DFormat);
        Dxt = TextureFormats[0x14] | TextureFormats[0x15] | TextureFormats[0x16] | TextureFormats[0x17] | TextureFormats[0x18];
        BumpEnvMap = (c.TextureOpCaps >> 21 & 1) != 0;
        BumpEnvMapLuminance = (c.TextureOpCaps >> 22 & 1) != 0;
        VertexShaderVersion = c.VertexShaderVersion;
        PixelShaderVersion = c.PixelShaderVersion;
        MaxTextureStages = (int)c.MaxSimultaneousTextures;
        ApplyWorkarounds();
    }

    // 009B18C0 / 009B1A70 / 009B1C20: displayFormat 0 clears the table; else entry 0 is 0 and entry f (1..n-1) is d3d
    // vt+0x28 CheckDeviceFormat(AdapterOrdinal, DeviceType, 00995960(displayFormat), usage, 3 TEXTURE, format(f)) >= 0.
    private void CheckFormats(bool[] table, int displayFormat, uint usage, Func<int, uint> format)
    {
        if (displayFormat == 0)
        {
            Array.Clear(table);
            return;
        }
        uint adapterFormat = EnbDX8Wrapper.ToD3DFormat(displayFormat);
        table[0] = false;
        for (int f = 1; f < table.Length; f++)
            table[f] = D3D.CheckDeviceFormat(DeviceCaps.AdapterOrdinal, DeviceCaps.DeviceType, adapterFormat, usage, 3, format(f));
    }

    /// <summary>009959E0: the D3DFORMAT of depth format f (table 00BBB94C: none, D16_LOCKABLE, D32, D15S1, D24S8, D16,
    /// D24X8, D24X4S4); above 7 -> 0.</summary>
    public static uint DepthD3DFormat(int f) => f is < 0 or > 7 ? 0 : DepthFormatTable[f];
    private static readonly uint[] DepthFormatTable = [0, 0x46, 0x47, 0x49, 0x4B, 0x50, 0x4D, 0x4F];

    /// <summary>009B0160's device index by vendor class: 1 009AF970, 2 009AF580, 3..8 inline tables, other classes 0.</summary>
    public static int DeviceIndexOf(int vendorClass, uint id) => vendorClass switch
    {
        1 => NVidiaDeviceIndex(id),
        2 => AtiDeviceIndex(id),
        3 => id switch { 0x1132 => 3, 0x7121 => 2, 0x7123 => 1, _ => 0 },
        4 => id switch { 0x8A22 => 2, 0x8C10 => 1, 0x9102 => 3, _ => 0 },
        5 => id == 0x10 ? 1 : 0,
        6 => id switch
        {
            0x519 => 10, 0x51A => 9, 0x51B => 8, 0x51F => 7, 0x520 => 4, 0x521 => 3, 0x525 => 2, 0x527 => 11, 0x528 => 12,
            0x1000 => 5, 0x1001 => 6, 0x2527 => 1, _ => 0,
        },
        7 => id switch { 5 => 2, 1 => 5, 2 => 4, 3 => 3, 9 => 1, 0x643D or 0x8626 => 6, _ => 0 },
        8 => id switch
        {
            1 => 2, 2 => 3, 3 => 4, 4 => 1, 6 => 5, 7 or 0x3D07 => 15, 8 => 6, 9 => 7, 10 => 8, 11 => 9, 12 => 10, 13 => 11,
            14 => 12, 0x3D04 => 14, 0x4C59 => 13, _ => 0,
        },
        _ => 0,
    };

    /// <summary>009AF970: the NVidia device index of a DeviceId.</summary>
    public static int NVidiaDeviceIndex(uint id) => id switch
    {
        8 => 0x11, 0x18 or 0x19 => 0xF, 0x20 => 0xE, 0x28 => 10, 0x29 => 0xB, 0x2C => 0xC, 0x2D => 0xD, 0xA0 => 9,
        0x100 => 8, 0x101 => 7, 0x103 => 6, 0x110 => 0x26, 0x111 => 0x25, 0x112 => 3, 0x113 => 0x24, 0x150 => 5,
        0x151 => 0x23, 0x152 => 4, 0x153 => 2, 0x170 => 0x17, 0x171 => 0x18, 0x172 => 0x19, 0x173 => 0x1A, 0x174 => 0x1B,
        0x175 => 0x1C, 0x176 => 0x1D, 0x178 => 0x1F, 0x179 => 0x1E, 0x1A0 => 0x22, 0x200 => 1, 0x201 => 0x21,
        0x202 => 0x20, 0x203 => 0x27, 0x250 => 0x13, 0x251 => 0x14, 0x252 => 0x15, 0x253 => 0x16, 0x4D20 => 0xD,
        0x5008 => 0x10, 0x5020 => 8, 0x5620 => 0xD, 0x5810 => 10, 0x5820 => 0xB,
        _ => 0,
    };

    /// <summary>009AF580: the ATI device index of a DeviceId (its range tests as the decompile orders them).</summary>
    public static int AtiDeviceIndex(uint id)
    {
        if (id > 0x4C5A)
        {
            if (id < 0x5247)
            {
                if (id > 0x5244) return 0xC;
                if (id < 0x5148)
                {
                    if (id > 0x5143) return 0x13;
                    if (id < 0x5047)
                    {
                        if (id > 0x5040) return 10;
                        if (id is 0x4D46 or 0x4D4C) return 7;
                    }
                    else if (id > 0x5046 && id < 0x5059) return 0xB;
                    return 0;
                }
                return id switch { 0x514C or 0x514E or 0x514F => 0x17, 0x5157 => 0x16, 0x5159 or 0x515A => 0x12, _ => 0 };
            }
            if (id < 0x5447)
            {
                if (id == 0x5446) return 8;
                if (id < 0x534E)
                {
                    if (id > 0x534A) return 0xC;
                    return id is 0x524B or 0x524C or 0x5345 or 0x5346 or 0x5347 ? 0xD : 0;
                }
                return id == 0x534E ? 9 : 0;
            }
            if (id < 0x5456) return id > 0x5451 || id == 0x544C ? 8 : 0;
            return id == 0x5656 ? 3 : 0;
        }
        if (id > 0x4C58) return 0x11;
        if (id > 0x4759)
        {
            if (id < 0x4C4E)
            {
                if (id != 0x4C4D)
                {
                    if (id < 0x4C47)
                    {
                        if (id > 0x4C44) return 6;
                        if (id == 0x475A) return 4;
                        if (id != 0x4C42) return 0;
                    }
                    else if (id != 0x4C49) return 0;
                }
                return 0xF;
            }
            if (id is 0x4C50 or 0x4C52) return 0xF;
            return id == 0x4C57 ? 0x15 : 0;
        }
        return id switch
        {
            0x4759 or 0x4757 => 4,
            0x4742 or 0x4744 or 0x4749 or 0x474C or 0x474D or 0x474E or 0x474F or 0x4750 or 0x4752 => 0xE,
            0x4754 => 1,
            0x4755 => 2,
            0x4756 => 3,
            _ => 0,
        };
    }

    // 009B2540: the per-vendor workarounds (their report texts are not ported).
    private void ApplyWorkarounds()
    {
        if (VendorClass == 1)
        {
            NPatches = false;
            TextureFormats[0x14] = false;
            Dxt = TextureFormats[0x18] | TextureFormats[0x17] | TextureFormats[0x16] | TextureFormats[0x15];
        }
        if (VendorClass == 6 && DeviceIndex is 2 or 1) ModulateAlphaAddColor = false;
        if (VendorClass == 2)
        {
            if (DeviceIndex is 0xE or 0xF)
            {
                MaxTextureStages = 1;
                Flag122 = false;
                Array.Clear(RenderTargetFormats);
            }
            if (DeviceIndex == 10)
            {
                Flag122 = false;
                Array.Clear(RenderTargetFormats);
            }
            if (DeviceIndex is >= 5 and <= 0xD)
            {
                MaxScreenWidth = 0x500;
                MaxScreenHeight = 0x400;
                ModulateAlphaAddColor = false;
            }
            if (DeviceIndex is >= 0x10 and <= 0x16) Array.Clear(RenderTargetFormats);
            if (DeviceIndex == 0x12) Anisotropic = false;
        }
        if (VendorClass == 7)
        {
            if (DeviceIndex is 2 or 3 or 4)
            {
                MaxTextureStages = 1;
                MaxScreenWidth = 0x500;
                MaxScreenHeight = 0x400;
            }
            if (DeviceIndex == 2) Array.Clear(RenderTargetFormats);
        }
        if (VendorClass == 5)
        {
            MaxScreenWidth = 0x500;
            MaxScreenHeight = 0x400;
            Distortion = false;
            Flag123 = false;
        }
        if (VendorClass == 4)
        {
            if (DeviceIndex == 2)
            {
                MaxScreenWidth = 800;
                MaxScreenHeight = 600;
            }
            if (DeviceIndex == 3)
            {
                MaxTextureStages = 1;
                Flag122 = false;
            }
        }
    }
}
