using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

// What the client sends of the laboratory and the missions. As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope. (0x7C is EnbIdAndNumberPacket: it alone is not in network order.)

/// <summary>An id and a number, both in network order: 0x79 (constructor 0089B340, table 00B0B104), at which terminal the player is, 0x7A (0089B5A0, 00B0B134), a category of formulas, 0x7B (0089B7E0, 00B0B164), the kind of item to
/// make, 0x7E (0089BEF0, 00B0B1F4), what is done there, 0x86 (0089C640, 00B0B284), a mission given up, 0x87 (0089C880, 00B0B2B4), one taken off the list. Six classes in retail, alike but for the opcode.</summary>
public unsafe struct EnbIdAndTurnedNumberPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Value;                  // +0x10

    public static readonly EnbPacketVt* LabModeTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &LabMode, &BodySize);
    public static readonly EnbPacketVt* CategoryTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &Category, &BodySize);
    public static readonly EnbPacketVt* ItemTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &Item, &BodySize);
    public static readonly EnbPacketVt* LabActionTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &LabAction, &BodySize);
    public static readonly EnbPacketVt* ForfeitTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &Forfeit, &BodySize);
    public static readonly EnbPacketVt* ClearTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTurnedNumberPacket), &Clear, &BodySize);

    public static void Construct(EnbIdAndTurnedNumberPacket* self, EnbPacketVt* table, uint id, uint value)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Value = value;
        self->Base.Vt = table;
    }

    private static EnbPacketEnvelope* LabMode(EnbPacket* packet) => Make(packet, 0x79);     // 0089B460
    private static EnbPacketEnvelope* Category(EnbPacket* packet) => Make(packet, 0x7A);    // 0089B6C0
    private static EnbPacketEnvelope* Item(EnbPacket* packet) => Make(packet, 0x7B);        // 0089B900
    private static EnbPacketEnvelope* LabAction(EnbPacket* packet) => Make(packet, 0x7E);   // 0089C010
    private static EnbPacketEnvelope* Forfeit(EnbPacket* packet) => Make(packet, 0x86);     // 0089C760
    private static EnbPacketEnvelope* Clear(EnbPacket* packet) => Make(packet, 0x87);       // 0089C9A0

    private static EnbPacketEnvelope* Make(EnbPacket* packet, short opcode)
    {
        var self = (EnbIdAndTurnedNumberPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, &self->Value);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 0089B530, 0089B790, 0089B9D0, 0089C0E0, 0089C830, 0089CA70
}

/// <summary>0x80 (constructor 0089C360, table 00B0B254): formulas of these levels are shown, or not.</summary>
public unsafe struct EnbFormulaFilterPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public byte Shown;                  // +0x10
    public uint Levels;                 // +0x14: a bit for each

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbFormulaFilterPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbFormulaFilterPacket* self, uint id, bool shown, uint levels)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Shown = shown ? (byte)1 : (byte)0;
        self->Levels = levels;
        self->Base.Vt = Table;
    }

    /// <summary>0089C4A0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbFormulaFilterPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x80);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Boolean(to, &self->Shown);
        EnbPacketWriter.Network32(to, &self->Levels);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 9;      // 0089C580
}
