namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodStepTests
{
    private static EnbHLodClass Hlod()
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "L0", "L1", "L2" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 3,
            Levels = [.. new[] { "L0", "L1", "L2" }.Select(n => new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = [n], SubObjectPivots = [0] })],
        };
        return new EnbHLodClass(def, assets);
    }

    [Fact]
    public void StepsMoveTheLevelAndTheScene()
    {
        var hlod = Hlod();
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        hlod.IncrementLod();
        hlod.IncrementLod();
        Assert.Equal(2, hlod.CurrentLod);
        Assert.Same(scene, hlod.Levels[2].SubObjects[0].RenderObj.Scene);
        Assert.Null(hlod.Levels[0].SubObjects[0].RenderObj.Scene);
        hlod.DecrementLod();
        Assert.Equal(1, hlod.CurrentLod);
        Assert.Same(scene, hlod.Levels[1].SubObjects[0].RenderObj.Scene);
        Assert.Null(hlod.Levels[2].SubObjects[0].RenderObj.Scene);
    }

    [Fact]
    public void StepsAreNoOpsWithNoLevels()
    {
        var hlod = new EnbHLodClass(new EnbHLodDefinition { Name = "EMPTY", HTreeName = "", LodCount = 0 }, new EnbW3DAssetManager());
        hlod.IncrementLod();
        hlod.DecrementLod();
        Assert.Equal(0, hlod.CurrentLod);
        var three = Hlod();
        three.DecrementLod();
        Assert.Equal(0, three.CurrentLod);
        three.SetLodLevel(2);
        three.IncrementLod();
        Assert.Equal(2, three.CurrentLod);
    }

    [Fact]
    public void CostAndValuesReadTheArraysAtTheCurrentLevel()
    {
        var hlod = Hlod();
        new[] { 1f, 2f, 3f }.CopyTo(hlod.CostArray);
        new[] { 10f, 20f, 30f, 40f }.CopyTo(hlod.ValueArray);
        hlod.SetLodLevel(1);
        Assert.Equal(2f, hlod.GetCost());
        Assert.Equal(20f, hlod.GetValue());
        Assert.Equal(30f, hlod.GetPostIncrementValue());
    }
}
