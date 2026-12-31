using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>SoundBufferClass 009FBC70 and StreamSoundBufferClass 009FC0F0. Heads are read by the mixer's AIL_WAV_info; expected values by
/// hand.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundBufferTests : IDisposable
{
    private sealed class File(string name, byte[] bytes) : IEnbFileClass
    {
        public int Opens, Closes, Position, Short;
        public int? Claimed;
        public bool Breaks;
        public bool IsOpen { get; set; }
        public bool IsAvailable(int forced) => true;
        public int Open(int mode) { Assert.Equal(1, mode); Opens++; IsOpen = true; Position = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
            if (Breaks) throw new IOException("broken");
            if (!IsOpen) return 0;
            int n = Math.Max(0, Math.Min(buffer.Length, bytes.Length - Position - Short));
            bytes.AsSpan(Position, n).CopyTo(buffer);
            Position += n;
            return n;
        }
        public int Seek(int offset, int origin) => throw new NotSupportedException();
        public int Write(ReadOnlySpan<byte> buffer) => throw new NotSupportedException();
        public int Tell() => Position;
        public int Size() => Claimed ?? bytes.Length;
        public void Close() { Closes++; IsOpen = false; }
        public uint GetDateTime() => 0;
        public string FileName() => name;
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? file) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
    }

    private sealed class Files(File? file) : IEnbFileFactory
    {
        public readonly List<string> Calls = [];
        public IEnbFileClass? GetFile(string name) { Calls.Add("get " + name); return file; }
        public void ReturnFile(IEnbFileClass back) { Assert.Same(file, back); Calls.Add("return"); }
    }

    private readonly IEnbMilesDevice _device = EnbMiles.Device;

    public EnbSoundBufferTests() => EnbMiles.Device = new EnbMilesSoftwareDevice();

    public void Dispose()
    {
        EnbMiles.Device = _device;
        EnbGameFiles.StartOver();
    }

    private static byte[] Wave(int channels, int bits, int rate, int dataBytes)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + dataBytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate);
        w.Write(rate * channels * bits / 8); w.Write((short)(channels * bits / 8)); w.Write((short)bits); w.Write("data"u8); w.Write(dataBytes); w.Write(new byte[dataBytes]);
        return stream.ToArray();
    }

    private static EnbSoundBufferClass* New() => EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
    private static EnbSoundBufferClass* NewStream() => EnbStreamSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
    private static string? Name(EnbSoundBufferClass* b) => Marshal.PtrToStringAnsi((nint)b->Vt->GetFileName(b));

    [Fact]
    public void ANewBufferIsEmptyWithTheAdpcmFormat()
    {
        foreach (nint p in new[] { (nint)New(), (nint)NewStream() })
        {
            var b = (EnbSoundBufferClass*)p;
            Assert.Equal((1, 0u, 0u, 0u, 0u, 0u, 0x11u), (b->Counted.RefCount, b->Vt->GetRawLength(b), b->Vt->GetDuration(b), b->Vt->GetRate(b), b->Vt->GetBits(b), b->Vt->GetChannels(b), b->Vt->GetFormat(b)));
            Assert.True(b->Vt->GetRawBuffer(b) == null && b->Vt->GetFileName(b) == null);
            EnbHeapRefCountClass.ReleaseRef(&b->Counted);
        }
    }

    [Fact]
    public void AFileIsReadWholeAndItsHeadTellsTheRest()
    {
        var file = new File("a.wav", Wave(2, 16, 22050, 88200));
        var b = New();
        Assert.True(b->Vt->LoadFromFileObject(b, file));
        // 88244 bytes of the whole file over 88200 a second: 1000.4988 ms, chopped.
        Assert.Equal((88244u, 1000u, 22050u, 16u, 2u, 1u), (b->Vt->GetRawLength(b), b->Vt->GetDuration(b), b->Vt->GetRate(b), b->Vt->GetBits(b), b->Vt->GetChannels(b), b->Vt->GetFormat(b)));
        Assert.Equal("a.wav", Name(b));
        Assert.Equal((byte)'R', *(byte*)b->Vt->GetRawBuffer(b));
        Assert.False(b->Vt->IsStreaming(b));
        Assert.Equal((1, 1), (file.Opens, file.Closes));
        file.Open(1);
        Assert.True(b->Vt->LoadFromFileObject(b, file));
        Assert.Equal((2, 1), (file.Opens, file.Closes));   // one that was open stays so
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AFileThatGivesLessThanItsSizeLeavesTheNameOnly()
    {
        var b = New();
        Assert.False(b->Vt->LoadFromFileObject(b, new File("cut.wav", Wave(1, 8, 8000, 100)) { Short = 1 }));
        Assert.Equal((0u, 0u, 0x11u, "cut.wav"), (b->Vt->GetRawLength(b), b->Vt->GetRate(b), b->Vt->GetFormat(b), Name(b)));
        Assert.True(b->Vt->GetRawBuffer(b) == null);
        Assert.False(b->Vt->LoadFromFileObject(b, new File("empty.wav", [])));
        Assert.Equal("empty.wav", Name(b));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void ANameGoesThroughTheFileFactoryAndTheFileComesBack()
    {
        var files = new Files(new File("found.wav", Wave(1, 8, 8000, 100)));
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(files);
        var b = New();
        fixed (byte* name = "x.wav\0"u8) Assert.True(b->Vt->LoadFromFile(b, name));
        Assert.Equal(["get x.wav", "return"], files.Calls);
        Assert.Equal("found.wav", Name(b));
        Assert.False(b->Vt->LoadFromFile(b, null));
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new Files(null));
        fixed (byte* name = "y.wav\0"u8) Assert.False(b->Vt->LoadFromFile(b, name));
        Assert.Equal(144u, b->Vt->GetRawLength(b));   // what was loaded stays
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void ANameGoesInAndOutByteForByte()
    {
        var files = new Files(new File("\u00E9t\u00FF.wav", Wave(1, 8, 8000, 100)));
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(files);
        var b = New();
        fixed (byte* name = new byte[] { 0xE9, 0x80, (byte)'a', 0 }) Assert.True(b->Vt->LoadFromFile(b, name));
        Assert.Equal("get \u00E9\u0080a", files.Calls[0]);
        Assert.Equal([0xE9, (byte)'t', 0xFF, (byte)'.', (byte)'w', (byte)'a', (byte)'v', 0], new ReadOnlySpan<byte>(b->Vt->GetFileName(b), 8).ToArray());
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void MemoryIsCopiedUnderTheNameUnknown()
    {
        byte[] wave = Wave(1, 8, 8000, 4000);
        var b = New();
        fixed (byte* p = wave)
        {
            Assert.True(b->Vt->LoadFromMemory(b, p, (uint)wave.Length));
            Assert.True(b->Vt->GetRawBuffer(b) != p);
            Assert.Equal((4044u, 505u, "unknown.wav"), (b->Vt->GetRawLength(b), b->Vt->GetDuration(b), Name(b)));   // 505.5 ms
            Assert.False(b->Vt->LoadFromMemory(b, p, 0));
        }
        Assert.Equal(0u, b->Vt->GetRawLength(b));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AStreamTakesNameSizeAndHeadAndNoBytes()
    {
        var file = new File("m.wav", Wave(1, 16, 8000, 160000));
        var b = NewStream();
        Assert.True(b->Vt->LoadFromFileObject(b, file));
        Assert.True(b->Vt->IsStreaming(b) && b->Vt->GetRawBuffer(b) == null);
        Assert.Equal((160044u, 10002u, "m.wav"), (b->Vt->GetRawLength(b), b->Vt->GetDuration(b), Name(b)));   // 10002.75 ms
        Assert.Equal((0x1000, 1, 1), (file.Position, file.Opens, file.Closes));
        Assert.False(b->Vt->LoadFromMemory(b, null, 5));
        Assert.True(b->Vt->LoadFromFile(b, null));   // true, and nothing is done
        b->Vt->FreeBuffer(b);
        Assert.Equal((160044u, "m.wav"), (b->Vt->GetRawLength(b), Name(b)));
        Assert.True(((EnbStreamSoundBufferClassVt*)b->Vt)->Slot44(b, 0, 0, 0));
        Assert.True(b->Vt->LoadFromFileObject(b, new File("m.mp3", new byte[500])));   // no WAVE head: nothing is known of it
        Assert.Equal((500u, 0u, 0u, 0x11u), (b->Vt->GetRawLength(b), b->Vt->GetDuration(b), b->Vt->GetRate(b), b->Vt->GetFormat(b)));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AStreamThatWasOpenStaysOpen()
    {
        var file = new File("m.wav", Wave(1, 16, 8000, 16000));
        file.Open(1);
        var b = NewStream();
        Assert.True(b->Vt->LoadFromFileObject(b, file));
        Assert.Equal((1, 0, true), (file.Opens, file.Closes, file.IsOpen));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    // The data chunk behind a junk chunk: its 8 bytes end at 0x1000, or 2 later.
    [Theory]
    [InlineData(0x1000 - 36 - 8 - 8, 8000u)]
    [InlineData(0x1000 - 36 - 8 - 6, 0u)]
    public void AStreamKnowsNothingOfAHeadBehindTheFirst4096Bytes(int junk, uint rate)
    {
        byte[] plain = Wave(1, 16, 8000, 16000), wave = new byte[plain.Length + 8 + junk];
        plain.AsSpan(0, 36).CopyTo(wave);
        "junk"u8.CopyTo(wave.AsSpan(36));
        BitConverter.TryWriteBytes(wave.AsSpan(40), junk);
        BitConverter.TryWriteBytes(wave.AsSpan(4), wave.Length - 8);
        plain.AsSpan(36).CopyTo(wave.AsSpan(44 + junk));
        var b = NewStream();
        Assert.True(b->Vt->LoadFromFileObject(b, new File("late.wav", wave)));
        Assert.Equal((rate, (uint)wave.Length), (b->Vt->GetRate(b), b->Vt->GetRawLength(b)));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void TheLengthIsRoundedToAFloatTwice()
    {
        var b = New();
        Assert.True(b->Vt->LoadFromFileObject(b, new File("a.wav", Wave(1, 16, 22050, 1411200))));
        // 1411244 / 44100 = 32.000998: as a float 32.001; times 1000 is 32000.998, whose nearest float (steps of 1/512) chops to 32000,
        // and the float 32.000999 times 1000 is rounded up to 32001.
        Assert.Equal(32001u, b->Vt->GetDuration(b));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AHeadWithoutBitsHasNoLength()
    {
        byte[] wave = Wave(1, 16, 22050, 1000);
        BitConverter.TryWriteBytes(wave.AsSpan(20), (short)0x55);   // an MP3 in a WAVE file
        BitConverter.TryWriteBytes(wave.AsSpan(34), (short)0);
        var b = New();
        fixed (byte* p = wave) Assert.True(b->Vt->LoadFromMemory(b, p, (uint)wave.Length));
        Assert.Equal((0u, 22050u, 0x55u), (b->Vt->GetDuration(b), b->Vt->GetRate(b), b->Vt->GetFormat(b)));
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoadThatThrowsGivesTheLockBack(bool stream)
    {
        var miles = new EnbMilesSoftwareDevice();
        EnbMiles.Device = miles;
        var b = stream ? NewStream() : New();
        bool thrown = false;
        try { b->Vt->LoadFromFileObject(b, new File("a.wav", Wave(1, 16, 8000, 100)) { Breaks = true }); }
        catch (IOException) { thrown = true; }
        Assert.True(thrown);
        b->Vt->LoadFromFileObject(b, new File("b.wav", Wave(1, 16, 8000, 100)));
        fixed (byte* p = Wave(1, 16, 8000, 100)) b->Vt->LoadFromMemory(b, p, 144);
        bool free = false;
        var other = new Thread(() => { miles.AIL_lock(); miles.AIL_unlock(); free = true; }) { IsBackground = true };
        other.Start();
        other.Join(TimeSpan.FromSeconds(60));   // waits that long only when the lock is held
        Assert.True(free);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void AFileOf2GigabytesIsRefused()
    {
        var file = new File("a.wav", Wave(1, 16, 8000, 100)) { Claimed = int.MinValue };
        var b = New();
        Assert.False(b->Vt->LoadFromFileObject(b, file));
        Assert.Equal((0u, 1), (b->Vt->GetRawLength(b), file.Closes));
        Assert.True(b->Vt->GetRawBuffer(b) == null);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void TheLastReleaseFreesNameBytesAndBufferWithoutACallOfMiles()
    {
        byte[] wave = Wave(1, 8, 8000, 3000);
        fixed (byte* p = wave)
            for (int kind = 0; kind < 2; kind++)
            {
                var b = kind == 0 ? New() : NewStream();
                if (kind == 0) b->Vt->LoadFromMemory(b, p, (uint)wave.Length);
                else b->Vt->SetFileName(b, p);
                var miles = new RecordingMilesDevice();
                IEnbMilesDevice before = EnbMiles.Device;
                EnbMiles.Device = miles;
                b->Vt->Counted.ScalarDeletingDestructor(&b->Counted, 0);   // without the free: what is left can be looked at
                Assert.Empty(miles.Take());
                EnbMiles.Device = before;
                Assert.True(b->Buffer == null && b->FileName == null && b->Length == 0);
                EnbRetailHeap.FreeMemory(b);
            }
    }

    [Fact]
    public void ABufferFromMemoryTakesNothingFromTheGcHeap()
    {
        byte[] wave = Wave(1, 8, 8000, 100);
        fixed (byte* p = wave)
        {
            Round(p, (uint)wave.Length);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Round(p, (uint)wave.Length);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }

    private static void Round(byte* p, uint bytes)
    {
        var b = New();
        b->Vt->LoadFromMemory(b, p, bytes);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }
}
