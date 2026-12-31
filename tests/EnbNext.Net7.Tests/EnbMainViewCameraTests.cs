using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>MainViewSetCamera 005123C0 and 00741180's camera step.</summary>
public sealed class EnbMainViewCameraTests
{
    [Fact]
    public void SetCameraSwapsTheReference()
    {
        var view = new EnbMainView();
        var a = new EnbCameraClass();
        view.SetCamera(a);
        Assert.Same(a, view.Camera);
        Assert.Equal(2, a.RefCount);
        var b = new EnbCameraClass();
        view.SetCamera(b);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(2, b.RefCount);
        view.SetCamera(null);
        Assert.Null(view.Camera);
        Assert.Equal(1, b.RefCount);
    }

    [Fact]
    public void BootCameraHasTheClipPlanesAndOneReference()
    {
        var view = new EnbMainView();
        var camera = EnbMainView.CreateBootCamera(view);
        Assert.Same(camera, view.Camera);
        Assert.Equal(1, camera.RefCount);
        Assert.Equal(6f, camera.ZNear);
        Assert.Equal(600000f, camera.ZFar);
    }
}
