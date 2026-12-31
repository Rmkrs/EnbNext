namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8CapsTests
{
    /// <summary>A D3D8 object whose CheckDeviceFormat answers from a set of D3DFORMATs (per usage) and records its calls.</summary>
    internal sealed class FakeD3D8(Func<uint, uint, bool> supported) : IEnbD3D8
    {
        public uint Release() => 0;
        public readonly List<(uint Adapter, uint DeviceType, uint AdapterFormat, uint Usage, uint ResourceType, uint Format)> Checks = [];
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
        {
            Checks.Add((adapter, deviceType, adapterFormat, usage, resourceType, checkFormat));
            return supported(usage, checkFormat);
        }
        public uint GetAdapterDisplayMode(uint adapter) => 22;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    internal static EnbDX8Caps Make(EnbD3DCaps8 caps, EnbD3DAdapterIdentifier identifier, Func<uint, uint, bool>? supported = null,
        RecordingDX8Device? device = null, int displayFormat = 3)
    {
        device ??= new RecordingDX8Device();
        device.DeviceCaps = caps;
        return new EnbDX8Caps(new FakeD3D8(supported ?? ((_, _) => true)), new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, displayFormat, identifier);
    }

    [Fact]
    public void HardwareTnLReadsTheCapsTwice()
    {
        var device = new RecordingDX8Device();
        device.DeviceCaps = new EnbD3DCaps8 { DevCaps = 0x10000 };
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var caps = new EnbDX8Caps(new FakeD3D8((_, _) => false), dx8, 3, default);
        Assert.True(caps.HardwareTnL);
        Assert.Equal(["SetRenderState 99 1", "GetDeviceCaps", "SetRenderState 99 0", "GetDeviceCaps"], device.Calls);
        Assert.Equal(2, dx8.CallCount);
        var soft = new RecordingDX8Device();
        var software = new EnbDX8Caps(new FakeD3D8((_, _) => false), new EnbDX8Wrapper(soft) { Caps = TestCaps.Make() }, 3, default);
        Assert.False(software.HardwareTnL);
        Assert.Equal(["SetRenderState 99 1", "GetDeviceCaps"], soft.Calls);
    }

    [Fact]
    public void FormatChecksLandInTheTables()
    {
        uint a8r8g8b8 = EnbDX8Wrapper.ToD3DFormat(2), dxt3 = EnbDX8Wrapper.ToD3DFormat(0x16);
        var d3d = new FakeD3D8((usage, format) => usage == 0 && (format == a8r8g8b8 || format == dxt3) || usage == 2 && format == 0x4B);
        var device = new RecordingDX8Device { DeviceCaps = new EnbD3DCaps8 { AdapterOrdinal = 1, DeviceType = 1 } };
        var caps = new EnbDX8Caps(d3d, new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, 3, default);
        Assert.True(caps.TextureFormats[2]);
        Assert.True(caps.TextureFormats[0x16]);
        Assert.False(caps.TextureFormats[0]);
        Assert.Equal(2, caps.TextureFormats.Count(b => b));
        Assert.DoesNotContain(true, caps.RenderTargetFormats);
        Assert.True(caps.DepthFormats[4]);
        Assert.True(caps.Dxt);
        Assert.All(d3d.Checks, c => Assert.Equal((1u, 1u, EnbDX8Wrapper.ToD3DFormat(3), 3u), (c.Adapter, c.DeviceType, c.AdapterFormat, c.ResourceType)));
        Assert.Equal(24 + 24 + 7, d3d.Checks.Count);
        var none = new EnbDX8Caps(d3d, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, 0, default);
        Assert.DoesNotContain(true, none.TextureFormats);
    }

    [Fact]
    public void NVidiaLosesDxt1AndNPatches()
    {
        uint dxt1 = EnbDX8Wrapper.ToD3DFormat(0x14), dxt5 = EnbDX8Wrapper.ToD3DFormat(0x18);
        var caps = Make(new EnbD3DCaps8 { DevCaps = 0x1000000 }, new EnbD3DAdapterIdentifier { VendorId = 0x10DE, DeviceId = 0x200 },
            (usage, f) => usage == 0 && (f == dxt1 || f == dxt5));
        Assert.Equal((1, 1), (caps.VendorClass, caps.DeviceIndex));
        Assert.False(caps.TextureFormats[0x14]);
        Assert.False(caps.NPatches);
        Assert.True(caps.Dxt);
        var onlyDxt1 = Make(default, new EnbD3DAdapterIdentifier { VendorId = 0x10DE }, (usage, f) => usage == 0 && f == dxt1);
        Assert.False(onlyDxt1.Dxt);
    }

    [Fact]
    public void TheStagesComeFromTheCapsOrAWorkaround()
    {
        var plain = Make(new EnbD3DCaps8 { MaxSimultaneousTextures = 4 }, new EnbD3DAdapterIdentifier { VendorId = 0x1002 });
        Assert.Equal(4, plain.MaxTextureStages);
        // Class 7 (3Dfx) with device index 2..4: one stage and a 1280x1024 limit.
        var voodoo = Make(new EnbD3DCaps8 { MaxSimultaneousTextures = 2 }, new EnbD3DAdapterIdentifier { VendorId = 0x121A, DeviceId = 5 });
        Assert.Equal((7, 2, 1, 0x500, 0x400), (voodoo.VendorClass, voodoo.DeviceIndex, voodoo.MaxTextureStages, voodoo.MaxScreenWidth, voodoo.MaxScreenHeight));
        Assert.DoesNotContain(true, voodoo.RenderTargetFormats);
        // An unknown vendor whose driver name starts with '3' is class 7.
        Assert.Equal(7, Make(default, new EnbD3DAdapterIdentifier { Driver = "3dfxvs.dll" }).VendorClass);
    }

    [Fact]
    public void DerivedBytesAndIndices()
    {
        var caps = Make(new EnbD3DCaps8
        {
            Caps2 = 0x20000, RasterCaps = 0x4000, TextureOpCaps = 0x20000 | 0x800000 | 1u << 21, TextureCaps = 0x800,
            TextureFilterCaps = 0x4000000 | 0x400 | 0x100, MaxTextureWidth = 2048, MaxTextureHeight = 2048, DevCaps = 0x200,
            VertexShaderVersion = 0xFFFE0101, PixelShaderVersion = 0xFFFF0101,
        }, new EnbD3DAdapterIdentifier { Driver = "nv4_disp.dll", DriverVersionLow = 4523, VendorId = 0x8086, DeviceId = 0x7121 });
        Assert.Equal((true, true, true, true, true, true, true, true, false), (caps.Gamma, caps.ZBias, caps.ModulateAlphaAddColor, caps.Dot3,
            caps.TextureCaps800, caps.Anisotropic, caps.Distortion, caps.BumpEnvMap, caps.BumpEnvMapLuminance));
        Assert.Equal((3, 2, 4523, "nv4_disp.dll"), (caps.VendorClass, caps.DeviceIndex, caps.DriverBuild, caps.DriverName));
        Assert.Equal((0xFFFE0101u, 0xFFFF0101u), (caps.VertexShaderVersion, caps.PixelShaderVersion));
        Assert.True(caps.Flag122 && caps.Flag123);
        Assert.Equal(0x13, EnbDX8Caps.AtiDeviceIndex(0x5144));
        Assert.Equal(0xF, EnbDX8Caps.AtiDeviceIndex(0x4C4D));
        Assert.Equal(0x15, EnbDX8Caps.AtiDeviceIndex(0x4C57));
        Assert.Equal(0x26, EnbDX8Caps.NVidiaDeviceIndex(0x110));
        Assert.Equal(0x4Bu, EnbDX8Caps.DepthD3DFormat(4));
    }
}
