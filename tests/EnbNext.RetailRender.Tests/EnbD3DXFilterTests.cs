namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX blit filters past their guards: the 2:1 volume box 008EB449 on L8 volumes. The L8 codec reads
/// each byte times 1/255 and writes chop(lum * 255 + 0.5) (the plain table), so the 0.125 sum of eight grey pixels
/// comes back as their mean whenever that mean is a whole number.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbD3DXFilterTests
{
    private static EnbD3DXPixelBlock Volume(byte[] bits, int width, int height, int depth) => new()
    {
        Bits = bits,
        Format = 0x32,
        Pitch = width,
        SlicePitch = width * height,
        Right = width,
        Bottom = height,
        Back = depth,
    };

    [Fact]
    public void ABoxVolumeOfTwoByTwoByTwoIsTheMeanOfAllEight()
    {
        byte[] src = [10, 20, 30, 40, 50, 60, 70, 80];
        var dst = new byte[1];
        Assert.Equal(0, EnbD3DXSurface.Blit(Volume(dst, 1, 1, 1), Volume(src, 2, 2, 2), 5));
        Assert.Equal(45, dst[0]);
    }

    [Fact]
    public void ABoxVolumeOfHeightOneReadsEachSliceRowOnce()
    {
        // 008EB449 with a source height of 1: the y + 1 rows alias the y rows, so each pair counts twice of eight.
        byte[] src = [8, 16, 24, 32, 40, 48, 56, 64];
        var dst = new byte[2];
        Assert.Equal(0, EnbD3DXSurface.Blit(Volume(dst, 2, 1, 1), Volume(src, 4, 1, 2), 5));
        Assert.Equal(new byte[] { 28, 44 }, dst);
    }

    [Fact]
    public void ABoxVolumeReadsTheRowsAndSlicesOfEachCell()
    {
        var src = new byte[64];
        for (int z = 0; z < 4; z++)
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    src[z * 16 + y * 4 + x] = (byte)(2 * (x + 4 * y + 16 * z));
        var dst = new byte[8];
        Assert.Equal(0, EnbD3DXSurface.Blit(Volume(dst, 2, 2, 2), Volume(src, 4, 4, 4), 5));
        for (int z = 0; z < 2; z++)
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    Assert.Equal(4 * x + 16 * y + 64 * z + 21, dst[z * 4 + y * 2 + x]);
    }
}
