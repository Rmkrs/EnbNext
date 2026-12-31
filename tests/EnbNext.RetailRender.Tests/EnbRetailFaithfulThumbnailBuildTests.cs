using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

// The package check 0091B310, the build 00919A50, the write 0091A220 and the write-back of 0091A730 (0091B190 per
// record), on real files through the raw file classes.
[Collection("RetailRenderStatics")]
public sealed class EnbRetailFaithfulThumbnailBuildTests
{
    // A 2 x 2 24-bit TGA.
    private static readonly byte[] Tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, 24, 0,
        10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120];

    private static void WithFolder(Action<string> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "enb-th6-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var savedMixfiles = EnbThumbnailManager.MixfileFiles;
        var savedAssets = EnbW3DAssetManager.Instance;
        EnbThumbnailManager.MixfileFiles = new EnbRawFileFactory(dir);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbRawFileFactory(dir) };
        try { body(dir); }
        finally
        {
            EnbThumbnailManager.MakeOnDemand = false;
            EnbThumbnailManager.FreeAll();
            EnbThumbnailManager.UpdateNoticeGiven = false;
            EnbThumbnailManager.MixfileFiles = savedMixfiles;
            EnbW3DAssetManager.Instance = savedAssets;
            Directory.Delete(dir, true);
        }
    }

    // A MIX1 package of the members (directory sorted by CRC, names with their NUL).
    private static void WritePackage(string path, params (string Name, byte[] Data)[] members)
    {
        var data = new MemoryStream();
        var entries = new List<(uint Crc, int Offset, int Size)>();
        foreach (var (n, d) in members)
        {
            entries.Add((EnbW3DAssetManager.HashName(n), 12 + (int)data.Length, d.Length));
            data.Write(d);
        }
        entries.Sort((a, b) => a.Crc.CompareTo(b.Crc));
        int dir = 12 + (int)data.Length;
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write(EnbMixFileFactoryClass.Mix1Magic);
        w.Write(dir);
        w.Write(dir + 4 + 12 * entries.Count);
        w.Write(data.ToArray());
        w.Write(entries.Count);
        foreach (var e in entries) { w.Write(e.Crc); w.Write(e.Offset); w.Write(e.Size); }
        w.Write(members.Length);
        foreach (var (n, _) in members)
        {
            byte[] b = Encoding.Latin1.GetBytes(n + "\0");
            w.Write((byte)b.Length);
            w.Write(b);
        }
        File.WriteAllBytes(path, s.ToArray());
    }

    private static int Dword(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    [Fact]
    public void AMissingTh6IsBuiltFromThePackageWrittenAndDatedAsThePackage()
        => WithFolder(dir =>
        {
            string mix = Path.Combine(dir, "p.mix");
            WritePackage(mix, ("a.tga", Tga), ("notes.txt", [1, 2]));
            uint stamp = new EnbRawFileClass(mix).GetDateTime();
            EnbThumbnailManager.RegisterPackage("p.th6", "p.mix");
            string th6 = Path.Combine(dir, "p.th6");
            byte[] bytes = File.ReadAllBytes(th6);
            Assert.Equal("THU6"u8.ToArray(), bytes[..4]);
            Assert.Equal(1, Dword(bytes, 4));
            Assert.Equal(0x10 + 0x24 + 5, Dword(bytes, 8));
            int pixels = Dword(bytes, 12);
            Assert.Equal(0x10 + 0x24 + 5, Dword(bytes, 20));
            int w = Dword(bytes, 24), h = Dword(bytes, 28);
            Assert.Equal(w * h * 2, pixels);
            Assert.Equal((2, 2), (Dword(bytes, 32), Dword(bytes, 36)));
            Assert.Equal(5, Dword(bytes, 48));
            Assert.Equal("a.tga", Encoding.Latin1.GetString(bytes, 52, 5));
            Assert.Equal(0x10 + 0x24 + 5 + pixels, bytes.Length);
            Assert.Equal(stamp, new EnbRawFileClass(th6).GetDateTime());
            // The registered manager loads what was written.
            var record = EnbThumbnailManager.Lookup("a.tga");
            Assert.NotNull(record);
            Assert.Equal(EnbThumbnailManager.Packages.Head, record!.Manager);
            Assert.False(EnbThumbnailManager.UpdateNoticeGiven);
        });

    [Fact]
    public void AStaleOrForeignTh6IsDeletedAndRebuilt()
        => WithFolder(dir =>
        {
            WritePackage(Path.Combine(dir, "p.mix"), ("a.tga", Tga));
            string th6 = Path.Combine(dir, "p.th6");
            File.WriteAllBytes(th6, "XXXX"u8.ToArray());
            EnbThumbnailManager.CheckPackage("p.mix", false);
            Assert.Equal("THU6"u8.ToArray(), File.ReadAllBytes(th6)[..4]);
            Assert.Equal(1, Dword(File.ReadAllBytes(th6), 4));

            File.SetLastWriteTimeUtc(th6, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            EnbThumbnailManager.CheckPackage("p.mix", true);
            Assert.Equal(new EnbRawFileClass(Path.Combine(dir, "p.mix")).GetDateTime(), new EnbRawFileClass(th6).GetDateTime());
            Assert.True(EnbThumbnailManager.UpdateNoticeGiven);
        });

    [Fact]
    public void ATh6WithoutItsPackageIsDeleted()
        => WithFolder(dir =>
        {
            string th6 = Path.Combine(dir, "gone.th6");
            File.WriteAllBytes(th6, "THU6"u8.ToArray());
            EnbThumbnailManager.CheckPackage("gone.mix", false);
            Assert.False(File.Exists(th6));
        });

    [Fact]
    public void FreeingAModifiedManagerWritesItBackAndDropsEveryRecord()
        => WithFolder(dir =>
        {
            var manager = new EnbThumbnailManager("w.th6", "");
            var record = new EnbThumbnailRecord
            {
                Name = "x.dds", PixelBlock = [1, 2, 3, 4], Width = 2, Height = 1, SourceWidth = 64, SourceHeight = 32,
                MipCount = 7, Format = 0x16, Stamp = 0x1234, OwnsPixels = true, Manager = manager,
            };
            manager.Insert(record);
            manager.Free();
            Assert.Null(manager.Buckets);
            Assert.Null(record.PixelBlock);
            var loaded = new EnbThumbnailManager("w.th6", "");
            loaded.Load();
            var again = loaded.Find(EnbThumbnailManager.MakeKey("x.dds"))!;
            Assert.Equal(new byte[] { 1, 2, 3, 4 }, again.PixelBlock.AsSpan(again.PixelOffset, 4).ToArray());
            Assert.Equal((2, 1, 64, 32, 7, 0x16, 0x1234u), (again.Width, again.Height, again.SourceWidth, again.SourceHeight,
                again.MipCount, again.Format, again.Stamp));
        });

    [Fact]
    public void TheBuildDropsTheGlobalManagersRecordOfTheSameKey()
        => WithFolder(dir =>
        {
            WritePackage(Path.Combine(dir, "p.mix"), ("a.tga", Tga));
            var global = new EnbThumbnailManager("global.th6", "");
            EnbThumbnailManager.Global = global;
            global.Insert(new EnbThumbnailRecord { Name = "A.TGA", Manager = global });
            global.Modified = false;
            var manager = new EnbThumbnailManager("p.th6", "p.mix");
            manager.Build();
            Assert.Null(global.Find(EnbThumbnailManager.MakeKey("a.tga")));
            Assert.True(global.Modified);
            Assert.NotNull(manager.Find(EnbThumbnailManager.MakeKey("a.tga")));
            // The file factory is back.
            Assert.IsType<EnbRawFileFactory>(EnbW3DAssetManager.Instance!.FileFactory);
            manager.Modified = false;
            global.Modified = false;
        });
}
