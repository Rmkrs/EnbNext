using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

// The create starts and the destroy stops the texture loader, a process global; hence the texture tests' collection.
[Collection("RetailRenderStatics")]
public sealed class EnbDX8DeviceCreateTests
{
    private sealed class AllFormats : IEnbD3D8
    {
        public uint Release() => 0;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat) => true;
        public uint GetAdapterDisplayMode(uint adapter) => 22;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    [Fact]
    public void TheGlobalFilterModeIsClampedAndApplied()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(stages: 2, textureFilterCaps: 0x2000000 | 0x200 | 0x4000000 | 0x400 | 0x20000) };
        dx8.SetGlobalTextureFilterMode(7);
        Assert.Equal((2, 3u, 3u, 2u), (dx8.TextureFilterMode, dx8.MagFilterTable[2], dx8.MinFilterTable[2], dx8.MipFilterTable[2]));
        dx8.SetGlobalTextureFilterMode(-3);
        Assert.Equal((0, 2u, 2u, 1u), (dx8.TextureFilterMode, dx8.MagFilterTable[2], dx8.MinFilterTable[2], dx8.MipFilterTable[2]));
    }

    [Fact]
    public void TheDestroyReleasesTheCachedStateStopsTheLoaderAndFreesTheCaps()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(stages: 2) };
        dx8.SetTexture(0, new object());
        dx8.SetTexture(1, new object());
        dx8.SetTexture(2, new object());
        dx8.SetMaterial(new object());
        dx8.MissingTexture = new RecordingDX8Device.Texture();
        EnbTextureLoader.Start();
        dx8.OnDeviceDestroyed();
        Assert.Null(dx8.CachedTextures[0]);
        Assert.Null(dx8.CachedTextures[1]);
        // Only the stages below caps +0x124.
        Assert.NotNull(dx8.CachedTextures[2]);
        Assert.Null(dx8.CachedMaterial);
        Assert.Null(dx8.MissingTexture);
        Assert.Null(dx8.Caps);
        Assert.False(EnbTextureLoader.LoaderThread.Running);
        Assert.Null(EnbThumbnailManager.Global);
    }

    [InstalledRetailFact]
    public void TheCreateTailMakesTheCapsTheMissingTextureAndTheDefaults()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var tables = EnbMissingTexture.Load(paths.ClientExecutablePath);
        var device = new RecordingDX8Device
        {
            DeviceCaps = new EnbD3DCaps8 { MaxTextureWidth = 2048, MaxTextureHeight = 2048, MaxSimultaneousTextures = 4, RasterCaps = 0x10000 },
        };
        var dx8 = new EnbDX8Wrapper(device) { SystemModules = new EnbLandDisplacementTests.NoSystemModules() };
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
        var root = new EnbTestPivot { Index = 0, BaseTransform = EnbMatrix3D.Identity };
        EnbW3DAssetManager.Instance.HTrees.Put(new EnbHTreeClass().SetPivots([root, new EnbTestPivot { Index = 1, Parent = root, BaseTransform = EnbMatrix3D.Identity }]), "ShatterPlanes0");
        try
        {
            dx8.OnDeviceCreated(new AllFormats(), 22, default, tables);
            Assert.Equal((1, 0x20), (EnbShatterMeshBuilder.Planes.Count, EnbShatterMeshBuilder.Elements.Capacity));      // 009220C4
            Assert.NotNull(dx8.Caps);
            Assert.Equal(4, dx8.Caps!.MaxTextureStages);
            Assert.NotNull(dx8.MissingTexture);
            Assert.True(EnbTextureLoader.LoaderThread.Running);
            Assert.Equal("global.th6", EnbThumbnailManager.Global!.Name);
            int first = device.Calls.IndexOf("SetRenderState 30 1");
            Assert.True(first >= 0, string.Join(", ", device.Calls));
            Assert.Equal(["SetRenderState 30 1", "SetRenderState 23 0", "SetRenderState 8C 3", "SetRenderState 92 0", "SetRenderState 8D 1", "SetRenderState 2F 0",
                "SetTextureStageState 1 16 3F800000", "SetTextureStageState 1 17 0", "SetTextureStageState 0 7 3F800000",
                "SetTextureStageState 0 8 0", "SetTextureStageState 0 9 0", "SetTextureStageState 0 A 3F800000"],
                device.Calls.Skip(first).Where(c => c.StartsWith("SetRenderState", StringComparison.Ordinal) || c.StartsWith("SetTextureStageState 0 7", StringComparison.Ordinal)
                    || c.StartsWith("SetTextureStageState 0 8", StringComparison.Ordinal) || c.StartsWith("SetTextureStageState 0 9", StringComparison.Ordinal)
                    || c.StartsWith("SetTextureStageState 0 A", StringComparison.Ordinal) || c.StartsWith("SetTextureStageState 1 1", StringComparison.Ordinal)).ToList());
        }
        finally
        {
            dx8.OnDeviceDestroyed();
            EnbW3DAssetManager.Instance = assets;
        }

        Assert.Equal(0, EnbShatterMeshBuilder.Planes.Count);      // 00921E7C
        Assert.Null(dx8.Caps);
    }
}
