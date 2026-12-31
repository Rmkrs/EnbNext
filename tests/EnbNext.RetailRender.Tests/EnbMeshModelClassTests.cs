namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshModelClassTests
{
    [Fact]
    public void DefaultConstructorWritesRetailValues()
    {
        var model = new EnbMeshModelClass();
        Assert.Equal((EnbMeshModelBits)0x1, model.Bits);
        Assert.Null(model.Name);
        Assert.Equal(0, model.SortLevel);
        Assert.Equal(0, model.PolygonCount);
        Assert.False(model.Registered);
        Assert.Equal(0u, model.Attributes);
        Assert.Equal(0, model.VertexCount);
        Assert.True(model.PolygonIndices.IsNull); Assert.True(model.Positions.IsNull); Assert.True(model.Normals.IsNull);
    }

    [Fact]
    public void TheCurrentMaterialIsTheDefaultOne()
    {
        var model = new EnbMeshModelClass();
        Assert.True(model.DefaultMaterial == model.CurrentMaterial);
        Assert.Equal(1, model.CurrentMaterial.PassCount);
        Assert.True(model.AlternateMaterial.IsNull);
    }

    [Fact]
    public void GetNameReturnsTheNameField()
    {
        var model = new EnbMeshModelClass();
        Assert.Null(model.GetName());
        model.Name = "SHIP.BODY";
        Assert.Equal("SHIP.BODY", model.GetName());
    }

    [Fact]
    public void BitsAreTheTracedValues()
    {
        Assert.Equal(0x1u, (uint)EnbMeshModelBits.ConstructedBit);
        Assert.Equal(0x4u, (uint)EnbMeshModelBits.RecomputeNormals);
        Assert.Equal(0x10u, (uint)EnbMeshModelBits.Sort);
        Assert.Equal(0x200u, (uint)EnbMeshModelBits.CameraFacing);
        Assert.Equal(0x400u, (uint)EnbMeshModelBits.Skin);
    }
}
