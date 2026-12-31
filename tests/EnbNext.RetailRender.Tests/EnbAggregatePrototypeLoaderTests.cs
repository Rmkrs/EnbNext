using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>The aggregate (0x600) loader 00C0BCC4: Load 009A4470 over 009A4010, the prototype slots 009A4520 / 009A4530 /
/// 009A4540.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAggregatePrototypeLoaderTests
{
    private static byte[] Header(string name)
    {
        var b = new byte[0x14];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x10000);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 4);
        return ByteFile.Chunk(0x601, b);
    }

    private static byte[] Info(string baseModel, params (string Name, string Bone)[] subs)
    {
        var b = new byte[0x24 + 0x40 * subs.Length];
        Encoding.ASCII.GetBytes(baseModel).CopyTo(b, 0);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x20), subs.Length);
        for (int i = 0; i < subs.Length; i++)
        {
            Encoding.ASCII.GetBytes(subs[i].Name).CopyTo(b, 0x24 + 0x40 * i);
            Encoding.ASCII.GetBytes(subs[i].Bone).CopyTo(b, 0x44 + 0x40 * i);
        }
        return ByteFile.Chunk(0x602, b);
    }

    private static byte[] Misc(int classId, uint flags)
    {
        var b = new byte[0x14];
        BinaryPrimitives.WriteInt32LittleEndian(b, classId);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), flags);
        return ByteFile.Chunk(0x604, b);
    }

    private static EnbPrototypeClass? Load(params byte[][] parts)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x600, [.. parts.SelectMany(p => p)])));
        Assert.True(loader.OpenChunk());
        return EnbAggregatePrototypeLoader.Instance.Load(loader);
    }

    [Fact]
    public void TheLoaderTakesChunk0x600BeforeTheDazzleLoader()
    {
        Assert.Equal(0x600u, EnbAggregatePrototypeLoader.Instance.ChunkType());
        var loaders = new EnbW3DAssetManager().PrototypeLoaders;
        Assert.Same(EnbAggregatePrototypeLoader.Instance, loaders[5]);
    }

    [Fact]
    public void TheDefinitionReadsItsFourChunks()
    {
        var p = Assert.IsType<EnbAggregatePrototype>(Load(Header("AGG"), Info("BASE", ("GUN", "BONE1"), ("FIN", "BONE2")),
            ByteFile.Chunk(0x603, new byte[4]), Misc(0x2A, 1)));
        Assert.Equal("AGG", p.GetName());
        Assert.Equal(0x2A, p.GetClassId());
        var def = p.Definition;
        Assert.Equal("BASE", def.BaseModelName);
        Assert.Equal(2u, def.SubobjectCount);
        Assert.Equal(["GUN", "FIN"], def.Subobjects.Items().Select(s => s.Name));
        Assert.Equal(["BONE1", "BONE2"], def.Subobjects.Items().Select(s => s.BoneName));
        Assert.Equal(1u, def.Flags);
        // No misc chunk: the class id stays 0x19.
        Assert.Equal(0x19, Load(Header("A"), Info("B"))!.GetClassId());
        // A short header ends the load with 2: no prototype.
        Assert.Null(Load(ByteFile.Chunk(0x601, new byte[4])));
    }

    /// <summary>The first installed .w3d with a 0x600 chunk loads an aggregate prototype through the asset manager.</summary>
    [InstalledRetailFact]
    public void AnInstalledAggregateLoads()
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
                if (type == 0x600) has = true;
                if (size > bytes.Length - o - 8) break;
                o += 8 + (int)size;
            }
            if (!has) continue;
            assets.Load3DAssets(location.Name);
            var aggregate = Assert.IsType<EnbAggregatePrototype>(assets.Prototypes.Items().OfType<EnbAggregatePrototype>().First());
            Assert.Equal(aggregate.Definition.SubobjectCount, (uint)aggregate.Definition.Subobjects.Count);
            Assert.False(string.IsNullOrEmpty(aggregate.GetName()));
            return;
        }
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
        Assert.Fail("no installed .w3d holds a 0x600 chunk");
    }

    [Fact]
    public void CreateNamesTheBaseModelAndSetsTheFlagBit()
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            var assets = new EnbW3DAssetManager();
            EnbW3DAssetManager.Instance = assets;
            var header = new byte[0x28];
            Encoding.ASCII.GetBytes("BASE").CopyTo(header, 4);
            var hmodel = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x300, ByteFile.Chunk(0x301, header))));
            Assert.True(hmodel.OpenChunk());
            assets.AddPrototype(EnbHModelPrototypeLoader.Instance.Load(hmodel)!);
            var hlod = Assert.IsType<EnbHLodClass>(Load(Header("AGG"), Info("BASE"), Misc(0x19, 1))!.Create());
            Assert.Equal("AGG", hlod.GetName());
            Assert.Equal("BASE", hlod.BaseModelName);
            Assert.Equal(0x10000u, (uint)hlod.Bits & 0x10000u);
            var plain = Assert.IsType<EnbHLodClass>(Load(Header("AGG2"), Info("BASE"))!.Create());
            Assert.Equal(0u, (uint)plain.Bits & 0x10000u);
            Assert.Null(Load(Header("X"), Info("NOPE"))!.Create());
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }
}
