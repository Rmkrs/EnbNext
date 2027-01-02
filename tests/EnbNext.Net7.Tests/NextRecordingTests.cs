using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.App;
using EnbNext.Engine;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>A session written down (--record). The whole of it is in EnbHostLoopTests.TheWayOverSeveralSectors.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextRecordingTests
{
    [Fact]
    public void ItIsAskedForByItsArgument()
    {
        string[] args = ["--group", "wing", "--RECORD"];
        Assert.True(NextRecording.Take(ref args));
        Assert.Equal(["--group", "wing"], args);
        Assert.False(NextRecording.Take(ref args));
    }

    private static byte[] Datagram(int opcode, params byte[][] frames)
    {
        byte[] whole = [0, 0, (byte)opcode, (byte)(opcode >> 8), 1, 0, 0, 0, 2, 0, 0, 0, .. frames.SelectMany(static f => f)];
        BinaryPrimitives.WriteUInt16LittleEndian(whole, (ushort)whole.Length);
        return whole;
    }

    private static byte[] Frame(int opcode, int length)
    {
        byte[] whole = [0, 0, (byte)opcode, (byte)(opcode >> 8), .. Enumerable.Repeat((byte)0xEE, length)];
        BinaryPrimitives.WriteUInt16LittleEndian(whole, (ushort)whole.Length);
        return whole;
    }

    /// <summary>No password and no ticket ever comes into the file: what can have one keeps its header, and in the handoff the ticket is 0, also when it stands behind other frames or is cut off by the end of the datagram.</summary>
    [Fact]
    public void NoTicketIsWrittenDown()
    {
        static (int Kept, byte[] What) Clean(bool outwards, byte[] datagram)
        {
            int kept = NextRecording.Clean(outwards, datagram);
            return (kept, datagram[..kept]);
        }

        foreach (int secret in new[] { 0x02, 0x35, 0x6D, 0x6F, 0x70, 0x71, 0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005 })
            foreach (bool outwards in new[] { false, true }) Assert.Equal(12, Clean(outwards, Datagram(secret, Frame(0x20, 60))).Kept);
        // The password of a chat channel goes out in 0xA3.
        Assert.Equal(12, Clean(true, Datagram(0xA3, Frame(0x20, 60))).Kept);
        Assert.Equal(12 + 64, Clean(false, Datagram(0xA3, Frame(0x20, 60))).Kept);
        foreach (int plain in new[] { 0x12, 0x2C, 0x33 }) Assert.Equal(12 + 64, Clean(true, Datagram(plain, Frame(0x20, 60))).Kept);

        var (all, two) = Clean(false, Datagram(0x2016, Frame(0x1B, 10), Frame(0x3A, 0x60), Frame(0x02, 0x50), Frame(0x1C, 7)));
        Assert.Equal(12 + 14 + 0x64 + 0x54 + 11, all);
        Assert.All(two[16..26], static b => Assert.Equal(0xEE, b));
        var handoff = two.AsSpan(12 + 14 + 4, 0x60).ToArray();
        for (int i = 0; i < 0x60; i++) Assert.Equal(i is >= 0x2C and < 0x40 ? 0 : 0xEE, handoff[i]);
        Assert.All(two[(12 + 14 + 0x64 + 4)..(12 + 14 + 0x64 + 0x54)], static b => Assert.Equal(0, b));
        Assert.All(two[^7..], static b => Assert.Equal(0xEE, b));

        byte[] cut = Datagram(0x2016, Frame(0x3A, 0x60))[..(12 + 4 + 0x35)];
        Assert.Equal(cut.Length, NextRecording.Clean(false, cut));
        Assert.All(cut[(12 + 4 + 0x2C)..], static b => Assert.Equal(0, b));
    }

    /// <summary>The parts of a turn are the whole turn, and who reads them for the log takes nothing from the recording.</summary>
    [Fact]
    public void ThePartsAreTheWhole()
    {
        Assert.False(EnbTurnParts.On);
        EnbTurnParts.To(EnbTurnParts.Part.Packets);
        EnbTurnParts.Switch(true);
        try
        {
            var parts = new long[EnbTurnParts.Count];
            long begin = System.Diagnostics.Stopwatch.GetTimestamp();
            EnbTurnParts.Take(parts);
            foreach (var part in Enum.GetValues<EnbTurnParts.Part>())
            {
                EnbTurnParts.To(part);
                Thread.SpinWait(2000);
            }
            EnbTurnParts.Take(parts);
            long all = System.Diagnostics.Stopwatch.GetTimestamp() - begin;
            var (before, behind, rest) = (new long[EnbTurnParts.Count], new long[EnbTurnParts.Count], new long[EnbTurnParts.Count]);
            EnbTurnParts.Read(before);
            EnbTurnParts.To(EnbTurnParts.Part.Camera);
            Thread.SpinWait(2000);
            EnbTurnParts.Read(behind);
            EnbTurnParts.Take(rest);
            int camera = (int)EnbTurnParts.Part.Camera;
            Assert.True(behind[camera] > before[camera] && rest[camera] >= behind[camera] - before[camera]);
            Assert.All(parts, static p => Assert.True(p > 0));
            Assert.InRange(parts.Sum(), all / 2, all);
        }
        finally { EnbTurnParts.Switch(false); }
    }

    private sealed class Slow(string path, ManualResetEventSlim goes) : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 0)
    {
        private bool _begun;

        // The head is written on the thread of the game, before the session begins.
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_begun) goes.Wait(30000);
            _begun = true;
            base.Write(buffer, offset, count);
        }
    }

    private static void Move(NextRecording recording, float x)
    {
        SDL.SDL_Event e = default;
        e.type = (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.x = x;
        recording.Heard(in e);
    }

    /// <summary>The disk is still busy with the last session when the next one begins. Each file has what is its own, all of it, and both end.</summary>
    [Fact]
    public void ASlowDiskSpoilsNoFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-recording-" + Guid.NewGuid().ToString("N"));
        using var goes = new ManualResetEventSlim();
        List<string> paths = [], told = [];
        try
        {
            using (var recording = new NextRecording(folder, line => { lock (told) told.Add(line); }) { Make = path => { paths.Add(path); return paths.Count == 1 ? new Slow(path, goes) : new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 0); } })
            {
                IEnbHostFeature feature = recording;
                feature.Session(null!);
                for (int i = 0; i < 100_000; i++) Move(recording, i); // some blocks
                feature.Leaves(null!); // waits a second for the disk, and goes on
                feature.Session(null!);
                for (int i = 0; i < 1000; i++) Move(recording, -1 - i);
                feature.Leaves(null!);
                Assert.Equal(1000, X(paths[1]).Length);
                goes.Set();
            }

            float[] first = [];
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(20) && first.Length < 100_000; Thread.Sleep(20))
                try { first = X(paths[0]); }
                catch (Exception e) when (e is IOException or ArgumentOutOfRangeException) { } // it is being written
            Assert.True(first.AsSpan().SequenceEqual(Enumerable.Range(0, 100_000).Select(static i => (float)i).ToArray()), first.Length.ToString());
            Assert.Equal(Enumerable.Range(0, 1000).Select(static i => -1f - i), X(paths[1]));
            Assert.Contains(told, static line => line.Contains("the disk is slow", StringComparison.Ordinal));
        }
        finally
        {
            goes.Set();
            for (var since = System.Diagnostics.Stopwatch.StartNew(); Directory.Exists(folder);)
                try { Directory.Delete(folder, true); }
                catch (IOException) when (since.Elapsed < TimeSpan.FromSeconds(20)) { Thread.Sleep(20); }
        }

        static float[] X(string path) => [.. Read(path).Where(static x => x.Kind == NextRecording.Kind.Event).Select(static x => MemoryMarshal.Read<float>(x.What.AsSpan(4)))];
    }

    /// <summary>What he types is not in it: with the keys in a text only that one was pressed, and what comes in the same turn as another key, which may have opened one.</summary>
    [Fact]
    public void WhatIsTypedIsNotWrittenDown()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-recording-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path;
            using (var recording = new NextRecording(folder, static _ => { }))
            {
                ((IEnbHostFeature)recording).Session(null!);
                path = recording.Path!;
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_W); // flies
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_P); // in the same turn
                Turn(recording);
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_D);
                Turn(recording);
                var before = EnbInputGadget.ActiveUI;
                EnbInputGadget.ActiveUI = (EnbInputGadget)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbTextGadget));
                GC.SuppressFinalize(EnbInputGadget.ActiveUI);
                try { Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q); }
                finally { EnbInputGadget.ActiveUI = before; }
                Turn(recording);
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q, up: true); // the text is closed, and its last letter goes up
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_D, up: true); // that one was told
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_D, up: true);
                fixed (byte* text = "notreal1\0"u8)
                {
                    SDL.SDL_Event e = default;
                    e.type = (uint)SDL.SDL_EventType.SDL_EVENT_TEXT_INPUT;
                    e.text.text = text;
                    recording.Heard(in e);
                }
            }

            var all = Read(path).Where(static x => x.Kind == NextRecording.Kind.Event).ToArray();
            Assert.Equal([(uint)SDL.SDL_Scancode.SDL_SCANCODE_W, 0u, (uint)SDL.SDL_Scancode.SDL_SCANCODE_D, 0u, 0u, (uint)SDL.SDL_Scancode.SDL_SCANCODE_D, 0u, 0u], all.Select(static x => MemoryMarshal.Read<uint>(x.What.AsSpan(20))));
            Assert.All(all, static x => Assert.Equal(32, x.What.Length));
            Assert.Equal(-1, File.ReadAllBytes(path).AsSpan().IndexOf("notreal1"u8));
        }
        finally { Directory.Delete(folder, true); }

        // The next turn: a recording without a client has no pictures.
        static void Turn(NextRecording recording)
        {
            var field = typeof(NextRecording).GetField("_pictures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            field.SetValue(recording, (long)field.GetValue(recording)! + 1);
        }
    }

    private static void Key(NextRecording recording, SDL.SDL_Scancode place, bool up = false)
    {
        SDL.SDL_Event e = default;
        e.type = (uint)(up ? SDL.SDL_EventType.SDL_EVENT_KEY_UP : SDL.SDL_EventType.SDL_EVENT_KEY_DOWN);
        e.key.scancode = place;
        recording.Heard(in e);
    }

    private sealed class Paged : IEnbRecordedHost
    {
        public EnbHostWindow Window => null!;
        public EnbHostNetwork Network => null!;
        public EnbTurnMarks Marks => null!;
        public EnbClientWorld World => null!;
        public bool Front => true;
        public bool HasPage { get; set; }
    }

    /// <summary>With a page of the browser there not even that something was typed is in it, also of the black box: how many letters a password has is nobody's business. The mouse is, and what was held in the game before goes up there.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OfWhatIsTypedIntoAPageNothingIsThere(bool box)
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-recording-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path;
            using (var recording = new NextRecording(folder, static _ => { }) { WithoutNames = box })
            {
                ((IEnbHostFeature)recording).Session(null!);
                path = recording.Path!;
                var host = new Paged();
                recording.Host = host;
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_W);
                host.HasPage = true;
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_W, up: true);
                fixed (byte* text = "q\0"u8)
                    for (int i = 0; i < 8; i++)
                    {
                        Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q);
                        SDL.SDL_Event e = default;
                        e.type = (uint)SDL.SDL_EventType.SDL_EVENT_TEXT_INPUT;
                        e.text.text = text;
                        recording.Heard(in e);
                        Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q, up: true);
                    }

                Move(recording, 7);
                // The key that sends the page away goes up when there is none any more.
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_ESCAPE);
                host.HasPage = false;
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_ESCAPE, up: true);
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_ESCAPE, up: true);
                recording.Host = null;
            }

            uint down = (uint)SDL.SDL_EventType.SDL_EVENT_KEY_DOWN, goes = (uint)SDL.SDL_EventType.SDL_EVENT_KEY_UP;
            Assert.Equal([down, goes, (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, goes], Read(path).Where(static x => x.Kind == NextRecording.Kind.Event).Select(static x => MemoryMarshal.Read<uint>(x.What)));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>Of a box that shows stars, as that for the password of a chat channel, as little is there as of a page; of another line that something was pressed and typed.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OfAPasswordNothingIsThere(bool stars)
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-recording-" + Guid.NewGuid().ToString("N"));
        var before = EnbInputGadget.ActiveUI;
        try
        {
            string path;
            using (var recording = new NextRecording(folder, static _ => { }) { WithoutNames = true })
            {
                ((IEnbHostFeature)recording).Session(null!);
                path = recording.Path!;
                var box = (EnbTextGadget)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbTextGadget));
                GC.SuppressFinalize(box);
                box.AsStars5C = stars;
                EnbInputGadget.ActiveUI = box;
                fixed (byte* text = "q\0"u8)
                    for (int i = 0; i < 4; i++)
                    {
                        Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q);
                        SDL.SDL_Event e = default;
                        e.type = (uint)SDL.SDL_EventType.SDL_EVENT_TEXT_INPUT;
                        e.text.text = text;
                        recording.Heard(in e);
                        Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_Q, up: true);
                    }

                // Enter closes the box and goes up behind it.
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_RETURN);
                EnbInputGadget.ActiveUI = null;
                Key(recording, SDL.SDL_Scancode.SDL_SCANCODE_RETURN, up: true);
                Move(recording, 7);
            }

            var all = Read(path).Where(static x => x.Kind == NextRecording.Kind.Event).ToArray();
            Assert.Equal(stars ? 1 : 15, all.Length);
            Assert.Equal((uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, MemoryMarshal.Read<uint>(all[^1].What));
        }
        finally
        {
            EnbInputGadget.ActiveUI = before;
            Directory.Delete(folder, true);
        }
    }

    /// <summary>What the PC did beside the game: a thread that works has its cycles and its name, the processors are all there, and of other programs there is no more than a name. After the first times nothing is taken from the heap.</summary>
    [Fact]
    public void WhatThePcDidBesideItIsThere()
    {
        if (!OperatingSystem.IsWindows()) return;
        bool over = false;
        uint worker = 0;
        var works = new Thread(() =>
        {
            Volatile.Write(ref worker, NextRecordingLoad.GetCurrentThreadId());
            while (!Volatile.Read(ref over)) { }
        }) { IsBackground = true, Name = "works for a test" };
        works.Start();
        try
        {
            SpinWait.SpinUntil(() => Volatile.Read(ref worker) != 0);
            List<string> said = [];
            Action<string> say = said.Add;
            using var load = new NextRecordingLoad(NextRecordingLoad.GetCurrentThreadId());
            load.Begin(say);
            var first = Second.Of(load.Take(say));
            Assert.Empty(first.Programs); // since when?
            var since = System.Diagnostics.Stopwatch.StartNew();
            Thread.Sleep(400);
            var second = Second.Of(load.Take(say));
            double all = since.Elapsed.TotalSeconds;
            string head = Assert.Single(said, static s => s.StartsWith("cycles ", StringComparison.Ordinal));
            string[] words = head.Split(' ');
            double perSecond = double.Parse(words[1], System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(perSecond, 5e8, 8e9);
            Assert.Equal(NextRecordingLoad.GetCurrentThreadId().ToString(System.Globalization.CultureInfo.InvariantCulture), words[3]);
            ulong cores = words[5..].Aggregate(0ul, static (sum, mask) => sum | ulong.Parse(mask, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal(Math.Min(64, Environment.ProcessorCount), System.Numerics.BitOperations.PopCount(cores));
            Assert.Contains($"thread {worker} works for a test", said);
            Assert.InRange((second.CyclesOf(worker) - first.CyclesOf(worker)) / perSecond, all * .2, all * 1.1);
            Assert.True((second.CyclesOf(NextRecordingLoad.GetCurrentThreadId()) - first.CyclesOf(NextRecordingLoad.GetCurrentThreadId())) / perSecond < all * .5); // it slept
            Assert.Equal(Math.Min(64, Environment.ProcessorCount), second.Processors.Length);
            Assert.True(second.Processors.Zip(first.Processors).Sum(static p => p.First.User + p.First.Kernel - p.First.Quiet - (p.Second.User + p.Second.Kernel - p.Second.Quiet)) > 1_000_000); // 100 ms of work somewhere
            Assert.True(second.Faults >= first.Faults && first.Faults > 0 && second.Ran > 5);
            Assert.InRange(second.Programs.Length, 1, NextRecordingLoad.Busiest);
            Assert.Equal(second.Programs.OrderByDescending(static p => p.Cycles), second.Programs);
            Assert.All(second.Programs, static p => Assert.True(p.Name.Length > 0 && p.Count > 0 && !p.Name.Contains('\\'), p.Name));
            Assert.True(second.Programs.Sum(static p => (double)p.Cycles) / perSecond < all * 1.5 * Environment.ProcessorCount); // of this time, not since they began
            for (int i = 0; i < 20; i++) load.Take(say);
            long least = long.MaxValue;
            for (int i = 0; i < 10; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                load.Take(say);
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            Assert.Equal(0, least); // a thread that is new is said
            Volatile.Write(ref over, true);
            works.Join();
            Assert.True(SpinWait.SpinUntil(() => !Second.Of(load.Take(say)).Has(worker), 5000)); // one that has ended is no longer there
        }
        finally
        {
            Volatile.Write(ref over, true);
            works.Join();
        }
    }

    internal sealed record Second((long Quiet, long Kernel, long User)[] Processors, (uint Id, ulong Cycles)[] Threads, (ulong Cycles, int Count, string Name)[] Programs, uint Faults, int Ran)
    {
        public bool Has(uint thread) => Threads.Any(t => t.Id == thread);
        public ulong CyclesOf(uint thread) => Threads.Single(t => t.Id == thread).Cycles;
        public static Second Of(ReadOnlySpan<byte> what)
        {
            var head = MemoryMarshal.Cast<byte, int>(what[..NextRecordingLoad.HeadSize]);
            int processors = head[0], threads = head[1], programs = head[2], at = NextRecordingLoad.HeadSize;
            Assert.Equal(what.Length, at + processors * NextRecordingLoad.ProcessorSize + threads * NextRecordingLoad.ThreadSize + programs * NextRecordingLoad.ProgramSize);
            var first = new (long, long, long)[processors];
            for (int i = 0; i < processors; i++, at += NextRecordingLoad.ProcessorSize) first[i] = (MemoryMarshal.Read<long>(what[at..]), MemoryMarshal.Read<long>(what[(at + 8)..]), MemoryMarshal.Read<long>(what[(at + 16)..]));
            var second = new (uint, ulong)[threads];
            for (int i = 0; i < threads; i++, at += NextRecordingLoad.ThreadSize) second[i] = ((uint)MemoryMarshal.Read<ulong>(what[at..]), MemoryMarshal.Read<ulong>(what[(at + 8)..]));
            var third = new (ulong, int, string)[programs];
            for (int i = 0; i < programs; i++, at += NextRecordingLoad.ProgramSize) third[i] = (MemoryMarshal.Read<ulong>(what[at..]), MemoryMarshal.Read<int>(what[(at + 8)..]), System.Text.Encoding.UTF8.GetString(what.Slice(at + 16, NextRecordingLoad.NameSize)).TrimEnd('\0'));
            return new(first, second, third, (uint)head[3], head[5]);
        }
    }

    [Fact]
    public void TheSlowestWindowIsToldOnce()
    {
        EnbTurnParts.TakeSlowest();
        EnbTurnParts.Drew("a", 5);
        EnbTurnParts.Drew(this, 9);
        EnbTurnParts.Drew("a", 7);
        Assert.Equal((typeof(NextRecordingTests), 9), EnbTurnParts.TakeSlowest());
        Assert.Equal(((Type?)null, 0L), EnbTurnParts.TakeSlowest());
    }

    internal static List<(NextRecording.Kind Kind, long When, byte[] What)> Read(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        Assert.Equal("ENBREC1\n"u8.ToArray(), file[..8]);
        List<(NextRecording.Kind, long, byte[])> all = [];
        for (int at = 24; at < file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at + 1));
            all.Add(((NextRecording.Kind)file[at], BinaryPrimitives.ReadInt64LittleEndian(file.AsSpan(at + 5)), file[(at + NextRecording.HeadSize)..(at + NextRecording.HeadSize + length)]));
            at += NextRecording.HeadSize + length;
        }
        return all;
    }

    /// <summary>What a playing left: every datagram, a picture for each turn with its parts, and no ticket.</summary>
    internal static void Holds(string path, int datagrams, byte[][] tickets, ITestOutputHelper output)
    {
        var all = Read(path);
        output.WriteLine(string.Join(", ", all.GroupBy(static x => x.Kind).Select(static g => $"{g.Key} {g.Count()}")) + $", {new FileInfo(path).Length} bytes");
        Assert.True(all.Count(static x => x.Kind == NextRecording.Kind.In) >= datagrams);
        Assert.Contains(all, static x => x.Kind == NextRecording.Kind.Out);
        NextRecording.Of[] pictures = [.. all.Where(static x => x.Kind == NextRecording.Kind.Picture).Select(static x => MemoryMarshal.Read<NextRecording.Of>(x.What))];
        Assert.True(pictures.Length > 300);
        Assert.Equal(0u, pictures[^1].LeftOut);
        for (int i = 2; i < pictures.Length; i++)
        {
            ref var one = ref pictures[i];
            long sum = 0, whole = one.Moments[6] - pictures[i - 1].Moments[6];
            for (int k = 0; k < EnbTurnParts.Count; k++) sum += one.Parts[k];
            Assert.InRange(sum, whole - whole / 4 - 20000, whole + whole / 4 + 20000); // ticks of 100 ns: 2 ms, for another process can come in between
        }
        // On Windows: the cycles of the game's thread behind each picture, once a second the rest of the PC, and the windows as they change.
        ulong[] cycles = [.. all.Where(static x => x.Kind == NextRecording.Kind.Turn).Select(static x => MemoryMarshal.Read<ulong>(x.What))];
        Assert.Equal(pictures.Length, cycles.Length);
        for (int i = 1; i < cycles.Length; i++) Assert.True(cycles[i] > cycles[i - 1]);
        Assert.All(all.Where(static x => x.Kind == NextRecording.Kind.Turn), static x => Assert.InRange(MemoryMarshal.Read<ulong>(x.What.AsSpan(8)), 0ul, (ulong)Environment.ProcessorCount - 1));
        var seconds = all.Where(static x => x.Kind == NextRecording.Kind.Second).Select(static x => (x.When, What: Second.Of(x.What))).ToArray();
        Assert.NotEmpty(seconds);
        string[] texts = [.. all.Where(static x => x.Kind == NextRecording.Kind.Text).Select(static x => System.Text.Encoding.UTF8.GetString(x.What))];
        uint main = uint.Parse(texts.Single(static s => s.StartsWith("cycles ", StringComparison.Ordinal)).Split(' ')[3], System.Globalization.CultureInfo.InvariantCulture);
        Assert.All(seconds, s => Assert.True(s.What.Has(main)));
        string[] windows = [.. texts.Where(static s => s.StartsWith("windows", StringComparison.Ordinal))];
        output.WriteLine($"{seconds.Length} seconds, windows {string.Join(" | ", windows)}");
        Assert.True(windows.Length > 1 && windows.Zip(windows.Skip(1)).All(static w => w.First != w.Second), string.Join(" | ", windows));
        // The slowest of Next's own windows, here in each picture that has one: never longer than the picture.
        string[][] slow = [.. texts.Where(static s => s.StartsWith("slow ", StringComparison.Ordinal)).Select(static s => s.Split(' '))];
        output.WriteLine($"{slow.Length} slow, " + string.Join(", ", slow.GroupBy(static s => s[2]).Select(static g => g.Key + " " + g.Count())));
        Assert.True(slow.Length > 50 && slow.All(static s => s.Length == 4 && s[2].StartsWith("EnbOwn", StringComparison.Ordinal)));
        Assert.Contains(slow, static s => double.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture) >= double.Parse(s[3], System.Globalization.CultureInfo.InvariantCulture) && s[3] != "0.0");
        Assert.Contains(pictures, static p => p.Objects > 1 && p.Draws > 0 && p.Parts[(int)EnbTurnParts.Part.World] > 0 && p.Parts[(int)EnbTurnParts.Part.Packets] > 0);
        Assert.Contains(all, static x => x.Kind == NextRecording.Kind.Text && System.Text.Encoding.UTF8.GetString(x.What).StartsWith("kind 0 ", StringComparison.Ordinal));
        Assert.Contains(all, static x => x.Kind == NextRecording.Kind.Event && MemoryMarshal.Read<uint>(x.What) == (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION && (MemoryMarshal.Read<float>(x.What.AsSpan(4)), MemoryMarshal.Read<float>(x.What.AsSpan(8))) == (321f, 234f));
        byte[] file = File.ReadAllBytes(path);
        foreach (byte[] ticket in tickets) if (ticket.Distinct().Count() > 2) Assert.Equal(-1, file.AsSpan().IndexOf(ticket));
    }
}
