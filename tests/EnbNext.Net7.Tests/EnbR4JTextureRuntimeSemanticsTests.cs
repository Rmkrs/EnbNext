using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbR4JTextureRuntimeSemanticsTests
{

    [Fact]
    public void Dxt1DecoderPreservesEveryAuthoredMipLevel()
    {
        byte[] dds = BuildDxt1MipChain(
            8,
            8,
            4,
            0xF800, // red
            0x07E0, // green
            0x001F, // blue
            0xFFFF); // white

        Assert.True(EnbRetailTextureDecoder.TryDecode(dds, "CHAIN.DDS", out EnbTextureImage image));
        Assert.Equal(4, image.MipLevels.Count);
        Assert.Equal((8, 8), (image.MipLevels[0].Width, image.MipLevels[0].Height));
        Assert.Equal((4, 4), (image.MipLevels[1].Width, image.MipLevels[1].Height));
        Assert.Equal((2, 2), (image.MipLevels[2].Width, image.MipLevels[2].Height));
        Assert.Equal((1, 1), (image.MipLevels[3].Width, image.MipLevels[3].Height));
        Assert.True(image.MipLevels[0].GetPixel(0, 0).R > 240);
        Assert.True(image.MipLevels[1].GetPixel(0, 0).G > 240);
        Assert.True(image.MipLevels[2].GetPixel(0, 0).B > 240);
        Assert.Equal(new EnbColor32(255, 255, 255, 255), image.MipLevels[3].GetPixel(0, 0));
    }

    [Fact]
    public void HsvDxt1StaysCompressedAndKeepsEveryTexelsPaletteMode()
    {
        var bytes=BuildDxt1MipChain(64,64,1,0);
        var random=new Random(7);
        for(int offset=128;offset+8<=bytes.Length;offset+=8)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset),(ushort)random.Next(0x10000));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset+2),(ushort)random.Next(0x10000));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset+4),(uint)random.NextInt64(0x1_0000_0000));
        }
        Assert.True(EnbDdsTexture.TryDecodeDxt1(bytes,out var original));
        var source=original.MipLevels[0].Pixels.ToArray();
        foreach(var shift in new System.Numerics.Vector3[]{new(120,0,0),new(200,0.5f,0),new(60,0,-0.3f)})
        {
            Assert.True(EnbDdsTexture.TryDecodeDxt1Hsv(bytes,shift,out var shifted));
            Assert.False(shifted.MipLevels[0].CompressedBlocks.IsEmpty);
            var pixels=shifted.MipLevels[0].Pixels.ToArray();
            // A shift reverses some endpoint orders; no texel may change between opaque and transparent.
            for(int i=0;i<pixels.Length;i++)Assert.Equal(source[i].A,pixels[i].A);
        }
    }

    private static byte[] BuildDxt1MipChain(
        int width,
        int height,
        int mipCount,
        params ushort[] colors)
    {
        Assert.Equal(mipCount, colors.Length);
        var payload = new List<byte>();
        int mipWidth = width;
        int mipHeight = height;
        Span<byte> encoded = stackalloc byte[8];
        for (int level = 0; level < mipCount; level++)
        {
            int blocks = ((mipWidth + 3) / 4) * ((mipHeight + 3) / 4);
            for (int block = 0; block < blocks; block++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(encoded[..2], colors[level]);
                BinaryPrimitives.WriteUInt16LittleEndian(encoded.Slice(2, 2), (ushort)0);
                BinaryPrimitives.WriteUInt32LittleEndian(encoded.Slice(4, 4), 0u);
                payload.AddRange(encoded.ToArray());
            }
            mipWidth = Math.Max(1, mipWidth / 2);
            mipHeight = Math.Max(1, mipHeight / 2);
        }

        byte[] bytes = new byte[128 + payload.Count];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0x20534444u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 124u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8, 4), 0x000A_1007u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12, 4), checked((uint)height));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), checked((uint)width));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20, 4), checked((uint)(((width + 3) / 4) * 8)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(28, 4), checked((uint)mipCount));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76, 4), 32u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80, 4), 4u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(84, 4), 0x31545844u);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(108, 4), mipCount > 1 ? 0x0040_1008u : 0x1000u);
        payload.CopyTo(bytes, 128);
        return bytes;
    }
}
