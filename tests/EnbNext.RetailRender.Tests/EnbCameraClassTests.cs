using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbCameraClassTests
{
    private static EnbCameraClass Camera() => new()
    {
        ViewPlaneMin = new Vector2(-1, -1), ViewPlaneMax = new Vector2(1, 1), ZNear = 1, ZFar = 100,
    };

    [Fact]
    public void ConstructorWritesRetailDefaults()
    {
        var camera = new EnbCameraClass();
        Assert.Equal(0, camera.ProjectionType);
        Assert.Equal(Vector2.Zero, camera.ViewportMin);
        Assert.Equal(Vector2.One, camera.ViewportMax);
        Assert.Equal(4f / 3f, camera.AspectRatio);
        Assert.Equal(1f, camera.ZNear);
        Assert.Equal(1000f, camera.ZFar);
        Assert.False(camera.ProjectionValid);
        Assert.True(camera.TransformIsIdentity);
        Assert.Equal(-camera.ViewPlaneMax, camera.ViewPlaneMin);
        Assert.Equal(camera.ViewPlaneMax.X * 0.75f, camera.ViewPlaneMax.Y, 5);
        Assert.Equal((float)Math.Tan(0.4363323152065277), camera.ViewPlaneMax.X);
        Assert.Equal(0.4363323152065277, EnbCameraClass.DefaultViewAngle);
        Assert.Equal(8, camera.GetClassId());
    }

    [Fact]
    public void UpdateProjectionBuildsTheFrustumOnceFromTheViewPlane()
    {
        var camera = Camera();
        camera.ViewportMin = new Vector2(5, 5);
        camera.UpdateProjection();
        Assert.True(camera.ProjectionValid);
        Assert.Equal(new Vector3(1, -1, -1), camera.Frustum.Corners[0]);
        camera.ZNear = 5;
        camera.UpdateProjection();
        Assert.Equal(-1f, camera.Frustum.Corners[0].Z);
    }

    [Fact]
    public void SetTransformAndSetPositionRebuildIt()
    {
        var camera = Camera();
        camera.UpdateProjection();
        camera.SetPosition(new Vector3(0, 0, 10));
        Assert.False(camera.ProjectionValid);
        camera.UpdateProjection();
        Assert.Equal(9f, camera.Frustum.Corners[0].Z);
        var moved = EnbMatrix3D.Identity; moved.M34 = 20;
        camera.SetTransform(moved);
        Assert.False(camera.ProjectionValid);
        camera.UpdateProjection();
        Assert.Equal(19f, camera.Frustum.Corners[0].Z);
    }

    [Fact]
    public void CloneCopiesTheCamera()
    {
        var camera = Camera();
        camera.UpdateProjection();
        var clone = Assert.IsType<EnbCameraClass>(camera.Clone());
        Assert.NotSame(camera, clone);
        Assert.Equal(camera.ViewPlaneMax, clone.ViewPlaneMax);
        Assert.Equal(camera.ZFar, clone.ZFar);
        Assert.NotSame(camera.Frustum, clone.Frustum);
        Assert.Equal(camera.Frustum.Corners, clone.Frustum.Corners);
        Assert.Equal(1, clone.RefCount);
    }
}
