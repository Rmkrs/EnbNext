namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneRegisterTests
{
    [Fact]
    public void LightsKeepTheirOrder()
    {
        var scene = new EnbSimpleSceneClass();
        var l1 = new EnbLightClass(0);
        var l2 = new EnbLightClass(0);
        scene.Register(l1, 1);
        scene.Register(l2, 1);
        Assert.Equal([l1, l2], scene.LightList.Items());
        Assert.Equal(2, l1.RefCount);
    }

    [Fact]
    public void UpdateAndReleaseListsAreNewestFirst()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        scene.Register(a, 0);
        scene.Register(b, 0);
        Assert.Equal([b, a], scene.UpdateList.Items());
        scene.Register(a, 2);
        scene.Register(b, 2);
        Assert.Equal([b, a], scene.ReleaseList.Items());
        Assert.Equal(3, a.RefCount);
        scene.Register(a, 0);
        Assert.Equal(3, a.RefCount);
        Assert.Equal([b, a], scene.UpdateList.Items());
    }

    [Fact]
    public void AnUnknownTypeDoesNothing()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        scene.Register(obj, 3);
        scene.Unregister(obj, 3);
        Assert.Equal(1, obj.RefCount);
        Assert.Empty(scene.UpdateList.Items());
        Assert.Empty(scene.ReleaseList.Items());
    }

    [Fact]
    public void RegisterThenUnregisterLeavesEachListEmpty()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        var light = new EnbLightClass(0);
        scene.Register(a, 0); scene.Register(a, 2); scene.Register(light, 1);
        Assert.Equal(3, a.RefCount);
        scene.Unregister(a, 0); scene.Unregister(a, 2); scene.Unregister(light, 1);
        Assert.Empty(scene.UpdateList.Items());
        Assert.Empty(scene.ReleaseList.Items());
        Assert.Empty(scene.LightList.Items());
        Assert.Equal((1, 1), (a.RefCount, light.RefCount));
    }

    [Fact]
    public void UnregisteringAnUnlistedObjectChangesNothing()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        scene.Unregister(a, 0);
        Assert.Equal(1, a.RefCount);
    }

    [Fact]
    public void RegisteringTwiceLinksOnce()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        scene.Register(a, 0);
        scene.Register(a, 0);
        Assert.Equal([a], scene.UpdateList.Items());
        Assert.Equal(2, a.RefCount);
    }

    [Fact]
    public void OnFrameUpdateDoesNothing()
    {
        var obj = new TestRenderObjClass();
        var (bits, refs) = (obj.Bits, obj.RefCount);
        obj.OnFrameUpdate();
        Assert.Equal((bits, refs), (obj.Bits, obj.RefCount));
        new EnbCameraClass().OnFrameUpdate();
    }
}
