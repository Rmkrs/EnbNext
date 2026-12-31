namespace EnbNext.RetailRender.Tests;

/// <summary>0099C510's branch for the targets 0x11..0x13 (0099FB96..009A02CB): the luminance differences of the left
/// / right and below / above neighbours, the larger difference when the pixel is darker than both sides, the 0x7F /
/// 0x3F level, the three packs, the unclamped row ends read as 0 outside the source (allocator bytes) and the slots
/// that keep their bytes when the source format has no unpack.</summary>
public sealed class EnbRetailFaithfulTextureDxtTests
{
    private static byte[] Pack(int format, int w, int h, int sh, byte[] src, int srcPitch, int srcFormat, int bytesPerPixel)
    {
        var dst = new byte[w * h * bytesPerPixel];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, w, h, w * bytesPerPixel, format, src, w, sh, srcPitch, srcFormat, null, 0,
            true, new float[3]);
        return dst;
    }

    [Fact]
    public void Differences_use_unclamped_left_and_right_and_clamped_rows()
    {
        // Luminance source (Y = the byte), 3 x 2.
        byte[] src = [10, 20, 30, 40, 50, 60];
        var d = Pack(0x13, 3, 2, 2, src, 3, 0xE, 4);
        // (0,0): left lies before the source (0), right 20; above = the row itself, below 40.
        Assert.Equal(new byte[] { unchecked((byte)-20), 30, 0x3F, 0 }, d[0..4]);
        // (2,0): right is the next row's first pixel (40).
        Assert.Equal(new byte[] { unchecked((byte)-20), 30, 0x3F, 0 }, d[8..12]);
        // (0,1): left is the row above's last pixel (30); y == sh - 1, so below is the row itself.
        Assert.Equal(new byte[] { unchecked((byte)-20), 30, 0x3F, 0 }, d[12..16]);
        // (2,1): right lies after the source (0).
        Assert.Equal(new byte[] { 50, 30, 0x3F, 0 }, d[20..24]);
    }

    [Fact]
    public void A_pixel_darker_than_both_sides_takes_the_larger_difference()
    {
        byte[] src = [50, 10, 60];
        var d = Pack(0x11, 3, 1, 1, src, 3, 0xE, 2);
        Assert.Equal(new byte[] { unchecked((byte)-10), 0, 40, 0, 10, 0 }, d);
        var w = Pack(0x12, 3, 1, 1, src, 3, 0xE, 2);
        Assert.Equal(0x3C1E, w[0] | w[1] << 8);
        Assert.Equal(0x3C05, w[2] | w[3] << 8);
    }

    [Fact]
    public void The_level_is_0x7F_for_a_pixel_of_luminance_1_or_less()
    {
        byte[] src = [1, 1];
        var d = Pack(0x13, 2, 1, 1, src, 2, 0xE, 4);
        Assert.Equal(0x7F, d[2]);
        Assert.Equal(0x7F, d[6]);
    }

    [Fact]
    public void A_source_without_an_unpack_packs_the_zero_slots()
    {
        var src = new byte[8];
        Array.Fill(src, (byte)0xFF);
        var d = Pack(0x13, 2, 2, 2, src, 4, 5, 4);
        for (int i = 0; i < 4; i++)
            Assert.Equal(new byte[] { 0, 0, 0x7F, 0 }, d[(i * 4)..(i * 4 + 4)]);
    }
}
