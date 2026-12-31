using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>D3DXCreateTexture 008E3FAA over 008E3F82 / 008E3754 / 008E36B0 / 008E36D4, the format table read from the
/// installed client.exe.</summary>
public sealed class EnbD3DXCreateTextureTests
{
    private const uint L8 = 0x32, A8L8 = 0x33, X8R8G8B8 = 0x16, Dxt1 = 0x31545844;
    private const uint Pow2 = 2, SquareOnly = 0x20, MipMap = 0x4000;

    private sealed class FakeD3D8(params uint[] formats) : IEnbD3D8
    {
        public uint Release() => 0;
        public readonly List<(uint Adapter, uint DeviceType, uint AdapterFormat, uint Usage, uint ResourceType, uint Format)> Checks = [];
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
        {
            Checks.Add((adapter, deviceType, adapterFormat, usage, resourceType, checkFormat));
            return formats.Contains(checkFormat);
        }
        public uint GetAdapterDisplayMode(uint adapter) => 0x16;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    private static RecordingDX8Device Device(uint textureCaps, FakeD3D8 d3d, uint maxSize = 2048, uint aspect = 0) => new()
    {
        Direct3D = d3d,
        DisplayModeFormat = 0x16,
        DeviceCaps = new EnbD3DCaps8
        {
            DeviceType = 1, AdapterOrdinal = 0, TextureCaps = textureCaps, MaxTextureWidth = maxSize, MaxTextureHeight = maxSize,
            MaxVolumeExtent = 256, MaxTextureAspectRatio = aspect,
        },
    };

    [Fact]
    public void L8_256_keeps_L8_and_takes_nine_levels()
    {
        var d3d = new FakeD3D8(L8, A8L8);
        var device = Device(Pow2 | MipMap, d3d);
        int hr = EnbD3DX.CreateTexture(device, 256, 256, 0, 0, L8, 1, out var texture);
        Assert.Equal(0, hr);
        Assert.NotNull(texture);
        Assert.Equal((256, 256, 9, 0u, L8, 1), device.TextureRequests.Single());
        Assert.Equal(["GetDirect3D", "GetDeviceCaps", "GetDisplayMode", "CreateTexture"], device.Calls);
        // Each check: adapter 0, device type 1, the display mode format, usage, D3DRTYPE_TEXTURE; stops at L8.
        Assert.All(d3d.Checks, c => Assert.Equal((0u, 1u, 0x16u, 0u, 3u), (c.Adapter, c.DeviceType, c.AdapterFormat, c.Usage, c.ResourceType)));
        Assert.Equal(L8, d3d.Checks[^1].Format);
    }

    [Fact]
    public void Non_power_of_two_rounds_up_on_a_pow2_device()
    {
        var device = Device(Pow2 | MipMap, new FakeD3D8(L8));
        Assert.Equal(0, EnbD3DX.CreateTexture(device, 300, 200, 0, 0, L8, 1, out _));
        // 512 x 256: levels max(10, 9) = 10.
        Assert.Equal((512, 256, 10, 0u, L8, 1), device.TextureRequests.Single());
    }

    [Fact]
    public void Without_the_mipmap_cap_or_with_a_non_power_of_two_size_there_is_one_level()
    {
        var noMip = Device(Pow2, new FakeD3D8(L8));
        EnbD3DX.CreateTexture(noMip, 256, 256, 0, 0, L8, 1, out _);
        Assert.Equal(1, noMip.TextureRequests.Single().Levels);
        var npot = Device(MipMap, new FakeD3D8(L8));
        EnbD3DX.CreateTexture(npot, 300, 256, 0, 0, L8, 1, out _);
        Assert.Equal((300, 256, 1), (npot.TextureRequests.Single().Width, npot.TextureRequests.Single().Height, npot.TextureRequests.Single().Levels));
    }

    [Fact]
    public void Levels_above_the_chain_are_capped_and_smaller_ones_kept()
    {
        var device = Device(Pow2 | MipMap, new FakeD3D8(L8));
        EnbD3DX.CreateTexture(device, 64, 64, 3, 0, L8, 1, out _);
        EnbD3DX.CreateTexture(device, 64, 64, 12, 0, L8, 1, out _);
        Assert.Equal([3, 7], device.TextureRequests.Select(r => r.Levels));
    }

