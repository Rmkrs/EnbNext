using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

// Trade, the lounge, the search for members, talk trees, hull upgrades and the lists of verbs: 0x1F, 0x52, 0x53, 0x54, 0x56, 0x59, 0x5B, 0x5C. The
// names of the fields are those of retail's log texts (vt+0x10) where these say them. A field without a comment "never set" is read from the frame
// in the order of the constructor. Not as in retail, for every count here: one that the frame cannot hold is refused, reported, and there are no
// entries.

/// <summary>0x1F Trade_Action (constructor 008AB370, table 00B0C018).</summary>
public unsafe struct EnbTradePacket
{
    public EnbPacket Base;
    public int PartnerId;               // +0x0C
    public byte Type;                   // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbTradePacket), &EnbTradeProcess.Trade, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbTradePacket>(Table);
        EnbPacketReader.Bytes(from, &self->PartnerId, 4);
        EnbPacketReader.Bytes(from, &self->Type, 1);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 5;      // 008AB4E0
}

/// <summary>An entry of the first list of 0x52 (0x1C bytes).</summary>
public unsafe struct EnbLoungeEntry1C
{
    public int Field00;
    public int Field04;
    public int Field08;
    public int Field0C;
    public fixed float Field10[3];
}

/// <summary>An entry of the second list of 0x52 (0x10 bytes).</summary>
public struct EnbLoungeEntry10
{
    public int Field00;
    public int Field04;
    public int Field08;
    public int Field0C;
}

/// <summary>Somebody in the lounge (0x134 bytes in retail): five numbers, a text and the looks.</summary>
public unsafe struct EnbLoungeNpc
{
    public int Field00;
    public int Field04;
    public int Field08;
    public int Field0C;
    public int Field10;
    public EnbHeapString Text14;        // +0x14
    public int TextSize;                // +0x24
    public EnbAvatarData Avatar;        // +0x28

    /// <summary>0041425E, as 00899740 calls it.</summary>
    internal static void Copy(EnbLoungeNpc* to, EnbLoungeNpc* from)
    {
        *to = *from;
        to->Text14.ConstructCopy(in from->Text14);
        to->Avatar.Text.ConstructCopy(in from->Avatar.Text);
    }

    /// <summary>00897F40.</summary>
    internal static void Destruct(EnbLoungeNpc* self)
    {
        self->Avatar.Destruct();
        self->Text14.Destruct();
    }
}

