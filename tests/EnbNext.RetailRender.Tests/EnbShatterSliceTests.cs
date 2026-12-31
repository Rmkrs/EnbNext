using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>The recursive slice of a polygon through a ShatterPlanes tree 009AD330.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbShatterSliceTests
{
    // A node as 009AD120 leaves it, without a hierarchy behind it.
    private static EnbShatterPlaneNode Node(Vector3 normal, float distance, EnbShatterPlaneNode? front, int frontLeaf,
        EnbShatterPlaneNode? back, int backLeaf)
    {
        var n = (EnbShatterPlaneNode)RuntimeHelpers.GetUninitializedObject(typeof(EnbShatterPlaneNode));
        n.Normal = normal;
        n.Distance = distance;
        n.Front = front;
        n.FrontLeaf = frontLeaf;
        n.Back = back;
        n.BackLeaf = backLeaf;
        return n;
    }

    private static EnbShatterPolygon Polygon(params Vector3[] points)
    {
        var p = new EnbShatterPolygon { Field0 = 9, VertexCount = points.Length };
        for (int i = 0; i < points.Length; i++)
            p.Vertices[i] = new EnbShatterVertex { Position = points[i], Normal = new Vector3(0f, 0f, 1f), PassCount = 1 };
        EnbShatterMeshBuilder.FitPlane(ref p);
        return p;
    }

    private static void ClearPieces()
    {
        foreach (ref var piece in EnbShatterMeshBuilder.Pieces.AsSpan())
        {
            piece.Count = 0;
            piece.Resize(0);
        }
    }

    [Fact]
    public void SpanningQuadGoesToBothLeaves()
    {
        ClearPieces();
        try
        {
            var root = Node(new Vector3(1f, 0f, 0f), 0f, null, 3, null, 4);
            var quad = Polygon(new(-1f, -1f, 0f), new(1f, -1f, 0f), new(1f, 1f, 0f), new(-1f, 1f, 0f));
            EnbShatterMeshBuilder.SlicePolygon(root, ref quad);
            var front = EnbShatterMeshBuilder.Pieces[3];
            var back = EnbShatterMeshBuilder.Pieces[4];
            Assert.Equal(1, front.Count);
            Assert.Equal(4, front.Capacity);
            Assert.Equal(4, front[0].VertexCount);
            Assert.Equal(9, front[0].Field0);
            Assert.Equal(new Vector3(1f, -1f, 0f), front[0].Vertices[1].Position);
            Assert.Equal(1, back.Count);
            Assert.Equal(new Vector3(-1f, 1f, 0f), back[0].Vertices[2].Position);
        }
        finally { ClearPieces(); }
    }

    [Fact]
    public void WholePolygonsGoToTheirSide()
    {
        ClearPieces();
        try
        {
            var root = Node(new Vector3(1f, 0f, 0f), 0f, null, 0, null, 1);
            var ahead = Polygon(new(1f, 0f, 0f), new(2f, 0f, 0f), new(1f, 1f, 0f));
            var behind = Polygon(new(-1f, 0f, 0f), new(-2f, 0f, 0f), new(-1f, 1f, 0f));
            var on = Polygon(new(0f, 0f, 0f), new(0f, 1f, 0f), new(0f, 0f, 1f));
            EnbShatterMeshBuilder.SlicePolygon(root, ref ahead);
            EnbShatterMeshBuilder.SlicePolygon(root, ref behind);
            EnbShatterMeshBuilder.SlicePolygon(root, ref on);
            Assert.Equal(2, EnbShatterMeshBuilder.Pieces[0].Count);
            Assert.Equal(new Vector3(2f, 0f, 0f), EnbShatterMeshBuilder.Pieces[0][0].Vertices[1].Position);
            Assert.Equal(new Vector3(0f, 1f, 0f), EnbShatterMeshBuilder.Pieces[0][1].Vertices[1].Position);
            Assert.Equal(1, EnbShatterMeshBuilder.Pieces[1].Count);
            Assert.Equal(new Vector3(-2f, 0f, 0f), EnbShatterMeshBuilder.Pieces[1][0].Vertices[1].Position);
        }
        finally { ClearPieces(); }
    }

    [Fact]
    public void ChildNodesSliceAgain()
    {
        ClearPieces();
        try
        {
            var child = Node(new Vector3(0f, 1f, 0f), 0f, null, 5, null, 6);
            var root = Node(new Vector3(1f, 0f, 0f), 0f, child, -1, null, 7);
            var quad = Polygon(new(-1f, -1f, 0f), new(1f, -1f, 0f), new(1f, 1f, 0f), new(-1f, 1f, 0f));
            EnbShatterMeshBuilder.SlicePolygon(root, ref quad);
            Assert.Equal(1, EnbShatterMeshBuilder.Pieces[5].Count);
            Assert.Equal(1, EnbShatterMeshBuilder.Pieces[6].Count);
            Assert.Equal(1, EnbShatterMeshBuilder.Pieces[7].Count);
            // The front half (x >= 0) cut at y = 0: the upper quarter in leaf 5, the lower in leaf 6.
            ref var upper = ref EnbShatterMeshBuilder.Pieces[5][0];
            Assert.Equal(4, upper.VertexCount);
            for (int i = 0; i < upper.VertexCount; i++) Assert.True(upper.Vertices[i].Position.Y >= 0f);
            ref var lower = ref EnbShatterMeshBuilder.Pieces[6][0];
            Assert.Equal(4, lower.VertexCount);
            for (int i = 0; i < lower.VertexCount; i++) Assert.True(lower.Vertices[i].Position.Y <= 0f);
        }
        finally { ClearPieces(); }
    }

    [Fact]
    public void FewerThanThreeVerticesAreNotAppended()
    {
        ClearPieces();
        try
        {
            var root = Node(new Vector3(1f, 0f, 0f), 0f, null, 2, null, 2);
            var p = new EnbShatterPolygon { VertexCount = 2 };
            p.Vertices[0].Position = new Vector3(1f, 0f, 0f);
            p.Vertices[1].Position = new Vector3(2f, 0f, 0f);
            EnbShatterMeshBuilder.SlicePolygon(root, ref p);
            Assert.Equal(0, EnbShatterMeshBuilder.Pieces[2].Count);
            Assert.Equal(0, EnbShatterMeshBuilder.Pieces[2].Capacity);
        }
        finally { ClearPieces(); }
    }
}
