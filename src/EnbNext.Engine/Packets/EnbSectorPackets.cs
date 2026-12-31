using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The ranges and the times of a sector, the redirect to another server and the handoff to another sector: 0x2A, 0x2B, 0x34, 0x36, 0x3A, 0x3C. The names of
// the fields are those of retail's log texts (vt+0x10). A field the frame has no bytes for is 0 (retail: what the heap block had), except where a comment
// says what the constructor puts there.

/// <summary>0x2A Set ZBand (constructor 008A42F0, table 00B0B9B8).</summary>
public unsafe struct EnbSetZBandPacket
{
    public EnbPacket Base;
    public float Min;                   // +0x0C
    public float Max;                   // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetZBandPacket), &EnbSectorProcess.ZBand, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetZBandPacket>(Table);
        EnbPacketReader.Bytes(from, &self->Min, 4);
        EnbPacketReader.Bytes(from, &self->Max, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008A4460
}

/// <summary>0x2B Set BBox (constructor 008A4580, table 00B0B9E8): two corners, each read as one piece.</summary>
public unsafe struct EnbSetBBoxPacket
{
    public EnbPacket Base;
    public float XMin, YMin;            // +0x0C, +0x10
    public float XMax, YMax;            // +0x14, +0x18

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetBBoxPacket), &EnbSectorProcess.BBox, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetBBoxPacket>(Table);
        EnbPacketReader.Bytes(from, &self->XMin, 8);
        EnbPacketReader.Bytes(from, &self->XMax, 8);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x10;   // 008A46F0
}

/// <summary>0x34 Set Client Time (constructor 008AB060, table 00B0BFE8): the server's answer to the client's time, stamped when it is read.</summary>
public unsafe struct EnbSetClientTimePacket
{
    public EnbPacket Base;
    public uint ClientSent;             // +0x0C
    public uint ServerReceived;         // +0x10
    public uint ServerSent;             // +0x14
    public uint ClientReceived;         // +0x18: not from the frame, the time now

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetClientTimePacket), &EnbSectorProcess.ClientTime, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetClientTimePacket>(Table);
        EnbPacketReader.Bytes(from, &self->ClientSent, 4);
        EnbPacketReader.Bytes(from, &self->ServerReceived, 4);
        EnbPacketReader.Bytes(from, &self->ServerSent, 4);
        self->ClientReceived = EnbTimerOrigin.GetMilliseconds();
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 008AB200
}

/// <summary>0x36 Client Redirect (constructor 008A1590, table 00B0B6B4). Its base class is that of 0x3B, whose constructor 008A61E0 reads the
/// fields; the client never gets a 0x3B itself.</summary>
public unsafe struct EnbClientRedirectPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C
    public uint Ip;                     // +0x10: as it came, in network order
    public ushort Port;                 // +0x14: the same

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbClientRedirectPacket), &EnbSectorProcess.Redirect, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbClientRedirectPacket>(Table);
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &self->Ip, 4);
        EnbPacketReader.Bytes(from, &self->Port, 2);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xA;    // 008A63A0
}

/// <summary>What the client shows a sector server to join it (0x48 bytes, table 00B0C608, constructor 008C15F0): 0x3A brings the next one.
/// Its functions ask the buffer for its position in two places (004AB280) and do nothing with it.</summary>
public unsafe struct EnbSectorJoinData
{
    public const int WireSize = 0x40;   // 008C1B30 (table +8)

