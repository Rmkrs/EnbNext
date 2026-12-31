using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the login task gets from the Global server: 0x01, 0x6F, 0x70, 0x75, 0x76, 0x78. The names of the fields are those of retail's log texts
// (vt+0x10) where these say them. A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>0x01 VersionResponse (constructor 008B18D0, table 00B0C300).</summary>
public unsafe struct EnbVersionResponsePacket
{
    public EnbPacket Base;
    public int Status;                  // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbVersionResponsePacket), &EnbLoginProcess.Version, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbVersionResponsePacket>(Table);
        EnbPacketReader.Bytes(from, &self->Status, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008B1A20
}

/// <summary>0x6F Global Ticket (constructor 00867650, table 00B09688): a number and what a sector's server wants to see.</summary>
public unsafe struct EnbGlobalTicketPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C
    public EnbSectorJoinData Join;      // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGlobalTicketPacket), &EnbLoginProcess.Ticket, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGlobalTicketPacket>(Table);
        EnbSectorJoinData.Construct(&self->Join, 0);
        EnbPacketReader.Network32(from, &self->Field0C);
        EnbPacketReader.PartOrNothing(from, &self->Join);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => EnbSectorJoinData.WireSize + 4;     // 008677E0
}

/// <summary>What the list of avatars says of one besides its looks (0x90 bytes in retail, constructor 008C06E0, table 00B0C560).</summary>
public unsafe struct EnbAvatarInfo
{
    public const int WireSize = 0x85;   // 008C0AC0 (table +8)

    /// <summary>+0x00. (+0x04 is a second table with the destructor 008C0750, which frees nothing.)</summary>
    public EnbPacketPartVt* Vt;
    public uint Field08;                // +0x08
    public uint Field0C;                // +0x0C
    public uint Field10;                // +0x10
    public uint Field14;                // +0x14
    public ulong Field18;               // +0x18
    public ulong Field20;               // +0x20
    public fixed uint Fields28[5];      // +0x28 to +0x3B
    public fixed byte Bytes3C[0x51];    // +0x3C: as they came; only the first is set before

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbAvatarInfo));
        table->Read = &Read;            // Write 008C0770 is left out: no packet that is sent holds one
        table->Size = &Size;
        return table;
    }

    public static void Construct(EnbAvatarInfo* self)
    {
        self->Vt = Table;
        self->Field08 = 0;
        self->Field0C = 0;
        self->Field10 = 0;
        self->Field14 = 0;
        self->Field18 = 0;
        self->Field20 = 0;
        for (int i = 0; i < 5; i++) self->Fields28[i] = 0;
        self->Bytes3C[0] = 0;
    }

    /// <summary>008C0940 (table +4).</summary>
    private static void Read(void* part, EnbByteBuffer* from)
    {
        var self = (EnbAvatarInfo*)part;
        Turned(from, &self->Field08);
        Turned(from, &self->Field0C);
        Turned(from, &self->Field10);
        Turned(from, &self->Field14);
        from->Read(&self->Field18, 8);
        self->Field18 = BitOperations.RotateLeft(self->Field18, 32);        // 008B4560, as EnbPacketReader.Network64
        from->Read(&self->Field20, 8);
        self->Field20 = BitOperations.RotateLeft(self->Field20, 32);
        for (int i = 0; i < 5; i++) Turned(from, &self->Fields28[i]);
        from->Read(self->Bytes3C, 0x51);
    }

    private static void Turned(EnbByteBuffer* from, uint* target)
    {
        from->Read(target, 4);
        *target = BinaryPrimitives.ReverseEndianness(*target);
    }

    private static int Size(void* part) => WireSize;
}

/// <summary>A server of the list behind the avatars (0x60 bytes in retail, table 00AEFBD0), in the client's order.</summary>
public unsafe struct EnbGlobalServerInfo
{
    public const int WireSize = 0x54;   // 0083C850 (table +8)

    public EnbPacketPartVt* Vt;
    public fixed byte Name[0x41];       // +0x04: 0x40 are read
    public int Field48;                 // +0x48
    public int Field4C;                 // +0x4C
    public short Field50;               // +0x50
    public int Field54;                 // +0x54
    public int Field58;                 // +0x58
    public short Field5C;               // +0x5C: 1 before it is read

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbGlobalServerInfo));
        table->Read = &Read;            // Write 0083C730 is left out: no packet that is sent holds one
        table->Size = &Size;
        return table;
    }

    /// <summary>Inline in 00862D90, on its stack; the last byte of the name is not set there, here it is 0.</summary>
    public static void Construct(EnbGlobalServerInfo* self)
    {
        *self = default;
        self->Field5C = 1;
        self->Vt = Table;
    }

    /// <summary>0083C7C0 (table +4).</summary>
    private static void Read(void* part, EnbByteBuffer* from)
    {
        var self = (EnbGlobalServerInfo*)part;
        from->Read(self->Name, 0x40);
        from->Read(&self->Field48, 4);
        from->Read(&self->Field4C, 4);
        from->Read(&self->Field50, 2);
        from->Read(&self->Field54, 4);
        from->Read(&self->Field58, 4);
        from->Read(&self->Field5C, 2);
    }

    private static int Size(void* part) => WireSize;
}

