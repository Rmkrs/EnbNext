using System.Numerics;
using EnbNext.Assets;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

/// <summary>One retail host per process: the window alone gives the resolution, every view draws on the same device.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOneRetailHostTests
{
    internal static string ClientExecutable => EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath;

    internal static EnbRetailStaticMeshesTests.Files Box => new("box.w3d", EnbRetailStaticMeshesTests.BoxFile());
}

/// <summary>The same on the graphics card.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbOneRetailHostRealDriverTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void The_window_and_a_small_views_target_are_filled_in_alternating_frames_also_by_a_new_host()
    {
        driver.Run(s =>
        {
            var target = new EnbOpenGlScannerFramebuffer();
            try
            {
                // Twice: the second host is the one after a change of the graphics card.
                for (int round = 0; round < 2; round++)
                {
                    Assert.True(EnbRetailHost.Start(s.Gl, EnbOneRetailHostTests.Box, EnbOneRetailHostTests.ClientExecutable, null, s.Width, s.Height), EnbRetailHost.Diagnostic);
                    s.CheckErrors("the start");
                    var host = EnbRetailHost.Current!;
                    var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
                    // Its counter-clockwise side turned to the camera and far larger than the view: every corner looks at it.
                    var world = Matrix4x4.CreateScale(1000f) * Matrix4x4.CreateRotationZ(MathF.PI) * Matrix4x4.CreateTranslation(10, 0, 0);
                    void Frame(int framebuffer, int width, int height)
                    {
                        s.Gl.BindFramebuffer(0x8D40, framebuffer);
                        s.Gl.Disable(0x0C11);
                        s.Gl.DepthMask(1);
                        s.Gl.ClearColor(0, 1, 0, 1);
                        s.Gl.Clear(0x4100);
                        s.Gl.UseProgram(EnbRetailHost.Program);
                        EnbRetailStaticMeshesTests.BeginFrame(host, width, height);
                        host.Render(mesh, world);
                        host.Flush();
                        s.CheckErrors("the frame");
                        foreach (var (x, y) in new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1) })
                            Assert.True((Read(s.Gl, x, y) & 0xFFFFFF) != 0x00FF00, $"round {round}, {width} x {height}: the mesh does not reach ({x}, {y})");
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        Frame(0, s.Width, s.Height);
                        int small = target.BeginScene(s.Gl, 0, 200, 100);
                        Frame(small, 200, 100);
                        s.Gl.BindFramebuffer(0x8D40, 0);
                    }
                    EnbRetailHost.Stop();
                    s.CheckErrors("the end");
                }
            }
            finally
            {
                EnbRetailHost.Stop();
                target.Deinitialize(s.Gl);
                s.Gl.BindFramebuffer(0x8D40, 0);
            }
        });
    }

    private static unsafe uint Read(EnbGlApi gl, int x, int y)
    {
        uint pixel;
        gl.ReadPixels(x, y, 1, 1, 0x1908, 0x1401, &pixel);
        return pixel;
    }
}
