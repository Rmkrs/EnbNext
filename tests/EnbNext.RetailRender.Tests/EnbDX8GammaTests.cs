namespace EnbNext.RetailRender.Tests;

/// <summary>The CRT pow 00A27C90, the gamma set 00926E80 and the texture reduction set 00918CB0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbDX8GammaTests
{
    [Fact]
    public void ThePowFollowsTheCrtPaths()
    {
        Assert.Equal(1f, EnbX87.CrtPow(0f, 0f));
        Assert.Equal(0f, EnbX87.CrtPow(0f, 0.5f));
        Assert.True(float.IsNegative(EnbX87.CrtPow(-0f, 3f)));
        Assert.False(float.IsNegative(EnbX87.CrtPow(-0f, 2f)));
        Assert.Equal(1f, EnbX87.CrtPow(1f, 0.3f));
        Assert.Equal(0.5f, EnbX87.CrtPow(0.25f, 0.5f));
        Assert.Equal(0.70710677f, EnbX87.CrtPow(0.5f, 0.5f));
        Assert.Equal(-8f, EnbX87.CrtPow(-2f, 3f));
        Assert.Equal(16f, EnbX87.CrtPow(-2f, 4f));
        Assert.True(float.IsNaN(EnbX87.CrtPow(-2f, 0.5f)));
        Assert.Equal(float.PositiveInfinity, EnbX87.CrtPow(0f, -1f));
        Assert.True(float.IsNaN(EnbX87.CrtPow(float.NaN, 1f)));
    }

    [Fact]
    public void TheRampClampsItsArgumentsAndUsesTheContrastOffset()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.Gamma = true;
        // gamma 0.1 -> 0.6, bright 2 -> 0.5, contrast 9 -> 2: offset (2 - 1) * 2 * 0.5 = 1, so every x is 0 or below.
        dx8.SetGamma(0.1f, 2f, 9f, false, true);
        var ramp = device.GammaRamps[0];
        Assert.Equal("SetGammaRamp 0", device.Calls[0]);
        Assert.All(ramp.Red, w => Assert.Equal(32767, w));
        // no offset: x = i / 256, y = x * 1 + 0 at gamma 1.
        dx8.SetGamma(1f, 0f, 1f, true, false);
        ramp = device.GammaRamps[1];
        Assert.Equal(32767, ramp.Green[128]);
        Assert.Equal(65279, ramp.Blue[255]);
        Assert.Equal(0, ramp.Red[0]);
    }

    [Fact]
    public void AChangedReductionInvalidatesEveryTexture()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(1000);
        var saved = EnbW3DAssetManager.Instance;
        var manager = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbW3DAssetManager.Instance = manager;
        try
        {
            var a = manager.GetTexture("a.dds", 0, 0, false)!;
            var b = manager.GetTexture("b.dds", 0, 0, false)!;
            a.Loaded = true; a.InactivityTime = 500; a.AgedAt = 800; a.LastUsed = 5;
            b.Loaded = true; b.Byte0F = true; b.InactivityTime = 100; b.AgedAt = 800; b.LastUsed = 5;
            dx8.SetTextureReduction(0);
            Assert.True(a.Loaded);
            dx8.SetTextureReduction(2);
            Assert.Equal(2, dx8.TextureReduction);
            Assert.False(a.Loaded);
            Assert.Equal(1000u, a.LastUsed);
            Assert.Equal(1500u, a.AgeExtension);
            Assert.Equal(0u, a.AgedAt);
            Assert.True(b.Loaded);
            Assert.Equal(5u, b.LastUsed);
            Assert.Equal(0u, b.AgeExtension);
            Assert.Equal(0u, b.AgedAt);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