/// <summary>0x52 LoungeNPC (constructor 008978D0, table 00B0AFE4): a number and three lists, each with its count.</summary>
public unsafe struct EnbLoungeNpcPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C
    public EnbHeapVector<EnbLoungeEntry1C> List10;  // +0x10
    public EnbHeapVector<EnbLoungeEntry10> List20;  // +0x20
    public EnbHeapVector<EnbLoungeNpc> Npcs;        // +0x30

    // What each entry takes of the frame; that of an NPC without its two texts. And what retail's stack has for the text of one: behind these
    // bytes lie its exception frame and the address it returns to.
    private const int Size1C = 0x1C, Size10 = 0x10, NpcSize = 0x18 + 0xF1, TextRoom = 0x134;

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbLoungeNpcPacket), &EnbStationProcess.Lounge, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbLoungeNpcPacket>(Table);
        self->List10.Construct();
        self->List20.Construct();
        self->Npcs.Construct();
        int count = 0;                  // one local for the three: a count that is missing is the one before
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &count, 4);
        count = EnbPacketReader.EntriesWithin(from, count, Size1C);
        self->List10.Reserve(count);
        for (int i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbLoungeEntry1C entry = default;
            EnbPacketReader.Bytes(from, &entry.Field00, 4);
            EnbPacketReader.Bytes(from, &entry.Field04, 4);
            EnbPacketReader.Bytes(from, &entry.Field08, 4);
            EnbPacketReader.Bytes(from, &entry.Field0C, 4);
            EnbPacketReader.Bytes(from, entry.Field10, 0xC);
            self->List10.Append(&entry);
        }
        EnbPacketReader.Bytes(from, &count, 4);
        count = EnbPacketReader.EntriesWithin(from, count, Size10);
        self->List20.Reserve(count);
        for (int i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbLoungeEntry10 entry = default;
            EnbPacketReader.Bytes(from, &entry.Field00, 4);
            EnbPacketReader.Bytes(from, &entry.Field04, 4);
            EnbPacketReader.Bytes(from, &entry.Field08, 4);
            EnbPacketReader.Bytes(from, &entry.Field0C, 4);
            self->List20.Append(&entry);
        }
        EnbPacketReader.Bytes(from, &count, 4);
        count = EnbPacketReader.EntriesWithin(from, count, NpcSize);
        self->Npcs.Reserve(count);
        // Retail puts in all of them first, copies of one on its stack whose numbers nothing has written, and then reads into each. Here only those the frame has something of.
        EnbLoungeNpc empty = default;
        empty.Text14.Construct();
        EnbAvatarData.Construct(&empty.Avatar);
        for (int i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            self->Npcs.Append(&empty, &EnbLoungeNpc.Copy);
            Read(from, self->Npcs.Last - 1);
        }
        EnbLoungeNpc.Destruct(&empty);
        return &self->Base;
    }

    private static void Read(EnbPacketEnvelope* from, EnbLoungeNpc* npc)
    {
        EnbPacketReader.Bytes(from, &npc->Field00, 4);
        EnbPacketReader.Bytes(from, &npc->Field04, 4);
        EnbPacketReader.Bytes(from, &npc->Field08, 4);
        EnbPacketReader.Bytes(from, &npc->Field0C, 4);
        EnbPacketReader.Bytes(from, &npc->Field10, 4);
        EnbPacketReader.Bytes(from, &npc->TextSize, 4);
        // Not as in retail: it reads any length into a buffer on its stack.
        npc->TextSize = EnbPacketReader.Within(from, (uint)npc->TextSize < TextRoom ? npc->TextSize : -1);
        if (npc->TextSize != 0)
        {
            byte* text = stackalloc byte[TextRoom];
            EnbFrameTexts.Text(from->Buffer.Position, npc->TextSize); // Next's own
            EnbPacketReader.Bytes(from, text, npc->TextSize);
            text[npc->TextSize] = 0;
            npc->Text14.Assign(text);
        }
        EnbPacketReader.PartOrNothing(from, &npc->Avatar);
    }

    /// <summary>008978A0 with 00897FE0.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbLoungeNpcPacket*)packet;
        self->Npcs.Destruct(&EnbLoungeNpc.Destruct);
        self->List20.Destruct();
        self->List10.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>008983D0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbLoungeNpcPacket*)packet;
        int size = 8 + self->List10.Count * Size1C + 4 + self->List20.Count * Size10 + 4;
        for (var npc = self->Npcs.First; npc != self->Npcs.Last; npc++) size += 0x18 + npc->TextSize + npc->Avatar.Vt->Size(&npc->Avatar);
        return size;
    }
}

/// <summary>A player that 0x53 found: four numbers in a block of their own.</summary>
public struct EnbFoundMember
{
    public uint Field00;
    public uint Field04;
    public uint Field08;
    public uint Field0C;
}

/// <summary>An element of the MSVC 6 library's std::list (0x0C bytes in retail) with the pointer to a player.</summary>
public unsafe struct EnbFoundMemberNode
{
    public EnbFoundMemberNode* Next;    // +0x00
    public EnbFoundMemberNode* Previous;    // +0x04
    public EnbFoundMember* Member;      // +0x08
}

/// <summary>0x53 FindMember (constructor 00886710, table 00B0A58C): the count in the client's order, the players' numbers in network order.</summary>
public unsafe struct EnbFindMemberPacket
{
    public EnbPacket Base;
    public int NumPlayers;              // +0x0C
    public byte Allocator;              // +0x10: copied and never read
    public EnbFoundMemberNode* Head;    // +0x14: the list's own node, whose player is never written
    public int Count;                   // +0x18

