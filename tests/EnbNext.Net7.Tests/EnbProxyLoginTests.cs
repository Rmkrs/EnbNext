using System.Buffers.Binary;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The login side of net7proxy.exe (px5, px9: 004018F0) over links the test hands in, its end with the client (0040EFC3), and the check
/// on the host's send. Every name, ticket and number here is made up.</summary>
public sealed unsafe class EnbProxyLoginTests : IDisposable
{
    private const uint Address = 0x0100007F;
    private readonly EnbProxy _proxy;
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private readonly EnbProxyLink _master = new();
    private readonly List<(int Opcode, string Body)> _frames = [];
    private readonly List<(bool Control, int Port, int Opcode, int Id, string Body)> _sent = [];
    private readonly List<ThreadStart> _threads = [];
    private readonly Queue<Action> _whileResting = [];
    private int _rests;
    private Action<int>? _onSend;
    private uint _clock = 50000;

    public EnbProxyLoginTests()
    {
        EnbProxy? made = null;
        _proxy = made = new EnbProxy(true, true, (from, port, at, length) =>
        {
            _sent.Add((from == made!.Control, port, *(ushort*)(at + 2), *(int*)(at + 4), Convert.ToHexString(new ReadOnlySpan<byte>(at + 12, length - 12))));
            if (_sent.Count > 10000) throw new TimeoutException("the proxy part sends for ever");
            _onSend?.Invoke(*(ushort*)(at + 2));
        }, () => _clock)
        {
            LinkSend = (to, opcode, body, count) => _frames.Add((opcode, Convert.ToHexString(new ReadOnlySpan<byte>(body, count)))),
            Sleep = ms =>
            {
                if (++_rests > 10000) throw new TimeoutException("the proxy part rests for ever");
                _clock += (uint)ms;
                if (_whileResting.TryDequeue(out var next)) next();
            },
            StartThread = _threads.Add,
            LocalAddress = 0x7F000001,
            LocalSectorPort = 3500,
        };
        _proxy.Sector.ServerAddress = _proxy.Control.ServerAddress = Address;
    }

    public void Dispose()
    {
        _proxy.Dispose();
        EnbClientLine.Release(_line);
        EnbClientLine.Release(_line);
    }

