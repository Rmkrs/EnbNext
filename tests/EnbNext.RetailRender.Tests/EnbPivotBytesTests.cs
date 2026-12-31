using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>A tree's pivots are one block of the retail heap, so an avatar that changes its body or its colour makes none for the garbage collector. The
/// tests run alone, so the heap's counts are theirs.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbPivotBytesTests
{
    private sealed class Animatable : EnbAnimatable3DObjClass
    {
        public Animatable(string? tree) : base(tree) { }
        private Animatable(Animatable source) : base(source) { }
        public override EnbRenderObjClass Clone() => new Animatable(this);
        public override int GetClassId() => -3;
    }

    private static (uint Used, uint Blocks) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks());
    }

    private const int Bones = 60;

    private static EnbHTreeClass Body()
    {
        var pivots = new EnbTestPivot[Bones];
        for (int i = 0; i < Bones; i++)
            pivots[i] = new() { Name = "BONE" + i, Index = i, Parent = i == 0 ? null : pivots[(i - 1) / 2], Visible = (byte)(i & 1), BaseTransform = EnbMatrix3D.Identity with { M14 = i } };
        return new EnbHTreeClass { Name = "BODY", Value18 = 2f }.SetPivots(pivots);
    }

    [Fact]
    public void A_tree_is_one_block_and_goes_with_it()
    {
        var before = Held();
        var tree = Body();
        Assert.Equal(before.Blocks + 1, Held().Blocks);
        Assert.True(Held().Used - before.Used >= Bones * sizeof(EnbPivotClass));
        var copy = EnbHTreeClass.CopyFrom(tree);
        Assert.Equal(("BODY", 2f), (copy.Name, copy.Value18));
        Assert.Equal(before.Blocks + 2, Held().Blocks);
        tree.Destroy();
        tree.Destroy();
        Assert.Equal(before.Blocks + 1, Held().Blocks);
        // The copy stands alone: its parents are its own.
        for (int i = 0; i < Bones; i++)
        {
            Assert.Equal(("BONE" + i, i, i == 0 ? -1 : (i - 1) / 2), (copy.NameOf(i), copy.Pivots[i].Index, copy.ParentOf(i)));
            Assert.Equal(((byte)(i & 1), (float)i), (copy.Pivots[i].Visible, copy.Pivots[i].BaseTransform.M14));
        }
        copy.Destroy();
        Assert.Equal(before, Held());
    }

    [Fact]
    public void A_pivot_is_found_by_the_ones_above_it()
    {
        var tree = Body();
        float way = 0f;
        for (int i = Bones - 1; i != 0; i = (i - 1) / 2) way += i;
        Assert.True(tree.SimpleEvaluatePivot(Bones - 1, EnbMatrix3D.Identity with { M24 = 3f }, out var at));
        Assert.Equal((way, 3f), (at.M14, at.M24));
        var still = new EnbHRawAnimClass { NumFrames = 2, NumPivots = Bones, FrameRate = 30f };
        still.MakeSets(Bones);
        Assert.True(tree.SimpleEvaluatePivot(still, Bones - 1, 0f, EnbMatrix3D.Identity, out at));
        Assert.Equal(way, at.M14);
        Assert.Equal((Bones / 2 - 1, 0), (tree.GetParentIndex(Bones - 1), tree.GetParentIndex(0)));
        Assert.True(tree.Pivots[7].ControlTransform.IsIdentityBits());
        still.ReleaseRef();
        tree.Destroy();
    }

    [Fact]
    public void A_file_says_which_pivot_is_above_which()
    {
        foreach (uint version in (uint[])[0x30000, 0x20000]) // the older one gets a root before its own
        {
            var assets = new EnbW3DAssetManager();
            assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(version, "T", Pivot("A", -1), Pivot("B", 0), Pivot("C", 1), Pivot("D", 1))));
            var tree = assets.GetHTree("T")!;
            int more = version < 0x30000 ? 1 : 0;
            Assert.Equal(4 + more, tree.PivotCount);
            Assert.Equal([more - 1, more, more + 1, more + 1], Enumerable.Range(more, 4).Select(tree.ParentOf));
            Assert.Equal("ABCD", string.Concat(Enumerable.Range(more, 4).Select(tree.NameOf)));
        }

        static byte[] Pivot(string name, int parent) => EnbHTreeLoadTests.Pivot(name, parent, 0, 0, 0, 0, 0, 0, 1);
    }

    [Fact]
    public void A_parent_whose_number_is_no_pivot_is_not_followed()
    {
        var tree = Body();
        tree.Pivots[1].Index = Bones;
        Assert.Throws<ArgumentOutOfRangeException>(() => { EnbHTreeClass.CopyFrom(tree); });
        tree.Destroy();
    }

    [Fact]
    public void A_tree_made_anew_gives_its_old_pivots_back()
    {
        var before = Held();
        var tree = Body();
        tree.Pivots[1].Captured = 1;
        tree.Make(["ROOT", "ARM"]);
        Assert.Equal(before.Blocks + 1, Held().Blocks);
        Assert.Equal((2, "ARM", (byte)0, (byte)1, -1), (tree.PivotCount, tree.NameOf(1), tree.Pivots[1].Captured, tree.Pivots[1].Visible, tree.ParentOf(1)));
        tree.Make([]);
        Assert.Equal(before, Held());
        tree.Destroy();
        Assert.Equal(before, Held());
    }

    [Fact]
    public void An_object_takes_its_tree_with_it_and_a_change_of_the_tree_leaves_nothing()
    {
        var body = Body();
        var before = Held();
        var first = new Animatable("");
        for (int i = 0; i < 100; i++) first.SetHTree(body);
        Assert.Equal((Bones, 0), (first.HTree!.PivotCount, first.HTree.ParentOf(2)));
        var second = (Animatable)first.Clone();
        Assert.Equal((Bones, 0), (second.HTree!.PivotCount, second.HTree.ParentOf(2)));
        first.ReleaseRef();
        Assert.Equal("BONE59", second.GetBoneName(59));
        second.ReleaseRef();
        Assert.Equal(before, Held());
        body.Destroy();
    }

    [Fact]
    public void A_change_of_the_body_makes_no_pivots_for_the_collector()
    {
        var body = Body();
        var obj = new Animatable("");
        var size = new System.Numerics.Vector3(1.1f, 0.9f, 1.05f);
        long Change(int rounds)
        {
            long at = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < rounds; i++)
            {
                var tree = EnbHTreeClass.ScaleForAvatar(body, size);   // 00780F30, 00781640
                obj.SetHTree(tree);
                tree.Destroy();
            }
            return GC.GetAllocatedBytesForCurrentThread() - at;
        }
        Change(200);
        // Two objects of the trees themselves; the pivots alone were 2 * 60 * 200 bytes.
        Assert.InRange(Change(100) / 100, 1, 128);
        obj.ReleaseRef();
        body.Destroy();
    }
}
