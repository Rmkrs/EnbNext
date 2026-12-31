using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The collection loader 00C0B74C: Chunk_Type 00990220, Load 00991F50 over 00991AB0 and 009C64C0, the
/// prototype slots 00992050 / 00992060 / 00992070 / 009920A0.</summary>
public sealed class EnbCollectionLoaderTests
{
    private static byte[] Header(string name, int count, int size = 0x20)
    {
        var b = new byte[size];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x10000);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 4);
        if (size >= 0x18) BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(0x14), (uint)count);
        return ByteFile.Chunk(0x421, b);
    }

    private static byte[] ObjectName(string name) => ByteFile.Chunk(0x422, Encoding.ASCII.GetBytes(name + "\0"));

    private static byte[] Placeholder(string name, float[] t)
    {
        var b = new byte[0x38 + name.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 7);
        for (int i = 0; i < 12; i++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4 + i * 4), t[i]);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x34), name.Length);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 0x38);
        return ByteFile.Chunk(0x423, b);
    }

    private static byte[] SnapPoints(params Vector3[] points)
    {
        var b = new byte[points.Length * 12];
        for (int i = 0; i < points.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 12), points[i].X);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 12 + 4), points[i].Y);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 12 + 8), points[i].Z);
        }
        return ByteFile.Chunk(0x440, b);
    }

    private static EnbPrototypeClass? Load(params byte[][] parts)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x420, [.. parts.SelectMany(p => p)])));
        Assert.True(loader.OpenChunk());
        return EnbCollectionPrototypeLoader.Instance.Load(loader);
    }

    [Fact]
    public void TheLoaderTakesChunk0x420()
    {
        Assert.Equal(0x420u, EnbCollectionPrototypeLoader.Instance.ChunkType());
    }

    [Fact]
    public void TheDefinitionReadsNamesPlaceholdersAndSnapPoints()
    {
        float[] t = [1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f, 11f, 12f];
        var p = Assert.IsType<EnbCollectionPrototype>(Load(
            Header("STATION", 2),
            ObjectName("STATION.HULL"),
            ByteFile.Chunk(0x499, [1, 2, 3]),
            ObjectName("STATION.DOCK"),
            Placeholder("LIGHT01", t),
            SnapPoints(new Vector3(1f, 2f, 3f), new Vector3(-1f, 0f, 0.5f))));
        Assert.Equal("STATION", p.GetName());
        Assert.Equal(0x17, p.GetClassId());
        var def = p.Definition;
        Assert.Equal(["STATION.HULL", "STATION.DOCK"], def.ObjectNames.Items());
        var ph = Assert.Single(def.Placeholders.Items());
        Assert.Equal("LIGHT01", ph.Name);
        // The file's float[4][3] goes in as the rows (t[0][r], t[1][r], t[2][r], t[3][r]).
        var m = ph.Transform;
        Assert.Equal([1f, 4f, 7f, 10f, 2f, 5f, 8f, 11f, 3f, 6f, 9f, 12f],
            [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34]);
        Assert.Equal([new Vector3(1f, 2f, 3f), new Vector3(-1f, 0f, 0.5f)], def.SnapPoints!.Points.Items());
        Assert.Equal(1, def.SnapPoints.RefCount);
    }

    [Fact]
    public void ANameOfSixteenBytesStopsAtTheField()
    {
        var p = Assert.IsType<EnbCollectionPrototype>(Load(Header("ABCDEFGHIJKLMNOPQRS", 0)));
        Assert.Equal("ABCDEFGHIJKLMNOP", p.GetName());
        Assert.Empty(p.Definition.ObjectNames.Items());
        Assert.Null(p.Definition.SnapPoints);
    }

    [Fact]
    public void ABadHeaderLoadsNothing()
    {
        Assert.Null(Load(Header("A", 0, 0x18)));
        Assert.Null(Load(ObjectName("A")));
    }

    [Fact]
    public void AShortSnapPointChunkKeepsThePointsBeforeIt()
    {
        var b = new byte[20];
        BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(0), 9f);
        var p = Assert.IsType<EnbCollectionPrototype>(Load(Header("S", 0), ByteFile.Chunk(0x440, b)));
        Assert.Equal([new Vector3(9f, 0f, 0f)], p.Definition.SnapPoints!.Points.Items());
    }
}

/// <summary>0091C2C0's loader list: every loader the constructor adds, in its order.</summary>
public sealed class EnbPrototypeLoaderSetTests
{
    [Fact]
    public void TheManagerHasRetailsLoadersInRetailsOrder()
    {
        IEnbPrototypeLoader[] expected =
        [
            EnbMeshLoader.Instance,                // 00C011A4
            EnbHModelPrototypeLoader.Instance,     // 00C011A8
            EnbCollectionPrototypeLoader.Instance, // 00C0B74C
            EnbBoxPrototypeLoader.Instance,        // 00C0BB44
            EnbHLodLoader.Instance,                // 00C0B748
            EnbAggregatePrototypeLoader.Instance,  // 00C0BCC4
            EnbNullPrototypeLoader.Instance,       // 00C011DC
            EnbDazzlePrototypeLoader.Instance,     // 00C07520
        ];
        Assert.Equal(expected, new EnbW3DAssetManager().PrototypeLoaders.Items());
        Assert.Equal(expected.Length, expected.Select(l => l.ChunkType()).Distinct().Count());
    }
}
