using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

// 0099C510's other-format pairs with the mip flag: unpack by the source format, pack by the destination format, and p0
// written back into the source at half size in the source format.
public sealed class EnbTextureConvertTests
{
    private static void Convert(byte[] dst, int w, int h, int dstPitch, int dstFormat, byte[] src, int srcPitch, int srcFormat,
        byte[]? palette = null, int paletteEntryBytes = 0)
        => EnbTextureLoadTask.ConvertSurfacePixels(dst, w, h, dstPitch, dstFormat, src, w, h, srcPitch, srcFormat, palette,
            paletteEntryBytes, true, new float[3]);

    [Fact]
    public void TwentyFourBitIntoA8R8G8B8CopiesEachPixelAndWritesBackTheTopLefts()
    {
        // 4x2 source, 3 bytes a pixel: pixel (x, y) = (B, G, R) = (x, y, 0x80 + x).
        var src = new byte[4 * 2 * 3];
        for (int y = 0; y < 2; y++)
            for (int x = 0; x < 4; x++)
                (src[(y * 4 + x) * 3], src[(y * 4 + x) * 3 + 1], src[(y * 4 + x) * 3 + 2]) = ((byte)x, (byte)y, (byte)(0x80 + x));
        var dst = new byte[4 * 2 * 4];
        Convert(dst, 4, 2, 16, 2, src, 12, 1);
        for (int y = 0; y < 2; y++)
            for (int x = 0; x < 4; x++)
                Assert.Equal(0xFF000000u | (uint)(0x80 + x) << 16 | (uint)y << 8 | (uint)x,
                    BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan((y * 4 + x) * 4)));
        // Row 0 now starts with the blocks' top-left pixels (0, 0) and (2, 0), point-sampled, in the source format.
        Assert.Equal([0, 0, 0x80, 2, 0, 0x82], src.AsSpan(0, 6).ToArray());
        // The rest of row 0 and row 1 are as they were.
        Assert.Equal([2, 0, 0x82, 3, 0, 0x83], src.AsSpan(6, 6).ToArray());
    }

    [Fact]
    public void SixteenBitFormatsUnpackAndPackAsRetail()
    {
        // A4R4G4B4 0xF8A5 -> B 0x50, G 0xA0, R 0x80, A 0xF0 -> R5G6B5 (0x80 & 0xF8) << 8 | (0xA0 & 0xFC) << 3 | 0x50 >> 3.
        var src = new byte[2 * 2 * 2];
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0xF8A5);
        var dst = new byte[2 * 2 * 2];
        Convert(dst, 2, 2, 4, 4, src, 4, 7);
        Assert.Equal((ushort)(0x8000 | 0xA0 << 3 | 0x50 >> 3), BinaryPrimitives.ReadUInt16LittleEndian(dst));
        // X1R5G5B5 out of A8R8G8B8: the alpha bit is set for any non-zero alpha.
        var argb = new byte[2 * 2 * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(argb, 0x01F8F8F8);
        var o1555 = new byte[2 * 2 * 2];
        Convert(o1555, 2, 2, 4, 6, argb, 8, 2);
        Assert.Equal((ushort)0xFFFF, BinaryPrimitives.ReadUInt16LittleEndian(o1555));
    }

    [Fact]
    public void LuminanceAndPaletteSources()
    {
        // L8 out of A8R8G8B8: (B * 0x1275 + G * 0xB725 + R * 0x3666) >> 16.
        var argb = new byte[2 * 2 * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(argb, 0xFF102030);
        var l8 = new byte[2 * 2];
        Convert(l8, 2, 2, 2, 0xE, argb, 8, 2);
        Assert.Equal((byte)((0x30 * 0x1275 + 0x20 * 0xB725 + 0x10 * 0x3666) >> 16), l8[0]);
        // P8 with 3-byte entries (R, G, B in that order in the table) into A8R8G8B8.
        byte[] palette = [0x11, 0x22, 0x33, 0x44, 0x55, 0x66];
        byte[] indices = [1, 0, 0, 1];
        var dst = new byte[2 * 2 * 4];
        Convert(dst, 2, 2, 8, 2, indices, 2, 0xD, palette, 3);
        Assert.Equal(0xFF445566u, BinaryPrimitives.ReadUInt32LittleEndian(dst));
        Assert.Equal(0xFF112233u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4)));
    }

    [Fact]
    public void AnOddEdgeIsDroppedAndR3G3B2IsStoredAsAWord()
    {
        var argb = new byte[3 * 3 * 4];
        Array.Fill(argb, (byte)0xFF);
        var dst = new byte[3 * 3];
        Array.Fill(dst, (byte)0x5A);
        Convert(dst, 3, 3, 3, 8, argb, 12, 2);
        // Row 0: (0, 0) and (1, 0) packed; the word store of (1, 0) zeroes (2, 0), the dropped column.
        Assert.Equal([0xFF, 0xFF, 0x00], dst.AsSpan(0, 3).ToArray());
        Assert.Equal([0xFF, 0xFF, 0x00], dst.AsSpan(3, 3).ToArray());
        // Row 2 is not written.
        Assert.Equal([0x5A, 0x5A, 0x5A], dst.AsSpan(6, 3).ToArray());
    }

    [Fact]
    public void WidthOneConvertsTheFirstPixelOnly()
    {
        byte[] src = [1, 2, 3, 4, 5, 6];
        var dst = new byte[2 * 4];
        Convert(dst, 1, 2, 4, 2, src, 3, 1);
        Assert.Equal(0xFF030201u, BinaryPrimitives.ReadUInt32LittleEndian(dst));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4)));
        Assert.Equal([1, 2, 3, 4, 5, 6], src);
    }

    [Fact]
    public void TheHsvShiftAdjustsEachSlotBeforeThePack()
    {
        // Red (B, G, R) = (0, 0, 255) from 24-bit into A8R8G8B8, hue + 120: i = 2, (p, v, t) = (0, 1, ~2.4e-7) -> green.
        byte[] src = [0, 0, 255, 0, 0, 255, 0, 0, 255, 0, 0, 255];
        var dst = new byte[2 * 2 * 4];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 8, 2, src, 2, 2, 6, 1, null, 0, true, [120f, 0f, 0f]);
        for (int i = 0; i < 4; i++) Assert.Equal(0xFF00FF00u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(i * 4)));
        // The written-back source pixel is the adjusted one, in the source format.
        Assert.Equal([0, 255, 0], src.AsSpan(0, 3).ToArray());
    }

    [Fact]
    public void UntracedCasesThrowAndAFormatWithoutAnUnpackKeepsTheSlot()
    {
        var src = new byte[2 * 2 * 4];
        var dst = Enumerable.Repeat((byte)0x55, 2 * 2 * 4).ToArray();
        // 0099C510: no unpack for format 5 or a 2-byte palette: the slots keep 0 (nothing in the call wrote them).
        Convert(dst, 2, 2, 8, 2, src, 8, 5);
        Assert.Equal(0, dst[0]);
        Convert(dst, 2, 2, 8, 2, src, 2, 0xD, new byte[16], 2);
        Assert.Equal(0, dst[0]);
        // Equal sizes without the mip flag are converted pixel by pixel (chunk 2l).
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 8, 2, src, 2, 2, 6, 1, null, 0, false, new float[3]);
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(0xFF000000u, BitConverter.ToUInt32(dst, i * 4)));
        // Sizes that differ are point-sampled (chunk 2k): every pixel from the one source pixel.
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 8, 2, src, 1, 1, 3, 1, null, 0, true, new float[3]);
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(0xFF000000u, BitConverter.ToUInt32(dst, i * 4)));
    }
}
