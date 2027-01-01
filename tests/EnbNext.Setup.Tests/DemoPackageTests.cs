using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using EnbNext.App;
using Xunit;

namespace EnbNext.Setup.Tests;

/// <summary>A small package of the same make as the demo, with files of its own.</summary>
internal static class SmallDemo
{
    public static readonly (string Inner, string Path, byte[] Bytes)[] Files =
    [
        ("client.exe", "release/client.exe", Made(70_000, 1)),
        ("_A1", "Data/client/ini/basset.ini", Encoding.ASCII.GetBytes("[a]\r\nb=1\r\n")),
        ("Mss32.dll", "release/Mss32.dll", Made(32_768, 2)),
        ("MSS32.DLL", "EBCONFIG/MSS32.DLL", Made(40_001, 3)),
        ("empty.ini", "Data/client/ini/empty.ini", []),
        ("art.mix", "Data/client/mixfiles/art.mix", Made(200_000, 4)),
    ];

    // Each 32 KB begin as those before them, so that a block points back into the one before it.
    private static byte[] Made(int length, int seed)
    {
        byte[] bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        for (int i = 32768; i + 3 <= length; i += 32768) bytes.AsSpan(i - 32768, 3).CopyTo(bytes.AsSpan(i));
        return bytes;
    }

    public static (byte[] Package, DemoPackage Demo) Make(Func<byte[], byte[]>? spoil = null)
    {
        var all = new MemoryStream();
        all.Write(new byte[333]); // the program of the shell
        var pieces = new List<WisePiece>();
        foreach (var (name, files) in new[] { ("One.cab", Files[..3]), ("Two.cab", Files[3..5]), ("Three.cab", Files[5..]) })
        {
            byte[] cabinet = CabinetOf(files);
            if (spoil is not null) cabinet = spoil(cabinet);
            long at = all.Length;
            using (var deflate = new DeflateStream(all, CompressionLevel.Fastest, true)) deflate.Write(cabinet);
            pieces.Add(new(name, at, all.Length - at, cabinet.Length));
            all.Write(BitConverter.GetBytes(EnbUpdateFile.CrcOf(cabinet)));
        }

        byte[] package = all.ToArray();
        return (package, new(package.Length, Convert.ToHexStringLower(SHA256.HashData(package)), [.. pieces], [.. Files.Select(static f => new DemoFile(f.Inner, f.Path, f.Bytes.Length, EnbUpdateFile.CrcOf(f.Bytes)))]));
    }

    private static byte[] CabinetOf((string Inner, string Path, byte[] Bytes)[] files)
    {
        byte[] plain = [.. files.SelectMany(static f => f.Bytes)];
        var blocks = new MemoryStream();
        int count = 0;
        for (int at = 0; at < plain.Length; at += 32768, count++)
        {
            int length = Math.Min(32768, plain.Length - at), had = Math.Min(32768, at);
            byte[] packed = WithWindow(plain.AsSpan(at - had, had), plain.AsSpan(at, length));
            blocks.Write(new byte[4]);
            blocks.Write(BitConverter.GetBytes((ushort)(packed.Length + 2)));
            blocks.Write(BitConverter.GetBytes((ushort)length));
            blocks.Write("CK"u8);
            blocks.Write(packed);
        }

        var names = new MemoryStream();
        int offset = 0;
        foreach (var f in files)
        {
            names.Write(BitConverter.GetBytes(f.Bytes.Length));
            names.Write(BitConverter.GetBytes(offset));
            names.Write(new byte[2]);
            names.Write(BitConverter.GetBytes((ushort)((2002 - 1980) << 9 | 8 << 5 | 29)));
            names.Write(BitConverter.GetBytes((ushort)(6 << 11 | 52 << 5)));
            names.Write(new byte[2]);
            names.Write(Encoding.Latin1.GetBytes(f.Inner + "\0"));
            offset += f.Bytes.Length;
        }

        var all = new MemoryStream();
        int first = 36 + 8, data = first + (int)names.Length;
        all.Write("MSCF"u8);
        all.Write(new byte[4]);
        all.Write(BitConverter.GetBytes(data + (int)blocks.Length));
        all.Write(new byte[4]);
        all.Write(BitConverter.GetBytes(first));
        all.Write(new byte[4]);
        all.Write([3, 1]);
        all.Write(BitConverter.GetBytes((ushort)1));
        all.Write(BitConverter.GetBytes((ushort)files.Length));
        all.Write(new byte[6]);
        all.Write(BitConverter.GetBytes(data));
        all.Write(BitConverter.GetBytes((ushort)count));
        all.Write(BitConverter.GetBytes((ushort)1));
        names.WriteTo(all);
        blocks.WriteTo(all);
        return all.ToArray();
    }

