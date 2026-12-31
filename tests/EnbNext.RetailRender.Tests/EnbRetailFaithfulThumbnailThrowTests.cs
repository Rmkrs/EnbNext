using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The on-demand thumbnail of 0091AD40 (00919300) in place of its throw. The managers are process globals, so these
// tests share the texture tests' collection.
[Collection("RetailRenderStatics")]
public sealed class EnbRetailFaithfulThumbnailThrowTests
{
    private const uint Dxt1 = 0x31545844;

    // The write-back 0091A220 of a modified manager freed at the end is not done; the made records are not written.
    private static void WithManagers(Action<TestFileFactory, TestFileFactory> body)
        => EnbThumbnailManagerTests.WithManagers((mixfiles, files) =>
        {
            try { body(mixfiles, files); }
            finally { if (EnbThumbnailManager.Global is { } global) global.Modified = false; }
        });

    [Fact]
    public void WithoutBfaea5OrAGlobalManagerNothingIsMade()
        => WithManagers((mixfiles, files) =>
        {
            Assert.Null(EnbThumbnailManager.Lookup("a.tga"));
            EnbThumbnailManager.MakeOnDemand = true;
            Assert.Null(EnbThumbnailManager.Lookup("a.tga"));
            Assert.Empty(files.Asked);
        });

    [Fact]
    public void ATextureThatCannotBeReadGivesNoneAndMarksTheGlobalManager()
        => WithManagers((mixfiles, files) =>
        {
            EnbThumbnailManager.CreateGlobal();
            var global = EnbThumbnailManager.Global!;
            Assert.False(global.Modified);
            EnbThumbnailManager.MakeOnDemand = true;
            Assert.Null(EnbThumbnailManager.Lookup("missing.tga"));
            // 0091AD40 sets +0x2C and removes the key (0091BA50), which the failed record never inserted.
            Assert.True(global.Modified);
            Assert.Null(global.Buckets);
            // The DDS reader asked for the .dds name, the TGA reader for the name as given.
            Assert.Equal(["missing.dds", "missing.tga"], files.Asked);
        });

    [Fact]
    public void ATgaTextureGetsAQuarteredPowerOfTwoA4R4G4B4Thumbnail()
        => WithManagers((mixfiles, files) =>
        {
            // 0x50 x 0x14 at 32 bits, every pixel B 0x20 G 0x40 R 0x80 A 0xFF.
            var pixels = new byte[0x50 * 0x14 * 4];
            for (int i = 0; i < pixels.Length; i += 4) { pixels[i] = 0x20; pixels[i + 1] = 0x40; pixels[i + 2] = 0x80; pixels[i + 3] = 0xFF; }
            files.Files["Rock.tga"] = new ByteFile(EnbTextureLoadTests.Tga(0x50, 0x14, 32, 0, pixels)) { DateTime = 0x1234_5678 };
            EnbThumbnailManager.CreateGlobal();
            var global = EnbThumbnailManager.Global!;
            EnbThumbnailManager.MakeOnDemand = true;
            var record = EnbThumbnailManager.Lookup("Rock.tga")!;
            // 0x50 >> 3 = 10 and 0x14 >> 3 = 2: neither over 0x20, rounded up to 16 x 2. Mips: a = c = 1 doubled while c is
            // below 0x14 and a below 0x50: 2, 4, 8, 16, 32 -> 5 doublings, 1 + 5.
            Assert.Equal(("Rock.tga", 16, 2, 0x50, 0x14, 6, 2, 0x1234_5678u, true, 0),
                (record.Name, record.Width, record.Height, record.SourceWidth, record.SourceHeight, record.MipCount, record.Format,
                 record.Stamp, record.OwnsPixels, record.PixelOffset));
            Assert.Same(global, record.Manager);
            Assert.True(global.Modified);
            var expected = new byte[16 * 2 * 2];
            for (int i = 0; i < expected.Length; i += 2) { expected[i] = 0x42; expected[i + 1] = 0xF8; }
            Assert.Equal(expected, record.PixelBlock);
            // Inserted into the global manager: a second lookup finds it without asking any file.
            int asked = files.Asked.Count;
            Assert.Same(record, EnbThumbnailManager.Lookup("rock.dds"));
            Assert.Equal(asked, files.Asked.Count);
        });

    [Fact]
    public void ALargeTgaIsQuarteredUntilBothSidesAreAtMost0x20()
        => WithManagers((mixfiles, files) =>
        {
            files.Files["big.tga"] = new ByteFile(EnbTextureLoadTests.Tga(0x400, 0x48, 32));
            EnbThumbnailManager.CreateGlobal();
            EnbThumbnailManager.MakeOnDemand = true;
            var record = EnbThumbnailManager.Lookup("big.tga")!;
            // 0x80 x 9 -> 0x20 x 2 -> 0x20 x 2 (no further quartering); powers of two 0x20 x 2.
            Assert.Equal((0x20, 2), (record.Width, record.Height));
            Assert.Equal(0x20 * 2 * 2, record.PixelBlock!.Length);
        });

    [Fact]
    public void ADdsTextureCopiesLevelZeroAsFormat7()
        => WithManagers((mixfiles, files) =>
        {
            files.Files["ship.dds"] = new ByteFile(EnbDdsImageTests.Dds(Dxt1, 64, 32, 5, 8));
            EnbThumbnailManager.CreateGlobal();
            EnbThumbnailManager.MakeOnDemand = true;
            var record = EnbThumbnailManager.Lookup("ship.tga")!;
            var dds = new EnbDdsImage(files, "ship.tga", 3);
            Assert.True(dds.LoadData());
            int w = dds.LevelWidth(0), h = dds.LevelHeight(0);
            var expected = new byte[w * h * 2];
            dds.CopyLevel(0, 7, w, h, expected, w * 2, Vector3.Zero);
            Assert.Equal(("ship.dds", w, h, 64, 32, dds.Levels, dds.Format, (uint)dds.FileSize, true),
                (record.Name, record.Width, record.Height, record.SourceWidth, record.SourceHeight, record.MipCount,
                 record.Format, record.Stamp, record.OwnsPixels));
            Assert.Equal(expected, record.PixelBlock);
            Assert.DoesNotContain("ship.tga", files.Asked);
        });

    [Fact]
    public void RemoveUnlinksTheMatchAndPushesItOnTheFreeList()
    {
        var manager = new EnbThumbnailManager("t.th6", "");
        var a = new EnbThumbnailRecord { Name = "a.dds" };
        var b = new EnbThumbnailRecord { Name = "b.dds" };
        manager.Insert(a);
        manager.Insert(b);
        int free = manager.FreeHead;
        manager.Remove(EnbThumbnailManager.MakeKey("A.DDS"));
        Assert.Null(manager.Find(EnbThumbnailManager.MakeKey("a.dds")));
        Assert.Same(b, manager.Find(EnbThumbnailManager.MakeKey("b.dds")));
        Assert.Equal(free, manager.Entries![manager.FreeHead].Next);
        // The entry keeps its key and record (0091BA50 only relinks).
        Assert.Same(a, manager.Entries[manager.FreeHead].Record);
        manager.Remove(EnbThumbnailManager.MakeKey("c.dds"));
        Assert.Same(b, manager.Find(EnbThumbnailManager.MakeKey("b.dds")));
    }
}
