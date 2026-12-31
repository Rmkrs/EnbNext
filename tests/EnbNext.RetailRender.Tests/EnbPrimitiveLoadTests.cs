using System.Buffers.Binary;
using EnbNext.Assets;
using Xunit;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>The emitter, ring and sphere loaders registered by 00442AC0's tail, routed by 0091D270 / Load_Prototype
/// 0091D370.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbPrimitiveLoadTests(ITestOutputHelper output)
{
    [Fact]
    public void TheGameLoadersAreAppendedInRetailOrder()
    {
        var manager = new EnbW3DAssetManager();
        int before = manager.PrototypeLoaders.Count;
        manager.RegisterGamePrototypeLoaders();
        Assert.Equal(
            [EnbParticleEmitterPrototypeLoader.Instance, EnbRingPrototypeLoader.Instance, EnbSpherePrototypeLoader.Instance],
            manager.PrototypeLoaders.Items().Skip(before));
    }

    [Fact]
    public void A0x741ChunkInAFileBecomesASpherePrototype()
    {
        var manager = new EnbW3DAssetManager();
        manager.RegisterGamePrototypeLoaders();
        var header = new byte[0xA4];
        "BALL"u8.CopyTo(header.AsSpan(8));
        Assert.True(manager.Load3DAssetsFromFile(new ByteFile(EnbSpherePrototypeTests.Chunk(0x741,
            EnbSpherePrototypeTests.Chunk(1, header)))));
        Assert.IsType<EnbSpherePrototype>(manager.FindPrototype("BALL"));
    }

    /// <summary>Every installed W3D file holding a 0x500, 0x741 or 0x742 top chunk loads through 0091D270 with the game's
    /// loaders registered, and every emitter, ring and sphere prototype it adds creates an object of its Class_ID.</summary>
    [InstalledRetailFact]
    public void EveryInstalledPrimitiveFileLoadsAndCreates()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        var manager = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver),
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        manager.RegisterGamePrototypeLoaders();
        EnbW3DAssetManager.Instance = manager;
        try
        {
            int files = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                bool has = false;
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    int size = (int)(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF);
                    if (size > bytes.Length - o - 8) break;
                    has |= type is 0x500 or 0x741 or 0x742;
                    o += 8 + size;
                }
                if (!has) continue;
                Assert.True(manager.Load3DAssetsFromFile(new ByteFile(bytes)), location.Name);
                files++;
            }
            var counts = new Dictionary<int, int>();
            foreach (var prototype in manager.Prototypes.Items().ToList())
            {
                int id = prototype.GetClassId();
                if (id is not (0xF or 0x1D or 0x1E)) continue;
                var obj = prototype.Create();
                Assert.True(obj.GetClassId() == id, prototype.GetName());
                counts[id] = counts.GetValueOrDefault(id) + 1;
            }
            output.WriteLine($"files {files}, emitters {counts.GetValueOrDefault(0xF)}, spheres {counts.GetValueOrDefault(0x1D)}, rings {counts.GetValueOrDefault(0x1E)}");
            Assert.True(counts.GetValueOrDefault(0xF) > 0 && counts.GetValueOrDefault(0x1D) > 0 && counts.GetValueOrDefault(0x1E) > 0);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
