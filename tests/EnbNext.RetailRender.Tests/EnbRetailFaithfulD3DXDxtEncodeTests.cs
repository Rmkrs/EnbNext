namespace EnbNext.RetailRender.Tests;

/// <summary>The DXTn flush 008F4417 and the block encoders 008FB7A6 / 008FC2D6 / 008FC32F with the colour compressor
/// 008FBBD6 (008FC2A4, 008FBB75, 008FB9B8, 008FBA43, 008FB919, 008FB835, 008FB867, 008FB89C). The expected blocks follow
/// the asm by hand: single colour, keyed and transparent blocks, the alpha blocks (integer only) and a two-colour block
/// whose end points do not depend on float rounding.</summary>
public sealed unsafe class EnbRetailFaithfulD3DXDxtEncodeTests
{
    private static readonly float Inv255 = BitConverter.Int32BitsToSingle(0x3B808081);

    private static float B(int v) => (float)v * Inv255;

    private static TestCodec Codec(uint format, int width = 4, int height = 4)
    {
        int blockBytes = format == 0x31545844 ? 8 : 16;
        var block = new EnbD3DXPixelBlock
        {
            Bits = new byte[blockBytes], Format = format, Pitch = blockBytes, SlicePitch = blockBytes,
            SurfaceRight = width, SurfaceBottom = height, SurfaceBack = 1,
            Left = 0, Top = 0, Right = width, Bottom = height, Front = 0, Back = 1,
        };
        return TestCodec.Make(block)!;
    }

    private static byte[] Encode(TestCodec c, Func<int, float[]> pixel)
    {
        var row = new float[c.Width * 4];
        for (uint y = 0; y < c.Height; y++)
        {
            for (int x = 0; x < c.Width; x++) pixel((int)y * 4 + x).CopyTo(row, x * 4);
            c.WriteRow(y, 0, row, 0);
        }
        Assert.Equal(1u, c.Dirty);
        Assert.Equal(0, c.Flush());
        Assert.Equal(0u, c.Dirty);
        return c.Bits.ToArray();
    }

    private static float[] Px(float r, float g, float b, float a) => new[] { r, g, b, a };

    [Fact]
    public void Dxt1SingleColourIsBothWordsAndIndexZero()
        => Assert.Equal(new byte[] { 0x00, 0xF8, 0x00, 0xF8, 0, 0, 0, 0 }, Encode(Codec(0x31545844), _ => Px(1f, 0f, 0f, 1f)));

    [Fact]
    public void Dxt1AllTransparentHasNoKeptPixel()
        => Assert.Equal(new byte[] { 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }, Encode(Codec(0x31545844), _ => Px(1f, 1f, 1f, 0f)));

    [Fact]
    public void Dxt1KeyedPixelTakesIndexThree()
        => Assert.Equal(new byte[] { 0x00, 0xF8, 0x00, 0xF8, 0x03, 0, 0, 0 },
            Encode(Codec(0x31545844), i => i == 0 ? Px(0f, 0f, 1f, 0f) : Px(1f, 0f, 0f, 1f)));

    [Fact]
    public void Dxt1TwoColoursAreFourColourEnds()
    {
        // Pixels 0..7 white, 8..15 black: word 0 (white) above word 1 (black); white index 0, black index 1.
        var bits = Encode(Codec(0x31545844), i => i < 8 ? Px(1f, 1f, 1f, 1f) : Px(0f, 0f, 0f, 1f));
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0x00, 0x00, 0x00, 0x00, 0x55, 0x55 }, bits);
    }

    [Fact]
    public void SmallSurfaceRepeatsTheUsedPixels()
    {
        var c = Codec(0x31545844, 1, 1);
        Assert.Equal(1u, c.SmallSurface);
        Assert.Equal(new byte[] { 0x00, 0xF8, 0x00, 0xF8, 0, 0, 0, 0 }, Encode(c, _ => Px(1f, 0f, 0f, 1f)));
    }

    [Fact]
    public void Dxt3AlphaIsTheTopNibble()
    {
        var bits = Encode(Codec(0x33545844), i => Px(1f, 0f, 0f, B(i * 16 + 3)));
        Assert.Equal(new byte[] { 0x10, 0x32, 0x54, 0x76, 0x98, 0xBA, 0xDC, 0xFE, 0x00, 0xF8, 0x00, 0xF8, 0, 0, 0, 0 }, bits);
    }

    [Fact]
    public void Dxt2PremultipliesBeforeEncoding()
    {
        // r * a * 255 + 0.5 = 128.5 -> 128 -> word 0x8000; alpha 0x80 -> nibble 8.
        var bits = Encode(Codec(0x32545844), _ => Px(1f, 0f, 0f, B(0x80)));
        Assert.Equal(new byte[] { 0x88, 0x88, 0x88, 0x88, 0x88, 0x88, 0x88, 0x88, 0x00, 0x80, 0x00, 0x80, 0, 0, 0, 0 }, bits);
    }

    [Fact]
    public void Dxt5EightStepAlpha()
    {
        var bits = Encode(Codec(0x35545844), i => Px(1f, 0f, 0f, B(i == 0 ? 255 : i == 1 ? 0 : 128)));
        Assert.Equal(new byte[] { 0xFF, 0x00, 0x08, 0x49, 0x92, 0x24, 0x49, 0x92 }, bits[0..8]);
    }

    [Fact]
    public void Dxt5SixStepAlphaKeepsZeroAndFull()
    {
        int[] alpha = { 0, 255, 100, 200 };
        var bits = Encode(Codec(0x35545844), i => Px(1f, 0f, 0f, B(i < 4 ? alpha[i] : 150)));
        Assert.Equal(new byte[] { 100, 200, 0x3E, 0x42, 0x92, 0x24, 0x49, 0x92 }, bits[0..8]);
    }

    [Fact]
    public void Dxt5EqualAlphasGiveZeroIndices()
    {
        var bits = Encode(Codec(0x35545844), _ => Px(1f, 0f, 0f, B(77)));
        Assert.Equal(new byte[] { 77, 77, 0, 0, 0, 0, 0, 0 }, bits[0..8]);
    }

    [Fact]
    public void ACleanCacheDoesNotFlush()
    {
        var c = Codec(0x31545844);
        c.Bits.AsSpan().Fill(0xAB);
        Assert.Equal(0, c.Flush());
        Assert.All(c.Bits.ToArray(), v => Assert.Equal(0xAB, v));
    }
}
