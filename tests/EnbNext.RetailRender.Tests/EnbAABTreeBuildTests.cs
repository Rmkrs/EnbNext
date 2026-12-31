using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbAABTreeBuildTests
{
    // A 10 x 10 grid of quads, two triangles each, with a little height so boxes are not flat.
    private static (ushort[] Polygons, Vector3[] Vertices) Grid()
    {
        var vertices = new List<Vector3>();
        for (int y = 0; y <= 10; y++)
            for (int x = 0; x <= 10; x++)
                vertices.Add(new Vector3(x, y, MathF.Sin(x * 0.7f) + MathF.Cos(y * 0.4f)));
        var polygons = new List<ushort>();
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 10; x++)
            {
                ushort a = (ushort)(y * 11 + x), b = (ushort)(a + 1), c = (ushort)(a + 11), d = (ushort)(c + 1);
                polygons.AddRange([a, b, d, a, d, c]);
            }
        return ([.. polygons], [.. vertices]);
    }

    private static (ushort[] Polygons, Vector3[] Vertices) Small()
        => ([0, 1, 2, 1, 3, 2, 2, 3, 4], [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 1), new(0, 2, 2)]);

    private static EnbAABTreeClass Build((ushort[] Polygons, Vector3[] Vertices) mesh, uint state = 1)
    {
        var saved = EnbCrtRand.Shared;
        try
        {
            EnbCrtRand.Shared = new EnbCrtRand { State = state };
            var builder = new EnbAABTreeBuilder();
            builder.Build(mesh.Polygons.Length / 3, mesh.Polygons, mesh.Vertices.Length, mesh.Vertices);
            var tree = EnbAABTreeClass.FromBuilder(builder);
            builder.Dispose();
            return tree;
        }
        finally
        {
            EnbCrtRand.Shared = saved;
        }
    }

    private static (Vector3 Min, Vector3 Max) Bounds((ushort[] Polygons, Vector3[] Vertices) mesh, int polygon)
    {
        var a = mesh.Vertices[mesh.Polygons[polygon * 3]];
        var b = mesh.Vertices[mesh.Polygons[polygon * 3 + 1]];
        var c = mesh.Vertices[mesh.Polygons[polygon * 3 + 2]];
        return (Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
    }

    private static bool Inside(Vector3 min, Vector3 max, Vector3 boxMin, Vector3 boxMax)
        => min.X >= boxMin.X && min.Y >= boxMin.Y && min.Z >= boxMin.Z && max.X <= boxMax.X && max.Y <= boxMax.Y && max.Z <= boxMax.Z;

    private static bool Overlap(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax)
        => aMin.X <= bMax.X && aMax.X >= bMin.X && aMin.Y <= bMax.Y && aMax.Y >= bMin.Y && aMin.Z <= bMax.Z && aMax.Z >= bMin.Z;

    private static bool SegmentHitsBox(Vector3 p, Vector3 q, Vector3 min, Vector3 max)
    {
        float t0 = 0f, t1 = 1f;
        var d = q - p;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
            float v = axis == 0 ? d.X : axis == 1 ? d.Y : d.Z;
            float lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
            float hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
            if (v == 0f) { if (o < lo || o > hi) return false; continue; }
            float a = (lo - o) / v, b = (hi - o) / v;
            if (a > b) (a, b) = (b, a);
            t0 = Math.Max(t0, a); t1 = Math.Min(t1, b);
            if (t0 > t1) return false;
        }
        return true;
    }

    private static SortedSet<int> Query(EnbAABTreeClass tree, (ushort[] Polygons, Vector3[] Vertices) mesh, Func<Vector3, Vector3, bool> hits)
    {
        var found = new SortedSet<int>();
        var stack = new Stack<int>([0]);
        while (stack.Count > 0)
        {
            var node = tree.Nodes[stack.Pop()];
            if (!hits(node.Min, node.Max)) continue;
            if (node.IsLeaf)
            {
                int first = (int)(node.FrontOrPoly & 0x7FFFFFFF);
                for (int i = 0; i < node.BackOrCount; i++)
                {
                    int polygon = (int)tree.PolygonIndices[first + i];
                    var (min, max) = Bounds(mesh, polygon);
                    if (hits(min, max)) found.Add(polygon);
                }
            }
            else
            {
                stack.Push((int)node.FrontOrPoly);
                stack.Push((int)node.BackOrCount);
            }
        }
        return found;
    }

    private static SortedSet<int> Brute((ushort[] Polygons, Vector3[] Vertices) mesh, Func<Vector3, Vector3, bool> hits)
    {
        var found = new SortedSet<int>();
        for (int i = 0; i < mesh.Polygons.Length / 3; i++)
        {
            var (min, max) = Bounds(mesh, i);
            if (hits(min, max)) found.Add(i);
        }
        return found;
    }

    public static TheoryData<bool> Meshes => new() { true, false };

    [Theory]
    [MemberData(nameof(Meshes))]
    public void EveryPolygonOnceAndBoxesNest(bool grid)
    {
        var mesh = grid ? Grid() : Small();
        var tree = Build(mesh);
        int n = mesh.Polygons.Length / 3;
        Assert.Equal(Enumerable.Range(0, n).Select(i => (uint)i), tree.PolygonIndices.ToArray().Order());
        for (int i = 0; i < tree.Nodes.Length; i++)
        {
            var node = tree.Nodes[i];
            if (node.IsLeaf)
            {
                int first = (int)(node.FrontOrPoly & 0x7FFFFFFF);
                for (int k = 0; k < node.BackOrCount; k++)
                {
                    var (min, max) = Bounds(mesh, (int)tree.PolygonIndices[first + k]);
                    Assert.True(Inside(min, max, node.Min, node.Max));
                }
            }
            else
            {
                var front = tree.Nodes[(int)node.FrontOrPoly];
                var back = tree.Nodes[(int)node.BackOrCount];
                Assert.True(Inside(front.Min, front.Max, node.Min, node.Max));
                Assert.True(Inside(back.Min, back.Max, node.Min, node.Max));
            }
        }
        if (grid) Assert.True(tree.Nodes.Length > 1);
    }

    [Fact]
    public void UnderFiveTrianglesIsOneLeaf()
    {
        var tree = Build(Small());
        Assert.Equal(1, tree.Nodes.Length);
        Assert.True(tree.Nodes[0].IsLeaf);
        Assert.Equal((0x80000000u, 3u), (tree.Nodes[0].FrontOrPoly, tree.Nodes[0].BackOrCount));
    }

    [Fact]
    public void TheSameStateGivesTheSameTree()
    {
        var a = Build(Grid(), 7);
        var b = Build(Grid(), 7);
        Assert.Equal(a.Nodes.ToArray(), b.Nodes.ToArray());
        Assert.Equal(a.PolygonIndices, b.PolygonIndices);
    }

    [Fact]
    public void BoxAndRayQueriesMatchBruteForce()
    {
        var mesh = Grid();
        var tree = Build(mesh);
        var random = new Random(1234);
        float R(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
        for (int i = 0; i < 50; i++)
        {
            var c = new Vector3(R(-1, 11), R(-1, 11), R(-2, 2));
            var h = new Vector3(R(0, 2), R(0, 2), R(0, 1));
            Func<Vector3, Vector3, bool> box = (min, max) => Overlap(min, max, c - h, c + h);
            Assert.Equal(Brute(mesh, box), Query(tree, mesh, box));

            var p = new Vector3(R(-1, 11), R(-1, 11), R(-3, 3));
            var q = new Vector3(R(-1, 11), R(-1, 11), R(-3, 3));
            Func<Vector3, Vector3, bool> ray = (min, max) => SegmentHitsBox(p, q, min, max);
            Assert.Equal(Brute(mesh, ray), Query(tree, mesh, ray));
        }
    }
}
