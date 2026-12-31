using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends for windows of which some are not ported yet. As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope. Dead, and not ported: 0x15 (00887290), whose two senders
// 007241F0 and 007243C0, which act at random, nobody calls. 0x1D (0089E120) the client makes for itself alone.

/// <summary>An id and two numbers, as they lie in memory: 0x57 (constructor 008A49F0, table 00B0BA48), a skill is trained, 0x58 (008A4C70, 00B0BA78), an ability is used, 0x9F (008A3CE0, 00B0B958), from a room of a station into another,
/// 0xBC (0086F070, 00B097DC), what is done with the group. Four classes in retail, alike but for the opcode.</summary>
public unsafe struct EnbIdAndTwoNumbersPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int First;                   // +0x10
    public int Second;                  // +0x14

    public static readonly EnbPacketVt* TrainTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTwoNumbersPacket), &Train, &BodySize);
    public static readonly EnbPacketVt* AbilityTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTwoNumbersPacket), &Ability, &BodySize);
    public static readonly EnbPacketVt* RoomTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTwoNumbersPacket), &Room, &BodySize);
    public static readonly EnbPacketVt* GroupTable = EnbSentPacket.MakeTable(typeof(EnbIdAndTwoNumbersPacket), &Group, &BodySize);

    public static void Construct(EnbIdAndTwoNumbersPacket* self, EnbPacketVt* table, uint id, int first, int second)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->First = first;
        self->Second = second;
        self->Base.Vt = table;
    }

    private static EnbPacketEnvelope* Train(EnbPacket* packet) => Make(packet, 0x57);       // 008A4B30
    private static EnbPacketEnvelope* Ability(EnbPacket* packet) => Make(packet, 0x58);     // 008A4DB0
    private static EnbPacketEnvelope* Room(EnbPacket* packet) => Make(packet, 0x9F);        // 008A3E20
    private static EnbPacketEnvelope* Group(EnbPacket* packet) => Make(packet, 0xBC);       // 0086F1E0

    private static EnbPacketEnvelope* Make(EnbPacket* packet, short opcode)
    {
        var self = (EnbIdAndTwoNumbersPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->First, 4);
        EnbPacketWriter.Bytes(to, &self->Second, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 008A4C10, 008A4E90, 008A3F00, 0086F2C0
}

/// <summary>0x2D (constructor 00876610, table 00B09C44): an action with somebody who is named, all in network order.</summary>
public unsafe struct EnbNamedActionPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Action;                  // +0x10: a signed byte in the constructor
    public EnbHeapString Name;          // +0x14
    public int Value;                   // +0x24

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbNamedActionPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbNamedActionPacket* self, uint id, sbyte action, byte* name, int value)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Action = action;
        self->Name.Construct(name);
        self->Value = value;
        self->Base.Vt = Table;
    }

    /// <summary>It stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbNamedActionPacket* self) => self->Name.Destruct();

    /// <summary>00876880.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbNamedActionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x2D);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, (uint*)&self->Action);
        EnbPacketWriter.SharedString(to, &self->Name);
        EnbPacketWriter.Network32(to, (uint*)&self->Value);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => EnbPacketWriter.SharedStringSize(&((EnbNamedActionPacket*)packet)->Name) + 0xC;   // 00876960
}

/// <summary>0x2E (constructor 0089F490, table 00B0B564): what the player says of himself to those who look for a group.</summary>
public unsafe struct EnbGroupFinderPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int What;                    // +0x10
    public byte On;                     // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGroupFinderPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGroupFinderPacket* self, uint id, int what, bool on)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->What = what;
        self->On = on ? (byte)1 : (byte)0;
        self->Base.Vt = Table;
    }

    /// <summary>0089F5D0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGroupFinderPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x2E);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->What, 4);
        EnbPacketWriter.Bytes(to, &self->On, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 9;      // 0089F6B0
}

