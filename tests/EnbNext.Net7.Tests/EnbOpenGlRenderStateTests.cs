using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The render states GL has a switch for, the clear, the inputs a vertex lacks and the transformed vertices. On the fake
/// GL context; EnbOpenGlRealDriverTests runs the GLSL itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlRenderStateTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Theory]
    [InlineData(0x07u, 0u, "Disable B71")]
    [InlineData(0x07u, 1u, "Enable B71")]
    [InlineData(0x34u, 1u, "Enable B90")]
    [InlineData(0x34u, 0u, "Disable B90")]
    [InlineData(0x37u, 3u, "StencilOp 1E00 1E00 1E01")]
    [InlineData(0x35u, 7u, "StencilOp 8507 1E00 1E00")]
    [InlineData(0x38u, 3u, "StencilFunc 202 0 FFFFFFFF")]
    [InlineData(0x39u, 5u, "StencilFunc 207 5 FFFFFFFF")]
    [InlineData(0x3Bu, 0xF0u, "StencilMask F0")]
    [InlineData(0xA8u, 0xFu, "ColorMask 1 1 1 1")]
    [InlineData(0xA8u, 0x9u, "ColorMask 1 0 0 1")]
    [InlineData(0x2Fu, 0u, "Disable 8037")]
    [InlineData(0x1Au, 1u, "Enable BD0")]
    [InlineData(0x1Au, 0u, "Disable BD0")]
    public void A_state_with_a_gl_switch_reaches_it(uint state, uint value, string call)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Calls.Clear();
            device.SetRenderState(state, value);
            Assert.Equal([call], Calls);
        });

    /// <summary>D3D8: of two pixels at one depth the one with the greater ZBIAS (0..16) is in front, and the step is small.</summary>
    [Fact]
    public void A_greater_zbias_is_nearer()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            const float Depth = 0.5f;
            float last = Depth;
            for (uint bias = 1; bias <= 16; bias++)
            {
                Calls.Clear();
                device.SetRenderState(0x2F, bias);
                Assert.Equal("Enable 8037", Calls[0]);
                var offset = Calls[1].Split(' ');
                Assert.Equal(("PolygonOffset", "0"), (offset[0], offset[1]));
                // GL adds units * the smallest step of the depth buffer, 1 / 2^24 for 24 bits.
                float depth = Depth + float.Parse(offset[2]) / (1 << 24);
                Assert.True(depth < last, $"{bias}: {depth}");
                last = depth;
            }
            Assert.InRange(Depth - last, 0f, 0.0001f);
            Assert.Equal(0x14000u, device.GetDeviceCaps().RasterCaps); // and FOGRANGE
        });

    [Fact]
    public void A_clear_covers_the_viewport_and_ignores_the_write_masks()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 640, BackBufferHeight = 480 });
            device.SetViewport(new EnbDX8Viewport { Width = 640, Height = 480, MaxZ = 1f });
            Calls.Clear();
            device.Clear(7, 0, 1f, 3);
            Assert.DoesNotContain(Calls, c => c.StartsWith("Scissor", StringComparison.Ordinal) || c.Contains("Mask", StringComparison.Ordinal));
            Assert.Contains("ClearStencil 3", Calls);
            Assert.Equal("Clear 4500", Calls[^1]);

            device.SetRenderState(0xE, 0);
            device.SetRenderState(0xA8, 7);
            device.SetRenderState(0x3B, 1);
            device.SetViewport(new EnbDX8Viewport { X = 10, Y = 20, Width = 100, Height = 50, MaxZ = 1f });
            Calls.Clear();
            device.Clear(7, 0, 1f, 3);
            Assert.Equal(["ClearColor 0 0 0 0", "ClearStencil 3", "ColorMask 1 1 1 1", "DepthMask 1", "StencilMask FFFFFFFF", "Enable C11",
                "Scissor 10 410 100 50", "Clear 4500", "Disable C11", "ColorMask 1 1 1 0", "DepthMask 0", "StencilMask 1"],
                Calls.Where(c => !c.StartsWith("ClearDepth", StringComparison.Ordinal)));
        });

    [Fact]
    public void An_input_the_vertex_lacks_reads_D3D8s_default()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetStreamSource(0, device.CreateVertexBuffer(256, 0, 0x252, 0), 44);
            device.SetIndices(device.CreateIndexBuffer(6, 0, 101, 0), 0);
            device.SetVertexShader(0x252); // position, normal, diffuse, two coordinate sets
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            device.SetVertexShader(0x102); // position, one coordinate set
            Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            string[] expected = ["VertexAttrib4f 1 0 0 0 0", "VertexAttrib4f 2 1 1 1 1", "VertexAttrib4f 3 0 0 0 0", "VertexAttrib4f 5 0 0 0 0"];
            foreach (var call in expected)
            {
                Assert.Contains(call, Calls);
                Assert.Contains($"DisableVertexAttribArray {call.Split(' ')[1]}", Calls);
            }
            Assert.DoesNotContain("DisableVertexAttribArray 0", Calls);
            Assert.DoesNotContain("DisableVertexAttribArray 4", Calls);
        });

    [Fact]
    public void Blend_weights_are_skipped()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetStreamSource(0, device.CreateVertexBuffer(256, 0, 0x116, 0), 36);
            device.SetIndices(device.CreateIndexBuffer(6, 0, 101, 0), 0);
            device.SetVertexShader(0x116); // XYZB1, normal, one coordinate set
            Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            Assert.Contains("VertexAttribPointer 0 3 1406 0 36 0", Calls);
            Assert.Contains("VertexAttribPointer 1 3 1406 0 36 16", Calls);
            Assert.Contains("VertexAttribPointer 4 2 1406 0 36 28", Calls);
        });

    /// <summary>A transformed vertex lands on its own x and y with its own z, whatever the matrices, the viewport's place and
    /// rhw are.</summary>
    [Theory]
    [InlineData(0f, 0f, 0f, 1f)]
    [InlineData(100.5f, 60.25f, 0.5f, 1f)]
    [InlineData(300f, 200f, 1f, 0.1f)]
    public void A_transformed_vertex_lands_on_its_pixel(float x, float y, float z, float rhw)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            const int Height = 480;
            device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 640, BackBufferHeight = Height });
            var view = new EnbDX8Viewport { X = 16, Y = 32, Width = 320, Height = 240, MaxZ = 1f };
            device.SetViewport(view);
            device.SetTransform(EnbOpenGlDX8Device.WorldTransform, Matrix4x4.CreateScale(5f));
            device.SetStreamSource(0, device.CreateVertexBuffer(256, 0, 0x144, 0), 28);
            device.SetIndices(device.CreateIndexBuffer(6, 0, 101, 0), 0);
            device.SetVertexShader(0x144); // XYZRHW, diffuse, one coordinate set
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            Assert.Contains("VertexAttribPointer 0 4 1406 0 28 0", Calls);
            var state = EnbOpenGlDX8DeviceTests.LastPixelState;
            Assert.Equal(1f, state[0].Z);
            var clip = EnbOpenGlDX8Device.ClipPosition(EnbOpenGlDX8Device.TransformedPosition(new Vector4(x, y, z, rhw), state[4]),
                EnbOpenGlDX8DeviceTests.Vectors[EnbOpenGlDX8DeviceTests.ClipLocation]);
            // GL: the viewport at (16, 480 - 32 - 240), samples at a pixel's half, rows from the bottom.
            float glX = 16 + (clip.X / clip.W + 1f) * 0.5f * 320, glY = Height - 32 - 240 + (clip.Y / clip.W + 1f) * 0.5f * 240;
            Assert.Equal(x, glX - 0.5f, 2);
            Assert.Equal(y, Height - 1 - (glY - 0.5f), 2);
            Assert.Equal(z, (clip.Z / clip.W + 1f) * 0.5f, 4);
            Assert.Equal(1f / rhw, clip.W, 3);
            device.SetVertexShader(0x152);
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            Assert.Equal(0f, EnbOpenGlDX8DeviceTests.LastPixelState[0].Z);
        });
}
