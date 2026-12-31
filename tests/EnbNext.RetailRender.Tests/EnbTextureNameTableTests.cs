namespace EnbNext.RetailRender.Tests;

public sealed class EnbTextureNameTableTests
{
    private static EnbW3DAssetManager Manager() => new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    [Fact]
    public void TheHash()
    {
        Assert.Equal(0u, EnbW3DAssetManager.TextureNameHash(""));
        Assert.Equal(98u + 97u * 38u, EnbW3DAssetManager.TextureNameHash("ab"));
        uint v = 0x64636261;
        Assert.Equal((v >> 5) + (v >> 10) + v + (v >> 20), EnbW3DAssetManager.TextureNameHash("abcdefgh"));
        Assert.Equal(EnbW3DAssetManager.TextureNameHash("xyzabcdefgh"), EnbW3DAssetManager.TextureNameHash("abcabcdefgh"));
    }

    [Fact]
    public void TheNameIsLoweredAndANewTextureHasTwoReferences()
    {
        var texture = Manager().GetTexture("Wood.TGA", 0, 0, false)!;
        Assert.Equal("wood.tga", texture.Name);
        Assert.Equal(2, texture.RefCount);
    }

    [Fact]
    public unsafe void NullOrEmptyMakesNothing()
    {
        var manager = Manager();
        Assert.Null(manager.GetTexture(null, 0, 0, false));
        Assert.Null(manager.GetTexture("", 0, 0, false));
        Assert.Empty(manager.Textures());
        Assert.True(manager.TextureTable.Buckets == null);
    }

    [Fact]
    public unsafe void TheTableGrowsFromFourToEight()
    {
        var manager = Manager();
        Assert.Equal((0, -1), (manager.TextureTable.Capacity, manager.TextureTable.FreeHead));
        string[] names = ["a.tga", "b.tga", "c.tga", "d.tga", "longname.tga"];
        var made = new List<EnbTextureClass>();
        for (int i = 0; i < 4; i++) made.Add(manager.GetTexture(names[i], 0, 0, false)!);
        Assert.Equal((4, -1), (manager.TextureTable.Capacity, manager.TextureTable.FreeHead));
        made.Add(manager.GetTexture(names[4], 0, 0, false)!);
        Assert.Equal((8, 5), (manager.TextureTable.Capacity, manager.TextureTable.FreeHead));
        for (int i = 0; i < 5; i++) Assert.Same(made[i], manager.GetTexture(names[i].ToUpperInvariant(), 0, 0, false));
        Assert.Equal(5, manager.Textures().Count());
        var entries = manager.TextureTable.Entries;
        Assert.Equal([6, 7, -1], new[] { entries[5].Next, entries[6].Next, entries[7].Next });
    }
}
