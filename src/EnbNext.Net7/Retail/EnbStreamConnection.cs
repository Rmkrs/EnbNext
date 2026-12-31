using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>The slots of a stream connection: the connection's, and its two raw ones.</summary>
public unsafe struct EnbStreamConnectionVt
{
    public EnbConnectionVt Base;
    /// <summary>+0x34: writes bytes; answers how many, -1 without a line.</summary>
    public delegate*<EnbStreamConnection*, byte*, int, int> WriteRaw;
    /// <summary>+0x38: reads at most so many bytes; 0 for none now, -1 without a line or when it is closed.</summary>
    public delegate*<EnbStreamConnection*, byte*, int, int> ReadRaw;
}

/// <summary>StreamConnectionBase (00823320, 0x24 bytes): frames in a stream of bytes. A frame is a short size with its 4 header bytes in
/// it, a short opcode, and the body.</summary>
public unsafe struct EnbStreamConnection
{
    private const uint File = 0x00BA83C0;
    private const int BlockBytes = 0x1000, RingBytes = 100000;

    public EnbConnection Base;
    /// <summary>+0x08.</summary>
    public EnbRingBuffer Ring;
    /// <summary>+0x20: 0x1000 bytes to read into.</summary>
    public byte* Block;

    /// <summary>008696C0, which makes the packet object of a whole frame, or null for an unknown opcode. It is in EnbNext.Engine, which
    /// sets this once when it starts.</summary>
    public static delegate*<byte*, EnbPacket*> PacketFromFrame;

    /// <summary>00823320 with the base's constructor.</summary>
    internal static void Construct(EnbStreamConnection* self)
    {
        EnbConnection.Construct(&self->Base);
        self->Ring.Construct(RingBytes, null);
        self->Block = (byte*)EnbRetailHeap.AllocateMemory(BlockBytes);
    }

    /// <summary>008233E0.</summary>
    internal static void Destruct(EnbStreamConnection* self)
    {
        EnbRetailHeap.FreeMemory(self->Block);
        self->Ring.Destruct();
        self->Base.Vt = EnbConnection.BaseTable;
    }

    internal static void Fill(EnbConnectionVt* table)
    {
        EnbConnection.FillBase(table);
        table->SendEnvelope = &SendEnvelope;
        table->SendPacket = &SendPacket;
        table->Receive = &Receive;
        table->IsLost = &IsLost;
    }

    private static EnbStreamConnectionVt* TableOf(EnbStreamConnection* self) => (EnbStreamConnectionVt*)self->Base.Vt;

    /// <summary>00823570: the header, then the body. False when a write did not take all of it.</summary>
    private static bool SendEnvelope(EnbConnection* connection, EnbPacketEnvelope* envelope)
    {
        var self = (EnbStreamConnection*)connection;
        if (TableOf(self)->WriteRaw(self, (byte*)envelope, 4) != 4) return false;
        int body = envelope->Size - 4;
        return body == 0 || TableOf(self)->WriteRaw(self, envelope->Buffer.Data, body) == body;
    }

    /// <summary>008234D0: the envelope the packet makes, sent and freed.</summary>
    private static bool SendPacket(EnbConnection* connection, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        bool sent = SendEnvelope(connection, envelope);
        EnbPacketEnvelope.Delete(envelope);
        return sent;
    }

    /// <summary>008236D0: with more than 0x80 bytes free it reads at most 0x1000 from the line, then takes one frame. A frame that
    /// is not whole yet stays; one with a size below 4 ends the connection. The frame lies in a heap block of its size while
    /// its packet is made. One packet a call.</summary>
    private static EnbPacket* Receive(EnbConnection* connection)
    {
        var self = (EnbStreamConnection*)connection;
        if (self->Ring.Room > 0x80) Fill(self);
        int header;     // 00BE8EA0
        int got = self->Ring.Read((byte*)&header, 4);
        if (got != 4)
        {
            self->Ring.StepBack(got);
            return null;
        }
        int body = (short)header - 4;
        if (body < 0)
        {
            self->Base.Vt->Disconnect(connection);
            return null;
        }
        if (body > self->Ring.Used)
        {
            self->Ring.StepBack(4);
            return null;
        }
        byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)(short)header);
        *(int*)frame = header;
        if (self->Ring.Read(frame + 4, body) != body) EnbRetailReport.ReportAssertionFailure(0x00BA85F4, File, 0x450);
        EnbPacket* packet;
        try { packet = PacketFromFrame(frame); }
        finally { EnbRetailHeap.FreeMemory(frame); }
        if (packet != null) packet->Connection = self;
        return packet;
    }

    /// <summary>008238C0: not connected, and no whole frame behind what is still in the line. It reads on until there is one or the line gives nothing more. Not as in retail, which
    /// reads once, at most 0x1000 bytes: a frame longer than that would hide a 0xBA behind it, and the way out would show as a lost connection.</summary>
    private static bool IsLost(EnbConnection* connection)
    {
        var self = (EnbStreamConnection*)connection;
        if (self->Base.Vt->IsConnected(connection)) return false;
        while (true)
        {
            bool more = Fill(self);
            int header;
            int got = self->Ring.Read((byte*)&header, 4);
            int body = (short)header - 4;
            bool whole = got == 4 && body <= self->Ring.Used;
            self->Ring.StepBack(got);
            if (whole) return body < 0;
            if (!more) return true;
        }
    }

    // The same lines in 008236D0 and 008238C0. False when the line gave nothing.
    private static bool Fill(EnbStreamConnection* self)
    {
        int count = TableOf(self)->ReadRaw(self, self->Block, Math.Min(self->Ring.Room, BlockBytes));
        if (count > 0 && self->Ring.Write(self->Block, count) != count)
            EnbRetailReport.ReportAssertionFailure(0x00BA85C4, File, 0x472);
        return count > 0;
    }
}

