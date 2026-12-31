using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbVertexMaterialTests
{
    [Fact]
    public void TheConstructorSetsRetailsDefaults()
    {
        var m = new EnbVertexMaterialClass();
        Assert.Equal(1, m.RefCount);
        Assert.True(m.Dirty);
        Assert.False(m.Lighting);
        Assert.Equal(0u, m.Flags);
        Assert.Equal(0u, m.Reserved64);
        Assert.Equal(0, m.EmissiveSource);
        Assert.Equal(0, m.AmbientSource);
        Assert.Equal(0, m.DiffuseSource);
        Assert.Equal("", m.Name);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], m.UVSources);
        for (int i = 0; i < 8; i++) Assert.Null(m.Mappers[i]);
        Assert.Equal(new Vector3(1, 1, 1), m.GetDiffuse());
        Assert.Equal(new Vector3(1, 1, 1), m.GetAmbient());
        Assert.Equal(1f, m.GetOpacity());
        Assert.Equal(0f, m.Material.Ambient.W);
        Assert.Equal(Vector4.Zero, m.Material.Specular);
        Assert.Equal(Vector4.Zero, m.Material.Emissive);
        Assert.Equal(Vector3.Zero, m.GetEmissive());
        Assert.Equal(0f, m.Material.Power);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(-1, 0)]
    public void TheSourceSettersMapOneAndTwoAndSetDirty(int source, int expected)
    {
        var m = new EnbVertexMaterialClass();
        m.Dirty = false;
        m.SetEmissiveSource(source);
        Assert.True(m.Dirty);
        Assert.Equal(expected, m.EmissiveSource);
        m.Dirty = false;
        m.SetAmbientSource(source);
        Assert.True(m.Dirty);
        Assert.Equal(expected, m.AmbientSource);
        m.Dirty = false;
        m.SetDiffuseSource(source);
        Assert.True(m.Dirty);
        Assert.Equal(expected, m.DiffuseSource);
    }

    [Fact]
    public void SetUVSourceWritesOneStageAndSetsDirty()
    {
        var m = new EnbVertexMaterialClass();
        m.Dirty = false;
        m.SetUVSource(1, 5);
        Assert.True(m.Dirty);
        Assert.Equal([0, 5, 2, 3, 4, 5, 6, 7], m.UVSources);
    }

    [Fact]
    public void TheGettersReadTheBlockAndLeaveDirtyAlone()
    {
        var m = new EnbVertexMaterialClass();
        m.Material.Diffuse = new Vector4(0.1f, 0.2f, 0.3f, 0.4f);
        m.Material.Ambient = new Vector4(0.5f, 0.6f, 0.7f, 0.8f);
        m.Material.Emissive = new Vector4(0.9f, 0.25f, 0.75f, 0f);
        m.Dirty = false;
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), m.GetDiffuse());
        Assert.Equal(0.4f, m.GetOpacity());
        Assert.Equal(new Vector3(0.5f, 0.6f, 0.7f), m.GetAmbient());
        Assert.Equal(new Vector3(0.9f, 0.25f, 0.75f), m.GetEmissive());
        Assert.False(m.Dirty);
    }
}
