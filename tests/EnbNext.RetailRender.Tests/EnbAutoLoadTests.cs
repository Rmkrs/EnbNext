namespace EnbNext.RetailRender.Tests;

// "NULL" uses the static built-in prototype, which the asset manager tests swap.
[Collection("RetailRenderStatics")]
public sealed class EnbAutoLoadTests
{
    private static (EnbW3DAssetManager Manager, TestFileFactory Factory) Manager(bool autoLoad)
    {
        var factory = new TestFileFactory();
        var manager = new EnbW3DAssetManager { FileFactory = factory, AutoLoad = autoLoad };
        manager.PrototypeLoaders.Add(new NameLoader(7));
        return (manager, factory);
    }

    [Fact]
    public void WithoutAutoLoadAMissingNameIsNull()
    {
        var (manager, factory) = Manager(false);
        Assert.Null(manager.CreateRenderObj("box"));
        Assert.Empty(factory.Asked);
    }

    [Fact]
    public void AutoLoadReadsTheNamesFile()
    {
        var (manager, factory) = Manager(true);
        factory.Files["box.w3d"] = new ByteFile(NameLoader.Chunk(7, "box"));
        Assert.NotNull(manager.CreateRenderObj("box"));
        Assert.Equal(["box.w3d"], factory.Asked);
        Assert.NotNull(manager.CreateRenderObj("box"));
        Assert.Equal(["box.w3d"], factory.Asked);
    }

    [Fact]
    public void TheFileIsTheTextBeforeTheFirstDot()
    {
        var (manager, factory) = Manager(true);
        factory.Files["BOX.w3d"] = new ByteFile(NameLoader.Chunk(7, "BOX.MESH"));
        Assert.NotNull(manager.CreateRenderObj("BOX.MESH"));
        Assert.Equal(["BOX.w3d"], factory.Asked);
        manager.CreateRenderObj("a.b.c");
        Assert.Equal("a.w3d", factory.Asked[1]);
    }

    [Fact]
    public void AMissingFileIsTriedOneFolderUp()
    {
        var (manager, factory) = Manager(true);
        Assert.Null(manager.CreateRenderObj("x"));
        Assert.Equal(["x.w3d", "..\\x.w3d"], factory.Asked);
    }

    [Fact]
    public void NullNeverLoads()
    {
        var (manager, factory) = Manager(true);
        manager.CreateRenderObj("NULL");
        Assert.Empty(factory.Asked);
    }
}
