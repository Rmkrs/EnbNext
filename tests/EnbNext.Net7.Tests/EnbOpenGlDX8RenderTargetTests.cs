using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The OpenGL adapter's IDirect3DDevice8 +0x7C SetRenderTarget and +0x80 GetRenderTarget, with one framebuffer
/// object per render-target texture made when the texture is made.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlDX8RenderTargetTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void ARenderTargetTextureMakesItsFramebufferOnce()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            gl.BindFramebuffer(0x8D40, 7);
            Calls.Clear();
            var texture = device.MakeTexture(128, 64, 1, EnbOpenGlDX8Texture.UsageRenderTarget,
                EnbOpenGlDX8Texture.A8R8G8B8, 0);
            Assert.NotEqual(0, texture.Framebuffer);
            Assert.Equal([$"BindTexture DE1 {texture.Name}", "TexImage2D 0 8058 128 64 1908 1401",
                $"BindFramebuffer 8D40 {texture.Framebuffer}", $"FramebufferTexture2D 8D40 8CE0 DE1 {texture.Name} 0",
                "BindFramebuffer 8D40 7"], Calls);
            Assert.Equal(1u, texture.GetLevelDesc(0).Usage);
            var plain = device.MakeTexture(16, 16, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            Assert.Equal(0, plain.Framebuffer);
        });

    [Fact]
    public void SwitchingBindsTheTargetsFramebufferAndBackTheHostsOwn()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var back = device.GetRenderTarget();
            Assert.Same(back, device.GetRenderTarget());
            device.SetBackBufferSize(new EnbDX8PresentParameters { BackBufferWidth = 800, BackBufferHeight = 600 });
            device.SetViewport(new EnbDX8Viewport { X = 10, Y = 20, Width = 80, Height = 60, MinZ = 0f, MaxZ = 0.5f });
            gl.BindFramebuffer(0x8D40, 3);
            var texture = device.MakeTexture(128, 64, 1, EnbOpenGlDX8Texture.UsageRenderTarget,
                EnbOpenGlDX8Texture.A8R8G8B8, 0);
            var surface = texture.GetSurfaceLevel(0);
            Calls.Clear();
            device.SetRenderTarget(surface, null);
            Assert.Equal(["ActiveTexture 84C0", "BindTexture DE1 0", "ActiveTexture 84C1", "BindTexture DE1 0",
                $"BindFramebuffer 8D40 {texture.Framebuffer}", "FrontFace 900", "Viewport 0 0 128 64", "DepthRange 0 1"], Calls);
            Assert.Same(surface, device.GetRenderTarget());
            Calls.Clear();
            device.SetRenderTarget(back, device.GetDepthStencilSurface());
            // D3D8 sets the whole of the back buffer, not what was set before the texture.
            Assert.Equal(["BindFramebuffer 8D40 3", "FrontFace 901", "Viewport 0 0 800 600"], Calls);
            Assert.Same(back, device.GetRenderTarget());
            Calls.Clear();
            device.SetViewport(new EnbDX8Viewport { X = 10, Y = 20, Width = 80, Height = 60, MinZ = 0f, MaxZ = 0.5f });
            Calls.Clear();
            device.SetRenderTarget(back, null); // also without a change of the target
            Assert.Equal(["Viewport 0 0 800 600", "DepthRange 0 1"], Calls);
        });

    /// <summary>The device lets go of the depth-stencil of the target before, and a ZBIAS that is set gets the unit of the new one.</summary>
    [Fact]
    public void AnotherTargetReleasesTheDepthBeforeAndSetsTheUnitOfZbias()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var back = device.GetRenderTarget();
            var texture = device.MakeTexture(32, 32, 1, EnbOpenGlDX8Texture.UsageRenderTarget, EnbOpenGlDX8Texture.A8R8G8B8, 0);
            var depth = device.MakeTexture(32, 32, 1, 2, 0x50, 0); // D16
            var surface = depth.GetSurfaceLevel(0);
            device.SetRenderState(0x2F, 2);
            Calls.Clear();
            device.SetRenderTarget(texture.GetSurfaceLevel(0), surface);
            Assert.Contains("PolygonOffset 0 -4", Calls);
            surface.Release();
            depth.Release();
            Assert.DoesNotContain($"DeleteTexture {depth.Name}", Calls); // the device holds it
            int name = depth.Name;
            Calls.Clear();
            device.SetRenderTarget(back, null);
            Assert.Contains("PolygonOffset 0 -168", Calls);
            Assert.Contains($"DeleteTexture {name}", Calls);
        });

    /// <summary>A stage that still has the texture that is drawn into does not bind it.</summary>
    [Fact]
    public void AStageDoesNotReadTheBoundTarget()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var texture = device.MakeTexture(32, 32, 1, EnbOpenGlDX8Texture.UsageRenderTarget, EnbOpenGlDX8Texture.A8R8G8B8, 0);
            device.SetTexture(0, texture);
            var back = device.GetRenderTarget();
            device.SetRenderTarget(texture.GetSurfaceLevel(0), null);
            Calls.Clear();
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.DoesNotContain($"BindTexture DE1 {texture.Name}", Calls);
            device.SetRenderTarget(back, null);
            Calls.Clear();
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.Contains($"BindTexture DE1 {texture.Name}", Calls);
        }, stagesLocation: 30);

    [Fact]
    public void OtherSurfacesAndTheWindowsDepthAreRefused()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var texture = device.MakeTexture(32, 32, 1, EnbOpenGlDX8Texture.UsageRenderTarget,
                EnbOpenGlDX8Texture.A8R8G8B8, 0);
            var plain = device.MakeTexture(32, 32, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            var bound = device.GetRenderTarget();
            Calls.Clear();
            device.SetRenderTarget(texture.GetSurfaceLevel(0), device.GetDepthStencilSurface());
            device.SetRenderTarget(plain.GetSurfaceLevel(0), null);
            device.SetRenderTarget(bound, plain.GetSurfaceLevel(0));
            Assert.Empty(Calls);
            Assert.Same(bound, device.GetRenderTarget());
        });
}
