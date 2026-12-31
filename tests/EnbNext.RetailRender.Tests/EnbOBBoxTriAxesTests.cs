using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// 008CCBE0 part 1: the setup 008CF4D0, the axis test 008CF690 and the normal / box axes 1..4, against an axis-aligned
// unit box at the origin and hand-computed triangles.
public sealed class EnbOBBoxTriAxesTests
{
    private static EnbOBBoxClass UnitBox() => new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = new Vector3(1f, 1f, 1f),
    };

    [Fact]
    public void SetupFillsEdgesNormalAxesAndRelativeMove()
    {
        var box = UnitBox();
        box.Center = new Vector3(0.5f, 0f, 0f);
        var s = EnbCollisionMath.OBBoxTriSweepBegin(box, new Vector3(4f, 0f, 0f), new Vector3(3f, 0f, 0f),
            new Vector3(3f, 1f, 0f), new Vector3(3f, 0f, 1f), new Vector3(1f, 0f, 0f));
        Assert.True(s.StartInside);
        Assert.Equal(-1f, s.Fraction);
        Assert.Equal(new Vector3(2.5f, 0f, 0f), s.D);
        Assert.Equal(new Vector3(3f, 0f, 0f), s.Move);
        Assert.Equal(new Vector3(0f, 1f, 0f), s.E0);
        Assert.Equal(new Vector3(0f, 0f, 1f), s.E1);
        Assert.Equal(new Vector3(0f, -1f, 1f), s.E2);
        Assert.Equal(new Vector3(1f, 0f, 0f), s.N);
        Assert.Equal(new Vector3(1f, 0f, 0f), s.A0);
        Assert.Equal(new Vector3(0f, 1f, 0f), s.A1);
        Assert.Equal(new Vector3(0f, 0f, 1f), s.A2);
    }

    [Fact]
    public void ApproachingAlongTheNormalKeepsHalfFractionOnAxisOne()
    {
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(4f, 0f, 0f), new Vector3(3f, 0f, 0f),
            new Vector3(3f, 1f, 0f), new Vector3(3f, 0f, 1f), Vector3.Zero);
        // Axis 1: d 3, r 1, m 4 -> q 2, e 4, t 0.5; axis 2 gives 0.5 again (not above); axes 3 / 4 overlap.
        Assert.False(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref s));
        Assert.False(s.StartInside);
        Assert.Equal(0.5f, s.Fraction);
        Assert.Equal(1, s.HitAxis);
        Assert.Equal(1, s.HitSide);
        Assert.Equal(0, s.HitSub);
        Assert.Equal(1f, s.Dots[9]);
        Assert.Equal(4, s.AxisId);
    }

    [Fact]
    public void NegativeSideNegatesTheAxis()
    {
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(-4f, 0f, 0f), new Vector3(-3f, 0f, 0f),
            new Vector3(-3f, 1f, 0f), new Vector3(-3f, 0f, 1f), Vector3.Zero);
        Assert.False(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref s));
        Assert.Equal(0.5f, s.Fraction);
        Assert.Equal(1, s.HitAxis);
        Assert.Equal(-1, s.HitSide);
    }

    [Fact]
    public void MovingAwayOrTooShortEndsWithFractionOne()
    {
        var away = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(-1f, 0f, 0f), new Vector3(3f, 0f, 0f),
            new Vector3(3f, 1f, 0f), new Vector3(3f, 0f, 1f), Vector3.Zero);
        Assert.True(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref away));
        Assert.Equal(1f, away.Fraction);
        Assert.Equal(1, away.HitAxis);

        var shortMove = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(1f, 0f, 0f),
            new Vector3(3f, 0f, 0f), new Vector3(3f, 1f, 0f), new Vector3(3f, 0f, 1f), Vector3.Zero);
        Assert.True(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref shortMove));
        Assert.Equal(1f, shortMove.Fraction);
    }

    [Fact]
    public void BoxAxisTwoKeepsTheNearestVertexSub()
    {
        // N = (0, 0, -2.5): axis 1 overlaps (q -2.5); A0 overlaps with min -1 (Sub 2); A1: p0 -1.5 (Sub 1), d 4, m 3
        // -> q 1.5, e 3, t 0.5; A2 overlaps.
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), new Vector3(0f, 3f, 0f), new Vector3(0f, 4f, 0f),
            new Vector3(1f, 2.5f, 0f), new Vector3(-1f, 3f, 0f), Vector3.Zero);
        Assert.Equal(new Vector3(0f, 0f, -2.5f), s.N);
        Assert.False(EnbCollisionMath.OBBoxTriNormalAndBoxAxes(ref s));
        Assert.Equal(0.5f, s.Fraction);
        Assert.Equal(3, s.HitAxis);
        Assert.Equal(1, s.HitSub);
        Assert.Equal(1, s.HitSide);
        Assert.Equal(-1.5f, s.Dots[3]);
        Assert.Equal(-1f, s.Dots[4]);
    }

    [Fact]
    public void AxisTestToleranceScalesWithTheAxisLength()
    {
        float b = 0.0009765625f;
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), Vector3.Zero, Vector3.Zero, Vector3.UnitX,
            Vector3.UnitY, Vector3.Zero);
        s.Axis = new Vector3(0f, 0f, 2f);
        s.AxisId = 7;
        s.Side = -1;
        s.Sub = 2;
        // -0.002 is below q = -2^-10: a candidate, t = -2^-10 / 1.0.
        Assert.False(EnbCollisionMath.OBBoxTriAxisTest(ref s, 0f, b, 1.0009765625f));
        Assert.False(s.StartInside);
        Assert.Equal(-b, s.Fraction);
        Assert.Equal(7, s.HitAxis);
        Assert.Equal(-1, s.HitSide);
        Assert.Equal(2, s.HitSub);

        var t = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), Vector3.Zero, Vector3.Zero, Vector3.UnitX,
            Vector3.UnitY, Vector3.Zero);
        t.Axis = new Vector3(0f, 0f, 0.25f);
        // -0.00025 is not below q: overlap, nothing written.
        Assert.False(EnbCollisionMath.OBBoxTriAxisTest(ref t, 0f, b, 1.0009765625f));
        Assert.True(t.StartInside);
        Assert.Equal(-1f, t.Fraction);
    }
}
