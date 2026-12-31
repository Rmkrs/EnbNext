using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>The slots of every connection class, in retail's order (ConnectionBaseVTable 00B0850C).</summary>
public unsafe struct EnbConnectionVt
{
    /// <summary>+0x00: the scalar deleting destructor.</summary>
    public delegate*<EnbConnection*, byte, void*> ScalarDeletingDestructor;
    /// <summary>+0x04: sends an envelope, which stays the caller's.</summary>
    public delegate*<EnbConnection*, EnbPacketEnvelope*, bool> SendEnvelope;
    /// <summary>+0x08: sends a packet object, which stays the caller's.</summary>
    public delegate*<EnbConnection*, EnbPacket*, bool> SendPacket;
    /// <summary>+0x0C: the next packet, which is the caller's now, or null.</summary>
    public delegate*<EnbConnection*, EnbPacket*> Receive;
    /// <summary>+0x10.</summary>
    public delegate*<EnbConnection*, uint> GetRemoteAddress;
    /// <summary>+0x14: connects; with true it waits for it.</summary>
    public delegate*<EnbConnection*, bool, bool> Connect;
    /// <summary>+0x18.</summary>
    public delegate*<EnbConnection*, bool> IsConnected;
    /// <summary>+0x1C.</summary>
    public delegate*<EnbConnection*, bool> Disconnect;
    /// <summary>+0x20: closed, and no whole frame left to read.</summary>
    public delegate*<EnbConnection*, bool> IsLost;
    /// <summary>+0x24.</summary>
    public delegate*<EnbConnection*, bool, void> SetOption;
    /// <summary>+0x28.</summary>
    public delegate*<EnbConnection*, bool> GetOption;
    /// <summary>+0x2C: sent and received bytes a second, and five values that only the UDP connection has.</summary>
    public delegate*<EnbConnection*, float*, float*, void*, void*, void*, void*, void*, bool> GetStatistics;
    /// <summary>+0x30: false in every class on the client's path.</summary>
    public delegate*<EnbConnection*, void*, void*, bool> Slot30;
}

/// <summary>A connection of the client (Common/connect, 8 bytes), on the retail heap; the derived classes start with it.</summary>
public unsafe struct EnbConnection
{
    /// <summary>+0x00.</summary>
    public EnbConnectionVt* Vt;
    /// <summary>+0x04: 1 after the constructor.</summary>
    public bool Option;

    /// <summary>00B0850C. Its three send and receive slots are pure virtual (009CCD10 answers 0).</summary>
    public static readonly EnbConnectionVt* BaseTable = MakeBaseTable();
    /// <summary>00B02D3C: the connection that does nothing.</summary>
    public static readonly EnbConnectionVt* NothingTable = MakeNothingTable();

