using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The connection the client reads from: the ring 00830BF0 .. 00830EF0, the socket's byte queue 008BEAC0 / 008BF1C0, the stream
/// connection 008236D0 / 008238C0 / 008234D0, the traffic meter 00824A90 and the packet cache 00821C30, over the seam to the proxy
/// part.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStreamConnectionTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly delegate*<byte*, EnbPacket*> _savedFactory = EnbStreamConnection.PacketFromFrame;
    private readonly List<int> _lines = [];
    private uint _clock = 1000;     // timeGetTime

    /// <summary>A packet that keeps its opcode and first body byte; its body size is always 6, whatever the frame had.</summary>
    private struct Probe
    {
        public EnbPacket Base;
        public short Opcode;
        public byte First;
        public static int Alive;
        public static readonly EnbPacketVt* Table = MakeTable();

        private static EnbPacketVt* MakeTable()
        {
            var table = EnbRetailHeap.StaticTable<EnbPacketVt>(typeof(Probe));
            EnbPacketBase.FillTable(table);
            table->ScalarDeletingDestructor = &Delete;
            table->GetBodySize = &Size;
            table->MakeEnvelope = &Envelope;
            return table;
        }

        public static EnbPacket* FromFrame(byte* frame)
        {
            short opcode = *(short*)(frame + 2);
            if (opcode == 0x39) return null;
            var self = EnbRetailHeap.AllocateMemory<Probe>();
            EnbPacketBase.Construct(&self->Base);
            self->Base.Vt = Table;
            self->Opcode = opcode;
            self->First = *(short*)frame > 4 ? frame[4] : (byte)0;
            Alive++;
            return &self->Base;
        }

        private static void* Delete(EnbPacket* self, byte flags)
        {
            Alive--;
            return EnbPacketBase.Delete(self, flags);
        }

        private static int Size(EnbPacket* self) => 6;

        private static EnbPacketEnvelope* Envelope(EnbPacket* self)
        {
            var to = EnbPacketEnvelope.Create(self, ((Probe*)self)->Opcode);
            byte* body = stackalloc byte[] { ((Probe*)self)->First, 2, 3, 4, 5, 6 };
            EnbPacketWriter.Bytes(to, body, 6);
            return to;
        }
    }

    public EnbStreamConnectionTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        Probe.Alive = 0;
        // As in the client: the origin is set at start-up, long before a connection is made.
        EnbTimerOrigin.Reset(() => _clock);
        Assert.Equal(0u, EnbTimerOrigin.GetMilliseconds());
        _clock += 10000;
    }

    public void Dispose()
    {
        EnbTimerOrigin.Reset();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbStreamConnection.PacketFromFrame = _savedFactory;
    }

    private static byte[] Frame(short opcode, int body, byte first = 0)
    {
        var frame = new byte[4 + body];
        BitConverter.TryWriteBytes(frame, (short)frame.Length);
        BitConverter.TryWriteBytes(frame.AsSpan(2), opcode);
        for (int i = 4; i < frame.Length; i++) frame[i] = (byte)(first + i - 4);
        return frame;
    }

    private static void Append(EnbClientLine* line, params byte[][] parts)
    {
        foreach (byte[] part in parts)
            fixed (byte* at = part) line->Append(at, part.Length);
    }

    private static Probe* Receive(EnbConnection* connection) => (Probe*)connection->Vt->Receive(connection);

    [Fact]
    public void AFrameIsCutFromTheStreamOnceItIsWholeOneACall()
    {
        var line = EnbClientLine.Create(0x7F000001);
        var tcp = EnbTcpConnection.Create(line);
        Assert.True(tcp->Option);
        Assert.True(Receive(tcp) == null);
        byte[] a = Frame(0x11, 10, 7), b = Frame(0x12, 0);
        Append(line, a[..3]);
        Assert.True(Receive(tcp) == null);          // not even the header
        Append(line, a[3..9]);
        Assert.True(Receive(tcp) == null);          // the header, not the body
        Append(line, a[9..], b);
        var first = Receive(tcp);
        Assert.Equal((0x11, 7), (first->Opcode, first->First));
        Assert.True(first->Base.Connection == tcp);
        var second = Receive(tcp);
        Assert.Equal(0x12, second->Opcode);
        Assert.True(Receive(tcp) == null);
        EnbPacket.Delete(&first->Base);
        EnbPacket.Delete(&second->Base);
        Assert.Equal(0x7F000001u, tcp->Vt->GetRemoteAddress(tcp));
        EnbConnection.Delete(tcp);
        EnbClientLine.Release(line);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AnUnknownOpcodeLooksLikeNoPacketAndItsFrameIsGone()
    {
        var line = EnbClientLine.Create(0);
        var tcp = EnbTcpConnection.Create(line);
        Append(line, Frame(0x39, 3), Frame(0x12, 1));
        Assert.True(Receive(tcp) == null);
        var next = Receive(tcp);
        Assert.Equal(0x12, next->Opcode);
        EnbPacket.Delete(&next->Base);
        EnbConnection.Delete(tcp);
        EnbClientLine.Release(line);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    [InlineData(-1)]
    public void ASizeBelowFourEndsTheConnection(short size)
    {
        var line = EnbClientLine.Create(0);
        var tcp = EnbTcpConnection.Create(line);
        byte[] bad = [(byte)size, (byte)(size >> 8), 1, 0, 9, 9];
        Append(line, bad);
        Assert.True(tcp->Vt->IsConnected(tcp));
        Assert.True(Receive(tcp) == null);
        Assert.False(tcp->Vt->IsConnected(tcp));
        Assert.False(line->IsOpen);
        EnbConnection.Delete(tcp);
        EnbClientLine.Release(line);
    }

    [Fact]
    public void AClosedLineIsReadToItsEndBeforeTheConnectionIsLost()
    {
        var line = EnbClientLine.Create(0);
        var cache = EnbPacketCacheConnection.Create(&EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line))->Base.Base);
        var connection = &cache->Base.Base;
        Append(line, Frame(0x11, 2), Frame(0x12, 2), Frame(0x13, 20)[..9]);     // the last one never becomes whole
        Assert.False(connection->Vt->IsLost(connection));
        EnbClientLine.Release(line);                                            // the proxy part's end
        Assert.False(connection->Vt->IsConnected(connection));
        for (int i = 0; i < 2; i++)
        {
            Assert.False(connection->Vt->IsLost(connection));
            var packet = Receive(connection);
            Assert.Equal(0x11 + i, packet->Opcode);
            Assert.True(packet->Base.Connection == cache);
            EnbPacket.Delete(&packet->Base);
        }
        Assert.True(connection->Vt->IsLost(connection));
        Assert.True(Receive(connection) == null);
        EnbConnection.Delete(connection);
        Assert.Equal(0, Probe.Alive);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ThePacketStaysTheNextOneUntilItIsTaken()
    {
        var line = EnbClientLine.Create(0);
        var cache = EnbPacketCacheConnection.Create(EnbTcpConnection.Create(line));
        var connection = &cache->Base.Base;
        var vt = (EnbPacketCacheConnectionVt*)connection->Vt;
        Append(line, Frame(0x11, 1), Frame(0x12, 1), Frame(0x13, 1));
        var peeked = vt->Peek(cache);
        Assert.True(peeked != null && vt->Peek(cache) == peeked && peeked->Connection == cache);
        Assert.True(vt->Base.Receive(connection) == peeked);
        EnbPacket.Delete(peeked);
        Assert.True(vt->Peek(cache) != null);
        EnbClientLine.Release(line);
        Assert.False(vt->Base.IsLost(connection));      // it holds one
        EnbConnection.Delete(connection);               // the held packet goes with it
        Assert.Equal(0, Probe.Alive);
    }

    [Fact]
    public void ASentPacketIsHeaderAndBodyOnTheLineAndItsEnvelopeIsFreed()
    {
        var line = EnbClientLine.Create(0);
        var meter = EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line));
        var connection = &meter->Base.Base;
        byte* frame = stackalloc byte[] { 5, 0, 0x44, 0, 0xAB };
        var packet = Probe.FromFrame(frame);
        Assert.True(connection->Vt->SendPacket(connection, packet));
        var envelope = packet->Vt->MakeEnvelope(packet);
        Assert.True(connection->Vt->SendEnvelope(connection, envelope));
        EnbPacketEnvelope.Delete(envelope);
        byte* wire = stackalloc byte[64];
        Assert.Equal(20, line->TakeWritten(wire, 64));
        Assert.Equal("0A004400AB02030405060A004400AB0203040506", Convert.ToHexString(new ReadOnlySpan<byte>(wire, 20)));
        Assert.Equal(20, meter->Sent.Bytes);
        EnbClientLine.Release(line);
        Assert.False(connection->Vt->SendPacket(connection, packet));   // nobody takes it
        connection->Vt->Disconnect(connection);
        Assert.False(connection->Vt->SendPacket(connection, packet));   // no line: -1 is not 4
        EnbPacket.Delete(packet);
        EnbConnection.Delete(connection);
    }

    [Fact]
    public void TheMeterCountsWhatPacketsSayOfThemselvesInSecondsOfARingOfFour()
    {
        var line = EnbClientLine.Create(0);
        var meter = EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line));
        var connection = &meter->Base.Base;
        Assert.Equal((10000u, 10000u), (meter->Received.Second, meter->Sent.Second));
        // One packet at 0, 0.4, 1.0 and 2.3 s after the start. A second is closed when it is more than 1000 ms back.
        foreach (uint step in new uint[] { 0, 400, 600, 1300 })
        {
            _clock += step;
            Append(line, Frame(0x11, 100));
            var packet = Receive(connection);
            Assert.True(packet->Base.Connection == meter);
            EnbPacket.Delete(&packet->Base);
        }
        // vt+0xC says 6, so 10 each: the first three in the first second, none in the second one, the last in the open one.
        Assert.Equal((30, 0, 10, 2, 12000u), (meter->Received.Samples[0], meter->Received.Samples[1], meter->Received.Bytes, meter->Received.Index, meter->Received.Second));
        float sent, received;
        _clock += 1000;
        Assert.True(connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null));
        Assert.Equal((0f, 10f), (sent, received));      // (30 + 0 + 10 + 0) / 4
        _clock += 5000;
        connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null);
        Assert.Equal(0f, received);
        EnbConnection.Delete(connection);
        EnbClientLine.Release(line);
    }

    [Fact]
    public void AMeterMadeInTheFirstSecondOfTheTimerCountsAsAnyOther()
    {
        // Every time of the first two seconds, from a start that leaves each rest by 8. Retail's compare goes round without end here.
        EnbTimerOrigin.Reset(() => _clock);
        Assert.Equal(0u, EnbTimerOrigin.GetMilliseconds());
        uint origin = _clock;
        for (uint start = 0; start < 8; start++)
        {
            _clock = origin + start;
            var line = EnbClientLine.Create(0);
            var meter = EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line));
            var connection = &meter->Base.Base;
            Append(line, Frame(0x11, 1));
            EnbPacket.Delete(&Receive(connection)->Base);
            float sent, received;
            for (uint time = 0; time <= 2001; time++)
            {
                _clock = origin + start + time;
                Assert.True(connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null));
                uint closed = time > 2000 ? 2u : time > 1000 ? 1u : 0u;
                Assert.Equal((start + 1000 * closed, closed == 0 ? 10 : 0), (meter->Received.Second, meter->Received.Bytes));
            }
            Assert.Equal((10, 0), (meter->Received.Samples[0], meter->Received.Samples[1]));
            EnbConnection.Delete(connection);
            EnbClientLine.Release(line);
        }
    }

    [Fact]
    public void AMeterGoesOnWhenTheTimerGoesRound()
    {
        EnbTimerOrigin.Reset(() => _clock);
        Assert.Equal(0u, EnbTimerOrigin.GetMilliseconds());
        _clock -= 0x100;                                    // 49.7 days later, less a quarter of a second
        var line = EnbClientLine.Create(0);
        var meter = EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line));
        var connection = &meter->Base.Base;
        Assert.Equal(0xFFFFFF00u, meter->Sent.Second);
        _clock += 2500;
        float sent, received;
        Assert.True(connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null));
        Assert.Equal((1744u, 2), (meter->Sent.Second, meter->Sent.Index));
        // A timer that goes back closes nothing, and the meter goes on from the same second.
        foreach (uint back in new uint[] { 1000, 3000 })
        {
            _clock -= back;
            Assert.True(connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null));
            Assert.Equal((1744u, 2), (meter->Sent.Second, meter->Sent.Index));
        }
        _clock += 4501;
        Assert.True(connection->Vt->GetStatistics(connection, &sent, &received, null, null, null, null, null));
        Assert.Equal((2744u, 3), (meter->Sent.Second, meter->Sent.Index));
        EnbConnection.Delete(connection);
        EnbClientLine.Release(line);
    }

    [Fact]
    public void TheFirstToAskTheTimeSetsItsOrigin()
    {
        EnbTimerOrigin.Reset(() => _clock);
        _clock = 0xFFFFFF00;
        Assert.Equal(0u, EnbTimerOrigin.GetMilliseconds());
        _clock = unchecked(_clock + 0x200);                 // timeGetTime itself goes round
        Assert.Equal(0x200u, EnbTimerOrigin.GetMilliseconds());
    }

    [Fact]
    public void AWrapperWithoutAConnectionIsReportedAndLost()
    {
        var cache = EnbPacketCacheConnection.Create(null);
        var connection = &cache->Base.Base;
        Assert.Equal([0x4A], _lines);
        Assert.True(connection->Vt->IsLost(connection));
        Assert.True(connection->Vt->Disconnect(connection));
        Assert.False(connection->Vt->IsConnected(connection) || connection->Vt->Connect(connection, true));
        Assert.True(Receive(connection) == null);
        EnbConnection.Delete(connection);
    }

    [Fact]
    public void TheConnectionThatDoesNothingTakesAllAndIsNeverLost()
    {
        var cache = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        var connection = &cache->Base.Base;
        Assert.True(connection->Vt->SendPacket(connection, null) && connection->Vt->SendEnvelope(connection, null));
        Assert.True(connection->Vt->IsConnected(connection));
        Assert.False(connection->Vt->IsLost(connection));
        Assert.True(Receive(connection) == null);
        connection->Vt->SetOption(connection, false);
        Assert.False(connection->Vt->GetOption(connection));
        Assert.True(connection->Option);                // the inner one's flag
        EnbConnection.Delete(connection);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheRingTakesAllOrNothingAndStepsBackOverItsSeam()
    {
        byte* room = stackalloc byte[8];
        byte* got = stackalloc byte[8];
        EnbRingBuffer ring = default;
        ring.Construct(8, room);
        Assert.Equal(1u, ring.Flags & 1);               // given, so not its own
        fixed (byte* text = "abcdefgh"u8)
        {
            Assert.Equal(6, ring.Write(text, 6));
            Assert.Equal(2, ring.Write(text, 3));       // the room, and nothing is written
            Assert.Equal(6, ring.Used);
            Assert.Equal(5, ring.Read(got, 5));
            Assert.Equal(7, ring.Write(text, 7));       // over the seam
            Assert.Equal((8, 0), (ring.Used, ring.Room));
            Assert.False(ring.StepBack(1));
            Assert.Equal(4, ring.Read(got, 4));
            Assert.Equal("fabc", new string((sbyte*)got, 0, 4));
            Assert.True(ring.StepBack(4));
            Assert.Equal(8, ring.Read(got, 8));
            Assert.Equal("fabcdefg", new string((sbyte*)got, 0, 8));
        }
        Assert.Equal(0, ring.Read(got, 1));
        ring = default;
        ring.Construct(8, room);
        ring.Write(room, 5);
        ring.Read(got, 3);
        Assert.True(ring.StepBack(3) && ring.ReadAt == room + 8);       // back at offset 0: 00830F1A names it by the ring's end
        Assert.Equal(5, ring.Read(got, 5));
        Assert.True(ring.ReadAt == room + 5);
        EnbRingBuffer own = default;
        own.Construct(16, null);
        Assert.Equal(0u, own.Flags & 1);
        own.Destruct();
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheByteQueueKeepsOrderOverItsChunksAndAtMostFiveSpareOnesMoreThanUsed()
    {
        EnbByteChunkQueue queue = default;
        queue.Construct();
        byte[] sent = new byte[20000];
        new Random(5).NextBytes(sent);
        byte[] got = new byte[20000];
        fixed (byte* source = sent, target = got)
        {
            int at = 0;
            foreach (int n in new[] { 1, 1023, 1, 5000, 1024, 12951 }) { Assert.Equal(n, queue.Append(source + at, n)); at += n; }
            Assert.Equal(20000, queue.ByteCount);
            at = 0;
            foreach (int n in new[] { 700, 1, 9000, 0, 30000 }) at += queue.Consume(target + at, n);
            Assert.Equal(20000, at);
            Assert.Equal(sent, got);
            Assert.Equal((0, 5), (queue.ByteCount, queue.SpareChunks));
            Assert.Equal(1025, queue.Append(source, 1025));
            Assert.Equal(3, queue.SpareChunks);         // two of them are used again
            Assert.Equal(0, queue.Append(null, 1));
            Assert.Equal(0, queue.Append(source, -1));
            Assert.Equal(0, queue.Consume(target, -1));
        }
        Assert.Equal([0xBE, 0xBF, 0x42], _lines);
        queue.Destruct();
    }

    [Fact]
    public void ThePointerVectorHalvesItsRoomAtAThirdAndNotBelowTen()
    {
        EnbWwPointerVector items = default;
        for (nint i = 1; i <= 23; i++) items.Add((void*)i);
        Assert.Equal((23, 46), (items.Count, items.Room));      // 10, 22, 46
        var rooms = new List<int>();
        for (nint i = 1; i <= 23; i++)
        {
            Assert.Equal(i, (nint)items.Items[0]);
            items.RemoveAt(0);
            rooms.Add(items.Room);
        }
        // 15 left are a third of 46, 7 a third of 23; at 3 of 11 the half is raised to 10, and 10 is not below 10.
        Assert.Equal([46, 46, 46, 46, 46, 46, 46, 23, 23, 23, 23, 23, 23, 23, 23, 11, 11, 11, 11, 10, 10, 10, 10], rooms);
        items.Destruct();
    }

    [Fact]
    public void TheSystemTimerIsWinmmsAndStepsByOneMillisecond()
    {
        EnbSystemTimer.TimeBeginPeriod(1);
        uint start = EnbSystemTimer.TimeGetTime(), last = start;
        uint largest = 0;
        while (last - start < 200)
        {
            uint now = EnbSystemTimer.TimeGetTime(), step = now - last;
            largest = Math.Max(largest, step);
            last = now;
            if (step is > 0 and < 10) return;        // a step finer than the 10 to 16 ms of the tick count
        }
        Assert.Fail($"no step below 10 ms in 200 ms, largest {largest}");
    }

    [Fact]
    public void ManyFramesPassWhileTheOtherThreadAppendsThem()
    {
        var line = EnbClientLine.Create(0);
        var tcp = EnbTcpConnection.Create(line);
        nint address = (nint)line;
        var other = new Thread(() =>
        {
            for (int i = 0; i < 3000; i++) Append((EnbClientLine*)address, Frame((short)(0x100 + i % 50), i % 700, (byte)i));
            EnbClientLine.Release((EnbClientLine*)address);
        });
        other.Start();
        int seen = 0;
        while (!tcp->Vt->IsLost(tcp))
        {
            var packet = Receive(tcp);
            if (packet == null) continue;
            Assert.Equal(0x100 + seen % 50, packet->Opcode);
            if (seen % 700 != 0) Assert.Equal((byte)seen, packet->First);
            seen++;
            EnbPacket.Delete(&packet->Base);
        }
        other.Join();
        Assert.Equal(3000, seen);
        EnbConnection.Delete(tcp);
        Assert.Equal(0, Probe.Alive);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ALineThatIsClosedBehindAFrameIsNotLostBeforeTheFrameIsRead()
    {
        // The proxy part's 0xBA: the client may look at any moment between the frame, the end and a second end.
        for (int round = 0; round < 2000; round++)
        {
            var line = EnbClientLine.Create(0);
            var cache = EnbPacketCacheConnection.Create(&EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line))->Base.Base);
            var connection = &cache->Base.Base;
            nint address = (nint)line;
            using var ready = new Barrier(2);
            var other = new Thread(() =>
            {
                ready.SignalAndWait();
                Append((EnbClientLine*)address, Frame(0xBA, 0));
                ((EnbClientLine*)address)->Close();
                ((EnbClientLine*)address)->Close();
            });
            other.Start();
            ready.SignalAndWait();
            int seen = 0;
            while (!connection->Vt->IsLost(connection))
            {
                var packet = connection->Vt->Receive(connection);
                if (packet == null) continue;
                Assert.Equal(0xBA, ((Probe*)packet)->Opcode);
                seen++;
                EnbPacket.Delete(packet);
            }
            other.Join();
            Assert.Equal(1, seen);
            Assert.False(line->IsOpen);
            EnbConnection.Delete(connection);
            EnbClientLine.Release(line);
        }
        Assert.Equal(0, Probe.Alive);
    }

    [Theory]
    [InlineData(4092)]
    [InlineData(4093)]              // with the frame behind it more than one read
    [InlineData(4097)]
    [InlineData(9000)]
    [InlineData(20000)]
    [InlineData(32767)]
    public void ALineThatIsClosedIsNotLostBeforeALongFrameAndTheOneBehindItAreRead(int length)
    {
        var line = EnbClientLine.Create(0);
        var tcp = EnbTcpConnection.Create(line);
        Append(line, Frame(0x11, length - 4), Frame(0xBA, 0), Frame(0x12, 5000)[..4500]);       // the last one is cut off by the end
        line->Close();
        foreach (int opcode in new[] { 0x11, 0xBA })
        {
            Assert.False(tcp->Vt->IsLost(tcp));
            Assert.False(tcp->Vt->IsLost(tcp));
            var packet = Receive(tcp);
            Assert.True(packet != null);
            Assert.Equal(opcode, packet->Opcode);
            EnbPacket.Delete(&packet->Base);
        }
        Assert.True(tcp->Vt->IsLost(tcp));
        EnbConnection.Delete(tcp);
        EnbClientLine.Release(line);
        Assert.Equal(0, Probe.Alive);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 9 })]
    [InlineData(new byte[] { 4, 0, 8 })]
    [InlineData(new byte[] { 5, 0, 8, 0 })]             // its body does not come
    [InlineData(new byte[] { 3, 0, 8, 0, 1, 2 })]       // a size no frame has
    [InlineData(new byte[] { 0, 0x80, 8, 0, 1, 2 })]
    public void ALineThatEndsWithoutAWholeFrameIsLostAtOnce(byte[] left)
    {
        var line = EnbClientLine.Create(0);
        var tcp = EnbTcpConnection.Create(line);
        if (left.Length != 0) Append(line, left);
        line->Close();
        Assert.True(tcp->Vt->IsLost(tcp));
        EnbConnection.Delete(tcp);
        EnbClientLine.Release(line);
    }

    [Fact]
    public void ALineIsNotLostWhileTheClientHasLookedAtAPacketAndNotTakenIt()
    {
        var line = EnbClientLine.Create(0);
        var cache = EnbPacketCacheConnection.Create(EnbTcpConnection.Create(line));
        var connection = &cache->Base.Base;
        Append(line, Frame(0xBA, 0));
        line->Close();
        var seen = ((EnbPacketCacheConnectionVt*)connection->Vt)->Peek(cache);
        Assert.True(seen != null);
        Assert.False(connection->Vt->IsLost(connection));
        var packet = connection->Vt->Receive(connection);
        Assert.True(packet == seen);
        Assert.True(connection->Vt->IsLost(connection));
        EnbPacket.Delete(packet);
        EnbConnection.Delete(connection);
        EnbClientLine.Release(line);
        Assert.Equal(0, Probe.Alive);
    }

    [Fact]
    public void ReceivingAndSendingAllocatesNothingOnTheGcHeap()
    {
        var line = EnbClientLine.Create(0);
        var cache = EnbPacketCacheConnection.Create(&EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(line))->Base.Base);
        byte[] frame = Frame(0x11, 1500);
        fixed (byte* bytes = frame)
        {
            Round(line, cache, bytes, frame.Length, 50);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Round(line, cache, bytes, frame.Length, 1000);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
        EnbConnection.Delete(&cache->Base.Base);
        EnbClientLine.Release(line);
        Assert.Equal(0, Probe.Alive);
    }

    private static void Round(EnbClientLine* line, EnbPacketCacheConnection* cache, byte* frame, int length, int rounds)
    {
        var connection = &cache->Base.Base;
        byte* wire = stackalloc byte[64];
        for (int i = 0; i < rounds; i++)
        {
            line->Append(frame, length);
            var packet = &Receive(connection)->Base;
            connection->Vt->SendPacket(connection, packet);
            line->TakeWritten(wire, 64);
            EnbPacket.Delete(packet);
        }
    }
}
