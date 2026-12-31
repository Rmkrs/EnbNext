using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

// New meshes take ids from the static EnbMeshClass.NextUniqueId (these loads read no triangles).
[Collection("RetailRenderStatics")]
public sealed class EnbMeshLoadW3DTests
{
    [Fact]
    public void AFirstChunkOtherThanTheHeaderReturnsTwoAndNoModel()
    {
        var mesh = new EnbMeshClass();
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x02, 1, 2, 3, 4)));
        Assert.Equal(2, mesh.LoadW3D(loader));
        Assert.Null(mesh.Model);
    }

    [Fact]
    public void AHeaderOnlyFileLoads()
    {
        var header = new byte[0x74];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x40002);
        header[8] = (byte)'M';
        var mesh = new EnbMeshClass();
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x1F, header)));
        Assert.Equal(0, mesh.LoadW3D(loader));
        Assert.NotNull(mesh.Model);
        Assert.Equal("M", mesh.Model!.Name);
    }

    [Theory]
    [InlineData(0u, false)]
    [InlineData(0x1000u, true)]
    public void AMeshWithAVertexMaterialLoads(uint attributes, bool hidden)
    {
        var mesh = new EnbMeshClass();
        var loader = new EnbChunkLoadClass(new ByteFile([.. EnbMeshModelLoadW3DTests.MaterialMesh(attributes).SelectMany(c => c)]));
        Assert.Equal(0, mesh.LoadW3D(loader));
        Assert.NotNull(mesh.Model);
        Assert.Equal(1u, (uint)mesh.Bits & 0xFF);
        Assert.Equal(hidden, ((uint)mesh.Bits & 0x200) == 0);
        Assert.False(mesh.IsTranslucent());
    }
}
