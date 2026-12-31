using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>0099C510's branch for a pair other than equal formats 2 / 3 whose sizes differ (0099F217..0099FB95): point
/// sampling by unsigned (y * sh) / h and (x * sw) / w, the raw equal-format copies (format 4 with red and blue swapped,
/// 6 and 7 reordered), the unpack / pack through the source and destination formats, the HSV shift on the unpacked slot
/// and the slot that lives across the call.</summary>
public sealed class EnbRetailFaithfulTextureConvertTests
{
    private static ushort Word(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    private static uint Dword(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    [Fact]
    public void Rows_and_columns_are_sampled_by_unsigned_division()
    {
        // R5G6B5 source 2 x 1: red, blue. Destination A8R8G8B8 3 x 2.
        var src = new byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0xF800);
        BinaryPrimitives.WriteUInt16LittleEndian(src.AsSpan(2), 0x001F);
        var dst = new byte[3 * 2 * 4];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 3, 2, 12, 2, src, 2, 1, 4, 4, null, 0, false, new float[3]);
        // x = 0 -> 0, x = 1 -> 2 / 3 = 0, x = 2 -> 4 / 3 = 1; both rows read source row 0.
        for (int y = 0; y < 2; y++)
        {
            Assert.Equal(0xFFF80000u, Dword(dst, y * 12));
            Assert.Equal(0xFFF80000u, Dword(dst, y * 12 + 4));
            Assert.Equal(0xFF0000F8u, Dword(dst, y * 12 + 8));
        }
    }

    [Fact]
    public void Equal_formats_copy_raw_with_the_retail_reorders()
    {
        var src = new byte[2];
        var dst = new byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0xF800);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 4, src, 1, 1, 2, 4, null, 0, false, new float[3]);
        Assert.Equal(0x001F, Word(dst, 0));
        Assert.Equal(0x001F, Word(dst, 2));

        BinaryPrimitives.WriteUInt16LittleEndian(src, 0x8000);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 6, src, 1, 1, 2, 6, null, 0, false, new float[3]);
        Assert.Equal(0x0001, Word(dst, 0));
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0x001F);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 6, src, 1, 1, 2, 6, null, 0, false, new float[3]);
        Assert.Equal(0xF800, Word(dst, 0));

        BinaryPrimitives.WriteUInt16LittleEndian(src, 0x1234);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 7, src, 1, 1, 2, 7, null, 0, false, new float[3]);
        Assert.Equal(0x4321, Word(dst, 0));
        Assert.Equal(0x4321, Word(dst, 2));

        // Format 0xD equal: nothing written.
        var pal = new byte[] { 7 };
        var dd = new byte[] { 0xAA, 0xBB };
        EnbTextureLoadTask.ConvertSurfacePixels(dd, 2, 1, 2, 0xD, pal, 1, 1, 1, 0xD, new byte[1024], 4, false, new float[3]);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, dd);
    }

    [Fact]
    public void Other_pairs_unpack_and_pack_luminance_with_the_retail_weights()
    {
        var src = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(src, 0xFF102030); // r 0x10, g 0x20, b 0x30
        var dst = new byte[2];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 2, 0xE, src, 1, 1, 4, 2, null, 0, false, new float[3]);
        byte l = (byte)((0x30 * 0x1275 + 0x20 * 0xB725 + 0x10 * 0x3666) >> 16);
        Assert.Equal(l, dst[0]);
        Assert.Equal(l, dst[1]);
    }

    [Fact]
    public void A_source_without_an_unpack_packs_the_slot_left_in_it()
    {
        var src = new byte[16];
        var dst = new byte[2 * 2 * 4];
        Array.Fill(dst, (byte)0xEE);
        // Format 5 has no unpack: without the shift the slot (EBP-8) was never written in the call: 0.
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 8, 2, src, 1, 1, 4, 5, null, 0, false, new float[3]);
        Assert.All(dst, b => Assert.Equal(0, b));

        // With the shift the slot is the mip-flag argument: 1 with the flag, shifted again at each pixel.
        float[] hsv = [0f, 0f, 0.25f];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 8, 2, src, 1, 1, 4, 5, null, 0, true, hsv);
        uint first = EnbHslAdjust.AdjustArgb(1u, hsv);
        Assert.Equal(first, Dword(dst, 0));
        Assert.Equal(EnbHslAdjust.AdjustArgb(first, hsv), Dword(dst, 4));
    }

    [Fact]
    public void The_shift_applies_to_equal_formats_through_unpack_and_pack()
    {
        var src = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0xF800);
        var dst = new byte[4];
        float[] hsv = [0f, 0f, 0.25f];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 4, src, 1, 1, 2, 4, null, 0, false, hsv);
        uint p = EnbHslAdjust.AdjustArgb(0xFFF80000u, hsv);
        int r = (int)(p >> 16) & 0xFF, g = (int)(p >> 8) & 0xFF, b = (int)p & 0xFF;
        ushort expected = (ushort)((r & 0xF8) << 8 | (g & 0xFC) << 3 | b >> 3);
        Assert.Equal(expected, Word(dst, 0));
        Assert.Equal(expected, Word(dst, 2));
    }
}
