using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The adapter gives the same surface and D3D8 object each time with a reference more, as D3D8 does, and the retail
/// callers give them back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSurfaceReferenceTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void A_level_is_one_surface_and_keeps_its_texture()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0, device.CreateTexture(8, 4, 2, 0, 21, 1, out var texture));
            var level = texture!.GetSurfaceLevel(1);
            Assert.Same(level, texture.GetSurfaceLevel(1));
            Assert.NotSame(level, texture.GetSurfaceLevel(0));
            Assert.Equal(3u, texture.Release());
            level.Release();
            level.Release();
            Assert.DoesNotContain("DeleteTexture 1", Calls);
            level.Release();
            Assert.Contains("DeleteTexture 1", Calls);
        });

    [Fact]
    public void The_depth_stencil_and_the_back_buffer_are_one_object_each()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var depth = Assert.IsType<EnbOpenGlDX8Device.DepthStencilSurface>(device.GetDepthStencilSurface());
            Assert.Same(depth, device.GetDepthStencilSurface());
            Assert.Equal(3, depth.References);
            var back = Assert.IsType<EnbOpenGlDX8Device.BackBufferSurface>(device.GetBackBuffer(0, 0));
            Assert.Same(back, device.GetRenderTarget());
            Assert.Equal(3, back.References);
        });

    [Fact]
    public void The_clear_and_the_target_switch_give_back_what_they_take()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var dx8 = new EnbDX8Wrapper(device) { Caps = EnbNext.RetailRender.Tests.TestCaps.Make() };
            var depth = (EnbOpenGlDX8Device.DepthStencilSurface)device.GetDepthStencilSurface()!;
            var back = (EnbOpenGlDX8Device.BackBufferSurface)device.GetBackBuffer(0, 0)!;
            dx8.Clear(true, true, default, 1f, 0);
            Assert.Equal(2, depth.References);
            Assert.Equal(0, device.CreateTexture(8, 8, 1, EnbOpenGlDX8Texture.UsageRenderTarget, 21, 0, out var texture));
            var level = texture!.GetSurfaceLevel(0);
            dx8.SetRenderTargetSurface(level, false);
            level.Release();
            Assert.Equal((3, 3), (depth.References, back.References)); // C00670 and C0066C
            // The texture's own reference, C00664's and the device's.
            Assert.Equal(4u, texture.AddRef());
            texture.Release();
            dx8.SetRenderTargetSurface(null, false);
            // The back buffer and its depth-stencil are the device's target now; the texture is the caller's alone.
            Assert.Equal((3, 3), (depth.References, back.References));
            Assert.Equal(0u, texture.Release());
        });

    [Fact]
    public void D3DX_releases_the_d3d8_object()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var d3d = Assert.IsType<EnbOpenGlD3D8>(device.GetDirect3D());
            Assert.Equal(2u, d3d.References);
            Assert.Equal(0, EnbD3DX.CreateTexture(device, 8, 8, 1, 0, 21, 1, out _));
            Assert.Equal(2u, d3d.References);
            Assert.Same(d3d, device.GetDirect3D());
        });

    [Fact]
    public void An_image_surface_frees_its_pixels_with_the_last_reference()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var surface = device.CreateImageSurface(4, 2, 21)!;
            surface.AddRef();
            surface.Release();
            Assert.Equal(32, surface.LockRect(null, 0, out _).Length);
            surface.Release();
            Assert.Equal(0u, surface.GetDesc().Size);
        });
}
