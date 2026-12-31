using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbHLodLoaderTests(ITestOutputHelper output)
{
    private static byte[] Header(int lods, string name, string tree)
    {
        var b = new byte[0x28];
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), lods);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 8);
        Encoding.ASCII.GetBytes(tree).CopyTo(b, 0x18);
        return ByteFile.Chunk(0x701, b);
    }

    private static byte[] Array(uint id, float screen, params (int Pivot, string Name)[] members)
    {
        var head = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(head, members.Length);
        BinaryPrimitives.WriteSingleLittleEndian(head.AsSpan(4), screen);
        var body = new List<byte>(ByteFile.Chunk(0x703, head));
        foreach (var (pivot, name) in members)
        {
            var e = new byte[0x24];
            BinaryPrimitives.WriteInt32LittleEndian(e, pivot);
            Encoding.ASCII.GetBytes(name).CopyTo(e, 4);
            body.AddRange(ByteFile.Chunk(0x704, e));
        }
        return ByteFile.Container(id, [.. body]);
    }

    private static byte[] Hlod(params byte[][] parts) => ByteFile.Container(0x700, [.. parts.SelectMany(p => p)]);

    [Fact]
    public void TheConstructorRegistersTheMeshAndHlodLoaders()
    {
        var manager = new EnbW3DAssetManager();
        Assert.Equal([0u, 0x300u, 0x420u, 0x740u, 0x700u, 0x600u, 0x750u, 0x900u], manager.PrototypeLoaders.Items().Select(l => l!.ChunkType()));
        Assert.Same(EnbHLodLoader.Instance, manager.PrototypeLoaders[4]);
    }

    [Fact]
    public void TheHlodChunkLoadsItsDefinitionIntoAPrototype()
    {
        var factory = new TestFileFactory();
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        factory.Files["h.w3d"] = new ByteFile(Hlod(
            Header(2, "SHIP", "SHIPTREE"),
            Array(0x702, 50f, (1, "SHIP.HULL"), (2, "SHIP.WING")),
            Array(0x702, 3.5f, (1, "SHIP.LOW")),
            Array(0x705, 0f, (3, "SHIP.EXTRA")),
            Array(0x706, 0f, (4, "SHIP.PROXY"))));
        Assert.True(manager.Load3DAssets("h.w3d"));
        var prototype = Assert.IsType<EnbHLodPrototype>(manager.FindPrototype("SHIP"));
        Assert.Equal(0x19, prototype.GetClassId());
        var def = prototype.Definition;
        Assert.Equal("SHIPTREE", def.HTreeName);
        Assert.Equal(2, def.LodCount);
        Assert.Equal(50f, def.Levels[0].MaxScreenSize);
        Assert.Equal(["SHIP.HULL", "SHIP.WING"], def.Levels[0].SubObjectNames);
        Assert.Equal([1, 2], def.Levels[0].SubObjectPivots);
        Assert.Equal(3.5f, def.Levels[1].MaxScreenSize);
        Assert.Equal(["SHIP.EXTRA"], def.AdditionalModels.SubObjectNames);
        Assert.Equal([3], def.AdditionalModels.SubObjectPivots);
        var proxies = Assert.IsType<EnbHLodProxyArray>(def.Object20);
        Assert.Equal(1, proxies.Count);
        Assert.Equal(4, proxies.Entries[0].Pivot);
        Assert.Equal("SHIP.PROXY", Encoding.ASCII.GetString(proxies.Entries[0].Name).TrimEnd('\0'));
    }

    [Fact]
    public void ABadLevelChunkLoadsNoPrototype()
    {
        var factory = new TestFileFactory();
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        factory.Files["h.w3d"] = new ByteFile(Hlod(Header(2, "SHIP", "T"), Array(0x702, 1f), Array(0x705, 0f)));
        factory.Files["n.w3d"] = new ByteFile(Hlod(Array(0x702, 1f)));
        Assert.True(manager.Load3DAssets("h.w3d"));
        Assert.True(manager.Load3DAssets("n.w3d"));
        Assert.Empty(manager.Prototypes.Items());
    }

    [Fact]
    public void TheMinMaxBoxTakesEachProductsSmallerSide()
    {
        var m = EnbMatrix3D.Identity;
        m.M12 = -2f; m.M14 = 10f;
        EnbAABoxClass.TransformMinMaxAABox(m, new(-1f, -1f, -1f), new(1f, 2f, 3f), out var lo, out var hi);
        Assert.Equal(new System.Numerics.Vector3(10f - 1f - 4f, -1f, -1f), lo);
        Assert.Equal(new System.Numerics.Vector3(10f + 1f + 2f, 2f, 3f), hi);
    }

    /// <summary>Every installed .w3d with a 0x700 chunk loads its HLOD prototypes and Create_Render_Obj makes each one an
    /// HLodClass.</summary>
    [InstalledRetailFact]
    public void EveryInstalledHlodIsCreated()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        var assets = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver),
            AutoLoad = true,
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        EnbW3DAssetManager.Instance = assets;
        try
        {
            int files = 0, hlods = 0, created = 0;
            var failures = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var examples = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                bool has = false;
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF;
                    if (type == 0x700) has = true;
                    if (size > bytes.Length - o - 8) break;
                    o += 8 + (int)size;
                }
                if (!has) continue;
                files++;
                int before = assets.Prototypes.Count;
                assets.Load3DAssets(location.Name);
                foreach (var prototype in assets.Prototypes.Items().Skip(before).OfType<EnbHLodPrototype>().ToList())
                {
                    hlods++;
                    try
                    {
                        Assert.IsType<EnbHLodClass>(assets.CreateRenderObj(prototype.GetName()!));
                        created++;
                    }
                    catch (Exception ex)
                    {
                        string key = ex.GetType().Name + ": " + ex.Message;
                        failures[key] = failures.GetValueOrDefault(key) + 1;
                        if (examples.Count < 5) examples.Add(prototype.GetName() + " tree " + prototype.Definition.HTreeName + " pivots " + assets.GetHTree(prototype.Definition.HTreeName!)?.PivotCount + " max " + string.Join(",", prototype.Definition.Levels.Select(l => l.SubObjectPivots.DefaultIfEmpty(-1).Max())) + "/" + prototype.Definition.AdditionalModels.SubObjectPivots.DefaultIfEmpty(-1).Max() + ": " + ex.ToString().Replace("\r", " ").Replace("\n", " | "));
                    }
                }
            }
            output.WriteLine($"files {files}, hlods {hlods}, created {created}");
            Assert.True(failures.Count == 0, string.Join(" ## ", examples) + $" ## files {files}, hlods {hlods}, created {created}\n" +
                string.Join("\n", failures.Select(f => f.Value + " x " + f.Key)));
            Assert.True(files >= 3110, "files " + files);
            Assert.Equal(hlods, created);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
