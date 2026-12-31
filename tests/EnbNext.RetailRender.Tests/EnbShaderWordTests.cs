namespace EnbNext.RetailRender.Tests;

public sealed class EnbShaderWordTests
{
    private static uint Convert(int index, byte value, uint word = 0)
    {
        var raw = new byte[16];
        raw[index] = value;
        return EnbW3DUtil.ConvertShader(raw, word);
    }

    [Fact]
    public void AZeroRawSetsOnlyTheColourWriteBit() => Assert.Equal(0x10u, EnbW3DUtil.ConvertShader(new byte[16], 0));

    [Fact]
    public void EachFieldLandsAtItsBits()
    {
        Assert.Equal(0x13u, Convert(0, 3));
        Assert.Equal(0x10u | (0x07u << 5), Convert(3, 0x1F));
        Assert.Equal(0x10u | 0x8000u, Convert(7, 2));
        Assert.Equal(0x10u | 0x40000u, Convert(12, 1));
        Assert.Equal(0x10u | 0x7000000u, Convert(10, 7));
        Assert.Equal(0x10u | 0x400u, Convert(5, 1));
        Assert.Equal(0x10u | 0x300000u, Convert(9, 3));
        Assert.Equal(0x10u, Convert(2, 0xFF));
    }

    [Fact]
    public void BitsOutsideTheFieldsSurvive()
    {
        Assert.Equal(0x20010u, Convert(0, 0, 0x20000));
        Assert.Equal(0x10u | 0x80000u | 0x80000000u, Convert(0, 0, 0xFFFFFFFF & ~0x20000u & ~0x8000000u & ~0x70000000u));
    }

    [Theory]
    [InlineData(0u, 0)]
    [InlineData(0x40000u, 1)]
    [InlineData(0x40000u | 0x80A0u, 1)]
    [InlineData(0x4020u, 2)]
    [InlineData(0x4060u, 3)]
    [InlineData(0x20u, 4)]
    public void SortClasses(uint shader, int sortClass) => Assert.Equal(sortClass, EnbMeshModelClass.ShaderSortClass(shader));

    [Fact]
    public void PassShaderClassMaskWithAndWithoutPerPolygonShaders()
    {
        var model = new EnbMeshModelClass();
        model.CurrentMaterial.Shaders[0] = 0x4020;
        Assert.Equal(1 << 2, model.PassShaderClassMask(0));
        model.CurrentMaterial.PolygonShaders[0] = [0, 0x4060, 0];
        Assert.Equal((1 << 0) | (1 << 3), model.PassShaderClassMask(0));
        model.CurrentMaterial.PolygonShaders[0] = [];
        Assert.Equal(0, model.PassShaderClassMask(0));
    }

    [Fact]
    public void AddShaderAppendsInOrder()
    {
        var context = new EnbMeshLoadContext();
        context.AddShader(3);
        context.AddShader(1);
        Assert.Equal([3u, 1u], context.Shaders.Items());
    }
}
