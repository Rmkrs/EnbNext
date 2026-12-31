using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The multi-list's inserts and walks, whose order is the order the mesh renderer draws in, the combination set
/// 009794C0, and the renderer's lists on them.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshRendererMultiListTests
{
    private sealed class Member(string name) : IEnbMultiListObject
    {
        public EnbMultiListNode? MultiListHead { get; set; }
        public override string ToString() => name;
    }

    private static string Names(EnbMultiListClass<Member> list) => string.Concat(list.Items());

    // The list read backwards through each node's +0.
    private static string Backwards(EnbMultiListClass<Member> list)
    {
        string names = "";
        for (var node = list.Sentinel.Prev!; node != list.Sentinel; node = node.Prev!) names += node.Object;
        return names;
    }

    [Fact]
    public void HeadTailAndAfterAMemberGiveTheOrderOfTheWalk()
    {
        var list = new EnbMultiListClass<Member>();
        Member a = new("a"), b = new("b"), c = new("c"), d = new("d"), e = new("e");
        Assert.True(list.AddTail(a));
        Assert.True(list.AddTail(b));
        Assert.True(list.AddHead(c));
        Assert.Equal("cab", Names(list));
        Assert.True(list.AddAfter(d, a));
        Assert.Equal("cadb", Names(list));
        // Behind the last member: the new tail.
        Assert.True(list.AddAfter(e, b));
        Assert.Equal("cadbe", Names(list));
        Assert.Equal("ebdac", Backwards(list));
        Assert.True(list.AddTail(new Member("f")));
        Assert.Equal("cadbef", Names(list));
        Assert.Same(c, list.First);
    }

    [Fact]
    public void AMemberIsLinkedOnceUnlessTheFlagIsClear()
    {
        var list = new EnbMultiListClass<Member>();
        Member a = new("a"), b = new("b");
        list.AddTail(a);
        list.AddTail(b);
        Assert.False(list.AddAfter(b, a));
        Assert.False(list.AddHead(b));
        Assert.Equal("ab", Names(list));
        Assert.True(list.AddAfter(b, a, false));
        Assert.Equal("abb", Names(list));
        // The remove takes the node added last: the first one on the member's chain.
        Assert.True(list.Remove(b));
        Assert.Equal("ab", Names(list));
        Assert.Same(b, list.Sentinel.Prev!.Object);
    }

    [Fact]
    public void AnInsertBehindAMemberFindsTheNodeOfThisList()
    {
        EnbMultiListClass<Member> one = new(), two = new();
        Member a = new("a"), b = new("b"), c = new("c");
        one.AddTail(a);
        one.AddTail(b);
        two.AddTail(a);
        two.AddTail(b);
        Assert.True(one.AddAfter(c, a));
        Assert.Equal(("acb", "ab"), (Names(one), Names(two)));
        // A member of another list only: retail reads through the null at the end of its chain.
        Assert.Throws<NullReferenceException>(() => two.AddAfter(new Member("x"), c));
        Assert.Throws<NullReferenceException>(() => two.AddAfter(new Member("x"), new Member("y")));
    }

    [Fact]
    public void AWalkGoesOnWhenItsMemberIsUnlinkedOrOneIsPutBehindIt()
    {
        var list = new EnbMultiListClass<Member>();
        Member a = new("a"), b = new("b"), c = new("c"), d = new("d");
        list.AddTail(a);
        list.AddTail(b);
        list.AddTail(c);
        string seen = "";
        foreach (var member in list)
        {
            seen += member;
            if (member == a) list.Remove(a);
            if (member == b) list.AddAfter(d, b);
        }
        Assert.Equal("abdc", seen);
        Assert.Equal("bdc", Names(list));
    }

    [Fact]
    public void PopsAndTheDestructorEmptyTheListAndGiveTheNodesBack()
    {
        var list = new EnbMultiListClass<Member>();
        Member a = new("a"), b = new("b"), c = new("c");
        list.AddTail(a);
        list.AddTail(b);
        list.AddTail(c);
        int free = EnbMultiListNodePool.FreeCount;
        Assert.Same(a, list.PopFirst());
        Assert.False(EnbMultiListObject.IsListed(a));
        list.Destruct();
        Assert.True(list.IsEmpty);
        Assert.Null(list.First);
        Assert.Null(list.PopFirst());
        Assert.False(EnbMultiListObject.IsListed(c));
        Assert.Equal(free + 3, EnbMultiListNodePool.FreeCount);
    }

    [Fact]
    public void TheCombinationSetComparesTexturesChecksumAndShader()
    {
        object t0 = new(), t1 = new();
        EnbVertexMaterialClass m = new(), same = new(), other = new();
        other.SetOpacity(0.5f);
        EnbTextureCombinationSet set = default;
        Assert.True(set.Add(t0, t1, m, 1));
        Assert.False(set.Add(t0, t1, same, 1));
        Assert.True(set.Add(t1, t1, m, 1));
        Assert.True(set.Add(t0, null, m, 1));
        Assert.True(set.Add(t0, t1, m, 2));
        Assert.True(set.Add(t0, t1, other, 1));
        Assert.True(set.Add(t0, t1, null, 1));
        Assert.False(set.Add(t0, t1, null, 1));
        Assert.Equal(6, set.Count);
        // The next pass starts with the count 0; the old slots are not read.
        set.Count = 0;
        Assert.True(set.Add(t0, t1, m, 1));
        Assert.Equal(1, set.Count);
    }

    [Fact]
    public void ANewCategoryGoesBehindTheFirstOneWithItsTexture()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device());
        var container = new EnbRigidContainer(0x112, false);
        EnbTextureClass x = new(dx8, "x.tga", 0, 0, false), y = new(dx8, "y.tga", 0, 0, false);
        var model = new EnbMeshModelClass();
        // Without polygons no range is written: only the order of the categories is looked at.
        CategoryView Insert(EnbTextureClass t, uint shader) => container.InsertCategory(model, t, null, null, shader, 0, 0);
        var x1 = Insert(x, 1);
        var y1 = Insert(y, 1);
        var x2 = Insert(x, 2);
        var y2 = Insert(y, 2);
        var x3 = Insert(x, 3);
        Assert.Equal([x1, x3, x2, y1, y2], container.Categories(0).Items());
        Assert.Equal(x2, Insert(x, 2));
        Assert.Equal(5, container.Categories(0).Items().Length);
    }

    [Fact]
    public void TheCategoryTouchedLastIsDrawnFirstAndOnlyOnce()
    {
        var container = new EnbRigidContainer(0x112, false);
        CategoryView a = new(container, null, null, 1, null, 2), b = new(container, null, null, 2, null, 2);
        var model = new EnbMeshModelClass();
        var record = new RangeView(3, model, a, 0, 0, false);
        var mesh = new EnbMeshClass();
        a.EnqueueTask(record, mesh);
        b.EnqueueTask(record, mesh);
        a.EnqueueTask(record, mesh);
        Assert.Equal([b, a], container.Frame(2).Items());
        Assert.True(container.HasWork);
    }

    [Fact]
    public void AnInvalidateGivesTheGroupVectorAndANewSkinList()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()));
        var container = new EnbRigidContainer(0x112, false);
        renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(container));
        var model = new EnbMeshModelClass();
        renderer.RegisteredModels.AddTail(model);
        Assert.Equal((1, 4), (renderer.FvfGroups.Count, renderer.FvfGroups.Capacity));
        var skins = renderer.SkinContainers;
        renderer.Invalidate();
        Assert.Equal((0, 0), (renderer.FvfGroups.Count, renderer.FvfGroups.Capacity));
        Assert.NotSame(skins, renderer.SkinContainers);
        Assert.False(EnbMultiListObject.IsListed(container));
        Assert.False(EnbMultiListObject.IsListed(model));
    }
}
