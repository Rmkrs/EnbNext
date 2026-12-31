using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbVertexMaterialChecksumTests
{
    private static byte[] Word(uint v) { var b = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); return b; }

    [Fact]
    public void ANewMaterialMatchesTheChainByHand()
    {
        var m = new EnbVertexMaterialClass();
        var block = new byte[0x44];
        void F(int at, float v) => BinaryPrimitives.WriteSingleLittleEndian(block.AsSpan(at), v);
        F(0x00, 1); F(0x04, 1); F(0x08, 1); F(0x0C, 1); F(0x10, 1); F(0x14, 1); F(0x18, 1);
        Assert.Equal(0x44, Marshal.SizeOf<EnbDX8Material>());
        uint crc = EnbCRC.Memory(block, 0);
        crc = EnbCRC.Memory(Word(0), crc); crc = EnbCRC.Memory(Word(0), crc);
        crc = EnbCRC.Memory(Word(0), crc); crc = EnbCRC.Memory(Word(0), crc);
        var uv = new byte[0x20];
        for (int i = 0; i < 8; i++) BinaryPrimitives.WriteInt32LittleEndian(uv.AsSpan(i * 4), i);
        crc = EnbCRC.Memory(uv, crc);
        crc = EnbCRC.Memory(new byte[] { 0 }, crc);
        crc = EnbCRC.Memory(Word(0), crc);
        Assert.Equal(crc, m.ComputeChecksum());
        Assert.Equal(crc, new EnbVertexMaterialClass().ComputeChecksum());
    }

    [Fact]
    public void EachFieldChangesIt()
    {
        uint baseline = new EnbVertexMaterialClass().ComputeChecksum();
        var changes = new Action<EnbVertexMaterialClass>[]
        {
            m => m.Material.Diffuse.W = 0.5f,
            m => m.SetDiffuseSource(1),
            m => m.SetEmissiveSource(2),
            m => m.SetAmbientSource(1),
            m => m.SetUVSource(3, 0),
            m => m.Lighting = true,
            m => m.Flags = 4,
            m => m.Reserved64 = 1,
        };
        foreach (var change in changes)
        {
            var m = new EnbVertexMaterialClass();
            change(m);
            Assert.NotEqual(baseline, m.ComputeChecksum());
        }
    }

    [Fact]
    public void EachMapperAddsItsIdToTheCrc()
    {
        var m = new EnbVertexMaterialClass();
        uint plain = m.ComputeChecksum();
        var mapper = new EnbEnvironmentMapperClass(0);
        m.Mappers[2] = mapper;
        Span<byte> id = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(id, mapper.Id);
        Assert.Equal(EnbCRC.Memory(id, plain), m.ComputeChecksum());
        m.Mappers[2] = new EnbEnvironmentMapperClass(0);
        Assert.NotEqual(EnbCRC.Memory(id, plain), m.ComputeChecksum());
    }
}
