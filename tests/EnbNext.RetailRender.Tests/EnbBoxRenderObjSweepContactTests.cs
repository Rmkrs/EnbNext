using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The oriented box sweep's contact point 008C74E0, reached from 008C5460 when ComputeContactPoint is
/// set.</summary>
public sealed class EnbBoxRenderObjSweepContactTests
{
    private static readonly float C = MathF.Sqrt(0.5f);

    private static EnbOBBoxClass Obb(Vector3 c) => new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = c, Extent = Vector3.One };

    // 45 degrees about z: columns (c, c, 0), (-c, c, 0), (0, 0, 1).
    private static EnbOBBoxClass TurnedZ(Vector3 c) => new() { M11 = C, M12 = -C, M21 = C, M22 = C, M33 = 1f, Center = c, Extent = Vector3.One };

    // 45 degrees about y: columns (c, 0, -c), (0, 1, 0), (c, 0, c).
    private static EnbOBBoxClass TurnedY(Vector3 c) => new() { M11 = C, M13 = C, M22 = 1f, M31 = -C, M33 = C, Center = c, Extent = Vector3.One };

    private static EnbCastResultStruct Result() => new() { Fraction = 1f, ComputeContactPoint = true };

    [Fact]
    public void AFaceOfTheMovingBoxPutsThePointOnTheTarget()
    {
        var result = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(Obb(new Vector3(0f, 0.5f, 0f)), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref result));
        Assert.Equal(8f / 20f, result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), result.Normal);
        // Axis 1: x = -sel(row 0) = (-1, -0, -0), on B: B centre + B extent * x.
        Assert.Equal(new Vector3(9f, 0f, 0f), result.ContactPoint);
    }

    [Fact]
    public void AFaceOfTheTargetPutsThePointOnTheMovingBoxCorner()
    {
        var result = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(TurnedZ(Vector3.Zero), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref result));
        Assert.Equal(new Vector3(-1f, 0f, 0f), result.Normal);
        // Axis 4: x = sel(column 0) = (1, -1, 0): A's corner (c + c, 0, 0) carried by Fraction * move.
        Assert.Equal(result.Fraction * 20f + (C + C), result.ContactPoint.X);
        Assert.Equal(0f, result.ContactPoint.Y);
        Assert.Equal(0f, result.ContactPoint.Z);
        Assert.Equal(9f, result.ContactPoint.X, 4);
    }

    [Fact]
    public void TwoCrossedEdgesMeetOnTheAxisLine()
    {
        var result = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(TurnedZ(Vector3.Zero), new Vector3(20f, 0f, 0f), TurnedY(new Vector3(10f, 0f, 0f)), ref result));
        // Axis 14 (A2 x B1 = (-1, 0, 0), side -1): A's z edge meets B's y edge at (10 - 2c, 0, 0).
        Assert.Equal(-1f, result.Normal.X, 5);
        Assert.Equal((10f - (C + C) - (C + C)) / 20f, result.Fraction, 5);
        Assert.Equal(10f - (C + C), result.ContactPoint.X, 4);
        Assert.Equal(0f, result.ContactPoint.Y, 4);
        Assert.Equal(0f, result.ContactPoint.Z, 4);
    }

    [Fact]
    public void WithoutComputeContactPointThePointStaysUntouched()
    {
        var result = new EnbCastResultStruct { Fraction = 1f, ContactPoint = new Vector3(7f, 7f, 7f) };
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(Obb(Vector3.Zero), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref result));
        Assert.Equal(new Vector3(7f, 7f, 7f), result.ContactPoint);
    }
}
