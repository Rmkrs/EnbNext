using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRetailFileClassSeekTests
{
    [Fact]
    public void SeekPastEndMovesThePointerAsSetFilePointer()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enbnext-rr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // A chunk whose header claims 10 bytes, of which the file holds 2.
            var bytes = new byte[10];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x1F);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 10);
            File.WriteAllBytes(Path.Combine(dir, "short.w3d"), bytes);
            var file = new EnbRetailFileFactory(new EnbRetailFileResolver(dir, null)).GetFile("short.w3d")!;
            Assert.Equal(1, file.Open(1));
            var loader = new EnbChunkLoadClass(file);
            Assert.True(loader.OpenChunk());
            // A loose file has no bias (Size was not asked): SetFilePointer moves past the end, so the chunk seek moves
            // by all 5; a target before the start fails (-1) and the pointer stays.
            Assert.Equal(5, loader.Seek(5));
            Assert.Equal(13, file.Tell());
            Assert.Equal(5, loader.PositionInChunk[1]);
            Assert.Equal(-1, file.Seek(-20, 1));
            Assert.Equal(13, file.Tell());
            file.Close();
        }
        finally { Directory.Delete(dir, true); }
    }
}