    [Fact]
    public void SquareOnly_makes_it_square()
    {
        var device = Device(Pow2 | SquareOnly, new FakeD3D8(L8));
        EnbD3DX.CreateTexture(device, 256, 64, 1, 0, L8, 1, out _);
        Assert.Equal((64, 64), (device.TextureRequests.Single().Width, device.TextureRequests.Single().Height));
    }

    [Fact]
    public void Aspect_ratio_and_maximum_size_clamp()
    {
        var device = Device(0, new FakeD3D8(L8), maxSize: 1024, aspect: 2);
        EnbD3DX.CreateTexture(device, 4096, 128, 1, 0, L8, 1, out _);
        // 1024 x 128, then width capped to 2 * 128 = 256.
        Assert.Equal((256, 128), (device.TextureRequests.Single().Width, device.TextureRequests.Single().Height));
    }

    [Fact]
    public void Dxt_rounds_up_to_four()
    {
        var device = Device(0, new FakeD3D8(Dxt1));
        EnbD3DX.CreateTexture(device, 5, 6, 1, 0, Dxt1, 1, out _);
        Assert.Equal((8, 8, Dxt1), (device.TextureRequests.Single().Width, device.TextureRequests.Single().Height, device.TextureRequests.Single().Format));
    }

    [Fact]
    public void An_unsupported_format_takes_the_nearest_by_008E36D4()
    {
        // L8 (kind 2, channels 0 0 8 8 8): X8R8G8B8 (kind 0, the same channels) is distance 0; A8L8 (kind 2, 0 8 8 8 8) 0x100.
        var table = EnbD3DXFormatTable.Installed;
        Assert.Equal(0u, EnbD3DXFormatTable.Distance(table.Find(X8R8G8B8), table.Find(L8)));
        Assert.Equal(0x100u, EnbD3DXFormatTable.Distance(table.Find(A8L8), table.Find(L8)));
        var both = Device(0, new FakeD3D8(A8L8, X8R8G8B8));
        EnbD3DX.CreateTexture(both, 16, 16, 1, 0, L8, 1, out _);
        Assert.Equal(X8R8G8B8, both.TextureRequests.Single().Format);
        var onlyA8L8 = Device(0, new FakeD3D8(A8L8));
        EnbD3DX.CreateTexture(onlyA8L8, 16, 16, 1, 0, L8, 1, out _);
        Assert.Equal(A8L8, onlyA8L8.TextureRequests.Single().Format);
    }

    [Fact]
    public void Table_lookup_falls_back_to_00BB7B40()
    {
        var table = EnbD3DXFormatTable.Installed;
        Assert.Equal(29, table.Entries.Length);
        Assert.Equal(0u, table.Fallback.Format);
        Assert.Equal(0u, table.Find(0x12345).Format);
        Assert.Equal(2u, table.Find(L8).Kind);
    }

    [Fact]
    public void Failures()
    {
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DX.CreateTexture(null, 16, 16, 1, 0, L8, 1, out _));
        var device = Device(0, new FakeD3D8(L8));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DX.CreateTexture(device, 16, 16, 1, 4, L8, 1, out _));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DX.CreateTexture(device, 16, 16, 1, 0, L8, 3, out _));
        Assert.Empty(device.Calls);
        var none = Device(0, new FakeD3D8());
        Assert.Equal(EnbD3DX.NotAvailable, EnbD3DX.CreateTexture(none, 16, 16, 1, 0, L8, 1, out var texture));
        Assert.Null(texture);
        Assert.Empty(none.TextureRequests);
    }

    [Fact]
    public void Absent_sizes_default_to_256_and_outs_are_written()
    {
        var device = Device(Pow2 | MipMap, new FakeD3D8(L8));
        uint levels = 0, format = L8;
        Assert.Equal(0, EnbD3DX.CheckRequirements(device, ref Unsafe.NullRef<uint>(), ref Unsafe.NullRef<uint>(),
            ref Unsafe.NullRef<uint>(), ref levels, 0, ref format, 1, 0));
        Assert.Equal((9u, L8), (levels, format));
        uint w = uint.MaxValue, h = 0;
        EnbD3DX.CheckTextureRequirements(device, ref w, ref h, ref Unsafe.NullRef<uint>(), 0, ref format, 1);
        Assert.Equal((1u, 1u), (w, h));
    }
}
