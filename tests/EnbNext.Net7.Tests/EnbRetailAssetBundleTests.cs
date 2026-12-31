using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbRetailAssetBundleTests
{
    [Fact]
    public void TextureDecoderNormalizesBottomOriginTgaToTopLeftPixels()
    {
        byte[] tga = BuildTga24(
            width: 2,
            height: 2,
            topOrigin: false,
            rightOrigin: false,
            // File order for bottom-left origin: bottom row, then top row.
            new EnbColor32(0, 0, 255, 255),
            new EnbColor32(255, 255, 255, 255),
            new EnbColor32(255, 0, 0, 255),
            new EnbColor32(0, 255, 0, 255));

        Assert.True(EnbRetailTextureDecoder.TryDecode(tga, "paint.tga", out EnbTextureImage image));
        Assert.Equal(EnbTextureFormat.TgaTrueColor, image.Format);
        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
        Assert.Equal(new EnbColor32(255, 0, 0, 255), image.GetPixel(0, 0));
        Assert.Equal(new EnbColor32(0, 255, 0, 255), image.GetPixel(1, 0));
        Assert.Equal(new EnbColor32(0, 0, 255, 255), image.GetPixel(0, 1));
        Assert.Equal(new EnbColor32(255, 255, 255, 255), image.GetPixel(1, 1));
    }

    [Fact]
    public void TextureDecoderReadsRleTgaAndRejectsTruncatedPacket()
    {
        byte[] tga = BuildRleTga32(
            width: 3,
            height: 1,
            topOrigin: true,
            new EnbColor32(10, 20, 30, 40));

        Assert.True(EnbRetailTextureDecoder.TryDecode(tga, "paint.tga", out EnbTextureImage image));
        Assert.Equal(EnbTextureFormat.TgaRleTrueColor, image.Format);
        Assert.Equal(new EnbColor32(10, 20, 30, 40), image.GetPixel(0, 0));
        Assert.Equal(new EnbColor32(10, 20, 30, 40), image.GetPixel(2, 0));

        Assert.False(EnbRetailTextureDecoder.TryDecode(tga[..^1], "paint.tga", out _));
    }

    private static byte[] BuildTga24(
        int width,
        int height,
        bool topOrigin,
        bool rightOrigin,
        params EnbColor32[] fileOrderPixels)
    {
        Assert.Equal(width * height, fileOrderPixels.Length);
        byte[] bytes = new byte[18 + (fileOrderPixels.Length * 3)];
        bytes[2] = 2;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12, 2), checked((ushort)width));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14, 2), checked((ushort)height));
        bytes[16] = 24;
        bytes[17] = (byte)((topOrigin ? 0x20 : 0) | (rightOrigin ? 0x10 : 0));

        int offset = 18;
        foreach (EnbColor32 color in fileOrderPixels)
        {
            bytes[offset++] = color.B;
            bytes[offset++] = color.G;
            bytes[offset++] = color.R;
        }
        return bytes;
    }

    private static byte[] BuildRleTga32(int width, int height, bool topOrigin, EnbColor32 color)
    {
        int count = checked(width * height);
        if (count is < 1 or > 128)
            throw new ArgumentOutOfRangeException(nameof(width));

        byte[] bytes = new byte[18 + 1 + 4];
        bytes[2] = 10;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12, 2), checked((ushort)width));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14, 2), checked((ushort)height));
        bytes[16] = 32;
        bytes[17] = (byte)(topOrigin ? 0x28 : 0x08);
        bytes[18] = (byte)(0x80 | (count - 1));
        bytes[19] = color.B;
        bytes[20] = color.G;
        bytes[21] = color.R;
        bytes[22] = color.A;
        return bytes;
    }
}
