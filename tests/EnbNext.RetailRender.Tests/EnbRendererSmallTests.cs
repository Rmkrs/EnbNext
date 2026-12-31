using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>What is held by no other test, where no other class of tests fits.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRendererSmallTests
{
    /// <summary>0092B330: the centre and both corners of the sweep.</summary>
    [Fact]
    public void A_box_test_is_moved_as_a_whole()
    {
        var test = new EnbAABoxCollisionTest { Box = new EnbAABoxClass { Center = new(1, 2, 3), Extent = Vector3.One }, SweepMin = new(0, 1, 2), SweepMax = new(4, 5, 6) };
        test.Translate(new Vector3(10, 20, 30));
        Assert.Equal((new Vector3(11, 22, 33), new Vector3(10, 21, 32), new Vector3(14, 25, 36)), (test.Box.Center, test.SweepMin, test.SweepMax));
        Assert.Equal(Vector3.One, test.Box.Extent);
    }

    /// <summary>008C2780 from above, from below and level: the camera looks down its -Z, its Y goes up.</summary>
    [Theory]
    [InlineData(3f, 4f, 12f)]
    [InlineData(3f, 4f, -12f)]
    [InlineData(-12f, 5f, 0f)]
    public void Obj_look_at_has_its_z_turned_away_and_its_y_up(float x, float y, float z)
    {
        var eye = new Vector3(7, 8, 9);
        var m = EnbRingRenderObjClass.ObjLookAt(eye, eye + new Vector3(x, y, z));
        var away = -Vector3.Normalize(new Vector3(x, y, z));
        var right = Vector3.Normalize(new Vector3(y, -x, 0));
        var up = Vector3.Cross(away, right);
        Assert.True(up.Z > 0);
        void Column(Vector3 expected, float a, float b, float c) => Assert.True((expected - new Vector3(a, b, c)).Length() < 1e-3f, $"{expected}, not ({a}, {b}, {c})");
        Column(right, m.M11, m.M21, m.M31);
        Column(up, m.M12, m.M22, m.M32);
        Column(away, m.M13, m.M23, m.M33);
        Assert.Equal(eye, new Vector3(m.M14, m.M24, m.M34));
    }

    /// <summary>0097B820 with the array the slot has already, held by nothing else: it is counted before the old one is released.</summary>
    [Fact]
    public void An_array_given_again_stays_alive()
    {
        var group = new EnbLineGroupClass();
        var points = EnbShareBuffer<Vector3>.MakeZeroed(2);
        group.SetArrays(points, default, default, default, default, default, default, 2);
        points.ReleaseRef();
        Assert.Equal(1, points.RefCount);
        group.SetArrays(points, default, default, default, default, default, default, 2);
        Assert.Equal((1, 2), (points.RefCount, points.Length));
        Assert.Equal(points, group.Positions);
        group.ScalarDeletingDestructor(1);
        Assert.Throws<NullReferenceException>(() => { _ = group.Positions; });      // its block is gone with it
    }
}
