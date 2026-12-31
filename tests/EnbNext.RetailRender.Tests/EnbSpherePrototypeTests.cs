using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using Xunit;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>The sphere prototype route: the loader 00B106D8 (0090D8B0), the prototype 0090D900 / 0090DFE0 / 0090E230 and
/// the channel readers 0090F9A0 / 0090FF20 / 0090F470.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSpherePrototypeTests(ITestOutputHelper output)
{
    internal static byte[] Chunk(uint id, byte[] payload)
    {
        var b = new byte[8 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(b, id);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), (uint)payload.Length);
        payload.CopyTo(b, 8);
        return b;
    }

    internal static byte[] Micro(byte id, params float[] words)
    {
        var b = new byte[2 + words.Length * 4];
        b[0] = id;
        b[1] = (byte)(words.Length * 4);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(2 + i * 4), words[i]);
        return b;
    }

    internal static byte[] Keys(params byte[][] micros) => Chunk(0x3150809, micros.SelectMany(m => m).ToArray());

    private static byte[] Header()
    {
        var h = new byte[0xA4];
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4), 5);
        Encoding.ASCII.GetBytes("SPH").CopyTo(h, 8);
        void F(int at, params float[] v) { for (int i = 0; i < v.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(h.AsSpan(at + i * 4), v[i]); }
        F(0x28, 1f, 2f, 3f);
        F(0x34, 4f, 5f, 6f);
        F(0x40, 2.5f);
        F(0x44, 0.1f, 0.2f, 0.3f);
        F(0x50, 0.5f);
        F(0x54, 7f, 8f, 9f);
        F(0x60, 0f, 0f, 0.6f, 0.8f, 1.5f);
        return h;
    }

    private static EnbSpherePrototype Load(byte[] chunk)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(chunk));
        Assert.True(loader.OpenChunk());
        return Assert.IsType<EnbSpherePrototype>(EnbSpherePrototypeLoader.Instance.Load(loader));
    }

    [Fact]
    public void TheLoaderReadsTheHeaderAndChannelsAndCreateCopiesThem()
    {
        bool saved = EnbMeshModelClass.AssetManagerCollapse;
        try
        {
            EnbMeshModelClass.AssetManagerCollapse = false;
            Assert.Equal(0x741u, EnbSpherePrototypeLoader.Instance.ChunkType());
            var p = Load(Chunk(0x741, [
                .. Chunk(1, Header()),
                .. Chunk(2, Keys(Micro(1, 1f, 0f, 0f, 0.25f), Micro(2, 9f), Micro(1, 0f, 1f, 0f, 0.75f))),
                .. Chunk(3, Keys(Micro(1, 0.5f, 0.5f))),
                .. Chunk(4, Keys(Micro(1, 2f, 2f, 2f, 1f))),
                .. Chunk(5, Keys(Micro(1, 0f, 0f, 0f, 1f, 2f, 0.5f))),
                .. Chunk(9, [1, 2, 3]),
            ]));
            Assert.Equal("SPH", p.GetName());
            Assert.Equal(0x1D, p.GetClassId());
            Assert.Equal(2, p.ColorChannel.Keys.Count);
            var s = Assert.IsType<EnbSphereRenderObjClass>(p.Create());
            Assert.Equal("SPH", s.GetName());
            Assert.Equal(new Vector3(1f, 2f, 3f), s.ObjCenter);
            Assert.Equal(new Vector3(4f, 5f, 6f), s.ObjExtent);
            Assert.Equal(2.5f, s.Duration);
            Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), s.Color);
            Assert.Equal(0.5f, s.Alpha);
            Assert.Equal(new Vector3(7f, 8f, 9f), s.ScaleFactor);
            Assert.Equal(new Quaternion(0f, 0f, 0.6f, 0.8f), s.Vector.Rotation);
            Assert.Equal(1.5f, s.Vector.Intensity);
            Assert.Equal(5u, s.Flags);
            Assert.Equal(EnbW3DUtil.ConvertShader(new byte[16], EnbSphereRenderObjClass.PresetShaderC01190), s.Shader);
            Assert.Equal([new EnbPrimitiveVec3Key(new Vector3(1f, 0f, 0f), 0.25f), new EnbPrimitiveVec3Key(new Vector3(0f, 1f, 0f), 0.75f)],
                s.ColorChannel.Keys.Entries.ToArray());
            Assert.Equal([new EnbPrimitiveFloatKey(0.5f, 0.5f)], s.AlphaChannel.Keys.Entries.ToArray());
            Assert.Equal([new EnbPrimitiveVec3Key(new Vector3(2f, 2f, 2f), 1f)], s.ScaleChannel.Keys.Entries.ToArray());
            Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), s.VectorChannel.Keys[0].Value.Rotation);
            Assert.Equal((2f, 0.5f), (s.VectorChannel.Keys[0].Value.Intensity, s.VectorChannel.Keys[0].Time));
        }
        finally { EnbMeshModelClass.AssetManagerCollapse = saved; }
    }

    [Fact]
    public void AShortKeyKeepsThePresetWordsOrThePreviousKey()
    {
        // The direction key is fully preset: a 4-byte micro chunk gives (0, 0, 0, 1), 1, time 0.
        var p = Load(Chunk(0x741, Chunk(5, Keys(Micro(1, 3f)))));
        Assert.Equal(new EnbPrimitiveVectorKey(new EnbSphereVector(Quaternion.Identity, 1f), 0f), p.VectorChannel.Keys[0]);
        // A short colour key after a full one keeps the full key's value with the time word preset to 0.
        p = Load(Chunk(0x741, Chunk(2, Keys(Micro(1, 1f, 2f, 3f, 4f), Micro(1, 5f)))));
        Assert.Equal(new EnbPrimitiveVec3Key(new Vector3(1f, 2f, 3f), 0f), p.ColorChannel.Keys[1]);
        // First key short: the short read writes nothing (009D4540) and the words never written hold 0.
        p = Load(Chunk(0x741, Chunk(3, Keys(Micro(1, 5f)))));
        Assert.Equal(new EnbPrimitiveFloatKey(0f, 0f), p.AlphaChannel.Keys[0]);
    }

    /// <summary>Every installed 0x741 chunk loads and creates a sphere with its name.</summary>
    [InstalledRetailFact]
    public void EveryInstalledSpherePrototypeCreates()
    {
        int created = InstalledPrototypes.ForEach(0x741, EnbSpherePrototypeLoader.Instance, (name, prototype) =>
        {
            var s = Assert.IsType<EnbSphereRenderObjClass>(prototype.Create());
            Assert.True(s.GetName() == prototype.GetName(), name);
        });
        output.WriteLine($"created {created}");
        Assert.True(created > 0);
    }
}

/// <summary>Walks the installed W3D files' top chunks of one id through a loader.</summary>
internal static class InstalledPrototypes
{
    public static int ForEach(uint id, IEnbPrototypeLoader prototypeLoader, Action<string, EnbPrototypeClass> check)
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver),
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        try
        {
            int count = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    int size = (int)(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF);
                    if (size > bytes.Length - o - 8) break;
                    if (type == id)
                    {
                        var loader = new EnbChunkLoadClass(new ByteFile(bytes[o..(o + 8 + size)]));
                        Assert.True(loader.OpenChunk());
                        var prototype = prototypeLoader.Load(loader);
                        Assert.True(prototype is not null, location.Name);
                        check(location.Name, prototype!);
                        count++;
                    }
                    o += 8 + size;
                }
            }
            return count;
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
