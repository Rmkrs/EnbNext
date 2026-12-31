using EnbNext.Assets;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The Lego attachment controller 00401AFA and the node's vt+0x20 0072A7C0 with its closure.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLegoAttachmentControllerTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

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
        hlod.HTree!.SetPivots([root, .. bones.Select((b, i) => new EnbTestPivot { Name = b, Index = i + 1, Parent = root, Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = i + 1f, M24 = 10f * (i + 1), M34 = 3f } })]);
        hlod.Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 100f, M24 = 200f, M34 = 300f };
        return hlod;
    }

    private static List<(uint, uint, int)> Setup(string ini)
    {
        var reports = new List<(uint, uint, int)>();
        EnbLegoNode.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        EnbLegoNode.ReportAssertionFailure = (a, b, c) => reports.Add((a, b, c));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse(ini);
        return reports;
    }

    private const string Ini = "[BASE-7]\nRadius=10\nRadiusAdjust=2.5\n[BASE-7/Mount00]\nBoneName=MOUNT\nBoneIndex=1\n[BASE-7/Mount01]\nBoneName=WING\nBoneIndex=2\n[BASE-8]\nRadius=1\n[BASE-9]\n[BASE-9/Mount00]\nBoneName=A\nBoneIndex=0\n[BASE-9/Mount01]\nBoneName=B\nBoneIndex=3\n";

    [Fact]
    public void HashMapFollowsTheRetailBucketsAndOrder()
    {
        Assert.Equal(193u, EnbLegoHashMap<object>.NextPrime(0x64));
        Assert.Equal(0x35u, EnbLegoHashMap<object>.NextPrime(0));
        Assert.Equal(0xFFFFFFFBu, EnbLegoHashMap<object>.NextPrime(0xFFFFFFFC));
        Assert.Equal(65u * 5 + 66, EnbLegoHashMap<object>.Hash("AB"));
        Assert.Equal(unchecked((uint)-24), EnbLegoHashMap<object>.Hash("è"));
        var map = new EnbLegoHashMap<string>();
        Assert.Equal(193, map.BucketCount);
        foreach (string k in new[] { "B", "A", "C" }) map.GetOrAdd(k, () => k);
        var keys = new List<string>();
        foreach (var (key, _) in map.Entries()) keys.Add(key);
        Assert.Equal(["A", "B", "C"], keys);
        // Two in the last of the 0xC1 buckets, the later one at its head; an empty map has none.
        var last = new EnbLegoHashMap<string>();
        foreach (var _ in last.Entries()) Assert.Fail("empty");
        foreach (string key in (string[])["A<", "a]", "a"]) last.GetOrAdd(key, () => key);
        Assert.Equal((0xC1, 0xC0u, 0xC0u), (last.BucketCount, EnbLegoHashMap<string>.Hash("A<") % 0xC1, EnbLegoHashMap<string>.Hash("a]") % 0xC1));
        keys.Clear();
        foreach (var (key, _) in last.Entries()) keys.Add(key);
        Assert.Equal(["a", "a]", "A<"], keys);
        Assert.Same(map.GetOrAdd("A", () => "x"), map.Find("A"));
        Assert.Null(map.Find("a"));
        var cleared = new List<string>();
        map.Clear(cleared.Add);
        Assert.Equal(["A", "B", "C"], cleared);
        Assert.Equal(0, map.Count);
    }

    [Fact]
    public void DefinitionReadsCbassetMounts()
    {
        var reports = Setup(Ini);
        var d = EnbLegoDefinition.Get(7);
        Assert.Equal(12.5f, d.Radius);
        Assert.Equal((1, 2), (d.Find("MOUNT")!.BoneIndex, d.Find("WING")!.BoneIndex));
        Assert.Same(d, EnbLegoDefinition.Get(7));
        Assert.Equal(1f, EnbLegoDefinition.Get(8).Radius);
        var stopped = EnbLegoDefinition.Get(9);
        Assert.Empty(stopped.Parts);
        Assert.Equal([(0x00B951A4u, 0x00B950ACu, 0x329)], reports);
        EnbReadFiles.Legos = null;
        Assert.Empty(EnbLegoDefinition.Load(7).Parts);
        Assert.Equal((0x00B951FCu, 0x00B950ACu, 0x311), reports[^1]);
    }

    [Fact]
    public void SetRenderObjectMountsTheChildrenAndTakesTheAttachInverse()
    {
        var reports = Setup(Ini);
        var parentHlod = Hlod("SHIP", "MOUNT", "WING", "ATTACH");
        var childHlod = Hlod("GUN", "ATTACH");
        var child = new EnbLegoNode(["MOUNT"]);
        child.SetRenderObject(8, childHlod);
        Assert.Equal(childHlod.GetBoneTransform("ATTACH").OrthonormalInverse(), child.AttachInverse);
        var node = new EnbLegoNode();
        node.Children.GetOrAdd("MOUNT", () => new EnbLegoChildEntry { Child = child });
        node.SetRenderObject(7, parentHlod);
        Assert.Equal(7, node.BaseId);
        Assert.Same(parentHlod, node.RenderObject);
        Assert.Same(node, child.Parent);
        Assert.Equal(1, parentHlod.GetNumSubObjectsOnBone(1));
        Assert.Equal((byte)1, parentHlod.HTree!.Pivots[1].Captured);
        Assert.Equal(parentHlod.GetBoneTransform("ATTACH").OrthonormalInverse(), node.AttachInverse);
        var bt = parentHlod.GetBoneTransform("MOUNT");
        parentHlod.ValidateTransform();
        var t = parentHlod.Transform;
        float dx = t.M14 - bt.M14, dy = t.M24 - bt.M24, dz = t.M34 - bt.M34;
        float d2 = dz * dz + dy * dy;
        d2 += dx * dx;
        float v = child.Radius + MathF.Sqrt(d2);
        Assert.Equal(v > 12.5f ? v : 12.5f, node.Radius);

        node.SetRenderObject(8, null);
        Assert.Null(child.Parent);
        Assert.Equal(0, parentHlod.GetNumSubObjectsOnBone(1));
        Assert.Equal((byte)0, parentHlod.HTree.Pivots[1].Captured);
        Assert.Equal(EnbMatrix3D.Identity, node.AttachInverse);
        Assert.Equal(1f, node.Radius);
        Assert.Empty(reports);
    }

    [Fact]
    public void ControllerSizesItsChainsAndDestroysWithTheGameObject()
    {
        var reports = Setup(Ini);
        var go = new EnbClientGameObject();
        EnbTestShipTree.Ship(go);
        var controller = new EnbLegoAttachmentController(go);
        Assert.Equal(18, controller.LegoChains.Count);
        foreach (var chain in controller.LegoChains.AsSpan()) Assert.Equal(0, chain.Count);
        Assert.Same(go, controller.GameObject);
        go.AttachmentController = controller;

        var parentHlod = Hlod("SHIP", "MOUNT", "ATTACH");
        var childHlod = Hlod("GUN", "ATTACH");
        var child = new EnbLegoNode(["MOUNT"]);
        child.SetRenderObject(8, childHlod);
        controller.Children.GetOrAdd("MOUNT", () => new EnbLegoChildEntry { Child = child });
        go.SetRenderObj(parentHlod, 7, 1f);
        Assert.Equal(1, parentHlod.GetNumSubObjectsOnBone(1));
        int childRefs = childHlod.RefCount;

        go.Destroy();
        Assert.Null(go.AttachmentController);
        Assert.Equal(0, controller.Children.Count);
        Assert.Equal(0, child.RefCount);
        Assert.Null(child.RenderObject);
        Assert.Equal(childRefs - 2, childHlod.RefCount);
        Assert.Equal(0, controller.RefCount);
        Assert.Equal(0, controller.LegoChains.Count);
        Assert.Empty(reports);

        var bare = new EnbLegoAttachmentController(new EnbClientGameObject());
        Assert.True(bare.Legos == null);
        Assert.Equal([(0x00B95210u, 0x00B9522Cu, 0x27)], reports);
    }
}
