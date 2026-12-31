using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>0099C510's branch for a pair other than equal formats 2 / 3 of equal size without the mip flag
/// (0099E94C..0099F216): each row and pixel at the pitches, the raw equal-format copies, the unpack / pack, the HSV
/// shift and the slot that starts at 0 and lives across the call.</summary>
public sealed class EnbRetailFaithfulTexturePlainTests
{
    private static ushort Word(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    private static uint Dword(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    [Fact]
    public void Each_pixel_is_converted_at_the_pitches()
    {
        // R8G8B8 2 x 2 at source pitch 8 (2 padding bytes), to A8R8G8B8 at pitch 12 (4 padding bytes).
        byte[] src = [1, 2, 3, 4, 5, 6, 0x99, 0x99, 7, 8, 9, 10, 11, 12, 0x99, 0x99];
        var dst = new byte[24];
        Array.Fill(dst, (byte)0xEE);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 12, 2, src, 2, 2, 8, 1, null, 0, false, new float[3]);
        Assert.Equal(0xFF030201u, Dword(dst, 0));
        Assert.Equal(0xFF060504u, Dword(dst, 4));
        Assert.Equal(0xEEEEEEEEu, Dword(dst, 8));
        Assert.Equal(0xFF090807u, Dword(dst, 12));
        Assert.Equal(0xFF0C0B0Au, Dword(dst, 16));
    }

    [Fact]
    public void Equal_formats_copy_raw_with_the_retail_reorders()
    {
        var src = new byte[4];
        var dst = new byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(src, 0xF800);
        BinaryPrimitives.WriteUInt16LittleEndian(src.AsSpan(2), 0x07E0);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 4, 4, src, 2, 1, 4, 4, null, 0, false, new float[3]);
        Assert.Equal(0x001F, Word(dst, 0));
        Assert.Equal(0x07E0, Word(dst, 2));

        BinaryPrimitives.WriteUInt16LittleEndian(src, 0x1234);
        BinaryPrimitives.WriteUInt16LittleEndian(src.AsSpan(2), 0x8000);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 1, 1, 2, 7, src, 1, 1, 2, 7, null, 0, false, new float[3]);
        Assert.Equal(0x4321, Word(dst, 0));
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 1, 1, 2, 6, src.AsSpan(2).ToArray(), 1, 1, 2, 6, null, 0, false,
            new float[3]);
        Assert.Equal(0x0001, Word(dst, 0));
    }

    [Fact]
    public void Palette_and_luminance_sources_unpack_as_retail()
    {
        var palette = new byte[1024];
        palette[5 * 3] = 0x10; palette[5 * 3 + 1] = 0x20; palette[5 * 3 + 2] = 0x30;
        byte[] src = [5];
        var dst = new byte[4];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 1, 1, 4, 2, src, 1, 1, 1, 0xD, palette, 3, false, new float[3]);
        Assert.Equal(0xFF102030u, Dword(dst, 0));

        var lum = new byte[1];
        EnbTextureLoadTask.ConvertSurfacePixels(lum, 1, 1, 1, 0xE, dst, 1, 1, 4, 2, null, 0, false, new float[3]);
        Assert.Equal((byte)((0x30 * 0x1275 + 0x20 * 0xB725 + 0x10 * 0x3666) >> 16), lum[0]);
    }

    [Fact]
    public void A_source_without_an_unpack_packs_the_slot_left_in_it()
    {
        // A 2-byte palette has no unpack: the first pixel packs the slot's 0, the next keeps what the first left.
        var palette = new byte[1024];
        byte[] src = [0, 0];
        var dst = new byte[8];
        Array.Fill(dst, (byte)0xEE);
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 8, 2, src, 2, 1, 2, 0xD, palette, 2, false, new float[3]);
        Assert.All(dst, b => Assert.Equal(0, b));

        // With the shift the slot (the mip-flag argument, 0 here) is shifted again at each pixel.
        float[] hsv = [0f, 0f, 0.25f];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 8, 2, src, 2, 1, 2, 0xD, palette, 2, false, hsv);
        uint first = EnbHslAdjust.AdjustArgb(0u, hsv);
        Assert.Equal(first, Dword(dst, 0));
        Assert.Equal(EnbHslAdjust.AdjustArgb(first, hsv), Dword(dst, 4));
    }
}
