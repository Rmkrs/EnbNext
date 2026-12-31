namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodRemoveSubObjectTests
{
    private static EnbHLodClass Hlod()
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "HULL", "WING", "GUN" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 1,
            Levels = [new EnbHLodDefinitionLevel { SubObjectCount = 3, SubObjectNames = ["HULL", "WING", "GUN"], SubObjectPivots = [0, 0, 0] }],
        };
        return new EnbHLodClass(def, assets);
    }

    [Fact]
    public void RemovingALevelMemberShiftsTheRestDown()
    {
        var hlod = Hlod();
        var wing = hlod.Levels[0].SubObjects[1].RenderObj;
        Assert.Equal(1, hlod.RemoveSubObject(wing));
        Assert.Equal(["HULL", "GUN"], hlod.Levels[0].SubObjects.Items().Select(s => s.RenderObj.GetName()));
        Assert.Null(wing.Container);
    }

    [Fact]
    public void RemovingAnAdditionalModelWorksTheSame()
    {
        var hlod = Hlod();
        var light = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(light, 0);
        Assert.Equal(1, hlod.RemoveSubObject(light));
        Assert.Empty(hlod.AdditionalModels.SubObjects.Items());
        Assert.Null(light.Container);
    }

    [Fact]
    public void AnUnknownObjectReturnsZero()
    {
        var hlod = Hlod();
        Assert.Equal(0, hlod.RemoveSubObject(new TestRenderObjClass()));
        Assert.Equal(3, hlod.Levels[0].SubObjects.Count);
    }

    [Fact]
    public void InASceneTheRemovedObjectLosesTheScene()
    {
        var hlod = Hlod();
        hlod.SetSceneField(new RecordingSceneClass());
        var hull = hlod.Levels[0].SubObjects[0].RenderObj;
        Assert.NotNull(hull.Scene);
        hull.RemoveFromScene();
        Assert.Null(hull.Scene);
        Assert.Null(hull.Container);
        Assert.Equal(2, hlod.Levels[0].SubObjects.Count);
    }
}
