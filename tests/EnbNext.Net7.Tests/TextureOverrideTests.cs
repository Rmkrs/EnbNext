using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

[Trait("Category", "Fast")]
public sealed class TextureOverrideTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "texture-pack-" + Guid.NewGuid().ToString("N"));
    public TextureOverrideTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, true);
    [Theory]
    [InlineData("missing")]
    [InlineData("corrupt")]
    [InlineData("dimensions")]
    public void InvalidPairFallsBackAsAWhole(string failure)
    {
        Pair(8);
        string path = Path.Combine(directory, "SHIP_ALL.dds");
        if (failure == "missing") File.Delete(path);
        if (failure == "corrupt") File.WriteAllBytes(path, [1, 2, 3]);
        if (failure == "dimensions") File.WriteAllBytes(path, Dds(4));
        var pack = new EnbTextureOverridePack(directory);
        Assert.Null(pack.ResolveThumbnail("ship_all.tga"));
        Assert.False(pack.TryRead("ship_all.tga", false, out _, out _));
        Assert.False(pack.TryRead("ship_all.tga", true, out _, out _));
        Assert.NotEmpty(pack.Diagnostics);
    }
    [Theory]
    [InlineData("../ship_all.tga")]
    [InlineData("folder\\ship_all.tga")]
    [InlineData("C:ship_all.tga")]
    [InlineData("ship_all.png")]
    public void LogicalNamesCannotSelectPaths(string name)
    {
        Pair(4); var pack = new EnbTextureOverridePack(directory);
        Assert.False(pack.TryRead(name, false, out _, out _));
    }
    [Fact]
    public void NoFolderIsClassicAndRequiresNoInstallation()
    {
        var pack = new EnbTextureOverridePack(Path.Combine(directory, "absent"));
        Assert.False(pack.TryRead("ship_all.tga", false, out _, out _));
        Assert.Null(pack.ResolveThumbnail("ship_all.tga")); Assert.Empty(pack.Diagnostics);
    }
    private void Pair(int size)
    {
        File.WriteAllBytes(Path.Combine(directory, "ship_all.TGA"), Tga(size));
        File.WriteAllBytes(Path.Combine(directory, "SHIP_ALL.dds"), Dds(size));
    }
    private static byte[] Tga(int size)
    {
        var b = new byte[18 + size * size * 4]; b[2] = 2; b[12] = (byte)size; b[14] = (byte)size; b[16] = 32; b[17] = 40;
        for (int i = 18; i < b.Length; i += 4) { b[i + 2] = 255; b[i + 3] = 255; }
        return b;
    }
    private static byte[] Dds(int size)
    {
        var b = new byte[128 + size * size / 2];
        void W(int i, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(i), v);
        W(0, 0x20534444); W(4, 124); W(8, 0x81007); W(12, (uint)size); W(16, (uint)size); W(28, 1);
        W(76, 32); W(80, 4); W(84, 0x31545844); W(108, 0x1000);
        for (int i = 128; i < b.Length; i += 8) { b[i + 1] = 0xf8; }
        return b;
    }
}
