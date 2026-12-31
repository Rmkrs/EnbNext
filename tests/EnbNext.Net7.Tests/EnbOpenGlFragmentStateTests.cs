using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The alpha test, the fog and the texture factor: the state retail sets, what the adapter sends for it at a draw, and
/// the colour that gives, against D3D8's rule. EnbOpenGlRealDriverTests runs the GLSL itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlFragmentStateTests
{
    private static Vector4[] Sent(EnbOpenGlDX8Device device)
    {
        device.SetStreamSource(0, device.CreateVertexBuffer(64, 0, 0x152, 0), 32);
        device.SetIndices(device.CreateIndexBuffer(6, 0, 101, 0), 0);
        device.SetVertexShader(0x152);
        EnbOpenGlDX8DeviceTests.LastPixelState = [];
        device.ForgetSent();
        device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
        return EnbOpenGlDX8DeviceTests.LastPixelState;
    }

    private static uint Bits(float v) => BitConverter.SingleToUInt32Bits(v);

    /// <summary>0093B510's two pairs: reference 0x60 with GREATEREQUAL, 0x9F with LESSEQUAL; and the test off.</summary>
    [Theory]
    [InlineData(1u, 0x60u, 7u, 0x5F, false)]
    [InlineData(1u, 0x60u, 7u, 0x60, true)]
    [InlineData(1u, 0x60u, 7u, 0xFF, true)]
    [InlineData(1u, 0x9Fu, 4u, 0x9F, true)]
    [InlineData(1u, 0x9Fu, 4u, 0xA0, false)]
    [InlineData(0u, 0x60u, 7u, 0, true)]
    [InlineData(1u, 5u, 1u, 5, false)]
    [InlineData(1u, 5u, 2u, 4, true)]
    [InlineData(1u, 5u, 3u, 5, true)]
    [InlineData(1u, 5u, 5u, 5, false)]
    [InlineData(1u, 5u, 6u, 5, false)]
    [InlineData(1u, 5u, 8u, 0, true)]
    public void The_alpha_test_keeps_what_D3D8_keeps(uint enable, uint reference, uint function, int alpha, bool kept)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0xF, enable);
            device.SetRenderState(0x18, reference);
            device.SetRenderState(0x19, function);
            var color = new Vector4(0.2f, 0.4f, 0.6f, alpha / 255f);
            Assert.Equal(kept ? color : null, EnbOpenGlDX8Device.FinishPixel(Sent(device), color, 1f));
        });

    /// <summary>The alpha of 8 bits is tested, rounded to the nearest.</summary>
    [Theory]
    [InlineData(95.6f, true)]
    [InlineData(95.4f, false)]
    public void The_alpha_is_rounded_before_the_test(float alpha, bool kept)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0xF, 1);
            device.SetRenderState(0x18, 0x60);
            device.SetRenderState(0x19, 7);
            Assert.Equal(kept, EnbOpenGlDX8Device.FinishPixel(Sent(device), new Vector4(0, 0, 0, alpha / 255f), 1f) is not null);
        });

    /// <summary>Retail's fog: FOGVERTEXMODE LINEAR, a start and an end, a colour; f = (end - depth) / (end - start), which the pixel
    /// keeps within 0 and 1: f * colour + (1 - f) * fog colour, its alpha kept.</summary>
    [Theory]
    [InlineData(50f, 1f)]
    [InlineData(100f, 1f)]
    [InlineData(175f, 0.75f)]
    [InlineData(400f, 0f)]
    [InlineData(900f, 0f)]
    public void Linear_vertex_fog(float depth, float factor)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0x8C, 3);
            device.SetRenderState(0x24, Bits(100f));
            device.SetRenderState(0x25, Bits(400f));
            device.SetRenderState(0x22, 0x00FF0080);
            var color = new Vector4(0f, 1f, 0.5f, 0.25f);
            Assert.Equal(color, EnbOpenGlDX8Device.FinishPixel(Sent(device), color, 0f)); // FOGENABLE is off
            device.SetRenderState(0x1C, 1);
            var sent = Sent(device);
            float f = EnbOpenGlDX8Device.FogFactor(sent, depth, 0f);
            Assert.Equal((400f - depth) / 300f, f, 5);
            var pixel = EnbOpenGlDX8Device.FinishPixel(sent, color, f)!.Value;
            var expected = new Vector4((1f - factor) * 1f, factor, factor * 0.5f + (1f - factor) * (128f / 255f), 0.25f);
            Assert.True((expected - pixel).Length() < 1e-5f, $"expected {expected}, got {pixel}");
        });

    /// <summary>Measured with d3d8.dll: a start that is the end is all fog, also before it.</summary>
    [Fact]
    public void A_start_that_is_the_end_is_all_fog()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0x8C, 3);
            device.SetRenderState(0x24, Bits(4f));
            device.SetRenderState(0x25, Bits(4f));
            foreach (float depth in new[] { 1f, 4f, 9f }) Assert.Equal(0f, EnbOpenGlDX8Device.FogFactor(Sent(device), depth, 1f));
        });

    /// <summary>RANGEFOGENABLE, which retail sets where the caps have FOGRANGE (00921880).</summary>
    [Fact]
    public void The_distance_is_asked_for_with_its_state()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0f, Sent(device)[5].Y);
            device.SetRenderState(0x30, 1);
            Assert.Equal(1f, Sent(device)[5].Y);
        });

    [Fact]
    public void Without_a_vertex_mode_the_speculars_alpha_is_the_factor()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0x1C, 1);
            Assert.Equal(0.3f, EnbOpenGlDX8Device.FogFactor(Sent(device), 1000f, 0.3f));
        });

    [Fact]
    public void The_texture_factor_is_the_states_colour_and_white_by_default()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(Vector4.One, Sent(device)[2]);
            device.SetRenderState(0x3C, 0x80FF0033);
            Assert.Equal(new Vector4(1f, 0f, 0x33 / 255f, 0x80 / 255f), Sent(device)[2]);
        });

    /// <summary>A vs.1.1 program's fog is its oFog; one that writes none is drawn without.</summary>
    [Fact]
    public void A_vertex_shaders_fog_is_oFog()
    {
        static string Source(params uint[] tokens) => EnbOpenGlVs11Shader.Translate([0x20000000, 0x40030000, 0xFFFFFFFF],
            System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(tokens).ToArray()).VertexSource(true);
        // mov oPos, v0; mov oFog.x, v0.x
        Assert.Contains("vFog = oFog;", Source(0xFFFE0101, 0x01, 0xC00F0000, 0x90E40000, 0x01, 0xC0010001, 0x90000000, 0xFFFF));
        Assert.Contains("vFog = 1.0;", Source(0xFFFE0101, 0x01, 0xC00F0000, 0x90E40000, 0xFFFF));
    }
}
