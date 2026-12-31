namespace EnbNext.RetailRender.Tests;

/// <summary>A prototype with a name only.</summary>
internal sealed class NamedPrototype(string name) : EnbPrototypeClass
{
    public override string? GetName() => name;
    public override int GetClassId() => 0;
    public override EnbRenderObjClass Create() => new TestRenderObjClass();
    public override void Destroy() { }
}

/// <summary>A loader of one chunk id: each chunk's payload is the prototype's ASCII name (empty payload: no prototype).</summary>
internal sealed class NameLoader(uint id) : IEnbPrototypeLoader
{
    public int Calls;
    public uint ChunkType() => id;
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        Calls++;
        var bytes = new byte[loader.CurChunkLength()];
        if (bytes.Length == 0 || loader.Read(bytes) != bytes.Length) return null;
        return new NamedPrototype(System.Text.Encoding.ASCII.GetString(bytes));
    }

    public static byte[] Chunk(uint id, string name) => ByteFile.Chunk(id, System.Text.Encoding.ASCII.GetBytes(name));
}

public sealed class EnbLoadPrototypeTests
{
    private static EnbChunkLoadClass Opened(byte[] bytes)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(bytes));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void AMatchingLoaderAddsItsPrototype()
    {
        var manager = new EnbW3DAssetManager();
        manager.PrototypeLoaders.Add(null);
        manager.PrototypeLoaders.Add(new NameLoader(7));
        Assert.True(manager.LoadPrototype(Opened(NameLoader.Chunk(7, "BOX"))));
        Assert.NotNull(manager.FindPrototype("box"));
        Assert.Single(manager.Prototypes.Items());
    }

    [Fact]
    public void NoMatchingLoaderAddsNothing()
    {
        var manager = new EnbW3DAssetManager();
        manager.PrototypeLoaders.Add(new NameLoader(7));
        Assert.False(manager.LoadPrototype(Opened(NameLoader.Chunk(8, "BOX"))));
        Assert.Empty(manager.Prototypes.Items());
    }

    [Fact]
    public void OnlyTheFirstMatchingLoaderIsAsked()
    {
        var manager = new EnbW3DAssetManager();
        var first = new NameLoader(7); var second = new NameLoader(7);
        manager.PrototypeLoaders.Add(first); manager.PrototypeLoaders.Add(second);
        Assert.False(manager.LoadPrototype(Opened(ByteFile.Chunk(7))));
        Assert.Equal(1, first.Calls); Assert.Equal(0, second.Calls);
    }

    [Fact]
    public void AnExistingNameIsNotAddedAgain()
    {
        var manager = new EnbW3DAssetManager();
        manager.PrototypeLoaders.Add(new NameLoader(7));
        Assert.True(manager.LoadPrototype(Opened(NameLoader.Chunk(7, "Box"))));
        Assert.False(manager.LoadPrototype(Opened(NameLoader.Chunk(7, "BOX"))));
        Assert.Single(manager.Prototypes.Items());
    }

    [Fact]
    public void NullAlwaysExists()
    {
        Assert.True(new EnbW3DAssetManager().RenderObjExists("null"));
        Assert.False(new EnbW3DAssetManager().RenderObjExists("box"));
    }
}