/// <summary>0x84 (constructor 008A0AE0, table 00B0B654): the looks the player has chosen in a station; the id behind them in network order.</summary>
public unsafe struct EnbAvatarLooksPacket
{
    public EnbPacket Base;
    public EnbAvatarData Looks;         // +0x0C
    public uint Id;                     // +0x118

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbAvatarLooksPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbAvatarLooksPacket* self, uint id, EnbClientAvatarData looks)
    {
        EnbPacketBase.Construct(&self->Base);
        EnbAvatarData.ConstructCopy(&self->Looks, looks);
        self->Id = id;
        self->Base.Vt = Table;
    }

    /// <summary>It stands on the stack of who sends it, which ends it (in 0054EC30).</summary>
    public static void Destruct(EnbAvatarLooksPacket* self) => self->Looks.Destruct();

    /// <summary>008A0E00.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbAvatarLooksPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x84);
        EnbPacketWriter.Part(to, &self->Looks);
        EnbPacketWriter.Network32(to, &self->Id);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => EnbAvatarData.Table->Size(&((EnbAvatarLooksPacket*)packet)->Looks) + 4;   // 008A0ED0
}

/// <summary>0x88 (constructor 0089F740, destructor 0089F930, table 00B0B594): a call for help to a game master. The texts are copies on the heap in retail, which end with the packet; here they are the sender's, who
/// keeps them until it is sent. What a player writes goes into no report.</summary>
public unsafe struct EnbPetitionPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Kind;                    // +0x10
    public byte* Subject;               // +0x14
    public byte* Text;                  // +0x18
    public byte* Players;               // +0x1C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbPetitionPacket), &MakeEnvelope, &BodySize);

    // 00BA0174 and 00BDA908: what stands there for a text that is missing.
    private static readonly byte* s_error = EnbInternedText.Intern("Error"u8), s_none = EnbInternedText.Intern(""u8);

    public static void Construct(EnbPetitionPacket* self, uint id, int kind, byte* subject, byte* text, byte* players)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Kind = kind;
        self->Subject = subject != null ? subject : s_error;
        self->Text = text != null ? text : s_error;
        self->Players = players != null ? players : s_none;
        self->Base.Vt = Table;
    }

    /// <summary>0089F9A0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbPetitionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x88);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Kind, 4);
        EnbPacketWriter.CString(to, self->Subject);
        EnbPacketWriter.CString(to, self->Text);
        EnbPacketWriter.CString(to, self->Players);
        return to;
    }

    /// <summary>0089FA90.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbPetitionPacket*)packet;
        return EnbPacketWriter.CStringSize(self->Players) + EnbPacketWriter.CStringSize(self->Text) + EnbPacketWriter.CStringSize(self->Subject) + 8;
    }
}

/// <summary>0x9D (constructor 008A3600, table 00B0B8F8): where the player's person stands in a station and what it does.</summary>
public unsafe struct EnbStationPlacePacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Room;                    // +0x10
    public float Heading;               // +0x14
    public fixed float Place[3];        // +0x18
    public int Doing;                   // +0x24

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbStationPlacePacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbStationPlacePacket* self, uint id, int room, float heading, System.Numerics.Vector3 place, int doing)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Room = room;
        self->Heading = heading;
        self->Place[0] = place.X;
        self->Place[1] = place.Y;
        self->Place[2] = place.Z;
        self->Doing = doing;
        self->Base.Vt = Table;
    }

    /// <summary>008A37A0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbStationPlacePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x9D);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Room, 4);
        EnbPacketWriter.Bytes(to, &self->Heading, 4);
        for (int i = 0; i < 3; i++) EnbPacketWriter.Bytes(to, &self->Place[i], 4);
        EnbPacketWriter.Bytes(to, &self->Doing, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x1C;   // 008A38C0
}

/// <summary>0xA1 (constructor 00886000, table 00B0A52C): the ship waves, loops and the like. The id alone is in network order.</summary>
public unsafe struct EnbShipEmotePacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Kind;                    // +0x10

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbShipEmotePacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbShipEmotePacket* self, uint id, int kind)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Kind = kind;
        self->Base.Vt = Table;
    }

    /// <summary>00886140.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbShipEmotePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0xA1);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Bytes(to, &self->Kind, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 00886210
}

/// <summary>0xB9 (constructor 0089AD80, table 00B0B074): the player wants to leave; the id as it lies in memory.</summary>
public unsafe struct EnbLogoffPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbLogoffPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbLogoffPacket* self, uint id)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Base.Vt = Table;
    }

    /// <summary>0089AE80.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0xB9);
        EnbPacketWriter.Bytes(to, &((EnbLogoffPacket*)packet)->Id, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 0089AF40
}