    private static EnbConnectionVt* MakeBaseTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbConnectionVt>(typeof(EnbConnection));
        FillBase(table);
        return table;
    }

    private static EnbConnectionVt* MakeNothingTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbConnectionVt>(typeof(EnbConnection));
        FillBase(table);
        table->SendEnvelope = &NothingSendEnvelope;
        table->SendPacket = &NothingSendPacket;
        return table;
    }

    /// <summary>The base's functions, for a derived table to write its own over.</summary>
    internal static void FillBase(EnbConnectionVt* table)
    {
        table->ScalarDeletingDestructor = &DeleteBase;
        table->SendEnvelope = &PureSendEnvelope;
        table->SendPacket = &PureSendPacket;
        table->Receive = &NoPacket;
        table->GetRemoteAddress = &NoAddress;
        table->Connect = &ConnectBase;
        table->IsConnected = &True;
        table->Disconnect = &True;
        table->IsLost = &False;
        table->SetOption = &SetOptionBase;
        table->GetOption = &GetOptionBase;
        table->GetStatistics = &NoStatistics;
        table->Slot30 = &NoSlot30;
    }

    /// <summary>00820F90.</summary>
    public static void Construct(EnbConnection* self)
    {
        self->Vt = BaseTable;
        self->Option = true;
    }

    /// <summary>The connection 00742B60 puts in the place of a lost one: AllocateMemory(8), 00820F90, then 00B02D3C. It takes
    /// every packet and never has one.</summary>
    public static EnbConnection* CreateNothing()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbConnection>();
        Construct(self);
        self->Vt = NothingTable;
        return self;
    }

    /// <summary>delete connection: vt+0(1); nothing for null.</summary>
    public static void Delete(EnbConnection* self)
    {
        if (self != null) self->Vt->ScalarDeletingDestructor(self, 1);
    }

    /// <summary>00820FB0, and 00726C10 for the one that does nothing.</summary>
    private static void* DeleteBase(EnbConnection* self, byte flags)
    {
        self->Vt = BaseTable;
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static bool PureSendEnvelope(EnbConnection* self, EnbPacketEnvelope* envelope) => false;        // 009CCD10
    private static bool PureSendPacket(EnbConnection* self, EnbPacket* packet) => false;                    // 009CCD10
    private static EnbPacket* NoPacket(EnbConnection* self) => null;                                        // 009CCD10, 00823300
    private static bool NothingSendEnvelope(EnbConnection* self, EnbPacketEnvelope* envelope) => true;      // 008232E0
    private static bool NothingSendPacket(EnbConnection* self, EnbPacket* packet) => true;                  // 008232C0
    private static uint NoAddress(EnbConnection* self) => 0;                                                // 00726AF0
    private static bool ConnectBase(EnbConnection* self, bool wait) => true;                                // 00726B10
    private static bool True(EnbConnection* self) => true;                                                  // 00726B30, 00726B50
    private static bool False(EnbConnection* self) => false;                                                // 00726B70
    private static void SetOptionBase(EnbConnection* self, bool value) => self->Option = value;             // 00726B90
    private static bool GetOptionBase(EnbConnection* self) => self->Option;                                 // 00726BB0
    private static bool NoStatistics(EnbConnection* self, float* sent, float* received, void* c, void* d, void* e, void* f, void* g) => false;  // 00726BD0
    private static bool NoSlot30(EnbConnection* self, void* a, void* b) => false;                           // 00726BF0
}

/// <summary>A connection around another (Common/connect.h, 00B08590, 0xC bytes): every call goes on to the inner one, which it owns.
/// Without an inner one the answers are those of a connection that is gone; the two sends do not test for it.</summary>
public unsafe struct EnbConnectionWrapper
{
    public EnbConnection Base;
    /// <summary>+0x08.</summary>
    public EnbConnection* Inner;

    /// <summary>00B08590.</summary>
    public static readonly EnbConnectionVt* Table = MakeTable();

