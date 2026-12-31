namespace EnbNext.RetailRender.Tests;

public sealed class EnbContainerCategoryTests
{
    private static EnbMeshModelClass Model(ushort[] indices, uint[] shaders)
    {
        var model = new EnbMeshModelClass { PolygonCount = shaders.Length, VertexCount = 8, PolygonIndices = [.. indices] };
        model.CurrentMaterial.PolygonShaders[0] = EnbShareBuffer.Create<uint>(shaders);
        return model;
    }

    [Fact]
    public void TwoShadersMakeTwoCategoriesWithOneRangeEach()
    {
        var device = new RecordingDX8Device();
        var container = new EnbRigidContainer(0x112, false);
        var model = Model([0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7], [0x10, 0x20, 0x10, 0x20]);
        container.GenerateCategories(model, 0, new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, false, 1);

        Assert.Equal(["CreateIndexBuffer"], device.Calls);
        Assert.Equal(12000, container.SharedIndexBuffer!.IndexCount);
        Assert.Equal(12, container.UsedIndices);
        var categories = container.Categories(0).Items();
        Assert.Equal(2, categories.Length);
        Assert.Equal(0x10u, categories[0].Shader); Assert.Equal(0x20u, categories[1].Shader);

        var first = Assert.Single(categories[0].Ranges().Items());
        Assert.Equal(0, first.IndexStart); Assert.Equal(6, first.IndexCount); Assert.Equal(0, first.MinVertex); Assert.Equal(7, first.VertexSpan);
        var second = Assert.Single(categories[1].Ranges().Items());
        Assert.Equal(6, second.IndexStart); Assert.Equal(6, second.IndexCount); Assert.Equal(1, second.MinVertex); Assert.Equal(7, second.VertexSpan);
        Assert.Equal([0, 1, 2, 4, 5, 6, 2, 1, 3, 6, 5, 7], container.SharedIndexBuffer.Lock(0, 12).ToArray());
    }

    [Fact]
    public void ASecondModelAppendsAndReusesTheCategories()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(Model([0, 1, 2, 2, 1, 3], [0x10, 0x20]), 0, dx8, false, 1);
        var model = Model([0, 1, 2], [0x20]);
        container.GenerateCategories(model, 4, dx8, false, 1);

        Assert.Equal(["CreateIndexBuffer"], device.Calls);
        Assert.Equal(9, container.UsedIndices);
        Assert.Equal(2, container.Categories(0).Items().Length);
        var records = container.Categories(0).Items()[1].Ranges().Items();
        Assert.Equal(2, records.Length);
        Assert.Same(model, records[1].Model);
        Assert.Equal(6, records[1].IndexStart); Assert.Equal(4, records[1].VertexBase); Assert.Equal(3, records[1].IndexCount);
    }

    [Fact]
    public void SecondModelIndicesAreOffsetByVertexBase()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(Model([0, 1, 2, 2, 1, 3], [0x10, 0x10]), 0, dx8, false, 1);
        container.GenerateCategories(Model([0, 1, 2], [0x10]), 4, dx8, false, 1);
        Assert.Equal([0, 1, 2, 2, 1, 3, 4, 5, 6], container.SharedIndexBuffer!.Lock(0, 9).ToArray());
        var second = container.Categories(0).Items()[0].Ranges().Items()[1];
        Assert.Equal(4, second.MinVertex); Assert.Equal(3, second.VertexSpan);
    }

    [Fact]
    public void NPatchFlagSetsShaderBit0x20000()
    {
        var model = Model([0, 1, 2], [0x10]);
        model.Bits |= (EnbMeshModelBits)0x10000;
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(model, 0, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, true, 1);
        Assert.Equal(0x20010u, container.Categories(0).Items()[0].Shader);
        var plain = new EnbRigidContainer(0x112, false);
        plain.GenerateCategories(model, 0, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 1);
        Assert.Equal(0x10u, plain.Categories(0).Items()[0].Shader);
    }

    [Fact]
    public void SortingAndTheDeviceCapsChooseTheIndexBuffer()
    {
        var device = new RecordingDX8Device();
        var sorting = new EnbRigidContainer(0x252, true);
        var model = Model([0, 1, 2], [0x10]);
        sorting.GenerateCategories(model, 0, new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, true, 2);
        Assert.Empty(device.Calls);
        Assert.Equal(1, sorting.SharedIndexBuffer!.Mode);
        // The sort flag does not touch the shader: 0x20000 is the N-patch flag.
        Assert.Equal(0x10u, sorting.Categories(0).Items()[0].Shader);
    }
}
