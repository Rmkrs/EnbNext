using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshLoadContextTests
{
    [Fact]
    public void ANewContextHasTheConstructorDefaults()
    {
        var context = new EnbMeshLoadContext();
        Assert.Equal(0xFFFFFFFFu, context.PrelitChunkId);
        Assert.Equal(1, context.Material.PassCount);
        Assert.Empty(context.Shaders.Items());
        Assert.Empty(context.VertexMaterials.Items());
        Assert.Empty(context.Textures.Items());
        Assert.Equal(0, context.UVBuffer.Size);
        Assert.Equal(0, context.PassCount);
        Assert.Equal("", context.MeshName);
    }

    [Fact]
    public void ReadHeaderDecodesEachWord()
    {
        var header = new byte[0x74];
        void Put(int word, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(word * 4), value);
        void PutF(int word, float value) => Put(word, (uint)BitConverter.SingleToInt32Bits(value));
        Put(0, 0x40002); Put(1, 0x20);
        Encoding.ASCII.GetBytes("BOX01").CopyTo(header, 8);
        Encoding.ASCII.GetBytes("ABCDEFGHIJKLMNOP").CopyTo(header, 24);
        for (int w = 10; w <= 18; w++) Put(w, (uint)(w * 3));
        for (int w = 0x13; w <= 0x1C; w++) PutF(w, w + 0.5f);
        var context = new EnbMeshLoadContext();
        context.ReadHeader(header);
        Assert.Equal(0x40002u, context.Version);
        Assert.Equal(0x20u, context.Attributes);
        Assert.Equal("BOX01", context.MeshName);
        Assert.Equal("ABCDEFGHIJKLMNOP", context.ContainerName);
        Assert.Equal(30, context.PolygonCount);
        Assert.Equal(33, context.VertexCount);
        Assert.Equal(36, context.MaterialCount);
        Assert.Equal(39, context.DamageStageCount);
        Assert.Equal(42, context.SortLevel);
        Assert.Equal(45, context.PrelitVersion);
        Assert.Equal(48, context.FutureCount);
        Assert.Equal(51u, context.VertexChannels);
        Assert.Equal(54u, context.FaceChannels);
        Assert.Equal(new Vector3(19.5f, 20.5f, 21.5f), context.Min);
        Assert.Equal(new Vector3(22.5f, 23.5f, 24.5f), context.Max);
        Assert.Equal(new Vector3(25.5f, 26.5f, 27.5f), context.SphereCenter);
        Assert.Equal(28.5f, context.SphereRadius);
    }

    [Fact]
    public void SetNameNullLeavesNameNull()
    {
        var model = new EnbMeshModelClass();
        model.SetName("A.B");
        Assert.Equal("A.B", model.Name);
        model.SetName(null);
        Assert.Null(model.Name);
    }
}
