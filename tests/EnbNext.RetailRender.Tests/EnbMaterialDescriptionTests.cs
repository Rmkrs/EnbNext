namespace EnbNext.RetailRender.Tests;

public sealed class EnbMaterialDescriptionTests
{
    [Fact]
    public void DefaultConstructorWritesRetailValues()
    {
        var material = new EnbMaterialDescription();
        Assert.Equal(1, material.PassCount);
        Assert.Equal(0, material.VertexCount);
        Assert.Equal(8, material.UVArrays.Length); Assert.All(material.UVArrays.ToArray(), x => Assert.True(x.IsNull));
        Assert.Equal(Enumerable.Repeat(-1, 8), material.UVSetIndex.ToArray());
        Assert.True(material.DiffuseColors.IsNull); Assert.True(material.SpecularColors.IsNull);
        Assert.Equal(8, material.Textures.Length); Assert.All(material.Textures.Items(), Assert.Null);
        Assert.Equal(new uint[4], material.Shaders);
        Assert.Equal(4, material.VertexMaterials.Length); Assert.All(material.VertexMaterials.Items(), Assert.Null);
        Assert.Equal(8, material.PolygonTextures.Length); Assert.All(material.PolygonTextures.ToArray(), x => Assert.True(x.IsNull));
        Assert.Equal(4, material.PolygonVertexMaterials.Length); Assert.All(material.PolygonVertexMaterials.ToArray(), x => Assert.True(x.IsNull));
        Assert.Equal(4, material.PolygonShaders.Length); Assert.All(material.PolygonShaders.ToArray(), x => Assert.True(x.IsNull));
    }

    [Fact]
    public void AccessorsReadThePerPolygonArrayOrTheWholePassValue()
    {
        var material = new EnbMaterialDescription();
        EnbTextureClass whole = TestTextures.Make(), first = TestTextures.Make(), second = TestTextures.Make();
        material.Textures.Store(1 * 2 + 1, whole);
        Assert.Same(whole, material.GetTexture(5, 1, 1));
        material.PolygonTextures[1 * 2 + 1] = [first, second];
        Assert.Same(second, material.GetTexture(1, 1, 1));
        Assert.Null(material.GetTexture(1, 0, 0));

        EnbVertexMaterialClass wholeMaterial = new(), firstMaterial = new(), secondMaterial = new();
        material.VertexMaterials.Store(2, wholeMaterial);
        Assert.Same(wholeMaterial, material.GetVertexMaterial(3, 2));
        material.PolygonVertexMaterials[2] = [firstMaterial, secondMaterial];
        Assert.Same(firstMaterial, material.GetVertexMaterial(0, 2));

        material.Shaders[3] = 0x1234;
        Assert.Equal(0x1234u, material.GetShader(7, 3));
        material.PolygonShaders[3] = [5, 6];
        Assert.Equal(6u, material.GetShader(1, 3));
    }

    [Fact]
    public void TheColourSourcesStartAtZeroAndResetClearsThem()
    {
        var material = new EnbMaterialDescription();
        Assert.Equal([0, 0, 0, 0], material.DiffuseColorSource);
        Assert.Equal([0, 0, 0, 0], material.IlluminationColorSource);
        for (int p = 0; p < 4; p++) { material.DiffuseColorSource[p] = 1; material.IlluminationColorSource[p] = 2; }
        material.Reset(3, 9, 2);
        Assert.Equal([0, 0, 0, 0], material.DiffuseColorSource);
        Assert.Equal([0, 0, 0, 0], material.IlluminationColorSource);
    }

    [Fact]
    public void WholePassSettersWriteTheirSlot()
    {
        var material = new EnbMaterialDescription();
        var vmat = new EnbVertexMaterialClass();
        var texture = TestTextures.Make();
        material.SetVertexMaterial(vmat, 2);
        material.SetShader(0x1234, 3);
        material.SetTexture(texture, 1, 1);
        Assert.Same(vmat, material.VertexMaterials[2]);
        Assert.Equal(0x1234u, material.Shaders[3]);
        Assert.Same(texture, material.Textures[3]);
    }

    [Fact]
    public void PerVertexAndPerPolygonSettersMakeTheirArrays()
    {
        var material = new EnbMaterialDescription();
        material.Reset(2, 3, 1);
        var vmat = new EnbVertexMaterialClass();
        var texture = TestTextures.Make();
        material.SetVertexVertexMaterial(1, vmat, 0);
        material.SetPolygonShader(1, 0x77, 1);
        material.SetPolygonTexture(0, texture, 0, 1);
        Assert.Equal(new EnbVertexMaterialClass?[] { null, vmat, null }, material.PolygonVertexMaterials[0].Items());
        Assert.Equal(new uint[] { 0, 0x77 }, material.PolygonShaders[1].ToArray());
        Assert.Equal(new EnbTextureClass?[] { texture, null }, material.PolygonTextures[1].Items());
    }
}
