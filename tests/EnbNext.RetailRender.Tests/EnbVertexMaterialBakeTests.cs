using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbVertexMaterialBakeTests
{
    private static EnbMaterialDescription Description(int passes = 1, int vertices = 2)
    {
        var d = new EnbMaterialDescription();
        d.Reset(1, vertices, passes);
        return d;
    }

    private static EnbVertexMaterialClass Material(Vector3 diffuse, Vector3 ambient, Vector3 emissive, float opacity = 1f)
    {
        var m = new EnbVertexMaterialClass();
        m.Material.Diffuse = new Vector4(diffuse, opacity);
        m.Material.Ambient = new Vector4(ambient, 0f);
        m.Material.Emissive = new Vector4(emissive, 0f);
        return m;
    }

    [Fact]
    public void APassWithNoMaterialGetsOneSetUp()
    {
        var d = Description();
        d.DiffuseColorSource[0] = 1;
        d.IlluminationColorSource[0] = 2;
        d.UVSetIndex[0] = -1;
        d.UVSetIndex[1] = 3;
        d.PostLoadProcess(true);
        var m = d.VertexMaterials[0]!;
        Assert.True(m.Lighting);
        Assert.True(m.Dirty);
        Assert.Equal(1, m.DiffuseSource);
        Assert.Equal(2, m.AmbientSource);
        Assert.Equal(0, m.UVSources[0]);
        Assert.Equal(3, m.UVSources[1]);
        Assert.Equal(2, d.IlluminationColorSource[0]);
    }

    [Fact]
    public void APerVertexArraySetsUpEachDistinctMaterial()
    {
        var d = Description(vertices: 3);
        EnbVertexMaterialClass first = new(), second = new();
        d.PolygonVertexMaterials[0] = [first, first, second];
        d.DiffuseColorSource[0] = 2;
        d.PostLoadProcess(false);
        Assert.Null(d.VertexMaterials[0]);
        Assert.Equal((2, false), (first.DiffuseSource, first.Lighting));
        Assert.Equal((2, false), (second.DiffuseSource, second.Lighting));
    }

    [Fact]
    public void DcgTimesDigChops()
    {
        var d = Description();
        d.DiffuseColors = [0xFFC0C0C0, 0xFFC0C0C0];
        d.SpecularColors = [0xFFC0C0C0, 0xFFC0C0C0];
        d.DiffuseColorSource[0] = 1;
        d.IlluminationColorSource[0] = 1;
        d.VertexMaterials.Store(0, Material(Vector3.Zero, Vector3.Zero, Vector3.Zero));
        d.PostLoadProcess(true);
        Assert.Equal([0xFF909090u, 0xFF909090u], d.DiffuseColors.ToArray());
        Assert.Equal(0, d.IlluminationColorSource[0]);
    }

    [Fact]
    public void AnEmissiveOnlyMaterialScalesByEmissiveAndLosesLighting()
    {
        var d = Description();
        var m = Material(Vector3.Zero, Vector3.Zero, new Vector3(1f, 0.5f, 0f));
        d.VertexMaterials.Store(0, m);
        d.DiffuseColors = [0xFF8080FF, 0xFF8080FF];
        d.DiffuseColorSource[0] = 1;
        d.PostLoadProcess(true);
        Assert.Equal([0xFF804000u, 0xFF804000u], d.DiffuseColors.ToArray());
        Assert.Equal((0, 1, 0), (m.EmissiveSource, m.DiffuseSource, m.AmbientSource));
        Assert.False(m.Lighting);
        Assert.True(m.Dirty);
    }

    [Fact]
    public void TheDefaultMaterialKeepsTheColourAndHalvesAlphaByOpacity()
    {
        var d = Description();
        var m = new EnbVertexMaterialClass();
        m.Material.Diffuse.W = 0.5f;
        d.VertexMaterials.Store(0, m);
        d.DiffuseColors = [0xFFC08040, 0xFF102030];
        d.DiffuseColorSource[0] = 1;
        d.PostLoadProcess(true);
        Assert.Equal([0x7FC08040u, 0x7F102030u], d.DiffuseColors.ToArray());
        Assert.Equal((1, 1, 0), (m.EmissiveSource, m.DiffuseSource, m.AmbientSource));
        Assert.True(m.Lighting);
    }

    [Fact]
    public void ABlackMaterialLeavesColoursAndSourcesAlone()
    {
        var d = Description();
        var m = Material(Vector3.Zero, Vector3.Zero, Vector3.Zero);
        d.VertexMaterials.Store(0, m);
        d.DiffuseColors = [0xFF8080FF, 0x12345678];
        d.DiffuseColorSource[0] = 1;
        d.PostLoadProcess(true);
        Assert.Equal([0xFF8080FFu, 0x12345678u], d.DiffuseColors.ToArray());
        Assert.Equal((0, 1, 0), (m.EmissiveSource, m.DiffuseSource, m.AmbientSource));
    }

    [Fact]
    public void NoColourArraysLeaveTheIlluminationSource()
    {
        var d = Description();
        d.IlluminationColorSource[0] = 1;
        d.PostLoadProcess(true);
        Assert.Equal(1, d.IlluminationColorSource[0]);
    }

    [Fact]
    public void TwoPassesWithDiffuseAndAmbientSkipTheTail()
    {
        var d = Description(passes: 2);
        var emissiveOnly = Material(Vector3.Zero, Vector3.Zero, new Vector3(1f, 1f, 1f));
        d.VertexMaterials.Store(0, emissiveOnly);
        d.VertexMaterials.Store(1, new EnbVertexMaterialClass());
        d.DiffuseColors = [0xFF000000, 0xFF000000];
        d.DiffuseColorSource[0] = 1;
        d.DiffuseColorSource[1] = 1;
        d.PostLoadProcess(true);
        Assert.True(emissiveOnly.Lighting);
    }

    [Fact]
    public void ANullPerVertexEntryFaults()
    {
        var d = Description();
        d.PolygonVertexMaterials[0] = [new EnbVertexMaterialClass(), null];
        d.DiffuseColors = [0, 0];
        Assert.ThrowsAny<Exception>(() => d.PostLoadProcess(true)); // 009475E0 reads the null entry blind
    }
}
