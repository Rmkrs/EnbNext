using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>The 008F1E74-family codecs 008F5164 makes beyond L8 / A8R8G8B8 / R8G8B8 / R5G6B5 and the packed box fast
/// paths of 008EB0B4. The writers use the plain dither table 00BB8308 (all 0.5).</summary>
public sealed unsafe class EnbRetailFaithfulD3DXCodecTests
{
    private static EnbD3DXPixelBlock Block(uint format, int bytesPerPixel, int width = 4, int height = 1, byte[]? palette = null) => new()
    {
        Bits = new byte[bytesPerPixel * width * height], Format = format, Pitch = bytesPerPixel * width,
        SlicePitch = bytesPerPixel * width * height, Left = 0, Top = 0, Right = width, Bottom = height, Front = 0, Back = 1,
        Palette = palette,
    };

    [Theory]
    [InlineData(0x16u, typeof(EnbD3DXX8R8G8B8Codec), 4u, 1)]
    [InlineData(0x18u, typeof(EnbD3DXX1R5G5B5Codec), 2u, 1)]
    [InlineData(0x19u, typeof(EnbD3DXA1R5G5B5Codec), 2u, 1)]
    [InlineData(0x1Au, typeof(EnbD3DXA4R4G4B4Codec), 2u, 1)]
    [InlineData(0x1Bu, typeof(EnbD3DXR3G3B2Codec), 1u, 1)]
    [InlineData(0x1Cu, typeof(EnbD3DXA8Codec), 1u, 1)]
    [InlineData(0x1Du, typeof(EnbD3DXA8R3G3B2Codec), 2u, 1)]
    [InlineData(0x1Eu, typeof(EnbD3DXX4R4G4B4Codec), 2u, 1)]
    [InlineData(0x28u, typeof(EnbD3DXA8P8Codec), 2u, 1)]
    [InlineData(0x29u, typeof(EnbD3DXP8Codec), 1u, 1)]
    [InlineData(0x33u, typeof(EnbD3DXA8L8Codec), 2u, 1)]
    [InlineData(0x34u, typeof(EnbD3DXA4L4Codec), 1u, 1)]
    [InlineData(0x3Cu, typeof(EnbD3DXV8U8Codec), 2u, 3)]
    [InlineData(0x3Du, typeof(EnbD3DXL6V5U5Codec), 2u, 3)]
    [InlineData(0x3Eu, typeof(EnbD3DXX8L8V8U8Codec), 4u, 3)]
    [InlineData(0x3Fu, typeof(EnbD3DXQ8W8V8U8Codec), 4u, 3)]
    [InlineData(0x40u, typeof(EnbD3DXV16U16Codec), 4u, 3)]
    [InlineData(0x41u, typeof(EnbD3DXW11V11U10Codec), 4u, 3)]
    public void FactoryMakesTheFormatsCodec(uint format, Type type, uint bytes, int kind)
    {
        var c = TestCodec.Make(Block(format, (int)bytes))!;
        Assert.True(c.Is(type));
        Assert.Equal(bytes, c.BytesPerPixel);
        Assert.Equal(kind, c.Kind);
        Assert.Equal(format is 0x28 or 0x29 ? 1u : 0u, c.HasPalette);
    }

    private static float[] Pixel(float r, float g, float b, float a) => new[] { r, g, b, a };

    [Fact]
    public void X1R5G5B5WritesAndReads()
    {
        var block = Block(0x18, 2, 1);
        var c = TestCodec.Make(block)!;
        c.WriteRow(0, 0, Pixel(1f, 0f, 1f, 0f), 0);
        Assert.Equal(0x7C1F, BinaryPrimitives.ReadUInt16LittleEndian(block.Bits.Span));
        var back = new float[4];
        c.ReadRow(0, 0, back, 0);
        Assert.Equal(31f * BitConverter.Int32BitsToSingle(0x3D042108), back[0]);
        Assert.Equal(0f, back[1]);
        Assert.Equal(1f, back[3]);
    }

    [Fact]
    public void A1R5G5B5AlphaIsNotScaled()
    {
        var block = Block(0x19, 2, 1);
        var c = TestCodec.Make(block)!;
        c.WriteRow(0, 0, Pixel(0f, 0f, 0f, 1f), 0);
        // a = fistp(0.5 + 1) = 1 at bit 15.
        Assert.Equal(0x8000, BinaryPrimitives.ReadUInt16LittleEndian(block.Bits.Span));
        var back = new float[4];
        c.ReadRow(0, 0, back, 0);
        Assert.Equal(1f, back[3]);
    }

