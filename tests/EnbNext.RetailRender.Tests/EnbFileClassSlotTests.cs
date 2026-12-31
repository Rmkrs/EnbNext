using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>RawFileClass (vtable 00B154C0) slots: Write 009E7B20 / 00684540, File_Name 00683DF0, Seek 009E7B40 /
/// 006846C0, Size 006848F0, Bias 00684BE0; and the factory file of 004E57A0 (a loose raw file, or the package's raw
/// file biased to the member by 009D8030).</summary>
public sealed class EnbFileClassSlotTests
{
    private static string Scratch()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enbnext-rr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void WriteOnAClosedFileOpensItForWritingAndClosesIt()
    {
        string dir = Scratch();
        try
        {
            string path = Path.Combine(dir, "out.bin");
            var file = new EnbRawFileClass(path);
            Assert.Equal(path, file.FileName());
            Assert.Equal(3, file.Write(new byte[] { 1, 2, 3 }));
            Assert.Equal(2, file.Rights);
            Assert.False(file.IsOpen);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            // A file open for reading: WriteFile fails, 0 bytes.
            Assert.Equal(1, file.Open(1));
            Assert.Equal(0, file.Write(new byte[] { 9 }));
            file.Close();
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void UnbiasedSeekIsSetFilePointer()
    {
        string dir = Scratch();
        try
        {
            string path = Path.Combine(dir, "four.bin");
            File.WriteAllBytes(path, [1, 2, 3, 4]);
            var file = new EnbRawFileClass(path);
            Assert.Equal(-1, file.Seek(0, 0));
            Assert.Equal(1, file.Open(1));
            Assert.Equal(10, file.Seek(10, 0));
            Assert.Equal(0, file.Read(new byte[2]));
            Assert.Equal(-1, file.Seek(-20, 1));
            Assert.Equal(10, file.Tell());
            Assert.Equal(-1, file.Seek(0, 3));
            Assert.Equal(2, file.Seek(-2, 2));
            var two = new byte[2];
            Assert.Equal(2, file.Read(two));
            Assert.Equal(new byte[] { 3, 4 }, two);
            file.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void SizeSetsTheBiasLengthAndSeeksThenStayInside()
    {
        string dir = Scratch();
        try
        {
            string path = Path.Combine(dir, "four.bin");
            File.WriteAllBytes(path, [1, 2, 3, 4]);
            var file = new EnbRawFileClass(path);
            Assert.Equal(4, file.Size());
            Assert.Equal(4, file.BiasLength);
            Assert.Equal(1, file.Open(1));
            Assert.Equal(4, file.Seek(10, 0));
            Assert.Equal(0, file.Seek(-20, 1));
            Assert.Equal(0, file.Seek(0, 3));
            file.Close();

            var missing = new EnbRawFileClass(Path.Combine(dir, "none.bin"));
            Assert.Equal(0, missing.Size());
            Assert.Equal(0, missing.BiasLength);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void BiasNarrowsReadsAndSeeks()
    {
        string dir = Scratch();
        try
        {
            string path = Path.Combine(dir, "five.bin");
            File.WriteAllBytes(path, [1, 2, 3, 4, 5]);
            var file = new EnbRawFileClass(path);
            file.Bias(2, 2);
            Assert.Equal(2, file.BiasStart);
            Assert.Equal(2, file.BiasLength);
            Assert.Equal(1, file.Open(1));
            Assert.Equal(0, file.Tell());
            var four = new byte[4];
            Assert.Equal(2, file.Read(four));
            Assert.Equal(new byte[] { 3, 4, 0, 0 }, four);
            Assert.Equal(1, file.Seek(-1, 2));
            Assert.Equal(0, file.Seek(0, 3));
            file.Close();
            file.Bias(0, 0);
            Assert.Equal(0, file.BiasStart);
            Assert.Equal(-1, file.BiasLength);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void DateOutsideTheDosRangeIsZero()
    {
        Assert.Equal(0u, EnbRawFileClass.DosDateTime(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.NotEqual(0u, EnbRawFileClass.DosDateTime(new DateTime(2003, 6, 1, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void FactoryFileOfAMissingNameIsNamedByTheLastSearchDirectory()
    {
        string dir = Scratch();
        try
        {
            var file = new EnbRetailFileFactory(new EnbRetailFileResolver(dir, null)).GetFile("nothere.w3d")!;
            Assert.False(file.IsAvailable(0));
            Assert.EndsWith("output" + Path.DirectorySeparatorChar + "nothere.w3d", file.FileName());
            Assert.Equal(0, file.Open(1));
            Assert.Equal(-1, file.Seek(0, 0));
            Assert.Equal(0, file.Size());
        }
        finally { Directory.Delete(dir, true); }
    }

    [InstalledRetailFact]
    public void PackageMemberIsTheBiasedPackageFile()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!,
            EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory));
        Assert.True(resolver.TryRead("tsi08a.w3d", out var bytes, out var package, out var loose));
        Assert.Null(loose);
        var file = new EnbRetailFileFactory(resolver).GetFile("tsi08a.w3d")!;
        Assert.True(file.IsAvailable(0));
        Assert.Equal(package!.ArchivePath, file.FileName());
        Assert.Equal(bytes.Length, file.Size());
        Assert.Equal(1, file.Open(1));
        Assert.Equal(0, file.Seek(-1, 0));
        Assert.Equal(bytes.Length, file.Seek(bytes.Length + 5, 0));
        Assert.Equal(0, file.Seek(0, 3));
        var head = new byte[8];
        Assert.Equal(8, file.Read(head));
        Assert.Equal(bytes.AsSpan(0, 8).ToArray(), head);
        Assert.Equal(0, file.Write(head));
        Assert.Equal(EnbRawFileClass.DosDateTime(File.GetLastWriteTimeUtc(package.ArchivePath)), file.GetDateTime());
        file.Close();

        // The same bytes whatever the pieces are, and none of them kept: a file object of a member takes no memory of the member's size.
        string large = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!.Resources.First(r => r.DataLength > 500000).Name;
        Assert.True(resolver.TryRead(large, out bytes, out _, out _));
        file = new EnbRetailFileFactory(resolver).GetFile(large)!;
        var whole = new byte[bytes.Length];
        Assert.Equal(bytes.Length, file.Read(whole));       // closed: opened for the read
        Assert.Equal(bytes, whole);
        Assert.False(file.IsOpen);
        file.Open(1);
        var random = new Random(3);
        Array.Clear(whole);
        for (int at = 0; at < whole.Length;)
        {
            int piece = random.Next(4) == 0 ? random.Next(9000) : random.Next(40);
            int got = file.Read(whole.AsSpan(at, Math.Min(piece, whole.Length - at)));
            at += got;
            if (random.Next(20) != 0) continue;
            int back = Math.Max(0, at - random.Next(12000));   // back, and on from there
            Assert.Equal(back, file.Seek(back, 0));
            whole.AsSpan(back, at - back).Clear();
            at = back;
        }
        Assert.Equal(bytes, whole);
        Assert.Equal(0, file.Read(new byte[10]));           // at the end
        file.Close();
        var files = new EnbRetailFileFactory(resolver);
        Assert.True(files.GetFile(large)!.IsAvailable(0));   // the listings of the folders are made once
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(files.GetFile(large)!.IsAvailable(0));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 1, 8000);
    }
}
