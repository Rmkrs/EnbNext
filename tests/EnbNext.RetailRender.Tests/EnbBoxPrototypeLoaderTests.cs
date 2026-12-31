using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>The box prototype loader 00C0BB44: Chunk_Type 0099AAF0, Load 0099A830, the prototype slots 0099A8F0 /
/// 0099A900 / 0099A910, the AABox / OBBox render objects (00998640, 00999310 / 0099A100, 009996F0 / 0099A4F0, 00999910,
/// 00999980) and the HLOD BOUNDINGBOX path of 0098CF90. It reads the asset manager and DX8 wrapper globals, so it runs
/// in the collection of the tests that swap them.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbBoxPrototypeLoaderTests
{
    private static byte[] BoxBytes(string name, uint attributes, byte r, byte g, byte b, Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), 0x10000);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), attributes);
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(bytes, 8);
        bytes[0x28] = r; bytes[0x29] = g; bytes[0x2A] = b;
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return bytes;
    }

    private static EnbBoxPrototype Load(byte[] box)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x740, box)));
        Assert.True(loader.OpenChunk());
        return Assert.IsType<EnbBoxPrototype>(EnbBoxPrototypeLoader.Instance.Load(loader));
    }

    [Fact]
    public void TheLoaderTakesChunk0x740()
        => Assert.Equal(0x740u, EnbBoxPrototypeLoader.Instance.ChunkType());

    [Fact]
    public void AnAxisAlignedBoxLoadsAndCreatesAnAABox()
    {
        // Attributes 0x30: collision types 3 (bits 4..); bit 0 clear.
        var prototype = Load(BoxBytes("SHIP.BOX", 0x30, 255, 0, 51, new Vector3(1f, 2f, 3f), new Vector3(2f, 3f, 6f)));
        Assert.Equal("SHIP.BOX", prototype.GetName());
        Assert.Equal(0x1A, prototype.GetClassId());
        var box = Assert.IsType<EnbAABoxRenderObjClass>(prototype.Create());
        Assert.Equal(0x1A, box.GetClassId());
        Assert.Equal("SHIP.BOX", box.GetName());
        float k = BitConverter.UInt32BitsToSingle(0x3B808081);
        Assert.Equal(new Vector3(255 * k, 0f, 51 * k), box.Color);
        Assert.Equal(0.25f, box.Opacity);
        Assert.Equal((3 << 1) | 1, box.GetCollisionType());
        Assert.Equal(0xC, box.GetNumPolys());
        Assert.Equal(new Vector3(1f, 2f, 3f), box.WorldBox.Center);
        Assert.Equal(new Vector3(2f, 3f, 6f), box.WorldBox.Extent);
        var sphere = default(EnbSphereClass);
        box.GetObjectSphere(ref sphere);
        Assert.Equal((new Vector3(1f, 2f, 3f), 7f), (sphere.Center, sphere.Radius));

        box.SetPosition(new Vector3(10f, 20f, 30f));
        Assert.Equal(new Vector3(11f, 22f, 33f), box.WorldBox.Center);
    }

    [Fact]
    public void AnOrientedBoxLoadsAndCreatesAnOBBoxWhoseWorldBoxFollowsTheTransform()
    {
        var prototype = Load(BoxBytes("BOX.BOUNDINGBOX", 0x1, 0, 0, 0, new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)));
        Assert.Equal(0x1B, prototype.GetClassId());
        var box = Assert.IsType<EnbOBBoxRenderObjClass>(prototype.Create());
        Assert.Equal(new Vector3(1f, 2f, 3f), box.WorldBox.Center);
        Assert.Equal((1f, 1f, 1f), (box.WorldBox.M11, box.WorldBox.M22, box.WorldBox.M33));

        // A quarter turn about z (x -> y) with a translation.
        var m = new EnbMatrix3D { M12 = -1f, M21 = 1f, M33 = 1f, M14 = 10f, M24 = 20f, M34 = 30f };
        box.SetTransform(m);
        Assert.Equal(new Vector3(10f - 2f, 20f + 1f, 33f), box.WorldBox.Center);
        Assert.Equal(new Vector3(4f, 5f, 6f), box.WorldBox.Extent);
        Assert.Equal((-1f, 1f, 0f), (box.WorldBox.M12, box.WorldBox.M21, box.WorldBox.M11));
    }

    [Fact]
    public void TheCloneCopiesTheBoxButNotTheTransform()
    {
        var box = (EnbOBBoxRenderObjClass)Load(BoxBytes("B", 0x21, 10, 20, 30, new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 1f))).Create();
        box.SetPosition(new Vector3(5f, 0f, 0f));
        box.Opacity = 0.75f;
        var clone = Assert.IsType<EnbOBBoxRenderObjClass>(box.Clone());
        Assert.Equal("B", clone.GetName());
        Assert.Equal(box.Color, clone.Color);
        Assert.Equal(box.WorldBox.Center, clone.WorldBox.Center);
        Assert.Equal(0.25f, clone.Opacity);
        Assert.Equal(0f, clone.Transform.M14);
        Assert.Equal(box.GetCollisionType(), clone.GetCollisionType());
    }

    [Fact]
    public void TheAssetManagerLoadsABoxThroughItsLoaderList()
    {
        var manager = new EnbW3DAssetManager();
        Assert.Same(EnbBoxPrototypeLoader.Instance, manager.PrototypeLoaders[3]);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x740, BoxBytes("CRATE", 0, 0, 0, 0, Vector3.Zero, Vector3.One))));
        Assert.True(loader.OpenChunk());
        Assert.True(manager.LoadPrototype(loader));
        Assert.IsType<EnbBoxPrototype>(manager.FindPrototype("CRATE"));
    }

    [Fact]
    public void AnHlodWithABoundingBoxMemberTakesItsBoxInObjectSpace()
    {
        var assets = new EnbW3DAssetManager();
        var proto = Load(BoxBytes("SHIP.BOUNDINGBOX", 1, 0, 0, 0, new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)));
        assets.AddPrototype(proto);
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 1,
            Levels = [new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["SHIP.BOUNDINGBOX"], SubObjectPivots = [0] }],
        };
        var hlod = new EnbHLodClass(def, assets);
        Assert.Equal(0, hlod.BoundingBoxIndex);
        hlod.SetPosition(new Vector3(100f, 200f, 300f));
        var box = default(EnbAABoxClass);
        hlod.GetObjectBox(ref box);
        Assert.Equal(new Vector3(1f, 2f, 3f), box.Center);
        Assert.Equal(new Vector3(4f, 5f, 6f), box.Extent);
    }

    /// <summary>Every installed .w3d with a 0x740 chunk loads its box prototypes, and each one creates its box.</summary>
    [InstalledRetailFact]
    public void EveryInstalledBoxIsCreated()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var assets = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver), AutoLoad = true,
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        // The loads reach the global (DAT_00BFAEE0, 0094CCC0); this test must not depend on another leaving it set.
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = assets;
        try
        {
        int files = 0, boxes = 0;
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
                if (type == 0x740) has = true;
                if (size > bytes.Length - o - 8) break;
                o += 8 + (int)size;
            }
            if (!has) continue;
            files++;
            int before = assets.Prototypes.Count;
            assets.Load3DAssets(location.Name);
            foreach (var prototype in assets.Prototypes.Items().Skip(before).OfType<EnbBoxPrototype>().ToList())
            {
                boxes++;
                var obj = prototype.Create();
                Assert.Equal(prototype.GetClassId(), obj.GetClassId());
                Assert.Equal(prototype.GetName(), obj.GetName());
            }
        }
        Assert.True(files >= 1, "no installed .w3d holds a 0x740 chunk");
        Assert.True(boxes >= files, $"{files} files, {boxes} boxes");
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
