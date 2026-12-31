using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What opens windows, plays sounds and answers small questions: 0x66, 0x67, 0x69, 0x6A, 0x6B, 0x7F, 0x8C, 0x91. The names of the fields are those
// of retail's log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>0x66 Open_Interface (constructor 0089F290, table 00B0B534).</summary>
public unsafe struct EnbOpenInterfacePacket
{
    public EnbPacket Base;
    public int UiChange;                // +0x0C
    public int UiType;                  // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbOpenInterfacePacket), &EnbInterfaceProcess.OpenInterface, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbOpenInterfacePacket>(Table);
        EnbPacketReader.Bytes(from, &self->UiChange, 4);
        EnbPacketReader.Bytes(from, &self->UiType, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 0089F400
}

/// <summary>0x67 Gadget (constructor 00887A20, table 00B0A65C): the size of the name comes first.</summary>
public unsafe struct EnbGadgetPacket
{
    public EnbPacket Base;
    public int Function;                // +0x0C
    public byte* Name;                  // +0x10
    public short Size;                  // +0x14
    public bool OwnsName;               // +0x16: a received packet does; one the client makes for itself need not

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGadgetPacket), &EnbInterfaceProcess.Gadget, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGadgetPacket>(Table);
        self->OwnsName = true;
        EnbPacketReader.Bytes(from, &self->Size, 2);
        EnbPacketReader.Bytes(from, &self->Function, 4);
        self->Name = EnbPacketReader.CountedText(from, &self->Size);
        return &self->Base;
    }

    /// <summary>008879F0 with 00887AF0.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGadgetPacket*)packet;
        if (self->Name != null && self->OwnsName) EnbRetailHeap.FreeMemory(self->Name);
        return EnbPacketBase.Delete(packet, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbGadgetPacket*)self)->Size + 6;     // 00887C10
}

/// <summary>0x69 Click Indicator (constructor 0087E870, table 00B0A080).</summary>
public unsafe struct EnbClickIndicatorPacket
{
    public EnbPacket Base;
    public byte TurnOn;                 // +0x0C
    public int ObjId;                   // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbClickIndicatorPacket), &EnbInterfaceProcess.ClickIndicator, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbClickIndicatorPacket>(Table);
        EnbPacketReader.Bytes(from, &self->TurnOn, 1);
        EnbPacketReader.Bytes(from, &self->ObjId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 5;      // 0087E9E0
}

/// <summary>0x6A Client Sound (constructor 008A5050, table 00B0BAA8): the size of the name, the name, the channel and whether it waits. Not as in
/// retail: a 0 is put behind the name; a size the frame does not hold is refused; and without a name the pointer is 0, where retail leaves in it
/// what the block held and frees that.</summary>
public unsafe struct EnbSoundPacket
{
    public EnbPacket Base;
    public byte* SoundName;             // +0x0C
    public int SoundNameSize;           // +0x10
    public int Channel;                 // +0x14
    public byte Queue;                  // +0x18

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSoundPacket), &EnbInterfaceProcess.Sound, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSoundPacket>(Table);
        self->SoundName = null;
        EnbPacketReader.Bytes(from, &self->SoundNameSize, 4);
        self->SoundNameSize = EnbPacketReader.Within(from, self->SoundNameSize);
        if (self->SoundNameSize != 0)
        {
            self->SoundName = (byte*)EnbRetailHeap.AllocateMemory((uint)self->SoundNameSize + 1);
            EnbPacketReader.Bytes(from, self->SoundName, self->SoundNameSize);
            self->SoundName[self->SoundNameSize] = 0;
        }
        EnbPacketReader.Bytes(from, &self->Channel, 4);
        EnbPacketReader.Bytes(from, &self->Queue, 1);
        return &self->Base;
    }

    /// <summary>008A4FE0 with 008A5010.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbSoundPacket*)self)->SoundName);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbSoundPacket*)self)->SoundNameSize + 9;     // 008A5220
}

/// <summary>0x6B Client Sound Command (constructor 008A5320, table 00B0BAD8).</summary>
public unsafe struct EnbSoundCommandPacket
{
    public EnbPacket Base;
    public int Command;                 // +0x0C
    public int Channel;                 // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSoundCommandPacket), &EnbInterfaceProcess.SoundCommand, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSoundCommandPacket>(Table);
        EnbPacketReader.Bytes(from, &self->Command, 4);
        EnbPacketReader.Bytes(from, &self->Channel, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008A5490
}

/// <summary>0x7F Manufacture Set ManufactureID (constructor 0089C1C0, table 00B0B224): in network order.</summary>
public unsafe struct EnbManufactureSetPacket
{
    public EnbPacket Base;
    public uint ManufactureId;          // +0x0C: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbManufactureSetPacket), &EnbInterfaceProcess.ManufactureSet, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbManufactureSetPacket>(Table);
        self->ManufactureId = 0;
        EnbPacketReader.Network32(from, &self->ManufactureId);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 0089C310
}

/// <summary>0x8C Loot Hulk Permission (constructor 00873830, table 00B09AE4): in network order.</summary>
public unsafe struct EnbLootHulkPermissionPacket
{
    public EnbPacket Base;
    public uint HulkGameId;             // +0x0C: -1 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbLootHulkPermissionPacket), &EnbInterfaceProcess.LootHulk, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbLootHulkPermissionPacket>(Table);
        self->HulkGameId = uint.MaxValue;
        EnbPacketReader.Network32(from, &self->HulkGameId);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00873980
}

/// <summary>0x91 Incapacitance Rescue Confirmation (constructor 008734E0, table 00B09AB4): a text with its 0.</summary>
public unsafe struct EnbRescueConfirmationPacket
{
    public EnbPacket Base;
    public EnbHeapString Text;          // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRescueConfirmationPacket), &EnbInterfaceProcess.RescueConfirmation, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRescueConfirmationPacket>(Table);
        self->Text.Construct();
        EnbPacketReader.CStringInto(from, &self->Text);
        return &self->Base;
    }

    /// <summary>00873440 with 00873470.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbRescueConfirmationPacket*)self)->Text.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => (int)((EnbRescueConfirmationPacket*)self)->Text.Length + 1;     // 00873720
}
