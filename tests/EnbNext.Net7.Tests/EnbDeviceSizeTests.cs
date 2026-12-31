using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>00923B80 and what the live host gives it: the size the viewport and the clear of a frame have.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbDeviceSizeTests
{
    [Fact]
    public void A_bound_target_gives_its_own_size_and_the_display_keeps_the_resolution()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 1024, BackBufferHeight = 768 });
            var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ResolutionWidth = 1024, ResolutionHeight = 768 };
            (int, int) Size() { dx8.GetRenderTargetResolution(out int w, out int h); return (w, h); }
            Assert.Equal((1024, 768), Size());
            Assert.Equal(0, device.CreateTexture(128, 64, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var texture));
            var surface = texture!.GetSurfaceLevel(0);
            dx8.SetRenderTargetSurface(surface, false);
            Assert.Equal((128, 64), Size());
            Assert.Equal((1024, 768), (dx8.DisplayWidth, dx8.DisplayHeight));
            var camera = new EnbCameraClass { ViewportMin = new Vector2(0.25f, 0.5f), ViewportMax = Vector2.One };
            camera.Apply(dx8);
            Assert.Contains("Viewport 32 32 96 32", EnbOpenGlDX8DeviceTests.Calls);
            dx8.SetRenderTargetSurface(null, false);
            Assert.Equal((1024, 768), Size());
        });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_windows_size_and_a_new_one_reach_the_viewport_and_the_clear()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), device);
            host.CreateDevice(new EnbOpenGlD3D8(gl, device), 640, 480, EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
            Assert.Equal((640u, 480u, 1, 0x47u), (host.Dx8.PresentParameters.BackBufferWidth, host.Dx8.PresentParameters.BackBufferHeight,
                host.Dx8.PresentParameters.Windowed, host.Dx8.PresentParameters.AutoDepthStencilFormat));
            void Frame(int width, int height)
            {
                calls.Clear();
                EnbWW3D.BeginRender(true, true, Vector3.UnitZ, null);
                Assert.Equal($"Viewport 0 0 {width} {height}", calls.First(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
                int clear = calls.FindIndex(c => c.StartsWith("Clear ", StringComparison.Ordinal));
                Assert.True(clear > 0);
                Assert.DoesNotContain(calls, c => c.StartsWith("Scissor", StringComparison.Ordinal)); // the whole target
                calls.Clear();
                EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, false, Vector3.Zero);
                // Sent when it differs or not: the last one is the whole target.
                Assert.Equal($"Viewport 0 0 {width} {height}", calls.Last(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
                EnbWW3D.EndRender(false);
            }
            Frame(640, 480);
            host.Resize(640, 480); // the same size: no reset
            Assert.Equal(0, host.Dx8.PresentedFrames);
            host.Dx8.PresentedFrames = 5;
            host.Resize(800, 600);
            Assert.Equal(0, host.Dx8.PresentedFrames); // the reset clears C006A4
            Assert.Equal((800u, 600u), (host.Dx8.PresentParameters.BackBufferWidth, host.Dx8.PresentParameters.BackBufferHeight));
            Assert.Equal((800f, 600f), (EnbRender2DRenderer.ScreenResolution.Right, EnbRender2DRenderer.ScreenResolution.Bottom));
            Frame(800, 600);
        });
}
