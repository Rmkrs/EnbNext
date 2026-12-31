namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshPrototypeTests
{
    [Fact]
    public void PrototypeForwardsToItsMesh()
    {
        var mesh = new EnbMeshClass { Model = new EnbMeshModelClass { Name = "BOX01" } };
        var prototype = new EnbMeshPrototype(mesh);
        Assert.Null(prototype.NextInBucket);
        Assert.Same(mesh, prototype.Mesh);
        Assert.Equal("BOX01", prototype.GetName());
        Assert.Equal(0, prototype.GetClassId());
    }

    [Fact]
    public void CreateClonesTheHeldMesh()
    {
        var mesh = new EnbMeshClass { Model = new EnbMeshModelClass { Name = "BOX01" } };
        var prototype = new EnbMeshPrototype(mesh);
        var first = Assert.IsType<EnbMeshClass>(prototype.Create());
        var second = Assert.IsType<EnbMeshClass>(prototype.Create());
        Assert.NotSame(first, second);
        Assert.NotSame(mesh, first); Assert.NotSame(mesh, second);
        Assert.Same(mesh.Model, first.Model); Assert.Same(mesh.Model, second.Model);
        Assert.NotEqual(first.UniqueId, second.UniqueId);
    }
}
