namespace EnbNext.RetailRender.Tests;

/// <summary>0047D440: the single-element insert of the decorations' std::string vector, with room and with the new
/// storage of count + max(count, 1).</summary>
public sealed class EnbLandDecorationPlacementTests
{
    [Fact]
    public void InsertPutsTheValueAtPosAndReturnsPos()
    {
        var v = new EnbStdVector<string>();
        Assert.Equal(0, v.Insert(0, "b"));
        Assert.Equal(1, v.Capacity);
        Assert.Equal(0, v.Insert(0, "a"));
        Assert.Equal(2, v.Capacity);
        Assert.Equal(2, v.Insert(2, "d"));
        Assert.Equal(4, v.Capacity);
        // With room: the elements from pos move up one.
        Assert.Equal(2, v.Insert(2, "c"));
        Assert.Equal(4, v.Capacity);
        Assert.Equal(new[] { "a", "b", "c", "d" }, v.AsSpan().ToArray());
        Assert.Equal(1, v.Insert(1, "x"));
        Assert.Equal(8, v.Capacity);
        Assert.Equal(new[] { "a", "x", "b", "c", "d" }, v.AsSpan().ToArray());
    }
}
