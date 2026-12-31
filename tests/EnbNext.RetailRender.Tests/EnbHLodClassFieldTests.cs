namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodClassFieldTests
{
    [Fact]
    public void LevelDefaults()
    {
        var level = new EnbHLodLevel();
        Assert.Equal(float.MaxValue, level.MaxScreenSize);
        Assert.Empty(level.SubObjects.Items());
        Assert.Equal(0f, level.CostPerSize);
        Assert.Equal(0f, level.Cost);
        Assert.Equal(0f, level.Value);
    }

    [Fact]
    public void EntryIsAValueWithObjectAndPivot()
    {
        var obj = new TestRenderObjClass();
        var entry = new EnbHLodSubObject { RenderObj = obj, Pivot = 3 };
        var copy = entry;
        copy.Pivot = 4;
        Assert.Same(obj, entry.RenderObj);
        Assert.Equal(3, entry.Pivot);
        Assert.True(typeof(EnbHLodSubObject).IsValueType);
    }
}
