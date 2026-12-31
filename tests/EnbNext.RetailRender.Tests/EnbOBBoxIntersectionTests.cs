using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbOBBoxIntersectionTests
{
    private static EnbOBBoxClass Box(Vector3 center, Vector3 extent, float angleZ = 0f)
    {
        float c = MathF.Cos(angleZ), s = MathF.Sin(angleZ);
        return new EnbOBBoxClass
        {
            M11 = c, M12 = -s, M13 = 0f,
            M21 = s, M22 = c, M23 = 0f,
            M31 = 0f, M32 = 0f, M33 = 1f,
            Center = center, Extent = extent,
        };
    }

    private static EnbAABoxClass Unit => new() { Center = Vector3.Zero, Extent = Vector3.One };

    [Fact]
    public void AxisAlignedBoxesOverlapUntilTheirExtentsSeparate()
    {
        Assert.True(EnbOBBoxIntersection.Intersects(Box(new(1.5f, 0, 0), Vector3.One), Unit));
        Assert.False(EnbOBBoxIntersection.Intersects(Box(new(2.5f, 0, 0), Vector3.One), Unit));
        Assert.True(EnbOBBoxIntersection.Intersects(Unit, Box(new(0, 1.9f, 0), Vector3.One)));
        Assert.False(EnbOBBoxIntersection.Intersects(Unit, Box(new(0, 0, -2.1f), Vector3.One)));
    }

    [Fact]
    public void ARotatedBoxIsSeparatedOnItsOwnAxisWhereItsBoundsStillOverlap()
    {
        var turned = Box(new(1.9f, 1.9f, 0), Vector3.One, MathF.PI / 4);
        Assert.False(EnbOBBoxIntersection.Intersects(turned, Unit));
        Assert.False(EnbOBBoxIntersection.Intersects(Unit, turned));
        Assert.True(EnbOBBoxIntersection.Intersects(Box(new(1.9f, 1.9f, 0), Vector3.One), Unit));
        Assert.Equal(1, EnbOBBoxIntersection.Classify(turned, Unit));
        Assert.Equal(8, EnbOBBoxIntersection.Classify(Box(Vector3.Zero, Vector3.One, 0.3f), Unit));
    }

    [Fact]
    public void ANaNSeparates()
    {
        Assert.False(EnbOBBoxIntersection.Intersects(Box(new(float.NaN, 0, 0), Vector3.One), Unit));
    }

    [Fact]
    public void AZeroExtentAxisIsSkipped()
    {
        // A flat box (z extent 0) far along z is still separated on B's z axis, which has an extent.
        Assert.False(EnbOBBoxIntersection.Intersects(Box(new(0, 0, 5), new(1, 1, 0)), Unit));
        Assert.True(EnbOBBoxIntersection.Intersects(Box(new(0, 0, 0.5f), new(1, 1, 0)), Unit));
    }

    [Fact]
    public void TheWorldExtentSumsTheRowsInTheDecompiledOrder()
    {
        var e = Box(Vector3.Zero, new(1, 2, 3), MathF.PI / 4).WorldExtent();
        float c = MathF.Cos(MathF.PI / 4), s = MathF.Sin(MathF.PI / 4);
        Assert.Equal(MathF.Abs(0f * 3f) + MathF.Abs(-s * 2f) + MathF.Abs(c * 1f), e.X);
        Assert.Equal(MathF.Abs(0f * 3f) + MathF.Abs(c * 2f) + MathF.Abs(s * 1f), e.Y);
        Assert.Equal(3f, e.Z);
    }

    [Fact]
    public void TheCrossAxisEpsilonIsTheRetailWord()
        => Assert.Equal(0x322BCC76, BitConverter.SingleToInt32Bits(EnbOBBoxIntersection.CrossAxisEpsilon));
}
