namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbRigidContainerTests
{
    [Fact]
    public void ContainerConstructorWritesRetailValues()
    {
        var container = new EnbRigidContainer(0x112, true);
        var lists = new HashSet<nint>();
        for (int pass = 0; pass < 4; pass++)
        {
            Assert.True(container.Categories(pass).IsEmpty && container.Frame(pass).IsEmpty);
            Assert.True(lists.Add((nint)container.CategoryList(pass)) && lists.Add((nint)container.FrameList(pass)));
        }
        Assert.Equal(0, container.UsedIndices); Assert.Equal(0, container.UsedVertices);
        Assert.Equal(0x112u, container.Fvf);
        Assert.Equal(4, container.PassCount);
        Assert.True(container.Sorting);
        Assert.False(container.HasWork);
    }

    [Fact]
    public void CategoryConstructorWritesItsArguments()
    {
        var container = new EnbRigidContainer(0x252, false);
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        EnbTextureClass first = new(dx8, "a", 1, 0, false), second = new(dx8, "b", 1, 0, false);
        var material = new EnbVertexMaterialClass();
        var category = new CategoryView(container, first, second, 0x8441B, material, 2);
        Assert.Same(container, category.Container);
        Assert.Same(first, category.Texture(0)); Assert.Same(second, category.Texture(1));
        Assert.Equal(0x8441Bu, category.Shader);
        Assert.Same(material, category.VertexMaterial);
        Assert.Equal(2, category.Pass);
    }
}
