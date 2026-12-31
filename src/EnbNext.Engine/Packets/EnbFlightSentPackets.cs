using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends of the flight and of a ship that is out of order. As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope.

/// <summary>An id and four bytes: 0x12 Turn (constructor 008AB560, table 00B0C048), 0x13 Tilt (008AAAB0, 00B0BF88), 0x51 (008A2530, 00B0B7D8), the hold of a wreck, 0x65 (008AB800, 00B0C078), what the player did with a window, 0x7C (0089BA20, 00B0B194), the kind of item to refine, 0x18 (008A8110, 00B0BD20), one of the group is to be the target. Six classes in retail, alike but for the opcode.</summary>
public unsafe struct EnbIdAndNumberPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Value;                  // +0x10: a float in 0x12 and 0x13

    public static readonly EnbPacketVt* TurnTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &Turn, &BodySize);
    public static readonly EnbPacketVt* TiltTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &Tilt, &BodySize);
    public static readonly EnbPacketVt* LootTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &Loot, &BodySize);
    public static readonly EnbPacketVt* TriggerTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &Trigger, &BodySize);
    public static readonly EnbPacketVt* RefineryTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &Refinery, &BodySize);
    public static readonly EnbPacketVt* GroupTargetTable = EnbSentPacket.MakeTable(typeof(EnbIdAndNumberPacket), &GroupTarget, &BodySize);

    public static void Construct(EnbIdAndNumberPacket* self, EnbPacketVt* table, uint id, uint value)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Value = value;
        self->Base.Vt = table;
    }

    private static EnbPacketEnvelope* Turn(EnbPacket* packet) => Make(packet, 0x12);    // 008AB6A0
    private static EnbPacketEnvelope* Tilt(EnbPacket* packet) => Make(packet, 0x13);    // 008AABF0
    private static EnbPacketEnvelope* Loot(EnbPacket* packet) => Make(packet, 0x51);    // 008A2650
    private static EnbPacketEnvelope* Trigger(EnbPacket* packet) => Make(packet, 0x65); // 008AB920
    private static EnbPacketEnvelope* Refinery(EnbPacket* packet) => Make(packet, 0x7C); // 0089BB40
    private static EnbPacketEnvelope* GroupTarget(EnbPacket* packet) => Make(packet, 0x18); // 008A8250

    private static EnbPacketEnvelope* Make(EnbPacket* packet, short opcode)
    {
        var self = (EnbIdAndNumberPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Value, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008AB770, 008AACC0, 008A2720, 008AB9F0, 0089BC10, 008A8320
}

/// <summary>An id and a byte: 0x14 Move (constructor 0089D070, table 00B0B344), 0x55 (008A75F0, 00B0BCC0), what the player answers in a talk, and with the id in network order 0x8E (00872180, 00B09A24), the distress beacon, and 0xC9 (0088CE30, 00B0A944), the answer to a guild that asks the player in.</summary>
public unsafe struct EnbIdAndBytePacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public byte Value;                  // +0x10

    public static readonly EnbPacketVt* MoveTable = EnbSentPacket.MakeTable(typeof(EnbIdAndBytePacket), &Move, &BodySize);
    public static readonly EnbPacketVt* TalkTable = EnbSentPacket.MakeTable(typeof(EnbIdAndBytePacket), &Talk, &BodySize);
    public static readonly EnbPacketVt* BeaconTable = EnbSentPacket.MakeTable(typeof(EnbIdAndBytePacket), &Beacon, &BodySize);
    public static readonly EnbPacketVt* RecruitTable = EnbSentPacket.MakeTable(typeof(EnbIdAndBytePacket), &Recruit, &BodySize);

    public static void Construct(EnbIdAndBytePacket* self, EnbPacketVt* table, uint id, byte value)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Value = value;
        self->Base.Vt = table;
    }

    private static EnbPacketEnvelope* Move(EnbPacket* packet) => Plain(packet, 0x14);           // 0089D1B0
    private static EnbPacketEnvelope* Talk(EnbPacket* packet) => Plain(packet, 0x55);           // 008A7710

    private static EnbPacketEnvelope* Plain(EnbPacket* packet, short opcode)
    {
        var self = (EnbIdAndBytePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Value, 1);
        return to;
    }

    private static EnbPacketEnvelope* Beacon(EnbPacket* packet) => Turned(packet, 0x8E);        // 008722A0
    private static EnbPacketEnvelope* Recruit(EnbPacket* packet) => Turned(packet, 0xC9);       // 0088CF70

    private static EnbPacketEnvelope* Turned(EnbPacket* packet, short opcode)
    {
        var self = (EnbIdAndBytePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Bytes(to, &self->Value, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 5;      // 0089D280, 00872370, 0088D040, 008A77E0
}

/// <summary>One number in network order: 0x8D (constructor 00871F70, table 00B099F4), what can be done for a ship that is out of order, 0x8F (008723E0, 00B09A54), to be towed, 0xD4 (0088D850, 00B0A9D4), the names of the guild's ranks, and 0xE8 (008A5510, 00B0BB08), the points for friends, which has the points and no id.</summary>
public unsafe struct EnbIdPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C

    public static readonly EnbPacketVt* RescueDetailsTable = EnbSentPacket.MakeTable(typeof(EnbIdPacket), &RescueDetails, &BodySize);
    public static readonly EnbPacketVt* RescueTable = EnbSentPacket.MakeTable(typeof(EnbIdPacket), &Rescue, &BodySize);
    public static readonly EnbPacketVt* RankNamesTable = EnbSentPacket.MakeTable(typeof(EnbIdPacket), &RankNames, &BodySize);
    public static readonly EnbPacketVt* PointsTable = EnbSentPacket.MakeTable(typeof(EnbIdPacket), &Points, &BodySize);

    public static void Construct(EnbIdPacket* self, EnbPacketVt* table, uint id)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Base.Vt = table;
    }

    private static EnbPacketEnvelope* RescueDetails(EnbPacket* packet) => Make(packet, 0x8D);   // 00872070
    private static EnbPacketEnvelope* Rescue(EnbPacket* packet) => Make(packet, 0x8F);          // 008724E0
    private static EnbPacketEnvelope* RankNames(EnbPacket* packet) => Make(packet, 0xD4);       // 0088D950
    private static EnbPacketEnvelope* Points(EnbPacket* packet) => Make(packet, 0xE8);          // 008A5630

    private static EnbPacketEnvelope* Make(EnbPacket* packet, short opcode)
    {
        var to = EnbPacketEnvelope.Create(packet, opcode);
        EnbPacketWriter.Network32(to, &((EnbIdPacket*)packet)->Id);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00872130, 008725A0, 0088DA10, 008A5720
}

/// <summary>0x9B Warp (constructor 008B1AA0, destructor 008B1C70, table 00B0C330): the way over the navigation points, a copy of its own.</summary>
public unsafe struct EnbWarpPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public EnbObjectIdList* Way;        // +0x10

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbWarpPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbWarpPacket* self, uint id, EnbObjectIdList* way)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Base.Vt = Table;
        self->Way = EnbRetailHeap.AllocateMemory<EnbObjectIdList>();
        self->Way->ConstructCopy(way);
    }

    /// <summary>008B1C70: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbWarpPacket* self)
    {
        self->Way->Destruct();
        EnbRetailHeap.FreeMemory(self->Way);
        self->Way = null;
    }

    /// <summary>008B1CF0 with 00846730: the number of ids in two bytes, and the ids; which is the current one is not said.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbWarpPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x9B);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        int count = self->Way->Ids.Count;
        EnbPacketWriter.Bytes(to, &count, 2);
        for (int i = 0; i < count; i++) EnbPacketWriter.Bytes(to, self->Way->Ids.First + i, 4);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => ((EnbWarpPacket*)packet)->Way->Ids.Count * 4 + 6;     // 008B1DC0 with 008467B0
}
