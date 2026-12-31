using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbVertexMaterialLoadTests
{
    private const float K = 0.003921569f;

    private static byte[] Info(uint attr, float shininess = 7.5f, float opacity = 0.25f, int length = 0x20)
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, attr);
        new byte[] { 255, 0, 0, 9 }.CopyTo(info, 4);
        new byte[] { 0, 255, 128, 9 }.CopyTo(info, 8);
        new byte[] { 1, 2, 3, 9 }.CopyTo(info, 0x0C);
        new byte[] { 0, 0, 255, 9 }.CopyTo(info, 0x10);
        BinaryPrimitives.WriteSingleLittleEndian(info.AsSpan(0x14), shininess);
        BinaryPrimitives.WriteSingleLittleEndian(info.AsSpan(0x18), opacity);
        BinaryPrimitives.WriteSingleLittleEndian(info.AsSpan(0x1C), 0.5f);
        return info.AsSpan(0, length).ToArray();
    }

    private static (EnbVertexMaterialClass Material, Func<int> Load) Loader(params byte[][] subChunks)
    {
        var file = new ByteFile(ByteFile.Container(0x2B, subChunks.SelectMany(c => c).ToArray()));
        var loader = new EnbChunkLoadClass(file);
        Assert.True(loader.OpenChunk());
        var material = new EnbVertexMaterialClass();
        return (material, () => material.Load(loader));
    }

    private static byte[] Name(string name) => ByteFile.Chunk(0x2C, [.. Encoding.ASCII.GetBytes(name), 0]);

    [Fact]
    public void ConvertColorMultipliesByOneOver255()
    {
        Assert.Equal(0x3B808081u, BitConverter.SingleToUInt32Bits(K));
        Assert.Equal(new Vector3(1f * K * 255, 0, 128 * K), EnbVertexMaterialClass.ConvertColor([255, 0, 128]));
    }

    [Fact]
    public void NameAndInfoLoadInRetailsOrder()
    {
        var (m, load) = Loader(Name("Hull"), ByteFile.Chunk(0x2D, Info(5)));
        m.Dirty = false;
        Assert.Equal(0, load());
        Assert.Equal("Hull", m.Name);
        Assert.Equal(5u, m.Flags);
        Assert.True(m.Dirty);
        Assert.Equal(new Vector3(255 * K, 0, 0), m.GetAmbient());
        Assert.Equal(new Vector3(0, 255 * K, 128 * K), m.GetDiffuse());
        Assert.Equal(new Vector3(K, 2 * K, 3 * K), new Vector3(m.Material.Specular.X, m.Material.Specular.Y, m.Material.Specular.Z));
        Assert.Equal(new Vector3(0, 0, 255 * K), m.GetEmissive());
        Assert.Equal(7.5f, m.Material.Power);
        Assert.Equal(0.25f, m.GetOpacity());
        Assert.Equal(0f, m.Material.Ambient.W);
        Assert.Equal(0f, m.Material.Specular.W);
    }

    [Fact]
    public void AShortInfoChunkReturnsTwo()
    {
        var (_, load) = Loader(ByteFile.Chunk(0x2D, Info(0, length: 0x1F)));
        Assert.Equal(2, load());
    }

    [Fact]
    public void NoInfoChunkReadsTheZeroedInfo()
    {
        // 0092F2A0 reads local_120 whether or not a 0x2D chunk filled it: nothing in the call wrote it, so 0.
        var (_, load) = Loader(Name("Hull"));
        Assert.Null(Record.Exception(() => { load(); }));
    }

    [Theory]
    [InlineData(0x50000u)]
    [InlineData(0x500u)]
    [InlineData(0x150000u)]
    public void ValuesWithoutAMapperLoad(uint attr)
    {
        var (m, load) = Loader(ByteFile.Chunk(0x2D, Info(attr)));
        Assert.Equal(0, load());
        for (int i = 0; i < 8; i++) Assert.Null(m.Mappers[i]);
    }

    [Fact]
    public void UnknownAndArgumentChunksAreSkipped()
    {
        var (m, load) = Loader(ByteFile.Chunk(0x77, 1, 2, 3), ByteFile.Chunk(0x2E, Encoding.ASCII.GetBytes("UPerSec=1")),
            ByteFile.Chunk(0x2F, 4, 5), ByteFile.Chunk(0x2D, Info(0)), Name("Deck"));
        Assert.Equal(0, load());
        Assert.Equal("Deck", m.Name);
        Assert.Equal(0u, m.Flags);
    }
}
