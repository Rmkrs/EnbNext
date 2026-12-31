using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ShatterPlanes polygon split 009AC9E0 with its tail 009ACEF0 / 009AD050.</summary>
public sealed class EnbShatterSplitTests
{
    private static EnbShatterVertex Vertex(float x, float y, float z)
    {
        var v = new EnbShatterVertex { Position = new Vector3(x, y, z), Normal = new Vector3(0f, 0f, 1f), PassCount = 1 };
        v.ColourA[0] = 0x10u;
        v.ColourB[0] = 0x20u;
        return v;
    }

    private static EnbShatterPolygon Polygon(params Vector3[] points)
    {
        var p = new EnbShatterPolygon { VertexCount = points.Length };
        for (int i = 0; i < points.Length; i++) p.Vertices[i] = Vertex(points[i].X, points[i].Y, points[i].Z);
        EnbShatterMeshBuilder.FitPlane(ref p);
        return p;
    }

    [Fact]
    public void SpanningQuadSplitsAtTheCutsInTheWalkOrder()
    {
        var quad = Polygon(new(-1f, -1f, 0f), new(1f, -1f, 0f), new(1f, 1f, 0f), new(-1f, 1f, 0f));
        var front = new EnbShatterPolygon();
        var back = new EnbShatterPolygon();
        EnbShatterMeshBuilder.SplitPolygon(ref quad, new Vector3(1f, 0f, 0f), 0f, ref front, ref back);

        Assert.Equal(4, front.VertexCount);
        Assert.Equal(new Vector3(0f, -1f, 0f), front.Vertices[0].Position);
        Assert.Equal(new Vector3(1f, -1f, 0f), front.Vertices[1].Position);
        Assert.Equal(new Vector3(1f, 1f, 0f), front.Vertices[2].Position);
        Assert.Equal(new Vector3(0f, 1f, 0f), front.Vertices[3].Position);

        Assert.Equal(4, back.VertexCount);
        Assert.Equal(new Vector3(0f, -1f, 0f), back.Vertices[0].Position);
        Assert.Equal(new Vector3(0f, 1f, 0f), back.Vertices[1].Position);
        Assert.Equal(new Vector3(-1f, 1f, 0f), back.Vertices[2].Position);
        Assert.Equal(new Vector3(-1f, -1f, 0f), back.Vertices[3].Position);

        // The cut vertices come from the reset stack vertex: the lerp leaves its colours (0xFFFFFFFF).
        Assert.Equal(0xFFFFFFFFu, front.Vertices[0].ColourA[0]);
        Assert.Equal(0x10u, front.Vertices[1].ColourA[0]);
        Assert.Equal(1, front.Vertices[0].PassCount);
        Assert.Equal(new Vector4(0f, 0f, 1f, 0f), front.Plane);
    }

    [Fact]
    public void PolygonOnThePlaneGoesToTheBackFromTheSecondVertex()
    {
        var tri = Polygon(new(0f, 0f, 0f), new(0f, 1f, 0f), new(0f, 0f, 1f));
        var front = new EnbShatterPolygon();
        var back = new EnbShatterPolygon();
        EnbShatterMeshBuilder.SplitPolygon(ref tri, new Vector3(1f, 0f, 0f), 0f, ref front, ref back);
        Assert.Equal(0, front.VertexCount);
        Assert.Equal(3, back.VertexCount);
        Assert.Equal(new Vector3(0f, 1f, 0f), back.Vertices[0].Position);
        Assert.Equal(new Vector3(0f, 0f, 1f), back.Vertices[1].Position);
        Assert.Equal(new Vector3(0f, 0f, 0f), back.Vertices[2].Position);
    }

    [Fact]
    public void VertexOnThePlaneAfterTheFrontJoinsTheFront()
    {
        // v0 front, v1 on, v2 back: front gets v1 (pending 1) and back gets v1 again before v2.
        var tri = Polygon(new(1f, 0f, 0f), new(0f, 1f, 0f), new(-1f, 0f, 0f));
        var front = new EnbShatterPolygon();
        var back = new EnbShatterPolygon();
        EnbShatterMeshBuilder.SplitPolygon(ref tri, new Vector3(1f, 0f, 0f), 0f, ref front, ref back);
        Assert.Equal(3, front.VertexCount);
        Assert.Equal(new Vector3(0f, 1f, 0f), front.Vertices[0].Position);
        Assert.Equal(new Vector3(0f, 0f, 0f), front.Vertices[1].Position);
        Assert.Equal(new Vector3(1f, 0f, 0f), front.Vertices[2].Position);
        Assert.Equal(3, back.VertexCount);
        Assert.Equal(new Vector3(0f, 1f, 0f), back.Vertices[0].Position);
        Assert.Equal(new Vector3(-1f, 0f, 0f), back.Vertices[1].Position);
        Assert.Equal(new Vector3(0f, 0f, 0f), back.Vertices[2].Position);
    }

    [Fact]
    public void PolygonWithoutVerticesDividesByZeroAsRetail()
    {
        var empty = new EnbShatterPolygon();
        var front = new EnbShatterPolygon();
        var back = new EnbShatterPolygon();
        Assert.Throws<DivideByZeroException>(() =>
            EnbShatterMeshBuilder.SplitPolygon(ref empty, new Vector3(1f, 0f, 0f), 0f, ref front, ref back));
    }

    [Fact]
    public void DegenerateUnderThreeOrCloseVertices()
    {
        var two = Polygon(new(0f, 0f, 0f), new(1f, 0f, 0f));
        Assert.True(EnbShatterMeshBuilder.IsDegenerate(ref two));
        var close = Polygon(new(0f, 0f, 0f), new(1f, 0f, 0f), new(1f, 0f, 0f));
        Assert.True(EnbShatterMeshBuilder.IsDegenerate(ref close));
        var tri = Polygon(new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f));
        Assert.False(EnbShatterMeshBuilder.IsDegenerate(ref tri));
    }

    [Fact]
    public void OffPlaneVertexRefitsThePlane()
    {
        var tri = Polygon(new(0f, 0f, 2f), new(1f, 0f, 2f), new(0f, 1f, 2f));
        tri.Plane = new Vector4(1f, 0f, 0f, 5f);
        Assert.False(EnbShatterMeshBuilder.IsDegenerate(ref tri));
        Assert.Equal(new Vector4(0f, 0f, 1f, 2f), tri.Plane);
    }

    [Fact]
    public void CleanDropsCloseNeighboursAndThenTheStaleLastCopy()
    {
        // The move down leaves the last vertex in the slot at the new count, which the walk then compares with it.
        var quad = Polygon(new(0f, 0f, 0f), new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f));
        Assert.False(EnbShatterMeshBuilder.CleanPolygon(ref quad));
        Assert.Equal(2, quad.VertexCount);
        Assert.Equal(new Vector3(0f, 0f, 0f), quad.Vertices[0].Position);
        Assert.Equal(new Vector3(1f, 0f, 0f), quad.Vertices[1].Position);
    }

    [Fact]
    public void CleanReadsTheSlotAtTheCount()
    {
        // Slot 3 is past the count but holds the last vertex's position: retail drops the last vertex.
        var tri = Polygon(new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f));
        tri.Vertices[3] = Vertex(0f, 1f, 0f);
        Assert.False(EnbShatterMeshBuilder.CleanPolygon(ref tri));
        Assert.Equal(2, tri.VertexCount);
    }
}
