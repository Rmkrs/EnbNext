using System.Buffers.Binary;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A texture has its size and its levels from its thumbnail when it is made (the end of 0094B3D0), so that the option of the texture size (00918CB0) and the reduction of large textures (00918DA0) have something to go by (0094BC20).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbTextureFromThumbnailTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-thumb-" + Guid.NewGuid().ToString("N"));
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly EnbThumbnailManager? _global = EnbThumbnailManager.Global;
    private readonly bool _onDemand = EnbThumbnailManager.MakeOnDemand;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private string Release => Path.Combine(_root, "release");

    public EnbTextureFromThumbnailTests()
    {
        Directory.CreateDirectory(Release);
        _dx8 = new(_device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048), BitDepth = 32, InGame = true };
        _dx8.Caps.TextureFormats[2] = true;
        _dx8.Caps.DeviceCaps = _dx8.Caps.DeviceCaps with { TextureCaps = 0x4000 };
        _device.CapsSource = () => _dx8.Caps.DeviceCaps;
        _dx8.MissingTexture = new RecordingDX8Device.Texture(2, 2, 1, 21);
        Start(new EnbHostTextures(null));
    }

    private void Start(EnbHostTextures textures)
    {
        var files = new EnbHostFiles(new EnbRetailFileResolver(Release, null), Path.Combine(_root, "Mine"), null, static write => write(), textures: textures);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = files };
        EnbGameFiles.Start(files);
        EnbThumbnailManager.Front = textures.Record;
        EnbThumbnailManager.Global = new EnbThumbnailManager("global.th6", "");
        EnbThumbnailManager.MakeOnDemand = true;
    }

    public void Dispose()
    {
        EnbGameFiles.StartOver();
        (EnbW3DAssetManager.Instance, EnbThumbnailManager.Global, EnbThumbnailManager.MakeOnDemand, EnbThumbnailManager.Front) = (_assets, _global, _onDemand, null);
        Directory.Delete(_root, true);
    }

    private static void Tga(string folder, string name, int width, int height)
    {
        Directory.CreateDirectory(folder);
        var b = new byte[18 + width * height * 4];
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(12), (short)width);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(14), (short)height);
        (b[2], b[16], b[17]) = (2, 32, 40);
        File.WriteAllBytes(Path.Combine(folder, name + ".tga"), b);
    }

    // DXT1 with that many levels, and its .tga.
    private static void Dds(string folder, string name, int width, int height, int levels)
    {
        Tga(folder, name, width, height);
        int bytes = 0;
        for (int l = 0; l < levels; l++) bytes += Math.Max(1, (width >> l) / 4) * Math.Max(1, (height >> l) / 4) * 8;
        var b = new byte[128 + bytes];
        foreach (var (at, value) in new (int, uint)[] { (0, 0x20534444), (4, 124), (8, 0xA1007), (12, (uint)height), (16, (uint)width), (28, (uint)levels), (76, 32), (80, 4), (84, 0x31545844), (108, 0x401008) })
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), value);
        File.WriteAllBytes(Path.Combine(folder, name + ".dds"), b);
    }

    private EnbTextureClass Make(string name, int levels = 0, int format = 0, string? path = null) => new(_dx8, name, levels, format, true, path);

    private static (int, int, int) Load(EnbTextureClass texture)
    {
        texture.LoadForeground();
        Assert.True(texture.Loaded);
        var top = texture.Surface!.GetLevelDesc(0);
        return ((int)top.Width, (int)top.Height, texture.Surface.GetLevelCount());
    }

    [Fact]
    public void TheSizeIsThereBeforeItIsLoaded()
    {
        Dds(Release, "wide", 512, 256, 10);
        var texture = Make("wide.tga");
        Assert.Equal((false, 512, 256, 5, 3), (texture.Loaded, texture.Width, texture.Height, texture.MipLevels, texture.MipFilter));
        // One level asked for stays one, with the size all the same.
        texture = Make("wide.tga", 1);
        Assert.Equal((512, 256, 1, 0), (texture.Width, texture.Height, texture.MipLevels, texture.MipFilter));
        // The long path goes before the name.
        texture = Make("nowhere.tga", path: "wide.tga");
        Assert.Equal((512, 256, 5), (texture.Width, texture.Height, texture.MipLevels));
        // Without a thumbnail nothing is known, and all levels are asked for.
        texture = Make("nowhere.tga");
        Assert.Equal((0, 0, 0, 0), (texture.Width, texture.Height, texture.MipLevels, texture.GetReduction()));
        texture = Make("nowhere.tga", 5);
        Assert.Equal((0, 0, 5), (texture.Width, texture.Height, texture.MipLevels));
    }

    [Fact]
    public void TheOptionOfTheTextureSizeMakesThemSmaller()
    {
        Dds(Release, "wide", 512, 256, 10);
        Dds(Release, "small", 32, 64, 7);
        Dds(Release, "few", 512, 512, 7);
        Tga(Release, "plain", 128, 128);
        foreach (int reduction in new[] { 0, 1, 2, 3 }) // 100, 66, 33 and 0 of the slider
        {
            _dx8.TextureReduction = reduction;
            // (The levels are those of the thumbnail, which was read three levels smaller and without the last two; and they end where the shorter side has 4 pixels.)
            Assert.Equal((512 >> reduction, 256 >> reduction, Math.Min(5, 7 - reduction)), Load(Make("wide.tga")));
            Assert.Equal((32, 64, 2), Load(Make("small.tga"))); // 32 and below stay as they are
            Assert.Equal((512, 256, 1), Load(Make("wide.tga", 1)));
            Assert.Equal(Math.Min(reduction, 2), Make("few.tga").GetReduction()); // not further than its levels
            Assert.Equal((128 >> reduction, 128 >> reduction, 8 - reduction), Load(Make("plain.tga")));
        }
    }

    [Fact]
    public void LargeOnesAreSmallerOnACardWithoutDxt()
    {
        Dds(Release, "wide", 512, 256, 10);
        Dds(Release, "square", 256, 256, 9);
        _dx8.LargeTextureReduction = true;
        Assert.Equal((256, 128, 5), Load(Make("wide.tga")));
        Assert.Equal((256, 256, 4), Load(Make("square.tga")));
    }

    [Fact]
    public void OutOfTheGameItIsLoadedWhenItIsMade()
    {
        Dds(Release, "wide", 512, 256, 10);
        _dx8.InGame = false;
        var texture = Make("wide.tga");
        Assert.True(texture.Loaded);
        Assert.Equal(512, texture.Surface!.GetLevelDesc(0).Width);
        _dx8.InGame = true;
        Assert.Null(Make("wide.tga").Surface);
    }

    /// <summary>The '+' of a name comes after the format (0094B452): a bump texture has one level then, and the filter of the levels asked for.</summary>
    [Fact]
    public void ThePlusOfANameComesAfterItsFormat()
    {
        _dx8.Caps!.TextureFormats[0x11] = true;
        var texture = Make("a+b.tga", 0, 0x11);
        Assert.Equal((1, 1, 1, 1, false), (texture.MipLevels, texture.MinFilter, texture.MagFilter, texture.MipFilter, texture.AllowCompression));
        texture = Make("a+b.tga", 1, 0x11);
        Assert.Equal((1, 0), (texture.MipLevels, texture.MipFilter));
        texture = Make("ab.tga", 0, 0x11);
        Assert.Equal((1, 3, 0), (texture.MipLevels, texture.MinFilter, texture.MipFilter));
    }

    /// <summary>Not in the original client: with another texture pack the size and the levels are those of its picture.</summary>
    [Fact]
    public void AnotherPackHasItsOwnLevels()
    {
        string packs = Path.Combine(_root, "packs");
        Dds(Release, "wide", 512, 256, 10);
        Dds(Path.Combine(packs, "A"), "wide", 1024, 512, 11);
        Dds(Path.Combine(packs, "B"), "wide", 64, 64, 3);
        var textures = new EnbHostTextures(packs);
        Start(textures);
        var texture = EnbW3DAssetManager.Instance!.GetTexture("wide.tga", 0, 0, true)!;
        Assert.Equal((512, 5), (texture.Width, texture.MipLevels));
        textures.Select("A");
        Assert.Equal((1024, 512, 6), (texture.Width, texture.Height, texture.MipLevels));
        Assert.Equal((1024, 512, 6), Load(texture));
        textures.Select("B"); // its picture has one level only
        Assert.Equal((64, 1), (texture.Width, texture.MipLevels));
        textures.Select("");
        Assert.Equal((512, 256, 5), (texture.Width, texture.Height, texture.MipLevels));
        Assert.Equal((512, 256, 5), Load(texture));
    }
}
