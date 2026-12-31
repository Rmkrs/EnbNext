using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends of a guild and of the two windows of a game master (0xC9, 0xD4 and 0xE8 are EnbIdAndBytePacket and EnbIdPacket). As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope. A
// name goes into no report. Dead, and not ported: 0x7547 (006FCB20, whose callers 0058BBF0 and 005C3150 nobody calls) and 0x753A (00860234, which only code of the C library seems to reach).

/// <summary>0xC5 (constructor 0088C540, destructor 0088C7B0, table 00B0A8E4): the answer to who asks the player to found a guild with him.</summary>
public unsafe struct EnbGuildLeaderAnswerPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public EnbHeapString Name;          // +0x10
    public byte Yes;                    // +0x20

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGuildLeaderAnswerPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGuildLeaderAnswerPacket* self, uint id, byte* name, bool yes)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Name.Construct(name);
        self->Yes = yes ? (byte)1 : (byte)0;
        self->Base.Vt = Table;
    }

    /// <summary>0088C7B0: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbGuildLeaderAnswerPacket* self) => self->Name.Destruct();

    /// <summary>0088C820.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGuildLeaderAnswerPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0xC5);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.SharedString(to, &self->Name);
        EnbPacketWriter.Bytes(to, &self->Yes, 1);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => EnbPacketWriter.SharedStringSize(&((EnbGuildLeaderAnswerPacket*)packet)->Name) + 5;   // 0088C8F0
}

/// <summary>0xCD (constructor 0088C130, destructor 0088C3A0, table 00B0A8B4): what is done with a member or the guild. The action is not in network order.</summary>
public unsafe struct EnbGuildActionPacket
{
    public EnbPacket Base;
    public int Action;                  // +0x0C
    public uint Id;                     // +0x10
    public EnbHeapString Name;          // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGuildActionPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGuildActionPacket* self, int action, uint id, byte* name)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Action = action;
        self->Id = id;
        self->Name.Construct(name);
        self->Base.Vt = Table;
    }

    /// <summary>0088C3A0: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbGuildActionPacket* self) => self->Name.Destruct();

    /// <summary>0088C410.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGuildActionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0xCD);
        EnbPacketWriter.Bytes(to, &self->Action, 4);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.SharedString(to, &self->Name);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => EnbPacketWriter.SharedStringSize(&((EnbGuildActionPacket*)packet)->Name) + 8;     // 0088C4E0
}

/// <summary>0xEC (constructor 008716D0, destructor 00871840, table 00B09994) and 0xED (00871C10, 00871D80, 00B099C4), alike but for the opcode: a line is taken out of the list that 0xEA or 0xEB showed a game master, or the window goes
/// (without a text). The text with its 0, no length before it.</summary>
public unsafe struct EnbMasterListPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C: what 0xEA or 0xEB said
    public EnbHeapString Line;          // +0x10
    public byte Ends;                   // +0x20

    public static readonly EnbPacketVt* FirstTable = EnbSentPacket.MakeTable(typeof(EnbMasterListPacket), &First, &BodySize);
    public static readonly EnbPacketVt* SecondTable = EnbSentPacket.MakeTable(typeof(EnbMasterListPacket), &Second, &BodySize);

    public static void Construct(EnbMasterListPacket* self, EnbPacketVt* table, uint id, byte* line, bool ends)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Line.Construct();
        self->Ends = ends ? (byte)1 : (byte)0;
        self->Base.Vt = table;
        if (line != null) self->Line.Assign(line);
    }

    /// <summary>00871840, 00871D80: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbMasterListPacket* self) => self->Line.Destruct();

    private static EnbPacketEnvelope* First(EnbPacket* packet) => Make(packet, 0xEC);       // 008718B0
    private static EnbPacketEnvelope* Second(EnbPacket* packet) => Make(packet, 0xED);      // 00871DF0

    private static EnbPacketEnvelope* Make(EnbPacket* packet, short opcode)
    {
        var self = (EnbMasterListPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Network32(to, &self->Id);
        uint ends = self->Ends;
        EnbPacketWriter.Network32(to, &ends);
        EnbPacketWriter.CString(to, self->Line.CStr());
        return to;
    }

    private static int BodySize(EnbPacket* packet) => (int)((EnbMasterListPacket*)packet)->Line.Length + 9;     // 008719A0, 00871EE0
}
