namespace EnbNext.RetailRender.Tests;

/// <summary>A factory of named byte files that records what it is asked for and given back.</summary>
internal sealed class TestFileFactory : IEnbFileFactory
{
    public readonly Dictionary<string, ByteFile> Files = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Asked = [];
    public int Returned;
    public IEnbFileClass? GetFile(string name) { Asked.Add(name); return Files.GetValueOrDefault(name); }
    public void ReturnFile(IEnbFileClass file) => Returned++;
}

public sealed class EnbLoad3DAssetsTests
{
    private static (EnbW3DAssetManager Manager, TestFileFactory Factory) Manager()
    {
        var factory = new TestFileFactory();
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.PrototypeLoaders.Add(new NameLoader(7));
        return (manager, factory);
    }

    [Fact]
    public void LoadsEveryPrototypeChunk()
    {
        var (manager, factory) = Manager();
        var file = new ByteFile([.. NameLoader.Chunk(7, "A"), .. NameLoader.Chunk(9, "SKIP"), .. NameLoader.Chunk(7, "B")]);
        factory.Files["a.w3d"] = file;
        Assert.True(manager.Load3DAssets("a.w3d"));
        Assert.NotNull(manager.FindPrototype("A")); Assert.NotNull(manager.FindPrototype("B"));
        Assert.Equal(2, manager.Prototypes.Count);
        Assert.Equal(1, file.Closes); Assert.Equal(1, factory.Returned);
    }

    [Fact]
    public void MissingUnavailableOrUnopenableFilesLoadNothing()
    {
        var (manager, factory) = Manager();
        Assert.False(manager.Load3DAssets("none.w3d"));
        Assert.Equal(0, factory.Returned);
        factory.Files["gone.w3d"] = new ByteFile(NameLoader.Chunk(7, "A")) { Available = false };
        Assert.False(manager.Load3DAssets("gone.w3d"));
        Assert.Equal(1, factory.Returned);
        var shut = new ByteFile(NameLoader.Chunk(7, "A")) { OpenResult = 0 };
        factory.Files["shut.w3d"] = shut;
        Assert.False(manager.Load3DAssets("shut.w3d"));
        Assert.Equal(0, shut.Closes);
        Assert.Empty(manager.Prototypes.Items());
    }

    [Fact]
    public void AMorphChunkGoesToTheAnimationManager()
    {
        var (manager, factory) = Manager();
        var header = new byte[0x30];
        System.Text.Encoding.ASCII.GetBytes("NOTREE").CopyTo(header, 0x14);
        factory.Files["t.w3d"] = new ByteFile(ByteFile.Container(0x2C0, ByteFile.Chunk(0x2C1, header)));
        Assert.True(manager.Load3DAssets("t.w3d"));
        Assert.Empty(manager.Prototypes.Items());
        Assert.All(manager.HAnims.Animations.Buckets, Assert.Null);
    }
}
