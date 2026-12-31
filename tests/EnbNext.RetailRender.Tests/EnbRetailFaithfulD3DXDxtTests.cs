using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>The DXT1..DXT5 codecs 008F5164 makes through 008F4300, the block row cache 008F4744 and the block
/// decoders 008FB80F / 008FC156 / 008FC1A4 (008FC06D, 008FB8CC).</summary>
public sealed unsafe class EnbRetailFaithfulD3DXDxtTests
{
    private static readonly float Inv255 = BitConverter.Int32BitsToSingle(0x3B808081);

    private static EnbD3DXPixelBlock Block(uint format, byte[] bits, int width = 4, int height = 4, int left = 0)
    {
        int blockBytes = format == 0x31545844 ? 8 : 16;
        return new()
        {
            Bits = bits, Format = format, Pitch = blockBytes * ((width + 3) / 4), SlicePitch = bits.Length,
            SurfaceLeft = 0, SurfaceTop = 0, SurfaceRight = width, SurfaceBottom = height, SurfaceFront = 0, SurfaceBack = 1,
            Left = left, Top = 0, Right = width, Bottom = height, Front = 0, Back = 1,
        };
    }

    private static float B(int v) => (float)v * Inv255;

    [Theory]
    [InlineData(0x31545844u)]
    [InlineData(0x32545844u)]
    [InlineData(0x33545844u)]
    [InlineData(0x34545844u)]
    [InlineData(0x35545844u)]
    public void FactoryMakesTheDxtCodec(uint format)
    {
        var c = TestCodec.Make(Block(format, new byte[16], 6, 4, 1))!;
        Assert.True(c.Is(typeof(EnbD3DXDxtCodec)));
        Assert.Equal(1, c.Kind);
        Assert.Equal(0u, c.HasBits);
        Assert.Equal(0u, c.BytesPerPixel);
        Assert.Equal(5u, c.Width);
        Assert.Equal(0u, c.CacheLeft);
        Assert.Equal(8u, c.CacheRight);
        Assert.Equal(8u, c.CacheWidth);
        Assert.Equal(1u, c.Allocated);
        Assert.Equal(32, c.Row(3).Length);
        Assert.Equal(0u, c.SmallSurface);
        Assert.Equal(3u, c.LastColumn);
        Assert.Equal(3u, c.LastRow);
    }

    [Theory]
    [InlineData(1, 1, 0u, 0u, 1u)]
    [InlineData(2, 4, 1u, 3u, 1u)]
    [InlineData(4, 2, 3u, 1u, 1u)]
    [InlineData(0, 0, 3u, 3u, 0u)]
    public void SurfaceSizeSetsTheLastColumnAndRow(int width, int height, uint column, uint row, uint small)
    {
        var block = Block(0x31545844, new byte[8]);
        block.SurfaceRight = width;
        block.SurfaceBottom = height;
        var c = TestCodec.Make(block)!;
        Assert.Equal(column, c.LastColumn);
        Assert.Equal(row, c.LastRow);
        Assert.Equal(small, c.SmallSurface);
    }

