using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbAlternateMaterialTests
{
    private static EnbMaterialDescription Alt(EnbMaterialDescription b, EnbMaterialDescription o)
    {
        var alt = new EnbMaterialDescription();
        alt.InitAlternate(b, o);
        return alt;
    }

    [Fact]
    public void CountsComeFromTheBase()
    {
        var b = new EnbMaterialDescription(); b.Reset(7, 9, 2);
        var o = new EnbMaterialDescription(); o.Reset(1, 1, 1);
        var alt = Alt(b, o);
        Assert.Equal((2, 9, 7), (alt.PassCount, alt.VertexCount, alt.PolygonCount));
    }

    [Fact]
    public void ColourArraysFromTheOverridesElseShared()
    {
        var b = new EnbMaterialDescription { DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(2), SpecularColors = EnbShareBuffer<uint>.MakeZeroed(2) };
        var o = new EnbMaterialDescription { DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(2) };
        var alt = Alt(b, o);
        Assert.True(o.DiffuseColors == alt.DiffuseColors);
        Assert.True(b.SpecularColors == alt.SpecularColors);
    }

    [Fact]
    public void UVArraysAndIndices()
    {
        var b = new EnbMaterialDescription();
        b.UVArrays[0] = EnbShareBuffer<Vector2>.MakeHashed(1); b.UVArrays[0].Hash = 11;
        b.UVArrays[1] = EnbShareBuffer<Vector2>.MakeHashed(1); b.UVArrays[1].Hash = 22;
        b.UVSetIndex[0] = 0; b.UVSetIndex[1] = 1;
        var o = new EnbMaterialDescription();
        o.UVArrays[0] = EnbShareBuffer<Vector2>.MakeHashed(1); o.UVArrays[0].Hash = 22;
        o.UVSetIndex[2] = 0;
        var alt = Alt(b, o);
        Assert.True(o.UVArrays[0] == alt.UVArrays[0]);
        Assert.Equal(22u, alt.UVArrays[0].Hash);
        // base set 0 (hash 11) is new: next free slot 1
        Assert.Equal(1, alt.UVSetIndex[0]);
        Assert.True(b.UVArrays[0] == alt.UVArrays[1]);
        Assert.Equal(11u, alt.UVArrays[1].Hash);
        // base set 1 (hash 22) is found by hash at slot 0
        Assert.Equal(0, alt.UVSetIndex[1]);
        // an overrides' index is taken as is
        Assert.Equal(0, alt.UVSetIndex[2]);
        // -1 on both stays -1
        Assert.Equal(-1, alt.UVSetIndex[3]);
    }

    [Fact]
    public void TexturesComeAsAPair()
    {
        var b = new EnbMaterialDescription();
        EnbTextureClass bt = TestTextures.Make(), bp = TestTextures.Make(), ot = TestTextures.Make();
        b.Textures.Store(0, bt); b.PolygonTextures[0] = [bp];
        b.Textures.Store(3, bt); b.PolygonTextures[3] = [bp];
        var o = new EnbMaterialDescription();
        o.Textures.Store(3, ot);
        var alt = Alt(b, o);
        Assert.Same(bt, alt.Textures[0]);
        Assert.True(b.PolygonTextures[0] == alt.PolygonTextures[0]);
        Assert.Same(ot, alt.Textures[3]);
        Assert.True(alt.PolygonTextures[3].IsNull);
    }

    [Fact]
    public void SourcesAndShaders()
    {
        var b = new EnbMaterialDescription();
        b.DiffuseColorSource[0] = 2; b.DiffuseColorSource[1] = 2; b.IlluminationColorSource[0] = 1;
        b.Shaders[1] = 0x55; b.PolygonShaders[2] = [1];
        var o = new EnbMaterialDescription();
        o.DiffuseColorSource[1] = 1; o.Shaders[1] = 0x99; o.IlluminationColorSource[2] = 1;
        var alt = Alt(b, o);
        Assert.Equal([2, 1, 0, 0], alt.DiffuseColorSource);
        Assert.Equal([0, 0, 0, 0], alt.IlluminationColorSource);
        Assert.Equal(0x55u, alt.Shaders[1]);
        Assert.True(b.PolygonShaders[2] == alt.PolygonShaders[2]);
    }

    [Fact]
    public void VertexMaterials()
    {
        var b = new EnbMaterialDescription();
        var o = new EnbMaterialDescription();
        var om = new EnbVertexMaterialClass();
        o.VertexMaterials.Store(1, om); o.PolygonVertexMaterials[1] = [om];
        var alt = Alt(b, o);
        Assert.Same(om, alt.VertexMaterials[1]);
        Assert.True(o.PolygonVertexMaterials[1] == alt.PolygonVertexMaterials[1]);
        Assert.Null(alt.VertexMaterials[0]);
    }

    [Fact]
    public void DeepCopiesTheBaseVertexMaterial()
    {
        var b = new EnbMaterialDescription();
        var source = new EnbVertexMaterialClass { Name = "Hull", Flags = 5, Lighting = true, Reserved64 = 3, RefCount = 4 };
        source.SetDiffuseSource(1); source.SetAmbientSource(2); source.SetEmissiveSource(1); source.SetUVSource(1, 6);
        source.Material.Power = 7.5f; source.Material.Specular = new Vector4(0.1f, 0.2f, 0.3f, 0.4f);
        source.Dirty = false;
        b.VertexMaterials.Store(2, source);
        b.PolygonVertexMaterials[2] = [source];
        var alt = Alt(b, new EnbMaterialDescription());
        var copy = alt.VertexMaterials[2]!;
        Assert.NotSame(source, copy);
        Assert.True(alt.PolygonVertexMaterials[2].IsNull);
        Assert.Equal(1, copy.RefCount);
        Assert.True(copy.Dirty);
        Assert.Equal(("Hull", 5u, true, 3u), (copy.Name, copy.Flags, copy.Lighting, copy.Reserved64));
        Assert.Equal((1, 2, 1), (copy.DiffuseSource, copy.AmbientSource, copy.EmissiveSource));
        Assert.Equal(source.UVSources, copy.UVSources);
        Assert.False(source.UVSources.Overlaps(copy.UVSources));
        Assert.Equal(source.Material, copy.Material);
        Assert.Equal(source.ComputeChecksum(), copy.ComputeChecksum());

        // 0092E9B0 clones each mapper through vt+0x0C: a new object of the same class and stage, reference 1.
        var mapper = new EnbClassicEnvironmentMapperClass(1);
        source.Mappers[0] = mapper;
        var cloned = Alt(b, new EnbMaterialDescription()).VertexMaterials[2]!.Mappers[0];
        Assert.IsType<EnbClassicEnvironmentMapperClass>(cloned);
        Assert.NotSame(mapper, cloned);
        Assert.Equal((1u, 1), (cloned!.Stage, cloned.RefCount));
    }
}
