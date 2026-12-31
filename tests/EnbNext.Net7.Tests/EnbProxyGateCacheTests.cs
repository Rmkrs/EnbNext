using System.Buffers.Binary;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>Gate caching of net7proxy.exe, 00414180, 004125B0 and 00412E60, and the client's frames 00402820 and actions 004025C0 that
/// begin and end it. No recording has it: the server never sent 0x202E.</summary>
public sealed unsafe class EnbProxyGateCacheTests : IDisposable
{
    private readonly EnbProxy _proxy;
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private readonly List<(ushort Opcode, byte[] Body)> _sent = [];
    private readonly List<int> _requested = [];
    private bool _asks;
    private uint _clock = 50000;

    public EnbProxyGateCacheTests()
    {
        _proxy = new EnbProxy(true, true, (_, _, datagram, length) =>
            _sent.Add((*(ushort*)(datagram + 2), new ReadOnlySpan<byte>(datagram + 12, length - 12).ToArray())), () => _clock)
        {
            Line = _line,
            Sleep = static _ => { },
        };
        Action<int> ask = _proxy.ReRequest;
        _proxy.ReRequest = number =>
        {
            _requested.Add(number);
            if (_asks) ask(number);
        };
        _proxy.Sector.Id = _proxy.Control.Id = 77;
        _proxy.Sector.Port = 3600;
        FromClient(0x02, 0x44);
        _proxy.StartWorkers();
        _clock += 10000;
    }

    public void Dispose()
    {
        _proxy.Dispose();
        EnbClientLine.Release(_line);
        EnbClientLine.Release(_line);
    }

    private void FromClient(ushort opcode, int length, params (int At, int Value)[] fields)
    {
        var body = new byte[length];
        foreach (var (at, value) in fields) BitConverter.TryWriteBytes(body.AsSpan(at), value);
        fixed (byte* bytes = body) _proxy.FromClient(opcode, bytes, length);
    }

    private void Action(int action) => FromClient(0x2C, 16, (4, action));

    private void Arrive(int sequence, params (ushort Opcode, int Value)[] records)
    {
        var datagram = new byte[12 + 8 * records.Length];
        BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
        BinaryPrimitives.WriteInt32LittleEndian(datagram.AsSpan(8), sequence);
        for (int i = 0; i < records.Length; i++)
        {
            var record = datagram.AsSpan(12 + 8 * i);
            record[0] = 8;
            BinaryPrimitives.WriteUInt16LittleEndian(record[2..], records[i].Opcode);
            BinaryPrimitives.WriteInt32LittleEndian(record[4..], records[i].Value);
        }
        fixed (byte* at = datagram) _proxy.Arrive(_proxy.Sector, at, datagram.Length, 0);
    }

