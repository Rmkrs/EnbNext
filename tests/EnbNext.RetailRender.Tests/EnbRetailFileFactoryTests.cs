using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRetailFileFactoryTests
{
    [Fact]
    public void LooseFileReadsInOrderAndSeeks()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enbnext-rr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "a.w3d"), [1, 2, 3, 4, 5, 6]);
            var factory = new EnbRetailFileFactory(new EnbRetailFileResolver(dir, null));
            var file = factory.GetFile("a.w3d")!;
            Assert.True(file.IsAvailable(0));
            Assert.Equal(1, file.Open(1));
            var two = new byte[2];
            Assert.Equal(2, file.Read(two)); Assert.Equal([1, 2], two);
            file.Seek(2, 1);
            Assert.Equal(2, file.Read(two)); Assert.Equal([5, 6], two);
            Assert.Equal(0, file.Read(two));
            // 006846C0 hands origin 3 to SetFilePointer, which fails: -1.
            Assert.Equal(-1, file.Seek(0, 3));
            file.Close();
            factory.ReturnFile(file);
            var missing = factory.GetFile("b.w3d")!;
            Assert.False(missing.IsAvailable(0));
            Assert.Equal(0, missing.Open(1));
        }
        finally { Directory.Delete(dir, true); }
    }

    [InstalledRetailFact]
    public void InstalledFileWalksChunkByChunk()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!,
            EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory));
        Assert.True(resolver.TryRead("tsi08a.w3d", out var bytes, out _, out _));
        var chunks = new List<(uint Id, bool Container, uint Length)>();
        for (int at = 0; at < bytes.Length; at += 8 + (int)chunks[^1].Length)
        {
            uint length = BitConverter.ToUInt32(bytes, at + 4);
            chunks.Add((BitConverter.ToUInt32(bytes, at), length >> 31 != 0, length & 0x7FFFFFFF));
        }

        var file = new EnbRetailFileFactory(resolver).GetFile("tsi08a.w3d")!;
        Assert.True(file.IsAvailable(0));
        Assert.Equal(1, file.Open(1));
        var loader = new EnbChunkLoadClass(file);
        var walked = new List<(uint Id, bool Container, uint Length)>();
        while (loader.OpenChunk())
        {
            walked.Add((loader.CurChunkId(), (loader.ChunkLengths[1] & EnbChunkLoadClass.ContainsSubChunksBit) != 0, loader.CurChunkLength()));
            loader.CloseChunk();
        }
        file.Close();
        Assert.NotEmpty(chunks);
        Assert.Equal(chunks, walked);
    }
}
