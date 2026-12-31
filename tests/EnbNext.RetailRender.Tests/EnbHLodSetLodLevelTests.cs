namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodSetLodLevelTests
{
    private static EnbHLodClass Hlod()
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "LOW", "HIGH" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["LOW"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["HIGH"], SubObjectPivots = [0] },
            ],
        };
        return new EnbHLodClass(def, assets);
    }

    [Fact]
    public void LevelsAreClamped()
    {
        var hlod = Hlod();
        hlod.SetLodLevel(9);
        Assert.Equal(1, hlod.GetLodLevel());
        hlod.SetLodLevel(-3);
        Assert.Equal(0, hlod.GetLodLevel());
        Assert.Equal(2, hlod.GetLodCount());
    }

    [Fact]
    public void InASceneTheMembershipMovesWithTheLevel()
    {
        var hlod = Hlod();
        var extra = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(extra, 0);
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        var low = hlod.Levels[0].SubObjects[0].RenderObj;
        var high = hlod.Levels[1].SubObjects[0].RenderObj;
        Assert.Same(scene, low.Scene);
        Assert.Null(high.Scene);
        hlod.SetLodLevel(1);
        Assert.Null(low.Scene);
        Assert.Same(scene, high.Scene);
        Assert.Same(scene, extra.Scene);
    }

    [Fact]
    public void OutsideASceneOnlyTheLevelChanges()
    {
        var hlod = Hlod();
        var high = (RecordingHLodMember)hlod.Levels[1].SubObjects[0].RenderObj;
        high.Calls.Clear();
        hlod.SetLodLevel(1);
        Assert.Equal(1, hlod.CurrentLod);
        Assert.Empty(high.Calls);
        hlod.SetLodLevel(1);
        Assert.Empty(high.Calls);
    }
}
