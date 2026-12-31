using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>ParticleEmitterDefClass Load 00914FB0 and its chunk readers.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterDefinitionLoadTests(ITestOutputHelper output)
{
    private static byte[] Le(params int[] v)
    {
        var b = new byte[v.Length * 4];
        for (int i = 0; i < v.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(i * 4), v[i]);
        return b;
    }

    private static int F(float f) => BitConverter.SingleToInt32Bits(f);

    private static byte[] Header(int version, string name)
    {
        var b = new byte[0x14];
        BinaryPrimitives.WriteInt32LittleEndian(b, version);
        System.Text.Encoding.Latin1.GetBytes(name).CopyTo(b, 4);
        return b;
    }

    private static byte[] Info()
    {
        var b = new byte[0x14C];
        "spark.tga"u8.ToArray().CopyTo(b, 0);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x124 - 0x18), F(2.5f));
        return b;
    }

    private static byte[] InfoV2()
    {
        var b = new byte[0x7C];
        BinaryPrimitives.WriteInt32LittleEndian(b, 3); // burst
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), 1); // sphere
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), F(2f));
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x24), 0); // box
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x28), F(1f));
        return b;
    }

    private static byte[] Props()
    {
        // counts 3 / 2 / 1 (minus 1: 2 colour keys, 1 opacity key, 0 size keys), colour random bytes 51 / 0 / 0.
        var head = new byte[0x28];
        BinaryPrimitives.WriteInt32LittleEndian(head, 3);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), 1);
        head[0xC] = 51;
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(0x10), F(0.25f));
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(0x14), F(0.5f));
        byte[] Col(float t, byte r, byte g, byte b) => [.. Le(F(t)), r, g, b, 0];
        return [.. head,
            .. Col(0f, 255, 0, 0), .. Col(0.5f, 0, 255, 0), .. Col(1f, 0, 0, 0),
            .. Le(F(0f), F(1f)), .. Le(F(1f), F(0f)),
            .. Le(F(0f), F(3f))];
    }

    internal static byte[] Emitter(int version = 0x20000, params byte[][] tail) => ByteFile.Container(0x500, [
        .. ByteFile.Chunk(0x501, Header(version, "fx_trail")),
        .. ByteFile.Chunk(0x502, [.. Le(7, 5), .. Le(0), .. "user\0"u8.ToArray()]),
        .. ByteFile.Chunk(0x503, Info()),
        .. (version > 0x10000 ? [.. ByteFile.Chunk(0x504, InfoV2()), .. ByteFile.Chunk(0x505, Props())] : Array.Empty<byte>()),
        .. tail.SelectMany(t => t)]);

    private static EnbParticleEmitterDefinition Load(byte[] bytes, out int result)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(bytes));
        Assert.True(loader.OpenChunk());
        var d = new EnbParticleEmitterDefinition();
        result = d.Load(loader);
        return d;
    }

    [Fact]
    public void TheV2ChunksFillTheDefinition()
    {
        var d = Load(Emitter(0x20000,
            ByteFile.Chunk(0x509, [.. Le(0x01000003, 2, F(0.5f), F(1.5f), F(2f), F(0.1f), F(0.2f)), .. new byte[0x24]]),
            ByteFile.Chunk(0x50A, [.. Le(2, F(0.75f), F(0.125f), 0), .. Le(0, F(9f)), .. Le(F(1f), F(10f)), .. Le(F(2f), F(11f))]),
            ByteFile.Chunk(0x50B, [.. Le(1, F(0.5f), 0, 0), .. Le(0, F(4f)), .. Le(F(1f), F(5f))]),
            ByteFile.Chunk(0x50C, [.. Le(1, F(0.25f), 0), .. Le(0, F(6f)), .. Le(F(1f), F(7f))]),
            ByteFile.Chunk(0x50D, Le(1, 2, 3, 4, 5, 6, 7, 8, 9, 10)),
            ByteFile.Chunk(0x777, 1, 2, 3)), out int result);
        Assert.Equal(0, result);
        Assert.Equal("fx_trail", d.Name);
        Assert.Equal("user", d.UserString);
        Assert.Equal(7u, d.Value0C);
        Assert.Equal(0x20000u, d.GetU32(0x10));
        Assert.Equal("spark.tga", d.TextureFilename);
        Assert.Equal(2.5f, d.Lifetime);
        Assert.Equal(3u, d.BurstSize);
        Assert.Equal(2f, Assert.IsType<EnbSolidSphereRandomizer>(d.CreationVolume).Radius);
        Assert.IsType<EnbSolidBoxRandomizer>(d.VelocityRandomizer);

        Assert.Equal(new Vector3(1f * 255 * EnbParticleEmitterDefinition.ByteToUnit, 0, 0), d.Color.Start);
        Assert.Equal(51 * EnbParticleEmitterDefinition.ByteToUnit, d.Color.Rand.X);
        Assert.Equal(2u, d.Color.NumKeyFrames);
        Assert.Equal(new[] { 0.5f, 1f }, d.Color.KeyTimes);
        // The last colour key (0, 0, 0) with a positive random becomes the negated random.
        Assert.Equal(new Vector3(-d.Color.Rand.X, -0f, -0f), d.Color.Values![1]);
        Assert.Equal(1f, d.Opacity.Start);
        Assert.Equal(0.25f, d.Opacity.Rand);
        Assert.Equal(new[] { 0f }, d.Opacity.Values);
        Assert.Equal(3f, d.Size.Start);
        Assert.Equal(0u, d.Size.NumKeyFrames);
        Assert.Null(d.Size.Values);

        Assert.Equal(0x01000003u, d.LineFlags);
        Assert.Equal(1.5f, d.LineMergeAbortFactor);
        Assert.Equal(9f, d.Rotation.Start);
        Assert.Equal(0.75f, d.Rotation.Rand);
        Assert.Equal(0.125f, d.OrientationRandom);
        Assert.Equal(new[] { 10f, 11f }, d.Rotation.Values);
        Assert.Equal(new[] { 5f }, d.Frame.Values);
        Assert.Equal(4f, d.Frame.Start);
        Assert.Equal(new[] { 7f }, d.BlurTime.Values);
        Assert.Equal(0.25f, d.BlurTime.Rand);
        Assert.Equal(10u, d.GetU32(0x1E0 + 36));
    }

    [Fact]
    public void AnOldVersionIsConverted()
    {
        var info = Info();
        int o(int a) => a - 0x18;
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(o(0x11C)), F(0.5f)); // start size
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(o(0x130)), F(0.3f)); // velocity random
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(o(0x134)), F(2000f)); // position random
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(o(0x138)), F(0.75f)); // fade time
        info[o(0x15C)] = 255; info[o(0x15F)] = 128; info[o(0x160)] = 0; info[o(0x161)] = 255; info[o(0x163)] = 51;
        var bytes = ByteFile.Container(0x500, [
            .. ByteFile.Chunk(0x501, Header(0x10000, "old")),
            .. ByteFile.Chunk(0x502, Le(0, 0, 0)),
            .. ByteFile.Chunk(0x503, info)]);
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        try
        {
            var d = Load(bytes, out int result);
            Assert.Equal(0, result);
            Assert.Equal(1u, d.BurstSize);
            Assert.Equal(new byte[] { 3, 0, 0, 1, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0 }, d.Data[0x1B0..0x1C0]); // 0x94033
            Assert.Equal(2f, d.GetF32(0x16C));
            Assert.Equal(2f, d.GetF32(0x174));
            Assert.Equal(0.3f, d.GetF32(0x194));
            Assert.Equal(new Vector3(2f), Assert.IsType<EnbSolidBoxRandomizer>(d.CreationVolume).Extents);
            Assert.Equal(new Vector3(1f, 0f, 0f), d.Color.Start);
            Assert.Equal(new[] { 0.75f }, d.Color.KeyTimes);
            Assert.Equal(new Vector3(0f, 1f, 0f), d.Color.Values![0]);
            Assert.Equal(128 * EnbParticleEmitterDefinition.ByteToUnit, d.Opacity.Start);
            Assert.Equal(51 * EnbParticleEmitterDefinition.ByteToUnit, d.Opacity.Values![0]);
            Assert.Equal(0.5f, d.Size.Start);
            Assert.Equal(0u, d.Size.NumKeyFrames);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    [Fact]
    public void AMissingHeaderFailsAndAShortKeyHeaderReadsOn()
    {
        Load(ByteFile.Container(0x500, ByteFile.Chunk(0x503, Info())), out int result);
        Assert.Equal(2, result);
        // A short 0x50B header read writes nothing (009D4540): the slots never written hold 0, no throw.
        var d = Load(Emitter(0x20000, ByteFile.Chunk(0x50B, 1, 2, 3)), out _);
        Assert.Equal(0u, d.Frame.NumKeyFrames);
        Assert.Equal(0f, d.Frame.Rand);
    }

    /// <summary>Every installed .w3d with a 0x500 chunk loads its emitter definitions with result 0.</summary>
    [InstalledRetailFact]
    public void EveryInstalledEmitterDefinitionLoads()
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
            int files = 0, defs = 0, old = 0;
            var failed = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                bool any = false;
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    int size = (int)(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF);
                    if (size > bytes.Length - o - 8) break;
                    if (type == 0x500)
                    {
                        any = true;
                        byte[] chunk = bytes[o..(o + 8 + size)];
                        var d = Load(chunk, out int r);
                        // Retail reads the start key and then count keys of 8 bytes after each key header; a key chunk
                        // shorter than that fails its read (009D4540 refuses a read past the end), so Load gives 2.
                        Assert.True(r == (ShortKeyChunk(chunk) ? 2 : 0), location.Name + " r=" + r);
                        if (r != 0) failed.Add(location.Name);
                        defs++;
                        if (d.GetU32(0x10) < 0x10001) old++;
                    }
                    o += 8 + size;
                }
                if (any) files++;
            }
            output.WriteLine($"{files} files, {defs} definitions, {old} old, failing as retail: {string.Join(", ", failed)}");
            Assert.True(defs >= 1, "no installed .w3d holds a 0x500 chunk");
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    // Any 0x50A / 0x50B (0x10-byte header) or 0x50C (0xC) sub-chunk with a non-zero key count and fewer than header +
    // 8 * (count + 1) bytes.
    private static bool ShortKeyChunk(byte[] chunk)
    {
        for (int o = 8; o + 8 <= chunk.Length;)
        {
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(chunk.AsSpan(o));
            int size = (int)(BinaryPrimitives.ReadUInt32LittleEndian(chunk.AsSpan(o + 4)) & 0x7FFFFFFF);
            if (type is 0x50A or 0x50B or 0x50C)
            {
                int header = type == 0x50C ? 0xC : 0x10;
                int count = size >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(chunk.AsSpan(o + 8)) : 0;
                if (count != 0 && size < header + 8 * (count + 1)) return true;
            }
            o += 8 + size;
        }
        return false;
    }
}
