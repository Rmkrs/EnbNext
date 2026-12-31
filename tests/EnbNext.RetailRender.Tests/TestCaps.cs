namespace EnbNext.RetailRender.Tests;

/// <summary>Caps objects for tests: made through the real constructor over a recording device and a D3D8 object that
/// supports nothing, then given the values a test needs.</summary>
internal static class TestCaps
{
    private sealed class NoFormats : IEnbD3D8
    {
        public uint Release() => 0;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat) => false;
        public uint GetAdapterDisplayMode(uint adapter) => 0;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    /// <summary>No formats, no derived bytes but +0x122 / +0x123; the given stage count, maximum texture size and
    /// TextureOpCaps / TextureFilterCaps (TextureOpCaps all set by default, as the shader tests expect every op).</summary>
    public static EnbDX8Caps Make(int stages = 0, uint maxWidth = 0, uint maxHeight = 0, uint textureOpCaps = uint.MaxValue,
        uint textureFilterCaps = 0)
    {
        var caps = new EnbDX8Caps(new NoFormats(), new EnbDX8Wrapper(new RecordingDX8Device()), 0, default);
        caps.DeviceCaps = caps.DeviceCaps with
        {
            MaxTextureWidth = maxWidth, MaxTextureHeight = maxHeight, TextureOpCaps = textureOpCaps, TextureFilterCaps = textureFilterCaps,
        };
        caps.MaxTextureStages = stages;
        return caps;
    }
}
