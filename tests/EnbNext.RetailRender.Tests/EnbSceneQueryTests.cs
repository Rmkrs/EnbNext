using System.Numerics;
using EnbNext.RetailRender.Tests.DrawTrace;

namespace EnbNext.RetailRender.Tests;

// SimpleSceneClass vt+0x44 Compute_Point_Visibility 00966010: one mask-4 ray from the camera's translation to the point
// over the render list; 1.0f when nothing hit (the fraction still 1.0f), else 0.0f.
[Collection("RetailRenderStatics")]
public sealed class EnbSceneQueryTests
{
    // The fixture's one triangle (1, 0, 0), (0, 1, 0), (0, 0, 1): the plane x + y + z = 1.
    private static EnbMeshClass Triangle(int collisionType)
    {
        var factory = new TestFileFactory();
        factory.Files["shiproot.w3d"] = new ByteFile(NewPathStaticMeshesTests.FixtureFile());
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.Load3DAssets("shiproot.w3d");
        var mesh = (EnbMeshClass)manager.CreateRenderObj("SHIPROOT.SHIPMESH")!;
        mesh.SetCollisionType(collisionType);
        return mesh;
    }

    private static EnbRenderInfoClass CameraAt(Vector3 position)
    {
        var camera = new EnbCameraClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = position.X; m.M24 = position.Y; m.M34 = position.Z;
        camera.SetTransform(m);
        return new EnbRenderInfoClass(camera);
    }

    [Fact]
    public void APointBehindATriangleIsHiddenAndOneInFrontOrBesideItIsVisible()
    {
        var scene = new EnbSimpleSceneClass();
        scene.AddRenderObject(Triangle(0xFF));
        var rinfo = CameraAt(new Vector3(0.25f, 0.25f, 5f));
        Assert.Equal(0f, scene.ComputePointVisibility(ref rinfo, new Vector3(0.25f, 0.25f, -5f)));
        // The segment ends at z = 2, before the plane (z = 0.5 there): no hit.
        Assert.Equal(1f, scene.ComputePointVisibility(ref rinfo, new Vector3(0.25f, 0.25f, 2f)));
        // Beside the triangle.
        Assert.Equal(1f, scene.ComputePointVisibility(ref rinfo, new Vector3(0.9f, 0.9f, -5f)));
    }

    [Fact]
    public void OnlyObjectsOfCollisionType4Block()
    {
        var scene = new EnbSimpleSceneClass();
        scene.AddRenderObject(Triangle(0xFF & ~4));
        var rinfo = CameraAt(new Vector3(0.25f, 0.25f, 5f));
        Assert.Equal(1f, scene.ComputePointVisibility(ref rinfo, new Vector3(0.25f, 0.25f, -5f)));
        scene.AddRenderObject(Triangle(4));
        Assert.Equal(0f, scene.ComputePointVisibility(ref rinfo, new Vector3(0.25f, 0.25f, -5f)));
    }

    [Fact]
    public void AnEmptySceneSeesEverythingThroughTheSceneSlot()
    {
        IEnbSceneClass scene = new EnbSimpleSceneClass();
        var ri60_59 = CameraAt(Vector3.Zero);
        Assert.Equal(1f, scene.ComputePointVisibility(ref ri60_59, new Vector3(3f, -2f, 7f)));
    }
}
