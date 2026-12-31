using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// 008CCBE0 whole: the tail LAB_008CEF8B and the contact point 008CF760, against an axis-aligned unit box at the
// origin and hand-computed triangles.
public sealed class EnbOBBoxTriCastTests
{
    private static EnbOBBoxClass UnitBox() => new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = new Vector3(1f, 1f, 1f),
    };

    private static EnbCastResultStruct Fresh(float fraction = 1f) =>
        new() { Fraction = fraction, ComputeContactPoint = true };

    private static bool FaceCast(ref EnbCastResultStruct r) =>
        EnbCollisionMath.CastOBBoxTriangle(UnitBox(), new Vector3(4f, 0f, 0f), new Vector3(1f, 0f, 0f),
            new Vector3(3f, 0f, 0f), new Vector3(3f, 1f, 0f), new Vector3(3f, 0f, 1f), Vector3.Zero, ref r);

    [Fact]
    public void FaceHitTakesTheNegatedTriangleNormalAndTheBoxFacePoint()
    {
        // Axis 1 at t 0.5 (side 1); no later axis is above it. Normal -1 * (1, 0, 0); point: signs of A_i . N
        // (1, 0, 0) * ext = (1, 0, 0), + 0.5 * (4, 0, 0).
        var r = Fresh();
        Assert.True(FaceCast(ref r));
        Assert.False(r.StartBad);
        Assert.Equal(0.5f, r.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), r.Normal);
        Assert.Equal(new Vector3(3f, 0f, 0f), r.ContactPoint);
    }

    [Fact]
    public void NotCloserThanTheResultIsFalse()
    {
        var r = Fresh(0.25f);
        r.Normal = new Vector3(0f, 0f, 1f);
        Assert.False(FaceCast(ref r));
        Assert.Equal(0.25f, r.Fraction);
        Assert.Equal(new Vector3(0f, 0f, 1f), r.Normal);
    }

    [Fact]
    public void TiedFractionKeepsTheNormalMoreAgainstTheMove()
    {
        // Tie (|0.5 - 0.5| not above 1e-4): old (0, 0, 1) . M = 0 above new -4 -> replaced; old (-2, 0, 0) . M = -8
        // is not above -4 -> kept.
        var r = Fresh(0.5f);
        r.Normal = new Vector3(0f, 0f, 1f);
        Assert.True(FaceCast(ref r));
        Assert.Equal(new Vector3(-1f, 0f, 0f), r.Normal);

        var k = Fresh(0.5f);
        k.Normal = new Vector3(-2f, 0f, 0f);
        Assert.True(FaceCast(ref k));
        Assert.Equal(new Vector3(-2f, 0f, 0f), k.Normal);
        Assert.Equal(0.5f, k.Fraction);
    }

    [Fact]
    public void StartingInsideIsStartBadWithTheTriangleNormal()
    {
        var r = Fresh();
        Assert.True(EnbCollisionMath.CastOBBoxTriangle(UnitBox(), Vector3.Zero, new Vector3(0f, 0f, 1f),
            Vector3.Zero, new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0.5f, 0f), Vector3.Zero, ref r));
        Assert.True(r.StartBad);
        Assert.Equal(0f, r.Fraction);
        Assert.Equal(new Vector3(0f, 0f, 1f), r.Normal);
    }

    [Fact]
    public void EdgeHitNormalisesTheCrossAxisAndSolvesTheEdgePoint()
    {
        // Cross axis 7 = A2 x E0 = (-2, -2, 0) at t 0.5, side -1: normal = normalised (-2, -2, 0); the point: box axis 2
        // against E0 with o = (1, 1, -0) from the offset (2, 0, 0) and the solve, + 0.5 * (2, 2, 0) = (2, 2, 0).
        var r = Fresh();
        Assert.True(EnbCollisionMath.CastOBBoxTriangle(UnitBox(), new Vector3(2f, 2f, 0f),
            new Vector3(0.57735026f, 0.57735026f, -0.57735026f), new Vector3(3f, 1f, 0f), new Vector3(1f, 3f, 0f),
            new Vector3(3f, 3f, 2f), Vector3.Zero, ref r));
        Assert.Equal(0.5f, r.Fraction);
        Assert.Equal(-0.70710677f, r.Normal.X, 5);
        Assert.Equal(r.Normal.X, r.Normal.Y);
        Assert.Equal(0f, r.Normal.Z);
        Assert.Equal(new Vector3(2f, 2f, 0f), r.ContactPoint);
    }

    [Fact]
    public void VertexContactMovesWithTheTriangle()
    {
        var s = EnbCollisionMath.OBBoxTriSweepBegin(UnitBox(), Vector3.Zero, new Vector3(0f, 4f, 0f),
            new Vector3(1f, 2.5f, 0f), new Vector3(-1f, 3f, 0f), new Vector3(0f, 2f, 0f));
        s.HitAxis = 3;
        s.HitSub = 1;
        var r = Fresh(0.5f);
        EnbCollisionMath.OBBoxTriContact(ref s, ref r);
        Assert.Equal(new Vector3(1f, 3.5f, 0f), r.ContactPoint);
    }
}
