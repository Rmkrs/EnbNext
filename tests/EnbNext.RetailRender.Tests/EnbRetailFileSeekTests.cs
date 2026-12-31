using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRetailFileSeekTests
{
    [Fact]
    public void AllThreeOriginsAsSetFilePointer()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enbnext-rr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "hundred.tga"), new byte[100]);
            var file = new EnbRetailFileFactory(new EnbRetailFileResolver(dir, null)).GetFile("hundred.tga")!;
            Assert.Equal(1, file.Open(1));
            file.Seek(-26, 2);
            Assert.Equal(74, file.Tell());
            file.Seek(10, 0);
            Assert.Equal(10, file.Tell());
            file.Seek(5, 1);
            Assert.Equal(15, file.Tell());
            // A loose file has no bias: a target before the start fails (-1) and the pointer stays; past the end is
            // allowed; any other origin fails.
            Assert.Equal(-1, file.Seek(-200, 2));
            Assert.Equal(15, file.Tell());
            Assert.Equal(120, file.Seek(20, 2));
            Assert.Equal(-1, file.Seek(0, 3));
            file.Close();
        }
        finally { Directory.Delete(dir, true); }
    }
}
