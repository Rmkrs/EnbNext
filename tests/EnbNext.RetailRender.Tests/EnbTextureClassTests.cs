namespace EnbNext.RetailRender.Tests;

public sealed class EnbTextureClassTests
{
    [Fact]
    public void APlainTexture()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 77 };
        var wood = new EnbTextureClass(dx8, "wood.tga", 0, 0, false);
        Assert.Equal(1, wood.RefCount);
        Assert.Equal((3, 3, 3), (wood.MinFilter, wood.MagFilter, wood.MipFilter));
        Assert.Equal((0, 0), (wood.AddressU, wood.AddressV));
        Assert.Equal(20000u, wood.InactivityTime);
        Assert.Equal(77u, wood.LastUsed);
        Assert.False(wood.Loaded);
        var next = new EnbTextureClass(dx8, "b.tga", 0, 0, false);
        Assert.Equal(wood.Serial + 1, next.Serial);
    }

    [Fact]
    public void APlusNameAndOneMip()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var plus = new EnbTextureClass(dx8, "a+b.tga", 0, 0, false);
        Assert.True(plus.PlusName);
        Assert.Equal((1, 1, 1), (plus.MinFilter, plus.MagFilter, plus.MipFilter));
        Assert.Equal(0, new EnbTextureClass(dx8, "a.tga", 1, 0, false).MipFilter);
    }

    [Fact]
    public void FormatsBySupport()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.Caps!.TextureFormats[0x12] = true;
        var kept = new EnbTextureClass(dx8, "a.tga", 0, 0x12, true);
        Assert.Equal((0x12, 1, false, 0), (kept.Format, kept.MipLevels, kept.AllowCompression, kept.MipFilter));
        Assert.Equal(0, new EnbTextureClass(dx8, "a.tga", 0, 0x13, false).Format);
        var dxt = new EnbTextureClass(dx8, "a.tga", 0, 0x15, false);
        Assert.True(dxt.AllowCompression);
        Assert.Equal(0x15, dxt.Format);
    }

    [Fact]
    public void TexturesOffIsLoadedWithoutASurface()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), TexturesEnabled = false };
        var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false);
        Assert.True(texture.Loaded);
        Assert.Null(texture.Surface);
    }

    [Fact]
    public void InitOnALoadedTextureDoesNothing()
    {
        // 0094B920's whole body, the +0x1C stamp included, is for a texture not loaded. The other branches are in
        // EnbTextureLoadTests (they need the asset manager's file factory and the loader's globals).
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), TexturesEnabled = false, TextureClock = 7 };
        var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { AgedAt = 3 };
        dx8.TextureClock = 500;
        texture.Init();
        Assert.Equal((7u, 3u), (texture.LastUsed, texture.AgedAt));
    }

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device, EnbTextureClass Texture) Applicable()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), TexturesEnabled = false };
        var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { Surface = new RecordingDX8Device.Texture() };
        dx8.TexturesEnabled = true;
        dx8.ApplyTextureFilterMode(0);
        device.Calls.Clear();
        return (dx8, device, texture);
    }

    [Fact]
    public void ApplySendsTheSurfaceAndTheStageStates()
    {
        var (_, device, texture) = Applicable();
        texture.Apply(0);
        Assert.Equal(["SetTexture 0", "SetTextureStageState 0 11 1", "SetTextureStageState 0 10 1", "SetTextureStageState 0 12 1",
            "SetTextureStageState 0 D 1", "SetTextureStageState 0 E 1"], device.Calls);
        device.Calls.Clear();
        texture.Apply(0);
        Assert.Empty(device.Calls);
    }

    [Fact]
    public void ClampSendsThree()
    {
        var (_, device, texture) = Applicable();
        texture.AddressU = texture.AddressV = 1;
        texture.Apply(0);
        Assert.Contains("SetTextureStageState 0 D 3", device.Calls);
        Assert.Contains("SetTextureStageState 0 E 3", device.Calls);
    }

    [Fact]
    public void TheSwitchesStartAsRetail()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        Assert.True(dx8.TexturesEnabled && dx8.InGame && dx8.DeviceCreated);
        dx8.SetSyncTime(10);
        dx8.SetSyncTime(25);
        Assert.Equal((25u, 10u), (dx8.TextureClock, dx8.PreviousTextureClock));
        dx8.InitLargeTextureReduction();
        Assert.True(dx8.LargeTextureReduction);
    }

    [Fact]
    public void TheReduction()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureReduction = 1, LargeTextureReduction = true };
        EnbTextureClass Make(int mips, int w, int h) => new(dx8, "a.tga", mips, 0, false) { Width = w, Height = h };
        Assert.Equal(2, Make(0, 512, 512).GetReduction());
        Assert.Equal(0, Make(1, 512, 512).GetReduction());
        Assert.Equal(0, Make(0, 32, 512).GetReduction());
        dx8.TextureReduction = 3;
        Assert.Equal(2, Make(2, 64, 64).GetReduction());
    }
}
