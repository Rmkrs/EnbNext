using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>Run with no other collection in parallel: the node pool is one for the process, and a scene of another test can take
/// the freed node first.</summary>
[Collection("EnbWW3DBeginEndRender")]
public sealed class EnbAABTreeCullTests
{
    private static EnbCullableClass Box(float x, float extent = 1f)
    {
        var obj = new EnbCullableClass();
        obj.SetCullBox(new EnbAABoxClass { Center = new Vector3(x, 0, 0), Extent = new Vector3(extent) }, true);
        return obj;
    }

    /// <summary>A frustum whose six planes bound the cube [-10, 10] (normals outward).</summary>
    private static EnbFrustumClass Cube()
    {
        var f = new EnbFrustumClass();
        f.Planes[0] = new Vector4(1, 0, 0, 10);
        f.Planes[1] = new Vector4(-1, 0, 0, 10);
        f.Planes[2] = new Vector4(0, 1, 0, 10);
        f.Planes[3] = new Vector4(0, -1, 0, 10);
        f.Planes[4] = new Vector4(0, 0, 1, 10);
        f.Planes[5] = new Vector4(0, 0, -1, 10);
        return f;
    }

    private static List<EnbCullableClass> Collected(EnbCullSystemClass system)
    {
        var list = new List<EnbCullableClass>();
        for (var o = system.GetFirstCollectedObject(); o is not null; o = EnbCullSystemClass.GetNextCollectedObject(o)) list.Add(o);
        return list;
    }

    [Fact]
    public void AFrustumCollectsTheObjectsItSeesInReverseListOrder()
    {
        var tree = new EnbAABTreeCullSystem();
        EnbCullableClass a = Box(0), b = Box(5), c = Box(50);
        tree.AddObject(a);
        tree.AddObject(b);
        tree.AddObject(c);
        Assert.Equal(3, tree.ObjectCount);
        Assert.Equal((2, 2, 2), (a.RefCount, b.RefCount, c.RefCount));
        Assert.Same(tree, a.CullLink!.System);
        Assert.Equal(new Vector3(25, 0, 0), tree.Root.Box.Center);
        Assert.Equal(new Vector3(26, 1, 1), tree.Root.Box.Extent);

        tree.CollectObjects(Cube());
        Assert.Equal([a, b], Collected(tree));
        tree.Destroy();
    }

    [Fact]
    public void RemovingAndReboxingChangeWhatIsCollected()
    {
        var tree = new EnbAABTreeCullSystem();
        EnbCullableClass a = Box(0), b = Box(5), c = Box(50);
        tree.AddObject(a);
        tree.AddObject(b);
        tree.AddObject(c);

        tree.RemoveObject(b);
        Assert.Null(b.CullLink);
        Assert.Equal((2, 1), (tree.ObjectCount, b.RefCount));
        tree.ResetCollection();
        tree.CollectObjects(Cube());
        Assert.Equal([a], Collected(tree));

        c.SetCullBox(new EnbAABoxClass { Center = new Vector3(2, 0, 0), Extent = Vector3.One });
        Assert.Equal(2, tree.ObjectCount);
        tree.ResetCollection();
        tree.CollectObjects(Cube());
        Assert.Equal([a, c], Collected(tree));
        tree.Destroy();
    }

    [Fact]
    public void PointBoxAndSphereQueriesTestEachObjectBox()
    {
        var tree = new EnbAABTreeCullSystem();
        EnbCullableClass a = Box(0), b = Box(5);
        tree.AddObject(a);
        tree.AddObject(b);

        tree.CollectObjects(new Vector3(5.5f, 0, 0));
        Assert.Equal([b], Collected(tree));
        tree.ResetCollection();
        tree.CollectObjects(new EnbAABoxClass { Center = new Vector3(2.5f, 0, 0), Extent = new Vector3(0.5f) });
        Assert.Empty(Collected(tree));
        tree.CollectObjects(new EnbAABoxClass { Center = new Vector3(-1.5f, 0, 0), Extent = new Vector3(1f) });
        Assert.Equal([a], Collected(tree));
        tree.ResetCollection();
        tree.CollectObjects(new EnbSphereClass { Center = new Vector3(3, 0, 0), Radius = 2.5f });
        Assert.Equal([a, b], Collected(tree));
        tree.Destroy();
    }

