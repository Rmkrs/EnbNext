using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// CameraClass Project 00944AC0.
public sealed class EnbCameraProjectTests
{
    [Fact]
    public void Project_BehindNearPlane_Gives2AndZero()
    {
        var cam = new EnbCameraClass();
        Assert.Equal(2, cam.Project(out var d, new Vector3(5, 5, -0.5f)));
        Assert.Equal(Vector3.Zero, d);
        Assert.Equal(2, cam.Project(out _, new Vector3(0, 0, float.NaN)));
    }

    [Fact]
    public void Project_Codes_FollowTheAsm()
    {
        var cam = new EnbCameraClass();
        Assert.Equal(0, cam.Project(out var d, new Vector3(0, 0, -10)));
        Assert.Equal(0f, d.X);
        Assert.Equal(0f, d.Y);
        Assert.Equal(1, cam.Project(out _, new Vector3(100, 0, -10)));
        Assert.Equal(1, cam.Project(out _, new Vector3(0, -100, -10)));
        Assert.Equal(3, cam.Project(out var far, new Vector3(0, 0, -5000)));
        Assert.True(far.Z > 1f);
    }

    [Fact]
    public void Project_RowsInTheAsmOrder()
    {
        var cam = new EnbCameraClass();
        var p = new Vector3(0.3f, -0.7f, -12.5f);
        cam.Project(out var d, p);
        var m = cam.Projection;
        float x = m.M12 * p.Y + m.M13 * p.Z; x += m.M11 * p.X; x += m.M14;
        float w = m.M42 * p.Y + m.M41 * p.X; w += m.M43 * p.Z; w += m.M44;
        float inv = 1f / w;
        Assert.Equal(x * inv, d.X);
    }
}
