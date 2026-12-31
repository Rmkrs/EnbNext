namespace EnbNext.RetailRender.Tests;

// The mesh load takes ids from the static EnbMeshClass.NextUniqueId.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshLoaderTests
{
    private static EnbChunkLoadClass MeshWithoutHeader()
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0, ByteFile.Chunk(0x02, 1, 2, 3, 4))));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void TheChunkTypeIsTheMeshChunk() => Assert.Equal(0u, new EnbMeshLoader().ChunkType());

    [Fact]
    public void ANewAssetManagerStartsWithTheMeshLoader()
    {
        var manager = new EnbW3DAssetManager();
        Assert.IsType<EnbMeshLoader>(manager.PrototypeLoaders[0]);
        Assert.IsType<EnbHModelPrototypeLoader>(manager.PrototypeLoaders[1]);
        Assert.IsType<EnbCollectionPrototypeLoader>(manager.PrototypeLoaders[2]);
        Assert.IsType<EnbBoxPrototypeLoader>(manager.PrototypeLoaders[3]);
        Assert.IsType<EnbHLodLoader>(manager.PrototypeLoaders[4]);
    }

    [Fact]
    public void AMeshWithoutAHeaderLoadsNothingButTakesAnId()
    {
        int before = EnbMeshClass.NextUniqueId;
        Assert.Null(new EnbMeshLoader().Load(MeshWithoutHeader()));
        Assert.Equal(before + 1, EnbMeshClass.NextUniqueId);
    }

    [Fact]
    public void LoadPrototypeOfSuchAChunkAddsNothing()
    {
        var manager = new EnbW3DAssetManager();
        Assert.False(manager.LoadPrototype(MeshWithoutHeader()));
        Assert.Empty(manager.Prototypes.Items());
    }
}
