using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The projected face collection 0092AAE0, brute force (facing test + 008D0740) or through the AABTree (009B3560 /
// 009B3610 with the node box test 008C51A0).
[Collection("RetailRenderStatics")]
public sealed class EnbMaterialPassTreeCollectTests
{
    // A closed octahedron, every triangle wound outward; faces 0, 1, 2 and 4 face up (+z), 0 and 2 touch the +x vertex.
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

    private static int[] Collect(EnbMeshModelClass model, in EnbOBBoxClass box, Vector3 dir)
    {
        var list = new EnbProjectedFaceList();
        model.CollectProjectedFaces(box, dir, list);
        return list.Count == 0 ? [] : list.Data.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyFacesFacingTheProjectorInsideItsBoxAreCollected(bool tree)
    {
        var model = Octahedron(tree);
        Assert.Equal(tree, model.AABTree is not null);
        var down = new Vector3(0, 0, -1);
        Assert.Equal([0, 1, 2, 4], Collect(model, Box(Vector3.Zero, new(2, 2, 2)), down).Order());
        Assert.Equal([0, 2], Collect(model, Box(new(1, 0, 0.5f), new(0.4f, 2, 2)), down).Order());
        Assert.Equal([3, 6], Collect(model, Box(new(1, 0, -0.5f), new(0.4f, 2, 2)), -down).Order());
        Assert.Empty(Collect(model, Box(new(5, 0, 0), Vector3.One), down));
    }

    [Fact]
    public void TheBruteForcePathKeepsTriangleOrder()
    {
        Assert.Equal([0, 1, 2, 4], Collect(Octahedron(false), Box(Vector3.Zero, new(2, 2, 2)), new(0, 0, -1)));
    }

    [Fact]
    public void TheTreeWalkSkipsANodeItsBoxDoesNotTouch()
    {
        var model = Octahedron(true);
        var list = new EnbProjectedFaceList();
        model.AABTree!.CollectProjectedFaces(0, Box(new(0, 0, 3), Vector3.One), new(0, 0, -1), list);
        Assert.Equal(0, list.Count);
    }
}
