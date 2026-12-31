using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbFrustumSphereTests
{
    private static EnbSphereClass S(float x, float y, float z, float r) => new() { Center = new Vector3(x, y, z), Radius = r };

    [Fact]
    public void ThePlaneTest()
    {
        var plane = new Vector4(0, 0, 1, 0);
        Assert.Equal(1, EnbFrustumClass.TestPlaneSphere(plane, S(0, 0, 5, 1)));
        Assert.Equal(2, EnbFrustumClass.TestPlaneSphere(plane, S(0, 0, -5, 1)));
        Assert.Equal(8, EnbFrustumClass.TestPlaneSphere(plane, S(0, 0, 0.5f, 1)));
        Assert.Equal(8, EnbFrustumClass.TestPlaneSphere(plane, S(0, 0, 1, 1)));
        Assert.Equal(8, EnbFrustumClass.TestPlaneSphere(new Vector4(0, 0, 1, 2), S(0, 0, 1, 1)));
    }

    [Fact]
    public void NaNDistanceIsInside()
        => Assert.Equal(2, EnbFrustumClass.TestPlaneSphere(new Vector4(0, 0, 1, 0), S(0, 0, float.NaN, 1)));

    [Fact]
    public void TheDefaultCameraFrustum()
    {
        var camera = new EnbCameraClass();
        camera.UpdateProjection();
        Assert.Equal(2, camera.Frustum.TestSphere(S(0, 0, -10, 1)));
        Assert.Equal(1, camera.Frustum.TestSphere(S(0, 0, 10, 1)));
        Assert.Equal(8, camera.Frustum.TestSphere(S(0, 0, -1, 1)));
    }
}
