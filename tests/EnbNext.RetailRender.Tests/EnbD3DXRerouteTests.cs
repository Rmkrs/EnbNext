namespace EnbNext.RetailRender.Tests;

/// <summary>00925980's square path through D3DXCreateTexture 008E3FAA (EnbD3DX), the device's own caps deciding.</summary>
public sealed class EnbD3DXRerouteTests
{
    private sealed class OnlyD3D8(uint format) : IEnbD3D8
    {
        public uint Release() => 0;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
            => checkFormat == format;
        public uint GetAdapterDisplayMode(uint adapter) => 22;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    private static (EnbDX8Wrapper Wrapper, RecordingDX8Device Device) Creator(uint textureCaps)
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048) };
        wrapper.Caps!.DeviceCaps = wrapper.Caps.DeviceCaps with { TextureCaps = textureCaps };
        device.CapsSource = () => wrapper.Caps.DeviceCaps;
        return (wrapper, device);
    }

    [Fact]
    public void SquareGoesThroughD3DXWithTheRealLevelCount()
    {
        var (wrapper, device) = Creator(0x4000);
        wrapper.CreateTexture(64, 64, 2, 0, 1);
        Assert.Equal((64, 64, 7, 0u, 21u, 1), Assert.Single(device.TextureRequests));
        Assert.Equal(["GetDirect3D", "GetDeviceCaps", "GetDisplayMode", "CreateTexture"], device.Calls);
        // levels -1 is above the chain: 6 for 32x32 (the old approximation took -1 for levels 0).
        wrapper.CreateTexture(32, 32, 2, -1, 1);
        Assert.Equal(6, device.TextureRequests[1].Levels);
        wrapper.Caps!.DeviceCaps = wrapper.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256 };
        wrapper.CreateTexture(512, 512, 2, 0, 1);
        Assert.Equal((256, 256, 9), (device.TextureRequests[2].Width, device.TextureRequests[2].Height, device.TextureRequests[2].Levels));
    }

    [Fact]
    public void WithoutMipMapCapsASquareTakesOneLevel()
    {
        var (wrapper, device) = Creator(0);
        wrapper.CreateTexture(64, 64, 2, 0, 1);
        Assert.Equal(1, Assert.Single(device.TextureRequests).Levels);
    }

    [Fact]
    public void ANonSquareStaysOnTheDevice()
    {
        var (wrapper, device) = Creator(0x4000);
        wrapper.CreateTexture(64, 32, 2, 0, 1);
        Assert.Equal((64, 32, 0, 0u, 21u, 1), Assert.Single(device.TextureRequests));
        Assert.Equal(["CreateTexture"], device.Calls);
    }

    [Fact]
    public void AFormatTheD3D8RejectsTakesTheNearestOrFails()
    {
        var (wrapper, device) = Creator(0x4000);
        device.Direct3D = new OnlyD3D8(0x16); // X8R8G8B8 only: A8R8G8B8 (format 2 -> 21) maps to it
        wrapper.CreateTexture(16, 16, 2, 1, 1);
        Assert.Equal(0x16u, Assert.Single(device.TextureRequests).Format);
        device.Direct3D = new OnlyD3D8(0);
        // 00925980: D3DERR_NOTAVAILABLE (0x8876086A) formats the error text and returns the out, which the failed call
        // never wrote (null).
        Assert.Null(wrapper.CreateTexture(16, 16, 2, 1, 1));
    }
}