/// <summary>An element of the MSVC 6 library's std::list (0x68 bytes in retail) with a server in it.</summary>
public unsafe struct EnbGlobalServerNode
{
    public EnbGlobalServerNode* Next;   // +0x00
    public EnbGlobalServerNode* Previous;       // +0x04
    public EnbGlobalServerInfo Server;  // +0x08
}

/// <summary>0x70 Avatar List (constructor 00862D90, table 00B09368): five avatars, there or not, and the servers. Not as in retail: a
/// count of servers the frame cannot hold is refused, and there are none.</summary>
public unsafe struct EnbGlobalAvatarListPacket
{
    public const int AvatarCount = 5;

    public EnbPacket Base;
    public EnbAvatarInfo* Infos;        // +0x0C: a block for the five (retail's new[] keeps the count before them)
    public EnbAvatarData* Avatars;      // +0x10: the same
    public byte Allocator;              // +0x14: copied and never read
    public EnbGlobalServerNode* Head;   // +0x18: the list's own node, whose server is never written
    public int ServerCount;             // +0x1C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGlobalAvatarListPacket), &EnbLoginProcess.Avatars, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGlobalAvatarListPacket>(Table);
        var head = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
        head->Next = head;
        head->Previous = head;
        self->Head = head;
        self->ServerCount = 0;
        self->Infos = (EnbAvatarInfo*)EnbRetailHeap.AllocateMemory((uint)(AvatarCount * sizeof(EnbAvatarInfo)));
        new Span<byte>(self->Infos, AvatarCount * sizeof(EnbAvatarInfo)).Clear();
        for (int i = 0; i < AvatarCount; i++) EnbAvatarInfo.Construct(self->Infos + i);
        self->Avatars = (EnbAvatarData*)EnbRetailHeap.AllocateMemory((uint)(AvatarCount * sizeof(EnbAvatarData)));
        new Span<byte>(self->Avatars, AvatarCount * sizeof(EnbAvatarData)).Clear();
        for (int i = 0; i < AvatarCount; i++) EnbAvatarData.Construct(self->Avatars + i);
        for (int i = 0; i < AvatarCount; i++)
        {
            EnbPacketReader.PartOrNothing(from, self->Infos + i);
            EnbPacketReader.PartOrNothing(from, self->Avatars + i);
        }
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        count = (uint)EnbPacketReader.EntriesWithin(from, (int)count, EnbGlobalServerInfo.WireSize);
        EnbGlobalServerInfo server;
        EnbGlobalServerInfo.Construct(&server);
        for (uint i = 0; i < count; i++)
        {
            EnbPacketReader.PartOrNothing(from, &server);
            var node = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
            node->Next = head;
            node->Previous = head->Previous;
            head->Previous = node;
            node->Previous->Next = node;
            node->Server = server;      // 00863360
            self->ServerCount++;
        }
        return &self->Base;
    }

    /// <summary>00862C60 with 00863050.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGlobalAvatarListPacket*)packet;
        EnbRetailHeap.FreeMemory(self->Infos);
        for (int i = AvatarCount - 1; i >= 0; i--) self->Avatars[i].Destruct();
        EnbRetailHeap.FreeMemory(self->Avatars);
        for (var node = self->Head->Next; node != self->Head;)
        {
            var next = node->Next;
            EnbRetailHeap.FreeMemory(node);
            node = next;
        }
        EnbRetailHeap.FreeMemory(self->Head);
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>008632A0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbGlobalAvatarListPacket*)packet;
        int size = 4;
        for (int i = 0; i < AvatarCount; i++) size += self->Infos[i].Vt->Size(self->Infos + i) + self->Avatars[i].Vt->Size(self->Avatars + i);
        for (var node = self->Head->Next; node != self->Head; node = node->Next) size += node->Server.Vt->Size(&node->Server);
        return size;
    }
}

