namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodCostValueTests
{
    private static EnbHLodClass Hlod(float[] maxScreenSize, float bias = 1f)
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
        float[] cost = [100, 50, 10], perSize = [10, 5, 1], value = [1, 2, 4];
        for (int i = 0; i < 3; i++)
        {
            hlod.Levels[i].MaxScreenSize = maxScreenSize[i];
            hlod.Levels[i].Cost = cost[i];
            hlod.Levels[i].CostPerSize = perSize[i];
            hlod.Levels[i].Value = value[i];
        }
        hlod.LodBias = bias;
        return hlod;
    }

    [Fact]
    public void ASizeBetweenLevels()
    {
        var hlod = Hlod([1, 4, float.MaxValue]);
        hlod.SetLodLevel(2);
        float[] values = new float[4], costs = new float[3];
        Assert.Equal(1, hlod.CalculateCostValueArrays(2f, values, costs));
        Assert.Equal([120f, 60f, 12f], costs);
        Assert.Equal([float.MaxValue, float.MaxValue, 4f * 1f * 2f / 12f, -1f], values);
        Assert.Equal(2, hlod.CurrentLod);
    }

    [Fact]
    public void ASmallSize()
    {
        var hlod = Hlod([1, 4, float.MaxValue]);
        float[] values = new float[4], costs = new float[3];
        Assert.Equal(0, hlod.CalculateCostValueArrays(0.5f, values, costs));
        Assert.Equal([105f, 52.5f, 10.5f], costs);
        Assert.Equal([float.MaxValue, 2f * 0.5f / 52.5f, 4f * 0.5f / 10.5f, -1f], values);
    }

    [Fact]
    public void EveryMaxBelowTheSize()
    {
        var hlod = Hlod([1, 2, 3]);
        float[] values = new float[4], costs = new float[3];
        Assert.Equal(2, hlod.CalculateCostValueArrays(5f, values, costs));
        Assert.Equal([float.MaxValue, float.MaxValue, float.MaxValue, -1f], values);
    }

    [Fact]
    public void BiasScalesTheLaterValues()
    {
        var hlod = Hlod([1, 4, float.MaxValue], bias: 2f);
        float[] values = new float[4], costs = new float[3];
        hlod.CalculateCostValueArrays(0.5f, values, costs);
        Assert.Equal([float.MaxValue, 2f * 2f * 0.5f / 52.5f, 4f * 2f * 0.5f / 10.5f, -1f], values);
    }
}
