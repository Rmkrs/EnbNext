namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRenderObjLodPrepareTests
{
    private sealed class Polys(int count) : EnbRenderObjClass
    {
        public override int GetNumPolys() => count;
        public override EnbRenderObjClass Clone() => new Polys(count);
        public override int GetClassId() => -1;
    }

    [Fact]
    public void GetCostIsThePolygonCountOrTheZeroCost()
    {
        Assert.Equal(12f, new Polys(12).GetCost());
        Assert.Equal(1.0e-6f, new Polys(0).GetCost());
        Assert.Equal(1.0e-6f, EnbRenderObjClass.ZeroPolyCost);
    }

    [Fact]
    public void PrepareLodAddsTheCostButNotTheObject()
    {
        EnbPredictiveLodOptimizer.Clear();
        try
        {
            new Polys(7).PrepareLod(new EnbCameraClass());
            Assert.Equal(7f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
            var member = new RecordingHLodMember("M") { Cost = 2.5f };
            member.PrepareLod(new EnbCameraClass());
            Assert.Equal(9.5f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.Contains("GetCost", member.Calls);
        }
        finally
        {
            EnbPredictiveLodOptimizer.Clear();
        }
    }

    [Fact]
    public void CalculateCostValueArraysFillsTheSentinels()
    {
        float[] values = [5f, 5f], costs = [5f];
        Assert.Equal(0, new Polys(3).CalculateCostValueArrays(0.25f, values, costs));
        Assert.Equal([float.MaxValue, -1f], values);
        Assert.Equal([3f], costs);
        Assert.Equal(0x7F7FFFFF, BitConverter.SingleToInt32Bits(EnbPredictiveLodOptimizer.AtMinLod));
        Assert.Equal(-1f, EnbPredictiveLodOptimizer.AtMaxLod);
    }
}
