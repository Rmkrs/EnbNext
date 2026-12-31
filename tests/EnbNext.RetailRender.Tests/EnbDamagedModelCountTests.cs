using System.Diagnostics;
using System.Text;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>A count or a length in a damaged W3D file is looked at before anything is made for it. For each kind of chunk the smallest installed
/// file that has it, and each number of its first 0x90 bytes and its length damaged, one at a time.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbDamagedModelCountTests(ITestOutputHelper output)
{
    private const long Most = 30_000_000;

    private sealed class MemoryFile(byte[] bytes) : IEnbFileClass
    {
        private int _at;
        public string FileName() => "";
        public int Create() => 0;
        public int Delete() => 0;
        public bool IsAvailable(int force) => true;
        public bool IsOpen => true;
        public void Error(int error, int canRetry, string? name) { }
        public void Bias(int start, int length) { }
        public int Open(int rights) { _at = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
            int n = Math.Min(buffer.Length, bytes.Length - _at);
            bytes.AsSpan(_at, n).CopyTo(buffer);
            _at += n;
            return n;
        }
        public int Seek(int position, int origin) => _at = (int)Math.Clamp((long)position + (origin == 0 ? 0 : origin == 1 ? _at : bytes.Length), 0, bytes.Length);
        public int Tell() => _at;
        public int Size() => bytes.Length;
        public int Write(ReadOnlySpan<byte> buffer) => 0;
        public void Close() { }
        public uint GetDateTime() => 0;
        public bool SetDateTime(uint time) => false;
    }

    internal sealed class One(EnbRetailFileFactory rest) : IEnbFileFactory
    {
        public string Name = "";
        public byte[] Bytes = [];
        public string Name2 = "";
        public byte[] Bytes2 = [];
        public int Asked;
        public IEnbFileClass? GetFile(string name)
        {
            bool one = string.Equals(name, Name, StringComparison.OrdinalIgnoreCase), two = string.Equals(name, Name2, StringComparison.OrdinalIgnoreCase);
            if (one || two) Asked++;
            return one ? new MemoryFile(Bytes) : two ? new MemoryFile(Bytes2) : rest.GetFile(name);
        }
        public void ReturnFile(IEnbFileClass file) { if (file is not MemoryFile) rest.ReturnFile(file); }
    }

    private sealed record Field(string Path, string File, byte[] Whole, int At, string What);

    private static void Walk(byte[] b, int from, int to, string parent, Action<string, int, int, bool> chunk)
    {
        for (int at = from; at + 8 <= to;)
        {
            uint raw = BitConverter.ToUInt32(b, at + 4);
            int length = (int)(raw & 0x7FFFFFFF);
            if (at + 8 + (long)length > to) return;
            string path = parent + "/" + BitConverter.ToUInt32(b, at).ToString("X");
            bool parts = raw >> 31 != 0;
            chunk(path, at, length, parts);
            if (parts) Walk(b, at + 8, at + 8 + length, path, chunk);
            at += 8 + length;
        }
    }

    internal static void InManager(Action<EnbW3DAssetManager, One, EnbMixResourceCatalog, List<string>> body)
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var files = new One(new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog)));
        var saved = EnbW3DAssetManager.Instance;
        var savedReport = EnbRetailReport.DiagnosticManager;
        var told = new List<string>();
        var assets = new EnbW3DAssetManager
        {
            FileFactory = files,
            AutoLoad = true,
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        assets.RegisterGamePrototypeLoaders();
        EnbW3DAssetManager.Instance = assets;
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, argument) => told.Add(argument.Text is { } text ? Encoding.ASCII.GetString(text) : argument.Address.ToString("X"));
        try { body(assets, files, catalog, told); }
        finally
        {
            EnbRetailReport.DiagnosticManager = savedReport;
            EnbW3DAssetManager.Instance = saved;
        }
    }

    [InstalledRetailFact]
    public void A_damaged_number_makes_nothing_big_and_leaves_nothing()
    {
        InManager((assets, files, catalog, told) =>
        {
            var fields = new List<Field>();
            var seen = new HashSet<string>();
            foreach (var at in catalog.AllResources.Where(r => r.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) && r.DataLength is > 16 and < 400000).OrderBy(r => r.DataLength))
            {
                if (!catalog.TryReadResource(at, out byte[] whole)) continue;
                Walk(whole, 0, whole.Length, "", (path, start, length, parts) =>
                {
                    if (!seen.Add(path)) return;
                    fields.Add(new Field(path, at.Name, whole, start + 4, "length"));
                    if (!parts) for (int o = 0; o + 4 <= Math.Min(length, 0x90); o += 4) fields.Add(new Field(path, at.Name, whole, start + 8 + o, "+" + o.ToString("X")));
                });
            }
            Assert.True(fields.Count > 800, fields.Count + " numbers");
            var faults = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var bad = new List<string>();
            long most = 0;
            double longest = 0;
            void Measure(Field f, int value, string stage, Action work)
            {
                long before = GC.GetAllocatedBytesForCurrentThread(), start = Stopwatch.GetTimestamp();
                try { work(); }
                catch (Exception e)
                {
                    string where = stage + " " + e.GetType().Name + " " + (e.StackTrace ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("EnbNext"))?.Split(" in ")[0];
                    faults.TryAdd(where, $"{f.Path} {f.What}={value:X} {f.File}");
                    bad.Add($"{where} {f.Path} {f.What}={value:X} {f.File}");
                }
                long made = GC.GetAllocatedBytesForCurrentThread() - before;
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                most = Math.Max(most, made);
                longest = Math.Max(longest, ms);
                // A runaway ends here: what the next step made of it could take hours.
                if (made > Most || told.Any(t => t.Contains("OutOfMemory"))) Assert.Fail($"{made / 1000000} MB {stage} {f.Path} {f.What}={value:X} {f.File} {string.Join(", ", bad)} {told.LastOrDefault()}");
            }
            // Each file whole first: what it holds in tables that stay (textures by name) is there then.
            foreach (var name in fields.Select(f => (f.File, f.Whole)).DistinctBy(f => f.File))
            {
                (files.Name, files.Bytes) = name;
                assets.Load3DAssets(name.File);
                if (assets.RenderObjExists(Path.GetFileNameWithoutExtension(name.File))) assets.CreateRenderObj(Path.GetFileNameWithoutExtension(name.File))?.ReleaseRef();
                assets.FreeAllAssets();
            }
            Assert.Empty(told);
            int inputs = 0, leaks = 0;
            foreach (var f in fields)
                foreach (int value in f.What == "length" ? new[] { 0x02000000, 0x7FFFFFFF, 0, 5 } : [0x02000000, 0x7FFFFFFF, -1, 0, 0x4B18967F])
                {
                    byte[] b = (byte[])f.Whole.Clone();
                    BitConverter.TryWriteBytes(b.AsSpan(f.At), f.What == "length" ? BitConverter.ToInt32(b, f.At) & int.MinValue | value : value);
                    files.Name = f.File;
                    files.Bytes = b;
                    int blocks = EnbMaterialBlocks.LiveOfThread, toldBefore = told.Count;
                    Measure(f, value, "load", () => assets.Load3DAssets(f.File));
                    EnbRenderObjClass? made = null;
                    string name = Path.GetFileNameWithoutExtension(f.File);
                    if (assets.RenderObjExists(name)) Measure(f, value, "create", () => made = assets.CreateRenderObj(name));
                    foreach (string text in told.Skip(toldBefore).Where(t => t.Contains("Overflow"))) bad.Add($"{text}: {f.Path} {f.What}={value:X} {f.File}");
                    if (made is not null) Measure(f, value, "release", () => made.ReleaseRef());
                    Measure(f, value, "free", assets.FreeAllAssets);
                    int left = EnbMaterialBlocks.LiveOfThread - blocks;
                    if (left != 0 && leaks++ < 40) bad.Add($"{left} blocks stay {f.Path} {f.What}={value:X} {f.File}");
                    inputs++;
                }
            output.WriteLine($"{fields.Count} numbers, {inputs} inputs, {told.Count} reports, at most {most / 1000} KB and {longest:0} ms for one, {leaks} leave blocks");
            foreach (var kind in told.GroupBy(t => string.Concat(t.Where(c => !char.IsDigit(c)))).OrderBy(g => g.Key)) output.WriteLine($"{kind.Count()} x {kind.First()}");
            foreach (var (where, first) in faults) output.WriteLine(where + " :: " + first);
            Assert.True(bad.Count == 0, bad.Count + "\n" + string.Join("\n", bad.Take(60)));
            Assert.True(told.Count > 150, told.Count + " reports");
        });
    }

    private static byte[] Chunk(uint id, int? length, params byte[][] parts)
    {
        byte[] all = parts.SelectMany(p => p).ToArray(), b = new byte[all.Length + 8];
        BitConverter.TryWriteBytes(b, id);
        BitConverter.TryWriteBytes(b.AsSpan(4), length ?? all.Length);
        all.CopyTo(b, 8);
        return b;
    }

    private static byte[] Bytes(int size, params (int At, int Value)[] words)
    {
        var b = new byte[size];
        foreach (var (at, value) in words) BitConverter.TryWriteBytes(b.AsSpan(at), value);
        return b;
    }

    /// <summary>The chunks no installed file has: a collection, a morph animation. Each number damaged.</summary>
    [InstalledRetailFact]
    public void The_kinds_no_file_has_are_held_to_their_bytes_too()
    {
        const int Big = 0x02000000;
        byte[] name = "abc\0"u8.ToArray(), tree = Chunk(0x100, null, Chunk(0x101, null, Bytes(0x24, (0, 0x40000), (4, 0x61), (0x14, 1))), Chunk(0x102, null, Bytes(0x3C, (0x10, -1), (0x38, 0x3F800000))));
        byte[] pose = "a.p\0"u8.ToArray(), posed = Chunk(0x200, null, Chunk(0x201, null, Bytes(0x2C, (4, 0x70), (0x14, 0x61), (0x24, 5), (0x28, 15))));
        byte[] Morph(int channels, params byte[][] parts) => [.. tree, .. posed, .. Chunk(0x2C0, null, [Chunk(0x2C1, null, Bytes(0x30, (4, 0x62), (0x14, 0x61), (0x24, 5), (0x2C, channels))), .. parts])];
        byte[] Collection(int names, params byte[][] parts) => Chunk(0x420, null, [Chunk(0x421, null, Bytes(0x20, (4, 0x63), (0x14, names))), .. parts]);
        byte[] Adaptive(int frames, int data) => Chunk(0x280, null, Chunk(0x281, null, Bytes(0x2C, (4, 0x62), (0x14, 0x61), (0x24, frames), (0x28, 0x0001000F))), Chunk(0x282, null, Bytes(12 + data, (0, frames), (4, 0x00010000))));
        byte[] Flavor(int flavor) => [.. tree, .. Chunk(0x280, null, Chunk(0x281, null, Bytes(0x2C, (4, 0x62), (0x14, 0x61), (0x24, 2), (0x28, flavor << 16 | 15))))];
        byte[] Mesh(params byte[][] chunks) => Chunk(0, null, [Chunk(0x1F, null, Bytes(0x74, (0, 0x40002), (8, 0x61))), .. chunks]);
        // What the file is, and the prototypes it gives. 1: retail makes one of what it could read; its answer is kept.
        (string What, byte[] File, int Prototypes, int Reports)[] cases =
        [
            ("collection", Collection(1, Chunk(0x422, null, name)), 1, 0),
            ("collection names", Collection(Big), 0, 1),
            ("collection name", Collection(1, Chunk(0x422, Big, name)), 0, 1),
            ("collection placeholder", Collection(0, Chunk(0x423, null, Bytes(0x38, (0x34, Big)), name)), 0, 1),
            ("collection placeholder -1", Collection(0, Chunk(0x423, null, Bytes(0x38, (0x34, -1)), name)), 0, 1),
            ("collection points", Collection(0, Chunk(0x440, Big, Bytes(12))), 1, 1),
            ("two stages", Mesh(Chunk(0x38, null, Chunk(0x48, null), Chunk(0x48, null))), 1, 0),
            ("three stages", Mesh(Chunk(0x38, null, Chunk(0x48, null), Chunk(0x48, null), Chunk(0x48, null))), 0, 1),
            ("four passes", Mesh([.. Enumerable.Repeat(Chunk(0x38, null), 4)]), 1, 0),
            ("five passes", Mesh([.. Enumerable.Repeat(Chunk(0x38, null), 5)]), 0, 1),
            ("a header of four passes", Mesh(Chunk(0x28, null, Bytes(16, (0, 4)))), 1, 0),
            ("a header of five passes", Mesh(Chunk(0x28, null, Bytes(16, (0, 5)))), 0, 1),
            // Frames 0 and 1, one number a frame; then as a turn, which has four.
            ("raw channel of a turn with one number", [.. tree, .. Chunk(0x200, null, Chunk(0x201, null, Bytes(0x2C, (4, 0x62), (0x14, 0x61), (0x24, 2), (0x28, 15))), Chunk(0x202, null, Bytes(20, (0, 0x00010000), (4, 0x00060001))))], 0, 1),
            // 34 frames of one number: the first, then 9 bytes for each 16 after it, 31 with the first; 4 and 27 are in 32, 4 and 18 are not enough.
            ("adaptive channel with too little data", [.. tree, .. Adaptive(34, 24)], 0, 1),
            ("adaptive channel of no frames", [.. tree, .. Adaptive(0, 32)], 0, 1),
            ("compressed, flavor 0", Flavor(0), 0, 0),
            ("compressed, flavor 1", Flavor(1), 0, 0),
            ("compressed, flavor 2", Flavor(2), 0, 1),
            ("compressed, flavor 0xFFFF", Flavor(0xFFFF), 0, 1),
            ("no old materials", Mesh(Chunk(0x21, null, Bytes(4))), 0, 1),
            ("morph", Morph(1, Chunk(0x2C2, null, Chunk(0x2C3, null, pose), Chunk(0x2C4, null, Bytes(16)))), 0, 0),
            ("morph channels", Morph(Big), 0, 1),
            ("morph channel too many", Morph(0, Chunk(0x2C2, null, Chunk(0x2C3, null, name))), 0, 0),
            ("morph name", Morph(1, Chunk(0x2C2, null, Chunk(0x2C3, Big, name))), 0, 1),
            ("morph keys", Morph(1, Chunk(0x2C2, null, Chunk(0x2C3, null, pose), Chunk(0x2C4, Big, Bytes(16)))), 0, 0),
            ("morph pose", Morph(1, Chunk(0x2C2, null, Chunk(0x2C3, null, name), Chunk(0x2C4, null, Bytes(16)))), 0, 1),
            ("morph without channels", Morph(0), 0, 1),
            ("morph with one of two", Morph(2, Chunk(0x2C2, null, Chunk(0x2C3, null, pose), Chunk(0x2C4, null, Bytes(16)))), 0, 1),
            ("morph pivot of channel 1", Morph(1, Chunk(0x2C2, null, Chunk(0x2C3, null, pose), Chunk(0x2C4, null, Bytes(16))), Chunk(0x2C5, null, Bytes(4, (0, 1)))), 0, 1),
            ("morph pivots", Morph(0, Chunk(0x2C5, null, Bytes(8))), 0, 1),
        ];
        InManager((assets, files, _, told) =>
        {
            files.Name = "x.w3d";
            var wrong = new List<string>();
            foreach (var (what, file, prototypes, reports) in cases)
            {
                files.Bytes = file;
                told.Clear();
                int blocks = EnbMaterialBlocks.LiveOfThread;
                long before = GC.GetAllocatedBytesForCurrentThread();
                assets.Load3DAssets("x.w3d");
                long made = GC.GetAllocatedBytesForCurrentThread() - before;
                int got = assets.Prototypes.Count;
                bool animation = assets.HAnims.Get("a.b") is not null;
                assets.FreeAllAssets();
                if (got != prototypes || told.Count != reports || made > 1_000_000 || EnbMaterialBlocks.LiveOfThread != blocks || animation != (what is "morph" or "compressed, flavor 0" or "compressed, flavor 1"))
                    wrong.Add($"{what}: {got} prototypes, animation {animation}, {told.Count} reports ({string.Join(", ", told)}), {made} bytes, {EnbMaterialBlocks.LiveOfThread - blocks} blocks");
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        });
    }

    /// <summary>These two installed files have a byte too many behind the first part of their aggregate, so the next header is read one byte off: a
    /// part of an unknown kind, much longer than the file. The skip over it (009D4370) ends at the member's end, for the seek 006846C0 goes back
    /// to there (006847B2..006847FE); the next read (00684420) gives nothing, so 009D4310 finds no more chunks. The file counts as read, and
    /// its aggregate has a name but no base model, so no object is made of it, in retail as here.</summary>
    [InstalledRetailTheory]
    [InlineData("npc14b.w3d")]
    [InlineData("npc15b.w3d")]
    public void A_part_longer_than_the_file_ends_with_it(string name)
    {
        InManager((assets, files, catalog, told) =>
        {
            var file = files.GetFile(name)!;
            Assert.IsNotType<MemoryFile>(file); // the client's own file class
            Assert.Equal(1, file.Open(1));
            Assert.Equal(file.Size(), file.Seek(int.MaxValue / 2, 1));
            Assert.Equal(0, file.Read(new byte[8]));
            var bytes = new byte[file.Size()];
            file.Seek(0, 0);
            Assert.Equal(bytes.Length, file.Read(bytes));
            file.Close();
            long at = 8;
            var parts = new List<string>();
            while (at + 8 <= bytes.Length)
            {
                uint length = BitConverter.ToUInt32(bytes, (int)at + 4) & 0x7FFFFFFF;
                parts.Add(BitConverter.ToUInt32(bytes, (int)at).ToString("X") + "+" + length);
                at += 8 + length;
            }
            output.WriteLine($"{name} {bytes.Length}: {BitConverter.ToUInt32(bytes, 0):X} with {string.Join(' ', parts)}, past the end by {at - bytes.Length}");
            Assert.Equal(0x600u, BitConverter.ToUInt32(bytes, 0));
            Assert.Equal(["601+20", "60200+107520"], parts);
            Assert.True(at > bytes.Length);
            Assert.True(assets.Load3DAssets(name));
            Assert.Empty(told);
            Assert.Equal(1, assets.Prototypes.Count);
            Assert.Equal(Path.GetFileNameWithoutExtension(name), assets.Prototypes[0]!.GetName());
            Assert.Null(assets.CreateRenderObj(Path.GetFileNameWithoutExtension(name)));
            assets.FreeAllAssets();
        });
    }

    /// <summary>A mesh whose pass names a vertex material it has not: the chunk is told and left out, and what stands behind it is read.</summary>
    [InstalledRetailFact]
    public void The_file_goes_on_behind_a_damaged_chunk()
    {
        InManager((assets, files, _, told) =>
        {
            byte[] Tree(int name, params (int, int Parent)[] pivots) => Chunk(0x100, null, [Chunk(0x101, null, Bytes(0x24, (0, 0x40000), (4, name), (0x14, pivots.Length))),
                .. pivots.Length == 0 ? [] : new[] { Chunk(0x102, null, pivots.Select(p => Bytes(0x3C, (0x10, p.Parent), (0x38, 0x3F800000))).ToArray()) }]);
            files.Name = "x.w3d";
            files.Bytes = [.. Chunk(0, null, Chunk(0x1F, null, Bytes(0x74, (0, 0x40002), (8, 0x61))), Chunk(0x38, null, Chunk(0x39, null, Bytes(4, (0, 7))))), .. Tree(0x62, (0, -1))];
            Assert.True(assets.Load3DAssets("x.w3d"));
            Assert.Equal("W3D chunk 0/38/39: id 7 of 0 (009BBEC0), the chunk is left out", Assert.Single(told));
            Assert.Equal(0, assets.Prototypes.Count);
            Assert.NotNull(assets.HTrees.Find("b"));
            assets.FreeAllAssets();
            // A tree is walked from each pivot to its parent without a test, so one whose pivots do not stand behind their parents is none.
            foreach (var (tree, there) in new[] { (Tree(0x62, (0, -1), (1, 0), (2, 1)), true), (Tree(0x62), false), (Tree(0x62, (0, 1), (1, 0)), false), (Tree(0x62, (0, -1), (1, -1)), false), (Tree(0x62, (0, -1), (1, 1)), false), (Tree(0x62, (0, -1), (1, 2), (2, 0)), false), (Tree(0x62, (0, -1), (1, 50)), false) })
            {
                files.Bytes = tree;
                told.Clear();
                assets.Load3DAssets("x.w3d");
                Assert.Equal(there, assets.HTrees.Find("b") is not null);
                Assert.Equal(there ? 0 : 1, told.Count);
                assets.FreeAllAssets();
            }
            // An emitter of more particles than any installed one has.
            var definition = new EnbParticleEmitterDefinition { CreationVolume = new EnbSolidSphereRandomizer(1f), VelocityRandomizer = new EnbSolidSphereRandomizer(1f) };
            definition.SetEmissionRate(1e7f);
            definition.SetLifetime(100f);
            definition.SetBurstSize(1);
            told.Clear();
            var emitter = EnbParticleEmitterClass.CreateFromDefinition(definition);
            Assert.Equal(EnbParticleEmitterClass.MostParticles, emitter.Buffer!.MaxNum);
            Assert.Single(told);
            emitter.ReleaseRef();
        });
    }

    /// <summary>An object that is a part of itself, straight or round another one, of each kind that has parts: one report for each time it is
    /// met, the rest of the object is there, nothing stays, and the prototype can be made again. Two parts each would be 2^32 objects with a
    /// limit on the depth alone.</summary>
    [InstalledRetailFact]
    public void An_object_that_is_a_part_of_itself_is_made_without_that_part()
    {
        static byte[] Name(string text, int size) { var b = new byte[size]; Encoding.ASCII.GetBytes(text).CopyTo(b, 0); return b; }
        static byte[] Aggregate(string name, string model, params string[] parts) => Chunk(0x600, null, Chunk(0x601, null, new byte[4], Name(name, 16)),
            Chunk(0x602, null, [Name(model, 0x20), BitConverter.GetBytes(parts.Length), .. parts.Select(p => (byte[])[.. Name(p, 0x20), .. Name("RootTransform", 0x20)])]));
        static byte[] HLod(string name, params string[] parts) => Chunk(0x700, null, Chunk(0x701, null, Bytes(8, (4, 1)), Name(name, 16), Name("", 16)),
            Chunk(0x702, null, [Chunk(0x703, null, Bytes(8, (0, parts.Length), (4, 0x7F7FFFFF))), .. parts.Select(p => Chunk(0x704, null, new byte[4], Name(p, 0x20)))]));
        static byte[] Collection(string name, params string[] parts) => Chunk(0x420, null, [Chunk(0x421, null, new byte[4], Name(name, 16), BitConverter.GetBytes(parts.Length), new byte[8]), .. parts.Select(p => Chunk(0x422, null, Name(p, 16)))]);
        static byte[] Null(string name) => Chunk(0x750, null, new byte[0x10], Name(name, 0x20));
        // The name asked for, the files' chunks, the reports, whether there is an object.
        (string What, byte[] File, int Reports, bool Made)[] cases =
        [
            ("aggregate, its base", Aggregate("a", "a"), 1, false),
            ("aggregate, a part", [.. Aggregate("a", "n", "a", "n"), .. Null("n")], 1, true),
            ("two aggregates", [.. Aggregate("a", "b"), .. Aggregate("b", "a")], 1, false),
            ("hlod", [.. HLod("a", "a", "n", "a"), .. Null("n")], 2, true),
            ("two hlods, twice each", [.. HLod("a", "b", "b"), .. HLod("b", "a", "a", "b", "b")], 8, true),
            ("collection", [.. Collection("a", "a", "n"), .. Null("n")], 1, true),
            ("aggregate of an hlod of it", [.. Aggregate("a", "b"), .. HLod("b", "a", "n"), .. Null("n")], 1, true),
        ];
        InManager((assets, files, _, told) =>
        {
            files.Name = "x.w3d";
            assets.AutoLoad = false;
            var wrong = new List<string>();
            foreach (var (what, file, reports, there) in cases)
            {
                files.Bytes = file;
                told.Clear();
                assets.Load3DAssets("x.w3d");
                int loadReports = told.Count, blocks = EnbMaterialBlocks.LiveOfThread, handles = 0;
                for (int again = 0; again < 2; again++)
                {
                    told.Clear();
                    var obj = assets.CreateRenderObj("a");
                    int count = told.Count(t => t == "W3D object a is a part of itself" || t == "W3D object b is a part of itself");
                    if (loadReports != 0 || count != reports || told.Count != reports || obj is not null != there || obj is { RefCount: not 1 })
                        wrong.Add($"{what}, time {again}: {loadReports} reports at the load, {told.Count} ({string.Join(", ", told)}), object {obj?.GetType().Name}");
                    obj?.ReleaseRef();
                }
                if (EnbMaterialBlocks.LiveOfThread != blocks) wrong.Add($"{what}: {EnbMaterialBlocks.LiveOfThread - blocks} blocks, {handles}");
                assets.FreeAllAssets();
            }
            // A chain without a ring: 40 that each have the next one.
            files.Bytes = Enumerable.Range(0, 40).SelectMany(i => HLod("c" + i, "c" + (i + 1))).ToArray();
            told.Clear();
            assets.Load3DAssets("x.w3d");
            var chain = assets.CreateRenderObj("c0");
            Assert.Equal(["W3D object c32 stands too deep in others"], told);
            int depth = 0;
            for (var at = chain; at is not null; depth++)
            {
                var next = at.GetNumSubObjects() > 0 ? at.GetSubObject(0) : null;
                next?.ReleaseRef();
                at = next;
            }
            Assert.Equal(32, depth);
            chain!.ReleaseRef();
            assets.FreeAllAssets();
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        });
    }

    /// <summary>An animation whose tree no file has looks for it in the file of that name, which can be its own; a morph looks for its poses the
    /// same way, and two files can send each other round. Each is read once.</summary>
    [InstalledRetailFact]
    public void A_file_that_asks_for_itself_is_read_once()
    {
        InManager((assets, files, _, told) =>
        {
            byte[] Raw(string name, string tree) => Chunk(0x200, null, Chunk(0x201, null, [.. new byte[4], .. Fixed(name), .. Fixed(tree), .. Bytes(8, (0, 5), (4, 15))]));
            byte[] tree = Chunk(0x100, null, Chunk(0x101, null, Bytes(0x24, (0, 0x40000), (4, 0x74), (0x14, 1))), Chunk(0x102, null, Bytes(0x3C, (0x10, -1), (0x38, 0x3F800000))));
            byte[] Morph(string pose) => [.. tree, .. Chunk(0x2C0, null, Chunk(0x2C1, null, [.. new byte[4], .. Fixed("m"), .. Fixed("t"), .. Bytes(12, (0, 5), (8, 1))]),
                Chunk(0x2C2, null, Chunk(0x2C3, null, Fixed(pose)), Chunk(0x2C4, null, Bytes(16))))];
            static byte[] Fixed(string text) { var b = new byte[16]; Encoding.ASCII.GetBytes(text).CopyTo(b, 0); return b; }
            foreach (var (file, other, reports) in new[] { (Raw("a", "x"), (byte[]?)null, 1), (Morph("t.x"), null, 1), (Raw("a", "y"), Raw("b", "x"), 1), (Raw("a", "none"), null, 0) })
            {
                (files.Name, files.Bytes) = ("x.w3d", file);
                (files.Name2, files.Bytes2) = ("y.w3d", other ?? []);
                files.Asked = 0;
                told.Clear();
                Assert.True(assets.Load3DAssets("x.w3d"));
                Assert.Equal(reports, told.Count(t => t.EndsWith(" asks for itself")));
                Assert.Equal(reports + (told.Any(t => t.Contains("the pose t.x is not there")) ? 1 : 0), told.Count);
                Assert.Equal(other is null ? 1 : 2, files.Asked);
                assets.FreeAllAssets();
            }
        });
    }

    /// <summary>A file that ends too early, at a place that differs from file to file and four times in each.</summary>
    [InstalledRetailFact]
    public void A_file_that_ends_too_early_leaves_nothing()
    {
        InManager((assets, files, catalog, told) =>
        {
            int inputs = 0;
            foreach (var at in catalog.AllResources.Where(r => r.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) && r.DataLength is > 16 and < 60000).OrderBy(r => r.Name, StringComparer.Ordinal).Where((_, i) => i % 11 == 0))
            {
                if (!catalog.TryReadResource(at, out byte[] whole)) continue;
                files.Name = at.Name;
                string name = Path.GetFileNameWithoutExtension(at.Name);
                for (int part = 0; part < 5; part++)
                {
                    files.Bytes = part == 0 ? whole : whole[..(int)((part * 2 - 1L) * whole.Length / 8 + inputs % 7)];
                    int blocks = EnbMaterialBlocks.LiveOfThread;
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    assets.Load3DAssets(at.Name);
                    if (assets.RenderObjExists(name)) assets.CreateRenderObj(name)?.ReleaseRef();
                    assets.FreeAllAssets();
                    Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < Most, at.Name);
                    Assert.True(part == 0 || blocks == EnbMaterialBlocks.LiveOfThread, $"{at.Name} {files.Bytes.Length} of {whole.Length}: {EnbMaterialBlocks.LiveOfThread - blocks} blocks stay");
                    inputs++;
                }
            }
            output.WriteLine($"{inputs} inputs, {told.Count} reports");
            Assert.True(inputs > 500, inputs + " inputs");
        });
    }

    /// <summary>The counts of the installed files are what their chunks hold: nothing is refused, so they load as before. Two are damaged as
    /// they are: retail reads short there and gives up the same emitter and the same animation.</summary>
    [InstalledRetailFact]
    public void No_installed_file_is_refused()
    {
        InManager((assets, _, catalog, told) =>
        {
            int files = 0;
            var refused = new List<string>();
            var made = new HashSet<EnbPrototypeClass>();
            foreach (var name in catalog.AllResources.Select(r => r.Name).Where(n => n.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Assert.True(assets.Load3DAssets(name), name);
                // Every object, to see how deep they stand in each other. Nothing is freed between the files: a part can be another file's.
                for (int i = 0; i < assets.Prototypes.Count; i++) if (made.Add(assets.Prototypes[i]!)) assets.CreateRenderObj(assets.Prototypes[i]!.GetName() ?? "")?.ReleaseRef();
                foreach (string text in told) refused.Add(name + ": " + text);
                told.Clear();
                files++;
            }
            output.WriteLine($"objects stand {assets.GreatestMakeDepth} deep at most");
            Assert.InRange(assets.GreatestMakeDepth, 1, EnbW3DAssetManager.MostMakeDepth / 4);
            output.WriteLine(files + " files\n" + string.Join("\n", refused));
            Assert.Equal(["SG01-IDL.W3D: W3D chunk 200/202: 65354 entries of 4 bytes, 720 bytes are left",
                "nebspew_p01.w3d: W3D chunk 500/50A: 1 entries of 8 bytes, 0 bytes are left"], refused.Order(StringComparer.Ordinal));
            Assert.True(files > 1000);
            assets.FreeAllAssets();
        });
    }
}