    private static byte[] Node(Vector3 center, Vector3 extent, uint flags)
    {
        var record = new byte[0x1C];
        float[] values = [center.X, center.Y, center.Z, extent.X, extent.Y, extent.Z];
        for (int i = 0; i < 6; i++) BitConverter.TryWriteBytes(record.AsSpan(i * 4), values[i]);
        BitConverter.TryWriteBytes(record.AsSpan(24), flags);
        return ByteFile.Container(0x101, [.. ByteFile.Chunk(0x102, record), .. ByteFile.Chunk(0x103)]);
    }

    private static byte[] Tree() =>
    [
        .. ByteFile.Chunk(1, 0x00, 0x00, 0x01, 0x00),
        .. Node(Vector3.Zero, new Vector3(100), 3),
        .. Node(new Vector3(-50, 0, 0), new Vector3(50, 100, 100), 0),
        .. Node(new Vector3(50, 0, 0), new Vector3(50, 100, 100), 0),
    ];

    [Fact]
    public void LoadBuildsThePreorderTableAndAddDescendsIntoTheChildHoldingTheBox()
    {
        var tree = new EnbAABTreeCullSystem();
        tree.Load(new EnbChunkLoadClass(new ByteFile(Tree())));
        Assert.Equal(3, tree.NodeCount);
        Assert.Equal(3, tree.StatNodeCount);
        var front = tree.Root.Front!;
        var back = tree.Root.Back!;
        Assert.Equal((0, 1, 2), (tree.Root.Index, front.Index, back.Index));
        Assert.Same(tree.Root, front.Parent);
        Assert.Same(back, tree.NodeTable[2]);
        Assert.Equal(new Vector3(50, 0, 0), back.Box.Center);

        var near = Box(-10);
        tree.AddObject(near);
        Assert.Same(front, ((EnbAABTreeLinkClass)near.CullLink!).Node);
        var placed = Box(10);
        tree.AddObject(placed, 2);
        Assert.Same(back, ((EnbAABTreeLinkClass)placed.CullLink!).Node);
        Assert.Equal(new Vector3(50, 0, 0), back.Box.Center);
        Assert.Equal(2, tree.ObjectCount);

        tree.CollectObjects(Cube());
        Assert.Equal([near, placed], Collected(tree));
        tree.Destroy();
        Assert.Null(near.CullLink);
        Assert.Equal(0, tree.ObjectCount);
    }

    [Fact]
    public void AWrongVersionLeavesAnEmptyRootAndTheOldTable()
    {
        var tree = new EnbAABTreeCullSystem();
        var oldTable = tree.NodeTable;
        tree.Load(new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(1, 0x00, 0x00, 0x02, 0x00))));
        Assert.Same(oldTable, tree.NodeTable);
        Assert.Null(tree.Root.Front);
        Assert.Equal(default, tree.Root.Box);
    }

    [Fact]
    public void TheNodePoolTakesBlocksOf0x100AndReusesFreedNodes()
    {
        var node = EnbAABTreeCullNodeClass.Allocate();
        int free = EnbAABTreeCullNodeClass.FreeCount;
        EnbAABTreeCullNodeClass.Free(node);
        Assert.Equal(free + 1, EnbAABTreeCullNodeClass.FreeCount);
        Assert.Same(node, EnbAABTreeCullNodeClass.Allocate());
        Assert.Equal(0, EnbAABTreeCullNodeClass.TotalCount % 0x100);
        EnbAABTreeCullNodeClass.Free(node);
    }
}
