using System.Buffers.Binary;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The sequence cache of Net7Proxy, 004135E0 and 00412F10 of net7proxy.exe. The recordings hold no lost, late or doubled
/// packet, so the orders here are made up; what comes out follows from the two functions.</summary>
public sealed unsafe class EnbProxySequenceTests : IDisposable
{
    private readonly EnbProxy _proxy;
    private readonly List<int> _read = [];          // the first number in each packet's body
    private readonly List<byte[]> _bodies = [];
    private readonly List<int> _requested = [];
    private readonly List<ushort> _sent = [];
    private uint _clock = 100;
    private Func<bool> _good = static () => true;

    public EnbProxySequenceTests() => _proxy = Make(optimise: true, reorder: false);

    public void Dispose() => _proxy.Dispose();

    private EnbProxy Make(bool optimise, bool reorder)
    {
        var proxy = new EnbProxy(optimise, reorder, (_, _, datagram, _) => _sent.Add(*(ushort*)(datagram + 2)), () => _clock)
        {
            ReRequest = _requested.Add,
        };
        proxy.Stream = (packet, available) =>
        {
            var body = new ReadOnlySpan<byte>(packet + 12, available).ToArray();
            _bodies.Add(body);
            _read.Add(body.Length >= 8 ? BitConverter.ToInt32(body, 4) : -1);
            return _good();
        };
        proxy.Sector.Forwards = true;
        proxy.Sector.Id = 77;
        proxy.Sector.Cursor = -1;       // as the Master login leaves it
        return proxy;
    }

