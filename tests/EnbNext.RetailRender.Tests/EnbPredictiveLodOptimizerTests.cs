namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbPredictiveLodOptimizerTests
{
    [Fact]
    public void AddListsTheObjectsAndSumsTheirCost()
    {
        EnbPredictiveLodOptimizer.Clear();
        var a = new RecordingHLodMember("A") { Cost = 10 };
        var b = new RecordingHLodMember("B") { Cost = 5 };
        EnbPredictiveLodOptimizer.Add(a);
        EnbPredictiveLodOptimizer.Add(b);
        Assert.Equal([a, b], EnbPredictiveLodOptimizer.Listed.ToArray());
        Assert.Equal(15f, EnbPredictiveLodOptimizer.TotalCost);
        EnbPredictiveLodOptimizer.Clear();
        Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
        Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
    }
}
