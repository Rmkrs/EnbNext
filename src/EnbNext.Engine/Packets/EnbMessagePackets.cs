using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The messages of the server: 0x1D, 0x1E, 0x20, 0x21, 0x22, 0x23, 0x24, 0x5F. The names of the fields are those of retail's log texts
// (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>0x1D Message_String (constructor 0089E310, table 00B0B444) and 0x1E Group_Action (00888890, 00B0A734), which read the same: a
/// length, a number of one byte and that many characters.</summary>
public unsafe struct EnbMessageStringPacket
{
    public EnbPacket Base;
    public byte* Text;                  // +0x0C
    public short TextSize;              // +0x10
    public byte Number;                 // +0x12: the colour of 0x1D, the kind of 0x1E
    public bool OwnsText;               // +0x13: 1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbMessageStringPacket), &EnbMessageProcess.MessageString, &BodySize, &Delete);
    /// <summary>The table of 0x1E.</summary>
    public static readonly EnbPacketVt* GroupTable = EnbPacketBase.MakeTable(typeof(EnbMessageStringPacket), &EnbMessageProcess.GroupAction, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from, EnbPacketVt* table)
    {
        var self = EnbPacketBase.Create<EnbMessageStringPacket>(table);
        self->OwnsText = true;
        EnbPacketReader.Bytes(from, &self->TextSize, 2);
        EnbPacketReader.Bytes(from, &self->Number, 1);
        self->Text = EnbPacketReader.CountedText(from, &self->TextSize);
        return &self->Base;
    }

    /// <summary>0089E1D0 with 0089E3E0; 00888750 with 00888960.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbMessageStringPacket*)packet;
        if (self->Text != null && self->OwnsText) EnbRetailHeap.FreeMemory(self->Text);
        return EnbPacketBase.Delete(packet, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbMessageStringPacket*)self)->TextSize + 3;     // 0089E500, 00888A80
}

/// <summary>0x20, 0x21 and 0x22, a line of text by its priority, for the queue and in front (one constructor, 0089D8A0; the factory writes
/// the table 00B09760, 00B09724 or 00B096E8 after it).</summary>
public unsafe struct EnbMessageLinePacket
{
    public EnbPacket Base;
    public byte* Text;                  // +0x0C: 0 before it is read
    public byte* EphemeralType;         // +0x10: 0 before it is read
    public int TimeMs;                  // +0x14: 0 before it is read
    public int DisplayPriority;         // +0x18: 0 before it is read

    public static readonly EnbPacketVt* PriorityTable = MakeTable(&EnbMessageProcess.PriorityLine);
    /// <summary>The table of 0x21.</summary>
    public static readonly EnbPacketVt* QueueTable = MakeTable(&EnbMessageProcess.QueueLine);
    /// <summary>The table of 0x22.</summary>
    public static readonly EnbPacketVt* PushTable = MakeTable(&EnbMessageProcess.PushLine);

    private static EnbPacketVt* MakeTable(delegate*<EnbPacket*, object, bool> process) => EnbPacketBase.MakeTable(typeof(EnbMessageLinePacket), process, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from, EnbPacketVt* table)
    {
        var self = EnbPacketBase.Create<EnbMessageLinePacket>(table);
        self->TimeMs = 0;
        self->DisplayPriority = 0;
        self->Text = EnbPacketReader.CString(from);
        self->EphemeralType = EnbPacketReader.CString(from);
        EnbPacketReader.Bytes(from, &self->TimeMs, 4);
        EnbPacketReader.Bytes(from, &self->DisplayPriority, 4);
        return &self->Base;
    }

    /// <summary>0086E700, 0086E790 and 0086E820, each with 0089D970.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbMessageLinePacket*)packet;
        EnbRetailHeap.FreeMemory(self->Text);
        EnbRetailHeap.FreeMemory(self->EphemeralType);
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>0089DAB0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbMessageLinePacket*)packet;
        return EnbPacketWriter.CStringSize(self->EphemeralType) + EnbPacketWriter.CStringSize(self->Text) + 8;
    }
}

/// <summary>0x23 SuperLine (constructor 0089DEB0, table 00B0B410).</summary>
public unsafe struct EnbSuperLinePacket
{
    public EnbPacket Base;
    public byte* Text;                  // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSuperLinePacket), &EnbMessageProcess.SuperLine, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSuperLinePacket>(Table);
        self->Text = EnbPacketReader.CString(from);
        return &self->Base;
    }

    /// <summary>0089DE80 with 0089DF40.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbSuperLinePacket*)self)->Text);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => EnbPacketWriter.CStringSize(((EnbSuperLinePacket*)self)->Text);     // 0089E050
}

/// <summary>0x24 ClearMessageLine (constructor 0089DC60, table 00B0B3E0): nothing is read.</summary>
public unsafe struct EnbClearMessageLinePacket
{
    public EnbPacket Base;

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbClearMessageLinePacket), &EnbMessageProcess.ClearLines, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from) => &EnbPacketBase.Create<EnbClearMessageLinePacket>(Table)->Base;

    private static int BodySize(EnbPacket* self) => 0;      // 0089DD40
}

/// <summary>0x5F Message_Chatstream (constructor 0089D3F0, table 00B0B374).</summary>
public unsafe struct EnbMessageChatPacket
{
    public EnbPacket Base;
    public byte* Text;                  // +0x0C
    public short TextSize;              // +0x10
    public int ShipId;                  // +0x14
    public byte Colour;                 // +0x18
    public bool OwnsText;               // +0x19: 1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbMessageChatPacket), &EnbSocialProcess.ChatStream, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbMessageChatPacket>(Table);
        self->OwnsText = true;
        EnbPacketReader.Bytes(from, &self->TextSize, 2);
        EnbPacketReader.Bytes(from, &self->Colour, 1);
        EnbPacketReader.Bytes(from, &self->ShipId, 4);
        self->Text = EnbPacketReader.CountedText(from, &self->TextSize);
        return &self->Base;
    }

    /// <summary>0089D3C0 with 0089D4D0.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbMessageChatPacket*)packet;
        if (self->OwnsText && self->Text != null) EnbRetailHeap.FreeMemory(self->Text);
        return EnbPacketBase.Delete(packet, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbMessageChatPacket*)self)->TextSize + 7;       // 0089D600
}
