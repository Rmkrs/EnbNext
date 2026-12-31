using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbOBBoxTriangleTests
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

    private static readonly EnbOBBoxClass Unit = Box(Vector3.Zero, Vector3.One);

    [Fact]
    public void ATriangleInsideOrCrossingTheBoxOverlaps()
    {
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(-0.5f, -0.5f, 0), new(0.5f, -0.5f, 0), new(0, 0.5f, 0)));
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(-5f, 0, 0), new(5f, 0.2f, 0), new(0, 0, 5f)));
    }

    [Fact]
    public void ABoxAxisSeparates()
    {
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(1.5f, 0, 0), new(2.5f, 0, 0), new(2f, 1f, 0)));
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(0, -3f, 0), new(1f, -2f, 0), new(0, -2f, 1f)));
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(0.5f, 0, 0), new(2.5f, 0, 0), new(2f, 1f, 0)));
    }

    [Fact]
    public void TheTriangleNormalSeparatesTheCornerItsBoundsStillOverlap()
    {
        // The plane x + y + z = 3.1 misses the corner (1, 1, 1); 2.9 cuts it.
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(3.1f, 0, 0), new(0, 3.1f, 0), new(0, 0, 3.1f)));
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(2.9f, 0, 0), new(0, 2.9f, 0), new(0, 0, 2.9f)));
    }

    [Fact]
    public void ACrossAxisSeparatesAnEdgePastTheBoxEdge()
    {
        // In the plane z = 0 the edge x + y = 2.2 passes outside the box edge at (1, 1); only edge x box axis 2 separates.
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(2.2f, 0, 0), new(0, 2.2f, 0), new(2.2f, 2.2f, 0)));
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(1.8f, 0, 0), new(0, 1.8f, 0), new(1.8f, 1.8f, 0)));
        // The box turned 45 degrees about z puts its corner on the x axis at sqrt 2.
        var turned = Box(Vector3.Zero, Vector3.One, MathF.PI / 4);
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(turned, new(1.3f, -1f, -1f), new(1.3f, 1f, -1f), new(1.3f, 0, 1f)));
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(turned, new(1.5f, -1f, -1f), new(1.5f, 1f, -1f), new(1.5f, 0, 1f)));
    }

    [Fact]
    public void AnOverlapWithinTheToleranceCountsAsSeparated()
    {
        // 008D1BA0: t = dist - radius <= 0 still separates while -0.001 * |axis| < t.
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(0.9995f, -0.5f, -0.5f), new(0.9995f, 0.5f, -0.5f), new(0.9995f, 0, 0.5f)));
        Assert.True(EnbOBBoxTriangleIntersection.Intersects(Unit, new(0.998f, -0.5f, -0.5f), new(0.998f, 0.5f, -0.5f), new(0.998f, 0, 0.5f)));
    }

    [Fact]
    public void TheAxisTestMatches008D1BA0()
    {
        Assert.Equal(0.001f, EnbOBBoxTriangleIntersection.AxisTolerance);
        Assert.True(EnbOBBoxTriangleIntersection.AxisSeparates(1f, 0.5f, 3f, 4f, 0f));
        Assert.False(EnbOBBoxTriangleIntersection.AxisSeparates(0.5f, 1f, 3f, 4f, 0f));
        Assert.True(EnbOBBoxTriangleIntersection.AxisSeparates(0.999f, 1f, 3f, 4f, 0f));
        Assert.False(EnbOBBoxTriangleIntersection.AxisSeparates(0.99f, 1f, 3f, 4f, 0f));
        Assert.True(EnbOBBoxTriangleIntersection.AxisSeparates(float.NaN, 1f, 3f, 4f, 0f));
    }

    [Fact]
    public void ANaNVertexSeparates()
    {
        Assert.False(EnbOBBoxTriangleIntersection.Intersects(Unit, new(float.NaN, 0, 0), new(0.5f, 0, 0), new(0, 0.5f, 0)));
    }
}
