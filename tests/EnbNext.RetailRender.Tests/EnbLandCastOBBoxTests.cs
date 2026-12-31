using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// LandClass Cast_OBBox 0046C6E0 -> 004654E0 (raw): the box's 16 corners, the cell range by __ftol and two
// triangles per cell through 008CCBE0, against a 4 x 4 height field of known heights.
public sealed class EnbLandCastOBBoxTests
{
    private static EnbLandHeightField Field(ushort height, float scaleZ)
    {
        var field = new EnbLandHeightField
        {
            Size = 4, Count = 16, Mask = 3, LastIndex = 15, Shift = 2, Half = 2,
            ScaleX = 1f, ScaleY = 1f, ScaleZ = scaleZ, MaxHeight = height,
        };
        field.Heights = Enumerable.Repeat(height, 16).ToArray();
        return field;
    }

    private static EnbOBBoxCollisionTest Drop(float z, float dz) => new()
    {
        Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true },
        CollisionType = 0,
        Box = new EnbOBBoxClass
        {
            M11 = 1f, M22 = 1f, M33 = 1f, Center = new Vector3(0.25f, 0.25f, z), Extent = new Vector3(0.1f, 0.1f, 0.1f),
        },
        Move = new Vector3(0f, 0f, dz),
    };

    [Fact]
    public void AFlatFieldStopsTheBoxOnItsTopFace()
    {
        // z = 0 everywhere: the box at z 2 moving -4 touches at centre z 0.1, fraction 1.9 / 4; both triangles of the
        // cell under (0.25, 0.25) give it.
        var land = new EnbLandClass { HeightField = Field(0, 1f) };
        var test = Drop(2f, -4f);
        Assert.True(land.CastOBBox(ref test));
        Assert.False(test.Result.StartBad);
        Assert.Equal(0.475f, test.Result.Fraction, 5);
        Assert.Equal(0f, test.Result.Normal.X, 5);
        Assert.Equal(0f, test.Result.Normal.Y, 5);
        Assert.Equal(1f, test.Result.Normal.Z, 5);
        Assert.Equal(0f, test.Result.ContactPoint.Z, 4);
    }

    [Fact]
    public void TheHeightScaleRaisesTheSurface()
    {
        // Heights 10 times 0.5: the plane z = 5; from z 8 moving -4 the contact is at centre z 5.1, fraction 2.9 / 4.
        var land = new EnbLandClass { HeightField = Field(10, 0.5f) };
        var test = Drop(8f, -4f);
        Assert.True(land.CastOBBox(ref test));
        Assert.Equal(0.725f, test.Result.Fraction, 5);
        Assert.Equal(5f, test.Result.ContactPoint.Z, 4);
    }

    [Fact]
    public void ABoxMovingAwayOrStoppingShortIsFalse()
    {
        var land = new EnbLandClass { HeightField = Field(0, 1f) };
        var away = Drop(2f, 4f);
        Assert.False(land.CastOBBox(ref away));
        Assert.Equal(1f, away.Result.Fraction);
        var shortMove = Drop(2f, -1f);
        Assert.False(land.CastOBBox(ref shortMove));
        Assert.Equal(1f, shortMove.Result.Fraction);
    }

    [Fact]
    public void ABoxStartingInTheGroundIsStartBad()
    {
        var land = new EnbLandClass { HeightField = Field(0, 1f) };
        var test = Drop(0f, -1f);
        Assert.True(land.CastOBBox(ref test));
        Assert.True(test.Result.StartBad);
        Assert.Equal(0f, test.Result.Fraction);
    }

    [Fact]
    public void WithoutAHeightFieldItFaultsAsRetail()
        => Assert.Throws<NullReferenceException>(() => { var t = Drop(2f, -4f); return new EnbLandClass().CastOBBox(ref t); });
}
