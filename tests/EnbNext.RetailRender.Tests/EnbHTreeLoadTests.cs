using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbHTreeLoadTests
{
    internal static byte[] Header(uint version, string name, int count)
    {
        var bytes = new byte[0x24];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, version);
        Encoding.ASCII.GetBytes(name).CopyTo(bytes, 4);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x14), count);
        return bytes;
    }

    internal static byte[] Pivot(string name, int parent, float x, float y, float z, float qx, float qy, float qz, float qw)
    {
        var bytes = new byte[0x3C];
        Encoding.ASCII.GetBytes(name).CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x10), parent);
        float[] values = [x, y, z, 0, 0, 0, qx, qy, qz, qw];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(0x14 + i * 4), values[i]);
        return bytes;
    }

    internal static byte[] TreeChunk(uint version, string name, params byte[][] pivots)
        => ByteFile.Container(0x100, [.. ByteFile.Chunk(0x101, Header(version, name, pivots.Length)),
            .. ByteFile.Chunk(0x102, [.. pivots.SelectMany(p => p)])]);

    private static readonly float Half = MathF.Sqrt(0.5f);

    [Fact]
    public void ATwoPivotTreeLoadsAndGetHTreeFindsIt()
    {
        var assets = new EnbW3DAssetManager();
        var file = new ByteFile(TreeChunk(0x30000, "SHIPTREE",
            Pivot("ROOT", -1, 1, 2, 3, 0, 0, 0, 1),
            Pivot("ARM", 0, 0, 0, 5, 0, 0, Half, Half)));
        Assert.True(assets.Load3DAssetsFromFile(file));
        var tree = assets.GetHTree("shiptree");
        Assert.NotNull(tree);
        Assert.Equal((1, "SHIPTREE", 2), (assets.HTrees.Count, tree!.Name, tree.PivotCount));
        var (root, arm) = (tree.Pivots[0], tree.Pivots[1]);
        Assert.Equal(("ROOT", 0, -1), (tree.NameOf(0), root.Index, tree.ParentOf(0)));
        Assert.Equal((1f, 2f, 3f), (root.BaseTransform.M14, root.BaseTransform.M24, root.BaseTransform.M34));
        Assert.Equal(("ARM", 0), (tree.NameOf(1), tree.ParentOf(1)));
        Assert.Equal((0f, 0f, 5f), (arm.BaseTransform.M14, arm.BaseTransform.M24, arm.BaseTransform.M34));
        // A quarter turn about Z.
        Assert.Equal(0f, arm.BaseTransform.M11, 6);
        Assert.Equal(1f, MathF.Abs(arm.BaseTransform.M12), 6);
        Assert.Equal(-arm.BaseTransform.M12, arm.BaseTransform.M21, 6);
        Assert.Equal(1f, arm.BaseTransform.M33, 6);
    }

    [Fact]
    public void ASecondTreeOfTheSameNameKeepsTheFirst()
    {
        var assets = new EnbW3DAssetManager();
        assets.Load3DAssetsFromFile(new ByteFile(TreeChunk(0x30000, "T", Pivot("A", -1, 0, 0, 0, 0, 0, 0, 1))));
        assets.Load3DAssetsFromFile(new ByteFile(TreeChunk(0x30000, "t",
            Pivot("A", -1, 0, 0, 0, 0, 0, 0, 1), Pivot("B", 0, 0, 0, 0, 0, 0, 0, 1))));
        Assert.Equal(1, assets.HTrees.Count);
        Assert.Equal(1, assets.GetHTree("T")!.PivotCount);
    }

    [Fact]
    public void AnOldVersionAddsTheRootPivot()
    {
        var assets = new EnbW3DAssetManager();
        assets.Load3DAssetsFromFile(new ByteFile(TreeChunk(0x20000, "OLD", Pivot("BODY", -1, 0, 1, 0, 0, 0, 0, 1))));
        var tree = assets.GetHTree("OLD")!;
        Assert.Equal(2, tree.PivotCount);
        Assert.Equal("RootTransform", tree.NameOf(0));
        Assert.Equal((-1, 0), (tree.ParentOf(0), tree.ParentOf(1)));
        Assert.Equal(("BODY", 1, 1f), (tree.NameOf(1), tree.Pivots[1].Index, tree.Pivots[1].BaseTransform.M24));
    }

    [Fact]
    public void AMissingTreeWithoutAutoLoadIsNull()
    {
        var assets = new EnbW3DAssetManager();
        Assert.Null(assets.GetHTree("NONE"));
        Assert.Empty(EnbHashTemplateTests.Names(in assets.Statistics.HierarchyMissingNames));
    }

    [Fact]
    public void AShortPivotRecordFailsTheLoad()
    {
        var assets = new EnbW3DAssetManager();
        var bytes = ByteFile.Container(0x100, [.. ByteFile.Chunk(0x101, Header(0x30000, "BAD", 2)),
            .. ByteFile.Chunk(0x102, Pivot("A", -1, 0, 0, 0, 0, 0, 0, 1))]);
        assets.Load3DAssetsFromFile(new ByteFile(bytes));
        Assert.Equal(0, assets.HTrees.Count);
        Assert.Null(assets.GetHTree("BAD"));
    }
}
