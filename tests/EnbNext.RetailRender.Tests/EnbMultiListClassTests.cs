namespace EnbNext.RetailRender.Tests;

/// <summary>A test object that can sit on multi-lists: it keeps its node chain head (MultiListObjectClass +4).</summary>
public sealed class EnbMultiListTestItem(string name) : IEnbMultiListObject
{
    public string Name { get; } = name;
    public EnbMultiListNode? MultiListHead { get; set; }
    public override string ToString() => Name;
}

public sealed class EnbMultiListClassTests
{
    private static string[] Names(EnbMultiListClass<EnbMultiListTestItem> list) => [.. list.Items().Select(i => i.Name)];

    [Fact]
    public void HeadAndTailInsertsOrderTheWalk()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        EnbMultiListTestItem a = new("A"), b = new("B"), c = new("C");
        Assert.True(list.AddHead(a));
        Assert.True(list.AddHead(b));
        Assert.True(list.AddTail(c));
        Assert.Equal(["B", "A", "C"], Names(list));
    }

    [Fact]
    public void AListedItemIsNotLinkedTwiceWithOnlyOnce()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        var a = new EnbMultiListTestItem("A");
        Assert.True(list.AddHead(a));
        Assert.False(list.AddHead(a));
        Assert.False(list.AddTail(a));
        Assert.Single(list.Items());
    }

    [Fact]
    public void WithoutOnlyOnceTheItemIsLinkedAgainAndRemoveTakesTheNewestChainNode()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        EnbMultiListTestItem a = new("A"), b = new("B");
        list.AddTail(a);
        list.AddTail(b);
        Assert.True(list.AddTail(a, onlyOnce: false));
        Assert.Equal(["A", "B", "A"], Names(list));
        Assert.True(list.Remove(a));
        Assert.Equal(["A", "B"], Names(list));
    }

    [Fact]
    public void RemoveUnlinksAndReportsWhetherItWasListed()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        EnbMultiListTestItem a = new("A"), b = new("B"), c = new("C");
        list.AddTail(a); list.AddTail(b); list.AddTail(c);
        Assert.True(list.Remove(b));
        Assert.Equal(["A", "C"], Names(list));
        Assert.False(list.Remove(b));
        Assert.True(list.Remove(a));
        Assert.True(list.Remove(c));
        Assert.Empty(list.Items());
        Assert.True(list.IsEmpty);
        Assert.False(list.Contains(a));
        Assert.Null(a.MultiListHead);
    }

    [Fact]
    public void TheObjectKeepsItsChainHeadAndUnlinkAllEmptiesIt()
    {
        var first = new EnbMultiListClass<EnbMultiListTestItem>();
        var second = new EnbMultiListClass<EnbMultiListTestItem>();
        EnbMultiListTestItem a = new("A"), b = new("B");
        first.AddTail(a); first.AddTail(b); second.AddHead(a);
        var head = a.MultiListHead!;
        Assert.Same(second, head.List);
        Assert.Same(a, head.Object);
        Assert.Same(first, head.ChainNext!.List);
        Assert.Null(head.ChainNext.ChainNext);
        EnbMultiListObject.UnlinkAll(a);
        Assert.False(EnbMultiListObject.IsListed(a));
        Assert.Equal(["B"], Names(first));
        Assert.True(second.IsEmpty);
    }
}

[Collection("RetailRenderStatics")]
public sealed class EnbMultiListNodePoolTests
{
    [Fact]
    public void NodesComeFromThePoolAndGoBackToIt()
    {
        var list = new EnbMultiListClass<EnbMultiListTestItem>();
        var a = new EnbMultiListTestItem("A");
        int free = EnbMultiListNodePool.FreeCount, total = EnbMultiListNodePool.TotalCount;
        list.AddHead(a);
        var node = a.MultiListHead!;
        if (free == 0)
        {
            Assert.Equal(total + 0x100, EnbMultiListNodePool.TotalCount);
            Assert.Equal(0xFF, EnbMultiListNodePool.FreeCount);
        }
        else
        {
            Assert.Equal(total, EnbMultiListNodePool.TotalCount);
            Assert.Equal(free - 1, EnbMultiListNodePool.FreeCount);
        }
        int afterAdd = EnbMultiListNodePool.FreeCount;
        Assert.True(list.Remove(a));
        Assert.Equal(afterAdd + 1, EnbMultiListNodePool.FreeCount);
        list.AddTail(a);
        Assert.Same(node, a.MultiListHead);
        Assert.Equal(afterAdd, EnbMultiListNodePool.FreeCount);
        Assert.Same(a, list.PopFirst());
        Assert.Equal(afterAdd + 1, EnbMultiListNodePool.FreeCount);
    }
}
