namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjClassSceneTests
{
    [Fact]
    public void AddToSceneStoresTheSceneAndAddsOnce()
    {
        var scene = new RecordingSceneClass();
        var obj = new TestRenderObjClass();
        obj.AddToScene(scene);
        Assert.Same(scene, obj.Scene);
        Assert.Same(scene, obj.GetScene());
        Assert.Equal(["Add"], scene.Calls);
    }

    [Fact]
    public void RemoveFromSceneWithoutContainerAsksTheSceneAndKeepsTheField()
    {
        var scene = new RecordingSceneClass();
        var obj = new TestRenderObjClass();
        obj.AddToScene(scene);
        obj.RemoveFromScene();
        Assert.Equal(["Add", "Remove"], scene.Calls);
        Assert.Same(scene, obj.Scene);
    }

    [Fact]
    public void RemoveFromSceneWithContainerAsksTheContainer()
    {
        var scene = new RecordingSceneClass();
        var container = new TestRenderObjClass { RecordRemovals = true };
        var obj = new TestRenderObjClass();
        obj.AddToScene(scene);
        obj.SetContainer(container);
        obj.RemoveFromScene();
        Assert.Equal([obj], container.Removed);
        Assert.Equal(["Add"], scene.Calls);
    }

    [Fact]
    public void BaseRemoveSubObjectReturnsZero()
        => Assert.Equal(0, new TestRenderObjClass().RemoveSubObject(new TestRenderObjClass()));

    [Fact]
    public void SceneFieldWritersTouchOnlyTheScene()
    {
        var scene = new RecordingSceneClass();
        var container = new TestRenderObjClass();
        var obj = new TestRenderObjClass();
        obj.SetContainer(container);
        obj.SetSceneField(scene);
        Assert.Same(scene, obj.Scene);
        Assert.Same(container, obj.GetContainer());
        obj.ClearSceneField(scene);
        Assert.Null(obj.Scene);
        Assert.Same(container, obj.Container);
        Assert.Empty(scene.Calls);
        obj.SetContainer(null);
        Assert.Null(obj.GetContainer());
    }
}
