using System.Buffers.Binary;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>What net7proxy.exe sends by itself (00412DA0, 0040FB80, 0040FC30, 0040EF50, 0040ECD0, 0040CD10, 004144C0, 004147C0, 00414860,
/// 0040D2A0) and the switch over what comes in, 0040C910. Where the proxy leaves an order to the scheduler, the test holds the one the port
/// gives and says so.</summary>
public sealed unsafe class EnbProxyRequestTests : IDisposable
{
    private const uint Server = 0x0100007F;
    private readonly EnbProxy _proxy;
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private readonly List<(bool Control, int Port, int Opcode, int Id, int Number, string Body)> _sent = [];
    private readonly List<int> _slept = [];
    private uint _clock = 50000;

    public EnbProxyRequestTests()
    {
        EnbProxy? made = null;
        _proxy = made = new EnbProxy(true, false, (from, port, at, length) => _sent.Add((from == made!.Control, port, *(ushort*)(at + 2), *(int*)(at + 4), *(int*)(at + 8),
            Convert.ToHexString(new ReadOnlySpan<byte>(at + 12, length - 12)))), () => _clock)
        {
            Line = _line,
            Sleep = ms => { _slept.Add(ms); _clock += (uint)ms; },
        };
        foreach (var client in new[] { _proxy.Sector, _proxy.Control })
        {
            client.Id = 77;
            client.Forwards = true;
            client.ServerAddress = Server;
        }
        _proxy.Sector.Port = 3600;
        _clock += 10000;
    }

    public void Dispose()
    {
        _proxy.Dispose();
        EnbClientLine.Release(_line);
        EnbClientLine.Release(_line);
    }

    private static byte[] Datagram(int opcode, int id, int sequence, byte[] body)
    {
        var bytes = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(bytes, (short)bytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)opcode);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), id);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), sequence);
        body.CopyTo(bytes, 12);
        return bytes;
    }

    private void Receive(EnbProxyClient to, int opcode, byte[] body, int id = 77, int sequence = 0, uint sender = Server)
    {
        byte[] bytes = Datagram(opcode, id, sequence, body);
        fixed (byte* at = bytes) _proxy.Receive(to, at, bytes.Length, sender);
    }

    private void Packet(int sequence) => Receive(_proxy.Sector, 0x2016, [8, 0, 8, 0, (byte)sequence, 0, 0, 0], sequence: sequence);

    private void FromClient(ushort opcode, params byte[] body)
    {
        fixed (byte* at = body) _proxy.FromClient(opcode, at, body.Length);
    }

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

    private void Run(uint milliseconds)
    {
        for (uint i = 0; i < milliseconds; i += 50) { _clock += 50; _proxy.RunDueJobs(); }
    }

    [Fact]
    public void AMissingPacketIsAskedForSixTimesAndThenGivenUp()
    {
        Packet(0);
        Packet(2);
        Assert.Equal((false, 3600, 0x2017, 77, 0, "0100000001000000"), Assert.Single(_sent));       // at once; in the proxy when its thread gets to it
        Run(2450);
        Assert.Equal(5, _sent.Count);
        Run(50);
        Assert.Equal(6, _sent.Count);
        Assert.Equal(EnbProxy.Wanted, *_proxy.Sector.Packets.At(1));
        Run(500);
        Assert.Equal(EnbProxy.Abandoned, *_proxy.Sector.Packets.At(1));
        Assert.Equal(6, _sent.Count);
        Assert.Equal(-1, _proxy.RunDueJobs());
        _proxy.Step();
        _proxy.Step();
        Assert.Equal(3, _proxy.Sector.Cursor);
    }

    /// <summary>The proxy's thread asks the new sector for the number, and gives it up there: whatever stands in it is lost.</summary>
    [Fact]
    public void TheRequestForAPacketOfTheOldSectorEndsWithTheHandoff()
    {
        Packet(0);
        Packet(2);
        Packet(1);                                              // it has come, but the job looks only every half second
        _proxy.Step();
        Assert.Equal(500, _proxy.RunDueJobs());
        Receive(_proxy.Sector, 0x2016, [4, 0, 0x3A, 0], sequence: 3);
        Assert.Equal((0, -1), (_proxy.Sector.Cursor, _proxy.RunDueJobs()));
        FromClient(0x02, new byte[0x44]);
        Packet(0);
        Received();
        _sent.Clear();
        Run(4000);
        Assert.Empty(_sent);
        Packet(1);
        Assert.Equal([(0x08, "01000000")], Received());
    }

    [Fact]
    public void ARequestEndsWhenTheStreamBeginsAgain()
    {
        Packet(0);
        Packet(2);
        Assert.Equal(500, _proxy.RunDueJobs());
        Receive(_proxy.Control, 0x2016, [8, 0, 8, 0, 0, 0, 0, 0]);            // the other client's stream
        Assert.Equal(500, _proxy.RunDueJobs());
        Packet(0);
        Assert.Equal(-1, _proxy.RunDueJobs());
        Assert.Equal(0, *_proxy.Sector.Packets.At(1));
    }

    [Fact]
    public void APacketInTheLastHalfSecondIsGivenUpTooAndOneBeforeIsNot()
    {
        Packet(0);
        Packet(2);
        Run(2000);
        Packet(1);                                  // taken by the step of its own arrival
        Assert.Equal(2, _proxy.Sector.Cursor);
        Run(2000);
        Assert.Equal(5, _sent.Count);
        Assert.Equal(EnbProxy.Processed, *_proxy.Sector.Packets.At(1));
        Assert.Equal(-1, _proxy.RunDueJobs());
        _proxy.Step();
        Packet(4);                                  // 3 is asked for
        _proxy.Sector.Paused = true;                // so that it stays in the map
        Run(2600);
        Packet(3);
        Assert.True(EnbProxy.IsPacket(*_proxy.Sector.Packets.At(3)));
        Run(400);
        Assert.Equal(EnbProxy.Abandoned, *_proxy.Sector.Packets.At(3));
    }

    [Fact]
    public void PastAGapOfMoreThan25TheMissingPacketIsTheOneAskedFor()
    {
        // The thread reads the cursor, which the step moves on right after starting it. The port's order: the thread is first.
        Packet(0);
        Packet(40);
        Assert.Equal(2, _proxy.Sector.Cursor);
        Assert.Equal("0100000001000000", Assert.Single(_sent).Body);
    }

    [Fact]
    public void WhileNothingIsForwardedTheRequestsAreCountedAndNotSent()
    {
        Packet(0);
        Packet(2);
        _proxy.Sector.Forwards = false;
        Run(3000);
        Assert.Single(_sent);
        Assert.Equal(EnbProxy.Abandoned, *_proxy.Sector.Packets.At(1));
    }

    private static byte[] Action(int action, byte mark = 9) => [mark, 0, 0, 0, (byte)action, 0, 0, 0, mark, 0, 0, 0, mark, 0, 0, 0];

    [Theory]
    [InlineData(0x07)]
    [InlineData(0x08)]
    [InlineData(0x13)]
    public void AnActionIsRepeatedFiveTimesFromTheControlClient(int action)
    {
        FromClient(0x2C, Action(action));
        var first = Assert.Single(_sent);
        Assert.Equal((false, 3600, 0x2C), (first.Control, first.Port, first.Opcode));
        Run(1450);
        Assert.Single(_sent);
        Run(50);
        Assert.Equal((true, 3806, 0x2C, 77, 0, first.Body), _sent[^1]);
        Run(20000);
        Assert.Equal(6, _sent.Count);
        Assert.Equal(-1, _proxy.RunDueJobs());
        Assert.Equal(action != 0x13, _proxy.Sector.Armed);          // 0x13 arms only with gate caching
    }

    [Fact]
    public void ALeaveIsRepeatedTenTimesAndAHandoffEndsBothRepetitions()
    {
        byte[] leave = [1, 2, 3, 4, 5, 6, 7, 8, 1];
        FromClient(0x4E, leave);
        Run(20000);
        Assert.Equal(11, _sent.Count);
        Assert.All(_sent, packet => Assert.Equal((0x4E, Convert.ToHexString(leave)), (packet.Opcode, packet.Body)));
        leave[8] = 0;
        FromClient(0x4E, leave);
        Assert.Equal(-1, _proxy.RunDueJobs());                      // no leave: passed on once
        _sent.Clear();
        FromClient(0x4E, 1, 2, 3, 4, 5, 6, 7, 8, 1);
        FromClient(0x2C, Action(7));
        Packet(0);
        Receive(_proxy.Sector, 0x2016, [4, 0, 0x3A, 0], sequence: 1);
        Run(20000);
        Assert.Equal(2, _sent.Count);
        Assert.Equal(-1, _proxy.RunDueJobs());
    }

    [Fact]
    public void AllRepetitionsSendFromTheOneAreaAndTheOneMark()
    {
        FromClient(0x4E, 1, 2, 3, 4, 5, 6, 7, 8, 1);
        Run(500);
        FromClient(0x2C, Action(7, 5));
        _sent.Clear();
        Run(500);                                                   // the leave's time: its payload is cleared
        Assert.Equal((0x4E, new string('0', 18)), (_sent[0].Opcode, _sent[0].Body));
        FromClient(0x2C, Action(8, 6));
        _sent.Clear();
        Run(1000);                                                  // the first action's time: it sends the second one
        Assert.Equal(Convert.ToHexString(Action(8, 6)), _sent.Single(static packet => packet.Opcode == 0x2C).Body);
        _proxy.Sector.HandoffSeen = true;
        FromClient(0x2C, Action(7, 7));                             // a new action takes the mark back, for the old ones too
        _sent.Clear();
        Run(3000);
        Assert.True(_sent.Count(static packet => packet.Opcode == 0x2C) > 4);
        Assert.Contains(_sent, static packet => packet.Opcode == 0x4E);
    }

    [Fact]
    public void AnActionInTheNewSectorDoesNotWakeTheRepetitionsOfTheOldOne()
    {
        FromClient(0x4E, 1, 2, 3, 4, 5, 6, 7, 8, 1);
        FromClient(0x2C, Action(7, 5));
        Packet(0);
        Receive(_proxy.Sector, 0x2016, [4, 0, 0x3A, 0], sequence: 1);
        Assert.Equal(-1, _proxy.RunDueJobs());
        FromClient(0x02, new byte[0x44]);
        FromClient(0x2C, Action(8, 6));                             // takes the one mark back before they have looked
        _sent.Clear();
        Run(20000);
        Assert.Equal(5, _sent.Count);
        Assert.All(_sent, static packet => Assert.Equal((0x2C, Convert.ToHexString(Action(8, 6))), (packet.Opcode, packet.Body)));
    }

    [Fact]
    public void TheIdIsReadAgainForEachRepetition()
    {
        FromClient(0x2C, Action(7));
        _proxy.Sector.Id = 0;
        Run(1500);
        Assert.Equal((0x2C, 0), (_sent[^1].Opcode, _sent[^1].Id));
    }

    [Fact]
    public void AFixedSendKeepsTheNumberOfTheLastOrdinaryOne()
    {
        _proxy.StartWorkers();
        FromClient(0xB9);
        _sent.Clear();
        _clock += 31000;
        _proxy.RunDueJobs();
        Assert.Equal((false, 3600, 0x3005, 77, 1, ""), _sent[0]);
        Assert.Equal((true, 3806, 0x3005, 77, 0, ""), _sent[1]);
        Receive(_proxy.Control, 0x2005, new byte[4], id: 77);        // sends 0x200F with number 0
        Assert.Equal((true, 0, 0x200F, 77, 0, ""), _sent[^1]);
        Receive(_proxy.Control, 0x2005, new byte[4], id: 77);
        _clock += 31000;
        _proxy.RunDueJobs();
        Assert.Equal((true, 3806, 0x3005, 77, 1, ""), _sent[^1]);
    }

    [Fact]
    public void TheHeartbeatWaitsForTheClientAndThenGoesEvery30Seconds()
    {
        _proxy.StartWorkers();
        _proxy.RunDueJobs();
        Run(60000);
        Assert.Empty(_sent);                        // no 0x0002 yet
        FromClient(0xB9);
        _sent.Clear();
        Run(250);
        Assert.Equal([0x3005, 0x3005], _sent.Select(static packet => packet.Opcode));
        Run(30000);
        Assert.Equal(2, _sent.Count);
        Run(5000);                                  // more than 30 s, at a pass; those are 5 s apart until the server says otherwise
        Assert.Equal(4, _sent.Count);
        _proxy.Control.Forwards = false;
        Run(60000);
        Assert.Equal(4, _sent.Count);
    }

    [Fact]
    public void TheHeartbeatStartsAfter75SecondsAlsoWithoutAClient()
    {
        _proxy.StartWorkers();
        Run(74900);
        Assert.Empty(_sent);
        Run(200);
        Assert.Equal(2, _sent.Count);
    }

    [Theory]
    [InlineData(4, 1000)]
    [InlineData(20, 5000)]
    [InlineData(21, 500)]
    [InlineData(0, 500)]
    public void TheServerSetsThePaceAndATurnMakesItFast(int steps, int pause)
    {
        _proxy.StartWorkers();
        FromClient(0xB9);
        Receive(_proxy.Control, 0x1007, BitConverter.GetBytes(steps));
        _proxy.RunDueJobs();
        Assert.Equal((uint)pause, _proxy.HeartbeatPause);
        FromClient(0x12, 0, 0, 0, 0, 0, 0, 0x80, 0x3F);
        _clock += (uint)pause;
        _proxy.RunDueJobs();
        Assert.Equal(pause <= 2000 ? 250u : 500u, _proxy.HeartbeatPause);   // for 2 s at every 250 ms, then every 500 ms, whatever the server had set
        Run(3000);
        Assert.Equal((500u, 0u), (_proxy.HeartbeatPause, _proxy.Control.FastUntil));
    }

    [Fact]
    public void ThePositionIsSentWhenItChangesAndTwiceMore()
    {
        float x = 1, heading = 0.5f;
        uint time = 0x10;
        bool there = true;
        _proxy.ClientPlace = (matrix, at) =>
        {
            for (int i = 0; i < 12; i++) matrix[i] = 0;
            matrix[3] = x; matrix[7] = 0; matrix[11] = 3;
            matrix[0] = heading;
            *at = time;
            return there;
        };
        void Look() { _sent.Clear(); FromClient(0x9B); _sent.RemoveAll(static packet => packet.Opcode == 0x9B); }
        string whole = "0000803F" + "00000000" + "00004040" + "0000003F" + "00000000" + "00000000" + "10000000";
        Look();
        Assert.Equal((true, 3806, 0x1004, 77, 0, whole), Assert.Single(_sent));
        x = 2;
        Look();
        Assert.Equal("00000040" + "00000000" + "00004040" + "10000000", Assert.Single(_sent).Body);
        for (int i = 0; i < 2; i++)
        {
            Look();
            Assert.Equal(28, Assert.Single(_sent).Body.Length / 2);
        }
        Look();
        Assert.Empty(_sent);
        heading = 0;                                // a heading of zeros is one too
        Look();
        Assert.Equal(28, Assert.Single(_sent).Body.Length / 2);
        there = false;
        x = 9;
        Look();
        Assert.Empty(_sent);
        FromClient(0x14, 1);
        Assert.Equal([0x14], _sent.Select(static packet => packet.Opcode));
        there = true;
        FromClient(0x14, 1);
        Assert.Equal([0x14, 0x14, 0x1004], _sent.Select(static packet => packet.Opcode));
    }

    [Fact]
    public void NoPositionInAStarbaseFromTheHeartbeat()
    {
        _proxy.ClientPlace = static (matrix, _) => { matrix[3] = 1; return true; };
        _proxy.Control.SectorId = 9999;
        _proxy.StartWorkers();
        FromClient(0xB9);
        _sent.Clear();
        _proxy.RunDueJobs();
        Assert.Empty(_sent);
        _proxy.Control.SectorId = 9998;
        Run(5000);
        Assert.Equal([0x1004], _sent.Select(static packet => packet.Opcode));
    }

    [Fact]
    public void ARequestGoesOutTwentyTimesOneSecondApart()
    {
        int value = 5;
        Assert.False(_proxy.Request(_proxy.Sector, 0x2026, &value, 4));
        Assert.Equal(20, _sent.Count);
        Assert.Equal((false, 3808, 0x2026, 77, 19, "05000000"), _sent[^1]);
        Assert.Equal(Enumerable.Repeat(250, 80), _slept);
    }

    [Theory]
    [InlineData(0x2001)]
    [InlineData(0x2003)]
    [InlineData(0x2005)]
    [InlineData(0x2009)]
    [InlineData(0x200C)]
    [InlineData(0x2027)]
    [InlineData(0x3007)]
    public void AnyAnswerEndsAnyRequestAndTheNextWithoutAnEmptyMailboxIsNotSent(int answer)
    {
        int looks = 0;
        _proxy.Sleep = _ => { if (++looks == 6) Receive(_proxy.Sector, answer, [0x34, 0x12, 0, 0]); };
        short port = _proxy.ConfirmSectorPort(_proxy.Sector, 9);
        Assert.Equal(answer == 0x3007 ? -1 : 0x1234, port);         // 0x3007 has no body to look at
        Assert.Equal(2, _sent.Count(static packet => packet.Opcode == 0x2026));
        Assert.Equal(6, looks);
        int value = 5;
        Assert.True(_proxy.Request(_proxy.Sector, 0x2008, &value, 4));
        Assert.DoesNotContain(_sent, static packet => packet.Opcode == 0x2008);
    }

    [Fact]
    public void ALoginThatDoesNotGetThroughIsGivenUpAfterFourTimes250Seconds()
    {
        Assert.False(_proxy.WatchLogin());
        Assert.Equal(200, _slept.Count(static ms => ms == 5000));
        Assert.Equal(Enumerable.Repeat((true, 3806, "4D000000"), 4), _sent.Where(static p => p.Opcode == 0x2022).Select(static p => (p.Control, p.Port, p.Body)));
        Assert.Equal(20, _sent.Count(static packet => packet.Opcode == 0x3006));
        Assert.Equal((true, 3806, 0x1008, "4D000000"), (_sent[^1].Control, _sent[^1].Port, _sent[^1].Opcode, _sent[^1].Body));
        Assert.True(_proxy.Line == null);
        _sent.Clear();
        _proxy.Sleep = _ => _proxy.Control.LoginComplete = true;
        Assert.True(_proxy.WatchLogin());
        Assert.Empty(_sent);
    }

    [Fact]
    public void TheServerIsLookedForFiveTimes()
    {
        Assert.False(_proxy.FindServer(_proxy.Control));
        Assert.Equal(5, _sent.Count);
        Assert.Equal((true, 3806, 0x1000, "F6000000"), (_sent[0].Control, _sent[0].Port, _sent[0].Opcode, _sent[0].Body));
        _sent.Clear();
        _proxy.Sleep = _ => { if (_sent.Count == 2) Receive(_proxy.Control, 0x1001, []); };
        Assert.True(_proxy.FindServer(_proxy.Control));
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void ADatagramOfAnotherServerIdOrLengthIsNotTaken()
    {
        byte[] body = [1];
        Receive(_proxy.Sector, 0x1E, body, id: 78);
        Receive(_proxy.Sector, 0x1E, body, sender: Server + 1);
        Receive(_proxy.Sector, 0x2016, [4, 0, 8, 0], id: 78);
        byte[] bytes = Datagram(0x1E, 77, 0, body);
        fixed (byte* at = bytes) _proxy.Receive(_proxy.Sector, at, bytes.Length - 1, Server);
        Assert.Empty(Received());
        Receive(_proxy.Sector, 0x1E, body, id: 0);
        Receive(_proxy.Sector, 0x1E, body);
        Assert.Equal(2, Received().Count);
        Assert.Equal(0, _proxy.Sector.Cursor);
    }

    [Fact]
    public void ADirectFrameIsPassedAndLookedAtAfterwards()
    {
        _proxy.Sector.ClientTime = 0x55;
        Receive(_proxy.Sector, 0x34, [1, 0, 0, 0]);
        Assert.Equal((0x34, "01000000"), Assert.Single(Received()));        // not changed any more
        Assert.Equal(0u, _proxy.Sector.ClientTime);
        Receive(_proxy.Control, 0x04, [5, 0, 0, 0]);
        Receive(_proxy.Control, 0x04, [5, 0, 0, 0]);
        Assert.Equal([0x04, 0x04, 0x07], Received().Select(static frame => frame.Opcode));
        Receive(_proxy.Sector, 0x2099, [5]);                                // no opcode is too strange here
        Assert.Equal([(0x2099, "05")], Received());
        Receive(_proxy.Sector, 0x3005, []);
        Receive(_proxy.Sector, 0x2018, new byte[100]);                      // its frames are never sent
        Receive(_proxy.Sector, 0x2010, [6, 0, 0x1D, 0, 7, 8, 9]);           // a frame in a datagram
        Receive(_proxy.Sector, 0x2010, [9, 0, 0x1D, 0, 7, 8, 9]);           // refused: longer than that
        Assert.Equal([(0x1D, "0708")], Received());
        _proxy.SetGalaxyMap([4, 0, 0x97, 0]);
        Receive(_proxy.Sector, 0x2010, [4, 0, 0x97, 0]);
        Receive(_proxy.Sector, 0x2011, []);
        Assert.Equal([0x97, 0x97], Received().Select(static frame => frame.Opcode));
    }

    [Fact]
    public void ADirectShutdownEndsTheProxyAtOnce()
    {
        Receive(_proxy.Sector, 0x100A, [78, 0, 0, 0]);
        Receive(_proxy.Sector, 0x100A, [77, 0]);
        Assert.False(_proxy.Quit);
        Receive(_proxy.Sector, 0x100A, [77, 0, 0, 0]);
        Assert.True(_proxy.Quit);
        Assert.Empty(Received());                   // and no 0x0003
    }

    [Fact]
    public void WhatTheServerSaysOfItselfIsKeptForTheHost()
    {
        Receive(_proxy.Control, 0x200E, [3, 0, 0, 0]);
        Assert.Equal((EnbProxyNotice.AccountError, 3), (_proxy.Notice, _proxy.NoticeValue));
        Receive(_proxy.Control, 0x1009, [0xF7, 0, 0, 0]);
        Assert.Equal((EnbProxyNotice.WrongVersion, 0xF7, true, false), (_proxy.Notice, _proxy.NoticeValue, _proxy.Control.Closed, _proxy.Quit));
        Receive(_proxy.Control, 0x100B, []);
        Assert.Equal((EnbProxyNotice.ServerStarting, true), (_proxy.Notice, _proxy.Quit));
    }

    [Fact]
    public void ANewIdFromTheMasterIsBothClientsAndConfirmed()
    {
        _proxy.Sector.Id = _proxy.Control.Id = 0;
        Receive(_proxy.Sector, 0x2005, [1, 0, 0, 0], id: 0);
        Assert.Equal((0, 0), (_proxy.Sector.Id, _proxy.Control.Id));
        _proxy.Control.Id = 99;
        Receive(_proxy.Sector, 0x2005, [1, 0, 0, 0], id: 99);
        Assert.Equal((99, 99), (_proxy.Sector.Id, _proxy.Control.Id));
        Assert.Equal((true, 0x200F, 99), (_sent[^1].Control, _sent[^1].Opcode, _sent[^1].Id));
    }

    [Fact]
    public void TheEndOfTheProxyPartEndsARequest()
    {
        var proxy = new EnbProxy(true, true, static (_, _, _, _) => { });
        bool? answered = null;
        int value = 5;
        void* data = &value;
        nint at = (nint)data;
        var login = new Thread(() => answered = proxy.Request(proxy.Sector, 0x2008, (void*)at, 4) || proxy.FindServer(proxy.Sector) || proxy.WatchLogin());
        proxy.Start();
        login.Start();
        Thread.Sleep(20);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        proxy.Dispose();
        Assert.True(login.Join(5000));          // 20 s of request, 5 s of search and 1000 s of watching are left
        Assert.False(answered);
        byte[] bytes = Datagram(0x1E, 0, 0, [1]);
        fixed (byte* datagram = bytes) proxy.Receive(proxy.Sector, datagram, bytes.Length, 0);
        proxy.GiveUpLogin(proxy.Sector);
        Assert.Equal(-1, proxy.ConfirmSectorPort(proxy.Sector, 1));
    }

    [Fact]
    public void AnAvatarsAnswerSetsTheIdOfTheControlClientToo()
    {
        Receive(_proxy.Sector, 0x2005, [1], id: 0);
        Assert.Equal((0, 0), (_proxy.Sector.Id, _proxy.Control.Id));
    }

    [Fact]
    public void AnAccountsAnswerLeavesTheLengthOfItsDatagram()
    {
        Receive(_proxy.Sector, 0x2003, [1, 2, 3]);
        Assert.Equal(0, _proxy.Sector.Mail.Size);
        Receive(_proxy.Sector, 0x2001, [1, 2, 3]);
        Assert.Equal((15, 3), (_proxy.Sector.Mail.Size, _proxy.Sector.Mail.Count));
    }

    [Fact]
    public void WhenTheProxysClockWrapsTheHeartbeatGoesOnFromThere()
    {
        FromClient(0xB9);
        _clock = 50000u + 0x7FFFFFFF - 100;
        _proxy.StartWorkers();
        _proxy.RunDueJobs();
        Assert.Equal(2, _sent.Count(static packet => packet.Opcode == 0x3005));
        _sent.Clear();
        Run(5000);                                  // its clock starts at 0 again
        Assert.Empty(_sent);
        Run(30000);
        Assert.Empty(_sent);
        Run(5000);
        Assert.Equal(2, _sent.Count(static packet => packet.Opcode == 0x3005));
    }

    [Fact]
    public void TheFastPaceLastsUntilItsEndIsOver()
    {
        FromClient(0xB9);
        _proxy.StartWorkers();
        _proxy.Control.FastUntil = _clock - 50000;  // now
        _proxy.RunDueJobs();
        Assert.Equal((250u, _clock - 50000), (_proxy.HeartbeatPause, _proxy.Control.FastUntil));
        Run(250);
        Assert.Equal((500u, 0u), (_proxy.HeartbeatPause, _proxy.Control.FastUntil));
    }

    [Fact]
    public void WorkersAndRequestsMakeNothingOnTheGcHeap()
    {
        using var proxy = new EnbProxy(true, true, static (_, _, _, _) => { }, () => _clock) { Line = _line };
        proxy.Sector.Forwards = proxy.Control.Forwards = true;
        proxy.Sector.Id = proxy.Control.Id = 77;
        proxy.StartWorkers();
        proxy.ClientPlace = static (matrix, time) => { matrix[3] = 1; *time = 1; return true; };
        byte* body = stackalloc byte[16];
        new Span<byte>(body, 16).Clear();
        Round(proxy, body, 60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round(proxy, body, 600);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private void Round(EnbProxy proxy, byte* body, int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            body[4] = 7;
            proxy.FromClient(0x2C, body, 16);
            body[4] = 0;
            proxy.FromClient(0x9B, body, 16);
            proxy.ReRequest(i);
            _clock += 250;
            proxy.RunDueJobs();
        }
    }
}
