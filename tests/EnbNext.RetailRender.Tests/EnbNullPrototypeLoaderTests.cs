using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>The null-object loader 00C011DC: Chunk_Type 00941310, Load 009416A0, the prototype slots 009415C0 /
/// 009415D0 / 009415E0, and Register_Prototype_Loader 0091EC00.</summary>
public sealed class EnbNullPrototypeLoaderTests
{
    private static byte[] NullBytes(string name, uint attributes)
    {
        var b = new byte[0x30];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x10000);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), attributes);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 0x10);
        return b;
    }

    private static EnbChunkLoadClass Open(byte[] chunk)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(chunk));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void TheLoaderTakesChunk0x750AfterTheAggregateLoader()
    {
        Assert.Equal(0x750u, EnbNullPrototypeLoader.Instance.ChunkType());
        var loaders = new EnbW3DAssetManager().PrototypeLoaders;
        Assert.Same(EnbNullPrototypeLoader.Instance, loaders[6]);
        Assert.Same(EnbAggregatePrototypeLoader.Instance, loaders[5]);
    }

    [Fact]
    public void ANullObjectLoadsAndCreatesANullRenderObject()
    {
        var prototype = Assert.IsType<EnbNullPrototype>(EnbNullPrototypeLoader.Instance.Load(Open(ByteFile.Chunk(0x750, NullBytes("SHIP.FX01", 3)))));
        Assert.Equal("SHIP.FX01", prototype.GetName());
        Assert.Equal(0x16, prototype.GetClassId());
        var obj = Assert.IsType<EnbNullRenderObjClass>(prototype.Create());
        Assert.Equal("SHIP.FX01", obj.GetName());
        Assert.Equal(0x16, obj.GetClassId());
        Assert.NotSame(obj, prototype.Create());
        // A short chunk: the unread bytes stay 0 here (retail's stack buffer keeps what it had).
        var shortOne = Assert.IsType<EnbNullPrototype>(EnbNullPrototypeLoader.Instance.Load(Open(ByteFile.Chunk(0x750, new byte[4]))));
        Assert.Equal("", shortOne.GetName());
    }

    [Fact]
    public void TheManagerLoadsA0x750Chunk()
    {
        var manager = new EnbW3DAssetManager();
        Assert.True(manager.LoadPrototype(Open(ByteFile.Chunk(0x750, NullBytes("DUMMY", 0)))));
        Assert.IsType<EnbNullPrototype>(manager.FindPrototype("DUMMY"));
        // 0x500 / 0x741 / 0x742 have no loader in 0091C2C0's list: Load_Prototype gives false.
        Assert.False(manager.LoadPrototype(Open(ByteFile.Chunk(0x500, new byte[8]))));
        Assert.False(manager.LoadPrototype(Open(ByteFile.Chunk(0x741, new byte[8]))));
        Assert.False(manager.LoadPrototype(Open(ByteFile.Chunk(0x742, new byte[8]))));
    }

    [Fact]
    public void RegisterPrototypeLoaderAppends()
    {
        var manager = new EnbW3DAssetManager();
        int count = manager.PrototypeLoaders.Count;
        manager.RegisterPrototypeLoader(EnbNullPrototypeLoader.Instance);
        Assert.Equal(count + 1, manager.PrototypeLoaders.Count);
        Assert.Same(EnbNullPrototypeLoader.Instance, manager.PrototypeLoaders[^1]);
    }
}
