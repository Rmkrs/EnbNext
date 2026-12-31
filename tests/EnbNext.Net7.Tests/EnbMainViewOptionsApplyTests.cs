using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The graphics options apply 005146D0 through 00919090 / 00926E80 and 00918CB0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewOptionsApplyTests
{
    /// <summary>A wrapper over a recording device with plain caps (no gamma bit), for the MainView tests.</summary>
    internal static EnbDX8Wrapper Dx8() => new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    private sealed class Client : IEnbMainViewClient
    {
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => 0;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) { }
        public int DefaultLandPoly => 50000;
        public int DefaultLandDetail => 5;
        public int DefaultSpacePoly => 9000;
        public int DefaultTextureReduction => -2;
    }

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) GammaDx8()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.Gamma = true;
        return (dx8, device);
    }

    [Fact]
    public void ChangedValuesAreScaledClampedAndApplied()
    {
        var (dx8, device) = GammaDx8();
        var land = new EnbLandClass { Field136 = false };
        var view = new EnbMainView
        {
            GraphicsGamma = 50f, GraphicsLandPoly = 50f, GraphicsLandDetail = 50f, GraphicsSpacePoly = 150f,
            GraphicsTextureSize = 0f, GraphicsValuesChanged = true, Land = land,
        };
        view.ApplyGraphicsOptions(dx8);
        Assert.Equal(2f, view.AppliedGamma);
        Assert.Equal(24000, view.AppliedLandPoly);
        Assert.Equal(4, view.AppliedLandDetail);
        Assert.Equal(40000, view.AppliedSpacePoly);
        Assert.Equal(3, view.AppliedTextureReduction);
        Assert.Equal(3, dx8.TextureReduction);
        Assert.True(land.Field136);
        Assert.Equal(["SetGammaRamp 1"], device.Calls);
        var ramp = device.GammaRamps[0];
        Assert.Equal(0, ramp.Red[0]);
        Assert.Equal(46340, ramp.Green[128]);
        Assert.Equal(65406, ramp.Blue[255]);
        Assert.Equal(1, dx8.CallCount);
    }

    [Fact]
    public void TheDefaultsComeFromTheClientWithGammaOnePointTwo()
    {
        var (dx8, device) = GammaDx8();
        var view = new EnbMainView { Client = new Client(), GraphicsDefault = true, GraphicsDefaultChanged = true, GraphicsGamma = 90f };
        view.ApplyGraphicsOptions(dx8);
        Assert.Equal(1.2f, view.AppliedGamma);
        Assert.Equal((40000, 5, 9000, 0), (view.AppliedLandPoly, view.AppliedLandDetail, view.AppliedSpacePoly, view.AppliedTextureReduction));
        Assert.Single(device.GammaRamps);
        Assert.Equal(0, dx8.TextureReduction);
    }

    [Fact]
    public void WithoutAChangeOnlyTheClampsRun()
    {
        var (dx8, device) = GammaDx8();
        var view = new EnbMainView { AppliedGamma = 5f, AppliedLandPoly = 1, AppliedLandDetail = 9, AppliedSpacePoly = 50000, AppliedTextureReduction = -1, GraphicsValuesChanged = false };
        view.ApplyGraphicsOptions(dx8);
        Assert.Equal((3f, 8000, 7, 40000, 0), (view.AppliedGamma, view.AppliedLandPoly, view.AppliedLandDetail, view.AppliedSpacePoly, view.AppliedTextureReduction));
        Assert.Empty(device.Calls);
        var defaulted = new EnbMainView { GraphicsDefault = true, GraphicsValuesChanged = true };
        defaulted.ApplyGraphicsOptions(dx8);
        Assert.Empty(device.Calls);
    }

    [Fact]
    public void TheRampGoesToTheDeviceInAWindowTooAndNeverToTheDesktop()
    {
        var (dx8, device) = GammaDx8();
        dx8.Windowed = true;
        dx8.SetGamma(2f, 0f, 1f, true);
        dx8.Windowed = false;
        dx8.Caps!.Gamma = false;
        dx8.SetGamma(2f, 0f, 1f, false);
        Assert.Equal(["SetGammaRamp 1", "SetGammaRamp 0"], device.Calls);
        Assert.Equal(2, dx8.CallCount);
    }

    [Fact]
    public void TheInitialisationAppliesTheOptions()
    {
        var (dx8, device) = GammaDx8();
        var options = new EnbTestMainViewOptions();
        options.Floats["Graphics_Gamma"] = 100f;
        options.Floats["Graphics_Texture_Size"] = 100f;
        var view = new EnbMainView();
        view.InitializeRenderResources(dx8, false, 0, options);
        try
        {
            Assert.Equal(3f, view.AppliedGamma);
            Assert.Equal(0, view.AppliedTextureReduction);
            Assert.Single(device.GammaRamps);
        }
        finally { view.ReleaseRenderResources(); }
    }
}
