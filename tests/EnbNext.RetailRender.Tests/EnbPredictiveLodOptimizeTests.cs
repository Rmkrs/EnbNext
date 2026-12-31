namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbPredictiveLodOptimizeTests
{
    private static EnbHLodClass Hlod(string name, int levels, float[] costs, float[] values)
    {
        var assets = new EnbW3DAssetManager();
        var names = Enumerable.Range(0, levels).Select(i => $"{name}{i}").ToArray();
        foreach (var n in names) assets.AddPrototype(new TestPrototypeClass(n, () => new RecordingHLodMember(n)));
        var def = new EnbHLodDefinition
        {
            Name = name, HTreeName = "", LodCount = levels,
            Levels = [.. names.Select(n => new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = [n], SubObjectPivots = [0] })],
        };
        var hlod = new EnbHLodClass(def, assets);
        costs.CopyTo(hlod.CostArray);
        values.CopyTo(hlod.ValueArray);
        return hlod;
    }

    [Fact]
    public void IncrementsWithinBudgetAndStopsWhenTheSameObjectComesBack()
    {
        EnbPredictiveLodOptimizer.Clear();
        try
        {
            var a = Hlod("A", 3, [10, 20, 40], [float.MaxValue, 2, 1, -1]);
            var b = Hlod("B", 2, [5, 30], [float.MaxValue, 3, -1]);
            EnbPredictiveLodOptimizer.Add(a);
            EnbPredictiveLodOptimizer.Add(b);
            Assert.Equal(15f, EnbPredictiveLodOptimizer.TotalCost);
            EnbPredictiveLodOptimizer.Optimize(40f);
            Assert.Equal(0, a.CurrentLod);
            Assert.Equal(1, b.CurrentLod);
            Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
        }
        finally
        {
            EnbPredictiveLodOptimizer.Clear();
        }
    }

    [Fact]
    public void AnEmptyListKeepsTheTotal()
    {
        EnbPredictiveLodOptimizer.Clear();
        try
        {
            EnbPredictiveLodOptimizer.TotalCost = 7f;
            EnbPredictiveLodOptimizer.Optimize(100f);
            Assert.Equal(7f, EnbPredictiveLodOptimizer.TotalCost);
        }
        finally
        {
            EnbPredictiveLodOptimizer.Clear();
        }
    }

    [Fact]
    public void AnObjectAtItsMaxLodKeepsItsLevelAndIsReleased()
    {
        EnbPredictiveLodOptimizer.Clear();
        try
        {
            var a = Hlod("A", 2, [10, 20], [float.MaxValue, -1, -1]);
            EnbPredictiveLodOptimizer.Add(a);
            EnbPredictiveLodOptimizer.Optimize(100f);
            Assert.Equal(0, a.CurrentLod);
            Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
        }
        finally
        {
            EnbPredictiveLodOptimizer.Clear();
        }
    }
}
