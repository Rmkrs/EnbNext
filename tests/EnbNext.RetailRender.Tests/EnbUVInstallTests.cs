using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbUVInstallTests
{
    [Fact]
    public void CrcOfTheCheckStringIsTheStandardValue()
        => Assert.Equal(0xCBF43926u, EnbCRC.Memory(Encoding.ASCII.GetBytes("123456789"), 0));

    [Fact]
    public void EqualSetsShareASlotAndADifferentSetTakesTheNext()
    {
        var material = new EnbMaterialDescription();
        Vector2[] a = [new(0, 1), new(1, 0)];
        material.InstallUVArray(0, 0, a, 2);
        material.InstallUVArray(1, 0, [new(0, 1), new(1, 0)], 2);
        Assert.Equal(0, material.UVSetIndex[0]);
        Assert.Equal(0, material.UVSetIndex[2]);
        a[0] = new(7, 7);
        Assert.Equal(new Vector2(0, 1), material.UVArrays[0][0]);
        Assert.True(material.UVArrays[1].IsNull);
        material.InstallUVArray(0, 1, [new(5, 5), new(1, 0)], 2);
        Assert.Equal(1, material.UVSetIndex[1]);
        Assert.Equal(new Vector2(5, 5), material.UVArrays[1]![0]);
    }

    [Fact]
    public void ANinthSetChangesNothing()
    {
        var material = new EnbMaterialDescription();
        for (int i = 0; i < 8; i++) material.InstallUVArray(i / 2, i % 2, [new(i, 0)], 1);
        var before = material.UVArrays.ToArray();
        int stage = material.UVSetIndex[0];
        material.InstallUVArray(0, 0, [new(99, 0)], 1);
        Assert.Equal(before, material.UVArrays);
        Assert.Equal(stage, material.UVSetIndex[0]);
    }

    [Fact]
    public void ReadTexCoordsFlipsVAndInstallsIntoTheDefaultMaterial()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 2, 1);
        model.AlternateMaterial = new EnbMaterialDescription();
        model.CurrentMaterial = model.AlternateMaterial;
        var payload = new byte[16];
        float[] values = [0.25f, 0.25f, 1, 0];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(i * 4), values[i]);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x05, payload)));
        Assert.True(loader.OpenChunk());
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, model.ReadTexCoords(loader, ref context));
        Assert.Equal([new Vector2(0.25f, 0.75f), new Vector2(1, 1)], context.UVBuffer.Items());
        Assert.Equal(new Vector2(0.25f, 0.75f), model.DefaultMaterial.UVArrays[0]![0]);
        Assert.Equal(0, model.DefaultMaterial.UVSetIndex[0]);
        Assert.True(model.AlternateMaterial.UVArrays[0].IsNull);
    }

    [Fact]
    public void ReadMaterialInfoSetsTheCurrentPassCount()
    {
        var model = new EnbMeshModelClass();
        var payload = new byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(i * 4), i + 2);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x28, payload)));
        Assert.True(loader.OpenChunk());
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, model.ReadMaterialInfo(loader, ref context));
        Assert.Equal((2, 3, 4, 5), (context.PassCount, context.VertexMaterialCount, context.ShaderCount, context.TextureCount));
        Assert.Equal(2, model.CurrentMaterial.PassCount);
    }
}
