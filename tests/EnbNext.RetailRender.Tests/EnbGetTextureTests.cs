namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbGetTextureTests
{
    private static EnbW3DAssetManager Manager() => new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    [Fact]
    public void OneTexturePerLoweredName()
    {
        var manager = Manager();
        var first = manager.GetTexture("Wood.TGA", 0, 0, false)!;
        var second = manager.GetTexture("wood.tga", 0, 0, false);
        Assert.Same(first, second);
        Assert.Equal(3, first.RefCount);
        Assert.Equal(first.Serial, second!.Serial);
        Assert.Equal("wood.tga", first.Name);
        Assert.NotSame(first, manager.GetTexture("stone.tga", 0, 0, false));
        Assert.Equal(2, manager.Textures().Count());
    }

    [Fact]
    public void Format11HasOneMip()
    {
        var manager = Manager();
        manager.Dx8!.Caps!.TextureFormats[0x11] = true;
        var texture = manager.GetTexture("a.tga", 0, 0x11, false)!;
        Assert.Equal((1, 0x11, 0), (texture.MipLevels, texture.Format, texture.MipFilter));
    }

    [Fact]
    public void NoWrapperFaults()
    {
        uint temporary = EnbNext.RetailMath.EnbStringClass.TemporaryMask;
        Assert.ThrowsAny<Exception>(() => new EnbW3DAssetManager().GetTexture("a.tga", 0, 0, false)); // 0091DE00 reads the wrapper blind
        // Retail ends there; the name it had copied stays behind.
        EnbNext.RetailMath.EnbStringClass.TemporaryMask = temporary;
    }
}