    private static EnbConnectionVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbConnectionVt>(typeof(EnbConnectionWrapper));
        Fill(table);
        return table;
    }

    internal static void Fill(EnbConnectionVt* table)
    {
        table->ScalarDeletingDestructor = &Delete;
        table->SendEnvelope = &SendEnvelope;
        table->SendPacket = &SendPacket;
        table->Receive = &Receive;
        table->GetRemoteAddress = &GetRemoteAddress;
        table->Connect = &Connect;
        table->IsConnected = &IsConnected;
        table->Disconnect = &Disconnect;
        table->IsLost = &IsLost;
        table->SetOption = &SetOption;
        table->GetOption = &GetOption;
        table->GetStatistics = &GetStatistics;
        table->Slot30 = &Slot30;
    }

    /// <summary>The constructor, inlined in 00821C30 and 00824A90: a null inner connection is reported and kept.</summary>
    internal static void Construct(EnbConnectionWrapper* self, EnbConnection* inner)
    {
        EnbConnection.Construct(&self->Base);
        self->Base.Vt = Table;
        if (inner == null) EnbRetailReport.ReportAssertionFailure(0x00BA8460, 0x00BA8470, 0x4A);
        self->Inner = inner;
    }

    /// <summary>00821E70: deletes the inner connection.</summary>
    internal static void Destruct(EnbConnectionWrapper* self)
    {
        self->Base.Vt = Table;
        EnbConnection.Delete(self->Inner);
        self->Inner = null;
        self->Base.Vt = EnbConnection.BaseTable;
    }

    private static EnbConnection* InnerOf(EnbConnection* self) => ((EnbConnectionWrapper*)self)->Inner;

    /// <summary>00821E40.</summary>
    private static void* Delete(EnbConnection* self, byte flags)
    {
        Destruct((EnbConnectionWrapper*)self);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>00821CD0.</summary>
    private static bool SendEnvelope(EnbConnection* self, EnbPacketEnvelope* envelope)
        => InnerOf(self)->Vt->SendEnvelope(InnerOf(self), envelope);

    /// <summary>00821CF0.</summary>
    private static bool SendPacket(EnbConnection* self, EnbPacket* packet)
        => InnerOf(self)->Vt->SendPacket(InnerOf(self), packet);

    /// <summary>00821BB0: the packet's connection becomes this one.</summary>
    internal static EnbPacket* Receive(EnbConnection* self)
    {
        var inner = InnerOf(self);
        if (inner == null) return null;
        var packet = inner->Vt->Receive(inner);
        if (packet != null) packet->Connection = self;
        return packet;
    }

    /// <summary>00821D10.</summary>
    private static uint GetRemoteAddress(EnbConnection* self)
        => InnerOf(self) != null ? InnerOf(self)->Vt->GetRemoteAddress(InnerOf(self)) : 0;

    /// <summary>00821D80.</summary>
    private static bool Connect(EnbConnection* self, bool wait)
        => InnerOf(self) != null && InnerOf(self)->Vt->Connect(InnerOf(self), wait);

    /// <summary>00821DB0.</summary>
    private static bool IsConnected(EnbConnection* self)
        => InnerOf(self) != null && InnerOf(self)->Vt->IsConnected(InnerOf(self));

    /// <summary>00821DD0.</summary>
    private static bool Disconnect(EnbConnection* self)
        => InnerOf(self) == null || InnerOf(self)->Vt->Disconnect(InnerOf(self));

    /// <summary>00821DF0.</summary>
    private static bool IsLost(EnbConnection* self)
        => InnerOf(self) == null || InnerOf(self)->Vt->IsLost(InnerOf(self));

    /// <summary>00821D30: the inner one's flag, not its own.</summary>
    private static void SetOption(EnbConnection* self, bool value)
    {
        if (InnerOf(self) != null) InnerOf(self)->Vt->SetOption(InnerOf(self), value);
    }

    /// <summary>00821D60.</summary>
    private static bool GetOption(EnbConnection* self)
        => InnerOf(self) != null && InnerOf(self)->Vt->GetOption(InnerOf(self));

    /// <summary>00821BE0.</summary>
    internal static bool GetStatistics(EnbConnection* self, float* sent, float* received, void* c, void* d, void* e, void* f, void* g)
        => InnerOf(self) != null && InnerOf(self)->Vt->GetStatistics(InnerOf(self), sent, received, c, d, e, f, g);

    /// <summary>00821E10.</summary>
    private static bool Slot30(EnbConnection* self, void* a, void* b)
        => InnerOf(self) != null && InnerOf(self)->Vt->Slot30(InnerOf(self), a, b);
}

/// <summary>The slots of the packet cache: the connection's, and the look at the next packet.</summary>
public unsafe struct EnbPacketCacheConnectionVt
{
    public EnbConnectionVt Base;
    /// <summary>+0x34.</summary>
    public delegate*<EnbPacketCacheConnection*, EnbPacket*> Peek;
}

/// <summary>The connection at sclient +0x1124 (00821C30, vtable 00B0854C, 0x10 bytes): it keeps the next packet until it is
/// taken, so a packet whose handler is not ready is there again in the next frame.</summary>
public unsafe struct EnbPacketCacheConnection
{
    public EnbConnectionWrapper Base;
    /// <summary>+0x0C.</summary>
    public EnbPacket* Next;

    /// <summary>00B0854C.</summary>
    public static readonly EnbPacketCacheConnectionVt* Table = MakeTable();

    private static EnbPacketCacheConnectionVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketCacheConnectionVt>(typeof(EnbPacketCacheConnection));
        EnbConnectionWrapper.Fill(&table->Base);
        table->Base.ScalarDeletingDestructor = &Delete;
        table->Base.Receive = &Receive;
        table->Base.IsLost = &IsLost;
        table->Peek = &Peek;
        return table;
    }

    /// <summary>AllocateMemory(0x10), then 00821C30.</summary>
    public static EnbPacketCacheConnection* Create(EnbConnection* inner)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbPacketCacheConnection>();
        EnbConnectionWrapper.Construct(&self->Base, inner);
        self->Next = null;
        self->Base.Base.Vt = &Table->Base;
        return self;
    }

    /// <summary>00821EF0 (00821F20): the packet it still holds, then the inner connection.</summary>
    private static void* Delete(EnbConnection* connection, byte flags)
    {
        var self = (EnbPacketCacheConnection*)connection;
        self->Base.Base.Vt = &Table->Base;
        if (self->Next != null)
        {
            EnbPacket.Delete(self->Next);
            self->Next = null;
        }
        EnbConnectionWrapper.Destruct(&self->Base);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>00821FB0: the next packet, which stays here; asks the inner connection when it has none.</summary>
    private static EnbPacket* Peek(EnbPacketCacheConnection* self)
    {
        if (self->Next == null) self->Next = EnbConnectionWrapper.Receive(&self->Base.Base);
        return self->Next;
    }

    /// <summary>00821FF0: the next packet, which leaves.</summary>
    private static EnbPacket* Receive(EnbConnection* connection)
    {
        var self = (EnbPacketCacheConnection*)connection;
        var packet = ((EnbPacketCacheConnectionVt*)connection->Vt)->Peek(self);
        if (packet == null) return null;
        if (self->Next == null) EnbRetailReport.ReportAssertionFailure(0x00BA849C, 0x00BA83C0, 0x1D6);
        self->Next = null;
        return packet;
    }

    /// <summary>00822040: not while it holds a packet.</summary>
    private static bool IsLost(EnbConnection* connection)
    {
        if (((EnbPacketCacheConnection*)connection)->Next != null) return false;
        var inner = ((EnbConnectionWrapper*)connection)->Inner;
        return inner == null || inner->Vt->IsLost(inner);
    }
}

/// <summary>The connection that counts bytes (00824A90, vtable 00B08754, 0x34 bytes): for each direction the bytes of this second and a ring of the
/// last four.</summary>
public unsafe struct EnbTrafficMeterConnection
{
    /// <summary>One direction: in retail the bytes and the time stand before the average object (Common/average).</summary>
    public struct Meter
    {
        /// <summary>+0x0C / +0x20: the bytes since <see cref="Second"/>.</summary>
        public int Bytes;
        /// <summary>+0x10 / +0x24: when this second began.</summary>
        public uint Second;
        /// <summary>+0x14 / +0x28: 4 samples in 0x10 heap bytes.</summary>
        public int* Samples;
        /// <summary>+0x18 / +0x2C.</summary>
        public int Count;
        /// <summary>+0x1C / +0x30.</summary>
        public int Index;

        internal void Construct()
        {
            Count = 4;
            Index = 0;
            Samples = (int*)EnbRetailHeap.AllocateMemory(0x10);
            for (int i = 0; i < Count; i++) Samples[i] = 0;
        }

        /// <summary>The loop of 00824CF0, 00824D90, 00824E20 and 00824F50: closes every second that is more than 1000 ms back.
        /// Not as in retail: it compares <see cref="Second"/> with the time less 1000. In the first second after the timer's origin, and again in
        /// one second of every 49.7 days, that wraps to just below 2^32, and the loop goes round the whole range until one of its steps of
        /// 1000 stops between the limit and 2^32. In the last 8 ms of that second there may be no such step (1000 and 2^32 are both
        /// multiples of 8), and the client stands still for good. Here the difference is compared, with its sign, so that a time before
        /// <see cref="Second"/> closes nothing; at every other time that is the same.</summary>
        internal void Advance()
        {
            uint now = EnbTimerOrigin.GetMilliseconds();
            while ((int)(now - Second) > 1000)
            {
                Samples[Index] = Bytes;
                Index = (Index + 1) % Count;
                Second += 1000;
                Bytes = 0;
            }
        }

