using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>CopyRects from the back buffer, as the icon pass 00497700 calls it: B, G, R, X, the top row first.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBackBufferCopyTests
{
    private const int InvalidCall = unchecked((int)0x8876086C);
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void The_rect_is_read_top_row_first_in_the_display_format()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var back = device.GetBackBuffer(0, 0)!;
            var surface = device.CreateImageSurface(4, 4, 22)!;
            Calls.Clear();
            Assert.Equal(0, device.CopyRects(back, new EnbD3DXRect(1, 0, 3, 2), surface, 2, 1));
            Assert.Equal(["BindFramebuffer 8CA8 0", "ReadPixels 1 0 2 2 1908 1401", "BindFramebuffer 8CA8 0"], Calls);
            var bits = surface.LockRect(null, 0, out int pitch).Span;
            // Rows 1 and 2 at column 2: the framebuffer's rows 1 and 0.
            Assert.Equal(new byte[] { 2, 1, 1, 255, 3, 1, 2, 255 }, bits.Slice(pitch + 8, 8).ToArray());
            Assert.Equal(new byte[] { 1, 0, 1, 255, 2, 0, 2, 255 }, bits.Slice(2 * pitch + 8, 8).ToArray());
            Assert.Equal(new byte[16], bits[..16].ToArray());
        });

    [Fact]
    public void The_kept_framebuffer_is_read_while_a_texture_is_the_target()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            gl.BindFramebuffer(0x8D40, 9);
            Assert.Equal(0, device.CreateTexture(8, 8, 1, EnbOpenGlDX8Texture.UsageRenderTarget, 21, 0, out var texture));
            device.SetRenderTarget(texture!.GetSurfaceLevel(0), null);
            int bound = gl.DrawFramebuffer;
            Calls.Clear();
            Assert.Equal(0, device.CopyRects(device.GetBackBuffer(0, 0)!, new EnbD3DXRect(0, 0, 1, 1), device.CreateImageSurface(1, 1, 22)!, 0, 0));
            Assert.Equal(["BindFramebuffer 8CA8 9", "ReadPixels 0 0 1 1 1908 1401", $"BindFramebuffer 8CA8 {bound}"], Calls);
            Assert.Equal(bound, gl.DrawFramebuffer);
        });

    [Fact]
    public void A_supersampled_pixel_is_the_mean_of_its_samples()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            gl.BindFramebuffer(0x8D40, 5);
            gl.SupersamplingFramebuffer = 5;
            var surface = device.CreateImageSurface(1, 1, 22)!;
            Calls.Clear();
            Assert.Equal(0, device.CopyRects(device.GetBackBuffer(0, 0)!, new EnbD3DXRect(2, 3, 3, 4), surface, 0, 0));
            Assert.Contains("ReadPixels 4 6 2 2 1908 1401", Calls);
            // R 4, 5 -> 4.5, G 6, 7 -> 6.5, B 10, 11, 11, 12 -> 11, the halves up.
            Assert.Equal(new byte[] { 11, 7, 5, 255 }, surface.LockRect(null, 0, out _).ToArray());
        });

    /// <summary>All of a large one is read in a few pieces, not row by row, for the card is waited for each time; each pixel is that of its place.</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    public void A_large_one_is_read_in_pieces(int scale, int pieces)
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            const int Width = 1000, Height = 1300;
            if (scale == 2)
            {
                gl.BindFramebuffer(0x8D40, 5);
                gl.SupersamplingFramebuffer = 5;
            }

            var surface = device.CreateImageSurface(Width, Height, 22)!;
            Calls.Clear();
            Assert.Equal(0, device.CopyRects(device.GetBackBuffer(0, 0)!, new EnbD3DXRect(2, 1, 2 + Width, 1 + Height), surface, 0, 0));
            Assert.Equal(pieces, Calls.Count(c => c.StartsWith("ReadPixels", StringComparison.Ordinal)));
            int lowest = int.Parse(Calls.Last(c => c.StartsWith("ReadPixels", StringComparison.Ordinal)).Split((char)32)[2]) / scale; // the upper ones come first
            var bits = surface.LockRect(null, 0, out int pitch).Span;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    // The made-up framebuffer has R = x, G = row, B = both, each as a byte; the mean of two that follow each other is the upper one.
                    int row = lowest + Height - 1 - y;
                    byte Mean(int first) => scale == 1 ? (byte)first : (byte)(((byte)first + (byte)(first + 1)) * 2 + 2 >> 2);
                    Assert.True(bits[y * pitch + x * 4 + 2] == Mean((2 + x) * scale) && bits[y * pitch + x * 4 + 1] == Mean(row * scale), $"{x}, {y}");
                }

            GC.KeepAlive(surface); // the memory goes with it
        });

    [Fact]
    public void Another_format_is_refused()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Calls.Clear();
            Assert.Equal(InvalidCall, device.CopyRects(device.GetBackBuffer(0, 0)!, new EnbD3DXRect(0, 0, 1, 1), device.CreateImageSurface(1, 1, 21)!, 0, 0));
            Assert.Empty(Calls);
        });
}
