namespace EnbNext.RetailRender.Tests;

/// <summary>The asset manager's two vectors as 0091C2C0 makes them, and the dependency name vector.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAssetManagerVectorTests
{
    private sealed class Prototype(string name) : EnbPrototypeClass
    {
        public int Destroyed;
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => null!;
        public override void Destroy() => Destroyed++;
    }

    private sealed class Loader(uint id, EnbPrototypeClass prototype) : IEnbPrototypeLoader
    {
        public uint ChunkType() => id;
        public EnbPrototypeClass? Load(EnbChunkLoadClass loader) => prototype;
    }

    [Fact]
    public void TheConstructorSizesBothVectors()
    {
        var assets = new EnbW3DAssetManager();
        Assert.Equal((8, 0x20, 0x10), (assets.PrototypeLoaders.Count, assets.PrototypeLoaders.VectorMax, assets.PrototypeLoaders.GrowthStep));
        Assert.Equal((0, 0x100, 0x20), (assets.Prototypes.Count, assets.Prototypes.VectorMax, assets.Prototypes.GrowthStep));
    }

    [Fact]
    public void ThePrototypesGrowByTheirStep()
    {
        var assets = new EnbW3DAssetManager();
        for (int i = 0; i < 0x101; i++) assets.AddPrototype(new Prototype("P" + i));
        Assert.Equal((0x101, 0x120), (assets.Prototypes.Count, assets.Prototypes.VectorMax));
    }

    [Fact]
    public void ALoaderTheVectorCannotTakeIsNotRegistered()
    {
        var assets = new EnbW3DAssetManager();
        while (assets.PrototypeLoaders.Count < 0x20) assets.RegisterPrototypeLoader(null);
        assets.PrototypeLoaders.GrowthStep = 0;
        assets.RegisterPrototypeLoader(EnbRingPrototypeLoader.Instance);
        Assert.Equal(0x20, assets.PrototypeLoaders.Count);
    }

    [Fact]
    public void RemovingAPrototypeKeepsTheOrder()
    {
        var assets = new EnbW3DAssetManager();
        Prototype a = new("A"), b = new("B"), d = new("D");
        foreach (var p in new[] { a, b, d }) assets.AddPrototype(p);
        assets.UnlinkPrototype(a);
        Assert.Equal(2, assets.Prototypes.Count);
        Assert.Same(b, assets.Prototypes[0]);
        Assert.Same(d, assets.Prototypes[1]);
        Assert.Null(assets.Prototypes[2]); // retail leaves the pointer; nothing reads it
        assets.FreeAssets();
        Assert.Equal((0, 0x100), (assets.Prototypes.Count, assets.Prototypes.VectorMax));
        Assert.Equal((0, 1, 1), (a.Destroyed, b.Destroyed, d.Destroyed));
    }

    [Fact]
    public void ASecondPrototypeOfANameIsDestroyed()
    {
        var assets = new EnbW3DAssetManager();
        assets.AddPrototype(new Prototype("A"));
        var second = new Prototype("a");
        assets.RegisterPrototypeLoader(new Loader(0x12345, second));
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x12345, new byte[4])));
        Assert.True(loader.OpenChunk());
        Assert.False(assets.LoadPrototype(loader));
        Assert.Equal((1, 1), (assets.Prototypes.Count, second.Destroyed));
    }
}
