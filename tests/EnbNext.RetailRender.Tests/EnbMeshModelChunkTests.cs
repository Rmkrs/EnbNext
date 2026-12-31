using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// ReadTriangles writes the static triangle plane scratch.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshModelChunkTests
{
    private static EnbChunkLoadClass Open(uint id, byte[] payload)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(id, payload)));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    private static EnbMeshModelClass Model(int polygons, int vertices)
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(polygons, vertices, 1);
        return model;
    }

    private static byte[] Floats(params float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    [Fact]
    public void VerticesAndNormalsLandInOrder()
    {
        var model = Model(1, 2);
        Assert.Equal(0, model.ReadVertices(Open(0x02, Floats(1, 2, 3, 4, 5, 6))));
        Assert.Equal([new Vector3(1, 2, 3), new Vector3(4, 5, 6)], model.Positions.ToArray());
        Assert.Equal(0, model.ReadNormals(Open(0x03, Floats(0, 0, 1, 0, 1, 0))));
        Assert.Equal([new Vector3(0, 0, 1), new Vector3(0, 1, 0)], model.Normals.ToArray());
    }

    [Fact]
    public void TrianglesGiveIndicesSurfaceAndPlaneAndTheScratchNeverShrinks()
    {
        EnbTrianglePlanes.Free();
        var model = Model(2, 3);
        model.Bits |= (EnbMeshModelBits)0x2;
        byte[] tris = [.. Words(0x10000, 1, 0x20002, 7), .. Floats(0, 0, 1, 2.5f), .. Words(2, 1, 0, 0x103), .. Floats(1, 0, 0, -1)];
        Assert.Equal(0, model.ReadTriangles(Open(0x20, tris)));
        Assert.Equal(new ushort[] { 0, 1, 2, 2, 1, 0 }, model.PolygonIndices.ToArray());
        Assert.Equal(new byte[] { 7, 3 }, model.PolygonSurfaceTypes.ToArray());
        Assert.Equal(0u, (uint)model.Bits & 0x2);
        var scratch = EnbTrianglePlanes.All;
        Assert.Equal(2, scratch.Length);
        Assert.Equal(new Vector4(0, 0, 1, -2.5f), scratch[0]);
        Assert.Equal(new Vector4(1, 0, 0, 1), scratch[1]);
        var small = Model(1, 3);
        Assert.Equal(0, small.ReadTriangles(Open(0x20, [.. Words(0, 1, 2, 0), .. Floats(0, 1, 0, 0)])));
        Assert.True(scratch == EnbTrianglePlanes.All);
    }

    [Fact]
    public void UserTextIsReadOnce()
    {
        var model = Model(1, 3);
        Assert.Equal(0, model.ReadUserText(Open(0x0C, [65, 66, 0])));
        Assert.Equal(new byte[] { 65, 66, 0 }, model.UserText);
        Assert.Equal(0, model.ReadUserText(Open(0x0C, [67])));
        Assert.Equal(new byte[] { 65, 66, 0 }, model.UserText);
    }

    [Fact]
    public void InfluencesKeepTheFirstUshortAndSetSkin()
    {
        var model = Model(1, 2);
        Assert.Equal(0, model.ReadVertexInfluences(Open(0x0E, Words(0x50003, 9, 0x4, 9))));
        Assert.Equal(new ushort[] { 3, 4 }, model.VertexInfluences.ToArray());
        Assert.True((model.Bits & EnbMeshModelBits.Skin) != 0);
    }

    [Fact]
    public void ShadeIndicesAreOneWordAVertex()
    {
        // Enough vertices for a number that needs more than a ushort.
        var model = Model(1, 0x10001);
        var words = new uint[0x10001];
        (words[0], words[1], words[^1]) = (5, 0x10000, 7);
        Assert.Equal(0, model.ReadShadeIndices(Open(0x22, Words(words))));
        Assert.Equal(words, model.ShadeIndices.ToArray());
        words[1]++;
        Assert.Throws<InvalidDataException>(() => model.ReadShadeIndices(Open(0x22, Words(words))));
    }

    [Fact]
    public void AChunkOneVertexShortReturnsTwo()
    {
        var model = Model(1, 2);
        Assert.Equal(2, model.ReadVertices(Open(0x02, Floats(1, 2, 3))));
        Assert.Equal(new Vector3(1, 2, 3), model.Positions![0]);
    }
}
