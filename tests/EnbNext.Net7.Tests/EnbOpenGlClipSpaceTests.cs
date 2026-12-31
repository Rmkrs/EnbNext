using System.Globalization;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Where a vertex lands. D3D8's own rule gives the expected pixel, depth and winding; GL's rule (viewport, depth range,
/// sample at the pixel's half, front face) is applied to what the adapter sends. Row numbers are D3D's, the first the top one. On
/// the fake GL context: EnbOpenGlRealDriverTests runs the GLSL itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlClipSpaceTests
{
    private const int WindowWidth = 640, WindowHeight = 480;
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    private static int[] LastViewport()
        => [.. Calls.FindLast(c => c.StartsWith("Viewport ", StringComparison.Ordinal))![9..].Split(' ').Select(s => int.Parse(s, CultureInfo.InvariantCulture))];

    private static (float Near, float Far) LastDepthRange()
    {
        var call = Calls.FindLast(c => c.StartsWith("DepthRange ", StringComparison.Ordinal));
        if (call is null) return (0f, 1f);
        var parts = call[11..].Split(' ');
        return (float.Parse(parts[0]), float.Parse(parts[1]));
    }

    // Draws once so that uClip is sent, and gives the D3D pixel coordinates (a pixel's centre is a whole number) and the depth
    // GL's rasterizer has for a D3D clip position.
    private static Vector3 Rasterized(EnbOpenGlDX8Device device, Vector4 clip, int? textureRows = null)
    {
        device.SetStreamSource(0, device.CreateVertexBuffer(64, 0, 0x152, 0), 32);
        device.SetIndices(device.CreateIndexBuffer(6, 0, 101, 0), 0);
        device.SetVertexShader(0x152);
        device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
        var gl = EnbOpenGlDX8Device.ClipPosition(clip, EnbOpenGlDX8DeviceTests.Vectors[EnbOpenGlDX8DeviceTests.ClipLocation]);
        var view = LastViewport();
        var (near, far) = LastDepthRange();
        float x = view[0] + (gl.X / gl.W + 1f) * 0.5f * view[2], y = view[1] + (gl.Y / gl.W + 1f) * 0.5f * view[3];
        float z = near + (gl.Z / gl.W + 1f) * 0.5f * (far - near);
        // GL samples pixel n at n + 0.5. A texture's GL row is its D3D row; the window's rows count from the bottom.
        // On the window a vertex lies 1/256 pixel higher, so that a centre on a top edge is inside and one on a bottom edge is not.
        return new Vector3(x - 0.5f, textureRows is null ? WindowHeight - 1 - (y - 0.5f) + 1f / 256f : y - 0.5f, z);
    }

    // D3D8: x = X + (cx / w + 1) * Width / 2, y = Y + (1 - cy / w) * Height / 2, z = MinZ + cz / w * (MaxZ - MinZ).
    private static Vector3 Expected(in EnbDX8Viewport v, Vector4 c)
        => new(v.X + (c.X / c.W + 1f) * 0.5f * v.Width, v.Y + (1f - c.Y / c.W) * 0.5f * v.Height, v.MinZ + c.Z / c.W * (v.MaxZ - v.MinZ));

    private static void Close(Vector3 expected, Vector3 actual)
        => Assert.True((expected - actual).Length() < 0.0005f, $"expected {expected}, got {actual}");

    private static void Window(EnbOpenGlDX8Device device)
        => device.Reset(new EnbDX8PresentParameters { BackBufferWidth = WindowWidth, BackBufferHeight = WindowHeight });

    public static TheoryData<float, float, float, float> Positions => new()
    {
        { 0f, 0f, 0f, 1f }, { -1f, 1f, 0f, 1f }, { 1f, -1f, 1f, 1f }, { 0.5f, 0.25f, 0.75f, 2f }, { -3f, 2f, 5f, 8f },
    };

    [Theory]
    [MemberData(nameof(Positions))]
    public void A_vertex_lands_where_D3D8_puts_it(float x, float y, float z, float w)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var clip = new Vector4(x, y, z, w);
            Window(device);
            var whole = new EnbDX8Viewport { Width = WindowWidth, Height = WindowHeight, MaxZ = 1f };
            device.SetViewport(whole);
            Close(Expected(whole, clip), Rasterized(device, clip));
            var part = new EnbDX8Viewport { X = 32, Y = 16, Width = 128, Height = 64, MinZ = 0.25f, MaxZ = 0.5f };
            device.SetViewport(part);
            Close(Expected(part, clip), Rasterized(device, clip));

            Assert.Equal(0, device.CreateTexture(128, 256, 1, 1, 21, 0, out var texture));
            device.SetRenderTarget(texture!.GetSurfaceLevel(0), null);
            Close(Expected(new EnbDX8Viewport { Width = 128, Height = 256, MaxZ = 1f }, clip), Rasterized(device, clip, 256));
            var corner = new EnbDX8Viewport { X = 8, Y = 4, Width = 32, Height = 16, MaxZ = 1f };
            device.SetViewport(corner);
            Close(Expected(corner, clip), Rasterized(device, clip, 256));

            // Back on the window the viewport is the whole of it.
            device.SetRenderTarget(device.GetBackBuffer(0, 0)!, null);
            Close(Expected(whole, clip), Rasterized(device, clip));
        });

    /// <summary>Update_Bias 0096FDF0 moves retail's 2D vertices by half a pixel for D3D8's centres: with it the corner of a pixel
    /// of the screen is half a pixel before that pixel's centre, so a texel covers a pixel exactly.</summary>
    [Fact]
    public void Retails_biased_2d_vertices_put_texels_on_pixels()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Window(device);
            device.SetViewport(new EnbDX8Viewport { Width = WindowWidth, Height = WindowHeight, MaxZ = 1f });
            // 0096FD40 and 0096FDF0 for the screen (0, 0, 640, 480): scale 2 / w and -2 / h, offsets -1 and 1, the bias -1 / w and 1 / h.
            float X(float x) => x * (2f / WindowWidth) + (-0.5f / (WindowWidth * 0.5f) - 1f);
            float Y(float y) => y * (-2f / WindowHeight) + (-0.5f / (WindowHeight * -0.5f) + 1f);
            Close(new Vector3(9.5f, 19.5f, 0f), Rasterized(device, new Vector4(X(10f), Y(20f), 0f, 1f)));
        });

    /// <summary>D3DCULL_CW (2) drops what is clockwise on the screen, D3DCULL_CCW (3) the other, on both kinds of target.</summary>
    [Theory]
    [InlineData(2u, false)]
    [InlineData(2u, true)]
    [InlineData(3u, false)]
    [InlineData(3u, true)]
    public void Culling_follows_the_winding_on_D3Ds_screen(uint cull, bool offscreen)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Window(device);
            device.SetViewport(new EnbDX8Viewport { Width = WindowWidth, Height = WindowHeight, MaxZ = 1f });
            if (offscreen)
            {
                Assert.Equal(0, device.CreateTexture(64, 64, 1, 1, 21, 0, out var texture));
                device.SetRenderTarget(texture!.GetSurfaceLevel(0), null);
            }
            device.SetRenderState(0x16, cull);
            // Clockwise as D3D's screen shows it: top left, top right, bottom left.
            Vector4[] triangle = [new(-0.5f, 0.5f, 0f, 1f), new(0.5f, 0.5f, 0f, 1f), new(-0.5f, -0.5f, 0f, 1f)];
            Rasterized(device, triangle[0]);
            var clip = EnbOpenGlDX8DeviceTests.Vectors[EnbOpenGlDX8DeviceTests.ClipLocation];
            var p = triangle.Select(v => EnbOpenGlDX8Device.ClipPosition(v, clip)).ToArray();
            // GL: a positive area in window coordinates (y up) is counter-clockwise.
            float area = (p[1].X - p[0].X) * (p[2].Y - p[0].Y) - (p[2].X - p[0].X) * (p[1].Y - p[0].Y);
            bool frontIsClockwise = Calls.FindLast(c => c.StartsWith("FrontFace", StringComparison.Ordinal)) == "FrontFace 900";
            bool front = area < 0f == frontIsClockwise;
            bool culled = Calls.FindLast(c => c.StartsWith("CullFace", StringComparison.Ordinal)) == (front ? "CullFace 404" : "CullFace 405");
            Assert.Equal(cull == 2, culled);
        });

    /// <summary>The pair of the icon pass 00497700: what a viewport smaller than the window draws, a copy of the same rect reads,
    /// row by row from the top.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(37, 1)]
    [InlineData(0, 2)]
    [InlineData(37, 2)]
    public void A_copy_reads_the_rows_its_viewport_drew(int top, int scale)
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            const int Height = 24;
            Window(device);
            if (scale == 2)
            {
                gl.BindFramebuffer(0x8D40, 5);
                gl.SupersamplingFramebuffer = 5;
            }
            device.SetViewport(new EnbDX8Viewport { X = 3, Y = (uint)top, Width = 16, Height = Height, MaxZ = 1f });
            var drawn = LastViewport();
            Assert.Equal((WindowHeight - top - Height) * scale, drawn[1]);
            var surface = device.CreateImageSurface(16, Height, 22)!;
            Calls.Clear();
            Assert.Equal(0, device.CopyRects(device.GetBackBuffer(0, 0)!, new EnbD3DXRect(3, top, 19, top + Height), surface, 0, 0));
            var rows = Calls.Where(c => c.StartsWith("ReadPixels", StringComparison.Ordinal))
                .Select(c => c.Split(' ')).Select(c => (X: int.Parse(c[1]), Y: int.Parse(c[2]), High: int.Parse(c[4]))).ToArray();
            Assert.Equal((drawn[0], drawn[1], Height * scale), Assert.Single(rows));
            Assert.Equal((byte)(drawn[1] + (Height - 1) * scale + scale - 1), surface.LockRect(null, 0, out _).Span[1]); // the viewport's top row first
            var desc = device.GetBackBuffer(0, 0)!.GetDesc();
            Assert.Equal((WindowWidth, WindowHeight), (desc.Width, desc.Height));
        });

    [Fact]
    public void A_texture_target_is_copied_with_its_rows_as_they_are()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Window(device);
            Assert.Equal(0, device.CreateTexture(32, 32, 1, 1, 21, 0, out var texture));
            var surface = device.CreateImageSurface(1, 2, 21)!;
            Assert.Equal(0, device.CopyRects(texture!.GetSurfaceLevel(0), new EnbD3DXRect(4, 9, 5, 11), surface, 0, 0));
            // The fake framebuffer's pixel is R = x, G = GL's row, B = x + row, A = 7.
            Assert.Equal(new byte[] { 13, 9, 4, 7, 14, 10, 4, 7 }, surface.LockRect(null, 0, out _).ToArray());
        });

    [Fact]
    public void The_programs_end_with_the_clip_step()
    {
        const string Step = "vec4 d3dClip(vec4 p){ return vec4(p.x + p.w * uClip.x, (p.y - p.w * uClip.y) * uClip.z, 2.0 * p.z - p.w, p.w); }";
        Assert.Contains(Step, EnbOpenGlDX8Program.ClipGlsl);
        var shader = EnbOpenGlVs11Shader.Translate([0x20000000, 0x40030000, 0xFFFFFFFF],
            System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>([0xFFFE0101, 0x00000001, 0xC00F0000, 0x90E40000, 0x0000FFFF]).ToArray());
        string source = shader.VertexSource(true);
        Assert.Contains(Step, source);
        Assert.Contains("gl_Position = d3dClip(oPos);", source);
    }
}
