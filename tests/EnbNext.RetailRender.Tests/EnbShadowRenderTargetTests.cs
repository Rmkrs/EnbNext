using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The shadow render-target create 00926790 and the render-target branch of 00925980.</summary>
public sealed class EnbShadowRenderTargetTests
{
    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Make(uint maxWidth, uint maxHeight)
    {
        var device = new RecordingDX8Device { DeviceCaps = new EnbD3DCaps8 { MaxTextureWidth = 4096, MaxTextureHeight = 4096 } };
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: maxWidth, maxHeight: maxHeight) };
        return (dx8, device);
    }

    [Fact]
    public void Format0_AsksTheDisplayModeAndCountsBothCalls()
    {
        var (dx8, device) = Make(256, 256);
        device.DisplayModeFormat = 0x16;
        Assert.Null(EnbShadowSource.CreateRenderTarget(dx8, 64, 64, 0)); // no render-target format in the caps
        Assert.Contains("GetDisplayMode", device.Calls);
        Assert.Equal(2, dx8.CallCount);
    }

    [Fact]
    public void TheShorterPositiveHeightIsRaisedToAPowerOfTwoAndCappedByTheCaps()
    {
        var (dx8, device) = Make(256, 128);
        dx8.Caps!.RenderTargetFormats[5] = true;
        var t = EnbShadowSource.CreateRenderTarget(dx8, 300, 100, 5)!; // 100 -> 128, within 256 x 128
        Assert.Equal(128, t.Width);
        Assert.Equal(128, t.Height);
        Assert.NotNull(t.Surface);
        Assert.Equal(5, t.Format);
        Assert.Equal(1, dx8.CallCount);
        var request = device.TextureRequests[^1];
        Assert.Equal(1u, request.Usage); // D3DUSAGE_RENDERTARGET
        Assert.Equal(0, request.Placement); // D3DPOOL_DEFAULT
        Assert.Equal(1, request.Levels);

        Assert.Equal(64, EnbShadowSource.CreateRenderTarget(dx8, 64, 100, 5)!.Width); // h above w: w
        Assert.Equal(128, EnbShadowSource.CreateRenderTarget(dx8, 100, 0, 5)!.Width); // h 0: w, 128 capped by +0x64
        Assert.Equal(128, EnbShadowSource.CreateRenderTarget(dx8, 600, 0, 5)!.Width); // 1024 capped to 256, then 128
    }

    [Fact]
    public void TheRenderTargetTextureRegistersItsRecoveryEntryInPool0()
    {
        var (dx8, _) = Make(512, 512);
        dx8.Caps!.RenderTargetFormats[8] = true;
        var t = EnbShadowSource.CreateRenderTarget(dx8, 512, 512, 8)!;
        Assert.True(t.RecoveryRegistered);
        Assert.Equal(1, t.MipLevels);
    }
}
