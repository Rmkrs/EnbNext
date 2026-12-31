namespace EnbNext.RetailRender.Tests;

/// <summary>The anim combo is retail's vector of entry pointers (00931630, vtable 00B10ED0) and the named pivot map's
/// names its 8-byte vector (vtable 00AE7F64). Each case would fail on a BCL list.</summary>
public sealed class EnbHAnimComboVectorTests
{
    private static EnbHAnimComboClass Combo(int count, out EnbHAnimComboEntry[] entries)
    {
        var combo = new EnbHAnimComboClass();
        entries = new EnbHAnimComboEntry[count];
        for (int i = 0; i < count; i++) combo.Add(entries[i] = new EnbHAnimComboEntry(true));
        return combo;
    }

    [Fact]
    public void AddGrowsByTheStepOfTen()
    {
        var combo = Combo(0, out _);
        Assert.Null(combo.Entries.Vector);
        combo.Add(new EnbHAnimComboEntry(true));
        Assert.Equal(10, combo.Entries.VectorMax);
        for (int i = 1; i < 21; i++) combo.Add(new EnbHAnimComboEntry(true));
        Assert.Equal((21, 30), (combo.Count, combo.Entries.VectorMax));
    }

    [Fact]
    public void AFullVectorThatCannotGrowDropsTheEntry()
    {
        var combo = Combo(10, out var entries);
        combo.Entries.GrowthStep = 0;
        combo.Add(new EnbHAnimComboEntry(true));
        Assert.Equal(10, combo.Count);
        Assert.Same(entries[9], combo.Entries[9]);
    }

    [Fact]
    public void DeleteMovesTheLaterEntriesDownAndLeavesTheLastSlot()
    {
        var combo = Combo(3, out var entries);
        combo.Delete(new EnbHAnimComboEntry(true));
        Assert.Equal(3, combo.Count);
        combo.Delete(entries[0]);
        Assert.Equal(2, combo.Count);
        Assert.Same(entries[1], combo.Entries[0]);
        Assert.Same(entries[2], combo.Entries[1]);
        Assert.Same(entries[2], combo.Entries[2]);
    }

    [Fact]
    public void ClearKeepsTheBlockAndDestroyFreesIt()
    {
        var combo = Combo(11, out var entries);
        var block = combo.Entries.Vector;
        combo.ClearEntries();
        Assert.Equal((0, 20), (combo.Count, combo.Entries.VectorMax));
        Assert.Same(block, combo.Entries.Vector);
        Assert.Same(entries[0], combo.Entries[0]);
        combo.Destroy();
        Assert.Equal((0, 0, false), (combo.Count, combo.Entries.VectorMax, combo.Entries.IsAllocated));
        Assert.Null(combo.Entries.Vector);
    }

    [Fact]
    public void NamesGrowByTheStepAndAreDroppedWhenTheyCannot()
    {
        var map = new EnbNamedPivotMap();
        for (int i = 0; i < 11; i++) map.AddName("p" + i, i);
        Assert.Equal((11, 20), (map.NameCount, map.NameMax));
        Assert.Equal(("p10", 10f), (System.Text.Encoding.ASCII.GetString(map.NameAt(10)), map.WeightAt(10)));
        map.NameStep = 0;
        for (int i = 11; i < 25; i++) map.AddName("p" + i, i);
        Assert.Equal(20, map.NameCount);
        map.Map.ReleaseRef();
    }
}
