using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// Packets the client makes on its stack and sends. The connection asks vt+4 for the envelope; the packet stays the sender's. Their
// Process_Packet is a client stub, which nothing calls for a packet that was not received.

/// <summary>0x44 Request_Time (constructor 008AAD50, table 00B0BFB8): the client's time, taken when the envelope is made.</summary>
public unsafe struct EnbRequestTimePacket
{
    public EnbPacket Base;
    public uint Time;                   // +0x0C
    public int Slot1C;                  // +0x10: what vt+0x1C answers; 0

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbRequestTimePacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbRequestTimePacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
        self->Slot1C = 0;
        self->Time = 0;
    }

    /// <summary>008AAE70.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbRequestTimePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x44);
        self->Time = EnbTimerOrigin.GetMilliseconds();
        EnbPacketWriter.Bytes(to, &self->Time, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008AAF40
}

/// <summary>0x06 Start_Ack (constructor 008A6840, table 00B0BC30): the id the start packet brought.</summary>
public unsafe struct EnbStartAckPacket
{
    public EnbPacket Base;
    public int PlayerId;                // +0x0C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbStartAckPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbStartAckPacket* self, int playerId)
    {
        EnbPacketBase.Construct(&self->Base);
        self->PlayerId = playerId;
        self->Base.Vt = Table;
    }

    /// <summary>008A6940.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0x06);
        EnbPacketWriter.Bytes(to, &((EnbStartAckPacket*)packet)->PlayerId, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008A6A00
}

/// <summary>0x1A Debug (constructor 008802C0, table 00B0A1D0): three numbers. The client tells with it which object is the player's.</summary>
public unsafe struct EnbDebugPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C
    public int Field10;                 // +0x10
    public int Field14;                 // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbDebugPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbDebugPacket* self, uint field0C, int field10, int field14)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Field0C = field0C;
        self->Field10 = field10;
        self->Field14 = field14;
        self->Base.Vt = Table;
    }

    /// <summary>00880400.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbDebugPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x1A);
        EnbPacketWriter.Bytes(to, &self->Field0C, 4);
        EnbPacketWriter.Bytes(to, &self->Field10, 4);
        EnbPacketWriter.Bytes(to, &self->Field14, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 12;     // 008804E0
}

/// <summary>0x98 GalaxyMap2 (constructor 00871220, destructor 00871180, table 00B09960 over 0x97's): what the client has of the galaxy, or whether it shows all of it.</summary>
public unsafe struct EnbGalaxyMapSentPacket
{
    public EnbPacket Base;
    public int Type;                    // +0x0C: 0 what it has, 1 what it shows
    public byte* Data;                  // +0x10
    public int DataSize;                // +0x14
    public int Channel;                 // +0x18
    public byte ShowsAll;               // +0x1C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGalaxyMapSentPacket), &MakeEnvelope, &BodySize);

    /// <summary>The bytes of the buffer are copied, from its start.</summary>
    public static void Construct(EnbGalaxyMapSentPacket* self, int type, EnbByteBuffer* body, int channel, bool showsAll)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Type = type;
        self->DataSize = body->Length;
        self->Channel = channel;
        self->Data = (byte*)EnbRetailHeap.AllocateMemory((uint)body->Length);
        new ReadOnlySpan<byte>(body->Data, body->Length).CopyTo(new Span<byte>(self->Data, body->Length));
        self->ShowsAll = showsAll ? (byte)1 : (byte)0;
        self->Base.Vt = Table;
    }

    /// <summary>00871180: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbGalaxyMapSentPacket* self)
    {
        EnbRetailHeap.FreeMemory(self->Data);
        self->Data = null;
    }

    /// <summary>00871460 over 008710A0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGalaxyMapSentPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x98);
        EnbPacketWriter.Bytes(to, &self->Type, 4);
        EnbPacketWriter.Bytes(to, &self->DataSize, 4);
        EnbPacketWriter.Bytes(to, self->Data, self->DataSize);
        EnbPacketWriter.Bytes(to, &self->Channel, 4);
        EnbPacketWriter.Bytes(to, &self->ShowsAll, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => ((EnbGalaxyMapSentPacket*)self)->DataSize + 0xD; // 008714A0
}

/// <summary>The table of a class that is only sent.</summary>
internal static unsafe class EnbSentPacket
{
    public static EnbPacketVt* MakeTable(Type owner, delegate*<EnbPacket*, EnbPacketEnvelope*> makeEnvelope, delegate*<EnbPacket*, int> bodySize)
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketVt>(owner);
        EnbPacketBase.FillTable(table);
        table->MakeEnvelope = makeEnvelope;
        table->GetBodySize = bodySize;
        return table;
    }
}
