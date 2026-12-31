using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The .th6 files lie in a folder of the client itself, and one that does not agree with its package or with what was
/// written is built again; the installation is only read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbThumbnailCacheFolderTests(ITestOutputHelper output)
{
    // A 2 x 2 24-bit TGA.
    private static readonly byte[] Tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, 24, 0,
        10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120];

    // A MIX1 package with one member.
    private static byte[] Package(string name, byte[] data)
    {
        byte[] text = Encoding.Latin1.GetBytes(name + "\0");
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write(EnbMixFileFactoryClass.Mix1Magic);
        w.Write(12 + data.Length);
        w.Write(12 + data.Length + 4 + 12);
        w.Write(data);
        w.Write(1);
        w.Write(EnbW3DAssetManager.HashName(name));
        w.Write(12);
        w.Write(data.Length);
        w.Write(1);
        w.Write((byte)text.Length);
        w.Write(text);
        return s.ToArray();
    }

    private static void WithFolders(Action<string, string> body)
    {
        string dir = Directory.CreateTempSubdirectory("enbnext-thumbs-").FullName;
        string mix = Directory.CreateDirectory(Path.Combine(dir, "mixfiles")).FullName;
        var savedFiles = EnbThumbnailManager.MixfileFiles;
        var savedAssets = EnbW3DAssetManager.Instance;
        bool savedDemand = EnbThumbnailManager.MakeOnDemand;
        try { body(mix, Path.Combine(dir, "own")); }
        finally
        {
            EnbThumbnailManager.FreeAll();
            EnbThumbnailManager.MixfileFiles = savedFiles;
            EnbThumbnailManager.MakeOnDemand = savedDemand;
            EnbW3DAssetManager.Instance = savedAssets;
            Directory.Delete(dir, true);
        }
    }

    // The thumbnail steps of a start: the folder, the global manager (0091B840), the packages (004E4D10).
    private static void StartOver(string mix, string? own)
    {
        EnbThumbnailManager.FreeAll();
        EnbThumbnailManager.MixfileFiles = new EnbThumbnailFiles(mix, own);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbRawFileFactory(mix) };
        EnbThumbnailManager.CreateGlobal();
        EnbRetailStaticMeshes.RegisterThumbnailPackages(mix);
    }

    private static readonly DateTime PackageDate = new(2020, 5, 6, 7, 8, 9, DateTimeKind.Utc), Old = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static void WritePackage(string path, byte[] data, DateTime date)
    {
        File.WriteAllBytes(path, Package("a.tga", data));
        File.SetLastWriteTimeUtc(path, date);
    }

    // The same picture with every colour turned: the same size, another thumbnail.
    private static byte[] Turned() => [.. Tga.Select((b, i) => i < 18 ? b : (byte)~b)];

    private static byte[] Pixels()
    {
        var record = EnbThumbnailManager.Lookup("a.tga")!;
        return record.PixelBlock.AsSpan(record.PixelOffset, record.Width * record.Height * 2).ToArray();
    }

    // The .th6 of the package after a start that finds none: what each later start must give.
    private static (byte[] File, byte[] Pixels) Fresh(string mix, string own)
    {
        StartOver(mix, own);
        return (File.ReadAllBytes(Path.Combine(own, "p.th6")), Pixels());
    }

    // The write times of the files put back, so that one written again shows.
    private static void Age(string own)
    {
        foreach (string file in Directory.GetFiles(own)) File.SetLastWriteTimeUtc(file, Old);
    }

    private static bool WrittenAgain(string own, string name) => File.GetLastWriteTimeUtc(Path.Combine(own, name)) != Old;

    private static string[] Names(string folder) => [.. Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    // Name, length, write time and bytes of every file of a folder.
    private static string[] State(string folder)
        => [.. Directory.GetFiles(folder).Order(StringComparer.Ordinal).Select(f => $"{Path.GetFileName(f)} {File.GetLastWriteTimeUtc(f).Ticks} {Convert.ToHexString(File.ReadAllBytes(f))}")];

    [Fact]
    public void TheInstallationIsOnlyReadAndTheOldFilesInItAreNotLookedAt()
        => WithFolders((mix, root) =>
        {
            File.WriteAllBytes(Path.Combine(mix, "p.mix"), Package("a.tga", Tga));
            // What retail left there: a stale one, a truncated one and one without its package.
            File.WriteAllBytes(Path.Combine(mix, "p.th6"), "THU6"u8.ToArray());
            File.WriteAllBytes(Path.Combine(mix, "global.th6"), [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(mix, "gone.th6"), "THU6"u8.ToArray());
            string[] before = State(mix);
            StartOver(mix, root);
            var record = EnbThumbnailManager.Lookup("a.tga")!;
            Assert.Equal(2, record.SourceWidth);
            EnbThumbnailManager.Global!.Modified = true; // the end of a run writes it back (0091A730)
            EnbThumbnailManager.FreeAll();
            // global.th6 belongs to no package and is not kept.
            Assert.Equal(["p.th6", "p.th6.key"], Names(root));
            Assert.Equal(before, State(mix));
        });

    [Fact]
    public void AStartUsesTheFilesThatAgree()
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            var fresh = Fresh(mix, own);
            Age(own);
            string[] before = State(own);
            StartOver(mix, own);
            Assert.Equal(fresh.Pixels, Pixels());
            Assert.Equal(before, State(own));
        });

    [Theory]
    [InlineData("cut")]
    [InlineData("longer")]
    [InlineData("empty")]
    [InlineData("a byte of the pixels")]
    [InlineData("a byte of the count")]
    [InlineData("gone")]
    [InlineData("description gone")]
    [InlineData("description empty")]
    [InlineData("description cut")]
    [InlineData("description of another format")]
    [InlineData("description is no text")]
    [InlineData("ended before the rename")]
    [InlineData("ended between the two renames")]
    public void AFileThatIsNotWhatWasWrittenIsBuiltAgainAndNoOther(string damage)
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            WritePackage(Path.Combine(mix, "q.mix"), Tga, PackageDate);
            var fresh = Fresh(mix, own);
            string[] names = Names(own);
            string path = Path.Combine(own, "p.th6"), key = path + ".key";
            byte[] described = File.ReadAllBytes(key);
            void Turn(int at)
            {
                byte[] bytes = [.. fresh.File];
                bytes[at] ^= 1;
                File.WriteAllBytes(path, bytes);
            }
            switch (damage)
            {
                case "cut": File.WriteAllBytes(path, fresh.File[..^1]); break;
                case "longer": File.WriteAllBytes(path, [.. fresh.File, 0]); break;
                case "empty": File.WriteAllBytes(path, []); break;
                case "a byte of the pixels": Turn(fresh.File.Length - 1); break;
                case "a byte of the count": Turn(4); break;
                case "gone": File.Delete(path); break;
                case "description gone": File.Delete(key); break;
                case "description empty": File.WriteAllBytes(key, []); break;
                case "description cut": File.WriteAllBytes(key, described[..^1]); break;
                case "description of another format": File.WriteAllBytes(key, [(byte)'0', .. described[1..]]); break;
                case "description is no text": File.WriteAllBytes(key, [0xFF, 0, 0xFE, 0x80]); break;
                case "ended before the rename":
                    File.Delete(path);
                    File.Delete(key);
                    File.WriteAllBytes(path + ".1.tmp", fresh.File[..20]);
                    break;
                // The new .th6 is there, the description is still that of the one before.
                default: File.WriteAllBytes(key, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(described)[..^65] + new string('0', 64) + "\n")); break;
            }
            Age(own);
            StartOver(mix, own);
            Assert.Equal(fresh.Pixels, Pixels());
            Assert.Equal(names, Names(own));
            Assert.Equal(fresh.File, File.ReadAllBytes(path));
            Assert.Equal(described, File.ReadAllBytes(key));
            Assert.True(WrittenAgain(own, "p.th6"));
            Assert.False(WrittenAgain(own, "q.th6"));
            Assert.False(WrittenAgain(own, "q.th6.key"));
        });

    // One tick lies within the two seconds of the date retail compares (0091B310).
    [Theory]
    [InlineData(-TimeSpan.TicksPerDay * 1000)]
    [InlineData(1)]
    public void APackageThatChangedAtTheSameSizeGivesNewThumbnails(long later)
        => WithFolders((mix, own) =>
        {
            string package = Path.Combine(mix, "p.mix");
            WritePackage(package, Tga, PackageDate);
            var fresh = Fresh(mix, own);
            long size = new FileInfo(package).Length;
            WritePackage(package, Turned(), PackageDate.AddTicks(later));
            Assert.Equal(size, new FileInfo(package).Length);
            StartOver(mix, own);
            Assert.NotEqual(fresh.Pixels, Pixels());
        });

    [Fact]
    public void ThePackageOfAnotherInstallationGivesItsOwnThumbnails()
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            var fresh = Fresh(mix, own);
            string other = Directory.CreateDirectory(Path.Combine(mix, "other")).FullName;
            WritePackage(Path.Combine(other, "p.mix"), Turned(), PackageDate);
            StartOver(other, own);
            Assert.NotEqual(fresh.Pixels, Pixels());
        });

    [Fact]
    public void WhatBelongsToNoPackageIsDeleted()
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            WritePackage(Path.Combine(mix, "q.mix"), Tga, PackageDate);
            StartOver(mix, own);
            Assert.Equal(["p.th6", "p.th6.key", "q.th6", "q.th6.key"], Names(own));
            File.Delete(Path.Combine(mix, "q.mix"));
            File.WriteAllBytes(Path.Combine(own, "global.th6"), [1]);
            StartOver(mix, own);
            Assert.Equal(["p.th6", "p.th6.key"], Names(own));
        });

    // Another client (or a virus scanner) has the file open: this one makes its own thumbnails in memory and leaves the file.
    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Read)]
    public void AFileAnotherClientHoldsStaysAndTheThumbnailsAreThere(FileShare share)
        => WithFolders((mix, own) =>
        {
            if (!OperatingSystem.IsWindows()) return; // elsewhere an open file can be replaced
            string package = Path.Combine(mix, "p.mix"), path = Path.Combine(own, "p.th6");
            WritePackage(package, Tga, PackageDate);
            var before = Fresh(mix, own);
            WritePackage(package, Turned(), PackageDate.AddDays(1));
            byte[] made;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, share))
            {
                StartOver(mix, own);
                made = Pixels();
                Assert.NotEqual(before.Pixels, made);
            }
            Assert.Equal(["p.th6", "p.th6.key"], Names(own));
            Assert.Equal(before.File, File.ReadAllBytes(path));
            StartOver(mix, own);
            Assert.Equal(made, Pixels());
            Assert.NotEqual(before.File, File.ReadAllBytes(path));
        });

    // The new file is put in the place of the old one, not written into it, so a client that ends halfway leaves the old one: a
    // second name of the old file (a hard link) still has its bytes.
    [Fact]
    public void ANewFileIsNotWrittenIntoTheOldOne()
        => WithFolders((mix, own) =>
        {
            if (!OperatingSystem.IsWindows()) return;
            string package = Path.Combine(mix, "p.mix"), path = Path.Combine(own, "p.th6"), link = Path.Combine(mix, "old");
            WritePackage(package, Tga, PackageDate);
            byte[] old = Fresh(mix, own).File, described = File.ReadAllBytes(path + ".key");
            Assert.True(CreateHardLinkW(link, path, 0));
            Assert.True(CreateHardLinkW(link + ".key", path + ".key", 0));
            WritePackage(package, Turned(), PackageDate.AddDays(1));
            StartOver(mix, own);
            Assert.NotEqual(old, File.ReadAllBytes(path));
            Assert.NotEqual(described, File.ReadAllBytes(path + ".key"));
            Assert.Equal(old, File.ReadAllBytes(link));
            Assert.Equal(described, File.ReadAllBytes(link + ".key"));
        });

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string link, string file, nint security);

    // Clients that start, find no file or a whole one, and write theirs, all at once.
    [Fact]
    public void SeveralClientsAtOnceSeeOnlyWholeFiles()
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            byte[] whole = Fresh(mix, own).File;
            int found = 0, made = 0;
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, client =>
            {
                for (int round = 0; round < 100; round++)
                {
                    var files = new EnbThumbnailFiles(mix, own);
                    var file = files.GetFile("p.th6")!;
                    if (file.IsAvailable(0) && (round + client) % 3 != 0)
                    {
                        byte[] read = new byte[whole.Length + 1];
                        Assert.Equal(whole.Length, file.Read(read));
                        Assert.Equal(whole, read[..^1]);
                        Interlocked.Increment(ref found);
                        continue;
                    }
                    file.Create();
                    file.Open(2);
                    foreach (byte b in whole) file.Write([b]);
                    file.Close();
                    Assert.Equal(whole.Length, file.Size());
                    Interlocked.Increment(ref made);
                }
            });
            Assert.True(found > 0 && made > 0);
            StartOver(mix, own);
            Assert.Equal(["p.th6", "p.th6.key"], Names(own));
            Age(own);
            StartOver(mix, own);
            Assert.False(WrittenAgain(own, "p.th6"));
        });

    [Fact]
    public void WithoutAUserFolderTheThumbnailsAreInMemoryOnly()
        => WithFolders((mix, own) =>
        {
            Assert.Null(EnbThumbnailFiles.FolderOf(""));
            Assert.Equal(Path.Combine(own, "EnbNext", "Thumbnails"), EnbThumbnailFiles.FolderOf(own));
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            string[] here = Directory.GetFileSystemEntries(Directory.GetCurrentDirectory());
            StartOver(mix, null);
            Assert.NotEmpty(Pixels());
            Assert.Equal(["p.mix"], Names(mix));
            Assert.Equal(here, Directory.GetFileSystemEntries(Directory.GetCurrentDirectory()));
        });

    // 64 x 32, 24 bits, every pixel another.
    private static byte[] LargerTga()
        => [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 0, 32, 0, 24, 0, .. Enumerable.Range(0, 64 * 32 * 3).Select(i => (byte)(i * 37 + i / 192))];

    // 64 x 64, DXT1, with all its levels.
    private static byte[] Dds()
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write("DDS "u8);
        foreach (int v in new[] { 124, 0x000A1007, 64, 64, 2048, 0, 7 }) w.Write(v);
        for (int i = 0; i < 11; i++) w.Write(0);
        w.Write(32); w.Write(4); w.Write("DXT1"u8);
        for (int i = 0; i < 5; i++) w.Write(0);
        w.Write(0x00401008);
        for (int i = 0; i < 4; i++) w.Write(0);
        for (int side = 64, n = 0; side > 0; side /= 2)
            for (int block = Math.Max(1, side / 4) * Math.Max(1, side / 4) * 8; block > 0; block--) w.Write((byte)(n++ * 53 + n / 256));
        return s.ToArray();
    }

    /// <summary>Files made by an older client are used as long as the format is the same. When this is red because the thumbnail code gives
    /// something else now: raise Format in EnbThumbnailFiles and put the new checksum beside it.</summary>
    [Fact]
    public void TheFormatIsRaisedWhenTheThumbnailsChange()
        => WithFolders((mix, own) =>
        {
            foreach (var (package, name, data) in new[] { ("p.mix", "a.tga", LargerTga()), ("q.mix", "b.dds", Dds()) })
            {
                File.WriteAllBytes(Path.Combine(mix, package), Package(name, data));
                File.SetLastWriteTimeUtc(Path.Combine(mix, package), PackageDate);
            }
            StartOver(mix, own);
            Assert.NotNull(EnbThumbnailManager.Lookup("a.tga"));
            Assert.NotNull(EnbThumbnailManager.Lookup("b.dds"));
            byte[] made = [.. File.ReadAllBytes(Path.Combine(own, "p.th6")), .. File.ReadAllBytes(Path.Combine(own, "q.th6"))];
            Assert.Equal(EnbThumbnailFiles.FormatChecksum, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(made))[..16]);
        });

    [Fact]
    public void AFolderThatCannotBeMadeLeavesTheThumbnailsInMemory()
        => WithFolders((mix, own) =>
        {
            WritePackage(Path.Combine(mix, "p.mix"), Tga, PackageDate);
            File.WriteAllBytes(own, []); // a file where the folder should be
            StartOver(mix, own);
            Assert.NotEmpty(Pixels());
            Assert.Empty(File.ReadAllBytes(own));
        });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHostsStartKeepsItsThumbnailsOutOfTheInstallation()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) => WithFolders((_, root) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            string[] Dates() => [.. Directory.GetFiles(paths.MixFilesDirectory).Select(f => $"{f} {new FileInfo(f).Length} {File.GetLastWriteTimeUtc(f).Ticks}")];
            string[] before = Dates();
            try
            {
                var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
                var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
                string[]? written = null;
                for (int round = 0; round < 3; round++)
                {
                    long start = Stopwatch.GetTimestamp();
                    Assert.True(EnbRetailHost.Start(gl, files, paths.ClientExecutablePath, paths.MixFilesDirectory, 640, 480, root), EnbRetailHost.Diagnostic);
                    double whole = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    Assert.NotEmpty(Directory.GetFiles(root, "*.th6"));
                    // The thumbnail steps again over the files on the disk: what a start costs that finds them.
                    start = Stopwatch.GetTimestamp();
                    EnbThumbnailManager.FreeAll();
                    EnbThumbnailManager.MixfileFiles = new EnbThumbnailFiles(paths.MixFilesDirectory, root);
                    EnbThumbnailManager.CreateGlobal();
                    EnbRetailStaticMeshes.RegisterThumbnailPackages(paths.MixFilesDirectory);
                    double found = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    string[] state = State(root);
                    output.WriteLine($"start {whole:0} ms, the thumbnails from the files {found:0} ms, {state.Length} files, {Directory.GetFiles(root).Sum(f => new FileInfo(f).Length)} bytes");
                    Assert.NotEmpty(state);
                    Assert.Equal(written ?? state, state);
                    written = state;
                    Assert.True(EnbThumbnailManager.MakeOnDemand);
                    // A decal lies loose in the installation, in no package: its thumbnail is made when it is asked for.
                    Assert.NotNull(EnbThumbnailManager.Lookup("decal_0203.dds"));
                    EnbRetailHost.Stop();
                }
            }
            finally
            {
                EnbRetailHost.Stop();
            }
            Assert.Equal(before, Dates());
        }));
}
