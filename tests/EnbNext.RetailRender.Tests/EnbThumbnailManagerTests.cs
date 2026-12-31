using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

// The managers are process globals (BFAE90, BFAE98) that texture loads read, so these tests share the texture tests'
// collection.
[Collection("RetailRenderStatics")]
public sealed class EnbThumbnailManagerTests(Xunit.Abstractions.ITestOutputHelper output)
{
    internal readonly record struct Th6Entry(uint Stamp, int Offset, int Width, int Height, int SourceWidth,
        int SourceHeight, int Mips, int Format, string Name);

    /// <summary>A .th6 file: "THU6", count, base, block size, the entries, the pixel block.</summary>
    internal static byte[] Th6(int @base, byte[] block, params Th6Entry[] entries)
    {
        var bytes = new List<byte>();
        void Dword(int v) { var b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); bytes.AddRange(b); }
        bytes.AddRange("THU6"u8.ToArray());
        Dword(entries.Length); Dword(@base); Dword(block.Length);
        foreach (var e in entries)
        {
            Dword((int)e.Stamp); Dword(e.Offset); Dword(e.Width); Dword(e.Height);
            Dword(e.SourceWidth); Dword(e.SourceHeight); Dword(e.Mips); Dword(e.Format);
            Dword(e.Name.Length); bytes.AddRange(Encoding.Latin1.GetBytes(e.Name));
        }
        bytes.AddRange(block);
        return [.. bytes];
    }

    /// <summary>Runs the body with the mixfiles path object and PTR_00BC77DC on test factories, and the managers freed
    /// after.</summary>
    internal static void WithManagers(Action<TestFileFactory, TestFileFactory> body)
    {
        var savedMixfiles = EnbThumbnailManager.MixfileFiles;
        var savedAssets = EnbW3DAssetManager.Instance;
        var mixfiles = new TestFileFactory();
        var files = new TestFileFactory();
        EnbThumbnailManager.MixfileFiles = mixfiles;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = files };
        try { body(mixfiles, files); }
        finally
        {
            EnbThumbnailManager.MakeOnDemand = false;
            EnbThumbnailManager.FreeAll();
            EnbThumbnailManager.MixfileFiles = savedMixfiles;
            EnbW3DAssetManager.Instance = savedAssets;
        }
    }

    private static readonly byte[] Block = [.. Enumerable.Range(0, 64).Select(i => (byte)i)];

    private static Th6Entry Entry(string name, int offset, int width = 8, uint stamp = 7)
        => new(stamp, offset, width, width, 64, 32, 7, 0x16, name);

    // A package and its .th6 with the same date.
    private static ByteFile Package(TestFileFactory mixfiles, string package, byte[] th6)
    {
        mixfiles.Files[package] = new ByteFile([1, 2, 3]) { DateTime = 0x5979_2A7A };
        var file = new ByteFile(th6) { DateTime = 0x5979_2A7A };
        mixfiles.Files[package[..^3] + "th6"] = file;
        return file;
    }

    [Fact]
    public void ALoadedRecordHasTheEntrysFieldsAndPointsIntoTheBlock()
        => WithManagers((mixfiles, files) =>
        {
            var th6 = Package(mixfiles, "art.mix", Th6(1000, Block, Entry("Rock_A.dds", 1016, stamp: 0x1234), Entry("rock_b.dds", 1040)));
            EnbThumbnailManager.RegisterPackage("art.th6", "art.mix");
            var manager = Assert.IsType<EnbThumbnailManager>(EnbThumbnailManager.Packages.Head);
            Assert.Same(manager, EnbThumbnailManager.Packages.Tail);
            Assert.Same(EnbThumbnailManager.Packages, manager.Owner);
            Assert.Equal(("art.th6", "art.mix", false, false, 0x5979_2A7Au), (manager.Name, manager.Package, manager.CheckStamps, manager.Modified, manager.Stamp));
            Assert.Equal(Block, manager.PixelBlock);
            var a = EnbThumbnailManager.Lookup("rock_a.dds")!;
            Assert.Equal(("Rock_A.dds", 16, 8, 8, 64, 32, 7, 0x16, 0x1234u, false), (a.Name, a.PixelOffset, a.Width, a.Height,
                a.SourceWidth, a.SourceHeight, a.MipCount, a.Format, a.Stamp, a.OwnsPixels));
            Assert.Same(manager.PixelBlock, a.PixelBlock);
            Assert.Same(manager, a.Manager);
            Assert.Equal(40, EnbThumbnailManager.Lookup("ROCK_B.DDS")!.PixelOffset);
            // The .th6 was opened by the check (0091B310) and by the load (00919DD0); both closed and returned.
            Assert.Equal((2, 2), (th6.Opens, th6.Closes));
            Assert.Equal(mixfiles.Asked.Count, mixfiles.Returned);
            Assert.Empty(files.Asked);
            // A second registration of the name is ignored.
            EnbThumbnailManager.RegisterPackage("art.th6", "art.mix");
            Assert.Null(manager.Next);
        });

    [Fact]
    public void TheKeyDropsTheLastFourBytesAndFoldsAToZ()
    {
        Assert.Equal("abc_z\0DDS"u8.ToArray(), EnbThumbnailManager.MakeKey("ABC_Z.DDS"));
        Assert.Equal("lf\0dds"u8.ToArray(), EnbThumbnailManager.MakeKey("lf.dds"));
        Assert.Equal("ab"u8.ToArray(), EnbThumbnailManager.MakeKey("Ab"));
        // Eight bytes or more hash the dword at n - 8 (the folded name, not the suffix); shorter keys hash every byte.
        Assert.Equal(EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("STONE.TGA")), EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("stone.dds")));
        Assert.NotEqual(EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("LF.DDS")), EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("lf.dds")));
        uint h = 0;
        foreach (byte b in "lf\0dds"u8) h = h * 38 + b;
        Assert.Equal(h, EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("lf.dds")));
        uint x = BinaryPrimitives.ReadUInt32LittleEndian("tone"u8);
        Assert.Equal((x >> 5) + (x >> 10) + x + (x >> 20), EnbThumbnailManager.Hash(EnbThumbnailManager.MakeKey("STONE.TGA")));
    }

    [Fact]
    public void AnotherExtensionFindsTheSameRecordAndTheTableGrows()
        => WithManagers((mixfiles, files) =>
        {
            var entries = Enumerable.Range(0, 9).Select(i => Entry($"texture_{i}.dds", 1000 + i)).ToArray();
            Package(mixfiles, "art.mix", Th6(1000, Block, entries));
            EnbThumbnailManager.RegisterPackage("art.th6", "art.mix");
            var manager = EnbThumbnailManager.Packages.Head!;
            Assert.Equal((16, 9), (manager.BucketCount, manager.FreeHead));
            for (int i = 0; i < 9; i++)
                Assert.Equal(i, EnbThumbnailManager.Lookup($"TEXTURE_{i}.TGA")!.PixelOffset);
            Assert.Null(EnbThumbnailManager.Lookup("texture_9.dds"));
        });

    [Fact]
    public void PackageManagersAreSearchedBeforeTheGlobalOneInListOrder()
        => WithManagers((mixfiles, files) =>
        {
            mixfiles.Files["global.th6"] = new ByteFile(Th6(0, Block, Entry("shared.dds", 1), Entry("only_global.dds", 2)));
            Package(mixfiles, "one.mix", Th6(0, Block, Entry("shared.dds", 3, width: 4)));
            Package(mixfiles, "two.mix", Th6(0, Block, Entry("shared.dds", 5), Entry("two.dds", 6)));
            EnbThumbnailManager.CreateGlobal();
            EnbThumbnailManager.RegisterPackage("one.th6", "one.mix");
            EnbThumbnailManager.RegisterPackage("two.th6", "two.mix");
            Assert.Equal(3, EnbThumbnailManager.Lookup("shared.dds")!.PixelOffset);
            Assert.Equal(6, EnbThumbnailManager.Lookup("two.dds")!.PixelOffset);
            Assert.Equal(2, EnbThumbnailManager.Lookup("only_global.dds")!.PixelOffset);
            Assert.Equal("one.th6", EnbThumbnailManager.Packages.Head!.Name);
            Assert.Equal("two.th6", EnbThumbnailManager.Packages.Tail!.Name);
            Assert.Same(EnbThumbnailManager.Packages.Head, EnbThumbnailManager.Packages.Tail.Prev);
            // The global manager's name is taken too.
            EnbThumbnailManager.RegisterPackage("global.th6", "global.mix");
            Assert.Equal("two.th6", EnbThumbnailManager.Packages.Tail!.Name);

            // 0091B920: the package managers from the head, then the global one.
            EnbThumbnailManager.FreeAll();
            Assert.Null(EnbThumbnailManager.Packages.Head);
            Assert.Null(EnbThumbnailManager.Packages.Tail);
            Assert.Null(EnbThumbnailManager.Global);
            Assert.Null(EnbThumbnailManager.Lookup("shared.dds"));
        });

    [Fact]
    public void OnlyAManagerWithStampChecksSkipsAnEntryWhoseTextureDateDiffers()
        => WithManagers((mixfiles, files) =>
        {
            byte[] th6 = Th6(0, Block, Entry("same.dds", 1, stamp: 9), Entry("changed.dds", 2, stamp: 9), Entry("gone.dds", 3, stamp: 9));
            mixfiles.Files["global.th6"] = new ByteFile(th6);
            Package(mixfiles, "art.mix", th6);
            files.Files["same.dds"] = new ByteFile([]) { DateTime = 9 };
            files.Files["changed.dds"] = new ByteFile([]) { DateTime = 10 };

            // 0091B840 sets +0x0C after the global load: that load keeps every entry.
            EnbThumbnailManager.CreateGlobal();
            Assert.True(EnbThumbnailManager.Global!.CheckStamps);
            Assert.Empty(files.Asked);
            Assert.NotNull(EnbThumbnailManager.Lookup("changed.dds"));

            // A package manager (+0x0C 0) keeps every entry too.
            EnbThumbnailManager.RegisterPackage("art.th6", "art.mix");
            Assert.NotNull(EnbThumbnailManager.Packages.Head!.Find(EnbThumbnailManager.MakeKey("gone.dds")));

            // A load with +0x0C set keeps only the entry whose texture is there with the same date.
            var checking = new EnbThumbnailManager("global.th6", "") { CheckStamps = true };
            checking.Load();
            Assert.NotNull(checking.Find(EnbThumbnailManager.MakeKey("same.dds")));
            Assert.Null(checking.Find(EnbThumbnailManager.MakeKey("changed.dds")));
            Assert.Null(checking.Find(EnbThumbnailManager.MakeKey("gone.dds")));
            Assert.Equal(["same.dds", "changed.dds", "gone.dds"], files.Asked);
            Assert.Equal(2, files.Returned);
            Assert.Equal((1, 1), (files.Files["same.dds"].Opens, files.Files["same.dds"].Closes));
            checking.Free();
        });

    [Fact]
    public void AMissingWrongOrEmptyTh6LoadsNothing()
        => WithManagers((mixfiles, files) =>
        {
            EnbThumbnailManager.CreateGlobal();
            Assert.Null(EnbThumbnailManager.Global!.Buckets);
            Assert.Equal(0u, EnbThumbnailManager.Global.Stamp);
            EnbThumbnailManager.FreeAll();

            byte[] wrong = Th6(0, Block, Entry("a.dds", 1));
            wrong[3] = (byte)'5';
            var file = new ByteFile(wrong) { DateTime = 3 };
            mixfiles.Files["global.th6"] = file;
            EnbThumbnailManager.CreateGlobal();
            Assert.Null(EnbThumbnailManager.Global!.Buckets);
            Assert.Equal(3u, EnbThumbnailManager.Global.Stamp);
            Assert.Equal((1, 1), (file.Opens, file.Closes));
            EnbThumbnailManager.FreeAll();

            mixfiles.Files["global.th6"] = new ByteFile(Th6(0, Block));
            EnbThumbnailManager.CreateGlobal();
            Assert.Null(EnbThumbnailManager.Global!.PixelBlock);
            // The first ask found no file, so nothing came back for it.
            Assert.Equal(mixfiles.Asked.Count - 1, mixfiles.Returned);
        });

    [Fact]
    public void TheRawFileDateIsTheDosDateOfTheLastWriteRoundedUpToTwoSeconds()
    {
        Assert.Equal(0x5979_2A7Au, EnbRawFileClass.DosDateTime(new DateTime(2024, 11, 25, 5, 19, 51, 352, DateTimeKind.Utc)));
        Assert.Equal(0x5979_2A78u, EnbRawFileClass.DosDateTime(new DateTime(2024, 11, 25, 5, 19, 46, 551, DateTimeKind.Utc)));
        Assert.Equal(0x5979_2A76u, EnbRawFileClass.DosDateTime(new DateTime(2024, 11, 25, 5, 19, 44, 0, DateTimeKind.Utc)));
    }

    /// <summary>The game deletes this file when it starts and writes it anew when it ends, with what it had loaded: other names each time. So it is not there while the game runs, and it can be without a name. Then the test says so and looks
    /// at one that it makes itself. The file is read here by its own form (a name has its length before it and no end behind it), beside the reader of the port.</summary>
    [InstalledRetailFact]
    public void TheInstalledGlobalTh6HasWhatItNames()
        => WithManagers((mixfiles, files) =>
        {
            string folder = EnbInstalledAssetLocator.TryLocate()!.MixFilesDirectory, path = Path.Combine(folder, "global.th6");
            byte[]? bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var entries = bytes is null ? [] : EntriesOf(bytes);
            string? own = null;
            try
            {
                if (entries.Length == 0)
                {
                    bool runs = System.Diagnostics.Process.GetProcessesByName("client").Length != 0;
                    output.WriteLine("THE INSTALLED global.th6 WAS NOT LOOKED AT: it " + (bytes is null ? "is missing" : "has no names") + (runs ? "; client.exe runs, and the game writes it anew when it ends." : ", and no client.exe runs.") + " One of the test's own in its place.");
                    own = Directory.CreateTempSubdirectory("enbnext-th6-").FullName;
                    bytes = Th6(500, new byte[128 + 32], new Th6Entry(7, 500, 8, 8, 0x40, 0x40, 2, 0x18, "decal_0203.dds"), new Th6Entry(8, 500 + 128, 4, 4, 0x20, 0x20, 1, 0x16, "Rock.tga"));
                    File.WriteAllBytes(Path.Combine(folder = own, "global.th6"), bytes);
                    entries = EntriesOf(bytes);
                }

                output.WriteLine(entries.Length + " names in " + bytes!.Length + " bytes");
                EnbThumbnailManager.MixfileFiles = new EnbRawFileFactory(folder);
                EnbThumbnailManager.CreateGlobal();
                var global = EnbThumbnailManager.Global!;
                Assert.NotEqual(0u, global.Stamp);
                int start = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8)), size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
                Assert.Equal(bytes.AsSpan(bytes.Length - size).ToArray(), global.PixelBlock);
                // The game can have one name twice (gas.dds): which of them is found hangs on how the table grew.
                foreach (var same in entries.GroupBy(static e => e.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var one = EnbThumbnailManager.Lookup(same.Key);
                    Assert.True(one is not null, same.Key);
                    Assert.Contains(new Th6Entry(one.Stamp, one.PixelOffset + start, one.Width, one.Height, one.SourceWidth, one.SourceHeight, one.MipCount, one.Format, one.Name), same);
                    Assert.True(one.Width > 0 && one.Height > 0 && one.SourceWidth >= one.Width && one.MipCount > 0, same.Key);
                    Assert.InRange(one.PixelOffset, 0, size - one.Width * one.Height * 2);
                }
            }
            finally
            {
                if (own is not null) Directory.Delete(own, true);
            }
        });

    // By the form of the file alone: 16 bytes, for each name nine numbers and its letters, the pixels; not a byte more.
    private static Th6Entry[] EntriesOf(byte[] file)
    {
        int at = 4;
        int Dword()
        {
            int value = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));
            at += 4;
            return value;
        }

        Assert.True(file.AsSpan(0, 4).SequenceEqual("THU6"u8));
        var entries = new Th6Entry[Dword()];
        at += 4;
        int size = Dword();
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = new Th6Entry((uint)Dword(), Dword(), Dword(), Dword(), Dword(), Dword(), Dword(), Dword(), "");
            int length = Dword();
            Assert.InRange(length, 1, 0x100);
            entries[i] = entry with { Name = Encoding.Latin1.GetString(file, at, length) };
            at += length;
        }

        if (entries.Length != 0) Assert.Equal(file.Length, at + size);
        return entries;
    }
}
