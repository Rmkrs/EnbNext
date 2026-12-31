namespace EnbNext.RetailRender.Tests;

public sealed class EnbRigidContainerChecksumTests
{
    private static EnbMeshModelClass Model(int polygons, EnbVertexMaterialClass? material)
    {
        var indices = new ushort[polygons * 3];
        for (int i = 0; i < indices.Length; i++) indices[i] = (ushort)(i % 3);
        var model = new EnbMeshModelClass { PolygonCount = polygons, VertexCount = 3, PolygonIndices = [.. indices] };
        model.CurrentMaterial.Shaders[0] = 0x10;
        model.CurrentMaterial.VertexMaterials.Store(0, material);
        return model;
    }

    [Fact]
    public void ADirtyMaterialGetsItsChecksumStoredAndFilesIntoACategory()
    {
        var material = new EnbVertexMaterialClass();
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(Model(1, material), 0, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 1);
        var category = Assert.Single(container.Categories(0).Items());
        Assert.Same(material, category.VertexMaterial);
        Assert.False(material.Dirty);
        Assert.Equal(material.ComputeChecksum(), material.Checksum);
    }

    [Fact]
    public void AClearMaterialKeepsItsStoredChecksum()
    {
        var material = new EnbVertexMaterialClass { Checksum = 0x1234, Dirty = false };
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(Model(1, material), 0, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 1);
        Assert.Equal(0x1234u, material.Checksum);
    }

    [Fact]
    public void EqualChecksumsShareACategoryAndDifferentOnesDoNot()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(Model(1, new EnbVertexMaterialClass()), 0, dx8, false, 1);
        container.GenerateCategories(Model(1, new EnbVertexMaterialClass()), 3, dx8, false, 1);
        Assert.Single(container.Categories(0).Items());
        var lit = new EnbVertexMaterialClass { Lighting = true };
        container.GenerateCategories(Model(1, lit), 6, dx8, false, 1);
        Assert.Equal(2, container.Categories(0).Items().Length);
        // A material and none differ (none counts as 0).
        container.GenerateCategories(Model(1, null), 9, dx8, false, 1);
        Assert.Equal(3, container.Categories(0).Items().Length);
    }
}
