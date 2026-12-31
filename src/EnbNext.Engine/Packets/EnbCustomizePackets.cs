using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The looks of the ship and the pilot changed in a station, and what a pilot who calls for help is told: 0x81, 0x83, 0x85, 0x90. A field without a
// comment "never set" is read from the frame in the order of the constructor.

/// <summary>Twelve numbers in 0x81 (0x34 bytes in retail, constructor 008499C0, table 00B08C7C).</summary>
public unsafe struct EnbShipCustomizeData
{
    public EnbPacketPartVt* Vt;
    public fixed int Values[Count];     // +0x04
    public const int Count = 12;

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbShipCustomizeData));
        table->Read = &Read;            // Write 0084A1D0 is left out: no packet that is sent holds one
        table->Size = &Size;
        return table;
    }

    public static void Construct(EnbShipCustomizeData* self)
    {
        *self = default;
        self->Vt = Table;
    }

    private static void Read(void* part, EnbByteBuffer* from)       // 0084A210
    {
        for (int i = 0; i < Count; i++) from->Read(((EnbShipCustomizeData*)part)->Values + i, 4);
    }

    private static int Size(void* part) => 0x30;                    // 0084A250
}

/// <summary>Fourteen numbers in 0x83 (0x3C bytes in retail, constructor 008492F0, table 00B08C6C).</summary>
public unsafe struct EnbAvatarCustomizeData
{
    public EnbPacketPartVt* Vt;
    public fixed int Values[Count];     // +0x04
    public const int Count = 14;

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbAvatarCustomizeData));
        table->Read = &Read;            // Write 00849920 is left out: no packet that is sent holds one
        table->Size = &Size;
        return table;
    }

    public static void Construct(EnbAvatarCustomizeData* self)
    {
        *self = default;
        self->Vt = Table;
    }

    private static void Read(void* part, EnbByteBuffer* from)       // 00849960
    {
        for (int i = 0; i < Count; i++) from->Read(((EnbAvatarCustomizeData*)part)->Values + i, 4);
    }

    private static int Size(void* part) => 0x38;                    // 008499A0
}

/// <summary>0x81 Recustomize Ship Start (constructor 0089FB50, table 00B0B5C4).</summary>
public unsafe struct EnbRecustomizeShipStartPacket
{
    public EnbPacket Base;
    public EnbShipData Ship;            // +0x0C
    public EnbShipCustomizeData Customize;      // +0x16C
    public uint Field1A0;               // +0x1A0: 0 before it is read
    public uint Field1A4;               // +0x1A4
    public uint Field1A8;               // +0x1A8
    public uint Field1AC;               // +0x1AC
    public uint Field1B0;               // +0x1B0

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRecustomizeShipStartPacket), &EnbCustomizeProcess.ShipStart, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRecustomizeShipStartPacket>(Table);
        EnbShipData.Construct(&self->Ship);
        EnbShipCustomizeData.Construct(&self->Customize);
        self->Field1A0 = 0;
        EnbPacketReader.PartOrNothing(from, &self->Ship);
        EnbPacketReader.PartOrNothing(from, &self->Customize);
        EnbPacketReader.Network32(from, &self->Field1A0);
        EnbPacketReader.Network32(from, &self->Field1A4);
        EnbPacketReader.Network32(from, &self->Field1A8);
        EnbPacketReader.Network32(from, &self->Field1AC);
        EnbPacketReader.Network32(from, &self->Field1B0);
        return &self->Base;
    }

    /// <summary>008A0160.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbRecustomizeShipStartPacket*)packet;
        return self->Ship.Vt->Size(&self->Ship) + 0x14 + self->Customize.Vt->Size(&self->Customize);
    }
}

/// <summary>0x83 Recustomize Avatar Start (constructor 008A0710, table 00B0B624).</summary>
public unsafe struct EnbRecustomizeAvatarStartPacket
{
    public EnbPacket Base;
    public EnbAvatarCustomizeData Customize;    // +0x0C
    public uint Field48;                // +0x48: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRecustomizeAvatarStartPacket), &EnbCustomizeProcess.AvatarStart, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRecustomizeAvatarStartPacket>(Table);
        EnbAvatarCustomizeData.Construct(&self->Customize);
        self->Field48 = 0;
        EnbPacketReader.PartOrNothing(from, &self->Customize);
        EnbPacketReader.Network32(from, &self->Field48);
        return &self->Base;
    }

    /// <summary>008A0990.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbRecustomizeAvatarStartPacket*)packet;
        return self->Customize.Vt->Size(&self->Customize) + 4;
    }
}

