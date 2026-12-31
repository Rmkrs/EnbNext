using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Host.Sdl;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The GL adapter on the graphics card: every program it makes compiles and links, and small scenes are drawn and read
/// back. What a pixel must be is written here from D3D8's rules (pixel centres on whole coordinates, a rect covering its left and
/// top edge, z 0..1, the blend, fog, stencil and texture stage formulas); the adapter's C# copies of its GLSL are held against
/// the same pixels.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbOpenGlRealDriverTests(EnbRealDriver driver, ITestOutputHelper output)
{
    private const uint Red = 0xFFFF0000, Green = 0xFF00FF00, Blue = 0xFF0000FF, White = 0xFFFFFFFF, Black = 0;

    [RealDriverFact]
    public void The_fixed_function_program_links_on_the_driver()
    {
        driver.Run(_ => { });
        output.WriteLine(driver.Description);
        Assert.Contains("OpenGL ES 3", driver.Description, StringComparison.Ordinal);
    }

    [RealDriverFact]
    public void The_card_asked_for_is_the_one_that_runs()
        => driver.OnWindow(window =>
        {
            var running = WindowsGraphicsAdapters.List().Single(a => a.Luid == window.AdapterLuid);
            if (EnbRealDriver.AskedFor is { } asked) Assert.Equal(asked.Key, running.Key);
            // What the driver says of itself, not only what was asked of it.
            string renderer = window.ContextDescription.Split("; ").Single(p => p.StartsWith("GL renderer=", StringComparison.Ordinal));
            Assert.Contains(running.Name.Split(' ')[0], renderer, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"0x{running.Device:X8}", renderer, StringComparison.OrdinalIgnoreCase);
        });

    private static byte[] Assemble(byte[] text)
    {
        var shader = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        int hr = EnbD3DXAssemble.AssembleShader(EnbOpenGlSystemModules.Instance, text, text.Length, 0, null, shader, errors);
        Assert.True(hr == 0, errors.Value is { } e ? Encoding.Latin1.GetString(e.GetBufferPointer()!) : $"{hr:X8}");
        return shader.Value!.GetBufferPointer()!;
    }

    /// <summary>The displacement of the land, 00B71650.</summary>
    [InstalledRealDriverFact]
    public void The_vertex_shader_of_the_client_links_and_draws()
    {
        driver.Run(s =>
        {
            uint handle = s.Device.CreateVertexShader(EnbLandDisplacement.ShaderDeclaration, Assemble(EnbLandDisplacement.ShaderText), 0);
            s.CheckErrors("the program");
            s.Device.SetVertexShader(handle);
            s.DrawBytes(new byte[3 * 128], 3, [0, 1, 2], 4, 1);
            s.Device.DeleteVertexShader(handle);
        });
    }

    // ---- position, orientation, pixel centres

    private static void Corners(EnbRealScene s, int w, int h)
    {
        s.Rect(0, 0, 8, 8, 0.5f, Red);
        s.Rect(w - 8, 0, w, 8, 0.5f, Green);
        s.Rect(0, h - 8, 8, h, 0.5f, Blue);
        s.Rect(w - 8, h - 8, w, h, 0.5f, White);
    }

    private static void AreCorners(Picture p, string what)
    {
        p.OnlyRect(0, 0, 8, 8, Red, Black, what + ", top left");
        p.OnlyRect(p.Width - 8, 0, p.Width, 8, Green, Black, what + ", top right");
        p.OnlyRect(0, p.Height - 8, 8, p.Height, Blue, Black, what + ", bottom left");
        p.OnlyRect(p.Width - 8, p.Height - 8, p.Width, p.Height, White, Black, what + ", bottom right");
    }

    [RealDriverFact]
    public void The_first_row_is_the_top_one_on_the_window_and_on_a_texture()
        => driver.Run(s =>
        {
            Corners(s, s.Width, s.Height);
            AreCorners(s.Window(), "the window");

            var texture = s.BindTarget(64, 48);
            Corners(s, 64, 48);
            AreCorners(s.Copy(texture.GetSurfaceLevel(0), 0, 0, 64, 48, EnbOpenGlDX8Texture.A8R8G8B8), "the texture, copied");
            s.BindWindow();
            s.Device.Clear(1, 0, 1f, 0);
            s.ShowTexture(texture);
            // D3D8: a texel's centre meets the pixel's when the rect starts half a pixel before it.
            s.Rect(99.5f, 99.5f, 163.5f, 147.5f, 0.5f);
            var window = s.Window();
            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 64; x++)
                    window.Is(x < 8 && y < 8 ? Red : x >= 56 && y < 8 ? Green : x < 8 && y >= 40 ? Blue : x >= 56 && y >= 40 ? White : Black, 100 + x, 100 + y, "the texture, drawn");
        });

    // The first whole coordinate at or after an edge: D3D8 covers a pixel whose centre lies on a left or top edge.
    private static int First(float edge) => (int)MathF.Ceiling(edge);

    [RealDriverTheory]
    [InlineData(10f, 20f, 30f, 40f)]
    [InlineData(9.5f, 19.5f, 29.5f, 39.5f)]
    [InlineData(10.25f, 20.25f, 30.25f, 40.25f)]
    [InlineData(10.75f, 20.625f, 30.75f, 40.125f)]
    public void A_pixels_centre_is_its_whole_coordinate(float x0, float y0, float x1, float y1)
        => driver.Run(s =>
        {
            foreach (bool target in new[] { false, true })
                foreach (bool transformed in new[] { false, true })
                {
                    var texture = target ? s.BindTarget(64, 64) : null;
                    if (transformed) s.TransformedRect(x0, y0, x1, y1, 0.5f, Red, rhw: 0.25f); else s.Rect(x0, y0, x1, y1, 0.5f, Red);
                    string what = $"{(target ? "texture" : "window")}, {(transformed ? "XYZRHW" : "XYZ")}";
                    var picture = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 64, 64, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
                    picture.OnlyRect(First(x0), First(y0), First(x1), First(y1), Red, Black, what);

                    // The C# copies: the corner's place in GL's window, where a sample lies on a half.
                    var view = s.Pixel()[4];
                    var size = target ? (W: 64f, H: 64f) : (W: s.Width, H: s.Height);
                    (float X, float Y) Place(float x, float y)
                    {
                        var d3d = transformed ? EnbOpenGlDX8Device.TransformedPosition(new Vector4(x, y, 0.5f, 0.25f), view)
                            : new Vector4(2f * x / size.W - 1f, 1f - 2f * y / size.H, 0.5f, 1f);
                        var clip = EnbOpenGlDX8Device.ClipPosition(d3d, s.Device.ClipVector);
                        float up = (clip.Y / clip.W + 1f) * 0.5f * size.H;
                        return ((clip.X / clip.W + 1f) * 0.5f * size.W, target ? up : size.H - up);
                    }
                    var a = Place(x0, y0);
                    var b = Place(x1, y1);
                    // A sample at i + 0.5; the rounding hides what the float product leaves.
                    static int Covered(float edge) => (int)MathF.Ceiling(MathF.Round(edge * 1024f) / 1024f - 0.5f);
                    Assert.Equal((First(x0), First(y0), First(x1), First(y1)), (Covered(a.X), Covered(a.Y), Covered(b.X), Covered(b.Y)));

                    if (target) s.BindWindow();
                    s.Device.Clear(1, 0, 1f, 0);
                    texture?.Release();
                }
        });

    [RealDriverFact]
    public void A_viewport_places_the_picture_from_the_top_left()
        => driver.Run(s =>
        {
            s.Device.SetViewport(new EnbDX8Viewport { X = 40, Y = 60, Width = 100, Height = 50, MaxZ = 1f });
            s.Target = (100, 50);
            s.Rect(0, 0, 10, 5, 0.5f, Red);
            s.Rect(90, 45, 100, 50, 0.5f, Blue);
            var p = s.Window();
            p.OnlyRect(40, 60, 50, 65, Red, Black, "the first corner");
            p.OnlyRect(130, 105, 140, 110, Blue, Black, "the last corner");
        });

    [RealDriverFact]
    public void World_view_and_projection_multiply_as_D3D8s_row_vectors()
        => driver.Run(s =>
        {
            var world = Matrix4x4.CreateRotationZ(0.3f) * Matrix4x4.CreateTranslation(1f, 0.5f, 2f);
            var view = Matrix4x4.CreateRotationY(0.2f) * Matrix4x4.CreateTranslation(-0.5f, 0.25f, 8f);
            // D3DXMatrixPerspectiveLH(1.6, 1.2, 1, 100).
            var projection = new Matrix4x4(2f / 1.6f, 0, 0, 0, 0, 2f / 1.2f, 0, 0, 0, 0, 100f / 99f, 1f, 0, 0, -100f / 99f, 0);
            s.Device.SetTransform(EnbOpenGlDX8Device.WorldTransform, world);
            s.Device.SetTransform(EnbOpenGlDX8Device.ViewTransform, view);
            s.Device.SetTransform(EnbOpenGlDX8Device.ProjectionTransform, projection);
            foreach (var at in new[] { new Vector3(0, 0, 0), new Vector3(2f, 1f, 1f), new Vector3(-1.5f, -1f, 3f) })
            {
                const float R = 0.15f;
                s.Device.Clear(3, 0, 1f, 0);
                s.Quad(EnbRealScene.Plain, new(at.X - R, at.Y + R, at.Z, Red), new(at.X + R, at.Y + R, at.Z, Red), new(at.X - R, at.Y - R, at.Z, Red), new(at.X + R, at.Y - R, at.Z, Red));
                var clip = Vector4.Transform(Vector4.Transform(Vector4.Transform(new Vector4(at, 1f), world), view), projection);
                int x = (int)MathF.Round((clip.X / clip.W + 1f) * 0.5f * s.Width), y = (int)MathF.Round((1f - clip.Y / clip.W) * 0.5f * s.Height);
                var p = s.Window();
                p.Is(Red, x, y, $"the middle of {at}");
                // The middle of what was drawn is the middle of the quad, but for the perspective of its own size.
                float sumX = 0, sumY = 0; int n = 0;
                for (int j = 0; j < s.Height; j++)
                    for (int i = 0; i < s.Width; i++)
                        if (p[i, j] == Red) { sumX += i; sumY += j; n++; }
                Assert.InRange(sumX / n - x, -1.5f, 1.5f);
                Assert.InRange(sumY / n - y, -1.5f, 1.5f);
            }
        });

    [RealDriverFact]
    public void Lists_strips_fans_and_lines_start_at_their_index_and_base_vertex()
        => driver.Run(s =>
        {
            RealVertex junk = s.At(600, 400, 0.5f, Green);
            RealVertex[] v = [junk, junk, s.At(10, 10, 0.5f, Red), s.At(30, 10, 0.5f, Red), s.At(10, 30, 0.5f, Red), s.At(30, 30, 0.5f, Red),
                s.At(50, 10, 0.5f, Blue), s.At(70, 10, 0.5f, Blue), s.At(70, 30, 0.5f, Blue), s.At(50, 30, 0.5f, Blue),
                s.At(10, 50, 0.5f, White), s.At(30, 50, 0.5f, White)];
            s.Draw(EnbRealScene.Plain, v, [9, 9, 0, 1, 2, 3], type: 5, primitives: 2, baseVertex: 2, start: 2);
            s.Draw(EnbRealScene.Plain, v, [0, 1, 2, 3], type: 6, primitives: 2, baseVertex: 6);
            s.Draw(EnbRealScene.Plain, v, [0, 1], type: 2, primitives: 1, baseVertex: 10);
            var p = s.Window();
            p.OnlyRect(10, 10, 30, 30, Red, Black, "the strip");
            p.OnlyRect(50, 10, 70, 30, Blue, Black, "the fan");
            p.Is(White, 20, 50, "the line");
            p.Is(Black, 20, 52, "beside the line");
        });

    [RealDriverTheory]
    [InlineData(0u)]
    [InlineData(0x2000u)] // DISCARD
    [InlineData(0x1000u)] // NOOVERWRITE
    public void A_dynamic_buffer_draws_what_its_last_lock_wrote(uint flags)
        => driver.Run(s =>
        {
            byte[] At(float x, uint color) => EnbRealScene.Pack(EnbRealScene.Plain, [s.At(x, 10, 0.5f, color), s.At(x + 10, 10, 0.5f, color), s.At(x, 20, 0.5f, color), s.At(x + 10, 20, 0.5f, color)]);
            var first = At(10, Red);
            var vb = s.Device.CreateVertexBuffer(first.Length * 2, 0x208, 0, 0);
            var ib = s.Device.CreateIndexBuffer(12, 0x208, 101, 0);
            MemoryMarshal.AsBytes<ushort>([0, 1, 2, 2, 1, 3]).CopyTo(ib.Lock(0, 0, 0));
            ib.Unlock();
            s.Device.SetVertexShader(EnbRealScene.Plain);
            s.Device.SetStreamSource(0, vb, first.Length / 4);
            first.CopyTo(vb.Lock(0, first.Length, 0x2000));
            vb.Unlock();
            s.Device.SetIndices(ib, 0);
            s.Device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
            At(40, Blue).CopyTo(vb.Lock(first.Length, first.Length, flags));
            vb.Unlock();
            s.Device.SetIndices(ib, 4);
            s.Device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
            s.CheckErrors("the draws");
            var p = s.Window();
            p.OnlyRect(10, 10, 20, 20, Red, Black, "the first range");
            p.OnlyRect(40, 10, 50, 20, Blue, Black, "the second range");
        });

    // ---- depth, clip planes, culling

    [RealDriverTheory]
    [InlineData(false, 0u)]
    [InlineData(true, 0x50u)]
    [InlineData(true, 0x47u)]
    [InlineData(true, 0x4Bu)]
    [InlineData(true, 0x4Du)]
    public void The_nearer_pixel_wins_and_z_is_cut_at_0_and_1(bool target, uint depthFormat)
        => driver.Run(s =>
        {
            IEnbDX8Texture? texture = target ? s.BindTarget(256, 64, depthFormat: depthFormat) : null;
            s.Rect(0, 0, 20, 20, 0.7f, Blue);
            s.Rect(10, 0, 30, 20, 0.3f, Red);
            s.Rect(40, 0, 60, 20, 0.3f, Red);
            s.Rect(50, 0, 70, 20, 0.7f, Blue);
            // z runs from -0.5 at x 100 to 1.5 at x 200.
            s.Quad(EnbRealScene.Plain, s.At(100, 0, -0.5f, Green), s.At(200, 0, 1.5f, Green), s.At(100, 20, -0.5f, Green), s.At(200, 20, 1.5f, Green));
            var p = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 256, 64, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
            p.Is(Red, 15, 10, "the near one drawn last");
            p.Is(Red, 55, 10, "the near one drawn first");
            p.Is(Blue, 5, 10, "the far one alone");
            p.Is(Black, 123, 10, "before the near plane");
            p.Is(Green, 127, 10, "behind the near plane");
            p.Is(Green, 173, 10, "before the far plane");
            p.Is(Black, 177, 10, "behind the far plane");
        });

    [RealDriverFact]
    public void The_depth_buffer_holds_D3D8s_z_through_MinZ_and_MaxZ()
        => driver.Run(s =>
        {
            var view = new EnbDX8Viewport { Width = (uint)s.Width, Height = (uint)s.Height, MinZ = 0.5f, MaxZ = 0.9f };
            s.Device.SetViewport(view);
            s.Rect(0, 0, 40, 10, 0.25f, Black); // 0.5 + 0.25 * 0.4 = 0.6
            s.Device.SetViewport(view with { MinZ = 0f, MaxZ = 1f });
            s.Rect(0, 10, 40, 20, 0.6f, Black);
            s.Rect(0, 0, 10, 20, 0.5999f, Red);
            s.Rect(10, 0, 20, 20, 0.6001f, Red);
            s.State(0x17, 5); // GREATER
            s.Rect(20, 0, 30, 20, 0.5999f, Red);
            s.Rect(30, 0, 40, 20, 0.6001f, Red);
            var p = s.Window();
            foreach (int y in new[] { 5, 15 })
            {
                p.Is(Red, 5, y, "nearer, LESSEQUAL");
                p.Is(0u, 15, y, "farther, LESSEQUAL");
                p.Is(0u, 25, y, "nearer, GREATER");
                p.Is(Red, 35, y, "farther, GREATER");
            }
        });

    [RealDriverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Culling_goes_by_the_order_on_the_screen(bool target)
        => driver.Run(s =>
        {
            var texture = target ? s.BindTarget(64, 64) : null;
            // On the screen, y down: right, then down and left, is clockwise.
            void Triangle(float x, float y, bool clockwise)
            {
                RealVertex[] v = [s.At(x, y, 0.5f, Red), s.At(x + 10, y, 0.5f, Red), s.At(x, y + 10, 0.5f, Red)];
                s.Draw(EnbRealScene.Plain, v, clockwise ? [0, 1, 2] : [0, 2, 1]);
            }
            for (uint mode = 1; mode <= 3; mode++) // NONE, CW, CCW
            {
                s.State(0x16, mode);
                Triangle(0, mode * 12, true);
                Triangle(20, mode * 12, false);
            }
            var p = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 64, 64, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
            p.Is(Red, 2, 14, "NONE, clockwise");
            p.Is(Red, 22, 14, "NONE, counter-clockwise");
            p.Is(Black, 2, 26, "D3DCULL_CW, clockwise");
            p.Is(Red, 22, 26, "D3DCULL_CW, counter-clockwise");
            p.Is(Red, 2, 38, "D3DCULL_CCW, clockwise");
            p.Is(Black, 22, 38, "D3DCULL_CCW, counter-clockwise");
        });

    /// <summary>D3D8: of coplanar pixels the one with the greater ZBIAS is in front, and a real distance beats the bias.</summary>
    [RealDriverTheory]
    [InlineData(false, 0u)]
    [InlineData(true, 0x50u)]
    [InlineData(true, 0x47u)]
    [InlineData(true, 0x4Bu)]
    [InlineData(true, 0x4Du)]
    public void Zbias_decides_between_coplanar_pixels_only(bool target, uint depthFormat)
        => driver.Run(s =>
        {
            var texture = target ? s.BindTarget(256, 64, depthFormat: depthFormat) : null;
            for (uint bias = 1; bias <= 16; bias++)
            {
                float x = (bias - 1) * 16;
                s.State(0x2F, bias);
                s.Rect(x, 0, x + 8, 30, 0.5f, Red);
                s.State(0x2F, bias - 1);
                s.Rect(x, 0, x + 8, 10, 0.5f, Blue);  // coplanar, a step less
                s.Rect(x, 10, x + 8, 20, 0.499f, Green); // really nearer
            }
            s.State(0x2F, 0);
            var p = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 256, 64, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
            for (int bias = 1; bias <= 16; bias++)
            {
                int x = (bias - 1) * 16 + 4;
                p.Is(Red, x, 5, $"bias {bias} over {bias - 1}");
                p.Is(Green, x, 15, $"0.001 nearer than bias {bias}");
            }
        });

    // ---- textures

    /// <summary>On the client's own kind of context: else the loader unpacks every texture, and nobody sees it but in the memory.</summary>
    [RealDriverFact]
    public void The_card_has_the_compressed_formats()
        => driver.Run(s =>
        {
            var d3d = s.Device.GetDirect3D();
            foreach (uint format in new[] { EnbOpenGlDX8Texture.Dxt1, EnbOpenGlDX8Texture.Dxt2, EnbOpenGlDX8Texture.Dxt3, EnbOpenGlDX8Texture.Dxt4, EnbOpenGlDX8Texture.Dxt5 })
                Assert.True(d3d.CheckDeviceFormat(0, 1, 22, 0, 3, format) && d3d.CheckDeviceFormat(0, 1, 22, 0, 5, format), $"0x{format:X}: {driver.Description}; {string.Join(' ', s.Gl.ContextInfo.Extensions)}");
        });

    public static TheoryData<uint, int, byte[], uint[]> Formats()
    {
        static byte[] H(params ushort[] t) => EnbRealScene.Halves(t);
        // The blocks: colours F800 and 001F, the texels of every row 0, 1, 2, 3.
        const byte Row = 0xE4;
        byte[] four = [0x00, 0xF8, 0x1F, 0x00, Row, Row, Row, Row], three = [0x1F, 0x00, 0x00, 0xF8, Row, Row, Row, Row];
        byte[] alpha4 = [0x50, 0xFA, 0x50, 0xFA, 0x50, 0xFA, 0x50, 0xFA]; // 0, 5, A, F
        // 255 and 0, the codes 0, 1, 2, 7 of every row: 12 bits 0b111_010_001_000.
        byte[] alpha8 = [0xFF, 0x00, 0x88, 0x8E, 0xE8, 0x88, 0x8E, 0xE8];
        uint[] Colors(params uint[] a) => [a[0] << 24 | 0xFF0000, a[1] << 24 | 0x0000FF, a[2] << 24 | 0xAA0055, a[3] << 24 | 0x5500AA];
        return new()
        {
            { EnbOpenGlDX8Texture.A8R8G8B8, 4, EnbRealScene.Words(0x80402010, 0xFFFF0000, 0x0000FF00, 0x100000FF), [0x80402010, 0xFFFF0000, 0x0000FF00, 0x100000FF] },
            { EnbOpenGlDX8Texture.X8R8G8B8, 4, EnbRealScene.Words(0x80402010, 0x00FF0000, 0x0000FF00, 0x000000FF), [0xFF402010, Red, Green, Blue] },
            { EnbOpenGlDX8Texture.L8, 4, [0x00, 0x40, 0x80, 0xFF], [0xFF000000, 0xFF404040, 0xFF808080, 0xFFFFFFFF] },
            { EnbOpenGlDX8Texture.A8L8, 4, [0x00, 0x40, 0x40, 0x80, 0x80, 0x00, 0xFF, 0xFF], [0x40000000, 0x80404040, 0x00808080, 0xFFFFFFFF] },
            { EnbOpenGlDX8Texture.R5G6B5, 4, H(0xF800, 0x07E0, 0x001F, 0x8410), [Red, Green, Blue, 0xFF848284] },
            { EnbOpenGlDX8Texture.X1R5G5B5, 4, H(0x7C00, 0x03E0, 0x801F, 0x4210), [Red, Green, Blue, 0xFF848484] },
            { EnbOpenGlDX8Texture.A1R5G5B5, 4, H(0xFC00, 0x03E0, 0x801F, 0x4210), [Red, 0x0000FF00, Blue, 0x00848484] },
            { EnbOpenGlDX8Texture.A4R4G4B4, 4, H(0xFF00, 0x00F0, 0xF00F, 0x8421), [Red, 0x0000FF00, Blue, 0x88442211] },
            { EnbOpenGlDX8Texture.A8, 4, [0x00, 0x40, 0x80, 0xFF], [0, 0x40000000, 0x80000000, 0xFF000000] },
            { EnbOpenGlDX8Texture.Dxt1, 4, four, Colors(255, 255, 255, 255) },
            { EnbOpenGlDX8Texture.Dxt1, 4, three, [Blue, Red, 0xFF800080, 0] },
            { EnbOpenGlDX8Texture.Dxt2, 4, [.. alpha4, .. four], Colors(0x00, 0x55, 0xAA, 0xFF) },
            { EnbOpenGlDX8Texture.Dxt3, 4, [.. alpha4, .. four], Colors(0x00, 0x55, 0xAA, 0xFF) },
            { EnbOpenGlDX8Texture.Dxt4, 4, [.. alpha8, .. four], Colors(255, 0, 219, 36) },
            { EnbOpenGlDX8Texture.Dxt5, 4, [.. alpha8, .. four], Colors(255, 0, 219, 36) },
            // Rows that are no multiple of 4 bytes.
            { EnbOpenGlDX8Texture.L8, 3, [0x40, 0x80, 0xFF], [0xFF404040, 0xFF808080, 0xFFFFFFFF] },
            { EnbOpenGlDX8Texture.A8L8, 1, [0x40, 0x80], [0x80404040] },
            { EnbOpenGlDX8Texture.R5G6B5, 3, H(0xF800, 0x07E0, 0x001F), [Red, Green, Blue] },
            { EnbOpenGlDX8Texture.A1R5G5B5, 3, H(0xFC00, 0x03E0, 0x801F), [Red, 0x0000FF00, Blue] },
            { EnbOpenGlDX8Texture.A8, 3, [0x40, 0x80, 0xFF], [0x40000000, 0x80000000, 0xFF000000] },
        };
    }

    /// <summary>Every format's texels, in a texture of two (for DXT: four) rows of which the second is turned round, so that a
    /// wrong pitch or row order shows; and on a cube's faces.</summary>
    [RealDriverTheory]
    [MemberData(nameof(Formats))]
    public void A_texel_of_each_format_reads_as_D3D8_reads_it(uint format, int width, byte[] row, uint[] expected)
        => driver.Run(s =>
        {
            bool compressed = EnbOpenGlDX8Texture.IsCompressed(format);
            int height = compressed ? 4 : 2, texel = row.Length / width;
            byte[] level = row;
            if (!compressed)
            {
                byte[] turned = new byte[row.Length];
                for (int x = 0; x < width; x++) row.AsSpan((width - 1 - x) * texel, texel).CopyTo(turned.AsSpan(x * texel));
                level = [.. row, .. turned];
            }
            uint At(int x, int y) => expected[y % 2 == 1 && !compressed ? width - 1 - x : x];
            s.ShowTexture(s.Texture(width, height, format, level));
            s.Rect(9.5f, 9.5f, 9.5f + width, 9.5f + height, 0.5f);
            var p = s.Window();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    p.Is(At(x, y), 10 + x, 10 + y, $"format 0x{format:X}, texel ({x}, {y})", 2);
            // The row on the face +Z of a cube of the row's width.
            if (width != 4) return;
            Assert.Equal(0, s.Device.CreateCubeTexture(4, 1, 0, format, 1, out var cube));
            for (uint face = 0; face < 6; face++)
            {
                Assert.Equal(0, cube!.GetCubeMapSurface(face, 0, out var surface));
                var bits = surface!.LockRect(null, 0, out _).Span;
                for (int at = 0; at < bits.Length; at += row.Length) row.CopyTo(bits[at..]);
                surface.UnlockRect();
                surface.Release();
            }
            s.ShowTexture(cube!);
            s.Device.SetTextureStageState(0, 11, 0x10000);
            for (int x = 0; x < 4; x++)
            {
                RealVertex V(float px, float py) => s.At(px, py, 0.5f) with { Normal = Direction(4, x / 2f - 0.75f, 0.25f) };
                s.Quad(EnbRealScene.Xyz | EnbRealScene.Normal, V(100 + x * 4, 0), V(104 + x * 4, 0), V(100 + x * 4, 4), V(104 + x * 4, 4));
            }
            p = s.Window();
            for (int x = 0; x < 4; x++) p.Is(expected[x], 102 + x * 4, 2, $"format 0x{format:X} on a cube, texel {x}", 2);
        });

    [RealDriverFact]
    public void A_target_without_alpha_reads_1()
        => driver.Run(s =>
        {
            var texture = s.BindTarget(8, 8, EnbOpenGlDX8Texture.X8R8G8B8);
            s.Rect(0, 0, 8, 8, 0.5f, 0x40204060);
            s.Copy(texture.GetSurfaceLevel(0), 0, 0, 8, 8, EnbOpenGlDX8Texture.X8R8G8B8).Is(0xFF204060, 4, 4, "copied");
            s.BindWindow();
            s.ShowTexture(texture);
            s.Rect(-0.5f, -0.5f, 7.5f, 7.5f, 0.5f);
            s.Window().Is(0xFF204060, 4, 4, "sampled");
        });

    /// <summary>MAXANISOTROPY is 2 in all of these scenes, as retail leaves it; it counts with the ANISOTROPIC filter only: a texel
    /// picked with POINT stays that texel in a rect squeezed to a quarter of its height.</summary>
    [RealDriverFact]
    public void Point_sampling_stays_point_sampling_when_squeezed()
        => driver.Run(s =>
        {
            uint[] texels = new uint[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) texels[y * 64 + x] = 0xFF000000 | (uint)(x * 4) << 16 | (uint)(y * 4) << 8 | (uint)((x ^ y) & 1) * 255;
            s.ShowTexture(s.Texture(64, 64, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(texels)));
            s.Rect(-0.5f, -0.5f, 63.5f, 15.5f, 0.5f);
            var p = s.Window();
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 64; x += 7)
                {
                    // v = (y + 0.5) / 16 is the edge of the texels 4y + 1 and 4y + 2: either, unmixed.
                    uint blue = p[x, y] & 0xFF, row = (p[x, y] >> 8 & 0xFF) / 4;
                    Assert.InRange(row, (uint)(4 * y + 1), (uint)(4 * y + 2));
                    Assert.Equal(((uint)x ^ row) & 1, blue / 255f);
                }
        });

    /// <summary>A DXT chain goes down through levels smaller than its blocks.</summary>
    [RealDriverFact]
    public void A_dxt_mip_chain()
        => driver.Run(s =>
        {
            static byte[] Blocks(ushort color, int count) => [.. Enumerable.Range(0, count).SelectMany(_ => new byte[] { (byte)color, (byte)(color >> 8), 0, 0, 0, 0, 0, 0 })];
            s.ShowTexture(s.Texture(8, 8, EnbOpenGlDX8Texture.Dxt1, Blocks(0xF800, 4), Blocks(0x07E0, 1), Blocks(0x001F, 1), Blocks(0xFFFF, 1)));
            s.Device.SetTextureStageState(0, 18, 1);
            uint[] colors = [Red, Green, Blue, White];
            for (int l = 0; l < 4; l++) s.Rect(20 * l + 0.5f, 0.5f, 20 * l + (8 >> l) + 0.5f, (8 >> l) + 0.5f, 0.5f);
            var p = s.Window();
            for (int l = 0; l < 4; l++) p.Is(colors[l], 20 * l + 1, 1, $"level {l}");
        });

    [RealDriverFact]
    public void The_mip_level_follows_the_size_and_the_filter()
        => driver.Run(s =>
        {
            uint[] colors = [Red, Green, Blue, White];
            var texture = s.Texture(8, 8, EnbOpenGlDX8Texture.A8R8G8B8,
                [.. Enumerable.Range(0, 4).Select(l => EnbRealScene.Words([.. Enumerable.Repeat(colors[l], (8 >> l) * (8 >> l))]))]);
            s.ShowTexture(texture);
            for (int filter = 0; filter <= 2; filter++)
            {
                s.Device.SetTextureStageState(0, 18, (uint)filter);
                for (int l = 0; l < 4; l++) s.Rect(20 * l - 0.5f + 1, filter * 20 - 0.5f + 1, 20 * l + (8 >> l) + 0.5f, filter * 20 + (8 >> l) + 0.5f, 0.5f);
            }
            var p = s.Window();
            for (int filter = 0; filter <= 2; filter++)
                for (int l = 0; l < 4; l++)
                    p.Is(filter == 0 ? Red : colors[l], 20 * l + 1, filter * 20 + 1, $"MIPFILTER {filter}, level {l}");
        });

    [RealDriverFact]
    public void Addressing_and_the_linear_filter()
        => driver.Run(s =>
        {
            s.ShowTexture(s.Texture(2, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(Red, Blue)));
            string[] rows = ["", "RBRBRB", "BRRBBR", "RRRBBB"]; // WRAP, MIRROR, CLAMP over u -1 .. 2
            for (uint mode = 1; mode <= 3; mode++)
            {
                s.Device.SetTextureStageState(0, 13, mode);
                s.Rect(9.5f, 10 * mode - 0.5f, 15.5f, 10 * mode + 0.5f, 0.5f, u0: -1, u1: 2);
            }
            s.Device.SetTextureStageState(0, 16, 2);
            s.Device.SetTextureStageState(0, 17, 2);
            s.Rect(9.5f, 49.5f, 13.5f, 50.5f, 0.5f);
            var p = s.Window();
            for (int mode = 1; mode <= 3; mode++)
                for (int x = 0; x < 6; x++) p.Is(rows[mode][x] == 'R' ? Red : Blue, 10 + x, 10 * mode, $"ADDRESSU {mode}");
            uint[] linear = [Red, 0xFFBF0040, 0xFF4000BF, Blue];
            for (int x = 0; x < 4; x++) p.Is(linear[x], 10 + x, 50, "LINEAR", 2);
        });

    // D3D8's cube faces (+X, -X, +Y, -Y, +Z, -Z): the direction a face's u (right) and v (down) of -1..1 looks at.
    private static Vector3 Direction(int face, float u, float v) => face switch
    {
        0 => new(1, -v, -u), 1 => new(-1, -v, u), 2 => new(u, 1, v), 3 => new(u, -1, -v), 4 => new(u, -v, 1), _ => new(-u, -v, -1),
    };

    [RealDriverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_cube_faces_and_their_rows_lie_as_D3D8s(bool shader)
        => driver.Run(s =>
        {
            Assert.Equal(0, s.Device.CreateCubeTexture(2, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var cube));
            static uint Texel(int face, int x, int y) => 0xFF000000 | (uint)(face * 40) << 16 | (uint)(x * 200) << 8 | (uint)(y * 200);
            for (uint face = 0; face < 6; face++)
            {
                Assert.Equal(0, cube!.GetCubeMapSurface(face, 0, out var surface));
                EnbRealScene.Words(Texel((int)face, 0, 0), Texel((int)face, 1, 0), Texel((int)face, 0, 1), Texel((int)face, 1, 1)).CopyTo(surface!.LockRect(null, 0, out _));
                surface.UnlockRect();
                surface.Release();
            }
            s.ShowTexture(cube!);
            uint handle = 0;
            if (shader) handle = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0x40020001, 0xFFFFFFFF], Assemble(Encoding.ASCII.GetBytes("vs.1.1\nmov oPos, v0\nmov oT0, v1\n")), 0);
            else s.Device.SetTextureStageState(0, 11, 0x10000); // CAMERASPACENORMAL
            for (int face = 0; face < 6; face++)
                for (int t = 0; t < 4; t++)
                {
                    var normal = Direction(face, t % 2 - 0.5f, t / 2 - 0.5f);
                    float x = face * 10, y = t * 10;
                    RealVertex V(float px, float py) => s.At(px, py, 0.5f) with { Normal = normal };
                    RealVertex[] v = [V(x, y), V(x + 8, y), V(x, y + 8), V(x + 8, y + 8)];
                    const uint Fvf = EnbRealScene.Xyz | EnbRealScene.Normal;
                    if (!shader) { s.Quad(Fvf, v[0], v[1], v[2], v[3]); continue; }
                    s.Device.SetVertexShader(handle);
                    s.DrawBytes(EnbRealScene.Pack(Fvf, v), 4, [0, 1, 2, 2, 1, 3], 4, 2);
                }
            var p = s.Window();
            for (int face = 0; face < 6; face++)
                for (int t = 0; t < 4; t++) p.Is(Texel(face, t % 2, t / 2), face * 10 + 4, t * 10 + 4, $"face {face}, texel ({t % 2}, {t / 2})");
        });

    // ---- the pixel after its texture

    private static Vector4 Clamp01(Vector4 v) => Vector4.Clamp(v, Vector4.Zero, Vector4.One);

    [RealDriverFact]
    public void The_texture_stages_combine_as_D3D8s_formulas()
        => driver.Run(s =>
        {
            const uint D = 0x80FF8040, T = 0x40C06020, T1 = 0xC02040A0, F = 0x60204060;
            Vector4 d = Picture.Unpack(D), t = Picture.Unpack(T), t1 = Picture.Unpack(T1), f = Picture.Unpack(F);
            s.Device.SetTexture(0, s.Texture(1, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(T)));
            s.Device.SetTexture(1, s.Texture(1, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(T1)));
            s.State(0x3C, F);
            var half = new Vector4(0.5f);
            (uint Op, Func<Vector4, Vector4, Vector4> Value)[] ops =
            [
                (2, (a, b) => a), (3, (a, b) => b), (4, (a, b) => a * b), (5, (a, b) => a * b * 2f), (6, (a, b) => a * b * 4f), (7, (a, b) => a + b),
                (8, (a, b) => a + b - half), (10, (a, b) => a - b), (12, (a, b) => a * d.W + b * (1 - d.W)), (13, (a, b) => a * t.W + b * (1 - t.W)),
                (16, (a, b) => a * d.W + b * (1 - d.W)), // CURRENT is DIFFUSE in stage 0
            ];
            (uint Arg, Vector4 Value)[] args = [(0, d), (1, d), (2, t), (3, f), (0x12, Vector4.One - t), (0x22, new Vector4(t.W)), (0x32, new Vector4(1 - t.W))];
            var cells = new List<(int X, int Y, uint Color, string What)>();
            int cell = 0;
            void Cell(Vector4 value, string what)
            {
                int x = cell % 60 * 10, y = cell / 60 * 10;
                cell++;
                s.Rect(x, y, x + 8, y + 8, 0.5f, D);
                cells.Add((x + 4, y + 4, Picture.Pack(Clamp01(value)), what));
            }
            foreach (var (op, value) in ops)
                foreach (var (arg1, a) in args)
                    foreach (var (arg2, b) in args)
                    {
                        s.Stage(0, op, arg1, arg2, op, arg1, arg2);
                        Cell(value(a, b), $"op {op}, arguments {arg1:X} {arg2:X}");
                    }
            // Colour and alpha apart, then a second stage over the first, with its own texture and CURRENT.
            s.Stage(0, 4, 2, 0, 2, 0, 0);
            Cell((t * d) with { W = d.W }, "colour MODULATE, alpha DIFFUSE");
            s.Stage(1, 7, 2, 1, 4, 2, 1);
            Cell(Clamp01(t1 + t * d) with { W = t1.W * d.W }, "stage 1 ADD, alpha MODULATE");
            s.Stage(1, 16, 2, 1, 1, 2, 1);
            Cell((t1 * d.W + t * d * (1 - d.W)) with { W = d.W }, "stage 1 BLENDCURRENTALPHA, alpha DISABLE");
            s.Stage(1, 1, 2, 1, 1, 2, 1);
            var p = s.Window();
            foreach (var (x, y, color, what) in cells) p.Is(color, x, y, what, 2);
        });

    [RealDriverFact]
    public void Each_stage_reads_its_own_coordinates_through_its_own_transform()
        => driver.Run(s =>
        {
            var texture = s.Texture(4, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(Red, Green, Blue, White));
            s.ShowTexture(texture);
            const uint Fvf = EnbRealScene.Xyz | EnbRealScene.Diffuse | EnbRealScene.Tex2;
            void Cell(int x, float u, float u1)
            {
                RealVertex V(float px, float py) => s.At(px, py, 0.5f, u: u) with { U1 = u1 };
                s.Quad(Fvf, V(x, 0), V(x + 8, 0), V(x, 8), V(x + 8, 8));
            }
            Cell(0, 0.125f, 0.875f);
            s.Device.SetTextureStageState(0, 11, 1);
            Cell(10, 0.125f, 0.875f);
            s.Device.SetTextureStageState(0, 11, 0);
            s.Device.SetTextureStageState(0, 24, 2); // COUNT2: (u, v, 1, 0) * the matrix, whose third row moves u
            s.Device.SetTransform(0x10, new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0.25f, 0, 1, 0, 0, 0, 0, 1));
            Cell(20, 0.125f, 0.875f);
            s.Device.SetTextureStageState(0, 24, 0x103); // COUNT3 | PROJECTED: u / the third component
            s.Device.SetTransform(0x10, new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0.2f, 0, 0, 0, 0, 1));
            Cell(30, 0.125f, 0.875f); // 0.125 / 0.2 = 0.625
            var p = s.Window();
            p.Is(Red, 4, 4, "set 0");
            p.Is(White, 14, 4, "set 1");
            p.Is(Green, 24, 4, "moved");
            p.Is(Blue, 34, 4, "projected");
        });

    /// <summary>D3D8 has eight sets of coordinates (D3DFVF_TEX8) and any stage may take any of them. The gauges of the cockpit have a third one for what runs through them.</summary>
    [RealDriverFact]
    public void A_stage_reads_any_of_the_eight_sets()
        => driver.Run(s =>
        {
            uint[] colours = [Red, Green, Blue, White, 0xFFFFFF00, 0xFF00FFFF, 0xFFFF00FF, 0xFF804020];
            var texture = s.Texture(8, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(colours));
            s.ShowTexture(texture);
            void Cell(int x, int y, uint fvf)
            {
                bool placed = (fvf & 0xE) == EnbRealScene.Xyzrhw;
                var bytes = new List<byte>();
                foreach (var (px, py) in new[] { (x, y), (x + 8, y), (x, y + 8), (x + 8, y + 8) })
                {
                    var v = s.At(px, py, 0.5f);
                    float[] all = placed ? [px, py, 0.5f, 1] : [v.X, v.Y, v.Z];
                    foreach (float f in all) bytes.AddRange(BitConverter.GetBytes(f));
                    bytes.AddRange(BitConverter.GetBytes(0xFFFFFFFFu));
                    for (int set = 0; set < 8; set++)
                    {
                        bytes.AddRange(BitConverter.GetBytes((set + 0.5f) / 8));
                        bytes.AddRange(BitConverter.GetBytes(0f));
                    }
                }
                s.Device.SetVertexShader(fvf);
                s.DrawBytes([.. bytes], 4, [0, 1, 2, 2, 1, 3], 4, 2);
            }
            const uint Free = EnbRealScene.Xyz | EnbRealScene.Diffuse | 0x800, Placed = EnbRealScene.Xyzrhw | EnbRealScene.Diffuse | 0x800;
            for (uint set = 0; set < 8; set++)
            {
                s.Device.SetTextureStageState(0, 11, set);
                Cell((int)set * 10, 0, Free);
                Cell((int)set * 10, 10, Placed);
            }
            // Its transform is the stage's, whatever the set: an eighth further.
            s.Device.SetTextureStageState(0, 24, 2);
            s.Device.SetTransform(0x10, new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0.125f, 0, 1, 0, 0, 0, 0, 1));
            for (uint set = 0; set < 7; set++)
            {
                s.Device.SetTextureStageState(0, 11, set);
                Cell((int)set * 10, 20, Free);
            }
            // The second stage alone.
            s.Device.SetTextureStageState(0, 24, 0);
            s.Device.SetTextureStageState(0, 11, 0);
            s.Stage(0, 2, 0, 0, 2, 0, 0);
            s.Device.SetTexture(1, texture);
            s.Stage(1, 2, 2, 1, 2, 2, 1);
            s.Device.SetTextureStageState(1, 24, 0);
            for (uint set = 0; set < 8; set++)
            {
                s.Device.SetTextureStageState(1, 11, set);
                Cell((int)set * 10, 30, Free);
                Cell((int)set * 10, 40, Placed);
            }
            s.Device.SetTexture(1, null);
            var p = s.Window();
            for (int set = 0; set < 8; set++)
            {
                p.Is(colours[set], set * 10 + 4, 4, $"set {set}");
                p.Is(colours[set], set * 10 + 4, 14, $"set {set}, already on the screen");
                if (set < 7) p.Is(colours[set + 1], set * 10 + 4, 24, $"set {set}, moved");
                p.Is(colours[set], set * 10 + 4, 34, $"set {set}, stage 1");
                p.Is(colours[set], set * 10 + 4, 44, $"set {set}, stage 1, already on the screen");
            }
        });

    [RealDriverFact]
    public void The_blend_factors()
        => driver.Run(s =>
        {
            const uint Source = 0x60FF8020, Destination = 0xA04080C0;
            Vector4 a = Picture.Unpack(Source), b = Picture.Unpack(Destination);
            Vector4 Factor(uint blend) => blend switch
            {
                1 => Vector4.Zero, 2 => Vector4.One, 3 => a, 4 => Vector4.One - a, 5 => new(a.W), 6 => new(1 - a.W), 7 => new(b.W), 8 => new(1 - b.W),
                9 => b, 10 => Vector4.One - b, _ => new Vector4(new Vector3(MathF.Min(a.W, 1 - b.W)), 1f),
            };
            // The window has no alpha (X8R8G8B8); a target with one shows every factor.
            var target = s.BindTarget(256, 128);
            s.Rect(0, 0, 256, 128, 0.5f, Destination);
            s.State(0x1B, 1);
            for (uint source = 1; source <= 13; source++)
                for (uint destination = 1; destination <= 10; destination++)
                {
                    s.State(0x13, source);
                    s.State(0x14, destination);
                    s.Rect(source * 10, destination * 10, source * 10 + 8, destination * 10 + 8, 0.5f, Source);
                }
            s.State(0x1B, 0);
            var p = s.Copy(target.GetSurfaceLevel(0), 0, 0, 256, 128, EnbOpenGlDX8Texture.A8R8G8B8);
            for (uint source = 1; source <= 13; source++)
                for (uint destination = 1; destination <= 10; destination++)
                {
                    var (sf, df) = source switch { 12 => (Factor(5), Factor(6)), 13 => (Factor(6), Factor(5)), _ => (Factor(source), Factor(destination)) };
                    p.Is(Picture.Pack(Clamp01(a * sf + b * df)), (int)source * 10 + 4, (int)destination * 10 + 4, $"SRCBLEND {source}, DESTBLEND {destination}", 2);
                }
        });

    [RealDriverFact]
    public void The_alpha_test()
        => driver.Run(s =>
        {
            const uint Reference = 0x60;
            s.State(0xF, 1);
            s.State(0x18, Reference);
            for (uint function = 1; function <= 8; function++)
                for (uint i = 0; i < 3; i++)
                {
                    uint alpha = Reference - 1 + i, color = alpha << 24 | 0x204060;
                    s.State(0x19, function);
                    s.Rect(i * 10, function * 10, i * 10 + 8, function * 10 + 8, 0.5f, color);
                    bool passes = function switch
                    {
                        1 => false, 2 => alpha < Reference, 3 => alpha == Reference, 4 => alpha <= Reference, 5 => alpha > Reference,
                        6 => alpha != Reference, 7 => alpha >= Reference, _ => true,
                    };
                    var copy = EnbOpenGlDX8Device.FinishPixel(s.Pixel(), Picture.Unpack(color), 1f);
                    Assert.Equal(passes, copy is not null);
                    s.Window().Is(passes ? color : Black, (int)i * 10 + 4, (int)function * 10 + 4, $"ALPHAFUNC {function}, alpha {alpha:X}");
                }
        });

    /// <summary>The alpha that is tested is the rounded one of 8 bits: 0xBF * 0x80 / 255 is 95.87, which is 0x60.</summary>
    [RealDriverFact]
    public void The_alpha_test_rounds()
        => driver.Run(s =>
        {
            s.State(0x3C, 0x80FFFFFF);
            s.Stage(0, 2, 0, 0, 4, 0, 3);
            s.State(0xF, 1);
            s.State(0x18, 0x60);
            s.State(0x19, 7);
            s.Rect(0, 0, 8, 8, 0.5f, 0xBF204060);
            s.Window().Is(0x60204060, 4, 4, "95.87 against 96");
        });

    [RealDriverFact]
    public void The_fog()
        => driver.Run(s =>
        {
            const uint Color = 0x80C08040, FogColor = 0x002060A0;
            Vector4 color = Picture.Unpack(Color), fog = Picture.Unpack(FogColor);
            s.Device.SetTransform(EnbOpenGlDX8Device.ProjectionTransform, Matrix4x4.CreateScale(1f, 1f, 0.01f));
            s.State(0x22, FogColor);
            s.State(0x24, 10f);
            s.State(0x25, 20f);
            uint Mixed(float f) => Picture.Pack((color * f + fog * (1 - f)) with { W = color.W });
            void Is(int x, int y, float factor, float depth, float specularAlpha, string what)
            {
                var pixel = s.Pixel();
                float copy = EnbOpenGlDX8Device.FogFactor(pixel, depth, specularAlpha);
                var finished = EnbOpenGlDX8Device.FinishPixel(pixel, color, copy)!.Value;
                var p = s.Window();
                p.Is(Mixed(factor), x, y, what, 2);
                p.Is(Picture.Pack(finished), x, y, what + ", the C# copy", 2);
            }
            float[] depths = [5f, 10f, 12.5f, 15f, 20f, 25f];
            for (int i = 0; i < depths.Length; i++)
            {
                s.State(0x1C, 1);
                s.State(0x8C, 3);
                s.Rect(i * 10, 0, i * 10 + 8, 8, depths[i], Color);
                Is(i * 10 + 4, 4, Math.Clamp((20f - depths[i]) / 10f, 0f, 1f), depths[i], 0f, $"linear, depth {depths[i]}");
                // Without a mode the specular colour's alpha is the factor; so it is for transformed vertices.
                s.State(0x8C, 0);
                uint specular = (uint)(i * 51) << 24;
                s.Rect(i * 10, 10, i * 10 + 8, 18, 5f, Color, specular);
                Is(i * 10 + 4, 14, i * 51 / 255f, 5f, i * 51 / 255f, $"specular alpha {i * 51}");
                s.State(0x8C, 3);
                s.TransformedRect(i * 10, 20, i * 10 + 8, 28, 0.5f, Color, specular);
                s.Window().Is(Mixed(i * 51 / 255f), i * 10 + 4, 24, $"transformed, specular alpha {i * 51}", 2);
                s.State(0x1C, 0);
                s.Rect(i * 10, 30, i * 10 + 8, 38, 25f, Color);
                s.Window().Is(Color, i * 10 + 4, 34, "FOGENABLE off");
            }
        });

    [RealDriverFact]
    public void The_specular_colour_is_added_after_the_stages()
        => driver.Run(s =>
        {
            s.Rect(0, 0, 8, 8, 0.5f, 0x80204060, 0xFF408020);
            s.State(0x1D, 1);
            s.Rect(10, 0, 18, 8, 0.5f, 0x80204060, 0xFF408020);
            s.TransformedRect(20, 0, 28, 8, 0.5f, 0x80204060, 0xFF408020);
            var p = s.Window();
            p.Is(0x80204060, 4, 4, "SPECULARENABLE off");
            p.Is(0x8060C080, 14, 4, "SPECULARENABLE on");
            p.Is(0x8060C080, 24, 4, "transformed");
        });

    // ---- stencil, masks, clear, copies

    [RealDriverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_stencil(bool target)
        => driver.Run(s =>
        {
            var texture = target ? s.BindTarget(128, 128, depthFormat: 0x4B) : null;
            uint Op(uint op, uint value, uint reference) => op switch
            {
                1 => value, 2 => 0, 3 => reference, 4 => Math.Min(value + 1, 255), 5 => value == 0 ? 0 : value - 1, 6 => ~value & 0xFF, 7 => value + 1 & 0xFF, _ => value - 1 & 0xFF,
            };
            const uint Reference = 9;
            foreach (uint start in new uint[] { 0, 7, 255 })
            {
                s.Device.Clear(7, 0, 1f, start);
                s.State(0x34, 1);
                s.State(0x39, Reference);
                for (uint op = 1; op <= 8; op++)
                {
                    float x = op * 10;
                    s.State(0x38, 8);
                    (uint, uint, uint)[] states = [(1, 1, op), (1, op, 1), (op, 1, 1)]; // fail, depth fail, pass
                    for (int which = 0; which < 3; which++)
                    {
                        s.State(0x35, states[which].Item1);
                        s.State(0x36, states[which].Item2);
                        s.State(0x37, states[which].Item3);
                        s.State(0x38, which == 2 ? 1u : 8u); // NEVER makes it fail
                        if (which == 1) s.State(0x17, 1); // so does ZFUNC NEVER the depth
                        s.Rect(x, which * 10, x + 8, which * 10 + 8, 0.5f, Blue);
                        s.State(0x17, 4);
                    }
                }
                // Where the stencil is what D3D8 leaves, EQUAL passes.
                s.State(0x35, 1); s.State(0x36, 1); s.State(0x37, 1); s.State(0x38, 3);
                s.State(0x17, 8);
                for (uint op = 1; op <= 8; op++)
                {
                    s.State(0x39, Op(op, start, Reference));
                    s.Rect(op * 10, 0, op * 10 + 8, 28, 0.5f, Red);
                }
                s.State(0x17, 4);
                var p = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 128, 128, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
                for (int op = 1; op <= 8; op++)
                    for (int which = 0; which < 3; which++) p.Is(Red, op * 10 + 4, which * 10 + 4, $"start {start}, op {op}, {(which == 0 ? "pass" : which == 1 ? "depth fail" : "fail")}");
                s.State(0x34, 0);
            }
            // The two masks: only the low bits are written, only bit 1 is compared.
            s.Device.Clear(7, 0, 1f, 0xF0);
            s.State(0x34, 1);
            s.State(0x39, 0x0A); s.State(0x38, 8); s.State(0x37, 3); s.State(0x3B, 0x0F);
            s.Rect(0, 0, 20, 8, 0.5f, Blue);
            s.State(0x37, 1); s.State(0x38, 3); s.State(0x39, 0xFA);
            s.Rect(0, 0, 10, 8, 0.5f, Red);
            s.State(0x39, 0x02); s.State(0x3A, 0x02);
            s.Rect(10, 0, 20, 8, 0.5f, Green);
            var q = target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 128, 128, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
            q.Is(Red, 5, 4, "STENCILWRITEMASK");
            q.Is(Green, 15, 4, "STENCILMASK");
            s.State(0x3A, 0xFFFFFFFF); s.State(0x3B, 0xFFFFFFFF); s.State(0x34, 0);
        });

    [RealDriverFact]
    public void The_colour_write_mask()
        => driver.Run(s =>
        {
            s.Device.Clear(1, 0x11223344, 1f, 0);
            for (uint mask = 0; mask < 16; mask++)
            {
                s.State(0xA8, mask);
                s.Rect(mask * 10, 0, mask * 10 + 8, 8, 0.5f, 0xAABBCCDD);
            }
            s.State(0xA8, 0xF);
            var p = s.Window();
            for (uint mask = 0; mask < 16; mask++)
            {
                uint bits = ((mask & 1) != 0 ? 0xFF0000u : 0) | ((mask & 2) != 0 ? 0xFF00u : 0) | ((mask & 4) != 0 ? 0xFFu : 0) | ((mask & 8) != 0 ? 0xFF000000u : 0);
                p.Is(0xAABBCCDD & bits | 0x11223344 & ~bits, (int)mask * 10 + 4, 4, $"COLORWRITEENABLE {mask:X}");
            }
        });

    [RealDriverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_clear_fills_the_viewport_whatever_the_masks(bool target)
        => driver.Run(s =>
        {
            var texture = target ? s.BindTarget(128, 128, depthFormat: 0x4B) : null;
            var whole = new EnbDX8Viewport { Width = target ? 128u : (uint)s.Width, Height = target ? 128u : (uint)s.Height, MaxZ = 1f };
            s.Device.Clear(7, Red, 0.2f, 1);
            s.State(0xE, 0);
            s.State(0xA8, 1);
            s.State(0x3B, 0);
            s.Device.SetViewport(new EnbDX8Viewport { X = 20, Y = 30, Width = 40, Height = 50, MaxZ = 1f });
            s.Device.Clear(7, 0x80402010, 0.8f, 5);
            s.Device.SetViewport(whole);
            Picture Take() => target ? s.Copy(texture!.GetSurfaceLevel(0), 0, 0, 128, 128, EnbOpenGlDX8Texture.A8R8G8B8) : s.Window();
            Take().OnlyRect(20, 30, 60, 80, 0x80402010, Red, "the clear");
            // Its depth and stencil: 0.5 passes before 0.8 only, EQUAL 5 there only.
            s.State(0xA8, 0xF);
            s.Rect(0, 0, 100, 100, 0.5f, Green);
            Take().OnlyRect(20, 30, 60, 80, Green, Red, "the depth");
            s.State(0x34, 1); s.State(0x38, 3); s.State(0x39, 5); s.State(0x17, 8);
            s.Rect(0, 0, 100, 100, 0.5f, Blue);
            Take().OnlyRect(20, 30, 60, 80, Blue, Red, "the stencil");
            s.State(0x34, 0); s.State(0x3B, 0xFFFFFFFF); s.State(0xE, 1);
        });

    [RealDriverFact]
    public void The_back_buffer_is_copied_from_its_top_row()
        => driver.Run(s =>
        {
            s.Rect(100, 50, 110, 60, 0.5f, Red);
            s.Rect(130, 60, 140, 80, 0.5f, 0x40208040);
            var back = s.Device.GetBackBuffer(0, 0)!;
            var p = s.Copy(back, 96, 46, 60, 40, EnbOpenGlDX8Texture.X8R8G8B8);
            p.OnlyRect(4, 4, 14, 14, Red, 0xFF000000, "the first rect");
            p.OnlyRect(34, 14, 44, 34, 0xFF208040, 0xFF000000, "the second rect");
            // Also while a texture is the target.
            s.BindTarget(32, 32);
            s.Rect(0, 0, 32, 32, 0.5f, Blue);
            s.Copy(back, 96, 46, 60, 40, EnbOpenGlDX8Texture.X8R8G8B8).OnlyRect(4, 4, 14, 14, Red, 0xFF000000, "with a texture bound");
            s.BindWindow();
            back.Release();
        });

    // ---- lighting

    [RealDriverFact]
    public void A_directional_a_point_and_a_spot_light()
        => driver.Run(s =>
        {
            const uint Fvf = EnbRealScene.Xyz | EnbRealScene.Normal;
            s.State(0x89, 1);
            s.State(0x8B, 0xFF202020); // AMBIENT
            s.State(0x8D, 0);
            s.State(0x8F, 1);
            s.Device.SetMaterial(new EnbDX8Material { Diffuse = new(0.8f, 0.6f, 0.4f, 0.5f), Ambient = new(1f, 0.5f, 0.25f, 1f), Emissive = new(0.1f, 0f, 0f, 1f) });
            var normal = Vector3.Normalize(new Vector3(0f, 0.6f, -0.8f)) * 3f; // NORMALIZENORMALS makes it 1 long
            void Rect(float x) => s.Quad(Fvf, s.At(x, 0, 0.5f) with { Normal = normal }, s.At(x + 1, 0, 0.5f) with { Normal = normal },
                s.At(x, 1, 0.5f) with { Normal = normal }, s.At(x + 1, 1, 0.5f) with { Normal = normal });
            uint Expected(Vector3 toLight, float strength)
            {
                float n = MathF.Max(Vector3.Dot(normal / 3f, Vector3.Normalize(toLight)), 0f) * strength;
                const float A = 32f / 255f;
                return Picture.Pack(Clamp01(new Vector4(0.1f + 1f * A + 0.8f * n, 0.5f * A + 0.6f * n, 0.25f * A + 0.4f * n, 0.5f)));
            }
            var at = new Vector3(2f * 10 / s.Width - 1f, 1f, 0.5f);
            var light = new EnbDX8Light { Type = 3, Diffuse = Vector4.One, Direction = new Vector3(0f, 0f, 5f) };
            s.Device.SetLight(0, light);
            s.Device.LightEnable(0, true);
            Rect(0);
            s.Window().Is(Expected(new Vector3(0, 0, -1), 1f), 0, 0, "directional", 2);
            // A point light 2 units before the vertex: 1 / (0.5 + 0.25 d + 0.1 d d).
            light = new EnbDX8Light { Type = 1, Diffuse = Vector4.One, Position = at + new Vector3(0, 0, -2f), Range = 10f, Attenuation0 = 0.5f, Attenuation1 = 0.25f, Attenuation2 = 0.1f };
            s.Device.SetLight(0, light);
            Rect(10);
            s.Window().Is(Expected(new Vector3(0, 0, -1), 1f / 1.4f), 10, 0, "point", 3);
            s.Device.SetLight(0, light with { Range = 1.5f });
            s.Device.Clear(3, 0, 1f, 0);
            Rect(10);
            s.Window().Is(Expected(new Vector3(0, 0, -1), 0f), 10, 0, "out of range", 2);
            // A spot light looking 20 degrees past the vertex, between its cones of 20 and 60 degrees, falloff 2.
            float angle = 20f * MathF.PI / 180f, rho = MathF.Cos(angle), inner = MathF.Cos(10f * MathF.PI / 180f), outer = MathF.Cos(30f * MathF.PI / 180f);
            s.Device.SetLight(0, light with { Type = 2, Direction = new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)), Theta = 20f * MathF.PI / 180f, Phi = 60f * MathF.PI / 180f, Falloff = 2f });
            s.Device.Clear(3, 0, 1f, 0);
            Rect(10);
            s.Window().Is(Expected(new Vector3(0, 0, -1), 1f / 1.4f * MathF.Pow((rho - outer) / (inner - outer), 2f)), 10, 0, "spot", 3);
        });

    [RealDriverFact]
    public void The_specular_light_of_the_material()
        => driver.Run(s =>
        {
            const uint Fvf = EnbRealScene.Xyz | EnbRealScene.Normal;
            s.State(0x89, 1); s.State(0x8B, 0); s.State(0x8D, 0); s.State(0x1D, 1);
            s.Device.SetMaterial(new EnbDX8Material { Diffuse = new(0, 0, 0, 1f), Specular = new(1f, 0.5f, 0.25f, 1f), Power = 8f });
            // LOCALVIEWER is on, D3D8's default, which retail never changes. In the middle of the screen the eye lies straight before
            // the vertex; the half vector of it and a light 40 degrees off is 20 off.
            float angle = 40f * MathF.PI / 180f;
            s.Device.SetLight(0, new EnbDX8Light { Type = 3, Specular = Vector4.One, Direction = -new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle)) });
            s.Device.LightEnable(0, true);
            var normal = new Vector3(0, 0, -1);
            int x = s.Width / 2, y = s.Height / 2;
            s.Quad(Fvf, s.At(x, y, 0.5f) with { Normal = normal }, s.At(x + 1, y, 0.5f) with { Normal = normal }, s.At(x, y + 1, 0.5f) with { Normal = normal }, s.At(x + 1, y + 1, 0.5f) with { Normal = normal });
            float value = MathF.Pow(MathF.Cos(angle / 2f), 8f);
            uint expected = Picture.Pack(new Vector4(value, value * 0.5f, value * 0.25f, 1f));
            s.Window().Is(expected, x, y, "specular", 2);

            // Without LOCALVIEWER the eye lies straight before every vertex, so the edge of the screen has the same light.
            s.State(0x8E, 0);
            x = 10;
            y = 0;
            s.Quad(Fvf, s.At(x, y, 0.5f) with { Normal = normal }, s.At(x + 1, y, 0.5f) with { Normal = normal }, s.At(x, y + 1, 0.5f) with { Normal = normal }, s.At(x + 1, y + 1, 0.5f) with { Normal = normal });
            s.Window().Is(expected, x, y, "specular without a local viewer", 2);
        });

    // ---- vs.1.1

    /// <summary>A program whose oD0 is the instruction's result, scaled into 0..1; the constants c1..c3 are its inputs.</summary>
    [RealDriverTheory]
    [InlineData("add r0, c1, c2")]
    [InlineData("sub r0, c1, c2")]
    [InlineData("mul r0, c1, c2")]
    [InlineData("mad r0, c1, c2, c3")]
    [InlineData("dp3 r0, c1, c2")]
    [InlineData("dp4 r0, c1, c2")]
    [InlineData("rcp r0, c2.x")]
    [InlineData("rsq r0, c2.x")]
    [InlineData("min r0, c1, c2")]
    [InlineData("max r0, c1, c2")]
    [InlineData("slt r0, c1, c2")]
    [InlineData("sge r0, c1, c2")]
    [InlineData("expp r0, c1.y")]
    [InlineData("logp r0, c1.y")]
    [InlineData("lit r0, c2")]
    [InlineData("dst r0, c1, c2")]
    [InlineData("frc r0.xy, c1")]
    [InlineData("m4x4 r0, c1, c4")]
    [InlineData("m3x3 r0.xyz, c1, c4")]
    [InlineData("mov r0, -c1.wzyx")]
    [InlineData("mov a0.x, c1.y\nmov r0, c[a0.x + 2]")]
    public void A_vertex_instruction_gives_D3D8s_result(string instruction)
        => driver.Run(s =>
        {
            Vector4 a = new(0.75f, 2.6f, -1.5f, 0.5f), b = new(0.4f, 0.8f, 2.5f, 3f), c = new(0.1f, 0.2f, 0.3f, 0.4f);
            Vector4[] m = [new(1, 2, 3, 4), new(0.5f, -1, 0, 1), new(0, 0.25f, 1, -1), new(2, 0, 0, 1)];
            float D3(Vector4 x, Vector4 y) => x.X * y.X + x.Y * y.Y + x.Z * y.Z;
            var expected = instruction.Split(' ')[0] switch
            {
                "add" => a + b, "sub" => a - b, "mul" => a * b, "mad" => a * b + c, "dp3" => new Vector4(D3(a, b)), "dp4" => new Vector4(Vector4.Dot(a, b)),
                "rcp" => new Vector4(2.5f), "rsq" => new Vector4(1f / MathF.Sqrt(0.4f)), "min" => Vector4.Min(a, b), "max" => Vector4.Max(a, b),
                "slt" => new Vector4(0, 0, 1, 1), "sge" => new Vector4(1, 1, 0, 0), "expp" => new Vector4(4f, 0.6f, MathF.Pow(2f, 2.6f), 1f),
                "logp" => new Vector4(1f, 1.3f, MathF.Log2(2.6f), 1f), "lit" => new Vector4(1f, 0.4f, MathF.Pow(0.8f, 3f), 1f),
                "dst" => new Vector4(1f, 2.6f * 0.8f, -1.5f, 3f), "frc" => new Vector4(0.75f, 0.6f, 0, 0),
                "m4x4" => new Vector4(Vector4.Dot(a, m[0]), Vector4.Dot(a, m[1]), Vector4.Dot(a, m[2]), Vector4.Dot(a, m[3])),
                "m3x3" => new Vector4(D3(a, m[0]), D3(a, m[1]), D3(a, m[2]), 0),
                _ => instruction.Contains("a0") ? m[0] : new Vector4(-0.5f, 1.5f, -2.6f, -0.75f), // floor(2.6) + 2 = c4
            };
            uint handle = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0xFFFFFFFF],
                Assemble(Encoding.ASCII.GetBytes($"vs.1.1\nmov r0, c0\nmov oPos, v0\n{instruction}\nmad oD0, r0, c8.x, c8.y\n")), 0);
            s.Device.SetVertexShader(handle);
            s.Device.SetVertexShaderConstant(0, [Vector4.Zero, a, b, c, m[0], m[1], m[2], m[3], new Vector4(1f / 24f, 0.5f, 0, 0)]);
            s.DrawBytes(EnbRealScene.Pack(EnbRealScene.Xyz, [s.At(0, 0, 0.5f), s.At(8, 0, 0.5f), s.At(0, 8, 0.5f), s.At(8, 8, 0.5f)]), 4, [0, 1, 2, 2, 1, 3], 4, 2);
            s.Window().Is(Picture.Pack(Clamp01(expected / 24f + new Vector4(0.5f))), 4, 4, instruction);

            // A step of the colour is 0.094 there. The same around the expected value, 768 times as fine: a step is 0.00012. The
            // tolerance of 2 is what a card's own rcp, rsq, log2 and exp2 may differ by.
            const float Fine = 32f;
            uint fine = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0xFFFFFFFF],
                Assemble(Encoding.ASCII.GetBytes($"vs.1.1\nmov r0, c0\nmov oPos, v0\n{instruction}\nsub r0, r0, c9\nmad oD0, r0, c8.x, c8.y\n")), 0);
            s.Device.SetVertexShader(fine);
            s.Device.SetVertexShaderConstant(8, [new Vector4(Fine, 0.5f, 0, 0), expected]);
            s.DrawBytes(EnbRealScene.Pack(EnbRealScene.Xyz, [s.At(10, 0, 0.5f), s.At(18, 0, 0.5f), s.At(10, 8, 0.5f), s.At(18, 8, 0.5f)]), 4, [0, 1, 2, 2, 1, 3], 4, 2);
            s.Window().Is(0x80808080, 14, 4, instruction + ", fine", 2);
        });

    /// <summary>The inputs' types, oFog, oD1 with SPECULARENABLE, and the fixed-function path again afterwards.</summary>
    [RealDriverFact]
    public void A_vertex_shaders_inputs_and_outputs()
        => driver.Run(s =>
        {
            // v0 FLOAT3, v1 D3DCOLOR, v2 SHORT2, v3 UBYTE4, v4 FLOAT1.
            uint handle = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0x40040001, 0x40060002, 0x40050003, 0x40000004, 0xFFFFFFFF],
                Assemble(Encoding.ASCII.GetBytes("vs.1.1\nmov oPos, v0\nmov oD0, v1\nmul oD1, v3, c0.x\nmul oT0, v2, c0.y\nmov oFog, v4.x\n")), 0);
            s.Device.SetVertexShaderConstant(0, [new Vector4(1f / 255f, 1f / 1000f, 0, 0)]);
            s.Device.SetTexture(0, s.Texture(2, 1, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words(0xFF808080, 0xFF404040)));
            void Cell(float x, short u, float fog)
            {
                var bytes = new List<byte>();
                foreach (var v in new[] { s.At(x, 0, 0.5f), s.At(x + 8, 0, 0.5f), s.At(x, 8, 0.5f), s.At(x + 8, 8, 0.5f) })
                {
                    foreach (float f in new[] { v.X, v.Y, v.Z }) bytes.AddRange(BitConverter.GetBytes(f));
                    bytes.AddRange(BitConverter.GetBytes(0xFF804020u));
                    bytes.AddRange(BitConverter.GetBytes(u));
                    bytes.AddRange(BitConverter.GetBytes((short)0));
                    bytes.AddRange([16, 32, 64, 0]);
                    bytes.AddRange(BitConverter.GetBytes(fog));
                }
                s.Device.SetVertexShader(handle);
                s.DrawBytes([.. bytes], 4, [0, 1, 2, 2, 1, 3], 4, 2);
            }
            Cell(0, 250, 1f);
            s.Stage(0, 2, 2, 0, 2, 2, 0);
            Cell(10, 250, 1f);
            Cell(20, 750, 1f);
            s.Stage(0, 2, 0, 0, 2, 0, 0);
            s.State(0x1D, 1);
            Cell(30, 0, 1f);
            s.State(0x1D, 0);
            s.State(0x1C, 1);
            s.State(0x22, 0x000000FF);
            Cell(40, 0, 0.25f);
            s.State(0x1C, 0);
            s.Rect(50, 0, 58, 8, 0.5f, Green);
            var p = s.Window();
            p.Is(0xFF804020, 4, 4, "D3DCOLOR");
            p.Is(0xFF808080, 14, 4, "SHORT2, the first texel");
            p.Is(0xFF404040, 24, 4, "SHORT2, the second texel");
            p.Is(0xFF906060, 34, 4, "UBYTE4 as the specular colour");
            p.Is(0xFF2010C7, 44, 4, "oFog 0.25", 2);
            p.Is(Green, 54, 4, "the fixed-function path again");
        });
}
