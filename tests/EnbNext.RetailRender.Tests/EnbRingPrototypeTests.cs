using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using static EnbNext.RetailRender.Tests.EnbSpherePrototypeTests;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ring prototype route: the loader 00B10910 (00912850), the prototype 009128A0 / 00912F50 / 00913180 and
/// the scale channel reader 00913DE0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRingPrototypeTests(ITestOutputHelper output)
{
    private static byte[] Header()
    {
        var h = new byte[0xA8];
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4), 3);
        Encoding.ASCII.GetBytes("RNG").CopyTo(h, 8);
        void F(int at, params float[] v) { for (int i = 0; i < v.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(h.AsSpan(at + i * 4), v[i]); }
        F(0x28, 1f, 2f, 3f);
        F(0x34, 4f, 5f, 6f);
        F(0x40, 1.5f);
        F(0x44, 0.1f, 0.2f, 0.3f);
        F(0x50, 0.25f);
        F(0x54, 2f, 3f, 4f, 5f);
        F(0x64, 0.5f, 0.6f, 7f, 8f);
        BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(0xA4), 9);
        return h;
    }

    [Fact]
    public void TheLoaderReadsTheHeaderAndChannelsAndCreateCopiesThem()
    {
        bool saved = EnbMeshModelClass.AssetManagerCollapse;
        try
        {
            EnbMeshModelClass.AssetManagerCollapse = true;
            Assert.Equal(0x742u, EnbRingPrototypeLoader.Instance.ChunkType());
            var loader = new EnbChunkLoadClass(new ByteFile(Chunk(0x742, [
                .. Chunk(1, Header()),
                .. Chunk(2, Keys(Micro(1, 1f, 0f, 0f, 0.25f))),
                .. Chunk(3, Keys(Micro(1, 0.5f, 0.5f))),
                .. Chunk(4, Keys(Micro(1, 2f, 2f, 1f), Micro(1, 3f))),
                .. Chunk(5, Keys(Micro(1, 4f, 4f, 1f))),
            ])));
            Assert.True(loader.OpenChunk());
            var p = Assert.IsType<EnbRingPrototype>(EnbRingPrototypeLoader.Instance.Load(loader));
            Assert.Equal("RNG", p.GetName());
            Assert.Equal(0x1E, p.GetClassId());
            var r = Assert.IsType<EnbRingRenderObjClass>(p.Create());
            Assert.Equal("RNG", r.GetName());
            Assert.Equal(new Vector3(1f, 2f, 3f), r.ObjCenter);
            Assert.Equal(new Vector3(7f, 8f, 0f), r.ObjExtent);
            Assert.Equal(1.5f, r.Duration);
            Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), r.Color);
            Assert.Equal(0.25f, r.Alpha);
            Assert.Equal((new Vector2(2f, 3f), new Vector2(4f, 5f)), (r.InnerScale, r.OuterScale));
            Assert.Equal((new Vector2(0.5f, 0.6f), new Vector2(7f, 8f)), (r.InnerRadius, r.OuterRadius));
            Assert.Equal(3u, r.Flags);
            Assert.Equal(9, r.TextureTiling);
            uint expected = EnbMeshModelClass.FogShader(EnbW3DUtil.ConvertShader(new byte[16], new EnbRingRenderObjClass(default).Shader)) & 0xFFF7FFFF;
            Assert.Equal(expected, r.Shader);
            Assert.Equal([new EnbPrimitiveVec3Key(new Vector3(1f, 0f, 0f), 0.25f)], r.ColorChannel.Keys.Entries.ToArray());
            Assert.Equal([new EnbPrimitiveFloatKey(0.5f, 0.5f)], r.AlphaChannel.Keys.Entries.ToArray());
            // The second inner key is short: x / y from the first key, the time word preset to 0.
            Assert.Equal([new EnbPrimitiveVec2Key(new Vector2(2f, 2f), 1f), new EnbPrimitiveVec2Key(new Vector2(2f, 2f), 0f)],
                r.InnerScaleChannel.Keys.Entries.ToArray());
            Assert.Equal([new EnbPrimitiveVec2Key(new Vector2(4f, 4f), 1f)], r.OuterScaleChannel.Keys.Entries.ToArray());
        }
        finally { EnbMeshModelClass.AssetManagerCollapse = saved; }
    }

    /// <summary>Every installed 0x742 chunk loads and creates a ring with its name.</summary>
    [InstalledRetailFact]
    public void EveryInstalledRingPrototypeCreates()
    {
        int created = InstalledPrototypes.ForEach(0x742, EnbRingPrototypeLoader.Instance, (name, prototype) =>
        {
            var r = Assert.IsType<EnbRingRenderObjClass>(prototype.Create());
            Assert.True(r.GetName() == prototype.GetName(), name);
        });
        output.WriteLine($"created {created}");
        Assert.True(created > 0);
    }
}
