using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The decal face collection 0092A9B0, brute force (008D0740 per triangle, no facing test) or through the AABTree
// (009B3220 / 009B32B0 with the node box test 008C51A0).
[Collection("RetailRenderStatics")]
public sealed class EnbDecalFaceCollectTests
{
    // A closed octahedron; faces 0, 2, 3 and 6 touch the +x vertex.
    private static EnbMeshModelClass Octahedron(bool tree)
    {
        Vector3[] p = [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
        ushort[] t = [0, 2, 4, 1, 4, 2, 0, 4, 3, 0, 5, 2, 1, 3, 4, 1, 2, 5, 0, 3, 5, 1, 5, 3];
        var model = new EnbMeshModelClass { Name = "OCTA", VertexCount = 6, PolygonCount = 8, PolygonIndices = [.. t], Positions = [.. p] };
        if (tree) model.BuildAABTree();
        return model;
    }

    private static EnbOBBoxClass Box(Vector3 center, Vector3 extent) => new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, Center = center, Extent = extent,
    };

    private static int[] Collect(EnbMeshModelClass model, in EnbOBBoxClass box)
    {
        var list = new EnbProjectedFaceList();
        model.CollectBoxFaces(box, list);
        return list.Count == 0 ? [] : list.Data.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryFaceInsideTheBoxIsCollectedWhicheverWayItFaces(bool tree)
    {
        var model = Octahedron(tree);
        Assert.Equal(tree, model.AABTree is not null);
        Assert.Equal(Enumerable.Range(0, 8), Collect(model, Box(Vector3.Zero, new(2, 2, 2))).Order());
        Assert.Equal([0, 2, 3, 6], Collect(model, Box(new(1, 0, 0), new(0.4f, 2, 2))).Order());
        Assert.Empty(Collect(model, Box(new(5, 0, 0), Vector3.One)));
    }

    [Fact]
    public void TheBruteForcePathKeepsTriangleOrderAndAppends()
    {
        var list = new EnbProjectedFaceList();
        list.Add(99);
        Octahedron(false).CollectBoxFaces(Box(new(1, 0, 0), new(0.4f, 2, 2)), list);
        Assert.Equal([99, 0, 2, 3, 6], list.Data.ToArray());
    }

    [Fact]
    public void TheTreeWalkSkipsANodeItsBoxDoesNotTouch()
    {
        var model = Octahedron(true);
        var list = new EnbProjectedFaceList();
        model.AABTree!.CollectBoxFaces(0, Box(new(0, 0, 3), Vector3.One), list);
        Assert.Equal(0, list.Count);
    }
}
