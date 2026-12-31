using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMaterialDescriptionEmptyTests
{
    [Fact]
    public void ANewDescriptionIsEmpty() => Assert.True(new EnbMaterialDescription().IsEmpty());

    public static TheoryData<string> Setters => new()
    {
        "diffuse", "specular", "uv", "texture-3-1", "polytexture-2-0", "material-1", "vertexmaterials-0",
    };

    [Theory]
    [MemberData(nameof(Setters))]
    public void EachArrayAloneMakesItNonEmpty(string what)
    {
        var m = new EnbMaterialDescription();
        switch (what)
        {
            case "diffuse": m.DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(1); break;
            case "specular": m.SpecularColors = EnbShareBuffer<uint>.MakeZeroed(1); break;
            case "uv": m.UVArrays[5] = EnbShareBuffer<Vector2>.MakeHashed(1); break;
            case "texture-3-1": m.Textures.Store(3 * 2 + 1, TestTextures.Make()); break;
            case "polytexture-2-0": m.PolygonTextures[2 * 2] = new EnbRefPointerArray<EnbTextureClass>(1); break;
            case "material-1": m.VertexMaterials.Store(1, new EnbVertexMaterialClass()); break;
            case "vertexmaterials-0": m.PolygonVertexMaterials[0] = new EnbRefPointerArray<EnbVertexMaterialClass>(1); break;
        }
        Assert.False(m.IsEmpty());
    }

    [Fact]
    public void ShadersSourcesAndUVSetIndicesAreNotLookedAt()
    {
        var m = new EnbMaterialDescription();
        m.Shaders[2] = 0x1234;
        m.PolygonShaders[1] = [1, 2];
        m.UVSetIndex[0] = 3;
        m.DiffuseColorSource[0] = 1;
        m.IlluminationColorSource[3] = 1;
        Assert.True(m.IsEmpty());
    }
}