    public EnbPacketPartVt* Vt;
    public uint Field04;                // +0x04
    public uint Field08;                // +0x08
    public uint Field0C;                // +0x0C
    public ulong Id;                    // +0x10
    public uint Sector;                 // +0x18
    public fixed uint Fields1C[5];      // +0x1C to +0x2F
    public fixed uint Ticket[5];        // +0x30: 0x14 bytes, as they came
    public bool NoTicket;               // +0x44: all of them are 0 (false in the constructor)

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbSectorJoinData));
        table->Write = &Write;
        table->Read = &Read;
        table->Size = &Size;
        return table;
    }

    /// <summary>008C15F0. (The destructor 008C16D0 frees nothing.)</summary>
    public static void Construct(EnbSectorJoinData* self, uint first)
    {
        *self = default;
        self->Field04 = first;
        self->Vt = Table;
    }

    /// <summary>008C1780 (table +0): as it is read.</summary>
    private static void Write(void* part, EnbByteBuffer* to)
    {
        var self = (EnbSectorJoinData*)part;
        Turned(to, self->Field04);
        Turned(to, self->Field08);
        Turned(to, self->Field0C);
        ulong id = BitOperations.RotateLeft(self->Id, 32);      // 008B4510, as EnbPacketWriter.Network64
        to->Append(&id, 8);
        Turned(to, self->Sector);
        for (int i = 0; i < 5; i++) Turned(to, self->Fields1C[i]);
        to->Append(self->Ticket, 0x14);
    }

    private static void Turned(EnbByteBuffer* to, uint value)
    {
        value = BinaryPrimitives.ReverseEndianness(value);
        to->Append(&value, 4);
    }

    private static int Size(void* part) => WireSize;

    /// <summary>008C1960 (table +4). The first and the third number go through one local, retail's argument: it holds the buffer's address
    /// before the first, and the first number as it came before the third.</summary>
    private static void Read(void* part, EnbByteBuffer* from)
    {
        var self = (EnbSectorJoinData*)part;
        uint local = (uint)(nuint)from;
        from->Read(&local, 4);
        self->Field04 = BinaryPrimitives.ReverseEndianness(local);
        Turned(from, &self->Field08);
        from->Read(&local, 4);
        self->Field0C = BinaryPrimitives.ReverseEndianness(local);
        from->Read(&self->Id, 8);
        self->Id = BitOperations.RotateLeft(self->Id, 32);      // 008B4560, as EnbPacketReader.Network64
        Turned(from, &self->Sector);
        for (int i = 0; i < 5; i++) Turned(from, &self->Fields1C[i]);
        from->Read(self->Ticket, 0x14);
        self->NoTicket = (self->Ticket[0] | self->Ticket[1] | self->Ticket[2] | self->Ticket[3] | self->Ticket[4]) == 0;
    }

    private static void Turned(EnbByteBuffer* from, uint* target)
    {
        from->Read(target, 4);
        *target = BinaryPrimitives.ReverseEndianness(*target);
    }
}

/// <summary>0x3A Server Handoff (constructor 008946B0, table 00B0ADD4): what the next sector's server wants to see, and four names.</summary>
public unsafe struct EnbServerHandoffPacket
{
    public EnbPacket Base;
    public EnbSectorJoinData Join;      // +0x10 (+0x0C is never set)
    public EnbHeapString SourceSector;  // +0x58
    public EnbHeapString SourceSystem;  // +0x68
    public EnbHeapString DestSector;    // +0x78
    public EnbHeapString DestSystem;    // +0x88

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbServerHandoffPacket), &EnbSectorProcess.Handoff, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbServerHandoffPacket>(Table);
        EnbSectorJoinData.Construct(&self->Join, 0);
        self->SourceSector.Construct();
        self->SourceSystem.Construct();
        self->DestSector.Construct();
        self->DestSystem.Construct();
        EnbPacketReader.PartOrNothing(from, &self->Join);
        EnbPacketReader.SharedString(from, &self->SourceSector);
        EnbPacketReader.SharedString(from, &self->SourceSystem);
        EnbPacketReader.SharedString(from, &self->DestSector);
        EnbPacketReader.SharedString(from, &self->DestSystem);
        return &self->Base;
    }

    /// <summary>00894520 with 00894550.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbServerHandoffPacket*)packet;
        self->DestSystem.Destruct();
        self->DestSector.Destruct();
        self->SourceSystem.Destruct();
        self->SourceSector.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>008948E0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbServerHandoffPacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->DestSystem) + EnbPacketWriter.SharedStringSize(&self->DestSector)
             + EnbPacketWriter.SharedStringSize(&self->SourceSystem) + EnbPacketWriter.SharedStringSize(&self->SourceSector) + EnbSectorJoinData.WireSize;
    }
}

/// <summary>0x3C Set Client Type (constructor 0087FD80, table 00B0A170).</summary>
public unsafe struct EnbSetClientTypePacket
{
    public EnbPacket Base;
    public int Type;                    // +0x0C: a sector type

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetClientTypePacket), &EnbSectorProcess.ClientType, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetClientTypePacket>(Table);
        EnbPacketReader.Bytes(from, &self->Type, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 0087FED0
}
