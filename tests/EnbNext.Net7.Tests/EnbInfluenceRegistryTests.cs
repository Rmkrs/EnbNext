using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The client object-node registry (ClientRegisterObjectNodeById 00727B40, the removal 007572E0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInfluenceRegistryTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private static EnbRenderObjClass Nebula()
    {
        var model = new EnbMeshModelClass
        {
            Name = "NEBFX", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        var mesh = new EnbMeshClass { Model = model };
        var holder = new EnbHLodClass("NEBFX", [mesh], 1);
        mesh.ReleaseRef();
        return holder;
    }

    private static EnbInfluenceObject Owner(int id)
        => new(null, id, new EnbNullRenderObjClass("X"), EnbRetailIniDocument.Parse(""),
            new EnbRetailStaticMeshesTests.Files("none", []), (_, _, _) => { });

    [Fact]
    public void ANewBucketGoesToTheHeadAndASharedOneFollowsItsNode()
    {
        var assets = new EnbW3DAssetManager();
        assets.AddPrototype(new Proto("missing", Nebula));
        EnbW3DAssetManager.Instance = assets;
        var registry = new EnbClientObjectRegistry();
        var a = Owner(-1);
        var b = Owner(-2);
        registry.Register(a.Node);
        Assert.Equal(-1, a.Node.Id);
        Assert.Equal(4u | 0x58u | 3u, a.Node.Flags);
        Assert.Same(a.Node, registry.Buckets[0xFFFFFFFFu % 0x101]);
        registry.Register(b.Node);
        Assert.Equal([b.Node, a.Node], registry.List);
        Assert.Equal(2, registry.CountC90);
        Assert.Equal(2, registry.CountC8C);

        // A node whose id shares a's bucket goes after a, and takes a's bit 2.
        var d = Owner(unchecked((int)(0xFFFFFFFFu - 0x101)));
        registry.Register(d.Node);
        Assert.Equal([b.Node, a.Node, d.Node], registry.List);
        Assert.Equal(4u | 0x58u | 1u, a.Node.Flags);
        Assert.Equal(4u | 0x58u | 2u, d.Node.Flags);
        Assert.Same(a.Node, registry.Buckets[0xFFFFFFFFu % 0x101]);
        Assert.Equal(2, registry.CountC90);
        Assert.Equal(3, registry.CountC8C);

        // The destructor 007E9380 unlinks the node; the bucket keeps it.
        a.Destroy();
        Assert.Equal([b.Node, d.Node], registry.List);
        Assert.Same(a.Node, registry.Buckets[0xFFFFFFFFu % 0x101]);
    }

    [Fact]
    public void RemovalMovesTheBucketAndTheLastMark()
    {
        var registry = new EnbClientObjectRegistry();
        var assets = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        assets.AddPrototype(new Proto("missing", Nebula));
        EnbW3DAssetManager.Instance = assets;
        var a = Owner(-1);
        var b = Owner(unchecked((int)(0xFFFFFFFFu - 0x101)));
        var c = Owner(unchecked((int)(0xFFFFFFFFu - 0x202)));
        registry.Register(a.Node);
        registry.Register(b.Node);
        registry.Register(c.Node); // a (bit 0), c, b (bit 1): each joins after the bucket's node
        Assert.Equal([a.Node, c.Node, b.Node], registry.List);
        Assert.Equal(1u, a.Node.Flags & 3u);
        Assert.Equal(2u, b.Node.Flags & 3u);

        registry.Remove(a.Node); // the bucket moves to the next node, which takes bit 0
        Assert.Same(c.Node, registry.Buckets[0xFFFFFFFFu % 0x101]);
        Assert.Equal(1u, c.Node.Flags & 3u);
        Assert.Equal(0u, a.Node.Flags & 0x1Bu);
        Assert.Equal([c.Node, b.Node], registry.List);

        registry.Remove(b.Node); // the last mark moves to the previous node
        Assert.Equal(3u, c.Node.Flags & 3u);
        Assert.Equal([c.Node], registry.List);
        Assert.Equal(1, registry.CountC8C);

        registry.Remove(c.Node); // head and last: the bucket emptied
        Assert.Null(registry.Buckets[0xFFFFFFFFu % 0x101]);
        Assert.Equal(0, registry.CountC90);
        Assert.Empty(registry.List);
    }
}
