using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbScreenSizeTests
{
    private static TestRenderObjClass Sphere(Vector3 center, float radius)
    {
        var obj = new TestRenderObjClass();
        obj.Sphere = new EnbSphereClass { Center = center, Radius = radius };
        obj.Bits |= EnbRenderObjBits.BoundsValid;
        return obj;
    }

    private static float Expected(float radius, float distance, float viewportWidth = 1f)
    {
        var camera = new EnbCameraClass();
        float w = camera.ViewPlaneMax.X - camera.ViewPlaneMin.X, h = camera.ViewPlaneMax.Y - camera.ViewPlaneMin.Y;
        float sx = viewportWidth / w, sy = 1f / h;
        float s = radius / distance;
        return s * s * sy * sx * 3.1415927f;
    }

    [Fact]
    public void ProjectionBoundsAreTheViewPlane()
    {
        var camera = new EnbCameraClass();
        camera.GetProjectionBounds(out var min, out var max);
        Assert.Equal(camera.ViewPlaneMin, min);
        Assert.Equal(camera.ViewPlaneMax, max);
        float t = (float)Math.Tan(EnbCameraClass.DefaultViewAngle);
        Assert.Equal(-t, min.X);
    }

    [Fact]
    public void ASphereTenUnitsAway()
    {
        float size = Sphere(new Vector3(10, 0, 0), 1).GetScreenSize(new EnbCameraClass());
        Assert.Equal(Expected(1, 10), size);
        Assert.Equal(0.01f * 3.1415927f / ((new EnbCameraClass().ViewPlaneMax.X * 2) * (new EnbCameraClass().ViewPlaneMax.Y * 2)), size, 1e-6f);
    }

    [Fact]
    public void ASphereOnTheCameraIsZero()
        => Assert.Equal(0f, Sphere(Vector3.Zero, 1).GetScreenSize(new EnbCameraClass()));

    [Fact]
    public void MovingTheCameraChangesTheDistance()
    {
        var camera = new EnbCameraClass();
        var moved = EnbMatrix3D.Identity; moved.M14 = 5f;
        camera.SetTransform(moved);
        Assert.Equal(Expected(1, 5), Sphere(new Vector3(10, 0, 0), 1).GetScreenSize(camera));
    }

    [Fact]
    public void AHalfViewportHalvesTheSize()
    {
        var camera = new EnbCameraClass { ViewportMax = new Vector2(0.5f, 1f) };
        float size = Sphere(new Vector3(10, 0, 0), 1).GetScreenSize(camera);
        Assert.Equal(Expected(1, 10, 0.5f), size);
        Assert.Equal(Expected(1, 10) / 2, size, 1e-7f);
    }
}
