using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbCameraProjectionTests
{
    [Fact]
    public void TheDefaultPerspective()
    {
        var camera = new EnbCameraClass();
        camera.UpdateProjection();
        Vector2 min = camera.ViewPlaneMin, max = camera.ViewPlaneMax;
        var p = camera.Projection;
        Assert.Equal(2f / (max.X - min.X), p.M11);
        Assert.Equal(-1001f / 999f, p.M33);
        Assert.Equal(-2000f / 999f, p.M34);
        Assert.Equal((-1f, 0f), (p.M43, p.M44));
        Assert.Equal(0f, p.M13);
        Assert.Equal(0.01f, camera.Near310);
        Assert.Equal((max.X - min.X) * 0.5f, camera.NearHalfWidth);
    }

    [Fact]
    public void ATranslatedCamera()
    {
        var camera = new EnbCameraClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = 1; m.M24 = 2; m.M34 = 3;
        camera.SetTransform(m);
        camera.UpdateProjection();
        Assert.Equal((-1f, -2f, -3f), (camera.View.M14, camera.View.M24, camera.View.M34));
        Assert.Equal(new Vector3(1, 2, 2), camera.NearCenter);
    }

    [Fact]
    public void ARotatedCameraHasTheInverseViewAndTheForwardRotation()
    {
        var r = Matrix4x4.CreateRotationZ(0.5f) * Matrix4x4.CreateRotationX(0.3f);
        var m = new EnbMatrix3D
        {
            M11 = r.M11, M12 = r.M21, M13 = r.M31, M14 = 4,
            M21 = r.M12, M22 = r.M22, M23 = r.M32, M24 = -2,
            M31 = r.M13, M32 = r.M23, M33 = r.M33, M34 = 7,
        };
        var camera = new EnbCameraClass();
        camera.SetTransform(m);
        camera.UpdateProjection();
        var v = camera.View;
        float[] a = [v.M11, v.M12, v.M13, v.M14, v.M21, v.M22, v.M23, v.M24, v.M31, v.M32, v.M33, v.M34];
        float[] b = [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 4; j++)
            {
                float sum = j == 3 ? a[i * 4 + 3] : 0;
                for (int k = 0; k < 3; k++) sum += a[i * 4 + k] * b[k * 4 + j];
                Assert.Equal(i == j ? 1f : 0f, sum, 1e-6f);
            }
        Assert.Equal([m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33], camera.Rotation);
    }

    [Fact]
    public void TheCameraFrustumIsBuiltAtTheIdentity()
    {
        var camera = new EnbCameraClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = 10;
        camera.SetTransform(m);
        camera.UpdateProjection();
        var expected = new EnbFrustumClass();
        expected.Build(EnbMatrix3D.Identity, camera.ViewPlaneMin, camera.ViewPlaneMax, -camera.ZNear, -camera.ZFar);
        Assert.Equal(expected.Corners, camera.CameraFrustum.Corners);
        Assert.NotEqual(expected.Corners, camera.Frustum.Corners);
    }

    [Fact]
    public void Orthographic()
    {
        var camera = new EnbCameraClass { ProjectionType = 1, ViewPlaneMin = new Vector2(-2, -1), ViewPlaneMax = new Vector2(4, 3), ZNear = 1, ZFar = 11 };
        camera.UpdateProjection();
        var p = camera.Projection;
        Assert.Equal((2f / 6f, -2f / 6f, 2f / 4f, -2f / 4f), (p.M11, p.M14, p.M22, p.M24));
        Assert.Equal((-2f / 10f, -12f / 10f, 1f), (p.M33, p.M34, p.M44));
    }

    [Fact]
    public void ASecondUpdateChangesNothing()
    {
        var camera = new EnbCameraClass();
        camera.UpdateProjection();
        var before = camera.Projection;
        camera.ZFar = 5;
        camera.UpdateProjection();
        Assert.Equal(before, camera.Projection);
    }
}
