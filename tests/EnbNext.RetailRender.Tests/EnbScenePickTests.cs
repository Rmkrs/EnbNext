using System.Numerics;
using EnbNext.RetailRender.Tests.DrawTrace;

namespace EnbNext.RetailRender.Tests;

// IntersectionClass picks 00966500 / 009671B0 and RenderObjClass Intersect 009422E0 / Intersect_Sphere_Quick 009426A0
// against the fixture's one triangle (1, 0, 0), (0, 1, 0), (0, 0, 1): the plane x + y + z = 1.
[Collection("RetailRenderStatics")]
public sealed class EnbScenePickTests
{
    private static EnbMeshClass Triangle()
    {
        var factory = new TestFileFactory();
        factory.Files["shiproot.w3d"] = new ByteFile(NewPathStaticMeshesTests.FixtureFile());
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.Load3DAssets("shiproot.w3d");
        var mesh = (EnbMeshClass)manager.CreateRenderObj("SHIPROOT.SHIPMESH")!;
        mesh.SetCollisionType(0xFF);
        return mesh;
    }

    private static EnbCameraClass CameraAt(Vector3 position)
    {
        var camera = new EnbCameraClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = position.X; m.M24 = position.Y; m.M34 = position.Z;
        camera.SetTransform(m);
        return camera;
    }

    private static EnbIntersectionClass Ray(Vector3 origin, Vector3 direction, float maxDistance) => new()
    {
        RayLocation = origin,
        RayDirection = direction,
        MaxDistance = maxDistance,
    };

    [Fact]
    public void IntersectHitsTheTriangleAndFillsTheResult()
    {
        var mesh = Triangle();
        var ray = Ray(new Vector3(0.25f, 0.25f, 5f), new Vector3(0f, 0f, -1f), 1000f);
        ray.IntersectionNormal = Vector3.Zero;
        var result = new EnbIntersectionResultClass();
        Assert.True(mesh.Intersect(ref ray, ref result));
        Assert.True(result.Intersects);
        Assert.Equal(1, result.IntersectionType);
        Assert.Same(mesh, result.IntersectedRenderObject);
        Assert.Equal(mesh.Transform, result.ModelMatrix);
        Assert.Equal(0.25f, result.Intersection.X, 4);
        Assert.Equal(0.25f, result.Intersection.Y, 4);
        Assert.Equal(0.5f, result.Intersection.Z, 3);
        // The normal pointer (+0x0C) receives the triangle's plane normal.
        Assert.NotEqual(Vector3.Zero, ray.IntersectionNormal!.Value);
    }

    [Fact]
    public void TheQuickSphereTestStoresRangeAndDiscriminantAndGatesTheCast()
    {
        var mesh = Triangle();
        var sphere = mesh.GetBoundingSphere();
        var origin = new Vector3(0.25f, 0.25f, 5f);
        var result = new EnbIntersectionResultClass();
        var quick = Ray(origin, new Vector3(0f, 0f, -1f), 1000f);
        Assert.True(mesh.IntersectSphereQuick(ref quick, ref result));
        Assert.Equal(5f - sphere.Center.Z, result.Range, 5);
        Assert.True(result.SphereDiscriminant >= 0f);
        // Far beside the sphere: the quick test fails, so Intersect does not cast and clears byte +0x5C.
        var away = Ray(new Vector3(500f, 0f, 5f), new Vector3(0f, 0f, -1f), 1000f);
        var missed = new EnbIntersectionResultClass { Intersects = true };
        Assert.False(mesh.Intersect(ref away, ref missed));
        Assert.False(missed.Intersects);
        Assert.True(missed.SphereDiscriminant < 0f);
        Assert.Null(missed.IntersectedRenderObject);
    }

    [Fact]
    public void ARayInsideTheSphereThatMissesTheTriangleIsNoHit()
    {
        var mesh = Triangle();
        var ray = Ray(new Vector3(0.25f, 0.25f, 5f), new Vector3(0f, 0f, 1f), 1000f);
        var result = new EnbIntersectionResultClass();
        Assert.False(mesh.Intersect(ref ray, ref result));
        Assert.False(result.Intersects);
        Assert.Null(result.IntersectedRenderObject);
    }

    [Fact]
    public void TheScreenCentreRayRunsDownTheCameraAxis()
    {
        var mesh = Triangle();
        var camera = CameraAt(new Vector3(0.25f, 0.25f, 5f));
        var pick = new EnbIntersectionClass();
        Assert.True(pick.IntersectScreenPointRenderObject(0.5f, 0.5f, camera, mesh));
        Assert.Equal(0.5f, pick.ScreenX);
        Assert.Equal(0.5f, pick.ScreenY);
        Assert.Equal(new Vector3(0.25f, 0.25f, 5f), pick.RayLocation);
        Assert.Equal(0f, pick.RayDirection.X, 6);
        Assert.Equal(0f, pick.RayDirection.Y, 6);
        Assert.Equal(-1f, pick.RayDirection.Z, 5);
        Assert.Equal(camera.ZFar, pick.MaxDistance);
        // No result given: the pick's own result (+0x20) is filled.
        Assert.Same(mesh, pick.Result.IntersectedRenderObject);
        Assert.Equal(0.5f, pick.Result.Intersection.Z, 3);
    }

    [Fact]
    public void TheScreenCornersPointLeftAndUp()
    {
        var camera = CameraAt(Vector3.Zero);
        var pick = new EnbIntersectionClass();
        var result = new EnbIntersectionResultClass();
        pick.IntersectScreenPointRenderObject(0f, 0f, camera, Triangle(), ref result);
        camera.GetProjectionBounds(out var min, out var max);
        // a = ((0 - 0) + 0.5) * w * -1, b = ((0 - 0.5) - 0) * h * -1; the direction (a, b, -1) normalised.
        float a = 0.5f * (max.X - min.X) * -1f;
        float b = -0.5f * (max.Y - min.Y) * -1f;
        var expected = Vector3.Normalize(new Vector3(a, b, -1f));
        Assert.True(pick.RayDirection.X < 0f);
        Assert.True(pick.RayDirection.Y > 0f);
        Assert.Equal(expected.X, pick.RayDirection.X, 4);
        Assert.Equal(expected.Y, pick.RayDirection.Y, 4);
        Assert.Equal(expected.Z, pick.RayDirection.Z, 4);
    }

    [Fact]
    public void TheHierarchyPickReturnsTheHitSubObjectFirst()
    {
        var mesh = Triangle();
        var collection = new EnbCollectionClass();
        collection.AddSubObject(mesh);
        var camera = CameraAt(new Vector3(0.25f, 0.25f, 5f));
        var pick = new EnbIntersectionClass();
        Assert.Same(mesh, pick.IntersectScreenPointHierarchy(0.5f, 0.5f, camera, collection));
        var away = CameraAt(new Vector3(500f, 500f, 5f));
        Assert.Null(pick.IntersectScreenPointHierarchy(0.5f, 0.5f, away, collection));
    }
}