    private void Passes(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _proxy.RunDueJobs();
            _clock += 100;
        }
    }

    private List<(int Opcode, int Value)> Received()
    {
        var frames = new List<(int, int)>();
        byte[] bytes = new byte[100000];
        int count;
        fixed (byte* at = bytes) count = Math.Max(0, _line->Read(at, bytes.Length));
        for (int i = 0; i < count; i += BitConverter.ToInt16(bytes, i)) frames.Add((BitConverter.ToUInt16(bytes, i + 2), BitConverter.ToInt32(bytes, i + 4)));
        return frames;
    }

    // 17 packets of the old sector; the first one has the server's word for gate caching.
    private void OldSector()
    {
        Arrive(0, (0x202E, 0));
        for (int i = 1; i < 17; i++) Arrive(i, (0x08, i));
        Passes(17);
        Assert.Equal((17, true), (_proxy.Sector.Cursor, _proxy.GateCaching));
        Received();
        _sent.Clear();
    }

    /// <summary>The handoff is packet 0 of the new sector here, so what is asked for is a packet of that one.</summary>
    [Fact]
    public void TheHandoffOfATransitionKeepsTheRequestsOfTheNewSector()
    {
        OldSector();
        Action(0x1C);
        _asks = true;
        Arrive(0, (0x3A, 5));
        Arrive(1, (0x202B, 0));                     // all before the marker is there, but the action is not sent yet
        Arrive(3, (0x08, 103));
        Passes(4);
        Assert.Equal([2], _requested);
        Action(0x07);
        Passes(1);
        Assert.Equal([(0x3A, 5)], Received());
        FromClient(0x02, 0x44);
        _sent.Clear();
        Passes(6);
        Assert.Contains(_sent, static packet => packet.Opcode == 0x2017 && packet.Body[0] == 2);
        Assert.DoesNotContain(_sent, static packet => packet.Opcode == 0x2C);       // the dock is over
        Arrive(2, (0x08, 102));
        Passes(3);
        Assert.Equal([(0x08, 102), (0x08, 103)], Received());
    }

    [Fact]
    public void ThroughAGateThePacketsWaitForTheMarkerTheHandoffAndTheClient()
    {
        OldSector();
        Action(0x12);
        Assert.Equal([0x2C], _sent.Select(static packet => packet.Opcode));
        Assert.True(_proxy.Sector.Transition && _proxy.Sector.Armed);
        Arrive(0, (0x3A, 5));
        Arrive(1, (0x34, 1), (0x08, 101));
        Arrive(3, (0x2020, 1), (0x202B, 0));
        Passes(4);
        Assert.True(_proxy.Sector.ScanMode);
        Assert.Equal([2], _requested);
        Assert.Equal(2, _proxy.Sector.Cursor);
        Assert.Empty(Received());                   // looked through, not processed: no 0x2021 for the stage either
        Assert.DoesNotContain(_sent, static packet => packet.Opcode is 0x202C or 0x2021);
        Arrive(2, (0x08, 102));
        Passes(1);
        Assert.False(_proxy.Sector.CacheComplete);
        Passes(1);                                  // number 3, the marker: 0x202C, and in the same pass the release
        Assert.Equal(new byte[4], _sent.Single(static packet => packet.Opcode == 0x202C).Body);
        Assert.Equal([(0x3A, 5)], Received());
        Assert.True(_proxy.Sector.Paused && _proxy.Sector.Transition && !_proxy.Sector.Forwards);
        Assert.False(_proxy.Sector.ScanMode || _proxy.Sector.CacheComplete || _proxy.Sector.Armed);
        Arrive(4, (0x08, 104));
        Passes(3);
        Assert.Empty(Received());
        Assert.NotEqual(0, *_proxy.Sector.Packets.At(3));               // a handoff in a transition forgets nothing

        _sent.Clear();
        FromClient(0x02, 0x44, (0x40, 0x5555));
        Assert.Empty(_sent);                        // this one is not for the sector
        Assert.True(_proxy.Sector.Forwards);
        Passes(1);
        Assert.Equal((1, false, false), (_proxy.Sector.Cursor, _proxy.Sector.Paused, _proxy.Sector.Transition));
        Passes(4);
        Assert.Equal([(0x34, 0x5555), (0x08, 101), (0x08, 102), (0x08, 104)], Received());
        Assert.Equal([0x2021], _sent.Select(static packet => packet.Opcode));
        Assert.Equal(5, _proxy.Sector.Cursor);
        FromClient(0x02, 0x44);
        Assert.Equal(0x02, _sent[^1].Opcode);
    }

    [Fact]
    public void TheReleaseWaitsForTheActionItself()
    {
        OldSector();
        Action(0x1C);                               // docking asked for: the transition without the arm
        Assert.True(_proxy.Sector.Transition && !_proxy.Sector.Armed);
        Arrive(0, (0x3A, 5));
        Arrive(1, (0x202B, 0));
        Passes(3);
        Assert.True(_proxy.Sector.CacheComplete);
        Assert.Empty(Received());
        Assert.Equal(2, _proxy.Sector.Cursor);
        Action(0x12);
        Passes(1);
        Assert.Equal([(0x3A, 5)], Received());
    }

    [Fact]
    public void AnActionSetsOnlyItsOwnMarksAndOnlyWithGateCaching()
    {
        foreach (int action in new[] { 0x12, 0x1C, 0x1D }) Action(action);
        Assert.False(_proxy.Sector.Transition || _proxy.Sector.Armed);
        OldSector();
        _proxy.Sector.CacheComplete = _proxy.Sector.Paused = _proxy.Sector.ScanMode = true;
        _proxy.Sector.Marker = 9;
        _proxy.Sector.ClientTime = 8;
        Action(0x1D);
        Action(0x12);
        Assert.True(_proxy.Sector.CacheComplete && _proxy.Sector.Paused && _proxy.Sector.ScanMode);
        Assert.Equal((9, 8u), (_proxy.Sector.Marker, _proxy.Sector.ClientTime));
        int sent = _sent.Count;
        Action(0x55);
        Assert.Equal(sent + 1, _sent.Count);        // any other goes on as it is
    }

    [Fact]
    public void TheMarkerIsLookedForInElevenRecordsAndNotInAPart()
    {
        OldSector();
        Action(0x1C);
        Arrive(0, (0x3A, 5));
        Arrive(1, [.. Enumerable.Repeat(((ushort)0x08, 1), 11), (0x202B, 0)]);
        Passes(2);
        Assert.False(_proxy.Sector.CacheComplete);
        Assert.Equal(0, _proxy.Sector.Marker);
        Arrive(2, [.. Enumerable.Repeat(((ushort)0x08, 1), 10), (0x202B, 0)]);
        *_proxy.Sector.Variants.At(2) = 1;
        Passes(1);
        Assert.Equal((3, 0), (_proxy.Sector.Cursor, _proxy.Sector.Marker));
        Arrive(3, [.. Enumerable.Repeat(((ushort)0x08, 1), 10), (0x202B, 0)]);
        Passes(1);
        Assert.Equal((4, 3, true), (_proxy.Sector.Cursor, _proxy.Sector.Marker, _proxy.Sector.CacheComplete));
        Arrive(4, (0x202B, 0));
        Passes(1);
        Assert.Single(_sent, static packet => packet.Opcode == 0x202C);     // once
    }

    [Fact]
    public void AMarkerBeforeAMissingPacketIsLookedAtAgainWithEachStep()
    {
        OldSector();
        Action(0x1C);
        Arrive(0, (0x3A, 5));
        Arrive(3, (0x202B, 0));
        Passes(2);
        *_proxy.Sector.Packets.At(1) = EnbProxy.Abandoned;          // given up
        *_proxy.Sector.Packets.At(2) = EnbProxy.Abandoned;
        Passes(2);
        Assert.Equal(3, _proxy.Sector.Cursor);                      // a given-up one is passed as well
        *_proxy.Sector.Packets.At(2) = EnbProxy.Wanted;
        Passes(1);
        Assert.Equal((4, 3, false), (_proxy.Sector.Cursor, _proxy.Sector.Marker, _proxy.Sector.CacheComplete));
        Arrive(2, (0x08, 1));
        Passes(1);
        Assert.False(_proxy.Sector.CacheComplete);                  // no step without a packet at the cursor
        Arrive(4, (0x08, 1));
        Passes(1);
        Assert.True(_proxy.Sector.CacheComplete);                   // packet 4's step looked at packet 3
        Assert.Equal(5, _proxy.Sector.Cursor);
    }

    [Fact]
    public void WithoutAPacketZeroTheReleaseWaits()
    {
        _proxy.Sector.Transition = _proxy.Sector.CacheComplete = _proxy.Sector.Armed = true;
        _proxy.Sector.Cursor = 30;
        *_proxy.Sector.Packets.At(0) = EnbProxy.Processed;
        Passes(1);
        Assert.True(_proxy.Sector.CacheComplete);
        Assert.False(_proxy.Sector.Paused);
    }

    [Fact]
    public void AStepIsTakenEvery100MillisecondsLessItsOwnTime()
    {
        for (int i = 0; i < 6; i++) Arrive(i, (0x08, i));
        var stream = _proxy.Stream;
        uint takes = 30;
        _proxy.Stream = (packet, available) => { _clock += takes; return stream(packet, available); };
        _proxy.RunDueJobs();
        Assert.Equal(1, _proxy.Sector.Cursor);
        _clock += 69;
        _proxy.RunDueJobs();
        Assert.Equal(1, _proxy.Sector.Cursor);
        _clock++;
        takes = 250;
        _proxy.RunDueJobs();
        Assert.Equal(2, _proxy.Sector.Cursor);
        takes = 0;
        _proxy.RunDueJobs();
        Assert.Equal(2, _proxy.Sector.Cursor);
        _clock++;                                   // longer than its time: 1 ms all the same
        _proxy.RunDueJobs();
        Assert.Equal(3, _proxy.Sector.Cursor);
    }

    [Fact]
    public void ALoginsEndIsToldByTheKindOfSector()
    {
        _sent.Clear();
        FromClient(0x06, 4, (0, 9));
        Assert.Equal([0x06, 0x3004], _sent.Select(static packet => packet.Opcode));
        Assert.Equal([77, 0, 0, 0], _sent[1].Body);
        Assert.True(_proxy.Control.LoginComplete && _proxy.Sector.LoginComplete);
        _proxy.Control.SectorId = 10000;
        FromClient(0x06, 4);
        Assert.Equal(0x3008, _sent[^1].Opcode);
        FromClient(0x02, 0x44);
        Assert.False(_proxy.Sector.LoginComplete);
        Assert.True(_proxy.Control.LoginComplete);  // the control client's stays
    }

    [Theory]
    [InlineData(0x12, 0x13)]
    [InlineData(0x13, 0x12)]
    public void TurnsAreSentAtMostFourTimesASecondAndAStopAlways(int opcode, int other)
    {
        _sent.Clear();
        int one = BitConverter.SingleToInt32Bits(1f), minusZero = unchecked((int)0x80000000);
        void Turn(int value) => FromClient((ushort)opcode, 8, (4, value));
        Turn(one);
        _clock += 250;
        Turn(one);                      // not more than 250 ms
        Assert.Single(_sent);
        FromClient((ushort)other, 8, (4, one));
        Assert.Equal(2, _sent.Count);   // each has its own time
        Turn(minusZero);
        Assert.Equal(3, _sent.Count);
        _clock += 250;
        Turn(one);
        Assert.Equal(3, _sent.Count);   // the stop counts as well
        _clock++;
        Turn(one);
        Assert.Equal(4, _sent.Count);
        Assert.Equal(_clock - 50000 + 2000, _proxy.Control.FastUntil);
    }

    [Theory]
    [InlineData(0x12)]
    [InlineData(0x13)]
    public void ANewConnectionForgetsWhenItLastTurned(int opcode)
    {
        int one = BitConverter.SingleToInt32Bits(1f);
        FromClient((ushort)opcode, 8, (4, one));
        FromClient(0x02, 0x44);
        _sent.Clear();
        FromClient((ushort)opcode, 8, (4, one));
        Assert.Single(_sent);
    }

    [Fact]
    public void ASecondMarkerDoesNotTakeThePlaceOfTheFirst()
    {
        OldSector();
        Action(0x1C);
        Arrive(0, (0x3A, 5));
        Arrive(1, (0x08, 1));
        Passes(2);
        _proxy.Sector.Cursor = 3;                   // past a number that is missing, as a long gap makes it
        Arrive(3, (0x202B, 0));
        Arrive(4, (0x202B, 0));
        Passes(3);
        Assert.Equal((3, false), (_proxy.Sector.Marker, _proxy.Sector.CacheComplete));
    }

    [Fact]
    public void AfterTheEndTheClientsFramesGoNowhere()
    {
        _proxy.Dispose();
        _sent.Clear();
        foreach (ushort opcode in new ushort[] { 0x02, 0x06, 0x12, 0x2C, 0x08 }) FromClient(opcode, 0x44);
        _proxy.SetGalaxyMap([1, 2, 3]);
        _proxy.StartWorkers();
        _proxy.Start();
        Assert.Equal(-1, _proxy.RunDueJobs());
        Assert.Empty(_sent);
    }

    [Fact]
    public void APassMakesNothingOnTheGcHeap()
    {
        var proxy = new EnbProxy(true, true, (_, _, _, _) => { }, () => _clock);
        proxy.StartWorkers();
        for (int i = 0; i < 50; i++) { proxy.RunDueJobs(); _clock += 100; }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) { proxy.RunDueJobs(); _clock += 100; }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        proxy.Dispose();
    }
}
