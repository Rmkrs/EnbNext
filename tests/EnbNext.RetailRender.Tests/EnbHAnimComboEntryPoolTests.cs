namespace EnbNext.RetailRender.Tests;

/// <summary>Retail's pool of the 0x18 combo entries (00C00708: 005170F0, the inline frees of 009318E0 / 009317C0 /
/// 005DD2E0, the counted constructor 00931660). The pool is one per process, so the cases compare differences.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbHAnimComboEntryPoolTests
{
    [Fact]
    public void TheLastEntryFreedIsTheNextOneTaken()
    {
        var a = EnbHAnimComboEntryPool.Allocate(true);
        var b = EnbHAnimComboEntryPool.Allocate(true);
        int free = EnbHAnimComboEntryPool.FreeCount;
        EnbHAnimComboEntryPool.Free(a);
        EnbHAnimComboEntryPool.Free(b);
        Assert.Equal(free + 2, EnbHAnimComboEntryPool.FreeCount);
        Assert.Same(b, EnbHAnimComboEntryPool.Allocate(false));
        Assert.Same(a, EnbHAnimComboEntryPool.Allocate(false));
        Assert.Equal(free, EnbHAnimComboEntryPool.FreeCount);
        EnbHAnimComboEntryPool.Free(a);
        EnbHAnimComboEntryPool.Free(b);
    }

    [Fact]
    public void AnEmptyFreeListTakesABlockOf256()
    {
        var taken = new List<EnbHAnimComboEntry>();
        while (EnbHAnimComboEntryPool.FreeCount != 0) taken.Add(EnbHAnimComboEntryPool.Allocate(true));
        int total = EnbHAnimComboEntryPool.TotalCount;
        taken.Add(EnbHAnimComboEntryPool.Allocate(true));
        Assert.Equal((total + 0x100, 0xFF), (EnbHAnimComboEntryPool.TotalCount, EnbHAnimComboEntryPool.FreeCount));
        foreach (var entry in taken) EnbHAnimComboEntryPool.Free(entry);
        Assert.Equal(0xFF + taken.Count, EnbHAnimComboEntryPool.FreeCount);
    }

    [Fact]
    public void ATakenEntryIsConstructedAgain()
    {
        var entry = EnbHAnimComboEntryPool.Allocate(true);
        entry.Frame = 3f;
        entry.PrevFrame = 2f;
        entry.Weight = 0.25f;
        entry.PivotMap = new EnbPivotWeightMap();
        EnbHAnimComboEntryPool.Free(entry);
        Assert.Same(entry, EnbHAnimComboEntryPool.Allocate(false));
        Assert.Equal((0f, 0f, 1f, false), (entry.Frame, entry.PrevFrame, entry.Weight, entry.Shared));
        Assert.True(entry.PivotMap.IsNull);
        EnbHAnimComboEntryPool.Free(entry);
    }

    [Fact]
    public void ClearGivesBackOnlyTheEntriesThatAreNotShared()
    {
        var combo = new EnbHAnimComboClass(2);
        Assert.Equal((2, 2), (combo.Count, combo.Entries.VectorMax));
        var shared = new EnbHAnimComboEntry(true);
        combo.Add(shared);
        Assert.Equal(12, combo.Entries.VectorMax);
        var first = combo.Entries[0];
        int free = EnbHAnimComboEntryPool.FreeCount;
        combo.ClearEntries();
        Assert.Equal((0, free + 2), (combo.Count, EnbHAnimComboEntryPool.FreeCount));
        // Cleared from the last entry down, so the first one is the free head.
        Assert.Same(first, EnbHAnimComboEntryPool.Allocate(false));
        EnbHAnimComboEntryPool.Free(first);
    }
}
