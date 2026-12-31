using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMissingTextureTests
{
    private static uint Px(ReadOnlySpan<byte> level, int pitch, int x, int y) => BinaryPrimitives.ReadUInt32LittleEndian(level[(y * pitch + x * 4)..]);

    private static EnbD3DXPixelBlock Argb(byte[] bits, int width, int height) => new()
    {
        Bits = bits,
        Format = 0x15,
        Pitch = width * 4,
        Right = width,
        Bottom = height,
        Back = 1,
    };

    /// <summary>The BOX 2:1 of an A8R8G8B8 level through D3DX (008EB0B4's fast path 008E9D25).</summary>
    private static void BoxHalf(byte[] src, int srcWidth, int srcHeight, byte[] dst)
        => Assert.Equal(0, EnbD3DXSurface.Blit(Argb(dst, Math.Max(1, srcWidth / 2), Math.Max(1, srcHeight / 2)), Argb(src, srcWidth, srcHeight), 5));

    /// <summary>Each 8-bit channel (p00 + p01 + p10 + p11 + 2) &gt;&gt; 2 in integers: the bytes 008E9D25's SWAR sums give.</summary>
    private static byte[] IntegerBox(ReadOnlySpan<byte> src, int srcPitch, int dstWidth, int dstHeight)
    {
        var dst = new byte[dstWidth * dstHeight * 4];
        for (int y = 0; y < dstHeight; y++)
        {
            int top = 2 * y * srcPitch, bottom = top + srcPitch;
            for (int x = 0; x < dstWidth; x++)
                for (int c = 0; c < 4; c++)
                    dst[(y * dstWidth + x) * 4 + c] = (byte)((src[top + 8 * x + c] + src[top + 8 * x + 4 + c] + src[bottom + 8 * x + c] + src[bottom + 8 * x + 4 + c] + 2) >> 2);
        }
        return dst;
    }

    [Fact]
    public void TheBoxFillRoundsEachChannelInIntegers()
    {
        // A 2x2 source (pitch 8): channels B, G, R, A per pixel.
        byte[] src =
        [
            1, 1, 0, 255,   1, 2, 0, 255,
            1, 2, 3, 0,     2, 2, 3, 1,
        ];
        var dst = new byte[4];
        BoxHalf(src, 2, 2, dst);
        // B: 1,1,1,2 -> (5 + 2) >> 2 = 1; G: 1,2,2,2 -> (7 + 2) >> 2 = 2; R: 0,0,3,3 -> 8 >> 2 = 2; A: 255,255,0,1 -> 513 >> 2 = 128.
        Assert.Equal([1, 2, 2, 128], dst);
    }

    [Fact]
    public void TheBoxFillWalksTwoByTwoBlocks()
    {
        // 4x2 source -> 2x1: each destination pixel from its own block.
        var src = new byte[4 * 4 * 2];
        for (int i = 0; i < src.Length; i++) src[i] = (byte)(i * 9);
        var dst = new byte[8];
        BoxHalf(src, 4, 2, dst);
        for (int x = 0; x < 2; x++)
            for (int c = 0; c < 4; c++)
            {
                int s = 8 * x + c;
                Assert.Equal((byte)((src[s] + src[s + 4] + src[16 + s] + src[16 + s + 4] + 2) >> 2), dst[4 * x + c]);
            }
    }

    [Fact]
    public void ATableThatDoesNotMatchThrowsNamingTheExecutable()
    {
        // A PE32 image with one zero-filled section over both tables.
        var image = new byte[0x400 + 0x10000];
        image[0] = (byte)'M'; image[1] = (byte)'Z';
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x3C), 0x40);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x40), 0x00004550);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x44 + 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x44 + 16), 0xE0);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x58 + 28), 0x400000);
        var section = image.AsSpan(0x58 + 0xE0, 40);
        BinaryPrimitives.WriteUInt32LittleEndian(section[12..], 0x7BB000);
        BinaryPrimitives.WriteUInt32LittleEndian(section[16..], 0x10000);
        BinaryPrimitives.WriteUInt32LittleEndian(section[20..], 0x400);
        string path = Path.Combine(Path.GetTempPath(), "enbnext-missing-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllBytes(path, image);
        try { Assert.Contains(path, Assert.Throws<InvalidDataException>(() => EnbMissingTexture.Load(path)).Message); }
        finally { File.Delete(path); }
    }

    [InstalledRetailFact]
    public void TheInstalledClientBuildsTheMissingTexture()
    {
        var tables = EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath);
        Assert.Equal(EnbMissingTexture.Width * EnbMissingTexture.Height, tables.RunLengths.Sum(r => r + 1));
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048) };
        dx8.Caps!.TextureFormats[2] = true;
        dx8.Caps.DeviceCaps = dx8.Caps.DeviceCaps with { TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        dx8.BuildMissingTexture(tables);
        var request = Assert.Single(device.TextureRequests);
        // Levels 0 -> 8 for 128x128 by D3DX 008E3754 on a MIPMAP device.
        Assert.Equal((128, 128, 8, EnbDX8Wrapper.ToD3DFormat(2), 1), (request.Width, request.Height, request.Levels, request.Format, request.Placement));
        var texture = Assert.IsType<RecordingDX8Device.Texture>(dx8.MissingTexture);
        Assert.Equal(8, texture.GetLevelCount());

        // The decoded pixel stream, in write order.
        var stream = new uint[128 * 128];
        int n = 0;
        for (int k = 0; k < EnbMissingTexture.RunCount; k++)
            for (int r = 0; r <= tables.RunLengths[k]; r++) stream[n++] = tables.Colours[k];
        int pitch = 128 * 4;
        // The first 128 pixels to row 0, the next to row 127, then 126, ... 1.
        for (int x = 0; x < 128; x++)
        {
            Assert.Equal(stream[x], Px(texture.Levels[0], pitch, x, 0));
            Assert.Equal(stream[128 + x], Px(texture.Levels[0], pitch, x, 127));
            Assert.Equal(stream[127 * 128 + x], Px(texture.Levels[0], pitch, x, 1));
        }
        // Every level is the box of the one above it.
        for (int level = 1; level < 8; level++)
        {
            int size = 128 >> level;
            Assert.Equal(IntegerBox(texture.Levels[level - 1], size * 8, size, size), texture.Levels[level]);
        }
    }
}
