using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What a shader samples from an uploaded level is the colour D3D8 has in its bytes, and an upload makes no array. The
/// sampled colour is computed here from the bytes GL was given, their format and type, and the texture's swizzle, by the
/// rules of the GL specification; no real driver was used.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbTextureUploadTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    // The value of a swizzle parameter as the last TexParameteri call set it, else GL's default.
    private static int Swizzle(int channel)
    {
        string head = $"TexParameteri {0x8E42 + channel:X} ";
        var call = Calls.FindLast(c => c.StartsWith(head, StringComparison.Ordinal));
        return call is null ? 0x1903 + channel : Convert.ToInt32(call[head.Length..], 16);
    }

    // The texel GL has at an index of the last image, then the swizzle, as R, G, B, A of 0..255.
    private static byte[] Sampled(int index)
    {
        var (_, format, type) = EnbOpenGlDX8DeviceTests.LastImage;
        var p = EnbOpenGlDX8DeviceTests.LastPixels;
        static int X(int v, int bits) => (int)Math.Round((v & ((1 << bits) - 1)) * 255.0 / ((1 << bits) - 1));
        int word = type == 0x1401 ? 0 : p[index * 2] | p[index * 2 + 1] << 8;
        int[] texel = (format, type) switch
        {
            (0x1908, 0x1401) => [p[index * 4], p[index * 4 + 1], p[index * 4 + 2], p[index * 4 + 3]],
            (0x1907, 0x1401) => [p[index * 3], p[index * 3 + 1], p[index * 3 + 2], 255],
            (0x1903, 0x1401) => [p[index], 0, 0, 255],
            (0x8227, 0x1401) => [p[index * 2], p[index * 2 + 1], 0, 255],
            (0x1907, 0x8363) => [X(word >> 11, 5), X(word >> 5, 6), X(word, 5), 255],
            (0x1908, 0x8033) => [X(word >> 12, 4), X(word >> 8, 4), X(word >> 4, 4), X(word, 4)],
            (0x1908, 0x8034) => [X(word >> 11, 5), X(word >> 6, 5), X(word >> 1, 5), X(word, 1)],
            _ => throw new InvalidOperationException($"{format:X} {type:X}"),
        };
        return [.. Enumerable.Range(0, 4).Select(c => Swizzle(c) switch { 0 => (byte)0, 1 => (byte)255, var s => (byte)texel[s - 0x1903] })];
    }

    public static TheoryData<uint, byte[], byte[]> Pixels => new()
    {
        // The format, a pixel's bytes in D3D order, its R, G, B, A.
        { EnbOpenGlDX8Texture.A8R8G8B8, [10, 20, 30, 40], [30, 20, 10, 40] },
        { EnbOpenGlDX8Texture.X8R8G8B8, [10, 20, 30, 40], [30, 20, 10, 255] },
        { EnbOpenGlDX8Texture.L8, [77], [77, 77, 77, 255] },
        { EnbOpenGlDX8Texture.A8L8, [77, 33], [77, 77, 77, 33] },
        { EnbOpenGlDX8Texture.R5G6B5, [0x1F, 0x04], [0, 130, 255, 255] },
        { EnbOpenGlDX8Texture.A4R4G4B4, [0x21, 0x43], [51, 34, 17, 68] },
        { EnbOpenGlDX8Texture.A1R5G5B5, [0x1F, 0x80], [0, 0, 255, 255] },
        { EnbOpenGlDX8Texture.A1R5G5B5, [0xE0, 0x7F], [255, 255, 0, 0] },
        { EnbOpenGlDX8Texture.X1R5G5B5, [0x00, 0x7C], [255, 0, 0, 255] },
        { EnbOpenGlDX8Texture.A8, [77], [0, 0, 0, 77] },
    };

    [Theory]
    [MemberData(nameof(Pixels))]
    public void The_sampled_colour_is_D3Ds(uint format, byte[] pixel, byte[] colour)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0, device.CreateTexture(3, 2, 1, 0, format, 1, out var texture));
            var bits = texture!.LockRect(0, out int pitch).Span;
            pixel.CopyTo(bits[(pitch + 2 * pixel.Length)..]); // the last pixel of the second row
            texture.UnlockRect(0);
            Assert.Equal(colour, Sampled(5));
            // The alignment is GL's default again after a tight upload.
            var stores = Calls.Where(c => c.StartsWith("PixelStorei", StringComparison.Ordinal)).ToArray();
            Assert.True(stores.Length == 0 || stores is ["PixelStorei CF5 1", "PixelStorei CF5 4"]);

            Calls.Clear();
            Assert.Equal(0, device.CreateCubeTexture(4, 1, 0, format, 1, out var cube));
            Assert.Equal(0, cube!.GetCubeMapSurface(0, 0, out var face));
            pixel.CopyTo(face!.LockRect(null, 0, out _).Span);
            face.UnlockRect();
            Assert.Equal(colour, Sampled(0));
        });

    [Fact]
    public void An_upload_allocates_nothing()
    {
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
        var device = new EnbOpenGlDX8Device(gl, 10, 11, 12);
        foreach (uint format in new[] { 21u, 22u, 23u, 24u, 25u, 26u, 28u, 50u, 51u, EnbOpenGlDX8Texture.Dxt1 })
        {
            Assert.Equal(0, device.CreateTexture(16, 16, 1, 0, format, 1, out var texture));
            texture!.UnlockRect(0);
            EnbAllocations.None(10, () => texture.UnlockRect(0));
        }
    }
}
