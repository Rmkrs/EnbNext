using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMaterialInfoClassTests
{
    internal static EnbTextureClass Tex(string name = "t.tga")
        => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, name, 0, 0, false);

    [Fact]
    public void ANewInfoHasOneReferenceAndEmptyVectors()
    {
        var info = new EnbMaterialInfoClass();
        Assert.Equal(1, info.RefCount);
        Assert.Empty(info.VertexMaterials.Items());
        Assert.Empty(info.Textures.Items());
    }

    [Fact]
    public void AddTextureAppendsInOrder()
    {
        var info = new EnbMaterialInfoClass();
        var textures = Enumerable.Range(0, 12).Select(i => Tex(i + ".tga")).ToArray();
        for (int i = 0; i < textures.Length; i++) Assert.Equal(i, info.AddTexture(textures[i]));
        Assert.Equal(textures, info.Textures.Items());
        Assert.All(textures, t => Assert.Equal(2, t.RefCount));
    }

    [Fact]
    public void ResetEmptiesBoth()
    {
        var info = new EnbMaterialInfoClass();
        info.AddTexture(Tex());
        info.VertexMaterials.Add(new EnbVertexMaterialClass());
        info.Reset();
        Assert.Empty(info.VertexMaterials.Items());
        Assert.Empty(info.Textures.Items());
    }

    [Fact]
    public void AModelOwnsOneAndResetGeometryEmptiesIt()
    {
        var model = new EnbMeshModelClass();
        Assert.False(model.MaterialInfo.IsNull);
        model.MaterialInfo.AddTexture(Tex());
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        model.ResetGeometry(1, 3, 1);
        Assert.Empty(model.MaterialInfo.VertexMaterials.Items());
        Assert.Empty(model.MaterialInfo.Textures.Items());
    }
}
