using System.Buffers.Binary;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A texture pack under the ported textures: the size from the pack's record, the picture from its file, and another pack in play.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostTexturePackTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-packs-" + Guid.NewGuid().ToString("N"));
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly EnbThumbnailManager? _global = EnbThumbnailManager.Global;
    private readonly bool _onDemand = EnbThumbnailManager.MakeOnDemand;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    private string Release => Path.Combine(_root, "Game", "release");
    private string Packs => Path.Combine(_root, "Packs");

    public EnbHostTexturePackTests()
    {
        Directory.CreateDirectory(Release);
        Directory.CreateDirectory(Packs);
        EnbGameFiles.StartOver();
        // A card without compressed textures: what a DDS holds is made into 32 bits.
        _dx8 = new(_device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048), BitDepth = 32, InGame = false };
        _dx8.Caps.TextureFormats[2] = true;
        _dx8.Caps.DeviceCaps = _dx8.Caps.DeviceCaps with { TextureCaps = 0x4000 };
        _device.CapsSource = () => _dx8.Caps.DeviceCaps;
        _dx8.MissingTexture = new RecordingDX8Device.Texture(2, 2, 1, 21);
    }

    public void Dispose()
    {
        EnbGameFiles.StartOver();
        (EnbW3DAssetManager.Instance, EnbThumbnailManager.Global, EnbThumbnailManager.MakeOnDemand, EnbThumbnailManager.Front) = (_assets, _global, _onDemand, null);
        Directory.Delete(_root, true);
    }

    // The port as the host starts it: one factory, the records of loose files made when they are asked for.
    private EnbHostFiles Start(EnbHostTextures textures)
    {
        var files = new EnbHostFiles(new EnbRetailFileResolver(Release, null), Path.Combine(_root, "Mine"), null, static write => write(), textures: textures);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = files };
        EnbGameFiles.Start(files);
        EnbThumbnailManager.Front = textures.Record;
        EnbThumbnailManager.Global = new EnbThumbnailManager("global.th6", "");
        EnbThumbnailManager.MakeOnDemand = true;
        return files;
    }

    private static void Pair(string folder, string name, int size, bool dds = true)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name + ".TGA"), Tga(size));
        if (dds) File.WriteAllBytes(Path.Combine(folder, name + ".dds"), Dds(size));
    }

    private static byte[] Tga(int size)
    {
        var b = new byte[18 + size * size * 4];
        (b[2], b[12], b[14], b[16], b[17]) = (2, (byte)size, (byte)size, 32, 40);
        b.AsSpan(18).Fill((byte)size);
        return b;
    }

    private static byte[] Dds(int size, uint kind = 0x31545844, int width = 0)
    {
        if (width == 0) width = size;
        int block = kind == 0x31545844 ? 8 : 16;
        var b = new byte[128 + size / 4 * (width / 4) * block];
        void W(int i, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(i), v);
        foreach (var (at, value) in new (int, uint)[] { (0, 0x20534444), (4, 124), (8, 0x81007), (12, (uint)size), (16, (uint)width), (28, 1), (76, 32), (80, 4), (84, kind), (108, 0x1000) }) W(at, value);
        return b;
    }

    // As a frame does it: a texture that is not loaded is read.
    private static (int, int) Size(EnbTextureClass texture)
    {
        if (!texture.Loaded) texture.Init();
        Assert.True(texture.Loaded);
        var top = texture.Surface!.GetLevelDesc(0);
        Assert.Equal((texture.Width, texture.Height), ((int)top.Width, (int)top.Height));
        return (texture.Width, texture.Height);
    }

    private EnbTextureClass Texture(string name, bool compressed = true) => EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, compressed)!;

    [Fact]
    public void APackIsReadAgainInPlayAndGoesAgain()
    {
        Pair(Release, "ship_all", 8);
        Pair(Release, "plain", 8);
        Pair(Path.Combine(Packs, "A"), "SHIP_ALL", 16);
        Pair(Path.Combine(Packs, "B"), "ship_all", 32);
        Pair(Path.Combine(Packs, "B"), "other", 32);
        var textures = new EnbHostTextures(Packs);
        Assert.Equal(new string?[] { "", "A", "B" }, textures.Names());
        Start(textures);
        EnbTextureClass ship = Texture("ship_all.tga"), plain = Texture("plain.tga");
        Assert.Equal(((8, 8), (8, 8)), (Size(ship), Size(plain)));
        foreach (var (pack, size) in new (string?, int)[] { ("A", 16), ("B", 32), ("a", 16), ("", 8), ("B", 32), ("gone", 8) })
        {
            textures.Select(pack);
            Assert.False(ship.Loaded);
            Assert.Equal(((size, size), (8, 8)), (Size(ship), Size(plain)));
            Assert.Equal(size, EnbThumbnailManager.Lookup("SHIP_ALL.tga")!.SourceWidth);
        }
        Assert.Equal("", textures.Selected);
        textures.Select(null);                      // no file lies beside the folders
        Assert.Equal("", textures.Selected);
    }

    [Fact]
    public void ThePictureIsThePacksCompressedOrNot()
    {
        Pair(Release, "ship_all", 8);
        Pair(Packs, "ship_all", 16);
        var textures = new EnbHostTextures(Packs);
        var files = Start(textures);
        Assert.Equal(new string?[] { "", null }, textures.Names());
        textures.Select(null);
        Assert.Null(textures.Selected);
        Assert.EndsWith("ship_all.dds", files.GetFile("ship_all.dds\0")!.FileName());
        foreach (string name in (string[])["ship_all.tga", "SHIP_ALL.DDS"])
        {
            var file = files.GetFile(name)!;
            Assert.Equal(1, file.Open(1));
            byte[] bytes = new byte[file.Size()];
            Assert.Equal(bytes.Length, file.Read(bytes));
            Assert.Equal(name.EndsWith("tga", StringComparison.Ordinal) ? Tga(16) : Dds(16), bytes);
            files.ReturnFile(file);
            Assert.False(file.IsOpen);
        }
        var plain = Texture("ship_all.tga", compressed: false);
        Assert.Equal((16, 16), Size(plain));
        Assert.All(((RecordingDX8Device.Texture)plain.Surface!).LockRect(0, out _).ToArray(), b => Assert.Equal(16, b));
        var record = EnbThumbnailManager.Lookup("ship_all.tga")!;
        Assert.Equal((16, 16, 0x14, "ship_all.dds"), (record.SourceWidth, record.SourceHeight, record.Format, record.Name));
        Assert.Same(record, EnbThumbnailManager.Lookup("Ship_All.dds"));
        Assert.Empty(textures.Faults);
    }

    [Theory]
    [InlineData("alone")]
    [InlineData("two sizes")]
    [InlineData("cut")]
    [InlineData("another width")]
    [InlineData("another height")]
    [InlineData("another head")]
    [InlineData("cut picture")]
    [InlineData("no dds")]
    [InlineData("another kind")]
    [InlineData("empty")]
    public void APairThatIsNotWholeIsTheInstallationsAsAWhole(string what)
    {
        Pair(Release, "ship_all", 8);
        string dds = Path.Combine(Packs, "ship_all.dds"), tga = Path.Combine(Packs, "ship_all.TGA");
        Pair(Packs, "ship_all", 16);
        Pair(Packs, "good", 16);
        switch (what)
        {
            case "alone": File.Delete(dds); break;
            case "two sizes": File.WriteAllBytes(dds, Dds(32)); break;
            case "another width": File.WriteAllBytes(dds, Dds(16, width: 32)); break;
            case "another height": File.WriteAllBytes(dds, Dds(32, width: 16)); break;
            case "another head": File.WriteAllBytes(dds, [(byte)'X', .. Dds(16)[1..]]); break;
            case "cut": File.WriteAllBytes(dds, Dds(16)[..^1]); break;
            case "cut picture": File.WriteAllBytes(tga, Tga(16)[..^1]); break;
            case "no dds": File.WriteAllBytes(dds, Tga(16)); break;
            case "another kind": File.WriteAllBytes(dds, Dds(16, 0x30315844)); break;
            case "empty": File.WriteAllBytes(tga, []); break;
        }
        var textures = new EnbHostTextures(Packs);
        var files = Start(textures);
        textures.Select(null);
        Assert.Equal(((8, 8), (8, 8)), (Size(Texture("ship_all.tga")), Size(Texture("SHIP_ALL.tga", false))));
        foreach (string name in (string[])["ship_all.tga", "ship_all.dds"]) Assert.StartsWith(Release, files.GetFile(name)!.FileName());
        Assert.Contains("ship_all", Assert.Single(textures.Faults), StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(Packs, files.GetFile("good.tga")!.FileName());
    }

    [Fact]
    public void APairThatTurnsOutBrokenIsTheInstallationsFromThenOn()
    {
        Pair(Release, "ship_all", 8);
        Pair(Packs, "ship_all", 16);
        var textures = new EnbHostTextures(Packs);
        var files = Start(textures);
        textures.Select(null);
        Assert.StartsWith(Packs, files.GetFile("ship_all.tga")!.FileName());     // both heads are good
        foreach (string path in Directory.GetFiles(Packs)) File.Delete(path);
        Assert.Equal((8, 8), Size(Texture("ship_all.tga")));
        Assert.StartsWith(Release, files.GetFile("ship_all.dds")!.FileName());
        Assert.Null(textures.Record("ship_all.tga"));       // and is not tried again
        Assert.Contains("ship_all", Assert.Single(textures.Faults), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithoutAPackNothingIsDifferentAndNothingIsMade()
    {
        Pair(Release, "ship_all", 8);
        Pair(Packs, "ship_all", 16);
        foreach (var textures in new EnbHostTextures[] { new(null), new(Path.Combine(_root, "none")), new(Packs) })
        {
            EnbGameFiles.StartOver();
            Start(textures);
            var ship = Texture("ship_all.tga");
            Assert.Equal((8, 8), Size(ship));
            var surface = ship.Surface;
            textures.Select("");
            Assert.Same(surface, ship.Surface);         // nothing was read again
            Assert.Equal("", textures.Selected);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) Assert.True(textures.Find("ship_all.tga") is null && textures.Record("ship_all.tga") is null);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
        Assert.Equal(new string?[] { "" }, new EnbHostTextures(null).Names());
    }

    [Fact]
    public void ATextureThePackDoesNotHaveMakesNothing()
    {
        Pair(Packs, "ship_all", 16);
        var textures = new EnbHostTextures(Packs);
        Start(textures);
        textures.Select(null);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Assert.True(textures.Find("another.tga") is null && textures.Record("another.dds") is null && textures.Find("ship_all.ini") is null);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Theory]
    [InlineData("../A")]
    [InlineData("..")]
    [InlineData("C:x")]
    public void APackIsAFolderBesideTheOthers(string name)
    {
        var textures = new EnbHostTextures(Packs);
        Assert.Throws<ArgumentException>(() => textures.Select(name));
        Assert.Equal("", textures.Selected);
    }

    [Theory]
    [InlineData("../ship_all.tga")]
    [InlineData("x\\ship_all.tga")]
    [InlineData("ship_all.w3d")]
    [InlineData(".tga")]
    [InlineData("tga")]
    [InlineData("")]
    public void OnlyThePlainNameOfATextureIsAskedOfThePack(string name)
    {
        Pair(Packs, "ship_all", 16);
        var textures = new EnbHostTextures(Packs);
        Start(textures);
        textures.Select(null);
        Assert.Null(textures.Find(name));
        Assert.Null(textures.Record(name));
    }

    [Fact]
    public void TheHostGivesTheRecordsToo()
    {
        var textures = new EnbHostTextures(Packs);
        var files = new EnbHostFiles(new EnbRetailFileResolver(Release, null), Path.Combine(_root, "Mine"), null, static write => write(), textures: textures);
        var was = (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles);
        try { files.Give(); }
        finally { (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles) = was; }
        Assert.Equal(textures.Record, EnbThumbnailManager.Front);
    }
}
