using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the adapter does with a call D3D8 refuses: D3DERR_INVALIDCALL where the seam has a result, else nothing, and
/// no exception; and the depth textures 00925DD0 asks for.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlDX8RefusedCallTests
{
    private const int InvalidCall = unchecked((int)0x8876086C);
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void Refused_calls_reach_no_gl_call()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var vertices = device.CreateVertexBuffer(64, 0, 0x152, 0);
            var indices = device.CreateIndexBuffer(12, 0, 101, 0);
            Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1); // no stream, no indices
            device.SetStreamSource(1, vertices, 32);
            device.SetVertexShader(0x7F);
            device.DeleteVertexShader(0x7F);
            device.SetTransform(0x101, System.Numerics.Matrix4x4.Identity);
            Assert.Equal(default, device.GetTransform(0x101));
            device.SetTexture(0, new EnbNext.RetailRender.Tests.RecordingDX8Device.Texture());
            Assert.Null(device.StageTexture(0));
            Assert.Null(device.CreateImageSurface(4, 6, 0x31545844));
            Assert.Null(device.CreateImageSurface(0, 4, 21));
            Assert.Equal(InvalidCall, ((IEnbDX8Device)device).CreateVertexShader([0xFFFFFFFF], [1, 2, 3, 4], out uint handle, 0));
            Assert.Equal(0u, handle);
            Assert.Empty(Calls);
            device.SetStreamSource(0, vertices, 32);
            device.SetIndices(indices, 0);
            Calls.Clear();
            device.DrawIndexedPrimitive(1, 0, 3, 0, 1);
            device.DrawIndexedPrimitive(7, 0, 3, 0, 1);
            Assert.Empty(Calls);
        });

    [Theory]
    [InlineData(2, 3, 1, 6)]
    [InlineData(3, 3, 3, 4)]
    [InlineData(4, 3, 4, 9)]
    [InlineData(5, 3, 5, 5)]
    [InlineData(6, 3, 6, 5)]
    public void Every_indexed_primitive_type_has_its_gl_mode(int type, int primitives, int mode, int count)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetStreamSource(0, device.CreateVertexBuffer(64, 0, 0x152, 0), 32);
            device.SetIndices(device.CreateIndexBuffer(64, 0, 101, 0), 0);
            device.DrawIndexedPrimitive(type, 0, 9, 0, primitives);
            Assert.Equal($"DrawElements {mode} {count} 1403 0", Calls[^1]);
        });

    [Theory]
    [InlineData(5u, 6u, "BlendFunc 302 303")]
    [InlineData(11u, 1u, "BlendFunc 308 0")]
    [InlineData(10u, 2u, "BlendFunc 307 1")]
    [InlineData(12u, 1u, "BlendFunc 302 303")]
    [InlineData(13u, 1u, "BlendFunc 303 302")]
    [InlineData(14u, 1u, null)]
    [InlineData(1u, 12u, null)]
    public void Blend_factors(uint source, uint destination, string? call)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.SetRenderState(0x14, destination);
            Calls.Clear();
            device.SetRenderState(0x13, source);
            Assert.Equal(call is null ? [] : [call], Calls);
        });

    [Fact]
    public void A_dxt_rect_is_locked_at_its_first_block()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0, device.CreateTexture(16, 8, 1, 0, EnbOpenGlDX8Texture.Dxt5, 1, out var texture));
            var rect = texture!.GetSurfaceLevel(0).LockRect(new EnbD3DXRect(8, 4, 16, 8), 0, out int pitch);
            Assert.Equal((64, 128 - 64 - 32), (pitch, rect.Length));
        });

    [Theory]
    [InlineData(0x46u, "TexImage2D 0 81A5 8 4 1902 1403")]
    [InlineData(0x47u, "TexImage2D 0 8CAC 8 4 1902 1406")]
    [InlineData(0x4Bu, "TexImage2D 0 88F0 8 4 84F9 84FA")]
    [InlineData(0x4Du, "TexImage2D 0 81A6 8 4 1902 1405")]
    [InlineData(0x50u, "TexImage2D 0 81A5 8 4 1902 1403")]
    [InlineData(0x49u, null)]
    [InlineData(0x4Fu, null)]
    public void Depth_textures_are_made_as_they_are_offered(uint format, string? image)
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var d3d = new EnbOpenGlD3D8(gl, device);
            Assert.Equal(image is not null, d3d.CheckDeviceFormat(0, 1, 22, 2, 3, format));
            Assert.Equal(image is not null, d3d.CheckDepthStencilMatch(0, 1, 22, 21, format));
            Assert.False(d3d.CheckDeviceFormat(0, 1, 22, 0, 3, format));
            Assert.Equal(image is null ? InvalidCall : 0, device.CreateTexture(8, 4, 1, 2, format, 0, out var texture));
            Assert.Equal(InvalidCall, device.CreateTexture(8, 4, 1, 0, format, 0, out _));
            Assert.Equal(InvalidCall, device.CreateTexture(8, 4, 1, 2, 21, 0, out _));
            if (image is null) return;
            Assert.Contains(image, Calls);
            Assert.True(texture!.GetSurfaceLevel(0).LockRect(null, 0, out _).IsEmpty);
        });

    [Fact]
    public void A_depth_texture_goes_on_the_targets_framebuffer_and_a_depth_clear_needs_one()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0, device.CreateTexture(8, 8, 1, 1, 21, 0, out var color));
            Assert.Equal(0, device.CreateTexture(8, 8, 1, 2, 0x4B, 0, out var depth));
            Assert.Equal(0, device.CreateTexture(4, 8, 1, 2, 0x4B, 0, out var small));
            var target = color!.GetSurfaceLevel(0);
            var stencil = depth!.GetSurfaceLevel(0);
            int name = ((EnbOpenGlDX8Texture)depth).Name;
            Calls.Clear();
            device.SetRenderTarget(target, small!.GetSurfaceLevel(0));
            Assert.Empty(Calls);
            device.SetRenderTarget(target, stencil);
            Assert.Contains($"FramebufferTexture2D 8D40 8D00 DE1 {name} 0", Calls);
            Assert.Contains($"FramebufferTexture2D 8D40 8D20 DE1 {name} 0", Calls);
            Assert.Same(stencil, device.GetDepthStencilSurface());
            Calls.Clear();
            device.Clear(3, 0, 1f, 0);
            Assert.Contains("Clear 4100", Calls);
            device.SetRenderTarget(target, null);
            Assert.Contains("FramebufferTexture2D 8D40 8D00 DE1 0 0", Calls);
            Assert.Null(device.GetDepthStencilSurface());
            Calls.Clear();
            device.Clear(3, 0, 1f, 0);
            Assert.Empty(Calls);
            device.Clear(1, 0, 1f, 0);
            Assert.Contains("Clear 4000", Calls);
        });
}
