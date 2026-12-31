using System.Diagnostics;
using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The MP3 decoder in one block of memory. What it gives was compared bit for bit with the NLayer it was moved from, over the nine
/// speeches of Next, all the MP3 files of the game and the made ones below; the sums here are of what both gave.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMp3Layer3Tests
{
    private static List<(string Name, Func<byte[]> Bytes)> Files()
    {
        string? at = AppContext.BaseDirectory;
        while (at != null && !Directory.Exists(Path.Combine(at, "src", "EnbNext.App"))) at = Path.GetDirectoryName(at);
        var files = new List<(string, Func<byte[]>)>();
        foreach (string p in Directory.GetFiles(Path.Combine(at!, "src", "EnbNext.App", "Assets", "Audio", "CharacterCreation"), "*.mp3").Order())
            files.Add((Path.GetFileName(p), () => File.ReadAllBytes(p)));
        Assert.Equal(9, files.Count);
        return files;
    }

    private static bool Same(ReadOnlySpan<float> a, ReadOnlySpan<float> b) => MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));

    // The sum of what it gives from here on, for so many values at most.
    private static string Sum(EnbMp3Layer3* mine, long most, int piece)
    {
        using var sum = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        Add(sum, mine, most, piece);
        return Convert.ToHexString(sum.GetHashAndReset())[..32];
    }

    private static void Add(System.Security.Cryptography.IncrementalHash sum, EnbMp3Layer3* mine, long most, int piece)
    {
        var a = new float[piece];
        for (long at = 0; at < most;)
        {
            int n = mine->ReadSamples(a);
            sum.AppendData(MemoryMarshal.AsBytes(a.AsSpan(0, n)));
            if (n < piece) return;
            at += n;
        }
    }

    // The rate, the channels and the length of each speech, the sum of all of it, and that of the pieces from other places.
    private static readonly string[] s_speeches =
    [
        "jenquai-seeker-1.mp3 44100 1 481536 8238E8AFC585D0DCA0D4CAD09547A545 B663ADB38E884008C279D296B7DADE11",
        "jenquai-seeker-2.mp3 44100 1 1092096 771E2E78CCCB5AB854F28B2BD87B6511 50782B373BB1DFED6A4419DF4FB986C9",
        "jenquai-seeker-3.mp3 44100 1 504576 E4BB65842B0B209CC1FBBD09744F6753 236FB270E6AD9BC698B5B7925D42080B",
        "progen-privateer-1.mp3 44100 1 559872 1733D5F9B2CD2CFEAC25000FA15A8C00 B9707ECD9D01E2ACDCBBF78B43935947",
        "progen-privateer-2.mp3 44100 1 928512 E6EC720061447B4DF5337834840DB5E3 B417B43BCF507BD0C14927503E3F4A55",
        "progen-privateer-3.mp3 44100 1 536832 E7A2088FE490369E9781BF484DFC0126 607F600B8249EB40E88CB5E3617ADD3B",
        "terran-scout-1.mp3 44100 1 535680 AD0189C3B430F352A8CBC06D0A7390A7 0067664828F87BED30CBF027C3802D6F",
        "terran-scout-2.mp3 44100 1 933120 E0F699D93A76EB5B54467A6714EDF34C 71859D9ABF576EF6C1200A39D1D0AD63",
        "terran-scout-3.mp3 44100 1 536832 FEA70CAAA0DE9A20AB01FEF831F38C4E FD5C3C64247D16DC9E6C28D34B9274E2",
    ];

    /// <summary>All of it in one go; then to the start again, as a loop does, and to other places, forward and back.</summary>
    [Fact]
    public void TheSpeechesSoundAsTheyDidAlsoAfterASeekAndALoop()
    {
        var files = Files();
        var said = new List<string>();
        for (int i = 0; i < files.Count; i++)
        {
            byte[] bytes = files[i].Bytes();
            fixed (byte* p = bytes)
            {
                EnbMilesFile file = EnbMilesFile.Of(p, bytes.Length);
                EnbMp3Layer3* mine = EnbMp3Layer3.Open(&file);
                Assert.True(mine != null, files[i].Name);
                try
                {
                    long frames = mine->Length;
                    string all = Sum(mine, long.MaxValue, 2304 - 128 * (i % 5) - 2 * (i % 7));
                    using var places = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                    foreach (long to in new[] { 0, frames * (i % 10) / 11, frames * 9 / 10, 1151, 1152, frames / 3, frames })
                    {
                        Assert.True(mine->Seek(to), $"{files[i].Name}: no place {to}");
                        Add(places, mine, 9000, 1500);
                    }

                    said.Add($"{files[i].Name} {mine->SampleRate} {mine->Channels} {frames} {all} {Convert.ToHexString(places.GetHashAndReset())[..32]}");
                }
                finally { EnbMp3Layer3.Close(mine); }
            }
        }

        Assert.Equal(s_speeches, said);
    }

    private sealed class Bits(byte[] to, int at)
    {
        private int _at = at * 8;
        public void Put(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--, _at++) to[_at >> 3] |= (byte)((value >> i & 1) << 7 - (_at & 7));
        }
    }

    // Frames of sound made of random fields: every version, rate, mode of stereo, block type and scale factor code, some with a checksum, some of those wrong. Only the
    // heads have a byte 0xFF, so nothing else in it is taken for a head of any layer.
    private static byte[] Made(Random random)
    {
        int version = random.Next(3), rate = random.Next(3), bitRate = random.Next(4, 15), mode = random.Next(4), extension = mode == 1 ? random.Next(4) : 0;
        bool crc = random.Next(4) == 0, first = version == 0, mono = mode == 3;
        ReadOnlySpan<int> rates = [44100, 48000, 32000];
        int hertz = rates[rate] >> version, channels = mono ? 1 : 2, granules = first ? 2 : 1, side = first ? mono ? 17 : 32 : mono ? 9 : 17;
        int length = (first ? 144 : 72) * EnbMp3Layer3Tables.KiloBits[(first ? 0 : 15) + bitRate] * 1000 / hertz, start = 4 + (crc ? 2 : 0) + side;
        var file = new List<byte>();
        for (int f = 0; f < 12; f++)
        {
            byte[] frame;
            do
            {
                frame = new byte[length];
                (frame[0], frame[1]) = (0xFF, (byte)((version == 0 ? 0xFA : version == 1 ? 0xF2 : 0xE2) | (crc ? 0 : 1)));
                (frame[2], frame[3]) = ((byte)(bitRate << 4 | rate << 2), (byte)(mode << 6 | extension << 4));
                var bits = new Bits(frame, start - side);
                bits.Put(f == 0 ? 0 : random.Next(3) * random.Next(40), first ? 9 : 8);
                bits.Put(0, first ? mono ? 5 : 3 : channels);
                if (first) bits.Put(random.Next(1 << channels * 4), channels * 4);
                int most = Math.Min((length - start) * 8 / (granules * channels), 4095);
                for (int i = 0; i < granules * channels; i++)
                {
                    bits.Put(random.Next(most / 2, most + 1), 12);
                    bits.Put(random.Next(0, random.Next(2) == 0 ? 40 : 289), 9);
                    bits.Put(random.Next(120, 220), 8);
                    bits.Put(random.Next(first ? 16 : 512), first ? 4 : 9);
                    bool split = random.Next(2) == 0;
                    bits.Put(split ? 1 : 0, 1);
                    bits.Put(random.Next(1 << 22), 22);        // the block type, the tables and the regions
                    if (first) bits.Put(random.Next(2), 1);
                    bits.Put(random.Next(4), 2);
                }
                for (int i = start; i < length; i++) frame[i] = (byte)random.Next(255);
            }
            while (frame.AsSpan(4).Contains((byte)0xFF));
            if (crc)
            {
                uint sum = 0xFFFF;
                foreach (byte b in (byte[])[frame[2], frame[3], .. frame.AsSpan(6, side)])
                {
                    for (int i = 7; i >= 0; i--) sum = (sum << 1 ^ (((sum >> 15 ^ (uint)b >> i) & 1) != 0 ? 0x8005u : 0u)) & 0xFFFF;
                }
                if (random.Next(5) == 0) sum ^= 0x10;
                if ((sum & 0xFF) == 0xFF || sum >> 8 == 0xFF) sum = 0x1234;
                (frame[4], frame[5]) = ((byte)(sum >> 8), (byte)sum);
            }
            file.AddRange(frame);
        }
        return [.. file];
    }

    /// <summary>600 made files of every kind; also those at which NLayer threw, where the frame is left out here.</summary>
    [Fact]
    public void MadeFramesOfEveryKindSoundAsTheyDid()
    {
        using var sum = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        for (int seed = 0; seed < 600; seed++)
        {
            byte[] bytes = Made(new Random(seed));
            fixed (byte* p = bytes)
            {
                EnbMilesFile file = EnbMilesFile.Of(p, bytes.Length);
                EnbMp3Layer3* mine = EnbMp3Layer3.Open(&file);
                Assert.True(mine != null, seed.ToString());
                Add(sum, mine, long.MaxValue, 1152);
                EnbMp3Layer3.Close(mine);
            }
        }

        Assert.Equal("A420C330E9BF3742A9AA9415857E4E49", Convert.ToHexString(sum.GetHashAndReset())[..32]);
    }

    private static byte[] Damaged(byte[] whole, Random random)
    {
        byte[] file = [.. whole];
        int sound = file[0] == 'I' ? 10 + (file[6] << 21 | file[7] << 14 | file[8] << 7 | file[9]) : 0;
        switch (random.Next(6))
        {
            case 0:                                   // cut, in front or behind
                file = random.Next(2) == 0 ? file[..random.Next(file.Length)] : file[random.Next(file.Length)..];
                break;
            case 1:                                   // single bytes
                for (int i = 1 << random.Next(12); i > 0; i--) file[random.Next(file.Length)] = (byte)random.Next(256);
                break;
            case 2:                                   // the heads of frames and what stands behind them
                for (int i = sound; i + 40 < file.Length; i++)
                {
                    if (file[i] != 0xFF || (file[i + 1] & 0xE0) != 0xE0 || random.Next(4) != 0) continue;
                    file[i + random.Next(1, 40)] = (byte)random.Next(256);
                }
                break;
            case 3:                                   // the first bytes: the tag, the head of the file
                for (int i = random.Next(1, 200); i > 0; i--) file[random.Next(Math.Min(file.Length, sound + 200))] = (byte)random.Next(256);
                break;
            case 4:                                   // one frame head's fields in every frame
                int which = random.Next(1, 4);
                byte bits = (byte)random.Next(256), mask = (byte)(1 << random.Next(8) | 1 << random.Next(8));
                for (int i = sound; i + 4 < file.Length; i++)
                    if (file[i] == 0xFF && (file[i + 1] & 0xE0) == 0xE0) file[i + which] = (byte)(file[i + which] & ~mask | bits & mask);
                break;
            default:                                  // a piece of another place over this one
                int length = random.Next(1, file.Length / 2);
                file.AsSpan(random.Next(file.Length - length), length).ToArray().CopyTo(file, random.Next(file.Length - length));
                break;
        }
        return file;
    }

    [Fact]
    public void DamagedFilesGiveNoExceptionTouchNothingBesideTheBlockAndEnd()
    {
        const int copies = 150;
        List<(string Name, Func<byte[]> Bytes)> files = Files();
        const int Guard = 1 << 16;
        byte* room = (byte*)NativeMemory.Alloc((nuint)(sizeof(EnbMp3Layer3) + 2 * Guard));
        new Span<byte>(room, Guard).Fill(0xA5);
        new Span<byte>(room + Guard + sizeof(EnbMp3Layer3), Guard).Fill(0xA5);
        var mine = (EnbMp3Layer3*)(room + Guard);
        var values = new float[2304];
        int opened = 0;
        try
        {
            for (int i = 0; i < copies; i++)
            {
                var random = new Random(i);
                byte[] whole = files[random.Next(files.Count)].Bytes();
                byte[] file = Damaged(whole.Length > 60000 ? whole[..60000] : whole, random);
                fixed (byte* p = file)
                {
                    EnbMilesFile of = EnbMilesFile.Of(p, file.Length);
                    if (EnbMp3Layer3.Start(mine, &of))
                    {
                        opened++;
                        long most = (file.Length / 6 + 2L) * 2304, all = 0;
                        for (int n; (n = mine->ReadSamples(values)) == values.Length;)
                        {
                            all += n;
                            Assert.True(all <= most, $"copy {i} does not end");
                        }
                        for (int k = 0; k < 4; k++)
                        {
                            mine->Seek(random.NextInt64(Math.Max(mine->Length, 1)));
                            for (int n = 0; n < 5; n++) mine->ReadSamples(values);
                        }
                    }
                }
                Assert.True(new ReadOnlySpan<byte>(room, Guard).IndexOfAnyExcept((byte)0xA5) < 0, $"copy {i} wrote before the block");
                Assert.True(new ReadOnlySpan<byte>(room + Guard + sizeof(EnbMp3Layer3), Guard).IndexOfAnyExcept((byte)0xA5) < 0, $"copy {i} wrote behind the block");
            }
        }
        finally { NativeMemory.Free(room); }
        Assert.True(opened > copies / 2);
    }

    // ---- On the mixer. ----

    private static bool s_throws;
    private static byte[] s_bytes = [];
    private static int s_open, s_files, s_most = int.MaxValue;     // the most that one read gives
    private static readonly int[] s_places = new int[1 << 16];     // by handle; -1 when it is closed

    private static uint Open(byte* name, nint* handle)
    {
        Interlocked.Increment(ref s_open);
        *handle = Interlocked.Increment(ref s_files) & 0xFFFF;
        s_places[*handle] = 0;
        return 1;
    }
    private static void Close(nint handle)
    {
        if (Interlocked.Exchange(ref s_places[handle], -1) >= 0) Interlocked.Decrement(ref s_open);
        else s_open = int.MinValue;                                // closed twice
    }
    private static int Seek(nint handle, int offset, uint origin) => s_places[handle] = offset + (origin == 2 ? s_bytes.Length : 0);
    private static uint Read(nint handle, void* to, uint bytes)
    {
        int place = s_places[handle];
        if (place < 0) throw new InvalidOperationException("read after the close");
        if (s_throws && place > 0) throw new IOException("the disk is gone");
        int n = Math.Clamp(s_bytes.Length - place, 0, (int)Math.Min(bytes, (uint)s_most));
        s_bytes.AsSpan(place, n).CopyTo(new Span<byte>(to, n));
        s_places[handle] = place + n;
        return (uint)n;
    }

    [Fact]
    public void ThroughTheCallbacksItIsTheSameSoundAsFromMemory()
    {
        s_bytes = Files()[1].Bytes()[..60000];
        var a = new float[2304];
        var b = new float[2304];
        s_most = 777;                                              // a file that gives its bytes in small pieces
        try
        {
            fixed (byte* p = s_bytes)
            {
                nint handle;
                Open(null, &handle);
                EnbMilesFile memory = EnbMilesFile.Of(p, s_bytes.Length), file = EnbMilesFile.Of(handle, &Close, &Seek, &Read);
                file.Measure();
                Assert.Equal(memory.Length, file.Length);
                EnbMp3Layer3* x = EnbMp3Layer3.Open(&memory), y = EnbMp3Layer3.Open(&file);
                Assert.Equal((x->Length, x->Channels, x->SampleRate), (y->Length, y->Channels, y->SampleRate));
                foreach (long to in new[] { -1, 0, x->Length / 2, 5000, x->Length - 2000 })
                {
                    if (to >= 0) Assert.True(x->Seek(to) && y->Seek(to));
                    for (int n = a.Length; n == a.Length;)
                    {
                        n = x->ReadSamples(a);
                        Assert.Equal(n, y->ReadSamples(b));
                        Assert.True(Same(a.AsSpan(0, n), b.AsSpan(0, n)));
                    }
                }
                EnbMp3Layer3.Close(x);
                EnbMp3Layer3.Close(y);
                file.Close();
                file.Close();                                      // only once
            }
        }
        finally { s_most = int.MaxValue; }
        Assert.Equal(0, s_open);
    }

    [Fact]
    public void WhatOneThreadClosesWhileAnotherMixesIsFreedOnce()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = Driver(miles, out nint first);
        nint[] samples = [first, miles.AIL_allocate_sample_handle(driver), miles.AIL_allocate_sample_handle(driver), miles.AIL_allocate_sample_handle(driver)];
        byte[] whole = Files()[0].Bytes();
        s_bytes = whole[..40000];
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        bool over = false;
        Exception? thrown = null;
        int mixed = 0;
        var mixer = new Thread(() =>
        {
            var mix = new short[2048];
            try
            {
                fixed (short* to = mix) while (!Volatile.Read(ref over)) { miles.Mix(to, 1024); Interlocked.Increment(ref mixed); }
            }
            catch (Exception e) { thrown = e; }
        }) { IsBackground = true };
        mixer.Start();
        var patience = System.Diagnostics.Stopwatch.StartNew();
        bool ended = false;
        try
        {
            var random = new Random(7);
            var streams = new nint[samples.Length];
            fixed (byte* p = s_bytes, type = ".mp3\0"u8)
            {
                for (int round = 0; (round < 1500 || Volatile.Read(ref mixed) < 200) && mixer.IsAlive; round++)
                {
                    Assert.True(patience.Elapsed < TimeSpan.FromMinutes(3), $"{mixed} pieces were mixed in {round} rounds.");
                    int i = random.Next(samples.Length);
                    switch (random.Next(7))
                    {
                        case 0:
                            if (streams[i] != 0) miles.AIL_close_stream(streams[i]);
                            streams[i] = miles.AIL_open_stream_by_sample(driver, samples[i], type, 0);
                            Assert.NotEqual(0, streams[i]);
                            miles.AIL_start_stream(streams[i]);
                            break;
                        case 1:
                            miles.AIL_close_stream(streams[i]);
                            streams[i] = 0;
                            break;
                        case 2: miles.AIL_set_stream_ms_position(streams[i], random.Next(3000)); break;
                        case 3: miles.AIL_set_stream_loop_count(streams[i], random.Next(3)); break;
                        case 4:
                            Assert.Equal(1, miles.AIL_set_named_sample_file(samples[i], type, p, s_bytes.Length, 0));
                            miles.AIL_start_sample(samples[i]);
                            break;
                        case 5: miles.AIL_init_sample(samples[i]); break;
                        default: miles.AIL_stream_loop_count(streams[i]); break;
                    }
                }
                foreach (nint s in streams) miles.AIL_close_stream(s);
                foreach (nint s in samples) miles.AIL_init_sample(s);
            }
        }
        finally
        {
            Volatile.Write(ref over, true);
            ended = mixer.Join(60000);
        }
        Assert.True(ended, "The mix does not end.");
        Assert.Null(thrown);
        Assert.Equal((0, 0), (s_open, miles.Decoders));
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        miles.AIL_waveOutClose(driver);
    }

    private static nint Driver(EnbMilesSoftwareDevice miles, out nint sample)
    {
        var format = new EnbMilesWaveFormat { SamplesPerSecond = 44100 };
        nint driver;
        Assert.Equal(0, miles.AIL_waveOutOpen(&driver, null, -1, &format));
        sample = miles.AIL_allocate_sample_handle(driver);
        miles.AIL_set_file_callbacks(&Open, &Close, &Seek, &Read);
        return driver;
    }

    [Fact]
    public void FiftyShortOnesTakeNothingFromTheGcHeapAndLeaveNoBlock()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = Driver(miles, out nint sample);
        byte[] whole = Files()[0].Bytes();
        int sound = 10 + (whole[6] << 21 | whole[7] << 14 | whole[8] << 7 | whole[9]);
        s_bytes = whole[..(sound + 12000)];
        var mix = new short[8820];
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        fixed (byte* p = s_bytes, type = ".mp3\0"u8)
        fixed (short* to = mix)
        {
            byte* bytes = p, name = type;
            short* room = to;
            int heard = 0;
            void One(bool stream)
            {
                nint s = 0;
                if (stream) s = miles.AIL_open_stream_by_sample(driver, sample, name, 0);
                else if (miles.AIL_set_named_sample_file(sample, name, bytes, s_bytes.Length, 0) == 0) return;
                if (stream) miles.AIL_start_stream(s); else miles.AIL_start_sample(sample);
                miles.Mix(room, 4410);
                miles.Mix(room, 4410);
                for (int i = 0; i < 8820; i++) if (room[i] is > 100 or < -100) { heard++; break; }
                if (stream) miles.AIL_close_stream(s); else miles.AIL_end_sample(sample);
            }
            One(false);
            One(true);
            miles.AIL_init_sample(sample);
            var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++) One(i % 5 == 4);
            miles.AIL_init_sample(sample);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
            Assert.Equal((52, 0, 0), (heard, s_open, miles.Decoders));
        }
        miles.AIL_waveOutClose(driver);
    }

    [Fact]
    public void AFileThatThrowsOrIsEmptyIsRefusedAndLeavesNothing()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = Driver(miles, out nint sample);
        byte[] whole = Files()[0].Bytes();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
        fixed (byte* p = whole, type = ".mp3\0"u8)
        {
            s_bytes = whole;
            s_throws = true;
            try { Assert.Equal(0, miles.AIL_open_stream_by_sample(driver, sample, type, 0)); }
            finally { s_throws = false; }
            s_bytes = [];
            Assert.Equal(0, miles.AIL_open_stream_by_sample(driver, sample, type, 0));
            Assert.Equal(0, miles.AIL_set_named_sample_file(sample, type, p, 0, 0));
            Assert.Equal(0, miles.AIL_set_named_sample_file(sample, type, p, 10 + (whole[6] << 21 | whole[7] << 14 | whole[8] << 7 | whole[9]) + 50, 0));   // the tag and the start of one frame
        }
        Assert.Equal((0, 0), (s_open, miles.Decoders));
        Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
        miles.AIL_waveOutClose(driver);
    }

    // Frames of 128 kbit at 44100 Hz, one channel, no sound: 417 bytes.
    private static byte[] Frames(int count, Action<byte[], int>? change = null)
    {
        var file = new byte[count * 417];
        for (int i = 0; i < count; i++)
        {
            new byte[] { 0xFF, 0xFB, 0x90, 0xC0 }.CopyTo(file, i * 417);
            change?.Invoke(file, i * 417);
        }
        return file;
    }

    private static (bool Opens, long Length, long Values) Read(byte[] bytes)
    {
        fixed (byte* p = bytes)
        {
            EnbMilesFile file = EnbMilesFile.Of(p, bytes.Length);
            EnbMp3Layer3* d = EnbMp3Layer3.Open(&file);
            if (d == null) return default;
            long values = 0, length = d->Length;
            var room = new float[1000];
            for (int n; (n = d->ReadSamples(room)) > 0;) values += n;
            EnbMp3Layer3.Close(d);
            return (true, length, values);
        }
    }

    [Fact]
    public void WhatTheHeadsSayOfTheLength()
    {
        Assert.Equal((true, 10 * 1152, 10 * 1152), Read(Frames(10)));
        Assert.Equal((false, 0, 0), Read(Frames(1)));                          // two frames have to follow each other
        // What this decoder does not play is refused, also when something in it looks like the head of a frame of layer III.
        static void Noise(byte[] f, int at)
        {
            for (int i = 40; i < 417; i++) f[at + i] = (byte)(i * 7);
            new byte[] { 0xFF, 0xFB, 0x90, 0xC0 }.CopyTo(f, at + 100);
        }
        Assert.Equal((false, 0, 0), Read(Frames(10, (f, at) => { Noise(f, at); f[at + 2] = 0; })));                          // free format
        Assert.Equal((false, 0, 0), Read(Frames(10, (f, at) => { Noise(f, at); f[at + 1] = 0xFD; f[at + 2] = 0x80; })));     // layer II, 128 kbit
        byte[] first = Frames(10, (f, at) => { Noise(f, at); f[at + 1] = 0xFF; f[at + 2] = 0x40; });                        // layer I, 128 kbit: 136 bytes
        for (int i = 136; i < first.Length - 4; i += 136) first.AsSpan(0, 4).CopyTo(first.AsSpan(i));
        Assert.Equal((false, 0, 0), Read(first));
        Assert.Equal((false, 0, 0), Read([.. "RIFF\0\0\0\0WAVEfmt "u8, .. Frames(10)]));
        Assert.Equal((true, 10 * 1152, 10 * 1152), Read([0xFF, 0xFD, 0x80, 0xC0, 1, 2, 3, .. Frames(10)]));                  // one false head is none
        // An Info head of 1000 frames in a file of 9, with LAME's 576 samples before and 100 behind: it ends where the file does.
        static byte[] Head(uint frames) => Frames(10, (f, at) =>
        {
            if (at != 0) return;
            "Info"u8.CopyTo(f.AsSpan(21));
            f[28] = 1;
            f[29] = (byte)(frames >> 24); f[30] = (byte)(frames >> 16); f[31] = (byte)(frames >> 8); f[32] = (byte)frames;
            "LAME"u8.CopyTo(f.AsSpan(33));
            f[33 + 21] = 0x24; f[33 + 22] = 0; f[33 + 23] = 100;               // 0x240, 0x064
        });
        Assert.Equal((true, 1000 * 1152 - 676, 9 * 1152 - 576), Read(Head(1000)));
        Assert.Equal((true, 9 * 1152 - 676, 9 * 1152 - 676), Read(Head(9)));
        Assert.Equal((true, -676, 0), Read(Head(0)));
        Assert.True(Read(Head(0xFFFFFFFF)).Values == 0);
        // The same delays from an iTunSMPB text, in one byte a character and in two.
        foreach (bool wide in new[] { false, true })
        {
            string text = "iTunSMPB\0 00000000 00000240 00000064 0000000000002A5C";
            byte[] data = wide ? [1, 0xFF, 0xFE, .. System.Text.Encoding.Unicode.GetBytes(text.Replace("\0", "\0\uFEFF"))] : [0, .. System.Text.Encoding.ASCII.GetBytes(text)];
            byte[] tag = [.. "ID3\u0003\0\0"u8, 0, 0, (byte)(data.Length + 10 >> 7), (byte)(data.Length + 10 & 127), .. "TXXX"u8, 0, 0, 0, (byte)data.Length, 0, 0, .. data];
            Assert.Equal((true, 10 * 1152 - 676, 10 * 1152 - 676), Read([.. tag, .. Frames(10)]));
        }
    }

    [Fact]
    public void ASeekBehindTheLastFrameEndsTheSound()
    {
        byte[] bytes = Frames(10);
        fixed (byte* p = bytes)
        {
            EnbMilesFile file = EnbMilesFile.Of(p, bytes.Length);
            EnbMp3Layer3* d = EnbMp3Layer3.Open(&file);
            var room = new float[1000];
            Assert.False(d->Seek(50000));
            Assert.Equal(0, d->ReadSamples(room));
            Assert.True(d->Seek(9 * 1152 + 1100));
            Assert.Equal(1000, d->ReadSamples(room));                          // from the frame that holds the place
            Assert.Equal(152, d->ReadSamples(room));
            EnbMp3Layer3.Close(d);
        }
    }

    // All that it gives from a place on, with how often it was not zero.
    private static float[] Sound(byte[] bytes, long from)
    {
        fixed (byte* p = bytes)
        {
            EnbMilesFile file = EnbMilesFile.Of(p, bytes.Length);
            EnbMp3Layer3* d = EnbMp3Layer3.Open(&file);
            if (d == null) return [];
            if (from != 0) Assert.True(d->Seek(from));
            var all = new List<float>();
            var room = new float[1000];
            for (int n; (n = d->ReadSamples(room)) > 0;) all.AddRange(room.AsSpan(0, n));
            EnbMp3Layer3.Close(d);
            return [.. all];
        }
    }

    [Fact]
    public void AFileOfTwoKindsOfFramesIsSoughtByItsPlacesNotByTheirNumber()
    {
        byte[] half = new byte[5 * 208];                     // MPEG 2, 22050 Hz, 64 kbit, one channel: 576 samples each
        for (int i = 0; i < 5; i++) new byte[] { 0xFF, 0xF3, 0x80, 0xC0 }.CopyTo(half, i * 208);
        byte[] both = [.. half, .. Frames(5)];
        const int All = 5 * 576 + 5 * 1152;
        Assert.Equal((true, All, All), Read(both));
        // From the start of the frame that holds the place.
        foreach ((int from, int start) in new[] { (100, 0), (3000, 2880), (5194, 5184), (8000, 7488) }) Assert.Equal(All - start, Sound(both, from).Length);
    }

    [Fact]
    public void ALastFrameThatIsCutOffEndsWithZeros()
    {
        int heard = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            byte[] whole = Made(new Random(seed)), zeros = (byte[])whole.Clone();
            zeros.AsSpan(whole.Length - 60).Clear();
            float[] cut = Sound(whole[..^60], 0), filled = Sound(zeros, 0);
            if (cut.Length != filled.Length) continue;        // the cut one does not count as a frame
            Assert.True(Same(cut, filled));
            if (!Same(cut, Sound(whole, 0))) heard++;
        }
        Assert.True(heard > 0);
    }

    [Fact]
    public void AWaveAsAStreamLeavesNoBlock()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = Driver(miles, out nint sample);
        byte[][] waves = [EnbMilesStreamTests.Wave(0x11, 1, 4, 44100, 64, new byte[6400]), EnbMilesStreamTests.Wave(1, 2, 16, 44100, 4, new byte[40000])];
        var mix = new short[8820];
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        fixed (byte* type = "a.wav\0"u8)
        fixed (short* to = mix)
        {
            foreach (byte[] wave in waves)
            {
                s_bytes = wave;
                var used = (heap->GetUsedBytes(), heap->GetUsedBlocks());
                nint stream = miles.AIL_open_stream_by_sample(driver, sample, type, 0);
                Assert.NotEqual(0, stream);
                miles.AIL_start_stream(stream);
                miles.Mix(to, 4410);
                miles.AIL_close_stream(stream);
                Assert.Equal(used, (heap->GetUsedBytes(), heap->GetUsedBlocks()));
            }
        }
        Assert.Equal((0, 0), (s_open, miles.Decoders));
        miles.AIL_waveOutClose(driver);
    }

    [Fact]
    public void WhatIsRefusedIsReported()
    {
        var miles = new EnbMilesSoftwareDevice();
        nint driver = Driver(miles, out nint sample);
        var before = EnbProblemReports.Told;
        var log = new List<string>();
        EnbProblemReports.Told = (what, detail) => log.Add(detail);
        try
        {
            s_bytes = Frames(10, (f, at) => { f[at + 1] = 0xFD; f[at + 2] = 0x80; });      // layer II
            fixed (byte* p = s_bytes, stream = "stream.mp3\0"u8, memory = "memory.mp3\0"u8)
            {
                Assert.Equal(0, miles.AIL_open_stream_by_sample(driver, sample, stream, 0));
                Assert.Contains("stream.mp3", Assert.Single(log));
                log.Clear();
                Assert.Equal(0, miles.AIL_set_named_sample_file(sample, memory, p, s_bytes.Length, 0));
                Assert.Contains("memory.mp3", Assert.Single(log));
            }
        }
        finally { EnbProblemReports.Told = before; }
        Assert.Equal((0, 0), (s_open, miles.Decoders));
        miles.AIL_waveOutClose(driver);
    }
}
