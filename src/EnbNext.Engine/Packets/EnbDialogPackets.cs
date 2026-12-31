using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// Dialogs, emotes, the events of the chat and the player's notes: 0x60, 0x62, 0xA2, 0xA5, 0xB7, 0xB8. The names of the fields are those
// of retail's log texts (vt+0x10) where these say them. A field without a comment "never set" is read from the frame in the order of the
// constructor.

/// <summary>0x60 Message_Time (constructor 0089E6A0, table 00B0B474): the colour comes first.</summary>
public unsafe struct EnbMessageTimePacket
{
    public EnbPacket Base;
    public int Time;                    // +0x0C
    public byte Colour;                 // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbMessageTimePacket), &EnbMessageProcess.MessageTime, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbMessageTimePacket>(Table);
        EnbPacketReader.Bytes(from, &self->Colour, 1);
        EnbPacketReader.Bytes(from, &self->Time, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 5;      // 0089E830
}

/// <summary>0x62 Dialog (constructor 00881410, table 00B0A260).</summary>
public unsafe struct EnbDialogPacket
{
    public EnbPacket Base;
    public byte* Text;                  // +0x0C
    public int Type;                    // +0x10
    public short TextSize;              // +0x14

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbDialogPacket), &EnbMessageProcess.Dialog, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbDialogPacket>(Table);
        EnbPacketReader.Bytes(from, &self->TextSize, 2);
        EnbPacketReader.Bytes(from, &self->Type, 4);
        self->Text = EnbPacketReader.CountedText(from, &self->TextSize);
        return &self->Base;
    }

    /// <summary>008813E0 with 008814E0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbDialogPacket*)self)->Text);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbDialogPacket*)self)->TextSize + 6;    // 00881600
}

/// <summary>0xA2 NotifyEmote (constructor 00886380, table 00B0A55C): the id in network order, the emote not.</summary>
public unsafe struct EnbNotifyEmotePacket
{
    public EnbPacket Base;
    public uint GameId;                 // +0x0C
    public int Emote;                   // +0x10
    public int Slot18;                  // +0x14: what vt+0x18 answers; -1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNotifyEmotePacket), &EnbSocialProcess.NotifyEmote, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNotifyEmotePacket>(Table);
        self->Slot18 = -1;
        EnbPacketReader.Network32(from, &self->GameId);
        EnbPacketReader.Bytes(from, &self->Emote, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008864F0
}

/// <summary>0xA5 ClientChatEvent (constructor 008790B0, table 00B09E70): two numbers, six texts and a block with its size. Not as in
/// retail: a size the frame does not hold is refused, and the packet has no block.</summary>
public unsafe struct EnbChatEventPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C: 0 before it is read
    public int Field10;                 // +0x10: 0 before it is read
    public EnbHeapString Text14;        // +0x14
    public EnbHeapString Text24;        // +0x24
    public EnbHeapString Text34;        // +0x34
    public EnbHeapString Text44;        // +0x44
    public EnbHeapString Text54;        // +0x54
    public EnbHeapString Text64;        // +0x64
    public byte* Data;                  // +0x74: 0 without a block
    public int DataSize;                // +0x78: 0 before it is read
    public bool OwnsData;               // +0x7C: there is a block

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbChatEventPacket), &EnbServerChatProcess.ChatEvent, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbChatEventPacket>(Table);
        self->Field0C = 0;
        self->Field10 = 0;
        self->Text14.Construct();
        self->Text24.Construct();
        self->Text34.Construct();
        self->Text44.Construct();
        self->Text54.Construct();
        self->Text64.Construct();
        self->Data = null;
        self->DataSize = 0;
        self->OwnsData = false;
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &self->Field10, 4);
        EnbPacketReader.SharedString(from, &self->Text14);
        EnbPacketReader.SharedString(from, &self->Text24);
        EnbPacketReader.SharedString(from, &self->Text34);
        EnbPacketReader.SharedString(from, &self->Text44);
        EnbPacketReader.SharedString(from, &self->Text54);
        EnbPacketReader.SharedString(from, &self->Text64);
        EnbPacketReader.Bytes(from, &self->DataSize, 4);
        self->DataSize = EnbPacketReader.Within(from, self->DataSize);
        if (self->DataSize == 0) return &self->Base;
        self->OwnsData = true;
        self->Data = (byte*)EnbRetailHeap.AllocateMemory((uint)self->DataSize);
        EnbPacketReader.Bytes(from, self->Data, self->DataSize);
        return &self->Base;
    }

    /// <summary>00879080 with 00879280.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbChatEventPacket*)packet;
        if (self->OwnsData && self->Data != null) EnbRetailHeap.FreeMemory(self->Data);
        self->Text64.Destruct();
        self->Text54.Destruct();
        self->Text44.Destruct();
        self->Text34.Destruct();
        self->Text24.Destruct();
        self->Text14.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>00879570.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbChatEventPacket*)packet;
        return 8 + EnbPacketWriter.SharedStringSize(&self->Text14) + EnbPacketWriter.SharedStringSize(&self->Text24) + EnbPacketWriter.SharedStringSize(&self->Text34)
            + EnbPacketWriter.SharedStringSize(&self->Text44) + EnbPacketWriter.SharedStringSize(&self->Text54) + EnbPacketWriter.SharedStringSize(&self->Text64)
            + self->DataSize + 4;
    }
}

