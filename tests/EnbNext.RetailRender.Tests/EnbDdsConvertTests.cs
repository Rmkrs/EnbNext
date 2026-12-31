using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>009A2050's DXT1 source, one block per call, and 009A0D30's block loop around it. Expected values are worked by hand
/// from the asm: endpoints expanded without low-bit fill (0xF800 -> 0xF80000, 0x001F -> 0xF8), the thirds by * 85 &gt;&gt; 8 and
/// the half by (127 a + 128 b) &gt;&gt; 8 with the XOR merge of 009A23FA / 009A28E9.</summary>
public sealed class EnbDdsConvertTests
{
    private static readonly float[] NoShift = [0f, 0f, 0f];

    // A 4 x 4 DXT1 image: endpoints c0, c1, row 0 indices 0, 1, 2, 3 (0xE4), rows 1..3 index 0.
    private static EnbDdsImage Dxt1(ushort c0, ushort c1, int width = 4, int blocks = 1)
    {
        var data = new byte[8 * blocks];
        for (int b = 0; b < blocks; b++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(b * 8), c0);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(b * 8 + 2), (ushort)(c1 + b));
            data[b * 8 + 4] = 0xE4;
        }
        // The fields as 009A0870 leaves them, without its file read.
        var image = (EnbDdsImage)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbDdsImage));
        (image.Width, image.Height, image.Format, image.Data, image.LevelOffsets, image.LevelSizes) = (width, width, 0x14, data, [0], [data.Length]);
        return image;
    }

    private static uint[] Dwords(byte[] d, int pitch, int row) => [.. Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(row * pitch + i * 4)))];

    [Fact]
    public void FourColourBlockToA8R8G8B8()
    {
        var image = Dxt1(0xF800, 0x001F);
        var dst = new byte[16 * 4];
        Assert.False(image.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.Equal(new uint[] { 0xFFF80000, 0xFF0000F8, 0xFFA40052, 0xFF5200A4 }, Dwords(dst, 16, 0));
        Assert.Equal(new uint[] { 0xFFF80000, 0xFFF80000, 0xFFF80000, 0xFFF80000 }, Dwords(dst, 16, 3));
    }

    [Fact]
    public void ThreeColourBlockHasTheHalfAndTransparentBlack()
    {
        var image = Dxt1(0x001F, 0xF800);
        var dst = new byte[16 * 4];
        Assert.True(image.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.Equal(new uint[] { 0xFF0000F8, 0xFFF80000, 0xFF7C007B, 0x00000000 }, Dwords(dst, 16, 0));
        var w = new byte[8 * 4];
        image.ConvertBlock(w, 8, 6, 0, 0, 0, NoShift);
        Assert.Equal(new ushort[] { 0x801F, 0xFC00, 0xBC0F, 0x0000 }, Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(w.AsSpan(i * 2))).ToArray());
    }

    [Fact]
    public void SixteenBitAndByteWriters()
    {
        var image = Dxt1(0xF800, 0x001F);
        var r565 = new byte[8 * 4];
        image.ConvertBlock(r565, 8, 4, 0, 0, 0, NoShift);
        Assert.Equal(new ushort[] { 0xF800, 0x001F, 0xA00A, 0x5014 }, Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(r565.AsSpan(i * 2))).ToArray());
        var argb4 = new byte[8 * 4];
        image.ConvertBlock(argb4, 8, 7, 0, 0, 0, NoShift);
        Assert.Equal(new ushort[] { 0xFF00, 0xF00F, 0xFA05, 0xF50A }, Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(argb4.AsSpan(i * 2))).ToArray());
        var l8 = new byte[4 * 4];
        image.ConvertBlock(l8, 4, 0xE, 0, 0, 0, NoShift);
        Assert.Equal(new byte[] { 52, 17, 40, 29 }, l8[..4]);
        // 332 is stored as a word: the 4th pixel's high byte 0 lands past the row.
        var p332 = Enumerable.Repeat((byte)0x77, 6 * 4).ToArray();
        image.ConvertBlock(p332, 6, 8, 0, 0, 0, NoShift);
        Assert.Equal(new byte[] { 0xE0, 0x03, 0xA1, 0x42, 0x00, 0x77 }, p332[..6]);
        var rgb = new byte[12 * 4];
        image.ConvertBlock(rgb, 12, 1, 0, 0, 0, NoShift);
        Assert.Equal(new byte[] { 0, 0, 0xF8, 0xF8, 0, 0, 0x52, 0, 0xA4, 0xA4, 0, 0x52 }, rgb[..12]);
        var a8 = new byte[4 * 4];
        image.ConvertBlock(a8, 4, 9, 0, 0, 0, NoShift);
        Assert.Equal(new byte[] { 0, 0xF8, 0x52, 0xA4 }, a8[..4]);
        // 5 and 0xA..0xD reach 0099B190, which writes nothing.
        var none = Enumerable.Repeat((byte)0x77, 64).ToArray();
        image.ConvertBlock(none, 16, 5, 0, 0, 0, NoShift);
        Assert.All(none, b => Assert.Equal(0x77, b));
    }

    [Fact]
    public void AShiftAdjustsBothEndpointsAndANaNComponentCountsAsZero()
    {
        var image = Dxt1(0xF800, 0x001F);
        float[] adj = [0f, 0f, -0.25f];
        var dst = new byte[16 * 4];
        image.ConvertBlock(dst, 16, 2, 0, 0, 0, adj);
        Assert.Equal(EnbHslAdjust.AdjustArgb(0xF80000, adj) | 0xFF000000, BinaryPrimitives.ReadUInt32LittleEndian(dst));
        Assert.Equal(EnbHslAdjust.AdjustArgb(0xF8, adj) | 0xFF000000, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4)));
        var nan = new byte[16 * 4];
        image.ConvertBlock(nan, 16, 2, 0, 0, 0, [float.NaN, 0f, 0f]);
        Assert.Equal(0xFFF80000u, BinaryPrimitives.ReadUInt32LittleEndian(nan));
    }

    [Fact]
    public void CopyLevelWalksTheBlocks()
    {
        // 8 x 8: four blocks, c1 = 0x001F + block index.
        var image = Dxt1(0xF800, 0x001F, 8, 4);
        var dst = new byte[32 * 8];
        image.CopyLevel(0, 2, 8, 8, dst, 32, Vector3.Zero);
        Assert.Equal(0xFF0000F8u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4)));
        // block 1 (x 4): c1 0x0020 -> 0x400 expanded (6-bit green 1, no low-bit fill)
        Assert.Equal(0xFF000400u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(16 + 4)));
        // block 3 (x 4, y 4): c1 0x0022 -> green 0x400 | blue 0x10
        Assert.Equal(0xFF000410u, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4 * 32 + 16 + 4)));
    }

    [Fact]
    public void OtherSourcesWriteNothing()
    {
        var image = Dxt1(0xF800, 0x001F);
        image.Format = 0x16;
        var dst = new byte[64];
        Assert.False(image.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.All(dst, b => Assert.Equal(0, b));
    }
}
