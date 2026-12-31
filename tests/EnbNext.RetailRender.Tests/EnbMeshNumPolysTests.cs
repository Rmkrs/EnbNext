namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshNumPolysTests
{
    [Fact]
    public void NoModelGivesZeroAndTheZeroCost()
    {
        var mesh = new EnbMeshClass();
        Assert.Equal(0, mesh.GetNumPolys());
        Assert.Equal(1.0e-6f, mesh.GetCost());
    }

    [Fact]
    public void PassesTimesPolygons()
    {
        var model = new EnbMeshModelClass { PolygonCount = 12 };
        model.CurrentMaterial.PassCount = 2;
        var mesh = new EnbMeshClass { Model = model };
        Assert.Equal(24, mesh.GetNumPolys());
        Assert.Equal(24f, mesh.GetCost());
        model.CurrentMaterial.PassCount = 3;
        Assert.Equal(36, mesh.GetNumPolys());
    }
}
