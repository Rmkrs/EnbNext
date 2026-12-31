using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>009A0D30's shifted DXT1 -> DXT2 branch: 0xFFFFFFFF twice, the endpoints through the HSL path and back to
/// 565, the indices copied.</summary>
public sealed class EnbDdsShiftedDxt1Tests
{
    private static EnbDdsImage OneBlock(uint colours, uint indices)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(data, colours);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), indices);
        var image = (EnbDdsImage)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbDdsImage));
        (image.Width, image.Height, image.Format, image.Data, image.LevelOffsets, image.LevelSizes) = (4, 4, 0x14, data, [0], [8]);
        return image;
    }

    [Fact]
    public void AHueTurnMovesTheEndpointsAndKeepsTheIndices()
    {
        // c1 pure red (0xF800), c0 pure blue (0x001F); a hue turn of 120 degrees (HSV, 00490150): red -> green, blue -> red.
        var image = OneBlock(0xF800u << 16 | 0x001Fu, 0x1B1B1B1Bu);
        var dst = new byte[16];
        image.CopyLevel(0, 0x15, 4, 4, dst, 16, new Vector3(120f, 0f, 0f));
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(dst));
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(4)));
        uint colours = BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(8));
        // The value is the max channel (0xF8 / 255): green 0xF8 keeps 62 of 63 steps (0x07C0); h 240 + 120 = 360 counts as 0.
        Assert.Equal(0x07C0F800u, colours);
        Assert.Equal(0x1B1B1B1Bu, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(12)));
    }

    [Fact]
    public void ALightnessShiftClampsAtWhite()
    {
        var image = OneBlock(0x8410u << 16 | 0x8410u, 0u);
        var dst = new byte[16];
        image.CopyLevel(0, 0x15, 4, 4, dst, 16, new Vector3(0f, 0f, 1f));
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(dst.AsSpan(8)));
    }
}
