using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>One snap-point vector (vtable 00B13730, Load 009C64C0) for both 0x440 readers.</summary>
public sealed class EnbSnapPointMergeTests
{
    private static byte[] Points(params float[] xyz)
    {
        var b = new byte[xyz.Length * 4];
        for (int i = 0; i < xyz.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 4), xyz[i]);
        return ByteFile.Chunk(0x440, b);
    }

    private static EnbChunkLoadClass Loader(byte[] bytes) => new(new ByteFile(bytes));

    private static EnbSnapPointsClass FromHModel()
    {
        var header = new byte[0x28];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x30000);
        "H"u8.CopyTo(header.AsSpan(4));
        var def = new EnbHModelDefinition();
        Assert.Equal(0, def.LoadW3D(Loader([.. ByteFile.Chunk(0x301, header), .. Points(1, 2, 3, 4, 5, 6)])));
        return def.SnapPoints!;
    }

    private static EnbSnapPointsClass FromCollection()
    {
        var header = new byte[0x20];
        "C"u8.CopyTo(header.AsSpan(4));
        var def = new EnbCollectionDefinition();
        Assert.Equal(0, def.Load(Loader([.. ByteFile.Chunk(0x421, header), .. Points(1, 2, 3, 4, 5, 6)])));
        return def.SnapPoints!;
    }

    [Fact]
    public void BothLoadersGiveTheSameClass()
    {
        var a = FromHModel();
        var b = FromCollection();
        Assert.IsType<EnbSnapPointsClass>(a);
        Assert.IsType<EnbSnapPointsClass>(b);
        Assert.Equal(a.Points.Items(), b.Points.Items());
        Assert.Equal([new Vector3(1, 2, 3), new Vector3(4, 5, 6)], a.Points.Items());
        Assert.Equal(1, a.RefCount);
    }

    [Fact]
    public void AShortPointEndsTheReadWithTwo()
    {
        var points = new EnbSnapPointsClass();
        var loader = Loader([.. ByteFile.Chunk(0x440, new byte[12]), .. new byte[0]]);
        Assert.True(loader.OpenChunk());
        Assert.Equal(0, points.Load(loader));
        Assert.Single(points.Points.Items());
    }

    [Fact]
    public void TheHLodSlotsReadTheSnapPoints()
    {
        var def = new EnbHLodDefinition { Name = "X", HTreeName = "", LodCount = 1, Levels = [new EnbHLodDefinitionLevel()] };
        var hlod = new EnbHLodClass(def, new EnbW3DAssetManager());
        Assert.Equal(0, hlod.GetNumSnapPoints());
        var p = new Vector3(9, 9, 9);
        hlod.GetSnapPoint(0, ref p);
        Assert.Equal(Vector3.Zero, p);
        hlod.SnapPoints = FromHModel();
        Assert.Equal(2, hlod.GetNumSnapPoints());
        hlod.GetSnapPoint(1, ref p);
        Assert.Equal(new Vector3(4, 5, 6), p);
    }

    [Fact]
    public void TheCollectionSlotsReadTheSnapPoints()
    {
        var def = new EnbCollectionDefinition { Name = "C", SnapPoints = FromCollection() };
        var c = new EnbCollectionClass(def, new EnbW3DAssetManager());
        Assert.Same(def.SnapPoints, c.SnapPoints);
        Assert.Equal(2, c.GetSnapPointCount());
        var p = Vector3.Zero;
        c.GetSnapPoint(0, ref p);
        Assert.Equal(new Vector3(1, 2, 3), p);
    }
}
