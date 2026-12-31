namespace EnbNext.RetailRender.Tests;

/// <summary>TextureClass +0x3C (the full path): written only by 0094B3D0's second argument; the readers take +0x3C, or
/// +0x38 when its first character is the empty string's.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbTextureFullPathTests
{
    private static EnbDX8Wrapper Dx8() => new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    [Fact]
    public void TheConstructorKeepsTheFullPathAndTheReadersPreferIt()
    {
        var dx8 = Dx8();
        var plain = new EnbTextureClass(dx8, "fx_glow.tga", 0, 0, false);
        Assert.Equal("", plain.FullPath);
        Assert.Equal("fx_glow.tga", plain.PathName);

        var full = new EnbTextureClass(dx8, "fx_glow.tga", 0, 0, false, @"C:\EnB\Data\fx_glow.tga");
        Assert.Equal("fx_glow.tga", full.Name);
        Assert.Equal(@"C:\EnB\Data\fx_glow.tga", full.FullPath);
        Assert.Equal(@"C:\EnB\Data\fx_glow.tga", full.PathName);

        // The empty test compares only the first character with the empty string's (NUL).
        var nul = new EnbTextureClass(dx8, "a.tga", 0, 0, false, "\0rest");
        Assert.Equal("a.tga", nul.PathName);
    }

    [Fact]
    public void GetTextureLeavesTheFullPathEmpty()
    {
        var manager = new EnbW3DAssetManager { Dx8 = Dx8() };
        var texture = manager.GetTexture("Ship.TGA", 0, 0, false)!;
        Assert.Equal("ship.tga", texture.Name);
        Assert.Equal("", texture.FullPath);
        Assert.Equal("ship.tga", texture.PathName);
    }
}
