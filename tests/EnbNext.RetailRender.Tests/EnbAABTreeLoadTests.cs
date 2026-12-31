using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// Loads write the static triangle plane scratch, which the chunk tests check.
[Collection("RetailRenderStatics")]
public sealed class EnbAABTreeLoadTests
{
    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Node(Vector3 min, Vector3 max, uint front, uint back)
    {
        var bytes = new byte[0x20];
        float[] f = [min.X, min.Y, min.Z, max.X, max.Y, max.Z];
        for (int i = 0; i < 6; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), f[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), front);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(28), back);
        return bytes;
    }

    private static byte[] Tree() => ByteFile.Container(0x90, [
        .. ByteFile.Chunk(0x91, [.. Words(3, 3), .. new byte[24]]),
        .. ByteFile.Chunk(0x92, Words(2, 0, 1)),
        .. ByteFile.Chunk(0x93, [.. Node(new(-1, -1, -1), new(1, 1, 1), 1, 2), .. Node(new(0, 0, 0), new(1, 2, 3), 0x80000000, 3), .. Node(default, default, 0x80000000, 0)])]);

    // A tree over no triangles, with a box that a tree made here would not have.
    private static byte[] EmptyTree() => ByteFile.Container(0x90, [
        .. ByteFile.Chunk(0x91, [.. Words(1, 0), .. new byte[24]]),
        .. ByteFile.Chunk(0x93, Node(new(-1, -1, -1), new(1, 2, 3), 0x80000000, 0))]);

    [Fact]
    public void AChunk90LoadsNodesAndIndices()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(3, 3, 1);
        var loader = new EnbChunkLoadClass(new ByteFile(Tree()));
        Assert.True(loader.OpenChunk());
        Assert.Equal(0, model.ReadAABTree(loader));
        var tree = model.AABTree!;
        Assert.Same(model, tree.Model);
        Assert.Equal(new uint[] { 2, 0, 1 }, tree.PolygonIndices);
        Assert.Equal(3, tree.Nodes.Length);
        Assert.Equal((1u, 2u), (tree.Nodes[0].FrontOrPoly, tree.Nodes[0].BackOrCount));
        Assert.False(tree.Nodes[0].IsLeaf);
        Assert.True(tree.Nodes[1].IsLeaf);
        Assert.Equal(new Vector3(1, 2, 3), tree.Nodes[1].Max);
        Assert.Equal(3u, tree.Nodes[1].BackOrCount);
    }

    [Fact]
    public void CollisionWithATreeGoesOnPast0092C910()
    {
        var header = new byte[0x74];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x40002);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), 0x10);
        header[8] = (byte)'M';
        var model = new EnbMeshModelClass();
        var loader = new EnbChunkLoadClass(new ByteFile([.. ByteFile.Chunk(0x1F, header), .. EmptyTree()]));
        Assert.Equal(0, model.LoadW3D(loader));
        Assert.Equal(new Vector3(1, 2, 3), Assert.Single(model.AABTree!.Nodes.ToArray()).Max); // the file's own
    }

    [Fact]
    public void ASkinnedModelsTreeIsDroppedByPostLoadAndResetDropsIt()
    {
        var skinned = new EnbMeshModelClass { Bits = EnbMeshModelBits.Skin, AABTree = new EnbAABTreeClass() };
        skinned.PostLoad();
        Assert.Null(skinned.AABTree);
        var model = new EnbMeshModelClass { AABTree = new EnbAABTreeClass() };
        model.ResetGeometry(1, 3, 1);
        Assert.Null(model.AABTree);
    }
}
