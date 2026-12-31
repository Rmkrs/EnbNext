namespace EnbNext.RetailRender.Tests;

/// <summary>The UYVY / YUY2 codecs 008F5164 makes through 008F3C84 (vtables 00B0D454 / 00B0D460): the row cache
/// 008F3F48, the read / write slots 008F4291 / 008F4219, the flush 008F3D55 and the destructors 008F57AC / 008F57CD
/// (008F5023).</summary>
public sealed unsafe class EnbRetailFaithfulD3DXYuvTests
{
    private const uint Uyvy = 0x59565955, Yuy2 = 0x32595559;
    private static readonly float YScale = BitConverter.Int32BitsToSingle(0x3B95A025);
    private static readonly float VToR = BitConverter.Int32BitsToSingle(0x3BCD17B6);
    private static readonly float UToG = BitConverter.Int32BitsToSingle(0x3AC95E58);
    private static readonly float VToG = BitConverter.Int32BitsToSingle(0x3B50EF9C);
    private static readonly float UToB = BitConverter.Int32BitsToSingle(0x3C019BEC);

    private static EnbD3DXPixelBlock Block(uint format, byte[] bits, int left, int right, int rows = 1) => new()
    {
        Bits = bits, Format = format, Pitch = 8, SlicePitch = 8 * rows,
        SurfaceLeft = 0, SurfaceTop = 0, SurfaceRight = 4, SurfaceBottom = rows, SurfaceFront = 0, SurfaceBack = 1,
        Left = left, Top = 0, Right = right, Bottom = rows, Front = 0, Back = 1,
    };

    [Theory]
    [InlineData(Uyvy, 8u, 0u)]
    [InlineData(Yuy2, 0u, 8u)]
    public void FactoryMakesTheYuvCodec(uint format, uint luma, uint chroma)
    {
        var c = TestCodec.Make(Block(format, new byte[8], 1, 4))!;
        Assert.True(c.Is(typeof(EnbD3DXYuvCodec)));
        Assert.Equal(1, c.Kind);
        Assert.Equal(0u, c.HasBits);
        Assert.Equal(3u, c.Width);
        Assert.Equal(0u, c.CacheLeft);
        Assert.Equal(4u, c.CacheRight);
        Assert.Equal(4u, c.CacheWidth);
        Assert.Equal(16, c.Cache.Length);
        Assert.Equal(1u, c.Allocated);
        Assert.Equal(luma, c.LumaShift);
        Assert.Equal(chroma, c.ChromaShift);
        Assert.Equal(0u, c.CacheBottom);
    }

    private static float Clamp(float c) => c < 0f ? 0f : c > 1f ? 1f : c;

    [Theory]
    [InlineData(Uyvy, new byte[] { 64, 128, 192, 16, 128, 235, 128, 16 })]
    [InlineData(Yuy2, new byte[] { 128, 64, 16, 192, 235, 128, 16, 128 })]
    public void ReadDecodesPairsInTheAsmOrder(uint format, byte[] bits)
    {
        // Pair 0: Y0 = 128, Y1 = 16, U = 64, V = 192; pair 1: Y0 = 235, Y1 = 16, U = V = 128.
        var c = TestCodec.Make(Block(format, bits, 0, 4))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        float u = 64f - 128f, v = 192f - 128f;
        float vr = v * VToR, ug = u * UToG, vg = v * VToG, ub = u * UToB;
        float ys = (128f - 16f) * YScale;
        Assert.Equal(new[] { Clamp(ys + vr), Clamp((ys - ug) - vg), Clamp(ub + ys), 1f }, row[0..4]);
        ys = 0f * YScale;
        Assert.Equal(new[] { Clamp(ys + vr), Clamp((ys - ug) - vg), Clamp(ys + ub), 1f }, row[4..8]);
        Assert.Equal(new[] { Clamp(219f * YScale), Clamp(219f * YScale), Clamp(219f * YScale), 1f }, row[8..12]);
        Assert.Equal(new[] { 0f, 0f, 0f, 1f }, row[12..16]);
        Assert.Equal(0u, c.CacheTop);
    }

    [Fact]
    public void ReadAtAnOddLeftStartsInsideThePair()
    {
        var bits = new byte[] { 128, 16, 128, 235, 0, 0, 0, 0 };
        var c = TestCodec.Make(Block(Uyvy, bits, 1, 2))!;
        var row = new float[4];
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(new[] { Clamp(219f * YScale), Clamp(219f * YScale), Clamp(219f * YScale), 1f }, row);
    }

    [Fact]
    public void WriteEncodesOnTheDestructorsFlushRoundingToNearestEven()
    {
        // r = 1, g = b = 0: Y = fistp(65.481 + 0.5) + 16 = 82 (chop would give 81), U = fistp(-37.797 + 0.5) + 128 = 91,
        // V = fistp(112 + 0.5) + 128 = 240 (the tie goes to even 112).
        var bits = new byte[8];
        var c = TestCodec.Make(Block(Uyvy, bits, 0, 2))!;
        c.WriteRow(0, 0, new float[] { 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f }, 0);
        Assert.Equal(1u, c.Dirty);
        Assert.Equal(new byte[8], bits);
        c.Destruct();
        Assert.Equal(new byte[] { 91, 82, 240, 82, 0, 0, 0, 0 }, bits);
        Assert.Equal(0u, c.Dirty);
    }

    [Fact]
    public void Yuy2WriteOfAnotherRowFlushesTheCachedOne()
    {
        var bits = new byte[16];
        var c = TestCodec.Make(Block(Yuy2, bits, 0, 2, 2))!;
        c.WriteRow(0, 0, new float[] { 0f, 0f, 0f, 1f, 1f, 0f, 0f, 1f }, 0);
        Assert.Equal(new byte[16], bits);
        // Black: Y = fistp(0.5) + 16 = 16, U = V = fistp(0.5) + 128 = 128; red as above.
        c.WriteRow(1, 0, new float[] { 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f }, 0);
        Assert.Equal(new byte[] { 16, 128, 82, 128, 0, 0, 0, 0 }, bits[0..8]);
        Assert.Equal(1u, c.CacheTop);
    }

    [Fact]
    public void PartialWriteDecodesTheRowFirst()
    {
        var bits = new byte[] { 128, 16, 128, 16, 0, 0, 0, 0 };
        var c = TestCodec.Make(Block(Uyvy, bits, 1, 2))!;
        c.WriteRow(0, 0, new float[] { 1f, 0f, 0f, 1f }, 0);
        Assert.Equal(new[] { 0f, 0f, 0f, 1f }, c.Cache[0..4]);
        Assert.Equal(new[] { 1f, 0f, 0f, 1f }, c.Cache[4..8]);
    }
}
