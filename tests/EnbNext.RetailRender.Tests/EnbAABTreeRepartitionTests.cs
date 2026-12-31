using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>008D9CB0 Re_Partition and its partition 008DBD90 (CRT rand: EnbCrtRand.Shared, so in the shared collection).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAABTreeRepartitionTests
{
    private static EnbCullableClass Box(float x, float extent = 1f)
    {
        var obj = new EnbCullableClass();
        obj.SetCullBox(new EnbAABoxClass { Center = new Vector3(x, 0, 0), Extent = new Vector3(extent) }, true);
        return obj;
    }

    private static List<EnbCullableClass> Objects(EnbAABTreeCullNodeClass node)
    {
        var list = new List<EnbCullableClass>();
        for (var o = node.Objects; o is not null; o = ((EnbAABTreeLinkClass)o.CullLink!).NextObject) list.Add(o);
        return list;
    }

    [Fact]
    public void TwoObjectsMoveToANewRootWithoutASplit()
    {
        var saved = EnbCrtRand.Shared;
        EnbCrtRand.Shared = new EnbCrtRand();
        try
        {
            var tree = new EnbAABTreeCullSystem();
            EnbCullableClass a = Box(0), b = Box(10);
            tree.AddObject(a);
            tree.AddObject(b);
            var oldRoot = tree.Root;
            tree.Repartition();
            Assert.NotSame(oldRoot, tree.Root);
            // The old list b, a is taken from its head: b first, then a at the new head.
            Assert.Equal([a, b], Objects(tree.Root));
            Assert.Same(tree.Root, ((EnbAABTreeLinkClass)a.CullLink!).Node);
            Assert.Equal(new Vector3(5, 0, 0), tree.Root.Box.Center);
            Assert.Equal(new Vector3(6, 1, 1), tree.Root.Box.Extent);
            Assert.Null(tree.Root.Front);
            Assert.Null(tree.Root.Back);
            Assert.Equal((1, 1, 2), (tree.NodeCount, tree.StatNodeCount, tree.ObjectCount));
            Assert.Equal(1u, EnbCrtRand.Shared.State); // no rand below 3 objects
            tree.Destroy();
        }
        finally { EnbCrtRand.Shared = saved; }
    }

    [Fact]
    public void ThreeObjectsSplitOnTheCheapestFaceAfterTheRandomTriesFail()
    {
        var saved = EnbCrtRand.Shared;
        EnbCrtRand.Shared = new EnbCrtRand();
        try
        {
            var tree = new EnbAABTreeCullSystem();
            EnbCullableClass a = Box(0), b = Box(100), c = Box(200);
            tree.AddObject(a);
            tree.AddObject(b);
            tree.AddObject(c);
            tree.Repartition();
            // rand 41 / 18467, 6334 / 26500, 19169 / 15724: c z-min, b z-max, c z-max put every centre on one side (cost
            // FLT_MAX), so 008DCB60 tries every face: a's x max (1.0) costs 2*2*2*102 + 1*2*2*2 = 824 first and stays.
            var check = new EnbCrtRand();
            for (int i = 0; i < 6; i++) check.Next();
            Assert.Equal(check.State, EnbCrtRand.Shared.State);
            var root = tree.Root;
            Assert.Empty(Objects(root));
            Assert.Equal(new Vector3(100, 0, 0), root.Box.Center);
            Assert.Equal(new Vector3(101, 1, 1), root.Box.Extent);
            var front = root.Front!;
            var back = root.Back!;
            Assert.Same(root, front.Parent);
            Assert.Same(root, back.Parent);
            Assert.Equal([c, b], Objects(front));
            Assert.Equal([a], Objects(back));
            Assert.Equal(new Vector3(150, 0, 0), front.Box.Center);
            Assert.Equal(new Vector3(51f + 1e-4f, 1f + 1e-4f, 1f + 1e-4f), front.Box.Extent);
            Assert.Equal(Vector3.Zero, back.Box.Center);
            Assert.Equal(new Vector3(1f + 1e-4f), back.Box.Extent);
            Assert.Equal((3, 3, 0, 0, 0), (tree.NodeCount, tree.StatNodeCount, tree.StatNodesVisited, tree.StatNodesAccepted, tree.StatNodesTriviallyAccepted));
            Assert.Equal((0, 1, 2), (root.Index, front.Index, back.Index));
            Assert.Same(front, tree.NodeTable[1]);
            Assert.Equal(3, tree.ObjectCount);
            tree.Destroy();
        }
        finally { EnbCrtRand.Shared = saved; }
    }

    [Fact]
    public void AnEmptySideKeepsTheX87ExtentOnXAndOverflowsOnYAndZ()
    {
        var box = EnbAABTreeCullSystem.HalfBox(new Vector3(float.MaxValue), new Vector3(-float.MaxValue));
        Assert.Equal(Vector3.Zero, box.Center);
        Assert.Equal(-float.MaxValue, box.Extent.X);
        Assert.Equal(float.NegativeInfinity, box.Extent.Y);
        Assert.Equal(float.NegativeInfinity, box.Extent.Z);
    }

    [Fact]
    public void ThePlaneTestAndThe24BitRounding()
    {
        Assert.Equal(1, EnbAABTreeCullSystem.ClassifyPoint(0, 0f, new Vector3(2e-6f, 0, 0)));
        Assert.Equal(4, EnbAABTreeCullSystem.ClassifyPoint(1, 0f, new Vector3(0, 1e-6f, 0)));
        Assert.Equal(2, EnbAABTreeCullSystem.ClassifyPoint(2, 0f, new Vector3(0, 0, -2e-6f)));
        Assert.Equal(2, EnbAABTreeCullSystem.ClassifyPoint(0, 0f, new Vector3(float.NaN, 0, 0)));
        Assert.Equal(1.0, EnbAABTreeCullSystem.Pc24(1.0 + Math.Pow(2, -24)));
        Assert.Equal(1.0 + Math.Pow(2, -22), EnbAABTreeCullSystem.Pc24(1.0 + 3 * Math.Pow(2, -24)));
        Assert.Equal(2.0 * float.MaxValue, EnbAABTreeCullSystem.Pc24(2.0 * float.MaxValue));
    }
}
