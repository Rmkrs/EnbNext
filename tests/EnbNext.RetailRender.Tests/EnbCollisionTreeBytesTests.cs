using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The two arrays of a collision tree lie on retail's heap and go with its last release; what the builder needs is one block there,
/// given back when the tree is made. The tests run alone, so the heap's counts are theirs.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbCollisionTreeBytesTests
{
    private static (uint Used, uint Blocks) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks());
    }

    // So many triangles in a row.
    private static EnbMeshModelClass Row(int count)
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(count, count * 3, 1);
        for (int i = 0; i < count; i++)
        {
            model.Positions[i * 3] = new(i, 0, 0);
            model.Positions[i * 3 + 1] = new(i + 0.5f, 0, i % 3 * 0.25f);
            model.Positions[i * 3 + 2] = new(i, 1 + i % 2, 0.5f);
            for (int k = 0; k < 3; k++) model.PolygonIndices[i * 3 + k] = (ushort)(i * 3 + k);
        }
        return model;
    }

    private static long Bytes(Action what)
    {
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        what();
        return GC.GetAllocatedBytesForCurrentThread() - bytes;
    }

    [Fact]
    public void A_tree_costs_the_heap_one_object_whatever_its_size()
    {
        EnbMeshModelClass small = Row(3), large = Row(3000);
        void Drop(EnbMeshModelClass model) { var tree = model.AABTree!; tree.AddRef(); model.AABTree = null; tree.ReleaseRef(); if (tree.RefCount > 0) tree.ReleaseRef(); }
        Action build = small.BuildAABTree, buildLarge = large.BuildAABTree;
        for (int i = 0; i < 3; i++) { build(); Drop(small); buildLarge(); Drop(large); }
        var before = Held();
        long one = Bytes(build), other = Bytes(buildLarge);
        Assert.Equal(one, other);
        Assert.InRange(one, 1, 120);
        Assert.True(large.AABTree!.Nodes.Length > 500);
        Assert.Equal(3000, large.AABTree.PolygonIndices.Length);
        // Two arrays each, and nothing of the builder.
        Assert.Equal(before.Blocks + 4, Held().Blocks);
        Drop(small);
        Drop(large);
        Assert.Equal(before, Held());
    }

    [Fact]
    public void A_copy_has_its_own_arrays()
    {
        var before = Held();
        var tree = new EnbAABTreeClass { Nodes = [new EnbAABTreeNode { FrontOrPoly = 0x80000000, BackOrCount = 2 }], PolygonIndices = [4, 5] };
        var copy = new EnbAABTreeClass { Nodes = [default, default, default], PolygonIndices = [1] };
        copy.CopyFrom(tree);
        Assert.Equal(before.Blocks + 4, Held().Blocks);
        tree.PolygonIndices[0] = 9;
        tree.ReleaseRef();
        Assert.Equal((0, 0), (tree.Nodes.Length, tree.PolygonIndices.Length));
        Assert.Equal((1, 2u), (copy.Nodes.Length, copy.Nodes[0].BackOrCount));
        Assert.Equal([4u, 5u], copy.PolygonIndices.ToArray());
        copy.CopyFrom(new EnbAABTreeClass());
        Assert.Equal(before, Held());
    }

    private static byte[] Tree(uint nodes, uint polygons, uint first)
    {
        var header = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(header, nodes);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), polygons);
        var node = new byte[nodes * 0x20];
        for (int i = 0; i < nodes; i++) BinaryPrimitives.WriteUInt32LittleEndian(node.AsSpan(i * 0x20 + 0x18), first);
        return ByteFile.Container(0x90, [.. ByteFile.Chunk(0x91, header), .. ByteFile.Chunk(0x92, new byte[polygons * 4]), .. ByteFile.Chunk(0x93, node)]);
    }

    /// <summary>A tree of a file, and one that is refused after it was read.</summary>
    [Theory]
    [InlineData(0x80000000u, true)]
    [InlineData(0u, false)]
    public void A_loaded_tree_leaves_nothing(uint first, bool good)
    {
        var model = Row(3);
        var before = Held();
        var loader = new EnbChunkLoadClass(new ByteFile(Tree(1, 3, first)));
        Assert.True(loader.OpenChunk());
        model.ReadAABTree(loader);
        Assert.Equal(good, model.AABTree is not null);
        Assert.Equal(before.Blocks + (good ? 2u : 0), Held().Blocks);
        if (!good) return;
        // Again: the tree before goes.
        var again = new EnbChunkLoadClass(new ByteFile(Tree(1, 3, first)));
        Assert.True(again.OpenChunk());
        model.ReadAABTree(again);
        Assert.Equal(before.Blocks + 2, Held().Blocks);
        model.AABTree!.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>A file that says how many there are and does not have them: all are 0, whatever lay on the heap before.</summary>
    [Fact]
    public void What_a_file_leaves_out_is_0()
    {
        foreach (uint bytes in new[] { 0x40u, 12u })
        {
            var dirty = EnbRetailHeap.AllocateMemory(bytes);
            new Span<byte>(dirty, (int)bytes).Fill(0xEE);
            EnbRetailHeap.FreeMemory(dirty);
        }
        var header = new byte[0x20];
        header[0] = 2;
        header[4] = 3;
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x90, [.. ByteFile.Chunk(0x91, header), .. ByteFile.Chunk(0x99, new byte[0x80])])));
        Assert.True(loader.OpenChunk());
        var tree = new EnbAABTreeClass();
        Assert.True(tree.Load(loader));
        Assert.Equal([default, default], tree.Nodes.ToArray());
        Assert.Equal([0u, 0u, 0u], tree.PolygonIndices.ToArray());
        tree.ReleaseRef();
    }

    /// <summary>The front half is built before the back half: each split draws from the one rand. The sum is that of the tree as it was built on the GC
    /// heap, when all the installed meshes gave the same trees in both.</summary>
    [Fact]
    public void A_large_tree_is_the_one_it_was()
    {
        var saved = EnbCrtRand.Shared;
        try
        {
            EnbCrtRand.Shared = new EnbCrtRand { State = 1 };
            var model = Row(200);
            model.BuildAABTree();
            var tree = model.AABTree!;
            ulong sum = 14695981039346656037;
            foreach (byte b in System.Runtime.InteropServices.MemoryMarshal.AsBytes(tree.Nodes)) sum = (sum ^ b) * 1099511628211;
            foreach (uint i in tree.PolygonIndices) sum = (sum ^ i) * 1099511628211;
            Assert.Equal(0x17A27B8CE9B6A890UL, sum);
        }
        finally { EnbCrtRand.Shared = saved; }
    }

    [Fact]
    public void A_scaled_model_has_one_tree()
    {
        var model = Row(40);
        model.BuildAABTree();
        var before = Held();
        model.Scale(new Vector3(2f));
        Assert.Equal(before, Held());
        model.Scale(new Vector3(1f, 2f, 3f));
        Assert.Equal(before.Blocks, Held().Blocks);
        Assert.Equal(40, model.AABTree!.PolygonIndices.Length);
    }
}
