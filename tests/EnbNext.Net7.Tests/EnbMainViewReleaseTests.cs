using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>ReleaseMainViewResources 0050C2F0: the light loop over +0x154..+0x160 and the releases after it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewReleaseTests
{
    [Fact]
    public void TheSecondLightsLeaveScene120AndAreReleased()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        var scene = view.Scene120!;
        var second = view.Lights154.Select(l => l!).ToArray();
        var first = view.Lights144.Select(l => l!).ToArray();
        var last = view.Light164!;
        Assert.All(second, l => Assert.Same(scene, l.GetScene()));
        scene.AddRef();
        view.ReleaseRenderResources();
        try
        {
            // vt+0x10 took each light out of +0x120 (its reference gone), the slot's release took the other.
            Assert.All(second, l => Assert.Equal(0, l.RefCount));
            Assert.All(second, l => Assert.Null(l.GetScene()));
            Assert.Empty(scene.RenderList.Items());
            Assert.All(view.Lights154, Assert.Null);
            // The first light of each pair and +0x164 are not released by 0050C2F0.
            Assert.All(first, l => Assert.Equal(1, l.RefCount));
            Assert.Equal(1, last.RefCount);
            Assert.Null(view.Scene120);
        }
        finally { scene.ReleaseRef(); }
    }

    [Fact]
    public void TheCameraAndLandSlotsAreReleased()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        var camera = new EnbCameraClass();
        camera.AddRef();
        view.Camera = camera;
        view.ReleaseRenderResources();
        Assert.Equal(1, camera.RefCount);
        Assert.Null(view.Camera);
        Assert.Null(view.Land);
        Assert.Null(view.OrbitalManager);
        Assert.Null(view.Interface138);
        Assert.Null(view.Interface1D0);
    }
}
