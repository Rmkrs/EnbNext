namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneAddTests
{
    [Fact]
    public void ANewSceneHasTheConstructorDefaults()
    {
        var scene = new EnbSimpleSceneClass();
        Assert.Equal((1, 2, 0, false), (scene.RefCount, scene.FillMode, scene.PolygonMode, scene.FogEnabled));
        Assert.Equal(new System.Numerics.Vector3(0.5f), scene.Ambient);
        Assert.Equal((0f, 1000f), (scene.FogStart, scene.FogEnd));
        Assert.Equal(System.Numerics.Vector3.Zero, scene.FogColor);
        Assert.False(scene.VisibilityChecked);
        Assert.Empty(scene.RenderList.Items());
        Assert.Empty(scene.UpdateList.Items());
        Assert.Empty(scene.LightList.Items());
        Assert.Empty(scene.ReleaseList.Items());
    }

    [Fact]
    public void AddToSceneListsTheObjectAndAddsAReference()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        obj.AddToScene(scene);
        Assert.Same(scene, obj.Scene);
        Assert.Equal([obj], scene.RenderList.Items());
        Assert.Equal(2, obj.RefCount);
    }

    [Fact]
    public void AnObjectAddedTwiceIsCountedOnceAndGoesWhenItIsRemoved()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        var other = new TestRenderObjClass();
        obj.AddToScene(scene);
        other.AddToScene(scene);
        obj.AddToScene(scene);
        Assert.Equal(2, obj.RefCount);
        Assert.Equal([other, obj], scene.RenderList.Items()); // where it was
        obj.ReleaseRef();
        obj.RemoveFromScene();
        Assert.True(obj.Freed);
        Assert.Equal([other], scene.RenderList.Items());
    }

    [Fact]
    public void TheListIsNewestFirst()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        scene.AddRenderObject(a);
        scene.AddRenderObject(b);
        Assert.Equal([b, a], scene.RenderList.Items());
    }

    [Fact]
    public void AnHlodSetsItsMembersSceneButOnlyItIsListed()
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "L0", "L1", "L2" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 3,
            Levels = [.. new[] { "L0", "L1", "L2" }.Select(n => new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = [n], SubObjectPivots = [0] })],
        };
        var hlod = new EnbHLodClass(def, assets);
        var scene = new EnbSimpleSceneClass();
        scene.AddRenderObject(hlod);
        Assert.Same(scene, hlod.Levels[0].SubObjects[0].RenderObj.Scene);
        Assert.Null(hlod.Levels[1].SubObjects[0].RenderObj.Scene);
        Assert.Equal([hlod], scene.RenderList.Items());
    }

    [Fact]
    public void RemoveUnlinksClearsTheSceneAndDropsTheReference()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        obj.AddToScene(scene);
        scene.RemoveRenderObject(obj);
        Assert.Null(obj.Scene);
        Assert.Empty(scene.RenderList.Items());
        Assert.Equal(1, obj.RefCount);
        scene.RemoveRenderObject(obj);
        Assert.Equal(1, obj.RefCount);
    }
}
