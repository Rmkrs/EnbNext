using System.Buffers.Binary;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The timed effects of net7proxy.exe: 00404490 and 004046B0 take them in, 004049F0 ends and begins them (raw).</summary>
public sealed unsafe class EnbProxyEffectTests : IDisposable
{
    private readonly EnbProxy _proxy;
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private uint _clock = 50000;

    public EnbProxyEffectTests()
    {
        _proxy = new EnbProxy(true, true, static (_, _, _, _) => { }, () => _clock) { Line = _line };
        _proxy.StartWorkers();
        _clock += 1000;
        _proxy.RunDueJobs();
    }

    public void Dispose()
    {
        _proxy.Dispose();
        EnbClientLine.Release(_line);
        EnbClientLine.Release(_line);
    }

    private uint Now => _clock - 50000;

    private static byte[] Body(params object[] fields)
    {
        var body = new MemoryStream();
        using var to = new BinaryWriter(body);
        foreach (object field in fields)
            switch (field)
            {
                case int v: to.Write(v); break;
                case uint v: to.Write(v); break;
                case short v: to.Write(v); break;
                case byte v: to.Write(v); break;
                case float v: to.Write(v); break;
                default: throw new ArgumentException(field.GetType().Name);
            }
        return body.ToArray();
    }

    // As a direct datagram's frame it is always passed on; what is held back shows only in a stream. So this goes through one.
    private bool Give(ushort opcode, byte[] body)
    {
        var datagram = new byte[16 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
        BinaryPrimitives.WriteInt16LittleEndian(datagram.AsSpan(12), (short)(4 + body.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(datagram.AsSpan(14), opcode);
        body.CopyTo(datagram, 16);
        fixed (byte* at = datagram) Assert.True(_proxy.Stream(at, 4 + body.Length));
        var received = Received();
        if (received.Count != 0) Assert.Equal((opcode, Convert.ToHexString(body)), received[^1]);
        _removed = received.Count > 1 ? received[0].Body : null;
        return received.Count != 0;
    }

    private string? _removed;

    private List<(int Opcode, string Body)> Received()
    {
        var frames = new List<(int, string)>();
        byte[] bytes = new byte[100000];
        int count;
        fixed (byte* at = bytes) count = Math.Max(0, _line->Read(at, bytes.Length));
        for (int i = 0, length; i < count; i += length)
        {
            length = BitConverter.ToInt16(bytes, i);
            frames.Add((BitConverter.ToUInt16(bytes, i + 2), Convert.ToHexString(bytes, i + 4, length - 4)));
        }
        return frames;
    }

    private static string Hex(uint value) => Convert.ToHexString(BitConverter.GetBytes(value));

    private uint RunUntilSomethingComes(uint limit)
    {
        for (uint i = 50; i <= limit; i += 50)
        {
            _clock += 50;
            _proxy.RunDueJobs();
            _seen = Received();
            if (_seen.Count != 0) return i;
        }
        return 0;
    }

    private List<(int Opcode, string Body)> _seen = [];

    private static byte[] ObjectEffect(int effect, short duration, int stamp = 7) => Body((byte)6, 100, (short)3, effect, stamp, duration);

    [Fact]
    public void AnEffectWithADurationIsTakenAwayAQuarterOfASecondAfterIt()
    {
        Assert.True(Give(0x09, ObjectEffect(5, 1000)));
        Assert.Equal(1, _proxy.TimedEffects);
        uint after = RunUntilSomethingComes(5000);
        Assert.Equal((0x0F, "05000000"), Assert.Single(_seen));
        Assert.InRange(after, 1251u, 1400u);        // one of the three groups at each pass of 50 ms
        Assert.Equal(0, _proxy.TimedEffects);
        Assert.True(Give(0x09, ObjectEffect(5, 0)));
        Assert.True(Give(0x09, ObjectEffect(5, -1)));
        Assert.True(Give(0x09, Body((byte)1, 100, (short)3, 5)));
        Assert.Equal(0, _proxy.TimedEffects);       // none without a duration
    }

    [Theory]
    [InlineData(32099, false, 0)]
    [InlineData(32101, true, 250)]
    [InlineData(32200, true, 25000)]
    [InlineData(32201, false, 0)]
    public void ADurationOf32100AndUpIsADelay(int duration, bool held, uint delay)
    {
        Assert.Equal(!held, Give(0x09, ObjectEffect(5, (short)duration, 9)));
        if (!held) return;
        uint after = RunUntilSomethingComes(30000);
        Assert.InRange(after, delay + 1, delay + 150);
        Assert.Equal((0x09, "03" + "64000000" + "0300" + "05000000" + Hex(9 + delay)), Assert.Single(_seen));
        Assert.Equal(0, _proxy.TimedEffects);       // begun, and nobody ends it
    }

    [Fact]
    public void ADelayOfNothingBeginsWithTheNextPass()
    {
        Assert.False(Give(0x09, ObjectEffect(5, 32100, 0)));
        Assert.InRange(RunUntilSomethingComes(1000), 1u, 150u);
        Assert.Equal("03" + "64000000" + "0300" + "05000000" + Hex(Now), Assert.Single(_seen).Body);     // no time: the proxy's
    }

    [Fact]
    public void ABegunEffectHasItsOffsetsInEighths()
    {
        // Flags 4, 8, 0x10, 0x20: the field of 8 is read over.
        Assert.False(Give(0x09, Body((byte)0x3E, 100, (short)3, 5, 9, (short)32100, 99f, 12.9f, -8.9f)));
        RunUntilSomethingComes(1000);
        Assert.Equal("33" + "64000000" + "0300" + "05000000" + "09000000" + "0000C03F" + "000080BF", Assert.Single(_seen).Body);
        Assert.False(Give(0x09, Body((byte)0x36, 100, (short)3, 5, 9, (short)32100, 0.9f, 65536f * 3 + 8)));
        RunUntilSomethingComes(1000);
        Assert.Equal("23" + "64000000" + "0300" + "05000000" + "09000000" + "0000803F", Assert.Single(_seen).Body);        // 0.9 is no offset; only 16 bits
    }

    private static byte[] Linked(int flags, params object[] rest) => Body([(short)flags, 200, 300, (short)4, (byte)0, .. rest]);

    [Fact]
    public void ALinkedEffectIsTakenAwayWhenItsDurationIsOver()
    {
        Assert.True(Give(0x0B, Linked(7, 6, 9, (short)500)));
        uint after = RunUntilSomethingComes(5000);
        Assert.Equal((0x0F, "06000000"), Assert.Single(_seen));
        Assert.InRange(after, 501u, 650u);          // no quarter of a second here
    }

    [Fact]
    public void ALinkedEffectWithAThirdOffsetBeginsLaterAndThenEnds()
    {
        Assert.False(Give(0x0B, Linked(0x707, 6, 9, (short)500, 2f, 3f, 700.9f)));
        uint after = RunUntilSomethingComes(5000);
        Assert.InRange(after, 701u, 850u);
        // Flag 0x100 has a 0 and flag 0x200 has nothing: the proxy's own slip.
        Assert.Equal((0x0B, "0703" + "C8000000" + "2C010000" + "0400" + "00" + "06000000" + Hex(709) + "F401" + "00000000"), Assert.Single(_seen));
        after = RunUntilSomethingComes(5000);
        Assert.InRange(after, 751u, 900u);
        Assert.Equal((0x0F, "06000000"), Assert.Single(_seen));
        Assert.False(Give(0x0B, Linked(0x407, 6, 9, (short)500, 1f)));
        RunUntilSomethingComes(5000);
        Assert.Equal("0700" + "C8000000" + "2C010000" + "0400" + "00" + "06000000" + Hex(10) + "F401", Assert.Single(_seen).Body);
    }

    [Fact]
    public void WhichLinkedEffectsAreNotKept()
    {
        Assert.True(Give(0x0B, Body((short)7, 200, 300, (short)4, (byte)'x', (byte)0, 6, 9, (short)500)));      // a name
        Assert.True(Give(0x0B, Linked(3, 6, 9)));                               // no duration
        Assert.True(Give(0x0B, Linked(0x407, 6, 9, (short)500, -1f)));
        Assert.True(Give(0x0B, Linked(0x807, 6, 9, (short)500, 0f)));
        Assert.True(Give(0x0B, Linked(0x707, 6, 9, (short)500, 1f, 1f)));       // the third offset is missing
        Assert.True(Give(0x09, Body((byte)4, 100, (short)3, 5, (byte)1)));
        Assert.True(Give(0x0B, [7, 0]));
        Assert.Equal(0, _proxy.TimedEffects);
        // The proxy's own widths for 8 (4), 0x10 (1), 0x20 (1), 0x40 (12) and 0x80 (4) stand before the field of 0x800.
        byte[] all = Linked(0x8FF, 6, 9, (short)500, 1, (byte)1, (byte)1, 1, 1, 1, 1, 2f);
        Assert.True(Give(0x0B, all));
        Assert.Equal(1, _proxy.TimedEffects);
        Assert.True(Give(0x0B, all[..^4]));
        Assert.Equal(1, _proxy.TimedEffects);
        Assert.True(Give(0x0B, Linked(0x407, 6, 9, (short)500, float.NaN)));
        Assert.Equal(2, _proxy.TimedEffects);
    }

    [Fact]
    public void AFullTableGivesUpTheOneThatEndsFirst()
    {
        for (int i = 0; i < 30; i++) Assert.True(Give(0x09, ObjectEffect(1000 + i, (short)(20000 - (i == 17 || i == 20 ? 5000 : 0)))));
        Assert.Null(_removed);
        Assert.True(Give(0x09, ObjectEffect(2000, 20000)));
        Assert.Equal(Hex(1017), _removed);          // the first of two equal ones
        Assert.True(Give(0x09, ObjectEffect(2001, 20000)));
        Assert.Equal(Hex(1020), _removed);
        Assert.Equal(30, _proxy.TimedEffects);
    }

    [Fact]
    public void WithoutAClientEverythingWaits()
    {
        Assert.False(Give(0x09, ObjectEffect(5, 32100)));
        Assert.True(Give(0x09, ObjectEffect(6, 100)));
        _proxy.Line = null;
        Assert.Equal(0u, RunUntilSomethingComes(3000));
        Assert.Equal(2, _proxy.TimedEffects);
        _proxy.Line = _line;
        RunUntilSomethingComes(1000);
        Assert.Equal([0x09, 0x0F], _seen.Select(static frame => frame.Opcode));
    }

    [Fact]
    public void AThirdOffsetBelowZeroIsNoDelayAndOnlyMinusOneIsNotKept()
    {
        Assert.True(Give(0x0B, Linked(0x407, 6, 9, (short)500, -2f)));
        Assert.True(Give(0x0B, Linked(0x407, 7, 9, (short)500, -0.5f)));
        Assert.Equal(2, _proxy.TimedEffects);
        Assert.True(Give(0x0B, Linked(0x407, 8, 9, (short)500, -1f)));
        Assert.Equal(2, _proxy.TimedEffects);
    }

    [Fact]
    public void AnEffectDoesNotBeginInThePassAtItsVeryTime()
    {
        // The first place is looked at every 150 ms: at its time, and once more after it.
        Assert.False(Give(0x0B, Linked(0x407, 6, 9, (short)500, 150f)));
        Assert.Equal(300u, RunUntilSomethingComes(5000));
    }

    [Fact]
    public void AnOffsetPast32BitsIsNone()
    {
        // 2^28 + 32 in eighths is 2^31 + 256: 0x80000000 with SSE2, not the 256 of a conversion to 64 bits.
        Assert.False(Give(0x0B, Linked(0x507, 6, 9, (short)500, 268435488f, 150f)));
        RunUntilSomethingComes(5000);
        Assert.StartsWith("0700", Assert.Single(_seen).Body);
    }

    [Fact]
    public void AHandoffEndsTheEffectsThatRunAndThoseThatWait()
    {
        Assert.True(Give(0x09, ObjectEffect(5, 1000)));
        Assert.False(Give(0x09, ObjectEffect(6, 32104)));       // begins in a second
        Assert.Equal(2, _proxy.TimedEffects);
        Assert.True(Give(0x3A, new byte[16]));
        Assert.Equal(0, _proxy.TimedEffects);
        Assert.Equal(0u, RunUntilSomethingComes(5000));         // the proxy tells the client of the next sector
        Assert.True(Give(0x09, ObjectEffect(7, 1000)));
        Assert.InRange(RunUntilSomethingComes(5000), 1000u, 1500u);
        Assert.Equal((0x0F, Hex(7)), Assert.Single(_seen));
    }

    [Fact]
    public void EffectsMakeNothingOnTheGcHeap()
    {
        byte* frame = stackalloc byte[64];
        byte[] body = ObjectEffect(5, 32100);
        *(short*)frame = (short)(16 + body.Length);
        *(short*)(frame + 12) = (short)(4 + body.Length);
        *(ushort*)(frame + 14) = 0x09;
        body.CopyTo(new Span<byte>(frame + 16, 48));
        byte* sink = stackalloc byte[4096];
        Round(frame, body.Length, sink, 60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round(frame, body.Length, sink, 1000);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private void Round(byte* frame, int length, byte* sink, int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            _proxy.Stream(frame, 4 + length);
            _clock += 50;
            _proxy.RunDueJobs();
            while (_line->Read(sink, 4096) > 0) { }
        }
    }
}