/// <summary>0x85 Recustomize Avatar Update (constructor 008A0F20, table 00B0B684): the looks, then whose.</summary>
public unsafe struct EnbRecustomizeAvatarUpdatePacket
{
    public EnbPacket Base;
    public EnbAvatarData Avatar;        // +0x0C
    public uint Field118;               // +0x118: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRecustomizeAvatarUpdatePacket), &EnbCustomizeProcess.AvatarUpdate, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRecustomizeAvatarUpdatePacket>(Table);
        EnbAvatarData.Construct(&self->Avatar);
        self->Field118 = 0;
        EnbPacketReader.PartOrNothing(from, &self->Avatar);
        EnbPacketReader.Network32(from, &self->Field118);
        return &self->Base;
    }

    /// <summary>008A0FF0 with 008A1020.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbRecustomizeAvatarUpdatePacket*)self)->Avatar.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>008A1480.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbRecustomizeAvatarUpdatePacket*)packet;
        return self->Avatar.Vt->Size(&self->Avatar) + 4;
    }
}

/// <summary>0x90 Incapacitance Details (constructor 00872A80, table 00B09A84): a text, somebody's looks, and seven more texts.</summary>
public unsafe struct EnbIncapacitanceDetailsPacket
{
    public EnbPacket Base;
    public EnbHeapString Text0C;        // +0x0C
    public EnbAvatarData Avatar;        // +0x1C
    public EnbHeapString Text128;       // +0x128
    public EnbHeapString Text138;       // +0x138
    public EnbHeapString Text148;       // +0x148
    public EnbHeapString Text158;       // +0x158
    public EnbHeapString Text168;       // +0x168
    public EnbHeapString Text178;       // +0x178
    public EnbHeapString Text188;       // +0x188

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbIncapacitanceDetailsPacket), &EnbCustomizeProcess.Incapacitated, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbIncapacitanceDetailsPacket>(Table);
        self->Text0C.Construct();
        EnbAvatarData.Construct(&self->Avatar);
        self->Text128.Construct();
        self->Text138.Construct();
        self->Text148.Construct();
        self->Text158.Construct();
        self->Text168.Construct();
        self->Text178.Construct();
        self->Text188.Construct();
        EnbPacketReader.CStringInto(from, &self->Text0C);           // each through 00872E30
        EnbPacketReader.Part(from, &self->Avatar);
        EnbPacketReader.CStringInto(from, &self->Text128);
        EnbPacketReader.CStringInto(from, &self->Text138);
        EnbPacketReader.CStringInto(from, &self->Text148);
        EnbPacketReader.CStringInto(from, &self->Text158);
        EnbPacketReader.CStringInto(from, &self->Text168);
        EnbPacketReader.CStringInto(from, &self->Text178);
        EnbPacketReader.CStringInto(from, &self->Text188);
        return &self->Base;
    }

    /// <summary>00872840 with 00872870.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbIncapacitanceDetailsPacket*)packet;
        self->Text188.Destruct();
        self->Text178.Destruct();
        self->Text168.Destruct();
        self->Text158.Destruct();
        self->Text148.Destruct();
        self->Text138.Destruct();
        self->Text128.Destruct();
        self->Avatar.Destruct();
        self->Text0C.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>00873100.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbIncapacitanceDetailsPacket*)packet;
        return self->Avatar.Vt->Size(&self->Avatar) + EnbPacketWriter.CStringSize(self->Text188.CStr()) + EnbPacketWriter.CStringSize(self->Text178.CStr())
            + EnbPacketWriter.CStringSize(self->Text168.CStr()) + EnbPacketWriter.CStringSize(self->Text158.CStr()) + EnbPacketWriter.CStringSize(self->Text148.CStr())
            + EnbPacketWriter.CStringSize(self->Text138.CStr()) + EnbPacketWriter.CStringSize(self->Text128.CStr()) + EnbPacketWriter.CStringSize(self->Text0C.CStr());
    }
}