    private static byte[] Dxt1(ushort c0, ushort c1, uint indices)
    {
        var b = new byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(b, c0);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(2), c1);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), indices);
        return b;
    }

    [Fact]
    public void Dxt1FourColourBlockDecodes()
    {
        // Red 0xF800 above blue 0x001F: pixels 0..3 take indices 0, 1, 2, 3.
        var c = TestCodec.Make(Block(0x31545844, Dxt1(0xF800, 0x001F, 0b11_10_01_00)))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(new[] { B(255), 0f, 0f, B(255) }, row[0..4]);
        Assert.Equal(new[] { 0f, 0f, B(255), B(255) }, row[4..8]);
        // colour 2 = (c1 + 2 c0 + 1) / 3, colour 3 = (c0 + 2 c1 + 1) / 3.
        Assert.Equal(new[] { B(170), 0f, B(85), B(255) }, row[8..12]);
        Assert.Equal(new[] { B(85), 0f, B(170), B(255) }, row[12..16]);
    }

    [Fact]
    public void Dxt1ThreeColourBlockHasATransparentBlack()
    {
        var c = TestCodec.Make(Block(0x31545844, Dxt1(0x001F, 0xF800, 0b11_10_01_00)))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        // colour 2 = (c0 + c1) / 2 = 127 in r and b; colour 3 (alpha 0) becomes 0.
        Assert.Equal(new[] { B(127), 0f, B(127), B(255) }, row[8..12]);
        Assert.Equal(new[] { 0f, 0f, 0f, 0f }, row[12..16]);
        // 008FB8CC repeats the top bits: 0x8410 is r 0x84, g 0x82, b 0x84.
        var gray = TestCodec.Make(Block(0x31545844, Dxt1(0x8410, 0x8410, 0)))!;
        gray.ReadRow(1, 0, row, 0);
        Assert.Equal(new[] { B(0x84), B(0x82), B(0x84), B(255) }, row[0..4]);
    }

    [Fact]
    public void Dxt3AlphaIsTheNibbleRepeated()
    {
        var bits = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(bits, 0x00F5);
        Dxt1(0xFFFF, 0xFFFF, 0).CopyTo(bits, 8);
        var c = TestCodec.Make(Block(0x33545844, bits))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(B(0x55), row[3]);
        Assert.Equal(B(0xFF), row[7]);
        Assert.Equal(0f, row[11]);
        Assert.Equal(B(255), row[0]);
    }

    [Fact]
    public void Dxt5InterpolatesEightOrSixAlphas()
    {
        var bits = new byte[16];
        bits[0] = 255;
        bits[1] = 0;
        bits[2] = 0b00_001_010; // pixel 0 index 2, pixel 1 index 1
        Dxt1(0xFFFF, 0xFFFF, 0).CopyTo(bits, 8);
        var c = TestCodec.Make(Block(0x35545844, bits))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(B(218), row[3]);
        Assert.Equal(0f, row[7]);
        Assert.Equal(B(255), row[11]);

        bits[0] = 0;
        bits[1] = 255;
        bits[2] = 0b00_111_110; // pixel 0 index 6 (0), pixel 1 index 7 (255)
        bits[3] = 0;
        c = TestCodec.Make(Block(0x35545844, bits))!;
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(0f, row[3]);
        Assert.Equal(B(255), row[7]);
        Assert.Equal(0f, row[11]);
    }

    [Fact]
    public void Dxt2IsUnpremultiplied()
    {
        var bits = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(bits, 0x0F08); // pixel 0 alpha 0x88, 1 alpha 0, 2 alpha 0xFF, 3 alpha 0
        Dxt1(0x4000, 0x4000, 0).CopyTo(bits, 8);                // r = 0x42
        var c = TestCodec.Make(Block(0x32545844, bits))!;
        var row = new float[16];
        c.ReadRow(0, 0, row, 0);
        float a = B(0x88);
        Assert.Equal(B(0x42) / a, row[0]);
        Assert.Equal(0f, row[1]);
        Assert.Equal(a, row[3]);
        Assert.Equal(new[] { 0f, 0f, 0f, 0f }, row[4..8]);
        Assert.Equal(new[] { B(0x42), 0f, 0f, B(255) }, row[8..12]);

        // An r at or above a gives 1.
        Dxt1(0xF800, 0xF800, 0).CopyTo(bits, 8);
        c = TestCodec.Make(Block(0x32545844, bits))!;
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(1f, row[0]);
    }

    [Fact]
    public void ReadStartsAtTheBoxLeftInTheBlock()
    {
        var c = TestCodec.Make(Block(0x31545844, Dxt1(0xF800, 0x001F, 0b11_10_01_00), 4, 4, 2))!;
        var row = new float[8];
        c.ReadRow(0, 0, row, 0);
        Assert.Equal(new[] { B(170), 0f, B(85), B(255), B(85), 0f, B(170), B(255) }, row);
    }

    [Fact]
    public void AWholeRowWriteSkipsTheDecodeAndMarksTheCacheDirty()
    {
        var c = TestCodec.Make(Block(0x31545844, Dxt1(0xF800, 0xF800, 0)))!;
        var row = new float[16];
        for (int i = 0; i < 16; i++) row[i] = 0.25f;
        // All four: the flush encodes the whole block, and a row nobody wrote holds what the memory held, as in retail.
        for (uint y = 0; y < 4; y++) c.WriteRow(y, 0, row, 0);
        Assert.Equal(1u, c.Dirty);
        for (uint y = 0; y < 4; y++) Assert.Equal(row, c.Row(y));
        Assert.Equal(0u, c.CacheTop);
        Assert.Equal(4u, c.CacheBottom);
        // The flush (008F4417): alpha 64 is below 0x80, so every pixel is keyed out.
        Assert.Equal(0, c.Flush());
        Assert.Equal(0u, c.Dirty);
        Assert.Equal(new byte[] { 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }, c.Bits.ToArray());
    }

    [Fact]
    public void APartialRowWriteDecodesTheBlockRowFirst()
    {
        var c = TestCodec.Make(Block(0x31545844, Dxt1(0xF800, 0xF800, 0), 4, 4, 1))!;
        var row = new float[12];
        c.WriteRow(1, 0, row, 0);
        Assert.Equal(new[] { B(255), 0f, 0f, B(255) }, c.Row(1)[0..4]);
        Assert.All(c.Row(1)[4..16], v => Assert.Equal(0f, v));
        Assert.Equal(new[] { B(255), 0f, 0f, B(255) }, c.Row(0)[0..4]);
    }
}
