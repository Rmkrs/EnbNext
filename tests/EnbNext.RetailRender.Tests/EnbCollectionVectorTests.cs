using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The collection's, the aggregate's and the snap points' vectors (00B136C8, 00B136E0, 00AEA478,
/// 00B13FA4, 00B13730).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCollectionVectorTests
{
    private static EnbCollectionClass Collection(int members)
    {
        var c = new EnbCollectionClass();
        for (int i = 0; i < members; i++) Assert.Equal(1, c.AddSubObject(new EnbCollectionClass()));
        return c;
    }

    private static EnbChunkLoadClass Open(byte[] chunk)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(chunk));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void AMemberTheCollectionCannotTakeGivesZero()
    {
        var c = Collection(10);
        Assert.Equal(10, c.SubObjects.VectorMax);
        c.SubObjects.GrowthStep = 0;
        var refused = new EnbCollectionClass();
        Assert.Equal(0, c.AddSubObject(refused));
        Assert.Equal(10, c.GetNumSubObjects());
        Assert.Same(c, refused.GetContainer());
    }

    [Fact]
    public void RemovingAMemberMovesTheOthersDownAndLeavesTheLastSlot()
    {
        var c = Collection(3);
        EnbRenderObjClass a = c.SubObjects[0]!, b = c.SubObjects[1]!, d = c.SubObjects[2]!;
        Assert.Equal(1, c.RemoveSubObject(a));
        Assert.Equal(2, c.GetNumSubObjects());
        Assert.Equal([b, d, d], c.SubObjects.Vector![..3]);
        Assert.Equal(0, c.RemoveSubObject(a));
    }

    [Fact]
    public void ACopyTakesTheMemberCountAndThePlaceholdersWholeBlock()
    {
        var c = Collection(3);
        for (int i = 0; i < 2; i++) c.Placeholders.Add(new EnbCollectionPlaceholder { Name = "P" + i });
        c.Placeholders.DeleteAt(0);
        c.Placeholders.GrowthStep = 7;
        var k = (EnbCollectionClass)c.Clone();
        Assert.Equal((3, 3), (k.SubObjects.Count, k.SubObjects.VectorMax));
        Assert.Equal((1, 10, 7), (k.Placeholders.Count, k.Placeholders.VectorMax, k.Placeholders.GrowthStep));
        Assert.Equal("P1", k.Placeholders[0].Name);
        // The spare slot is copied too.
        Assert.Equal("P1", k.Placeholders[1].Name);
        Assert.Equal("", k.Placeholders[2].Name);
        Assert.Equal((2, 10), (k.AddSubObject(new EnbCollectionClass()) + 1, k.SubObjects.VectorMax - 3));
    }

    [Fact]
    public void TheDefinitionsNamesAreSizedByTheHeadersCount()
    {
        var header = new byte[0x20];
        "C"u8.CopyTo(header.AsSpan(4));
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0x14), 2);
        byte[] name = ByteFile.Chunk(0x422, "A\0"u8.ToArray());
        var def = new EnbCollectionDefinition();
        Assert.Equal(0, def.Load(new EnbChunkLoadClass(new ByteFile([.. ByteFile.Chunk(0x421, header), .. name, .. name, .. name]))));
        Assert.Equal((3, 12), (def.ObjectNames.Count, def.ObjectNames.VectorMax));
    }

    [Fact]
    public void TheSnapPointsAreSizedToTheChunkAndKeepTheRead()
    {
        var points = new EnbSnapPointsClass();
        Assert.Equal(0, points.Load(Open(ByteFile.Chunk(0x440, new byte[36]))));
        Assert.Equal((3, 3), (points.Points.Count, points.Points.VectorMax));
        // A second read cuts the vector to its own count first, then adds behind the points that stayed.
        Assert.Equal(0, points.Load(Open(ByteFile.Chunk(0x440, new byte[24]))));
        Assert.Equal((4, 12), (points.Points.Count, points.Points.VectorMax));
    }

    [Fact]
    public void TheAggregatesSubObjectsGrowByTheStep()
    {
        var info = new byte[0x24 + 11 * 0x40];
        "BASE"u8.CopyTo(info);
        info[0x20] = 11;
        var def = new EnbAggregateDefinition();
        Assert.Equal(0, def.Load(new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x602, info)))));
        Assert.Equal((11, 20), (def.Subobjects.Count, def.Subobjects.VectorMax));
    }
}
