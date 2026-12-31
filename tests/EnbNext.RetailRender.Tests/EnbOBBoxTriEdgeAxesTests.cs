using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// 008CCBE0 part 2: the nine edge-cross axes and the three move axes, against an axis-aligned unit box at the origin
// and hand-computed triangles.
public sealed class EnbOBBoxTriEdgeAxesTests
{
    private static EnbOBBoxClass UnitBox() => new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = new Vector3(1f, 1f, 1f),
    };

    [Fact]
    public void EdgeAgainstBoxEdgeKeepsTheLaterCrossAxis()
    {
        // E0 = (-2, 2, 0), E1 = (0, 2, 2), N = (4, 4, -4); move (2, 2, 0). The normal gives t 0.25 (q 4, e 16); the
        // cross axis 7 = A2 x E0 = (-2, -2, 0) gives d -8 -> 8 (Side -1), r 4, m 8 -> q 4, e 8, t 0.5; the face axes
        // touch (t 0) and the other cross / move axes overlap.
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(2f, 2f, 0f), new Vector3(3f, 1f, 0f),
            new Vector3(1f, 3f, 0f), new Vector3(3f, 3f, 2f), Vector3.Zero);
        Assert.False(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref s));
        Assert.Equal(0.25f, s.Fraction);
        Assert.Equal(1, s.HitAxis);
        Assert.True(EnbCollisionMath.OBBoxTriEdgeAndMoveAxes(ref s));
        Assert.False(s.StartInside);
        Assert.Equal(0.5f, s.Fraction);
        Assert.Equal(7, s.HitAxis);
        Assert.Equal(-1, s.HitSide);
        Assert.Equal(0, s.HitSub);
        Assert.Equal(new Vector3(-2f, -2f, 0f), s.Cross[6]);
        Assert.Equal(2f, s.Dots[2]);
        Assert.Equal(0f, s.Dots[5]);
        Assert.Equal(2f, s.Dots[8]);
    }

    [Fact]
    public void StillInsideAfterTheCrossAxesSkipsTheMoveAxes()
    {
        // A point triangle at the centre: every cross axis is skipped (zero length), StartInside stays set.
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(10f, 10f, 0f), Vector3.Zero, Vector3.Zero,
            Vector3.Zero, Vector3.Zero);
        s.HitAxis = 2;
        s.HitSub = 1;
        Assert.True(EnbCollisionMath.OBBoxTriEdgeAndMoveAxes(ref s));
        Assert.True(s.StartInside);
        Assert.Equal(13, s.AxisId);
        Assert.Equal(0, s.Sub);
        Assert.Equal(-1f, s.Fraction);
    }

    [Fact]
    public void MoveAxisBesideThePathEndsWithFractionOne()
    {
        // A point triangle at (6, 1, 0) beside the diagonal path (10, 10, 0): M x A0 / M x A1 = (0, 0, -/+10) overlap;
        // M x A2 = (10, -10, 0): d 50, r 20, m 0 -> q 30, e 0 -> Fraction 1.0 under the kept axis 2 / sub 1.
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(10f, 10f, 0f), new Vector3(6f, 1f, 0f),
            new Vector3(6f, 1f, 0f), new Vector3(6f, 1f, 0f), Vector3.Zero);
        s.StartInside = false;
        s.Fraction = 0.25f;
        s.HitAxis = 2;
        s.HitSub = 1;
        Assert.True(EnbCollisionMath.OBBoxTriEdgeAndMoveAxes(ref s));
        Assert.Equal(1f, s.Fraction);
        Assert.Equal(2, s.HitAxis);
        Assert.Equal(2, s.AxisId);
        Assert.Equal(1, s.Sub);
        Assert.Equal(new Vector3(10f, -10f, 0f), s.Axis);
        Assert.Equal(1, s.Side);
    }

    [Fact]
    public void MoveAxisOnThePathOverlaps()
    {
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(10f, 10f, 0f), new Vector3(6f, 6f, 0f),
            new Vector3(6f, 6f, 0f), new Vector3(6f, 6f, 0f), Vector3.Zero);
        s.StartInside = false;
        s.Fraction = 0.25f;
        s.HitAxis = 2;
        Assert.True(EnbCollisionMath.OBBoxTriEdgeAndMoveAxes(ref s));
        Assert.Equal(0.25f, s.Fraction);
        Assert.Equal(2, s.HitAxis);
    }
}
