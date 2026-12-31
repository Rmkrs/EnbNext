namespace EnbNext.RetailRender.Tests;

/// <summary>The tree destructor body 00988C20 and its use by the tree table's FreeAll 00964090.</summary>
public sealed class EnbHTreeDestroyTests
{
    [Fact]
    public void DestroyFreesThePivotsAndResetsTheFields()
    {
        var tree = new EnbHTreeClass { Name = "skel", Value18 = 2.5f };
        Assert.Equal(1, tree.PivotCount);
        tree.Destroy();
        Assert.Equal(0, tree.PivotCount);
        Assert.True(tree.Pivots.IsEmpty);
        Assert.Equal(1f, tree.Value18);
        // 00988C20 does not touch the name at +0x00.
        Assert.Equal("skel", tree.Name);
    }

    [Fact]
    public void DestroyWithoutPivotsStillResetsTheCountAndTheFloat()
    {
        var tree = EnbHTreeClass.CreateEmpty();
        tree.Value18 = 0f;
        tree.Destroy();
        Assert.Equal(0, tree.PivotCount);
        Assert.Equal(1f, tree.Value18);
    }

    [Fact]
    public void FreeAllDestroysEveryTreeInEverySlot()
    {
        var trees = new EnbHTreeManager { Count = 1 };
        var first = new EnbHTreeClass { Value18 = 3f };
        // 00964090 walks all 0x1000 slots, not just the first Count.
        var last = new EnbHTreeClass { Value18 = 4f };
        trees.Slots[0] = first;
        trees.Slots[0xFFF] = last;
        trees.FreeAll();
        foreach (var tree in new[] { first, last })
        {
            Assert.Equal(0, tree.PivotCount);
            Assert.True(tree.Pivots.IsEmpty);
            Assert.Equal(1f, tree.Value18);
        }
        Assert.All(trees.Slots, s => Assert.Null(s));
        Assert.Equal(0, trees.Count);
    }

    [Fact]
    public unsafe void ASecondFreeAllChangesNothing()
    {
        var trees = new EnbHTreeManager();
        trees.Put(new EnbHTreeClass { Name = "a" });
        trees.Put(new EnbHTreeClass { Name = "e" });
        trees.FreeAll();
        ref var names = ref trees.Names;
        for (int round = 0; round < 2; round++)
        {
            Assert.Equal(1, names.FreeHead);
            Assert.Equal([2, 0, 3, -1], new[] { names.Entries[0].Next, names.Entries[1].Next, names.Entries[2].Next, names.Entries[3].Next });
            Assert.Equal(-1, names.Buckets[1]);
            trees.FreeAll();
        }
        Assert.All(trees.Slots, s => Assert.Null(s));
        Assert.Equal(0, trees.Count);
    }
}
