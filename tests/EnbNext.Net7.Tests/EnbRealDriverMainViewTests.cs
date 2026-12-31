using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frame bracket of the live view on the graphics card: WW3DBeginRender and WW3DRenderScene at the size the live host
/// gives the device.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbRealDriverMainViewTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void The_clear_and_the_scene_reach_all_four_corners_also_after_a_resize()
    {
        driver.Run(s =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), s.Device);
            host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
            s.CheckErrors("the device create");
            var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
            var scene = new EnbSimpleSceneClass();
            scene.AddRenderObject(mesh);
            scene.Ambient = Vector3.One;

            // The size is that of the window's lower left part after the resize: the window itself stays.
            void Frame(int width, int height)
            {
                int top = s.Height - height;
                (int X, int Y)[] corners = [(0, top), (width - 1, top), (0, s.Height - 1), (width - 1, s.Height - 1)];
                s.Gl.ClearColor(0, 0, 0, 0);
                s.Gl.Clear(0x4000);
                EnbWW3D.BeginRender(true, true, new Vector3(0f, 1f, 0f), null);
                var p = s.Window();
                foreach (var (x, y) in corners) Assert.Equal(0x00FF00u, p[x, y] & 0xFFFFFF);
                // The file's triangle, its counter-clockwise side turned to the camera, far larger than the view: every corner looks at it.
                mesh.SetTransform(new EnbMatrix3D { M12 = 1000, M23 = 1000, M31 = 1000, M34 = -10 });
                EnbWW3D.RenderScene(scene, new EnbCameraClass(), false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
                s.CheckErrors("the frame");
                p = s.Window();
                foreach (var (x, y) in corners) Assert.True((p[x, y] & 0xFFFFFF) != 0x00FF00, $"{width} x {height}: the mesh does not reach ({x}, {y})");
                // Beyond the size there is only what the clear left (it covers the whole target).
                if (width < s.Width) Assert.Equal(0x00FF00u, p[width, s.Height - 1] & 0xFFFFFF);
                if (top > 0) Assert.Equal(0x00FF00u, p[0, top - 1] & 0xFFFFFF);
            }
            Frame(s.Width, s.Height);
            host.Resize(400, 300);
            s.CheckErrors("the resize");
            Frame(400, 300);
        });
    }
}
