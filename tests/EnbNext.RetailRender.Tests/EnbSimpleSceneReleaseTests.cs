namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneReleaseTests
{
    private static EnbRenderInfoClass Info() => new(new EnbCameraClass());

    [Fact]
    public void PopFirstFollowsTheWalk()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        EnbMultiListTestItem a = new("A"), b = new("B");
        list.AddHead(a);
        list.AddHead(b);
        Assert.Same(b, list.PopFirst());
        Assert.Same(a, list.PopFirst());
        Assert.Null(list.PopFirst());
    }

    [Fact]
    public void AReleasedObjectLeavesTheScene()
    {
        var scene = new EnbSimpleSceneClass { VisibilityChecked = true };
        var obj = new TestRenderObjClass();
        scene.AddRenderObject(obj);
        scene.Register(obj, 2);
        var ri26_26 = Info();
        scene.Render(ref ri26_26, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        Assert.Empty(scene.RenderList.Items());
        Assert.Empty(scene.ReleaseList.Items());
        Assert.Equal(1, obj.RefCount);
    }

    [Fact]
    public void AContainedObjectIsRemovedByItsContainer()
    {
        var scene = new EnbSimpleSceneClass();
        var container = new TestRenderObjClass { RecordRemovals = true };
        var obj = new TestRenderObjClass();
        scene.AddRenderObject(obj);
        obj.SetContainer(container);
        scene.Register(obj, 2);
        scene.ProcessReleaseList();
        Assert.Equal([obj], container.Removed);
        Assert.Equal([obj], scene.RenderList.Items());
        Assert.Empty(scene.ReleaseList.Items());
        Assert.Equal(2, obj.RefCount);
    }

    [Fact]
    public void RemoveAllEmptiesTheRenderList()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        scene.AddRenderObject(a);
        scene.AddRenderObject(b);
        scene.RemoveAllRenderObjects();
        Assert.Empty(scene.RenderList.Items());
        Assert.Equal((false, false), (a.IsInScene(), b.IsInScene()));
        Assert.Equal((1, 1), (a.RefCount, b.RefCount));
    }
}