    [Fact]
    public void A8L8WritesLuminanceAndAlpha()
    {
        var block = Block(0x33, 2, 1);
        var c = TestCodec.Make(block)!;
        c.WriteRow(0, 0, Pixel(1f, 1f, 1f, 1f), 0);
        Assert.Equal(0xFF, block.Bits.Span[1]);
        Assert.Equal(0xFF, block.Bits.Span[0]);
    }

    [Fact]
    public void W11V11U10SignExtendsEachField()
    {
        var block = Block(0x41, 4, 1);
        // u = 0x3FF (-1), v = 0x7FF (-1), w = 0x400 (-1024).
        BinaryPrimitives.WriteUInt32LittleEndian(block.Bits.Span, 0x3FFu | 0x7FFu << 10 | 0x400u << 21);
        var c = TestCodec.Make(block)!;
        var back = new float[4];
        c.ReadRow(0, 0, back, 0);
        Assert.Equal(-1f / 512f, back[0]);
        Assert.Equal(-1f / 1024f, back[1]);
        Assert.Equal(-1f, back[2]);
        Assert.Equal(1f, back[3]);
    }

    [Fact]
    public void L6V5U5SignExtendsUAndV()
    {
        var block = Block(0x3D, 2, 1);
        BinaryPrimitives.WriteUInt16LittleEndian(block.Bits.Span, (ushort)(0x10 | 0x0F << 5 | 63 << 10));
        var c = TestCodec.Make(block)!;
        var back = new float[4];
        c.ReadRow(0, 0, back, 0);
        Assert.Equal(-16f * 0.0625f, back[0]);
        Assert.Equal(15f * 0.0625f, back[1]);
        Assert.Equal(63f * BitConverter.Int32BitsToSingle(0x3C820821), back[3]);
    }

    private static byte[] Palette()
    {
        var p = new byte[0x400];
        for (int i = 0; i < 0x100; i++)
        {
            p[i * 4] = (byte)i;
            p[i * 4 + 1] = (byte)i;
            p[i * 4 + 2] = (byte)i;
            p[i * 4 + 3] = 0xFF;
        }
        return p;
    }

    [Fact]
    public void P8WriterTakesTheNearestEntry()
    {
        var block = Block(0x29, 1, 2, 1, Palette());
        var c = TestCodec.Make(block)!;
        float v = 10f / 255f;
        c.WriteRow(0, 0, new[] { v, v, v, 1f, 0f, 0f, 0f, 1f }, 0);
        Assert.Equal(10, block.Bits.Span[0]);
        Assert.Equal(0, block.Bits.Span[1]);
        var back = new float[8];
        c.ReadRow(0, 0, back, 0);
        Assert.Equal(10f * BitConverter.Int32BitsToSingle(0x3B808081), back[0]);
    }

    [Fact]
    public void A8P8WriterKeepsTheLastEntryBelowFloatMax()
    {
        // 008F2A37 compares against FLT_MAX and never advances the source pixel: every finite pixel is entry 255.
        var block = Block(0x28, 2, 2, 1, Palette());
        var c = TestCodec.Make(block)!;
        c.WriteRow(0, 0, new[] { 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f }, 0);
        Assert.Equal(0xFFFF, BinaryPrimitives.ReadUInt16LittleEndian(block.Bits.Span));
        Assert.Equal(0x00FF, BinaryPrimitives.ReadUInt16LittleEndian(block.Bits.Span[2..]));
    }

    [Fact]
    public void BoxPixelAveragesR5G6B5()
    {
        // four white pixels stay white; 008E9F9F merges the 0xF81F and 0x07E0 sums.
        Assert.Equal(0xFFFFu, EnbD3DXBlit.BoxPixel(0x17, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF));
        Assert.Equal(0u, EnbD3DXBlit.BoxPixel(0x17, 0, 0, 0, 0));
        Assert.Equal(0x00FF00FFu & 0x00FF00FF, EnbD3DXBlit.BoxPixel(0x16, 0x00FF00FF, 0x00FF00FF, 0x00FF00FF, 0x00FF00FF));
        Assert.Equal(0x10u, EnbD3DXBlit.BoxPixel(0x1B, 0x10, 0x10, 0x10, 0x10));
    }
}
