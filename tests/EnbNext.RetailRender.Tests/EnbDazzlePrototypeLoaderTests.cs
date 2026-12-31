using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The dazzle prototype loader 00C07520: Chunk_Type 00969F20, Load 0096EE60 / 0096ED30 and the prototype
/// slots 0096EEE0 / 0096EEF0 / 0096ED00.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbDazzlePrototypeLoaderTests : IDisposable
{
    private readonly EnbDazzleTypeClass?[] _savedTypes = EnbDazzleTables.Types;
    private readonly uint _savedCount = EnbDazzleTables.TypeCount;

    public EnbDazzlePrototypeLoaderTests()
    {
        EnbDazzleTables.Types = [Type("DEFAULT"), null, Type("REDLIGHT"), Type("BLUE")];
        EnbDazzleTables.TypeCount = 4;
    }

    public void Dispose()
    {
        EnbDazzleTables.Types = _savedTypes;
        EnbDazzleTables.TypeCount = _savedCount;
    }

    private static EnbDazzleTypeClass Type(string name)
        => new(new EnbDazzleTypeInit { DazzleTextureName = "", HaloTextureName = "", LensflareName = "" }) { Name = name };

    private static byte[] Text(string s) => [.. Encoding.ASCII.GetBytes(s), 0];

    private static EnbChunkLoadClass Opened(byte[] bytes)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(bytes));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void TheLoaderTakesChunk0x900()
        => Assert.Equal(0x900u, EnbDazzlePrototypeLoader.Instance.ChunkType());

    [Fact]
    public void TheNameAndTheTypeIndexComeFromTheSubChunks()
    {
        var loader = Opened(ByteFile.Container(0x900,
            [.. ByteFile.Chunk(0x901, Text("LIGHT01")), .. ByteFile.Chunk(0x7777, 1, 2), .. ByteFile.Chunk(0x902, Text("BLUE"))]));
        var prototype = Assert.IsType<EnbDazzlePrototype>(EnbDazzlePrototypeLoader.Instance.Load(loader));
        Assert.Equal("LIGHT01", prototype.GetName());
        Assert.Equal(3u, prototype.Type);
        Assert.Equal(0x20, prototype.GetClassId());
        var dazzle = Assert.IsType<EnbDazzleRenderObjClass>(prototype.Create());
        Assert.Equal(3u, dazzle.Type);
    }

    [Fact]
    public void AnUnknownOrMissingTypeIsIndexZeroAndTheCompareIsExact()
    {
        var unknown = Opened(ByteFile.Container(0x900, [.. ByteFile.Chunk(0x901, Text("A")), .. ByteFile.Chunk(0x902, Text("redlight"))]));
        Assert.Equal(0u, ((EnbDazzlePrototype)EnbDazzlePrototypeLoader.Instance.Load(unknown)!).Type);
        var missing = Opened(ByteFile.Container(0x900, ByteFile.Chunk(0x901, Text("B"))));
        var prototype = (EnbDazzlePrototype)EnbDazzlePrototypeLoader.Instance.Load(missing)!;
        Assert.Equal((0u, "B"), (prototype.Type, prototype.Name));
    }

    [Fact]
    public void TheAssetManagerLoadsADazzleThroughItsLoaderList()
    {
        var manager = new EnbW3DAssetManager();
        Assert.Same(EnbDazzlePrototypeLoader.Instance, manager.PrototypeLoaders[7]);
        var loader = Opened(ByteFile.Container(0x900, [.. ByteFile.Chunk(0x901, Text("LAMP")), .. ByteFile.Chunk(0x902, Text("REDLIGHT"))]));
        Assert.True(manager.LoadPrototype(loader));
        Assert.Equal(2u, Assert.IsType<EnbDazzlePrototype>(manager.FindPrototype("LAMP")).Type);
    }
}
