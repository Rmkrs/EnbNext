using EnbNext.RetailRender;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge interface mesh's +0x20 view-interface list (vtable 00AF321C: 005BA550, 005BA5F0, 005BA680,
/// 005BA800, 005BA840, 005BA9C0, 005BAA00, 005BAA30, 005BAAC0, 005BAB10, 005BABD0, 005BAC90, 005BACB0), the node pool
/// 00430370 / 00430450 and the walk 005B9A20.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeMeshChainTests
{
    public sealed class View(int key, string name, List<string> calls) : IEnbViewInterfaceObject
    {
        public int Slot5C() => key;
        public void Slot40(bool flag) => calls.Add(name + " " + flag);
        public override string ToString() => name;
    }

    private static string Names(EnbViewInterfaceList list)
    {
        var s = new List<string>();
        for (var node = list.Head4; node is not null; node = node.Next0) s.Add(node.Value4!.ToString()!);
        return string.Join(",", s);
    }

    private readonly List<string> _calls = [];
    private View V(string name, int key = 0) => new(key, name, _calls);

    [Fact]
    public void HeadAndTailAddsKeepTheTail()
    {
        var list = new EnbViewInterfaceList();
        Assert.True(list.IsEmpty());
        Assert.False(list.AddHead(null));
        var a = V("a");
        var b = V("b");
        var c = V("c");
        list.AddHead(a);
        Assert.Same(list.Head4, list.Tail8);
        list.AddTail(b);
        list.AddHead(c);
        Assert.Equal("c,a,b", Names(list));
        Assert.Same(b, list.Tail8!.Value4);
        Assert.Equal(3, list.Count());
        Assert.False(list.IsEmpty());
        Assert.Same(c, list.RemoveHead());
        Assert.Same(b, list.RemoveTail());
        Assert.Same(a, list.Tail8!.Value4);
        Assert.Same(a, list.RemoveHead());
        Assert.Null(list.Tail8);
        Assert.Null(list.RemoveHead());
        Assert.Null(list.RemoveTail());
    }

    [Fact]
    public void RemoveAndTheInsertsFollowTheValues()
    {
        var list = new EnbViewInterfaceList();
        var a = V("a");
        var b = V("b");
        var c = V("c");
        var d = V("d");
        list.AddTail(a);
        list.AddTail(c);
        Assert.True(list.InsertBefore(b, c));
        Assert.False(list.InsertBefore(d, V("none")));
        Assert.True(list.InsertAfter(d, c));
        Assert.Same(d, list.Tail8!.Value4);
        Assert.True(list.InsertAfter(V("x"), a));
        Assert.False(list.InsertAfter(V("y"), V("none")));
        Assert.Equal("a,x,b,c,d", Names(list));
        Assert.True(list.Remove(d));
        Assert.Same(c, list.Tail8!.Value4);
        Assert.True(list.Remove(a));
        Assert.False(list.Remove(a));
        Assert.Equal("x,b,c", Names(list));
        list.RemoveAll();
        Assert.Null(list.Head4);
        Assert.Null(list.Tail8);
    }

    [Fact]
    public void CopyFromLinksAfterTheFirstWithoutMovingTheTail()
    {
        var from = new EnbViewInterfaceList();
        Assert.False(new EnbViewInterfaceList().CopyFrom(from));
        from.AddTail(V("a"));
        from.AddTail(V("b"));
        from.AddTail(V("c"));
        var list = new EnbViewInterfaceList();
        list.AddTail(V("z"));
        Assert.True(list.CopyFrom(from));
        Assert.Equal("a,b,c,z", Names(list));
        // 005BA5F0 leaves +8 on the old tail.
        Assert.Equal("z", list.Tail8!.Value4!.ToString());
        var more = new EnbViewInterfaceList();
        Assert.True(more.AddTailList(from));
        Assert.Equal("a,b,c", Names(more));
        Assert.Equal("c", more.Tail8!.Value4!.ToString());
    }

    [Fact]
    public void TheDestructorAndThePoolTakeTheNodesBack()
    {
        var list = new EnbViewInterfaceList();
        list.AddTail(V("a"));
        var node = list.Head4!;
        int free = EnbBridgeMeshPoolNode.FreeCount;
        list.ScalarDeletingDestructor(1);
        Assert.True(list.Freed);
        Assert.Null(list.Head4);
        Assert.Equal(free + 1, EnbBridgeMeshPoolNode.FreeCount);
        Assert.Same(node, EnbBridgeMeshPoolNode.FreeHead);
        Assert.Same(node, EnbBridgeMeshPoolNode.Allocate());
        Assert.Equal(free, EnbBridgeMeshPoolNode.FreeCount);
    }

    [Fact]
    public void TheWalkShowsTheObjectsOfTheKey()
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        mesh.Chain20.AddTail(V("a", 3));
        mesh.Chain20.AddTail(V("b", 4));
        mesh.Chain20.AddTail(V("c", 3));
        mesh.ShowChainObjects(3, 1);
        Assert.Equal(["a False", "c False"], _calls);
        mesh.Destroy();
        Assert.Null(mesh.Chain20.Head4);
    }
}
