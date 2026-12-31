namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX linear surface filter 008EB8C3 and its weight table 008EB7F2 on L8 surfaces: with weights of 0.5 / 1
/// the result is the mean of the taps, which the L8 codec writes back exactly when it is whole.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbD3DXLinearFilterTests
{
    private static EnbD3DXPixelBlock Surface(byte[] bits, int width, int height) => new()
    {
        Bits = bits,
        Format = 0x32,
        Pitch = width,
        SlicePitch = width * height,
        Right = width,
        Bottom = height,
        Back = 1,
    };

    private static readonly byte[] Grid =
    [
        0, 4, 8, 12,
        16, 40, 80, 100,
        120, 8, 200, 52,
        60, 20, 24, 248,
    ];

    [Fact]
    public void AFourByFourHalvesThroughTheWrappedTaps()
    {
        var dst = new byte[4];
        Assert.Equal(0, EnbD3DXSurface.Blit(Surface(dst, 2, 2), Surface(Grid, 4, 4), 3));
        Assert.Equal(new byte[] { 80, 14, 72, 82 }, dst);
    }

    [Fact]
    public void TheMirrorBitsClampTheTapsInstead()
    {
        var dst = new byte[4];
        Assert.Equal(0, EnbD3DXSurface.Blit(Surface(dst, 2, 2), Surface(Grid, 4, 4), 3 | 0x30000));
        Assert.Equal(new byte[] { 0, 6, 68, 82 }, dst);
    }

    [Fact]
    public void AnUpsampleSwapsTheHeldRows()
    {
        // y taps (1, 0) w 0.5, (0, 1) w 1, (0, 1) w 0.5, (1, 0) w 1: the second row finds its first source row in B.
        var dst = new byte[4];
        Assert.Equal(0, EnbD3DXSurface.Blit(Surface(dst, 1, 4), Surface([40, 80], 1, 2), 3));
        Assert.Equal(new byte[] { 60, 40, 60, 80 }, dst);
    }
}