/// <summary>A note in 0xB7 (0x4C bytes): its number, another one, and its title.</summary>
public unsafe struct EnbNoteEntry
{
    public uint Field00;                // +0x00
    public uint Field04;                // +0x04
    public fixed byte Title[0x41];      // +0x08; the three bytes behind it are not read
}

/// <summary>An element of the MSVC 6 library's std::list (0x54 bytes with a note in it).</summary>
public unsafe struct EnbNoteNode
{
    public EnbNoteNode* Next;           // +0x00
    public EnbNoteNode* Previous;       // +0x04
    public EnbNoteEntry Note;           // +0x08
}

/// <summary>0xB7 NoteList (constructor 0087EB30, table 00B0A0B0): notes as long as the frame has 0x4C bytes more. A note takes only 0x49 of
/// them, so the last one is left out when nothing follows it. That is retail's slip.</summary>
public unsafe struct EnbNoteListPacket
{
    public EnbPacket Base;
    public byte Allocator;              // +0x0C: copied and never read
    public EnbNoteNode* Head;           // +0x10: the list's own node, whose note is never written
    public int Count;                   // +0x14

    private const int NoteSize = 0x4C;

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNoteListPacket), &EnbSocialProcess.NoteList, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNoteListPacket>(Table);
        var head = EnbRetailHeap.AllocateMemory<EnbNoteNode>();
        head->Next = head;
        head->Previous = head;
        self->Head = head;
        self->Count = 0;
        EnbNoteEntry note = default;
        while (from->Buffer.Length - from->Buffer.Position >= NoteSize)
        {
            EnbPacketReader.Network32(from, &note.Field00);
            EnbPacketReader.Network32(from, &note.Field04);
            EnbPacketReader.Bytes(from, note.Title, 0x41);
            var node = EnbRetailHeap.AllocateMemory<EnbNoteNode>();
            node->Next = head;
            node->Previous = head->Previous;
            head->Previous = node;
            node->Previous->Next = node;
            node->Note = note;
            self->Count++;
        }
        return &self->Base;
    }

    /// <summary>0087EB00 with 0087ECB0 and 0087F2A0.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbNoteListPacket*)packet;
        for (var node = self->Head->Next; node != self->Head;)
        {
            var next = node->Next;
            EnbRetailHeap.FreeMemory(node);
            node = next;
        }
        EnbRetailHeap.FreeMemory(self->Head);
        return EnbPacketBase.Delete(packet, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbNoteListPacket*)self)->Count * NoteSize;      // 0087EE40
}

/// <summary>0xB8 NoteContent (constructor 0087F020, table 00B0A0E0).</summary>
public unsafe struct EnbNoteContentPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C: 0 before it is read
    public fixed byte Title[0x41];      // +0x10
    public byte* Text;                  // +0x54

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNoteContentPacket), &EnbSocialProcess.NoteContent, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNoteContentPacket>(Table);
        self->Text = null;
        self->Field0C = 0;
        EnbPacketReader.Network32(from, &self->Field0C);
        EnbPacketReader.Bytes(from, self->Title, 0x41);
        self->Text = EnbPacketReader.CString(from);
        return &self->Base;
    }

    /// <summary>0087EFF0 with 0087F0E0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbNoteContentPacket*)self)->Text);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => EnbPacketWriter.CStringSize(((EnbNoteContentPacket*)self)->Text) + 0x45;    // 0087F1E0
}
