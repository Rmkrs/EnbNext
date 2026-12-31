using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>After the Engine's WW3D init (00917660) and the device create tail 00921EF0 WW3D can render: 00BFAE4C, the sorting and the static-sort renderers are set, and a WW3DRenderScene
/// draws a test object.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbWW3DLiveInitTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void EngineInitAndDeviceCreateMakeWW3DRenderAndATestObjectDraws()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), device);
            var d3d = new EnbOpenGlD3D8(gl, device);
            host.CreateDevice(d3d, 640, 480, EnbMissingTexture.Load(paths.ClientExecutablePath));
            Assert.True(EnbWW3D.Initialized);
            Assert.NotNull(EnbWW3D.SortingRenderer);
            Assert.NotNull(EnbWW3D.StaticSortList);
            Assert.NotNull(EnbWW3D.MeshRenderer);

            // A WW3DRenderScene of a scene holding the box draws it.
            var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
            mesh.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = -10 });
            var scene = new EnbSimpleSceneClass();
            scene.AddRenderObject(mesh);
            var camera = new EnbCameraClass();
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
            Assert.Contains(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("DrawElements", StringComparison.Ordinal));
        });
}
