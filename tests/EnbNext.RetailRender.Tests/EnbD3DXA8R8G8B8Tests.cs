namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX A8R8G8B8 codec (vtable 00B0D358: 008F33D4 read, 008F21AA write) and 008EB0B4's A8R8G8B8 box
/// fast path 008E9D25.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbD3DXA8R8G8B8Tests
{
    private static EnbD3DXPixelBlock Argb(byte[] bits, int width, int height) => new()
    {
        Bits = bits,
        Format = 0x15,
        Pitch = width * 4,
        Right = width,
        Bottom = height,
        Back = 1,
    };

    [Fact]
    public void TheSwarBoxMatchesTheIntegerBoxOnEveryByte()
    {
        var rng = new Random(7);
        var src = new byte[16 * 16 * 4];
        rng.NextBytes(src);
        for (int i = 0; i < 64; i++) src[i] = (byte)(i % 2 == 0 ? 255 : 0);
        var dst = new byte[8 * 8 * 4];
        Assert.Equal(0, EnbD3DXSurface.Blit(Argb(dst, 8, 8), Argb(src, 16, 16), 5));
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                for (int c = 0; c < 4; c++)
                {
                    int s = 2 * y * 64 + 8 * x + c;
                    Assert.Equal((byte)((src[s] + src[s + 4] + src[s + 64] + src[s + 68] + 2) >> 2), dst[(y * 8 + x) * 4 + c]);
                }
    }

    [Fact]
    public void TheCodecReadsAndWritesTheChannelsInPlace()
    {
        // 008F33D4 / 008F21AA through a same-size convert with a colour key on the source (no fast path, no copy):
        // the key 0x04010203 is r 1, g 2, b 3, a 4, so the bytes B 3, G 2, R 1, A 4 become 0.
        var src = new byte[] { 10, 20, 30, 40, 3, 2, 1, 4 };
        var dst = new byte[8];
        var source = Argb(src, 2, 1);
        source.ColorKey = 0x04010203;
        Assert.Equal(0, EnbD3DXSurface.Blit(Argb(dst, 2, 1), source, 1));
        Assert.Equal(new byte[] { 10, 20, 30, 40, 0, 0, 0, 0 }, dst);
    }
}
