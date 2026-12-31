using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The packet base class of client.exe (vtable 00AEDE88): what its constructor does and the functions a class keeps when it
/// has none of its own. The first five say, by a report, that a class forgot one.
/// <para>A class the client only receives leaves three things out here. vt+4 (the envelope): its only callers are the send slots of the
/// connections (008234D0, UdpConnection's 0082DA20), and nothing sends a received packet. vt+0x10 (the text): a received packet
/// reaches it only in the wrapper 008250B0 that CreateConnection 00821450 puts around the connection for the command line switch
/// -PACKET_STATS (00BA8404), which is not ported; the named wrapper with a log is made for its fourth argument, and both callers
/// (0082130C, 0082142D) pass 0. vt+0x18 to vt+0x24: among the connections only 0082DA20 reads them.</para></summary>
public static unsafe class EnbPacketBase
{
    private const uint ItemFile = 0x00B77DF4, PacketFile = 0x00BB2E60, False = 0x00B6E944;

    // 00BF4128. Packets are made on the client's thread only.
    private static uint s_nextId;

    /// <summary>00AEDE88.</summary>
    public static readonly EnbPacketVt* Table = MakeTable();

    private static EnbPacketVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketVt>(typeof(EnbPacketBase));
        FillTable(table);
        return table;
    }

    /// <summary>Puts the base's functions into the table of a class; the class then writes its own over them.</summary>
    public static void FillTable(EnbPacketVt* table)
    {
        table->ScalarDeletingDestructor = &Delete;
        table->MakeEnvelope = &MakeEnvelope;
        table->ProcessPacket = &ProcessPacket;
        table->GetBodySize = &GetBodySize;
        table->FormatText = &FormatText;
        table->Slot14 = &Slot14;
        table->Slot18 = &Slot18;
        table->Slot1C = &Slot1C;
        table->Slot20 = &Slot20;
        table->Slot24 = &Slot24;
    }

    /// <summary>The table of a class that has its own Process_Packet and body size, and its own destructor when it holds a block.</summary>
    public static EnbPacketVt* MakeTable(Type owner, delegate*<EnbPacket*, object, bool> process, delegate*<EnbPacket*, int> bodySize,
        delegate*<EnbPacket*, byte, void*> delete = null)
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketVt>(owner);
        FillTable(table);
        table->ProcessPacket = process;
        table->GetBodySize = bodySize;
        if (delete != null) table->ScalarDeletingDestructor = delete;
        return table;
    }

    /// <summary>The start of every class's constructor behind AllocateMemory: the base, then the class's table. The fields are 0, and so is every one that
    /// the frame has no bytes for; retail has there what the heap block held before (what is not in the frame is not said, never old memory).
    /// <typeparamref name="T"/> starts with its <see cref="EnbPacket"/>.</summary>
    public static T* Create<T>(EnbPacketVt* table) where T : unmanaged
    {
        var self = EnbRetailHeap.AllocateMemory<T>();
        new Span<byte>(self, sizeof(T)).Clear();
        Construct((EnbPacket*)self);
        ((EnbPacket*)self)->Vt = table;
        return self;
    }

    /// <summary>The constructor, inlined in every class (0086F070 is one): no connection, the next id, the base's table. The class
    /// writes its own table after it.</summary>
    public static void Construct(EnbPacket* self)
    {
        self->Connection = null;
        self->Id = s_nextId++;
        self->Vt = Table;
    }

    /// <summary>0052B350: the base's table again, then the block when bit 0 is set. A class without a destructor of its own has
    /// this one.</summary>
    public static void* Delete(EnbPacket* self, byte flags)
    {
        self->Vt = Table;
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>0052B210.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* self)
    {
        EnbRetailReport.ReportAssertionFailure(False, ItemFile, 0x1E3);
        return null;
    }

    /// <summary>0052B240.</summary>
    private static bool ProcessPacket(EnbPacket* self, object client)
    {
        EnbRetailReport.ReportAssertionFailure(False, ItemFile, 0x1EA);
        return false;
    }

    /// <summary>0052B270.</summary>
    private static int GetBodySize(EnbPacket* self)
    {
        EnbRetailReport.ReportAssertionFailure(False, ItemFile, 0x1F0);
        return 0;
    }

    /// <summary>0052B2A0.</summary>
    private static int FormatText(EnbPacket* self, byte* text, int room)
    {
        EnbRetailReport.ReportAssertionFailure(False, ItemFile, 0x1F6);
        return 0;
    }

    /// <summary>0086F010.</summary>
    private static int Slot14(EnbPacket* self)
    {
        EnbRetailReport.ReportAssertionFailure(False, PacketFile, 0x540);
        return 0;
    }

    /// <summary>0052B2D0.</summary>
    private static int Slot18(EnbPacket* self) => -1;

    /// <summary>0052B2F0.</summary>
    private static int Slot1C(EnbPacket* self) => 0;

    /// <summary>0052B310.</summary>
    private static bool Slot20(EnbPacket* self) => true;

    /// <summary>0052B330.</summary>
    private static bool Slot24(EnbPacket* self) => false;
}
