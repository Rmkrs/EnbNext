using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

// MixFileFactoryClass (vtable 00B14A30): 009D7A60, 009D8030, 009D80E0, 009D7E20, 009D7D50.
public sealed class EnbRetailMixFileFactoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "enb-mix-" + Guid.NewGuid().ToString("N"));

    public EnbRetailMixFileFactoryTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    // A MIX1 package: header (magic, directory offset, names offset), data, the directory (count, entries sorted by
    // CRC), the name table (count, per name a length byte and the name with its NUL).
    private string WritePackage(string name, params (string Name, byte[] Data)[] members)
    {
        var data = new MemoryStream();
        var entries = new List<(uint Crc, int Offset, int Size)>();
        foreach (var (n, d) in members)
        {
            entries.Add((EnbW3DAssetManager.HashName(n), 12 + (int)data.Length, d.Length));
            data.Write(d);
        }
        entries.Sort((a, b) => a.Crc.CompareTo(b.Crc));
        int dirOffset = 12 + (int)data.Length;
        int namesOffset = dirOffset + 4 + 12 * entries.Count;
        var out_ = new MemoryStream();
        var w = new BinaryWriter(out_);
        w.Write(EnbMixFileFactoryClass.Mix1Magic);
        w.Write(dirOffset);
        w.Write(namesOffset);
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
        string path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, out_.ToArray());
        return path;
    }

    private static byte[] ReadAll(IEnbFileClass file)
    {
        var buffer = new byte[file.Size()];
        Assert.Equal(1, file.Open(1));
        Assert.Equal(buffer.Length, file.Read(buffer));
        file.Close();
        return buffer;
    }

    [Fact]
    public void APackageLoadsItsDirectoryAndBiasesMembers()
    {
        WritePackage("p.mix", ("a.tga", [1, 2, 3]), ("B.dds", [4, 5]), ("c.th6", [6]));
        var mix = new EnbMixFileFactoryClass("p.mix", new EnbRawFileFactory(_dir));
        Assert.True(mix.IsValid);
        Assert.Equal(3, mix.FileCount);
        Assert.Equal(3, mix.SubBlocks.VectorMax);
        Assert.Equal(0, mix.BaseOffset);
        Assert.Equal(1000, mix.Names.GrowthStep);
        Assert.Equal(new byte[] { 4, 5 }, ReadAll(mix.GetFile("b.dds")!));
        Assert.Equal(new byte[] { 1, 2, 3 }, ReadAll(mix.GetFile("A.TGA")!));
        Assert.Equal(new byte[] { 6 }, ReadAll(mix.GetFile("c.th6")!));
        Assert.Null(mix.GetFile("missing.tga"));
    }

    [Fact]
    public void TheNameTableFillsTheCallersVector()
    {
        WritePackage("p.mix", ("a.tga", [1]), ("b.dds", [2]));
        var mix = new EnbMixFileFactoryClass("p.mix", new EnbRawFileFactory(_dir));
        var names = new EnbDynamicVectorClass<string> { GrowthStep = 1000 };
        Assert.True(mix.GetNames(names));
        Assert.Equal(2, names.ActiveCount);
        Assert.Equal(1000, names.VectorMax);
        Assert.Equal("a.tga", names.Vector![0]);
        Assert.Equal("b.dds", names.Vector[1]);
    }

    [Fact]
    public void AMissingOrForeignPackageStaysInvalid()
    {
        var missing = new EnbMixFileFactoryClass("none.mix", new EnbRawFileFactory(_dir));
        Assert.False(missing.IsValid);
        Assert.Null(missing.GetFile("a.tga"));
        Assert.False(missing.GetNames(new EnbDynamicVectorClass<string>()));

        File.WriteAllBytes(Path.Combine(_dir, "bad.mix"), [(byte)'M', (byte)'I', (byte)'X', (byte)'2', 0, 0, 0, 0, 0, 0, 0, 0]);
        var bad = new EnbMixFileFactoryClass("bad.mix", new EnbRawFileFactory(_dir));
        Assert.False(bad.IsValid);
        Assert.Equal(0, bad.SubBlocks.VectorMax);
        Assert.Null(bad.GetFile("a.tga"));
    }

    [Fact]
    public void AShortDirectoryInvalidatesAndEmptiesIt()
    {
        string path = WritePackage("p.mix", ("a.tga", [1]));
        byte[] bytes = File.ReadAllBytes(path);
        int dir = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(dir), 1000);
        File.WriteAllBytes(path, bytes);
        var mix = new EnbMixFileFactoryClass("p.mix", new EnbRawFileFactory(_dir));
        Assert.False(mix.IsValid);
        Assert.Equal(1000, mix.FileCount);
        Assert.Equal(0, mix.SubBlocks.VectorMax);
    }

    [Fact]
    public void ReturnedFilesAreClosedAndThePackageCanBeReplaced()
    {
        string path = WritePackage("p.mix", ("a.tga", [7, 8]));
        var mix = new EnbMixFileFactoryClass("p.mix", new EnbRawFileFactory(_dir));
        var file = mix.GetFile("a.tga")!;
        Assert.Equal(1, file.Open(1));
        mix.ReturnFile(file);
        File.Delete(path);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void TheDestructorEmptiesTheFactory()
    {
        WritePackage("p.mix", ("a.tga", [1]));
        var mix = new EnbMixFileFactoryClass("p.mix", new EnbRawFileFactory(_dir));
        mix.Destruct();
        Assert.Equal(0, mix.SubBlocks.VectorMax);
        Assert.False(mix.SubBlocks.IsAllocated);
        Assert.Equal("", mix.MixFileName);
        Assert.Null(mix.GetFile("a.tga"));
    }
}