    private static byte[] Big(params int[] values)
    {
        var bytes = new byte[4 * values.Length];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(4 * i), values[i]);
        return bytes;
    }

    private void Master(ushort opcode, params byte[] body)
    {
        fixed (byte* at = body) _proxy.FromMasterClient(_master, opcode, at, body.Length);
    }

    private void Datagram(int opcode, params byte[] body)
    {
        var bytes = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(bytes, (short)bytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)opcode);
        body.CopyTo(bytes, 12);
        fixed (byte* at = bytes) _proxy.Receive(_proxy.Sector, at, bytes.Length, Address);
    }

    [Fact]
    public void NothingIsSentOnALinkThatIsOver()
    {
        _whileResting.Enqueue(() => Datagram(0x2009, [1, 0, 0, 0, 0xA0, 0x0F]));
        _master.Gone = true;
        Master(0x35, IntoSector(77, 1015));
        Assert.Equal(4000, _proxy.Sector.Port);
        Assert.Empty(_frames);
    }

    [Fact]
    public void AnErrorOfTheServerIsNoted()
    {
        Datagram(0x200E, 7, 0, 0);          // too short: nothing
        Assert.NotEqual(EnbProxyNotice.AccountError, _proxy.Notice);
        Datagram(0x200E, 7, 0, 0, 0);
        Assert.Equal((EnbProxyNotice.AccountError, 7), (_proxy.Notice, _proxy.NoticeValue));
        Assert.Empty(_frames);
    }

    private static byte[] IntoSector(int avatar, int sector)
    {
        var body = new byte[0x18];
        Big(avatar, sector).CopyTo(body, 0x10);
        return body;
    }

    [Fact]
    public void TheMasterLoginSendsTheClientToTheProxysOwnSectorConnection()
    {
        _whileResting.Enqueue(() => Datagram(0x2009, [1, 0, 0, 0, 100, 0]));                // a port that is none
        _whileResting.Enqueue(() => Datagram(0x2027, [0xAC, 0x0D]));                        // 3500: one below the first
        _whileResting.Enqueue(() => { });                                                   // the rest before the next request
        _whileResting.Enqueue(() => Datagram(0x2027, [0xAD, 0x0D]));
        _proxy.Sector.Mail.Answered = true;     // an answer left there from before is not taken for this one
        _proxy.Control.LoginComplete = true;
        Master(0x35, IntoSector(77, 1015));
        Assert.Equal([(true, 0, 0x200F, 77, ""), (false, 3808, 0x2008, 77, "F703000005"), (false, 3808, 0x2026, 77, "F7030000"), (false, 3808, 0x2026, 77, "F7030000")], _sent);
        Assert.Equal((0x36, "000003F7" + "7F000001" + "AC0D"), Assert.Single(_frames));
        Assert.Equal((3501, 1015, 1015, true), (_proxy.Sector.Port, _proxy.Sector.SectorId, _proxy.Control.SectorId, _proxy.Started));
        Assert.Same(_master, _proxy.MasterClient);
        Assert.False(_proxy.Control.LoginComplete);
        Assert.Single(_threads);                // the watch over the login
    }

    // A server that answers at once, and with a port that is none.
    private void NoPort(int opcode)
    {
        if (opcode == 0x2008) Datagram(0x2009, 1, 0, 0, 0, 100, 0);
        else if (opcode == 0x2026) Datagram(0x2027, 100, 0);
    }

    [Fact]
    public void EveryRequestForThePortIsFollowedByARestWithoutTheLock()
    {
        int asked = 0;
        _onSend = opcode =>
        {
            if (opcode == 0x2026 && ++asked == 6) Datagram(0x2027, 0xAD, 0x0D);
            else NoPort(opcode);
        };
        bool free = true;
        for (int i = 0; i < 5; i++)
            _whileResting.Enqueue(() =>
            {
                var other = new Thread(() => _proxy.LetGo(new EnbProxyLink()));     // takes the lock
                other.Start();
                free &= other.Join(60000);
            });
        Master(0x35, IntoSector(77, 1015));
        Assert.Equal((6, 5, 50000u + 5 * 250, true), (asked, _rests, _clock, free));
        Assert.Equal(0x36, _frames[^1].Opcode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutTheClientOrTheProxyPartNobodyAsksForThePort(bool clientGone)
    {
        _onSend = NoPort;
        _whileResting.Enqueue(() => { });
        _whileResting.Enqueue(() => { if (clientGone) _master.Gone = true; else _proxy.Dispose(); });
        Master(0x35, IntoSector(77, 1015));
        Assert.Equal((clientGone ? 3 : 2, 2), (_sent.Count(static packet => packet.Opcode == 0x2026), _rests));
        Assert.Empty(_frames);
        Assert.Empty(_threads);
        Assert.Equal((!clientGone, 0), (_proxy.Quit, _proxy.Sector.SectorId));
    }

    [Fact]
    public void OneWatchAtATimeAndItEndsTheConnectionWhenItGivesUp()
    {
        void Enter()
        {
            _whileResting.Enqueue(() => Datagram(0x2009, [1, 0, 0, 0, 0xA0, 0x0F]));        // 4000: the last one that is a port
            Master(0x35, IntoSector(77, 1015));
        }
        _proxy.Line = _line;
        Enter();
        Enter();
        Assert.Single(_threads);
        _sent.Clear();
        _threads[0]();
        Assert.Equal(4, _sent.Count(static packet => packet.Opcode == 0x2022));
        Assert.True(_proxy.Line == null);
        Enter();
        Assert.Equal(2, _threads.Count);
    }

    [Fact]
    public void AWatchThatFailsIsReportedAndTheNextLoginIsWatched()
    {
        void Enter()
        {
            _whileResting.Enqueue(() => Datagram(0x2009, [1, 0, 0, 0, 0xA0, 0x0F]));
            Master(0x35, IntoSector(77, 1015));
        }
        var faults = new List<string>();
        _proxy.Fault = fault => faults.Add(fault.Message);
        _onSend = static opcode => { if (opcode == 0x2022) throw new InvalidOperationException("no socket"); };
        Enter();
        _threads[0]();
        Assert.Equal(["no socket"], faults);
        _onSend = null;
        Enter();
        Assert.Equal(2, _threads.Count);
        _proxy.Control.LoginComplete = true;
        _threads[1]();
        Assert.Single(faults);

        // No thread to be had: the caller hears it, and the next login is watched.
        _proxy.StartThread = static _ => throw new OutOfMemoryException();
        _whileResting.Enqueue(() => Datagram(0x2009, [1, 0, 0, 0, 0xA0, 0x0F]));
        Assert.Throws<OutOfMemoryException>(() => Master(0x35, IntoSector(77, 1015)));
        _proxy.StartThread = _threads.Add;
        Enter();
        Assert.Equal(3, _threads.Count);
    }

    [Fact]
    public void WithoutAMasterLoginTheProxyEnds()
    {
        Master(0x34, IntoSector(77, 1015));
        Master(0x35, IntoSector(77, 1015)[..^1]);
        Assert.False(_proxy.Started);
        Master(0x35, IntoSector(77, 1015));
        Assert.Equal(20, _sent.Count(static packet => packet.Opcode == 0x2008));
        Assert.Equal((EnbProxyNotice.SectorLoginFailed, true), (_proxy.Notice, _proxy.Quit));
        Assert.Empty(_frames);
        Assert.Empty(_threads);
    }

    [Fact]
    public void WhenTheClientHasEndedTheServerIsToldAndTheProxyEndsTwoSecondsLater()
    {
        _proxy.Control.Id = 77;
        _proxy.Control.Forwards = true;
        byte none = 0;
        _proxy.FromClient(0xB9, &none, 0);      // so that the heartbeat runs
        _proxy.StartWorkers();
        _proxy.RunDueJobs();
        _sent.Clear();
        _proxy.ClientEnded = true;
        _clock += _proxy.HeartbeatPause;
        _proxy.RunDueJobs();
        Assert.Equal((true, 0xEDE, 0x1008, 77, "4D000000"), Assert.Single(_sent));
        Assert.False(_proxy.Quit);
        _clock += 1999;
        _proxy.RunDueJobs();
        Assert.False(_proxy.Quit);
        _clock++;
        _proxy.RunDueJobs();
        Assert.True(_proxy.Quit);
        Assert.Single(_sent);
    }

    [Fact]
    public void AClientThatEndsOutsideASectorEndsTheProxyAtOnce()
    {
        byte none = 0;
        _proxy.FromClient(0xB9, &none, 0);
        _proxy.StartWorkers();
        _proxy.ClientEnded = true;
        _proxy.RunDueJobs();
        Assert.True(_proxy.Quit);
        Assert.Empty(_sent);
    }

    [Fact]
    public void AHostWhoseSendWaitsIsToldSo()
    {
        object gate = new();
        using var held = new ManualResetEventSlim();
        using var asked = new ManualResetEventSlim();
        var proxy = new EnbProxy(true, true, (_, _, _, _) => { asked.Set(); lock (gate) { } }) { CheckHostSends = true };
        try
        {
            using (var quiet = new EnbProxy(true, true, (_, _, _, _) => { lock (gate) { } }) { CheckHostSends = true })
                quiet.SendNumbered(quiet.Sector, 1, 0x2017, null, 0);       // the lock is free: nothing waits
            var holder = new Thread(() =>
            {
                lock (gate)
                {
                    held.Set();
                    asked.Wait();
                    // Until the sender rests in the lock.
                    while ((_sender!.ThreadState & ThreadState.WaitSleepJoin) == 0) Thread.Yield();
                }
            });
            Exception? told = null;
            _sender = new Thread(() =>
            {
                held.Wait();
                told = Record.Exception(() => proxy.SendNumbered(proxy.Sector, 1, 0x2017, null, 0));
            });
            holder.Start();
            _sender.Start();
            _sender.Join();
            holder.Join();
            Assert.Contains("send", Assert.IsType<InvalidOperationException>(told).Message);
        }
        finally { proxy.Dispose(); }
    }

    private Thread? _sender;
}
