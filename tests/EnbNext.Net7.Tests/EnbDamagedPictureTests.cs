using System.Buffers.Binary;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Damaged pictures: the two readers of WW3D, Targa and DDS (as textures and as
/// thumbnails). Nothing is thrown, every file ends, and none takes much memory. In a process of its own.</summary>
[Collection(EnbSharedGlobalsCollection.Name)] // for what the process of its own does
public sealed class EnbDamagedPictureTests
{
    internal static byte[] Tga(byte type, int w, int h, byte bits, byte descriptor, byte[] body, int map = 0, byte mapBits = 0, int first = 0)
    {
        var b = new byte[18 + 3];
        b[0] = 3;
        b[1] = (byte)(map > 0 ? 1 : 0);
        b[2] = type;
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(3), (short)first);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(5), (short)map);
        b[7] = mapBits;
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(12), (short)w);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(14), (short)h);
        b[16] = bits;
        b[17] = descriptor;
        return [.. b, .. Ramp(map * (mapBits / 8)), .. body];
    }

    internal static byte[] Ramp(int n) => [.. Enumerable.Range(0, n).Select(i => (byte)(i * 7 + 3))];

    private static byte[] Runs(int pixels, int bytes)
    {
        var b = new List<byte>();
        for (int left = pixels, i = 0; left > 0; i++)
        {
            int n = Math.Min(left, 1 + i * 5 % 9);
            b.Add((byte)(n - 1 | (i % 2 == 0 ? 0x80 : 0)));
            b.AddRange(Ramp((i % 2 == 0 ? 1 : n) * bytes));
            left -= n;
        }
        return [.. b];
    }

    internal static byte[] Dds(uint fourCC, int w, int h, int mips, uint flags = 4, uint caps2 = 0, int bytes = 0)
    {
        var header = new byte[0x7C];
        void D(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at), v);
        D(0, 0x7C); D(4, 0x21007); D(8, (uint)h); D(0xC, (uint)w); D(0x18, (uint)mips); D(0x48, 0x20); D(0x4C, flags); D(0x50, fourCC);
        if (flags == 0x41) { D(0x54, 32); D(0x58, 0xFF0000); D(0x5C, 0xFF00); D(0x60, 0xFF); D(0x64, 0xFF000000); }
        D(0x68, 0x1000); D(0x6C, caps2);
        int total = 0, size = w / 4 * (h / 4) * (fourCC == 0x31545844 ? 8 : 16);
        for (int i = 0; i < mips; i++) { total += size; if (size > 0x10) size >>= 2; }
        return [.. "DDS "u8, .. header, .. Ramp(bytes > 0 ? bytes : total)];
    }

    /// <summary>One whole file of each kind.</summary>
    internal static (string Name, byte[] File)[] Whole() =>
    [
        ("cube.dds", Dds(0, 4, 4, 1, 0x41, 0xFC00, 6 * 64)),
        ("dxt1.dds", Dds(0x31545844, 64, 32, 7)),
        ("dxt5.dds", Dds(0x35545844, 32, 32, 6)),
        ("dxt3.dds", Dds(0x33545844, 16, 16, 5)),
        ("32.tga", Tga(2, 16, 8, 32, 0x28, Ramp(512))),
        ("24.tga", Tga(2, 16, 8, 24, 0x10, Ramp(384))),
        ("16.tga", Tga(2, 8, 8, 16, 0, Ramp(128))),
        ("8.tga", Tga(1, 16, 8, 8, 0x20, Ramp(128), 256, 24)),
        ("8first.tga", Tga(1, 16, 8, 8, 0, Ramp(128), 100, 32, 20)),
        ("grey.tga", Tga(3, 8, 8, 8, 0, Ramp(64))),
        ("rle.tga", Tga(10, 32, 16, 32, 0, [.. Enumerable.Repeat(Runs(32, 4), 16).SelectMany(r => r)])),
        ("rle8.tga", Tga(9, 32, 16, 8, 0x30, [.. Enumerable.Repeat(Runs(32, 1), 16).SelectMany(r => r)], 256, 24)),
    ];

    /// <summary>Headers of pictures the file cannot hold: gigabytes, or sizes whose product goes round to a small one.</summary>
    private static (string Name, byte[] File)[] TooLarge() =>
    [
        ("large.dds", Dds(0, 0x8000, 0x8000, 1, 0x41, 0, 64)),
        ("round.dds", Dds(0, 0x40000000, 4, 1, 0x41, 0, 64)),
        ("large.tga", Tga(2, 15000, 15000, 32, 0, Ramp(100))),
        ("largerle.tga", Tga(10, 15000, 15000, 32, 0, Ramp(100))),
    ];

    [InstalledRetailFact]
    public void A_picture_its_file_cannot_hold_is_refused_before_it_is_made()
    {
        foreach (var (name, file) in TooLarge())
            for (int i = 0; i < 2; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                var files = new One { Name = name, Bytes = file };
                if (name.EndsWith("tga", StringComparison.Ordinal)) Assert.NotEqual(0, new EnbTargaImage(files).Load(name, 1, false));
                if (name.EndsWith("dds", StringComparison.Ordinal)) Assert.Null(new EnbDdsImage(files, name, 0).LevelSizes);
                if (i == 1) Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 4 << 20, name);
            }
    }

    private static IEnumerable<(string Name, byte[] File)> Files()
    {
        var random = new Random(16);
        foreach (var file in TooLarge()) yield return file;
        foreach (var (name, whole) in Whole())
        {
            for (int n = 1; n < whole.Length; n = n < 200 ? n + 1 : n + random.Next(1, 40)) yield return (name, whole[..n]);
            int head = Math.Min(whole.Length, name.EndsWith("dds", StringComparison.Ordinal) ? 0x80 : 64);
            for (int at = 0; at < head; at++)
                foreach (byte v in (byte[])[0, 1, 0x7F, 0x80, 0xFF, (byte)(whole[at] + 1)])
                {
                    var file = (byte[])whole.Clone();
                    file[at] = v;
                    yield return (name, file);
                }
            for (int i = 0; i < 300; i++)
            {
                var file = (byte[])whole.Clone();
                for (int k = random.Next(1, 9); k > 0; k--)
                {
                    // Half of them in the header; now and then a whole number.
                    int at = random.Next(random.Next(2) == 0 ? head : file.Length);
                    if (random.Next(3) == 0 && at + 4 <= file.Length) BitConverter.TryWriteBytes(file.AsSpan(at), random.Next(3) switch { 0 => random.Next(300), 1 => -1, _ => random.Next() });
                    else file[at] = (byte)random.Next(256);
                }
                yield return (name, i % 7 == 0 ? file[..random.Next(1, file.Length)] : file);
            }
        }
    }

    /// <summary>What the process of its own does.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static void LoadThemAll()
    {
        var faults = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int count = 0, targa = 0, dds = 0;
        long most = 0, slowest = 0;
        string mostName = "", slowestName = "", now = "", stage = "";
        long since = Environment.TickCount64;
        using var watch = new Timer(_ =>
        {
            if (Environment.TickCount64 - Volatile.Read(ref since) < 10000) return;
            Console.WriteLine("fault " + stage + " does not end: " + now);
            Environment.Exit(3);
        }, null, 1000, 1000);
        void Do(string what, Action work)
        {
            stage = what;
            long bytes = GC.GetAllocatedBytesForCurrentThread(), t = Environment.TickCount64;
            Volatile.Write(ref since, t);
            try { work(); }
            catch (Exception e)
            {
                string key = what + " " + e.GetType().Name + " " + string.Join(" < ", (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("EnbNext")).Take(3).Select(l => l.Trim().Split(" in ")[0]));
                faults.TryAdd(key, now);
            }
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            if (bytes > most) (most, mostName) = (bytes, what + " " + now);
            t = Environment.TickCount64 - t;
            if (t > slowest) (slowest, slowestName) = (t, what + " " + now);
        }
        EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var files = new One();
            if (!EnbRetailHost.Start(gl, files, EnbOneRetailHostTests.ClientExecutable, null, 640, 480)) throw new InvalidOperationException(EnbRetailHost.Diagnostic);
            var dx8 = EnbRetailHost.Current!.Dx8;
            foreach (var (name, file) in Files())
            {
                count++;
                now = name + " " + Convert.ToHexString(file.AsSpan(0, Math.Min(file.Length, 160)));
                bool image = name.EndsWith("tga", StringComparison.Ordinal), blocks = name.EndsWith("dds", StringComparison.Ordinal);
                (files.Name, files.Bytes) = (name, file);
                string asked = name[..^3] + "tga";
                if (image)
                    Do("targa", () =>
                    {
                        var reader = new EnbTargaImage(files);
                        reader.SetPalette(new byte[1024]);
                        if (reader.Load(name, 1, true) == 0) targa++;
                        reader.Close();
                    });
                else
                    foreach (int reduction in (int[])[0, 1, 3])
                        Do("dds", () =>
                        {
                            var reader = new EnbDdsImage(files, asked, reduction);
                            if (reader.LevelSizes is null || !reader.LoadData()) return;
                            dds++;
                            for (int level = 0; level < reader.Levels; level++)
                                foreach (var (format, turn) in ((int, bool)[])[(2, false), (7, true), (reader.Format, false), (reader.Format, true)])
                                {
                                    int w = reader.LevelWidth(level), h = reader.LevelHeight(level), pitch = format == reader.Format ? (w + 3) / 4 * 16 : w * 4;
                                    if ((long)w * h > 1 << 24) continue;
                                    reader.CopyLevel(level, format, w, h, new byte[Math.Max(16, pitch * (h + 3))], pitch, turn ? new(30f, 0.1f, 0f) : default);
                                }
                        });
                Do("texture", () =>
                {
                    var texture = new EnbTextureClass(dx8, asked, 0, 0, false) { AllowCompression = blocks };
                    texture.LoadForeground();
                    texture.ReleaseRef();
                });
                Do("thumbnail", () => EnbThumbnailManager.MakeRecord(new EnbThumbnailManager("made up", "made up.mix"), asked));
            }
        });
        foreach (var (key, value) in faults) Console.WriteLine("fault " + key + " : " + value);
        Console.WriteLine($"most {most} {mostName}");
        Console.WriteLine($"slowest {slowest} {slowestName}");
        Console.WriteLine($"pictures {count} {targa} {dds} {most}");
    }

    private sealed class One : IEnbFileFactory
    {
        public string Name = "";
        public byte[] Bytes = [];
        public IEnbFileClass? GetFile(string name) => new EnbRetailStaticMeshesTests.Files(Name, Bytes).GetFile(name);
        public void ReturnFile(IEnbFileClass file) { }
    }

    [InstalledRetailFact]
    public void A_damaged_picture_ends_nothing()
    {
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-picture-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (exit, files) = EnbCrashFileTests.Run("pictures", folder, lines.Enqueue);
            Assert.True(exit == 0 && !lines.Any(l => l.StartsWith("fault ", StringComparison.Ordinal)),
                exit + "\n" + string.Join('\n', lines) + (files.Length == 0 ? "" : File.ReadAllText(files[0])));
            var numbers = Assert.Single(lines, l => l.StartsWith("pictures ", StringComparison.Ordinal)).Split(' ')[1..].Select(long.Parse).ToArray();
            Assert.True(numbers[0] > 5000 && numbers[1] > 200 && numbers[2] > 200, string.Join(' ', numbers));
            Assert.True(numbers[3] < 200 << 20, string.Join('\n', lines));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [InstalledRetailFact]
    public void The_whole_pictures_load()
    {
        foreach (var (name, file) in Whole())
        {
            var files = new One { Name = name, Bytes = file };
            if (name.EndsWith("tga", StringComparison.Ordinal))
            {
                var reader = new EnbTargaImage(files);
                reader.SetPalette(new byte[1024]);
                Assert.Equal((name, 0), (name, reader.Load(name, 1, false)));
                reader.Close();
            }
            else if (name.StartsWith("dxt", StringComparison.Ordinal))
                foreach (int reduction in (int[])[0, 1, 3])
                    Assert.True(new EnbDdsImage(files, name, reduction) is { LevelSizes: not null } reader && reader.LoadData(), name + reduction);
        }
    }
}