/// <summary>0x75 Global Error (constructor 00864C90, table 00B09490): two numbers in network order and a text with its 0.</summary>
public unsafe struct EnbGlobalErrorPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C: 0 when the frame has nothing for it
    public uint Field10;                // +0x10: the same
    public EnbHeapString Text;          // +0x14

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGlobalErrorPacket), &EnbLoginProcess.Error, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGlobalErrorPacket>(Table);
        self->Text.Construct();
        uint first = 0, second = 0;     // retail's locals, which nothing has written before
        EnbPacketReader.Network32(from, &first);
        self->Field0C = first;
        EnbPacketReader.Network32(from, &second);
        self->Field10 = second;
        EnbPacketReader.CStringInto(from, &self->Text);
        return &self->Base;
    }

    /// <summary>00864C60 with 00864E40.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbGlobalErrorPacket*)self)->Text.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => (int)((EnbGlobalErrorPacket*)self)->Text.Length + 9;    // 00864FA0
}

/// <summary>0x76 Global Login (constructor 00866050, table 00B095C4): nine texts and five numbers.</summary>
public unsafe struct EnbGlobalLoginPacket
{
    public EnbPacket Base;
    public EnbHeapString Text10;        // +0x10 (+0x0C is never set)
    public EnbHeapString Text20;        // +0x20
    public ulong Field30;               // +0x30: 0 before it is read
    public EnbHeapString Text38;        // +0x38
    public EnbHeapString Text48;        // +0x48
    public EnbHeapString Text58;        // +0x58
    public EnbHeapString Text68;        // +0x68
    public EnbHeapString Text78;        // +0x78
    public EnbHeapString Text88;        // +0x88
    public EnbHeapString Text98;        // +0x98
    public uint FieldA8;                // +0xA8
    public ushort FieldB0;              // +0xB0
    public uint FieldB4;                // +0xB4
    public uint FieldB8;                // +0xB8

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGlobalLoginPacket), &EnbLoginProcess.Account, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGlobalLoginPacket>(Table);
        self->Text10.Construct();
        self->Text20.Construct();
        self->Field30 = 0;
        self->Text38.Construct();
        self->Text48.Construct();
        self->Text58.Construct();
        self->Text68.Construct();
        self->Text78.Construct();
        self->Text88.Construct();
        self->Text98.Construct();
        EnbPacketReader.SharedString(from, &self->Text10);
        EnbPacketReader.SharedString(from, &self->Text20);
        EnbPacketReader.Network64(from, &self->Field30);
        EnbPacketReader.SharedString(from, &self->Text38);
        EnbPacketReader.SharedString(from, &self->Text48);
        EnbPacketReader.SharedString(from, &self->Text58);
        EnbPacketReader.SharedString(from, &self->Text68);
        EnbPacketReader.SharedString(from, &self->Text78);
        EnbPacketReader.SharedString(from, &self->Text88);
        EnbPacketReader.SharedString(from, &self->Text98);
        EnbPacketReader.Network32(from, &self->FieldA8);
        EnbPacketReader.Network16(from, &self->FieldB0);
        EnbPacketReader.Network32(from, &self->FieldB4);
        EnbPacketReader.Network32(from, &self->FieldB8);
        return &self->Base;
    }

    /// <summary>00866020 with 008662B0.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGlobalLoginPacket*)packet;
        self->Text98.Destruct();
        self->Text88.Destruct();
        self->Text78.Destruct();
        self->Text68.Destruct();
        self->Text58.Destruct();
        self->Text48.Destruct();
        self->Text38.Destruct();
        self->Text20.Destruct();
        self->Text10.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>008665A0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbGlobalLoginPacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->Text98) + EnbPacketWriter.SharedStringSize(&self->Text88) + EnbPacketWriter.SharedStringSize(&self->Text78)
            + EnbPacketWriter.SharedStringSize(&self->Text68) + EnbPacketWriter.SharedStringSize(&self->Text58) + EnbPacketWriter.SharedStringSize(&self->Text48)
            + EnbPacketWriter.SharedStringSize(&self->Text38) + EnbPacketWriter.SharedStringSize(&self->Text20) + EnbPacketWriter.SharedStringSize(&self->Text10) + 0x16;
    }
}

/// <summary>0x78 Global SetReferrerResponse (constructor 00866DF0, table 00B09628): in network order.</summary>
public unsafe struct EnbSetReferrerResponsePacket
{
    public EnbPacket Base;
    public ushort Result;               // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetReferrerResponsePacket), &EnbLoginProcess.Referrer, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetReferrerResponsePacket>(Table);
        EnbPacketReader.Network16(from, &self->Result);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 2;      // 00866F90
}
