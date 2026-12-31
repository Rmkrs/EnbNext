namespace EnbNext.RetailRender.Tests;

/// <summary>The singly linked list 00B10B08 of the asset manager's Font3D data and the node pool it shares with the
/// view-interface lists.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbFont3DDataListTests
{
    private static string Text(EnbSList<string> list)
    {
        string text = "";
        for (var node = list.Head; node is not null; node = node.Next0) text += EnbSList<string>.DataOf(node);
        return text;
    }

    private static EnbSList<string> List(params string[] data)
    {
        var list = new EnbSList<string>();
        foreach (string s in data) Assert.True(list.AddTail(s));
        return list;
    }

    [Fact]
    public void HeadAndTailAddsKeepTheTail()
    {
        var list = new EnbSList<string>();
        Assert.False(list.AddHead(null));
        Assert.False(list.AddTail(null));
        Assert.True(list.AddHead("b"));
        Assert.Same(list.Head, list.Tail);
        Assert.True(list.AddHead("a"));
        Assert.True(list.AddTail("c"));
        Assert.Equal("abc", Text(list));
        Assert.Equal("c", list.Tail!.Value4);
        list.RemoveAll();
        Assert.True(list.Head is null && list.Tail is null);
    }

    [Fact]
    public void ARemovalTakesTheFirstNodeWithTheDataAndMovesTheTail()
    {
        string a = "a", b = "b", c = "c";
        var list = List(a, b, c, b);
        Assert.False(list.Remove("x"));
        Assert.True(list.Remove(b));
        Assert.Equal("acb", Text(list));
        Assert.True(list.Remove(b));
        Assert.Equal("c", list.Tail!.Value4);
        Assert.True(list.Remove(a));
        Assert.Equal("c", Text(list));
        Assert.Equal("c", list.RemoveHead());
        Assert.True(list.Head is null && list.Tail is null);
        Assert.Null(list.RemoveHead());
        Assert.Null(list.RemoveTail());
        Assert.False(list.Remove(c));
    }

    [Fact]
    public void RemovingTheTailTakesTheFirstNodeWithItsData()
    {
        string a = "a", b = "b";
        var list = List(b, a, b);
        Assert.Equal("b", list.RemoveTail());
        Assert.Equal("ab", Text(list));
        list.RemoveAll();
    }

    [Fact]
    public void WholeListsAreAddedInTheirOrder()
    {
        var list = List("x", "y");
        Assert.False(list.AddHeadList(new EnbSList<string>()));
        Assert.False(list.AddTailList(new EnbSList<string>()));
        Assert.True(list.AddHeadList(List("a", "b", "c")));
        Assert.Equal("abcxy", Text(list));
        Assert.True(list.AddTailList(List("1", "2")));
        Assert.Equal("abcxy12", Text(list));
        Assert.Equal("2", list.Tail!.Value4);
        // Into an empty list the head form leaves the tail at its first node, as retail does.
        var empty = new EnbSList<string>();
        empty.AddHeadList(List("a", "b"));
        Assert.Equal(("ab", "a"), (Text(empty), (string)empty.Tail!.Value4!));
    }

    [Fact]
    public void TheAssetManagerPutsNewFontDataInFront()
    {
        static EnbFont3DDataClass Data()
            => (EnbFont3DDataClass)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbFont3DDataClass));
        EnbFont3DDataClass a = Data(), b = Data();
        var manager = new EnbW3DAssetManager();
        manager.AddFont3DData(a);
        manager.AddFont3DData(b);
        Assert.Same(b, manager.Font3DDatas.Head!.Value4);
        Assert.Same(a, manager.Font3DDatas.Tail!.Value4);
        Assert.Equal((1, 1), (a.RefCount, b.RefCount));
        manager.Font3DDatas.RemoveAll();
    }

    [Fact]
    public void NodesComeFromTheSharedPoolAndGoBack()
    {
        var first = List("a");
        int free = EnbBridgeMeshPoolNode.FreeCount, total = EnbBridgeMeshPoolNode.TotalCount;
        var node = first.Head;
        Assert.Equal("a", node!.Value4);
        first.RemoveAll();
        // A free node keeps no object alive.
        Assert.Null(node.Value4);
        Assert.Equal(free + 1, EnbBridgeMeshPoolNode.FreeCount);
        var second = List("b");
        // The node given back last is the next one taken.
        Assert.Same(node, second.Head);
        for (int i = 0; i < 0x100; i++) second.AddTail("c");
        Assert.True(EnbBridgeMeshPoolNode.TotalCount is var now && now >= total && now % 0x100 == 0);
        second.RemoveAll();
    }
}
