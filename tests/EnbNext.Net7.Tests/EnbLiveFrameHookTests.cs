using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Each of MainView's three frames is one render, whatever its order of the scenes.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLiveFrameHookTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(5, false)]
    public void EachModeFrameIsOneRender(int frame, bool byte10FA)
    {
        using var fixture = new EnbMainViewHostTests();
        var view = fixture.MakeView(byte10FA);
        int result = frame switch
        {
            0 => view.RenderSpaceFrame(2f, 900f),
            1 => view.RenderPlanetFrame(2f, 900f),
            _ => view.RenderGasGiantFrame(2f, 900f),
        };
        Assert.Equal(0, result);
        Assert.False(EnbWW3D.InRender);
        Assert.Equal(1, EnbWW3D.FrameCount);
    }
}