    private static byte[] Datagram(int sequence, byte[] body, int length = -1)
    {
        var bytes = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(bytes, (short)(length == -1 ? bytes.Length : length));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), sequence);
        body.CopyTo(bytes, 12);
        return bytes;
    }

    private void Arrive(int sequence, byte[] body, byte variant = 0, EnbProxy? proxy = null)
    {
        proxy ??= _proxy;
        fixed (byte* at = Datagram(sequence, body)) proxy.Arrive(proxy.Sector, at, body.Length + 12, variant);
    }

    // One inner record whose body is a number: the packet's own, or another one to tell two versions apart.
    private void Arrive(int sequence, int? content = null)
    {
        byte[] body = [8, 0, 1, 0, 0, 0, 0, 0];
        BitConverter.TryWriteBytes(body.AsSpan(4), content ?? sequence);
        Arrive(sequence, body);
    }

    private void ArriveInOrder(int first, int last)
    {
        for (int i = first; i <= last; i++) Arrive(i);
    }

    private static byte[] Record(int length)
    {
        var record = new byte[length];
        for (int i = 4; i < length; i++) record[i] = (byte)(i * 7 + i / 256);
        BinaryPrimitives.WriteUInt16LittleEndian(record, (ushort)length);
        record[2] = 0x1B;
        return record;
    }

    [Fact]
    public void NothingIsKeptBeforePacketZeroAndAProcessedOneIsDropped()
    {
        Arrive(3);
        Assert.Empty(_read);
        ArriveInOrder(0, 3);
        Assert.Equal([0, 1, 2, 3], _read);
        Arrive(2);
        Arrive(3);
        Assert.Equal(4, _read.Count);
        Assert.Equal(4, _proxy.Sector.Cursor);
        Arrive(0);                      // number 0 always begins again
        Assert.Equal([0, 1, 2, 3, 0], _read);
        Assert.Equal(1, _proxy.Sector.Cursor);
        Arrive(1);
        Assert.Equal(1, _read[^1]);
        Assert.Empty(_requested);
    }

    [Fact]
    public void AGapIsAskedForOnceAndThenEachArrivalTakesOneStep()
    {
        ArriveInOrder(0, 3);
        Arrive(5);
        Arrive(6);
        Arrive(7);
        Assert.Equal([4], _requested);
        Assert.Equal([0, 1, 2, 3], _read);
        Arrive(4);
        Assert.Equal(4, _read[^1]);
        Arrive(8);
        Arrive(9);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], _read);     // behind for good, until the arrivals stop
        while (_proxy.Step()) { }
        Assert.Equal(Enumerable.Range(0, 10), _read);
        Assert.Equal([4], _requested);
    }

    [Fact]
    public void ALatePacketMovesTheLastSeenNumberBack()
    {
        ArriveInOrder(0, 1);
        Arrive(5);                      // 2 is asked for
        Arrive(3);
        Assert.Equal(3, _proxy.Sector.LastSeen);
        Arrive(2);
        _proxy.Step();
        Assert.Equal(4, _proxy.Sector.Cursor);
        _proxy.Step();                  // 4 is missing, but 3 was the last one seen: not asked for, though 5 is there
        Assert.Equal([2], _requested);
        Arrive(6);
        Assert.Equal([2, 4], _requested);
    }

    [Fact]
    public void AWaitingPacketIsReplacedByALaterOneWithItsNumber()
    {
        ArriveInOrder(0, 1);
        Arrive(3, 30);
        Arrive(4);
        Arrive(3, 31);
        Assert.Equal(4, _proxy.Sector.LastSeen);        // only a new number counts as seen
        Arrive(2);
        _proxy.Step();
        Assert.Equal([0, 1, 2, 31], _read);
    }

    [Fact]
    public void AGapOfMoreThanTwentyFiveIsAskedForAndJumpedOver()
    {
        ArriveInOrder(0, 1);
        Arrive(27);                     // 27 = 2 + 25: only asked for
        Assert.Equal(2, _proxy.Sector.Cursor);
        Arrive(56);                     // 2 is asked for already: no step of any kind
        Assert.Equal((2, 1), (_proxy.Sector.Cursor, _requested.Count));
        *_proxy.Sector.Packets.At(2) = EnbProxy.Abandoned;
        Assert.False(_proxy.Step());
        Assert.False(_proxy.Step());    // 3 is missing and 56 is more than 25 further
        Assert.Equal(4, _proxy.Sector.Cursor);
        Assert.Equal([2, 3], _requested);
    }

    [Fact]
    public void AMissingPacketIsNotAskedForWhileTheConnectionDoesNotForward()
    {
        ArriveInOrder(0, 1);
        _proxy.Sector.Transition = true;
        _proxy.Sector.Forwards = false;
        Arrive(3);
        Assert.Empty(_requested);
        _proxy.Sector.Forwards = true;
        Assert.False(_proxy.Step());
        Assert.Equal([2], _requested);
    }

    [Fact]
    public void OutsideTheConnectionNothingIsKept()
    {
        ArriveInOrder(0, 1);
        _proxy.Sector.Forwards = false;
        Arrive(2);
        Assert.Equal(1, _proxy.Sector.LastSeen);
        Assert.Equal([0, 1], _read);
        Arrive(0);                      // the reset comes before that test
        Assert.Equal(0, _proxy.Sector.Cursor);
        Assert.Equal([0, 1], _read);
    }

    [Theory]
    [InlineData(false, 512)]
    [InlineData(true, 1400)]
    public void ASplitIsJoinedWhenItsLastPartIsAtTheCursor(bool optimise, int limit)
    {
        using var proxy = Make(optimise, reorder: false);
        byte[] record = Record(limit * 3 + 100);
        Arrive(0, record[..limit], 0, proxy);
        Assert.Equal(limit * 2 + 100, proxy.Sector.SplitLeft);
        // The last part comes before the middle ones.
        Arrive(3, record[(limit * 3)..], 1, proxy);
        Arrive(1, record[limit..(limit * 2)], 1, proxy);
        Arrive(2, record[(limit * 2)..(limit * 3)], 1, proxy);
        Assert.Equal(100, proxy.Sector.SplitLeft);
        Assert.Empty(_bodies);
        Assert.True(proxy.Step());
        Assert.Equal(record, Assert.Single(_bodies));
        Assert.Equal((4, 0), (proxy.Sector.Cursor, proxy.Sector.SplitLeft));
        Assert.Equal([1], _requested);
    }

    [Fact]
    public void ARecordAtTheLimitIsNoSplitAndOneAboveItAlwaysIs()
    {
        Arrive(0, Record(1400));
        Assert.Equal(1400, Assert.Single(_bodies).Length);
        byte[] whole = Record(1500);
        Arrive(1, whole);                       // all of it is there; the last 100 bytes are dropped and waited for
        Assert.Equal(100, _proxy.Sector.SplitLeft);
        Assert.Single(_bodies);
        Arrive(2, whole[1400..], 1);
        Assert.Equal(whole, _bodies[1]);
        Arrive(3, Record(20000)[..1400]);       // 20000 and more are no split: handed on as it is
        Assert.Equal(1400, _bodies[2].Length);
    }

    [Fact]
    public void ANewPacketInTheMiddleOfASplitEndsIt()
    {
        byte[] record = Record(3000);
        Arrive(0, record[..1400]);
        Arrive(1, record[1400..2800], 1);
        Arrive(2);
        Assert.Equal([2], _read);
        Assert.Equal(0, _proxy.Sector.SplitLeft);
        Arrive(3, record[2800..], 1);           // a part of nothing
        Assert.Equal([2], _read);
        Assert.Equal(4, _proxy.Sector.Cursor);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASplitWithAPartThatWasGivenUpIsLost(bool afterLogin)
    {
        _proxy.Control.LoginComplete = afterLogin;
        _clock += 9000;
        byte[] record = Record(4300);
        Arrive(0, record[..1400]);
        Arrive(2, record[2800..4200], 1);
        *_proxy.Sector.Packets.At(1) = EnbProxy.Abandoned;
        Arrive(3, record[4200..], 1);           // steps over 1
        _proxy.Step();
        Assert.Equal((3, 1500), (_proxy.Sector.Cursor, _proxy.Sector.SplitLeft));
        Arrive(4, record[..1500], 1);
        // 3 (100 bytes) leaves 1400, 4 leaves none; then number 1 has no bytes.
        while (_proxy.Step()) { }
        Assert.Empty(_bodies);
        Assert.Equal(afterLogin ? [] : new ushort[] { 0x2022 }, _sent);
        Assert.Equal(4, _proxy.Sector.Cursor);          // it stays; the next step finds a part of nothing there
        Assert.Equal(0, _proxy.Sector.SplitLeft);
        _proxy.Step();
        Assert.Equal(5, _proxy.Sector.Cursor);
    }

    [Fact]
    public void ABadPacketIsAskedForOnceMoreAndThenSkipped()
    {
        ArriveInOrder(0, 1);
        _good = static () => false;
        Arrive(2);
        Assert.Equal([2], _requested);
        Assert.Equal(2, _proxy.Sector.Cursor);
        _good = static () => true;
        Arrive(2, 20);
        Assert.Equal([0, 1, 2, 20], _read);
        Assert.Equal(3, _proxy.Sector.Cursor);
        _good = static () => false;
        Arrive(3);
        Arrive(3, 30);
        Assert.Equal([2, 3], _requested);
        Assert.Equal(4, _proxy.Sector.Cursor);          // given up
        Arrive(4);
        Assert.Equal([2, 3, 4], _requested);
    }

    [Fact]
    public void AfterTheStreamClearedTheMapsTheCursorIsZero()
    {
        ArriveInOrder(0, 4);
        var plain = _proxy.Stream;
        _proxy.Stream = (_, _) =>                       // as 0x003A outside a transition
        {
            _proxy.Sector.ClearPackets();
            _proxy.Sector.Cursor = -1;
            return true;
        };
        Arrive(5);
        Assert.Equal(0, _proxy.Sector.Cursor);
        Assert.Equal(EnbProxy.Processed, *_proxy.Sector.Packets.At(-1));
        _proxy.Stream = plain;
        Arrive(0);
        Assert.Equal(0, _read[^1]);
    }

    [Fact]
    public void ALowNumberResetsOnlyInATransitionAndAfterASleepWithoutTheLock()
    {
        ArriveInOrder(0, 15);
        Assert.Equal(16, _proxy.Sector.Cursor);
        Arrive(14);
        Assert.Equal(16, _proxy.Sector.Cursor);
        _proxy.Sector.Transition = true;
        Arrive(15);
        Assert.Equal(16, _proxy.Sector.Cursor);         // 15 is no low number
        int slept = 0;
        _proxy.Sleep = ms =>
        {
            slept += ms;
            Assert.Equal(16, _proxy.Sector.Cursor);     // the state is still the old one, and another thread gets in
            var other = new Thread(() => { fixed (byte* at = Datagram(16, [8, 0, 1, 0, 16, 0, 0, 0])) _proxy.Arrive(_proxy.Sector, at, 20, 0); });
            other.Start();
            Assert.True(other.Join(5000));
            Assert.Equal(17, _proxy.Sector.Cursor);
        };
        Arrive(14, new byte[8], 1);                     // of variant 1, which the scan for the marker passes by
        Assert.Equal(100, slept);
        Assert.True(_proxy.Sector.ScanMode);
        Assert.Equal((0, 14), (_proxy.Sector.Cursor, _proxy.Sector.LastSeen));
        Assert.Equal([0], _requested);
    }

    [Theory]
    [InlineData(3000)]          // a split's start: into the split buffer
    [InlineData(1400)]
    public void AnArrivalThatSleptThroughTheEndTouchesNothing(int first)
    {
        _proxy.Sector.Transition = true;
        _proxy.Sleep = _ => _proxy.Dispose();
        byte[] body = Record(first)[..1400];
        Arrive(0, body, 1);
        _proxy.Sector.Transition = false;
        _proxy.Sector.ScanMode = false;
        _proxy.Sector.Cursor = 1;
        Arrive(1, body);
        Assert.False(_proxy.Step());
        Assert.Equal(1, _proxy.Sector.Cursor);
        Assert.Equal(0, _proxy.Sector.Packets.Count);
        Assert.Empty(_bodies);
    }

    [Fact]
    public void AnEndWhileAnArrivalSleepsFreesAtOnceAndLetsGoOfTheClient()
    {
        using var line = new LineOwner();
        _proxy.Line = line.Line;
        Arrive(0);
        for (int i = 1; i < 17; i++) Arrive(i);
        _proxy.Sector.Transition = true;
        bool freed = false;
        _proxy.Sleep = _ =>
        {
            _proxy.Dispose();
            freed = _proxy.IsFreed;                 // the sleeper has let go of the lock and is not waited for
        };
        Arrive(0);
        Assert.True(freed);
        Assert.True(_proxy.Line == null);
    }

    [Fact]
    public void AnEndAfterAnArrivalHasSleptFreesAtOnce()
    {
        Arrive(0);
        for (int i = 1; i < 17; i++) Arrive(i);
        _proxy.Sector.Transition = true;
        int slept = 0;
        _proxy.Sleep = ms => slept += ms;
        Arrive(0);
        _proxy.Dispose();
        Assert.Equal((100, true), (slept, _proxy.IsFreed));
    }

    private sealed class LineOwner : IDisposable
    {
        public readonly EnbClientLine* Line = EnbClientLine.Create(0);

        public void Dispose()
        {
            EnbClientLine.Release(Line);
            EnbClientLine.Release(Line);
        }
    }

    [Fact]
    public void TheEndComesWhileThreadsArriveAndReset()
    {
        // Three threads of the host: ordinary packets, resets in a transition (which rest 100 ms), starts of splits. The workers' own thread runs too.
        const int Rounds = 3000;
        EnbProxy? current = null;
        bool stop = false;
        Exception? failed = null;
        long arrivals = 0;
        void Host(int kind)
        {
            byte[] bytes = Datagram(0, Record(kind == 2 ? 3000 : 1400)[..1400]);
            try
            {
                fixed (byte* at = bytes)
                    for (int i = 0; !Volatile.Read(ref stop); i++)
                    {
                        var proxy = Volatile.Read(ref current);
                        if (proxy == null) continue;
                        *(int*)(at + 8) = kind == 1 ? 0 : i % 40;
                        if (kind == 1) proxy.Sector.Transition = true;
                        proxy.Arrive(proxy.Sector, at, bytes.Length, 0);
                        if (kind == 0) proxy.Step();
                        Interlocked.Increment(ref arrivals);
                    }
            }
            catch (Exception error) { failed = error; }
        }
        var threads = Enumerable.Range(0, 3).Select(kind => new Thread(() => Host(kind)) { IsBackground = true }).ToArray();
        foreach (var thread in threads) thread.Start();
        var ended = new List<EnbProxy>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < Rounds; round++)
        {
            var proxy = new EnbProxy(true, round % 2 == 0, static (_, _, _, _) => { }) { Stream = static (_, _) => true, ReRequest = static _ => { } };
            proxy.Sector.Forwards = true;
            proxy.Start();
            Volatile.Write(ref current, proxy);
            if (round % 50 == 0) Thread.Sleep(2);
            else Thread.SpinWait(round % 7 * 400);
            proxy.Dispose();                    // while the threads still use it
            ended.Add(proxy);
        }
        long time = clock.ElapsedMilliseconds;
        Volatile.Write(ref stop, true);
        foreach (var thread in threads) Assert.True(thread.Join(20000));
        Assert.Null(failed);
        Assert.True(arrivals > 1000);
        // Alone 12 s; 110 s beside the runs of other trees. With a rest of 100 ms for each end it would be 300 s.
        Assert.True(time < Rounds * 200 / 3, $"{Rounds} ends took {time} ms: they waited for the resets");
        Assert.All(ended, static proxy => Assert.Equal((0, 0), (proxy.Sector.Packets.Count, proxy.Sector.Variants.Count)));
    }

    [Theory]
    [InlineData(false)]     // from inside the send, on a thread of the host
    [InlineData(true)]      // on the workers' own thread
    public void TheHostCanEndTheProxyPartFromInsideItsSend(bool worker)
    {
        for (int round = 0; round < 200; round++)
        {
            EnbProxy? proxy = null;
            int sent = 0;
            proxy = new EnbProxy(true, worker, (_, _, _, _) => { sent++; proxy!.Dispose(); });
            proxy.Sector.Id = 7;
            proxy.Sector.Forwards = true;
            proxy.Sector.ToClient[0] = 1;
            byte* buffer = proxy.Sector.ToClient;
            bool there = false;
            proxy.Stream = (_, _) =>
            {
                int zero = 0;
                proxy.SendIfForwarding(proxy.Sector, 0x2021, &zero, 4);
                proxy.SendIfForwarding(proxy.Sector, 0x2021, &zero, 4);     // nothing any more
                there = !proxy.IsFreed && buffer[0] == 1;  // but what the call uses is still there
                return true;
            };
            if (round % 2 == 0 || worker) proxy.Start();
            var host = new Thread(() =>
            {
                byte[] bytes = Datagram(0, new byte[8]);
                fixed (byte* at = bytes) proxy.Arrive(proxy.Sector, at, bytes.Length, 0);
            }) { IsBackground = true };
            host.Start();
            Assert.True(host.Join(20000));
            Assert.True(SpinWait.SpinUntil(() => proxy.IsFreed, 20000));    // the last one out has freed it
            Assert.Equal(1, sent);
            Assert.True(there);
            Assert.True(proxy.Quit);
            proxy.Dispose();
        }
    }

    [Fact]
    public void AFaultOnTheWorkersThreadTakesOnePacketAndNoMore()
    {
        var faults = new List<string>();
        using var done = new ManualResetEventSlim();
        using var proxy = Make(optimise: true, reorder: true);
        int clock = 1000;
        var stream = proxy.Stream;
        proxy.Fault = fault => { lock (faults) faults.Add(fault.Message); };
        proxy.Stream = (packet, available) =>
        {
            stream(packet, available);
            if (_read[^1] is 1 or 2) throw new InvalidOperationException("packet " + _read[^1]);
            if (_read[^1] == 4) done.Set();
            return true;
        };
        for (int i = 0; i < 5; i++) Arrive(i, [8, 0, 1, 0, (byte)i, 0, 0, 0], 0, proxy);
        // The thread waits by the real time and asks this clock, which goes on by itself here.
        using var time = new Timer(_ => { Interlocked.Add(ref clock, 100); Volatile.Write(ref _clock, (uint)clock); }, null, 0, 1);
        proxy.Start();
        Assert.True(done.Wait(60000));
        lock (faults) Assert.Equal(["packet 1", "packet 2"], faults);
        Assert.Equal([0, 1, 2, 3, 4], _read);
        Assert.False(proxy.Quit);
    }

    // Twelve packets, number 3 lost, and a host whose first sends of one opcode fail.
    private EnbProxy WithFailingHost(int opcode, int failing, List<uint> tried)
    {
        var proxy = new EnbProxy(true, true, (_, _, datagram, _) =>
        {
            if (*(ushort*)(datagram + 2) != opcode) return;
            tried.Add(_clock);
            if (tried.Count <= failing) throw new InvalidOperationException("no socket");
        }, () => _clock) { Stream = (packet, _) => { _read.Add(*(int*)(packet + 16)); return true; } };
        proxy.Sector.Forwards = proxy.Control.Forwards = true;
        proxy.Sector.Id = proxy.Control.Id = 77;
        proxy.Sector.Cursor = -1;
        proxy.StartWorkers();
        for (int i = 0; i < 12; i++) if (i != 3) Arrive(i, [8, 0, 1, 0, (byte)i, 0, 0, 0], 0, proxy);
        return proxy;
    }

    private void Pass(EnbProxy proxy, int milliseconds)
    {
        for (int i = 0; i < milliseconds; i += 50)
        {
            _clock += 50;
            proxy.RunDueJobs(goOn: true);
        }
    }

    [Fact]
    public void AMissingPacketIsAskedForAgainWhenTheHostCouldNotSend()
    {
        var tried = new List<uint>();
        int faults = 0;
        using var proxy = WithFailingHost(0x2017, 2, tried);
        proxy.Fault = _ => faults++;
        Pass(proxy, 1600);
        Assert.Equal((3, 2), (tried.Count, faults));
        Assert.Equal([500u, 500u], [tried[1] - tried[0], tried[2] - tried[1]]);
        Arrive(3, [8, 0, 1, 0, 3, 0, 0, 0], 0, proxy);
        Pass(proxy, 3000);
        Assert.Equal(Enumerable.Range(0, 12), _read);
        Assert.Equal((3, false), (tried.Count, proxy.Quit));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]          // one got through: the packet is given up, as in the proxy, and the rest comes
    public void WhenNoRequestCanBeSentTheConnectionIsOver(int failing, bool over)
    {
        var tried = new List<uint>();
        using var proxy = WithFailingHost(0x2017, failing, tried);
        Pass(proxy, 5000);
        Assert.Equal((6, over), (tried.Count, proxy.Quit));
        if (!over) Assert.Equal([0, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11], _read);
    }

    [Theory]
    [InlineData(0x2C, 5, 1500u)]
    [InlineData(0x4E, 10, 1000u)]
    public void ARepeatedActionThatCannotBeSentIsStillRepeated(int opcode, int rounds, uint apart)
    {
        var tried = new List<uint>();
        using var proxy = WithFailingHost(opcode, 100, tried);
        byte* body = stackalloc byte[16];
        new Span<byte>(body, 16).Clear();
        if (opcode == 0x2C) body[4] = 7;        // dock
        else body[8] = 1;
        try { proxy.FromClient((ushort)opcode, body, 16); }
        catch (InvalidOperationException) { }   // the client's own, on the host's thread
        Pass(proxy, 20000);
        Assert.Equal(rounds + 1, tried.Count);
        Assert.All(Enumerable.Range(2, rounds - 1), i => Assert.Equal(apart, tried[i] - tried[i - 1]));
        Assert.False(proxy.Quit);
    }

    [Fact]
    public void AJobThatFailsTimeAfterTimeEndsTheProxyPart()
    {
        int faults = 0;
        using var proxy = Make(optimise: true, reorder: true);
        proxy.Fault = _ => faults++;
        proxy.Stream = static (_, _) => throw new InvalidOperationException();
        proxy.StartWorkers();
        for (int i = 0; i < 40; i++) Arrive(i, [8, 0, 1, 0, 0, 0, 0, 0], 0, proxy);
        for (int i = 0; i < 19; i++) Pass();
        Assert.Equal((19, false), (faults, proxy.Quit));
        proxy.Stream = static (_, _) => true;
        Pass();                             // one that works: counted from the beginning
        proxy.Stream = static (_, _) => throw new InvalidOperationException();
        for (int i = 0; i < 19; i++) Pass();
        Assert.False(proxy.Quit);
        Pass();
        Assert.Equal((39, true), (faults, proxy.Quit));

        void Pass()
        {
            _clock += 100;
            proxy.RunDueJobs(goOn: true);
        }
    }

    [Fact]
    public void AnEndRightAfterTheStartOnAnotherThreadIsNoError()
    {
        for (int round = 0; round < 1000; round++)
        {
            var proxy = new EnbProxy(true, true, static (_, _, _, _) => { });
            Exception? failed = null;
            using var both = new Barrier(2);
            var starter = new Thread(() =>
            {
                both.SignalAndWait();
                try { proxy.Start(); }
                catch (Exception error) { failed = error; }
            });
            starter.Start();
            both.SignalAndWait();
            Thread.SpinWait(round % 50 * 20);
            proxy.Dispose();
            Assert.True(starter.Join(20000));
            Assert.Null(failed);
            Assert.True(proxy.IsFreed);
        }
    }

    [Fact]
    public void ALowNumberResetsOnlyWithTheCursorPast15()
    {
        ArriveInOrder(0, 14);
        _proxy.Sector.Transition = true;
        _proxy.Sleep = static _ => { };
        Arrive(3);
        Assert.Equal(15, _proxy.Sector.Cursor);
        Arrive(15);
        Assert.Equal(16, _proxy.Sector.Cursor);
        _proxy.Sector.Marker = 9;
        Arrive(3, new byte[8], 1);
        Assert.Equal((0, 0), (_proxy.Sector.Cursor, _proxy.Sector.Marker));     // and the marker goes with it
    }

    [Fact]
    public void ARestartEndsASplit()
    {
        Arrive(0, Record(3000)[..1400]);
        Assert.Equal(1600, _proxy.Sector.SplitLeft);
        _clock += 9000;
        _proxy.Restart(_proxy.Sector);
        Assert.Equal(0, _proxy.Sector.SplitLeft);
        Arrive(1, new byte[1412], 1);                   // a part of nothing now
        Assert.Equal((2, 0), (_proxy.Sector.Cursor, _proxy.Sector.SplitLeft));
        Assert.Empty(_bodies);
    }

    [Fact]
    public void AGoodPacketIsWhereASplitWouldStartAfter()
    {
        ArriveInOrder(0, 4);
        Assert.Equal(5, _proxy.Sector.SplitStart);
        Arrive(5, Record(1500)[..1400]);
        Assert.Equal(5, _proxy.Sector.SplitStart);
        Arrive(6, Record(1500)[1400..], 1);
        Assert.Equal(5, _proxy.Sector.SplitStart);      // only a good single packet moves it
        Arrive(7);
        Assert.Equal(8, _proxy.Sector.SplitStart);
    }

    [Fact]
    public void WhatComesBeforePacketZeroIsNotKept()
    {
        Arrive(1);
        Arrive(2);
        Assert.Equal((0, 0), ((int)*_proxy.Sector.Packets.At(1), _proxy.Sector.LastSeen));
        Arrive(0);
        Assert.Equal([0], _read);
        Assert.False(_proxy.Step());                    // 1 has to come again
    }

    [Fact]
    public void PastTheLargestNumberTheCursorIsNegativeAndEachNumberIsJumpedOver()
    {
        // Signed compares and a plain increment, as in the proxy: at one datagram in 10 ms that is after 248 days.
        ArriveInOrder(0, 0);
        _proxy.Sector.Cursor = _proxy.Sector.LastSeen = int.MaxValue;
        Arrive(int.MaxValue);
        Assert.Equal(int.MaxValue, _read[^1]);
        Assert.Equal(int.MinValue, _proxy.Sector.Cursor);
        Assert.False(_proxy.Step());                    // missing, and the last seen number is far above
        Assert.Equal([int.MinValue], _requested);
        Assert.Equal(int.MinValue + 1, _proxy.Sector.Cursor);
        _proxy.Step();
        Assert.Equal([int.MinValue, int.MinValue + 1], _requested);
        Assert.Equal(int.MinValue + 2, _proxy.Sector.Cursor);
        Arrive(int.MinValue + 2);
        Assert.Equal(int.MinValue + 2, _read[^1]);
    }

    [Fact]
    public void AWantedPacketZeroDoesNotReset()
    {
        ArriveInOrder(0, 1);
        *_proxy.Sector.Packets.At(0) = EnbProxy.Wanted;
        Arrive(0);
        Assert.Equal(2, _proxy.Sector.Cursor);
    }

    [Fact]
    public void WhileRestartingEveryArrivalAsksAgainAfterEightSeconds()
    {
        ArriveInOrder(0, 1);
        _proxy.Restart(_proxy.Sector);
        Assert.False(_proxy.Sector.Restarting);         // not in the first 8 s
        _clock += 8000;
        _proxy.Restart(_proxy.Sector);
        Assert.False(_proxy.Sector.Restarting);
        _clock++;
        _proxy.Sector.Forwards = false;
        _proxy.Restart(_proxy.Sector);                  // held back, but written down
        Assert.True(_proxy.Sector.Restarting);
        Assert.Empty(_sent);
        _proxy.Sector.Forwards = true;
        Arrive(1);
        Assert.Empty(_sent);
        _clock += 8001;
        Arrive(1);                                      // processed already, and still
        Assert.Equal([0x2022], _sent);
        _proxy.Control.LoginComplete = true;
        _clock += 8001;
        Arrive(1);
        Assert.Single(_sent);
        Arrive(0);
        Assert.False(_proxy.Sector.Restarting);
    }

    [Fact]
    public void ADatagramWhoseLengthIsNotItsOwnIsRefused()
    {
        ArriveInOrder(0, 0);
        foreach (int length in new[] { 11, 0, 21, -32768 })
            fixed (byte* at = Datagram(1, new byte[8], length)) _proxy.Arrive(_proxy.Sector, at, 20, 0);
        fixed (byte* at = Datagram(1, new byte[8])) _proxy.Arrive(_proxy.Sector, at, 11, 0);
        Assert.Equal(1, _proxy.Sector.Cursor);
        Assert.Equal(0, *_proxy.Sector.Packets.At(1));
        Arrive(1, []);                                  // no body at all is a good one
        Assert.Equal(2, _proxy.Sector.Cursor);
        Arrive(2, Record(1500)[..1399]);                // a split's start shorter than the limit
        Assert.Equal([2], _requested);
        Assert.Equal(2, _bodies.Count);
    }

    [Fact]
    public void WithReorderAnArrivalOnlyKeepsThePacket()
    {
        using var proxy = Make(optimise: true, reorder: true);
        Arrive(0, new byte[8], 0, proxy);
        Arrive(1, new byte[8], 0, proxy);
        Assert.Empty(_bodies);
        Assert.True(proxy.Step());
        Assert.True(proxy.Step());
        Assert.False(proxy.Step());
        Assert.Equal(2, _bodies.Count);
    }

    [Fact]
    public void AnArrivalMakesNothingOnTheGcHeap()
    {
        int read = 0;
        _proxy.Stream = (_, _) => { read++; return true; };
        byte[] bytes = Datagram(0, new byte[1000]);
        fixed (byte* at = bytes)
        {
            for (int i = 0; i < 50; i++) { *(int*)(at + 8) = i; _proxy.Arrive(_proxy.Sector, at, bytes.Length, 0); }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 50; i < 3000; i++) { *(int*)(at + 8) = i; _proxy.Arrive(_proxy.Sector, at, bytes.Length, 0); }
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
        Assert.Equal(3000, read);
    }
}
