namespace EnbNext.RetailRender.Tests;

/// <summary>00948620, the mappers' normal decision of 00959940.</summary>
public sealed class EnbMapperNormalsTests
{
    private sealed class CountingMapper(bool needs) : EnbTextureMapperClass(0)
    {
        public int Asked;
        public override bool NeedsNormals() { Asked++; return needs; }
        public override System.Numerics.Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => default;
        public override EnbTextureMapperClass Clone() => new CountingMapper(needs);
    }

    private static EnbVertexMaterialClass Material(params EnbTextureMapperClass?[] mappers)
    {
        var m = new EnbVertexMaterialClass();
        for (int i = 0; i < mappers.Length; i++) m.Mappers[i] = mappers[i];
        return m;
    }

    [Fact]
    public void TheDeviceCapsAndSegmentsDecideFirst()
    {
        var d = new EnbMaterialDescription();
        Assert.True(d.MappersNeedNormals(true, true, 2));
        Assert.True(d.MappersNeedNormals(true, true, 0x3F800000)); // unsigned compare of the dword
        Assert.False(d.MappersNeedNormals(true, true, 1));
        Assert.False(d.MappersNeedNormals(false, true, 2));
        Assert.False(d.MappersNeedNormals(true, false, 2));
    }

    [Fact]
    public void TheWholePassMaterialAsksEachNonNullMapperUntilTrue()
    {
        var no = new CountingMapper(false);
        var yes = new CountingMapper(true);
        var after = new CountingMapper(true);
        var d = new EnbMaterialDescription { PassCount = 1 };
        d.VertexMaterials.Store(0, Material(no, null, yes, after));
        Assert.True(d.MappersNeedNormals(false, false, 0));
        Assert.Equal((1, 1, 0), (no.Asked, yes.Asked, after.Asked));
    }

    [Fact]
    public void PerVertexMaterialsSkipTheOneCheckedLast()
    {
        var no = new CountingMapper(false);
        var a = Material(no);
        var b = Material(no);
        var d = new EnbMaterialDescription { PassCount = 1, VertexCount = 4 };
        d.PolygonVertexMaterials[0] = [a, a, null, b];
        Assert.False(d.MappersNeedNormals(false, false, 0));
        Assert.Equal(2, no.Asked); // a once (its repeat skipped), the null skipped, b once
        d.PolygonVertexMaterials[0] = default;
        Assert.False(d.MappersNeedNormals(false, false, 0)); // no whole-pass and no per-vertex material: nothing asked
        Assert.Equal(2, no.Asked);
    }
}
