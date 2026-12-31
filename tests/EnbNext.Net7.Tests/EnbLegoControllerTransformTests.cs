using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The Lego node's chain transform vt+0x2C 0072B000 with the path split 00844ED0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLegoControllerTransformTests
{
    private static EnbMeshClass Mesh(string name)
    {
        var model = new EnbMeshModelClass { Name = name, VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)] };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private static EnbHLodClass Hlod(string name, params string[] bones)
    {
        var mesh = Mesh(name + ".HULL");
        var hlod = new EnbHLodClass(name, [mesh], 1);
        mesh.ReleaseRef();
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, .. bones.Select((b, i) => new EnbTestPivot { Name = b, Index = i + 1, Parent = root, Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = i + 1f, M24 = 10f * (i + 1), M34 = 0f } })]);
        hlod.Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 100f, M24 = 200f, M34 = 300f };
        return hlod;
    }

    private static List<(uint, uint, int)> CaptureReports()
    {
        var reports = new List<(uint, uint, int)>();
        EnbLegoNode.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        return reports;
    }

    [Fact]
    public void SplitStatuses()
    {
        Assert.Equal(3, EnbLegoPathSplit.Split(["A", "B"], ["A", "B"]).Status);
        Assert.Equal(2, EnbLegoPathSplit.Split(["A", "B"], ["A", "C", "D"]).Status);
        Assert.Equal(2, EnbLegoPathSplit.Split(["A", "B"], ["A"]).Status);
        var zero = EnbLegoPathSplit.Split(["A"], ["A", "B"]);
        Assert.Equal((0, "B"), (zero.Status, zero.Head));
        Assert.Equal(["A"], zero.Common.ToArray());
        var one = EnbLegoPathSplit.Split([], ["A", "B", "C"]);
        Assert.Equal((1, "A"), (one.Status, one.Head));
        Assert.Equal((2, "B", "C"), (one.Rest.Count, one.Rest[0], one.Rest[1]));
        Assert.Equal(2, EnbLegoPathSplit.Split(["a"], ["A", "B"]).Status);
        Assert.True(EnbLegoPathSplit.Split(["A"], ["A"]).IsInvalid);
        Assert.False(zero.IsInvalid);
    }

    [Fact]
    public void EmptyChainGivesTheRenderObjectTransform()
    {
        var reports = CaptureReports();
        var hlod = Hlod("SHIP", "MOUNT");
        var node = new EnbLegoNode { RenderObject = hlod };
        Assert.Equal(hlod.Transform, node.GetChainTransform(new([])));
        Assert.Empty(reports);
        Assert.Equal(EnbMatrix3D.Identity, new EnbLegoNode().GetChainTransform(new([])));
        Assert.Equal([(0x00B76D58u, 0x00B950ACu, 0x13A)], reports);
        EnbLegoNode.ReportFailIfTriggered = null;
    }

    [Fact]
    public void AnInvalidSplitReportsAndGivesTheOwnTransform()
    {
        var reports = CaptureReports();
        var hlod = Hlod("SHIP", "MOUNT");
        var node = new EnbLegoNode(["SHIP"]) { RenderObject = hlod };
        Assert.Equal(hlod.Transform, node.GetChainTransform(new(["OTHER", "MOUNT"])));
        Assert.Equal([(0x00B9512Cu, 0x00B950ACu, 0x141)], reports);
        Assert.Equal(EnbMatrix3D.Identity, new EnbLegoNode(["SHIP"]).GetChainTransform(new(["SHIP"])));
        Assert.Equal((0x00B76D58u, 0x00B950ACu, 0x142), reports[^1]);
        EnbLegoNode.ReportFailIfTriggered = null;
    }

    [Fact]
    public void TheHeadPicksABoneByPartIndexOrByName()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "MOUNT02");
        var definition = new EnbLegoDefinition();
        definition.Parts["WEAPON"] = new EnbLegoDefinitionPart { BoneIndex = 2 };
        var node = new EnbLegoNode(["SHIP"]) { RenderObject = hlod, Definition = definition };
        Assert.Equal(hlod.GetBoneTransform(2), node.GetChainTransform(new(["SHIP", "WEAPON"])));
        Assert.Equal(hlod.GetBoneTransform("MOUNT01"), node.GetChainTransform(new(["SHIP", "MOUNT01"])));
        // No definition: the render object's own transform.
        node.Definition = null;
        Assert.Equal(hlod.Transform, node.GetChainTransform(new(["SHIP", "MOUNT01"])));
    }

    [Fact]
    public void ALongerChainGoesToTheNamedChildWithTheWholeChain()
    {
        var parentHlod = Hlod("SHIP", "ARM");
        var childHlod = Hlod("ARMMODEL", "HAND");
        var child = new EnbLegoNode(["SHIP", "ARM"]) { RenderObject = childHlod, Definition = new EnbLegoDefinition() };
        var parent = new EnbLegoNode(["SHIP"]) { RenderObject = parentHlod, Definition = new EnbLegoDefinition() };
        parent.Children.GetOrAdd("ARM", () => new EnbLegoChildEntry { Child = child });
        Assert.Equal(childHlod.GetBoneTransform("HAND"), parent.GetChainTransform(new(["SHIP", "ARM", "HAND"])));
        // Status 0 (the head is the last name): the parent's own bone, even with a child of that name.
        Assert.Equal(parentHlod.GetBoneTransform("ARM"), parent.GetChainTransform(new(["SHIP", "ARM"])));
        // Status 1 without a child of that name: the head names the parent's bone.
        Assert.Equal(parentHlod.GetBoneTransform("ARM"), new EnbLegoNode(["SHIP"]) { RenderObject = parentHlod, Definition = new EnbLegoDefinition() }.GetChainTransform(new(["SHIP", "ARM", "HAND"])));
    }

    [Fact]
    public void NoRenderObjectReportsAndGivesTheIdentity()
    {
        var reports = CaptureReports();
        Assert.Equal(EnbMatrix3D.Identity, new EnbLegoNode(["SHIP"]).GetChainTransform(new(["SHIP", "MOUNT"])));
        Assert.Equal([(0x00B76D58u, 0x00B950ACu, 0x153)], reports);
        EnbLegoNode.ReportFailIfTriggered = null;
    }
}