    private const int MemberSize = 0x10;

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbFindMemberPacket), &EnbStationProcess.Found, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbFindMemberPacket>(Table);
        var head = EnbRetailHeap.AllocateMemory<EnbFoundMemberNode>();
        head->Next = head;
        head->Previous = head;
        self->Head = head;
        self->Count = 0;
        EnbPacketReader.Bytes(from, &self->NumPlayers, 4);
        self->NumPlayers = EnbPacketReader.EntriesWithin(from, self->NumPlayers, MemberSize);
        for (int i = 0; i < self->NumPlayers; i++)
        {
            var member = EnbRetailHeap.AllocateMemory<EnbFoundMember>();
            *member = default;          // what the frame has no bytes for is 0; retail has what the block held
            EnbPacketReader.Network32(from, &member->Field00);
            EnbPacketReader.Network32(from, &member->Field04);
            EnbPacketReader.Network32(from, &member->Field08);
            EnbPacketReader.Network32(from, &member->Field0C);
            var node = EnbRetailHeap.AllocateMemory<EnbFoundMemberNode>();
            node->Next = head;
            node->Previous = head->Previous;
            head->Previous = node;
            node->Previous->Next = node;
            node->Member = member;
            self->Count++;
        }
        return &self->Base;
    }

    /// <summary>00886640 with 00886890: a count that is not the list's is reported; the players, then the nodes.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbFindMemberPacket*)packet;
        if (self->NumPlayers != self->Count) EnbRetailReport.ReportAssertionFailure(0x00BB44D0, 0x00BB44FC, 0x27);
        for (var node = self->Head->Next; node != self->Head; node = node->Next) EnbRetailHeap.FreeMemory(node->Member);
        for (var node = self->Head->Next; node != self->Head;)
        {
            var next = node->Next;
            EnbRetailHeap.FreeMemory(node);
            node = next;
        }
        EnbRetailHeap.FreeMemory(self->Head);
        return EnbPacketBase.Delete(packet, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbFindMemberPacket*)self)->Count * MemberSize + 4;   // 00886B00, which counts the nodes
}

/// <summary>An answer the player can give in 0x54 (0x14 bytes in retail).</summary>
public unsafe struct EnbTalkResponse
{
    public int Action;                  // +0x00
    public EnbHeapString Text;          // +0x04

    /// <summary>004144E3, as 008A78B0 calls it.</summary>
    internal static void Copy(EnbTalkResponse* to, EnbTalkResponse* from)
    {
        to->Action = from->Action;
        to->Text.ConstructCopy(in from->Text);
    }

    internal static void Destruct(EnbTalkResponse* self) => self->Text.Destruct();
}

/// <summary>0x54 TalkTreePacket (constructor 008A6CA0, table 00B0BC60): two texts with their 0, a count in a signed byte, and the answers.</summary>
public unsafe struct EnbTalkTreePacket
{
    public EnbPacket Base;
    public EnbHeapString NpcSay;        // +0x0C
    public EnbHeapString NpcSoundFileName;      // +0x1C
    public EnbHeapVector<EnbTalkResponse> Responses;    // +0x2C


    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbTalkTreePacket), &EnbStationProcess.Talk, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbTalkTreePacket>(Table);
        self->NpcSay.Construct();
        self->NpcSoundFileName.Construct();
        self->Responses.Construct();
        EnbPacketReader.CStringInto(from, &self->NpcSay);
        EnbPacketReader.CStringInto(from, &self->NpcSoundFileName);
        sbyte count = 0;                // retail's local, which nothing has written before
        EnbPacketReader.Bytes(from, &count, 1);
        // One answer on retail's stack for all of them: what is missing is as in the answer before.
        EnbTalkResponse response = default;
        response.Text.Construct();
        for (sbyte i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbPacketReader.Bytes(from, &response.Action, 4);
            EnbPacketReader.CStringInto(from, &response.Text);
            self->Responses.Append(&response, &EnbTalkResponse.Copy, &EnbTalkResponse.Destruct);
        }
        response.Text.Destruct();
        return &self->Base;
    }

    /// <summary>008A6B90 with 008A7040.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbTalkTreePacket*)packet;
        self->Responses.Destruct(&EnbTalkResponse.Destruct);
        self->NpcSoundFileName.Destruct();
        self->NpcSay.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>008A7300.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbTalkTreePacket*)packet;
        int size = (int)self->NpcSoundFileName.Length + (int)self->NpcSay.Length + 3;
        for (var response = self->Responses.First; response != self->Responses.Last; response++) size += (int)response->Text.Length + 5;
        return size;
    }
}

