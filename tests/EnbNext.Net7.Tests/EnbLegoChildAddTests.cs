using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The Lego node's chain operations vt+0x28 0072ABB0, vt+0x30 0072B7F0, vt+0x34 0072C1D0 and vt+0x10
/// 0072A5E0 with the +0x24 orphan map.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLegoChildAddTests
{
    private sealed class ScaleNode(EnbBoneChainView path) : EnbLegoNode(path)
    {
        public readonly List<float> Scales = [];
        public override void SetScale(float scale) { Scales.Add(scale); base.SetScale(scale); }
    }

    [Fact]
    public void ADirectChildIsAddedAndFound()
    {
        var root = new EnbLegoNode();
        var a = new EnbLegoNode(["A"]);
        root.AddChild(a);
        Assert.Equal(2, a.RefCount);
        Assert.Same(a, root.Children.Find("A")!.Child);
        var found = root.FindChild(["A"]);
        Assert.Same(a, found);
        Assert.Equal(3, a.RefCount);
        Assert.Null(root.FindChild([]));
        Assert.Null(root.FindChild(["Z"]));
    }

    [Fact]
    public void ADeeperChildWaitsAsAnOrphanAndIsAdoptedByItsParent()
    {
        var root = new EnbLegoNode();
        var c = new EnbLegoNode(["B", "C"]);
        root.AddChild(c);
        Assert.Equal(0, root.Children.Count);
        Assert.Equal(1, root.Orphans.Count);
        Assert.Equal([c], root.Orphans.Find("B")!.Group!.Nodes);
        Assert.Same(c, root.FindChild(["B", "C"]));
        c.Release();

        var b = new EnbLegoNode(["B"]);
        root.AddChild(b);
        Assert.Equal(0, root.Orphans.Count);
        Assert.Same(c, b.Children.Find("C")!.Child);
        Assert.Equal(2, c.RefCount);
        Assert.Same(c, root.FindChild(["B", "C"]));
    }

    [Fact]
    public void RemovingAChildLeavesItsChildrenAsOrphansForTheNextOne()
    {
        var root = new EnbLegoNode();
        var b = new EnbLegoNode(["B"]);
        var c = new EnbLegoNode(["B", "C"]);
        root.AddChild(b);
        root.AddChild(c);
        Assert.Same(c, b.Children.Find("C")!.Child);

        var removed = root.RemoveChild(["B"]);
        Assert.Same(b, removed);
        Assert.Equal(0, root.Children.Count);
        Assert.Equal(0, b.Children.Count);
        Assert.Equal([c], root.Orphans.Find("B")!.Group!.Nodes);
        Assert.Equal(2, c.RefCount);

        var b2 = new EnbLegoNode(["B"]);
        root.AddChild(b2);
        Assert.Same(c, b2.Children.Find("C")!.Child);
        Assert.Equal(0, root.Orphans.Count);
        Assert.Equal(2, c.RefCount);

        var taken = root.RemoveChild(["B", "C"]);
        Assert.Same(c, taken);
        Assert.Equal(0, b2.Children.Count);
        Assert.Null(root.RemoveChild(["B", "C"]));
    }

    [Fact]
    public void AnOrphanIsTakenOutOfItsGroupAndTheEmptyEntryErased()
    {
        var root = new EnbLegoNode();
        var c = new EnbLegoNode(["B", "C"]);
        var d = new EnbLegoNode(["B", "D"]);
        root.AddChild(c);
        root.AddChild(d);
        Assert.Same(d, root.RemoveChild(["B", "D"]));
        Assert.Equal([c], root.Orphans.Find("B")!.Group!.Nodes);
        Assert.Same(c, root.RemoveChild(["B", "C"]));
        Assert.Equal(0, root.Orphans.Count);
    }

    [Fact]
    public void ReplacingAChildMovesItsChildrenToTheNewOne()
    {
        var root = new EnbLegoNode();
        var b = new EnbLegoNode(["B"]);
        var c = new EnbLegoNode(["B", "C"]);
        root.AddChild(b);
        root.AddChild(c);
        var b2 = new EnbLegoNode(["B"]);
        root.AddChild(b2);
        Assert.Same(b2, root.Children.Find("B")!.Child);
        Assert.Equal(1, b.RefCount);
        Assert.Equal(0, b.Children.Count);
        Assert.Same(c, b2.Children.Find("C")!.Child);
        Assert.Equal(2, c.RefCount);
    }

    [Fact]
    public void InvalidChainsReport()
    {
        var reports = new List<(uint, uint, int)>();
        EnbLegoNode.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        try
        {
            var node = new EnbLegoNode(["SHIP"]);
            Assert.Null(node.FindChild(["OTHER", "X"]));
            node.AddChild(new EnbLegoNode(["OTHER", "X"]));
            Assert.Null(node.RemoveChild(["OTHER", "X"]));
            Assert.Equal([(0x00B9512Cu, 0x00B950ACu, 0x102), (0x00B9512Cu, 0x00B950ACu, 0x16F), (0x00B9512Cu, 0x00B950ACu, 0x1E1)], reports);
        }
        finally { EnbLegoNode.ReportFailIfTriggered = null; }
    }

    [Fact]
    public void ScaleGoesToTheChildrenOnlyWhenItDiffers()
    {
        var root = new EnbLegoNode();
        var a = new ScaleNode(["A"]);
        root.AddChild(a);
        root.SetScale(1f);
        Assert.Empty(a.Scales);
        root.SetScale(2f);
        Assert.Equal([2f], a.Scales);
        Assert.Equal(1f, root.GetScale());
        root.SetScale(float.NaN);
        Assert.Equal([2f], a.Scales);
    }
}