        internal readonly float Mean()
        {
            int sum = 0;
            for (int i = 0; i < Count; i++) sum += Samples[i];
            return sum / Count;     // a whole number: IDIV, then FILD
        }
    }

    public EnbConnectionWrapper Base;
    /// <summary>+0x0C .. +0x1C.</summary>
    public Meter Received;
    /// <summary>+0x20 .. +0x30.</summary>
    public Meter Sent;

    /// <summary>00B08754.</summary>
    public static readonly EnbConnectionVt* Table = MakeTable();

    private static EnbConnectionVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbConnectionVt>(typeof(EnbTrafficMeterConnection));
        EnbConnectionWrapper.Fill(table);
        table->ScalarDeletingDestructor = &Delete;
        table->SendEnvelope = &SendEnvelope;
        table->SendPacket = &SendPacket;
        table->Receive = &Receive;
        table->GetStatistics = &GetStatistics;
        return table;
    }

    /// <summary>AllocateMemory(0x34), then 00824A90.</summary>
    public static EnbTrafficMeterConnection* Create(EnbConnection* inner)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbTrafficMeterConnection>();
        EnbConnectionWrapper.Construct(&self->Base, inner);
        self->Received.Construct();
        self->Sent.Construct();
        self->Base.Base.Vt = Table;
        uint now = EnbTimerOrigin.GetMilliseconds();
        self->Received.Second = now;
        self->Received.Bytes = 0;
        self->Sent.Second = now;
        self->Sent.Bytes = 0;
        return self;
    }

    /// <summary>00824C00 (00824C50).</summary>
    private static void* Delete(EnbConnection* connection, byte flags)
    {
        var self = (EnbTrafficMeterConnection*)connection;
        EnbRetailHeap.FreeMemory(self->Sent.Samples);
        EnbRetailHeap.FreeMemory(self->Received.Samples);
        EnbConnectionWrapper.Destruct(&self->Base);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>00824CF0.</summary>
    private static bool SendEnvelope(EnbConnection* connection, EnbPacketEnvelope* envelope)
    {
        var self = (EnbTrafficMeterConnection*)connection;
        int bytes = envelope->Size;
        self->Sent.Advance();
        self->Sent.Bytes += bytes;
        return self->Base.Inner->Vt->SendEnvelope(self->Base.Inner, envelope);
    }

    /// <summary>00824D90.</summary>
    private static bool SendPacket(EnbConnection* connection, EnbPacket* packet)
    {
        var self = (EnbTrafficMeterConnection*)connection;
        int bytes = packet->Vt->GetBodySize(packet) + 4;
        self->Sent.Advance();
        self->Sent.Bytes += bytes;
        return self->Base.Inner->Vt->SendPacket(self->Base.Inner, packet);
    }

    /// <summary>00824E20: the size is what the packet object says of itself (vt+0xC), not what the frame had.</summary>
    private static EnbPacket* Receive(EnbConnection* connection)
    {
        var self = (EnbTrafficMeterConnection*)connection;
        var packet = EnbConnectionWrapper.Receive(connection);
        if (packet == null) return null;
        int bytes = packet->Vt->GetBodySize(packet) + 4;
        self->Received.Advance();
        self->Received.Bytes += bytes;
        return packet;
    }

    /// <summary>00824F50: the inner connection's numbers when it has them, else the two means; the other five stay.</summary>
    private static bool GetStatistics(EnbConnection* connection, float* sent, float* received, void* c, void* d, void* e, void* f, void* g)
    {
        if (EnbConnectionWrapper.GetStatistics(connection, sent, received, c, d, e, f, g)) return true;
        var self = (EnbTrafficMeterConnection*)connection;
        self->Sent.Advance();
        self->Received.Advance();
        *sent = self->Sent.Mean();
        *received = self->Received.Mean();
        return true;
    }
}