    // A block with one copy out of the 32 KB before it, by the fixed codes: .NET cannot pack with a window of before.
    private static byte[] WithWindow(ReadOnlySpan<byte> before, ReadOnlySpan<byte> plain)
    {
        var bits = new Bits();
        bits.Put(1, 1);
        bits.Put(1, 2);
        int at = 0;
        if (before.Length == 32768 && plain.Length > 4 && plain[..3].SequenceEqual(before[..3]))
        {
            bits.Code(257 - 256, 7); // three bytes ...
            bits.Code(29, 5);        // ... from 24577 and more before
            bits.Put(32768 - 24577, 13);
            at = 3;
        }

        foreach (byte b in plain[at..])
            if (b < 144) bits.Code(0x30 + b, 8);
            else bits.Code(0x190 + b - 144, 9);
        bits.Code(0, 7);
        return bits.ToArray();
    }

    private sealed class Bits
    {
        private readonly List<byte> _bytes = [];
        private int _used = 8;

        public void Put(int value, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_used == 8) (_used, _) = (0, Add());
                _bytes[^1] |= (byte)((value >> i & 1) << _used++);
            }
        }

        private int Add()
        {
            _bytes.Add(0);
            return 0;
        }

        public void Code(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--) Put(value >> i & 1, 1);
        }

        public byte[] ToArray() => [.. _bytes];
    }
}

public sealed class DemoPackageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("enbnext-setup-").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void EveryFileComesOut()
    {
        var (package, demo) = SmallDemo.Make();
        long done = 0;
        demo.Unpack(new MemoryStream(package), _folder, n => done += n, default);
        foreach (var (_, path, bytes) in SmallDemo.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_folder, path)));
        Assert.Equal(demo.Unpacked, done);
        Assert.Equal(SmallDemo.Files.Length, Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(new DateTime(2002, 8, 29, 6, 52, 0), File.GetLastWriteTime(Path.Combine(_folder, "release", "client.exe")));
    }

    [Theory]
    [InlineData(5)]     // in the package
    [InlineData(70)]    // a name
    [InlineData(40000)] // what is packed
    public void OneThatIsDamagedIsNotTaken(int at)
    {
        var (package, demo) = SmallDemo.Make();
        package[333 + at] ^= 0x10;
        Assert.ThrowsAny<InvalidDataException>(() => demo.Unpack(new MemoryStream(package), _folder, static _ => { }, default));
    }

    [Fact]
    public void AFileThatIsAnotherOneIsNotTaken()
    {
        var (package, _) = SmallDemo.Make(static cabinet => { cabinet[^40] ^= 1; return cabinet; });
        var right = SmallDemo.Make().Demo;
        Assert.ThrowsAny<InvalidDataException>(() => right.Unpack(new MemoryStream(package), _folder, static _ => { }, default));
    }

    [Fact]
    public void TheTableOfTheRealOneIsWhole()
    {
        var demo = DemoPackage.Known;
        Assert.Equal((1163, 1_130_270_149L, 64), (demo.Files.Count, demo.Length, demo.Sha256.Length));
        Assert.Equal(1163, demo.Files.Select(static f => f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(demo.Files, static f => Assert.NotNull(EnbUpdateFile.Plain(f.Path)));
    }

    /// <summary>Only where the file lies: ENBNEXT_DEMO names it.</summary>
    [Fact]
    public void TheRealOneComesOutWhole()
    {
        if (Environment.GetEnvironmentVariable("ENBNEXT_DEMO") is not { Length: > 0 } path) return;
        using var package = File.OpenRead(path);
        long done = 0;
        DemoPackage.Known.Unpack(package, _folder, n => done += n, default);
        Assert.Equal(DemoPackage.Known.Unpacked, done);
    }
}
