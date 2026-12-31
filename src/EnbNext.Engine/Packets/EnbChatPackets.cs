using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The lists and errors of the chat, the answers to a call for help and the actions to confirm: 0xA4, 0xA6, 0xBD, 0xBE, 0xBF. The names of
// the fields are those of retail's log texts (vt+0x10) where these say them. A field without a comment "never set" is read from the frame in
// the order of the constructor.

/// <summary>0xA4 ClientChatList (constructor 00879850, table 00B09EA0): a number, a text and two lists of texts, counted in the client's order.
/// Not as in retail: a count the frame cannot hold, at two bytes a text, is refused before there is room for it.</summary>
public unsafe struct EnbChatListPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C: -1 before it is read
    public EnbHeapString Text10;        // +0x10
    public EnbHeapVector<EnbHeapString> Texts20;    // +0x20
    public EnbHeapVector<EnbHeapString> Texts30;    // +0x30

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbChatListPacket), &EnbServerChatProcess.ChatList, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbChatListPacket>(Table);
        self->Field0C = -1;
        self->Text10.Construct();
        self->Texts20.Construct();
        self->Texts30.Construct();
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.SharedString(from, &self->Text10);
        ReadTexts(from, &self->Texts20);
        ReadTexts(from, &self->Texts30);
        return &self->Base;
    }

    private static void ReadTexts(EnbPacketEnvelope* from, EnbHeapVector<EnbHeapString>* texts)
    {
        int count = 0;
        EnbPacketReader.Bytes(from, &count, 4);
        count = EnbPacketReader.EntriesWithin(from, count, 2);
        texts->Reserve(count);
        for (int i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbHeapString text = default;
            text.Construct();
            EnbPacketReader.SharedString(from, &text);
            texts->Append(&text, &Copy, &Destruct);
            text.Destruct();
        }
    }

    private static void Copy(EnbHeapString* to, EnbHeapString* from) => to->ConstructCopy(in *from);
    private static void Destruct(EnbHeapString* text) => text->Destruct();

    /// <summary>00879700 with 00879730.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbChatListPacket*)packet;
        self->Texts30.Destruct(&Destruct);
        self->Texts20.Destruct(&Destruct);
        self->Text10.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>00879D60.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbChatListPacket*)packet;
        int size = EnbPacketWriter.SharedStringSize(&self->Text10) + 8;
        for (var text = self->Texts20.First; text != self->Texts20.Last; text++) size += EnbPacketWriter.SharedStringSize(text);
        size += 4;
        for (var text = self->Texts30.First; text != self->Texts30.Last; text++) size += EnbPacketWriter.SharedStringSize(text);
        return size;
    }
}

/// <summary>0xA6 ClientChatError (constructor 0087A560, table 00B09ED0).</summary>
public unsafe struct EnbChatErrorPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C: 1 before it is read
    public int Field10;                 // +0x10: -1 before it is read
    public EnbHeapString Text14;        // +0x14
    public EnbHeapString Text24;        // +0x24
    public EnbHeapString Text34;        // +0x34

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbChatErrorPacket), &EnbServerChatProcess.ChatError, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbChatErrorPacket>(Table);
        self->Field0C = 1;
        self->Field10 = -1;
        self->Text14.Construct();       // each assigned the empty text at 00BDA908
        self->Text24.Construct();
        self->Text34.Construct();
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &self->Field10, 4);
        EnbPacketReader.SharedString(from, &self->Text14);
        EnbPacketReader.SharedString(from, &self->Text24);
        EnbPacketReader.SharedString(from, &self->Text34);
        return &self->Base;
    }

    /// <summary>0087A450 with 0087A480.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbChatErrorPacket*)packet;
        self->Text34.Destruct();
        self->Text24.Destruct();
        self->Text14.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>0087A8A0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbChatErrorPacket*)packet;
        return 8 + EnbPacketWriter.SharedStringSize(&self->Text14) + EnbPacketWriter.SharedStringSize(&self->Text24) + EnbPacketWriter.SharedStringSize(&self->Text34);
    }
}

/// <summary>0xBD CTA_Response (constructor 0086F3C0, table 00B0980C).</summary>
public unsafe struct EnbCtaResponsePacket
{
    public EnbPacket Base;
    public int AvatarId;                // +0x0C: -1 before it is read
    public int RequestType;             // +0x10: -1 before it is read
    public byte Success;                // +0x14: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbCtaResponsePacket), &EnbSocialProcess.CallForGroup, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbCtaResponsePacket>(Table);
        self->Success = 0;
        self->AvatarId = -1;
        self->RequestType = -1;
        EnbPacketReader.Bytes(from, &self->AvatarId, 4);
        EnbPacketReader.Bytes(from, &self->RequestType, 4);
        EnbPacketReader.Bytes(from, &self->Success, 1);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 9;      // 0086F590
}

/// <summary>0xBE Confirmed Action Offer (constructor 00870650, table 00B0989C): the type comes first, both numbers in network order.</summary>
public unsafe struct EnbConfirmedActionOfferPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C: 0 before it is read
    public EnbHeapString Message;       // +0x10
    public uint Type;                   // +0x20: 0 when the frame has nothing for it

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbConfirmedActionOfferPacket), &EnbSocialProcess.OfferAction, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbConfirmedActionOfferPacket>(Table);
        self->Id = 0;
        self->Message.Construct();
        uint type = 0;                  // retail's local, which nothing has written before
        EnbPacketReader.Network32(from, &type);
        self->Type = type;
        EnbPacketReader.Network32(from, &self->Id);
        EnbPacketReader.SharedString(from, &self->Message);
        return &self->Base;
    }

    /// <summary>008705B0 with 008705E0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbConfirmedActionOfferPacket*)self)->Message.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => EnbPacketWriter.SharedStringSize(&((EnbConfirmedActionOfferPacket*)self)->Message) + 8;    // 008708E0
}

/// <summary>0xBF Confirmed Action Timeout (constructor 008709E0, table 00B098CC): as 0xBE without the message.</summary>
public unsafe struct EnbConfirmedActionTimeoutPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C: 0 before it is read
    public uint Type;                   // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbConfirmedActionTimeoutPacket), &EnbSocialProcess.EndAction, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbConfirmedActionTimeoutPacket>(Table);
        self->Id = 0;
        uint type = (uint)(nuint)from;  // read over the argument, the envelope's address
        EnbPacketReader.Network32(from, &type);
        self->Type = type;
        EnbPacketReader.Network32(from, &self->Id);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 00870B70
}
