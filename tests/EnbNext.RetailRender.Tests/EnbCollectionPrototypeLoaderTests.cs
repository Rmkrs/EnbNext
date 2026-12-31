using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>The hierarchy-model (0x300) loader 00C011A8: Chunk_Type 0093E5B0, Load 0093E720 over 009B6000, the snap points
/// 009C64C0, the prototype slots and the HLOD 0098C7A0 its Create builds.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCollectionPrototypeLoaderTests
{
    private static byte[] Header(uint version, string name, string tree, int count)
    {
        var b = new byte[0x28];
        BinaryPrimitives.WriteUInt32LittleEndian(b, version);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 4);
        Encoding.ASCII.GetBytes(tree).CopyTo(b, 0x14);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(0x24), (ushort)count);
        return ByteFile.Chunk(0x301, b);
    }

    private static byte[] Node(uint id, string name, ushort pivot)
    {
        var b = new byte[0x12];
        Encoding.ASCII.GetBytes(name).CopyTo(b, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(0x10), pivot);
        return ByteFile.Chunk(id, b);
    }

    private static byte[] Points(params Vector3[] points)
    {
        var b = new byte[points.Length * 12];
        for (int i = 0; i < points.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(12 * i), points[i].X);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(12 * i + 4), points[i].Y);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(12 * i + 8), points[i].Z);
        }
        return ByteFile.Chunk(0x440, b);
    }

    private static EnbPrototypeClass? Load(params byte[][] parts)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x300, [.. parts.SelectMany(p => p)])));
        Assert.True(loader.OpenChunk());
        return EnbHModelPrototypeLoader.Instance.Load(loader);
    }

    [Fact]
    public void TheLoaderTakesChunk0x300AndSitsSecondInTheList()
    {
        Assert.Equal(0x300u, EnbHModelPrototypeLoader.Instance.ChunkType());
        Assert.Same(EnbHModelPrototypeLoader.Instance, new EnbW3DAssetManager().PrototypeLoaders[1]);
    }

    [Fact]
    public void TheNodesTakeTheContainerNameAndTheOldPivotRule()
    {
        var prototype = Assert.IsType<EnbHModelPrototype>(Load(
            Header(0x20000, "SHIP", "SHIPTREE", 3),
            Node(0x302, "HULL", 0),
            Node(0x303, "COLL", 0xFFFF),
            Points(new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)),
            Node(0x304, "SKIN", 4)));
        Assert.Equal("SHIP", prototype.GetName());
        Assert.Equal(0x19, prototype.GetClassId());
        var def = prototype.Definition;
        Assert.Equal("SHIPTREE", def.HTreeName);
        Assert.Equal(3, def.NodeCount);
        Assert.Equal(["SHIP.HULL", "SHIP.COLL", "SHIP.SKIN"], def.Nodes.Select(n => n.Name));
        Assert.Equal([1, 0, 5], def.Nodes.Select(n => n.Pivot));
        Assert.Equal([new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)], def.SnapPoints!.Points.Items());
        var points = def.SnapPoints;
        prototype.Destroy();
        Assert.True(points.Freed);
    }

    [Fact]
    public void ANewVersionKeepsThePivotAndBadHeadersLoadNothing()
    {
        var def = Assert.IsType<EnbHModelPrototype>(Load(Header(0x30000, "M", "T", 1), Node(0x302, "A", 2))).Definition;
        Assert.Equal(2, def.Nodes[0].Pivot);
        Assert.Null(Load(Node(0x302, "A", 2)));
        // A chunk with no sub-chunk loads an empty definition (009B6000 returns 0).
        Assert.IsType<EnbHModelPrototype>(Load());
    }

    /// <summary>The first installed .w3d with a 0x300 chunk loads a hierarchy-model prototype through the asset manager.</summary>
    [InstalledRetailFact]
    public void AnInstalledHierarchyModelLoads()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var assets = new EnbW3DAssetManager { FileFactory = new EnbRetailFileFactory(resolver), AutoLoad = true,
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = assets;
        try
        {
        foreach (var location in catalog.AllResources)
        {
            if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase)) continue;
            if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
            bool has = false;
            for (int o = 0; o + 8 <= bytes.Length;)
            {
                uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF;
                if (type == 0x300) has = true;
                if (size > bytes.Length - o - 8) break;
                o += 8 + (int)size;
            }
            if (!has) continue;
            assets.Load3DAssets(location.Name);
            var model = Assert.Single(assets.Prototypes.Items().OfType<EnbHModelPrototype>());
            Assert.Equal(0x19, model.GetClassId());
            Assert.Equal(model.Definition.NodeCount, model.Definition.Nodes.Count(n => n is not null));
            Assert.All(model.Definition.Nodes, n => Assert.StartsWith(model.Definition.Name + ".", n.Name));
            return;
        }
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
        Assert.Fail("no installed .w3d holds a 0x300 chunk");
    }

    [Fact]
    public void CreateBuildsAOneLevelHlodOfTheNodes()
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            var assets = new EnbW3DAssetManager();
            EnbW3DAssetManager.Instance = assets;
            var box = new byte[0x44];
            Encoding.ASCII.GetBytes("SHIP.HULL").CopyTo(box, 8);
            BinaryPrimitives.WriteSingleLittleEndian(box.AsSpan(0x38), 1f);
            BinaryPrimitives.WriteSingleLittleEndian(box.AsSpan(0x3C), 1f);
            BinaryPrimitives.WriteSingleLittleEndian(box.AsSpan(0x40), 1f);
            assets.AddPrototype(new EnbBoxPrototype(new EnbW3dBox(box)));
            var prototype = Assert.IsType<EnbHModelPrototype>(Load(
                Header(0x30000, "SHIP", "", 2), Node(0x302, "HULL", 0), Node(0x302, "MISSING", 0)));
            var hlod = Assert.IsType<EnbHLodClass>(prototype.Create());
            Assert.Equal("SHIP", hlod.GetName());
            Assert.Equal(1, hlod.LodCount);
            Assert.Equal(float.MaxValue, hlod.Levels[0].MaxScreenSize);
            var member = Assert.Single(hlod.Levels[0].SubObjects.Items());
            Assert.IsType<EnbAABoxRenderObjClass>(member.RenderObj);
            Assert.Same(hlod, member.RenderObj.GetContainer());
            Assert.Equal(2, hlod.ValueArray.Length);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }
}
