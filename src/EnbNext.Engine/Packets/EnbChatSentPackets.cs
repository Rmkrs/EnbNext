using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends of the chat. As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope. What a player writes goes into no report.

/// <summary>0x33 (constructor 008785D0, table 00B09E10): a line of the chat or a command ("/gc_remove ..."), and to whom. The texts are the sender's; retail's destructor 00878800 frees only those of a packet that was received.</summary>
public unsafe struct EnbPlayerLinePacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public byte* Text;                  // +0x10
    public short TextSize;              // +0x14: with its 0
    public byte Kind;                   // +0x16
    public byte* Other;                 // +0x18: null: none
    public short OtherSize;             // +0x1C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbPlayerLinePacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbPlayerLinePacket* self, uint id, byte* text, byte kind, byte* other)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Kind = kind;
        self->Text = text;
        self->TextSize = (short)EnbPacketWriter.CStringSize(text);
        self->Other = other;
        self->OtherSize = other == null ? (short)0 : (short)EnbPacketWriter.CStringSize(other);
        self->Base.Vt = Table;
    }

    /// <summary>00878870.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbPlayerLinePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x33);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Kind, 1);
        EnbPacketWriter.Bytes(to, &self->TextSize, 2);
        EnbPacketWriter.Bytes(to, self->Text, self->TextSize);
        EnbPacketWriter.Bytes(to, &self->OtherSize, 2);
        if (self->Other != null) EnbPacketWriter.Bytes(to, self->Other, self->OtherSize);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => ((EnbPlayerLinePacket*)packet)->OtherSize + ((EnbPlayerLinePacket*)packet)->TextSize + 9;     // 00878990
}

/// <summary>0x5E (constructor 0087DEC0, table 00B0A020): what the player's person does and says, the entries of its stream (+0xE8), and a text. All of it is the sender's (destructor 0087E130).</summary>
public unsafe struct EnbPersonSaysPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public byte Field10;                // +0x10
    public byte* Entries;               // +0x14
    public short EntriesSize;           // +0x18
    public byte* Text;                  // +0x1C: null: none
    public short TextSize;              // +0x20

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbPersonSaysPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbPersonSaysPacket* self, uint id, byte* entries, int size, byte field10, byte* text)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Field10 = field10;
        self->Entries = entries;
        self->EntriesSize = (short)size;
        self->Text = text;
        self->TextSize = text == null ? (short)0 : (short)EnbPacketWriter.CStringSize(text);
        self->Base.Vt = Table;
    }

    /// <summary>0087E1A0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbPersonSaysPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x5E);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Field10, 1);
        EnbPacketWriter.Bytes(to, &self->EntriesSize, 2);
        EnbPacketWriter.Bytes(to, self->Entries, self->EntriesSize);
        EnbPacketWriter.Bytes(to, &self->TextSize, 2);
        if (self->Text != null) EnbPacketWriter.Bytes(to, self->Text, self->TextSize);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => ((EnbPersonSaysPacket*)packet)->TextSize + ((EnbPersonSaysPacket*)packet)->EntriesSize + 9;   // 0087E2C0
}

/// <summary>0xA3 (constructor 00878A50, destructor 00878C80, table 00B09E40): what the player wants of the chat server, with up to three names or texts.
/// and behind them, with a word to another player, the entries of the speaker's stream (00878D90); those are the sender's.</summary>
public unsafe struct EnbChatRequestPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int What;                    // +0x10
    public EnbHeapString Text14;        // +0x14
    public EnbHeapString Text24;        // +0x24
    public EnbHeapString Text34;        // +0x34
    public byte* Entries44;             // +0x44: null: none
    public int EntriesSize48;           // +0x48

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbChatRequestPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbChatRequestPacket* self, int what, uint id)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->What = what;
        self->Text14.Construct();
        self->Text24.Construct();
        self->Text34.Construct();
        self->Entries44 = null;
        self->EntriesSize48 = 0;
        self->Base.Vt = Table;
    }

    /// <summary>It stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbChatRequestPacket* self)
    {
        self->Text34.Destruct();
        self->Text24.Destruct();
        self->Text14.Destruct();
    }

    /// <summary>00878DC0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbChatRequestPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0xA3);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->What, 4);
        EnbPacketWriter.SharedString(to, &self->Text14);
        EnbPacketWriter.SharedString(to, &self->Text24);
        EnbPacketWriter.SharedString(to, &self->Text34);
        EnbPacketWriter.Bytes(to, &self->EntriesSize48, 4);
        if (self->EntriesSize48 != 0) EnbPacketWriter.Bytes(to, self->Entries44, self->EntriesSize48);
        return to;
    }

    /// <summary>00878EE0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbChatRequestPacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->Text14) + EnbPacketWriter.SharedStringSize(&self->Text24) + EnbPacketWriter.SharedStringSize(&self->Text34) + self->EntriesSize48 + 0xC;
    }
}

/// <summary>0xC0 (constructor 00870BD0, table 00B098FC): the answer to an action the server asked about (0xBE), all in network order.</summary>
public unsafe struct EnbActionAnswerPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Action;                 // +0x10
    public byte Yes;                    // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbActionAnswerPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbActionAnswerPacket* self, uint id, uint action, bool yes)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Action = action;
        self->Yes = yes ? (byte)1 : (byte)0;
        self->Base.Vt = Table;
    }

    /// <summary>00870D20: the answer as four bytes.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbActionAnswerPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0xC0);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, &self->Action);
        uint yes = self->Yes;
        EnbPacketWriter.Network32(to, &yes);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 00870E00
}
