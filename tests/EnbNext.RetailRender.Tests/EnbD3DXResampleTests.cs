namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX general resamplers 008E9299 / 008E964F and their tap table 008E8FF8 on L8. The expected bytes
/// were worked out by a float32 run of the asm's steps: 008E8FF8's taps, the (wx * wy) * src accumulation in source
/// order, the 1e-5 flush and the L8 write chop(lum * 255 + 0.5).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbD3DXResampleTests
{
    private static EnbD3DXPixelBlock Block(byte[] bits, int width, int height, int depth) => new()
    {
        Bits = bits,
        Format = 0x32,
        Pitch = width,
        SlicePitch = width * height,
        Right = width,
        Bottom = height,
        Back = depth,
    };

    private static readonly byte[] Grid =
    [
        0, 4, 8, 12,
        16, 40, 80, 100,
        120, 8, 200, 52,
        60, 20, 24, 248,
    ];

    [Fact]
    public void TheTapsOfFourToThreeWrapAndSumToOne()
    {
        var taps = EnbWalkExtensions.Taps(4, 3, true)!;
        Assert.Equal(4, taps.Length);
        Assert.Equal(new[] { 2, 0, 1 }, taps[0].Select(t => t.Index));
        Assert.Equal(0.09375f, taps[0][0].Weight);
        Assert.Equal(new[] { 1, 2, 0 }, taps[3].Select(t => t.Index));
        var clamped = EnbWalkExtensions.Taps(4, 3, false)!;
        Assert.Equal(new[] { 0, 1 }, clamped[0].Select(t => t.Index));
        Assert.Null(EnbWalkExtensions.Taps(0, 3, true));
    }

    [Fact]
    public void AFlatBoxLoadOfFourToThreeKeepsItsValue()
    {
        var src = Enumerable.Repeat((byte)100, 16).ToArray();
        var dst = new byte[9];
        Assert.Equal(0, EnbD3DXSurface.Blit(Block(dst, 3, 3, 1), Block(src, 4, 4, 1), 5));
        Assert.All(dst, b => Assert.Equal(100, b));
    }

    [Fact]
    public void ABoxLoadOfFourToThreeWrapsItsTaps()
    {
        var dst = new byte[9];
        Assert.Equal(0, EnbD3DXSurface.Blit(Block(dst, 3, 3, 1), Block(Grid, 4, 4, 1), 5));
        Assert.Equal(new byte[] { 16, 22, 45, 57, 80, 92, 66, 44, 137 }, dst);
    }

    [Fact]
    public void TheMirrorBitsClampTheTaps()
    {
        var dst = new byte[9];
        Assert.Equal(0, EnbD3DXSurface.Blit(Block(dst, 3, 3, 1), Block(Grid, 4, 4, 1), 5 | 0x30000));
        Assert.Equal(new byte[] { 7, 20, 33, 56, 80, 93, 60, 45, 164 }, dst);
    }

    [Fact]
    public void ATriangleUpsampleOfTwoToThree()
    {
        var dst = new byte[3];
        Assert.Equal(0, EnbD3DXSurface.Blit(Block(dst, 3, 1, 1), Block([40, 200], 2, 1, 1), 4));
        Assert.Equal(new byte[] { 73, 120, 167 }, dst);
    }

    [Fact]
    public void AVolumeResamplesItsSlices()
    {
        // 008E964F: depth 4 -> 3 with the 1 -> 1 x and y taps of weight 1 gives the 4 -> 3 row of the surface case.
        var dst = new byte[3];
        Assert.Equal(0, EnbD3DXSurface.Blit(Block(dst, 1, 1, 3), Block([0, 40, 120, 200], 1, 1, 4), 4));
        Assert.Equal(new byte[] { 29, 80, 160 }, dst);
    }
}