/// <summary>0x56 TalkTreeActionPacket (constructor 008A7430, table 00B0BC90).</summary>
public unsafe struct EnbTalkTreeActionPacket
{
    public EnbPacket Base;
    public int Action;                  // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbTalkTreeActionPacket), &EnbStationProcess.TalkAction, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbTalkTreeActionPacket>(Table);
        EnbPacketReader.Bytes(from, &self->Action, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008A75A0
}

/// <summary>0x59 HullUpgrade (constructor 00894AA0, table 00B0AE04).</summary>
public unsafe struct EnbHullUpgradePacket
{
    public EnbPacket Base;
    public int ShipId;                  // +0x0C
    public int HullUpgradeLevel;        // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbHullUpgradePacket), &EnbStationProcess.HullUpgrade, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbHullUpgradePacket>(Table);
        EnbPacketReader.Bytes(from, &self->ShipId, 4);
        EnbPacketReader.Bytes(from, &self->HullUpgradeLevel, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 00894C10
}

/// <summary>0x5B VerbList (constructor 008AF150, table 00B0C268): the object and the count in network order, the verbs not.</summary>
public unsafe struct EnbVerbListPacket
{
    public EnbPacket Base;
    public uint GameId;                 // +0x0C: 0 before it is read
    public EnbHeapIntSet Verbs;         // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbVerbListPacket), &EnbStationProcess.Verbs, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbVerbListPacket>(Table);
        self->GameId = 0;
        self->Verbs.Construct();
        EnbPacketReader.Network32(from, &self->GameId);
        uint count = 0;                 // retail's local, which nothing has written before
        ReadVerbs(from, &count, &self->Verbs);
        return &self->Base;
    }

    /// <summary>A count in network order and as many verbs, also in 008AFD10.</summary>
    internal static void ReadVerbs(EnbPacketEnvelope* from, uint* count, EnbHeapIntSet* verbs)
    {
        EnbPacketReader.Network32(from, count);
        *count = (uint)EnbPacketReader.EntriesWithin(from, (int)*count, 4);
        for (uint i = 0; i < *count; i++)
        {
            int verb = 0;
            EnbPacketReader.Bytes(from, &verb, 4);
            verbs->Insert(verb);
        }
    }

    /// <summary>008AEFB0 with 008AEFE0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbVerbListPacket*)self)->Verbs.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbVerbListPacket*)self)->Verbs.Count * 4 + 8;    // 008AF6B0
}

/// <summary>0x5C VerbUpdate (constructor 008AFD10, table 00B0C29C): the verbs that go and those that come.</summary>
public unsafe struct EnbVerbUpdatePacket
{
    public EnbPacket Base;
    public uint GameId;                 // +0x0C: 0 before it is read
    public EnbHeapIntSet Drops;         // +0x10
    public EnbHeapIntSet Adds;          // +0x20

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbVerbUpdatePacket), &EnbStationProcess.VerbUpdate, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbVerbUpdatePacket>(Table);
        self->GameId = 0;
        self->Drops.Construct();
        self->Adds.Construct();
        EnbPacketReader.Network32(from, &self->GameId);
        uint count = 0;
        EnbVerbListPacket.ReadVerbs(from, &count, &self->Drops);
        count = 0;                      // retail: the first loop's counter, which is only seen when the frame has no second count
        EnbVerbListPacket.ReadVerbs(from, &count, &self->Adds);
        return &self->Base;
    }

    /// <summary>008AFB80 with 008AFBB0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbVerbUpdatePacket*)self)->Adds.Destruct();
        ((EnbVerbUpdatePacket*)self)->Drops.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>008B0130.</summary>
    private static int BodySize(EnbPacket* self) => (((EnbVerbUpdatePacket*)self)->Adds.Count + ((EnbVerbUpdatePacket*)self)->Drops.Count) * 4 + 0xC;
}
