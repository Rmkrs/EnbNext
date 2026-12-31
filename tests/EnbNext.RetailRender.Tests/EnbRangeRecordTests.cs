namespace EnbNext.RetailRender.Tests;

public sealed class EnbRangeRecordTests
{
    [Fact]
    public void RecordsAreAddedAtTheTail()
    {
        var model = new EnbMeshModelClass();
        Assert.Empty(model.Ranges().Items());
        var container = new EnbRigidContainer(0x112, false);
        var category = new CategoryView(container, null, null, 0, null, 0);
        Assert.Empty(category.Ranges().Items());
        var first = new RangeView(30, model, category, 100, 6, false);
        var second = new RangeView(12, model, category, 140, 36, true);
        // 009D1160 is Add_Tail: Render walks the records in the order they were made.
        Assert.Equal([first, second], model.Ranges().Items());
        Assert.Same(model, first.Model); Assert.Equal(category, first.Category);
        Assert.Equal(6, first.IndexStart); Assert.Equal(100, first.VertexBase); Assert.Equal(30, first.IndexCount);
        Assert.Equal(0, first.MinVertex); Assert.Equal(0, first.VertexSpan); Assert.False(first.Strip);
        Assert.True(second.Strip);
        Assert.Empty(category.Ranges().Items());
    }
}