/// <summary>TcpConnection (00828DE0, vtable 00B08838) over the host seam: its socket transport is an <see cref="EnbClientLine"/>, whose
/// other end is the proxy part or the link to the global server. What retail has besides it is not here: the connect request (+0x28), the key
/// exchange 00829180 and the two ciphers (+0x30 .. +0x23B) are in <see cref="EnbGlobalServerLink"/>, the name for the log (+0x23C) is nowhere.
/// CreateConnection (004189DF) makes this class unless the command line has -PROTOCOL UDP.</summary>
public unsafe struct EnbTcpConnection
{
    private const uint File = 0x00BA87EC;

    public EnbStreamConnection Base;
    /// <summary>+0x24: null after a disconnect.</summary>
    public EnbClientLine* Line;
    /// <summary>Not in the original client: <see cref="Connect"/> has said that it is known how it came out. In retail the connection comes about in Connect itself, so nobody sees it before.</summary>
    private byte _known;

    /// <summary>00B08838.</summary>
    public static readonly EnbStreamConnectionVt* Table = MakeTable();

    private static EnbStreamConnectionVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbStreamConnectionVt>(typeof(EnbTcpConnection));
        EnbStreamConnection.Fill(&table->Base);
        table->Base.ScalarDeletingDestructor = &Delete;
        table->Base.GetRemoteAddress = &GetRemoteAddress;
        table->Base.Connect = &Connect;
        table->Base.IsConnected = &IsConnected;
        table->Base.Disconnect = &Disconnect;
        table->WriteRaw = &WriteRaw;
        table->ReadRaw = &ReadRaw;
        return table;
    }

    /// <summary>AllocateMemory(0x248), then the constructor. The client's end of the line is the connection's from here on.</summary>
    public static EnbConnection* Create(EnbClientLine* line)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbTcpConnection>();
        EnbStreamConnection.Construct(&self->Base);
        self->Line = line;
        self->_known = line->Connects ? (byte)0 : (byte)1;
        self->Base.Base.Vt = &Table->Base;
        return &self->Base.Base;
    }

    /// <summary>00828DB0 (00828EC0).</summary>
    private static void* Delete(EnbConnection* connection, byte flags)
    {
        connection->Vt = &Table->Base;
        Disconnect(connection);
        EnbStreamConnection.Destruct((EnbStreamConnection*)connection);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(connection);
        return connection;
    }

    /// <summary>008299D0.</summary>
    private static uint GetRemoteAddress(EnbConnection* connection)
    {
        var line = ((EnbTcpConnection*)connection)->Line;
        return line != null ? line->PeerAddress : 0;
    }

    /// <summary>00828F90 / 008290A0: true once it is known how it came out, with the key exchange behind it. A line to the proxy part is there from the start. It never waits.</summary>
    private static bool Connect(EnbConnection* connection, bool wait)
    {
        var self = (EnbTcpConnection*)connection;
        if (self->Line != null && self->Line->Connects) return false; // one that failed and was read before it was asked has no line any more
        self->_known = 1;
        return true;
    }

    /// <summary>00829930.</summary>
    private static bool IsConnected(EnbConnection* connection)
    {
        var self = (EnbTcpConnection*)connection;
        return self->Line != null && self->_known != 0 && self->Line->IsOpen;
    }

    /// <summary>00829960.</summary>
    private static bool Disconnect(EnbConnection* connection)
    {
        var self = (EnbTcpConnection*)connection;
        if (self->Line != null)
        {
            EnbClientLine.Release(self->Line);
            self->Line = null;
        }
        return true;
    }

    /// <summary>00829A30. Retail writes from a copy, which its cipher changes.</summary>
    private static int WriteRaw(EnbStreamConnection* connection, byte* source, int count)
    {
        if (source == null) EnbRetailReport.ReportAssertionFailure(0x00B734E0, File, 0x1B8);
        var line = ((EnbTcpConnection*)connection)->Line;
        return line == null ? -1 : line->Write(source, count);
    }

    /// <summary>00829BC0: a line that is closed and empty is let go of (vt+0x1C).</summary>
    private static int ReadRaw(EnbStreamConnection* connection, byte* target, int count)
    {
        if (target == null) EnbRetailReport.ReportAssertionFailure(0x00B734E0, File, 0x206);
        var line = ((EnbTcpConnection*)connection)->Line;
        if (line == null) return -1;
        int got = line->Read(target, count);
        if (got != 0) return got == -1 ? 0 : got;
        connection->Base.Vt->Disconnect(&connection->Base);
        return -1;
    }
}
