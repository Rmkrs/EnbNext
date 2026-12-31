using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// Guilds and what a game master is shown: 0xC8, 0xCC, 0xD0, 0xD2, 0xD3, 0xD8, 0xEA, 0xEB. The names of the fields are those of retail's log texts
// (vt+0x10) where these say them. A field without a comment "never set" is read from the frame in the order of the constructor. Not as in retail:
// a count the frame cannot hold is refused, reported, and there are no entries.

/// <summary>0xC8 GuildRecruitConfirmSector (constructor 0088CB70, table 00B0A914).</summary>
public unsafe struct EnbGuildRecruitConfirmPacket
{
    public EnbPacket Base;
    public EnbHeapString InviterName;   // +0x0C
    public EnbHeapString GuildName;     // +0x1C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildRecruitConfirmPacket), &EnbGuildProcess.RecruitConfirm, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildRecruitConfirmPacket>(Table);
        self->InviterName.Construct();
        self->GuildName.Construct();
        EnbPacketReader.SharedString(from, &self->InviterName);
        EnbPacketReader.SharedString(from, &self->GuildName);
        return &self->Base;
    }

    /// <summary>0088CB40 with 0088CC40.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGuildRecruitConfirmPacket*)packet;
        self->GuildName.Destruct();
        self->InviterName.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>0088CDB0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbGuildRecruitConfirmPacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->GuildName) + EnbPacketWriter.SharedStringSize(&self->InviterName);
    }
}

/// <summary>0xCC GuildSimpleSectorClientPacket (constructor 0088BED0, table 00B0A884).</summary>
public unsafe struct EnbGuildSimplePacket
{
    public EnbPacket Base;
    public int Type;                    // +0x0C
    public EnbHeapString OptionalParam; // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildSimplePacket), &EnbGuildProcess.Simple, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildSimplePacket>(Table);
        self->OptionalParam.Construct();
        EnbPacketReader.Bytes(from, &self->Type, 4);
        EnbPacketReader.SharedString(from, &self->OptionalParam);
        return &self->Base;
    }

    /// <summary>0088BEA0 with 0088BF90.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbGuildSimplePacket*)self)->OptionalParam.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => EnbPacketWriter.SharedStringSize(&((EnbGuildSimplePacket*)self)->OptionalParam) + 4;   // 0088C0D0
}

/// <summary>0xD0 GuildMessageSector (constructor 0088D2B0, table 00B0A974).</summary>
public unsafe struct EnbGuildMessagePacket
{
    public EnbPacket Base;
    public int MessageType;             // +0x0C
    public EnbHeapString OtherName;     // +0x10
    public EnbHeapString GuildName;     // +0x20

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildMessagePacket), &EnbGuildProcess.Message, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildMessagePacket>(Table);
        self->OtherName.Construct();
        self->GuildName.Construct();
        EnbPacketReader.Bytes(from, &self->MessageType, 4);
        EnbPacketReader.SharedString(from, &self->OtherName);
        EnbPacketReader.SharedString(from, &self->GuildName);
        return &self->Base;
    }

    /// <summary>0088D280 with 0088D390.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGuildMessagePacket*)packet;
        self->GuildName.Destruct();
        self->OtherName.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>0088D500.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbGuildMessagePacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->GuildName) + EnbPacketWriter.SharedStringSize(&self->OtherName) + 4;
    }
}

/// <summary>0xD2 GuildPlayerPermissionsPacket (constructor 0088D630, table 00B0A9A4): four numbers in network order.</summary>
public unsafe struct EnbGuildPermissionsPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C
    public uint Field10;                // +0x10
    public uint Field14;                // +0x14
    public uint Field18;                // +0x18

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildPermissionsPacket), &EnbGuildProcess.Permissions, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildPermissionsPacket>(Table);
        uint first = (uint)(nuint)from;     // read over the argument, the envelope's address
        EnbPacketReader.Network32(from, &first);
        self->Field0C = first;
        EnbPacketReader.Network32(from, &self->Field10);
        EnbPacketReader.Network32(from, &self->Field14);
        EnbPacketReader.Network32(from, &self->Field18);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x10;   // 0088D800
}

/// <summary>A rank of a guild (0x14 bytes in retail).</summary>
public unsafe struct EnbGuildRankName
{
    public uint Rank;                   // +0x00
    public EnbHeapString Name;          // +0x04

    internal static void Copy(EnbGuildRankName* to, EnbGuildRankName* from)
    {
        to->Rank = from->Rank;
        to->Name.ConstructCopy(in from->Name);
    }

    internal static void Destruct(EnbGuildRankName* self) => self->Name.Destruct();
}

/// <summary>0xD3 GuildRankNamesSector (constructor 0088DE10, table 00B0AA04): the numbers in network order, the names with their 0. Not as in retail:
/// the server sends each name with a 2-byte length and without a 0, as the names of all other guild packets are sent, and net7proxy.exe passes the
/// packet on as it is, so retail reads neither name nor number of it right. A body that is of that form to its last byte is read as such, and any
/// other as retail reads it. A body can by chance be of both forms: it is taken for the server's.</summary>
public unsafe struct EnbGuildRankNamesPacket
{
    public EnbPacket Base;
    public EnbHeapVector<EnbGuildRankName> Ranks;       // +0x0C

    private const int RankSize = 5;     // of a rank without a name

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildRankNamesPacket), &EnbGuildProcess.RankNames, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildRankNamesPacket>(Table);
        self->Ranks.Construct();
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        bool counted = IsCounted(from, (int)count);
        count = (uint)EnbPacketReader.EntriesWithin(from, (int)count, RankSize);
        for (uint i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbHeapString name = default;
            name.Construct();
            if (counted) EnbPacketReader.SharedString(from, &name);
            else EnbPacketReader.CStringInto(from, &name);
            uint number = 0;
            EnbPacketReader.Network32(from, &number);
            EnbGuildRankName rank = default;
            rank.Rank = number;         // -1 and the empty text of 00BDA908 before that
            rank.Name.ConstructCopy(in name);
            self->Ranks.Append(&rank, &EnbGuildRankName.Copy, &EnbGuildRankName.Destruct);
            rank.Name.Destruct();
            name.Destruct();
        }
        return &self->Base;
    }

    // The server's form: so many times a length of two bytes, the name and the number, and nothing behind them.
    private static bool IsCounted(EnbPacketEnvelope* from, int count)
    {
        int at = from->Buffer.Position, end = from->Buffer.Length;
        for (int i = 0; i < count; i++)
        {
            if (end - at < 6) return false;
            at += 6 + *(ushort*)(from->Buffer.Data + at);
        }
        return at == end;
    }

    /// <summary>0088DCD0 with 0088DD00.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbGuildRankNamesPacket*)self)->Ranks.Destruct(&EnbGuildRankName.Destruct);
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>0088E1B0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        ref var ranks = ref ((EnbGuildRankNamesPacket*)packet)->Ranks;
        int size = 4;
        for (var rank = ranks.First; rank != ranks.Last; rank++) size += EnbPacketWriter.CStringSize(rank->Name.CStr()) + 4;
        return size;
    }
}

/// <summary>0xD8 GuildGMRenameConfirmSector (constructor 0088E580, table 00B0AA34).</summary>
public unsafe struct EnbGuildRenameConfirmPacket
{
    public EnbPacket Base;
    public EnbHeapString OldGuildName;  // +0x0C
    public EnbHeapString NewGuildName;  // +0x1C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGuildRenameConfirmPacket), &EnbGuildProcess.RenameConfirm, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGuildRenameConfirmPacket>(Table);
        self->OldGuildName.Construct();
        self->NewGuildName.Construct();
        EnbPacketReader.SharedString(from, &self->OldGuildName);
        EnbPacketReader.SharedString(from, &self->NewGuildName);
        return &self->Base;
    }

    /// <summary>0088E550 with 0088E650.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbGuildRenameConfirmPacket*)packet;
        self->NewGuildName.Destruct();
        self->OldGuildName.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>0088E7C0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbGuildRenameConfirmPacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->NewGuildName) + EnbPacketWriter.SharedStringSize(&self->OldGuildName);
    }
}

/// <summary>What 0xEA GM Edit Player Inventory (constructor 0086F630, table 00B0983C) and 0xEB GM View Mission Log (0086FD00, 00B0986C) both
/// are: a number and a count in network order, and texts with their 0. Two classes in retail with the same functions.</summary>
public unsafe struct EnbGameMasterTextsPacket
{
    public EnbPacket Base;
    public uint Field0C;                // +0x0C: 0 before it is read
    public EnbHeapVector<EnbHeapString> Texts;  // +0x10

    public static readonly EnbPacketVt* InventoryTable = EnbPacketBase.MakeTable(typeof(EnbGameMasterTextsPacket), &EnbGuildProcess.Inventory, &BodySize, &Delete);
    public static readonly EnbPacketVt* MissionLogTable = EnbPacketBase.MakeTable(typeof(EnbGameMasterTextsPacket), &EnbGuildProcess.MissionLog, &BodySize, &Delete);

    /// <summary>0xEA.</summary>
    public static EnbPacket* CreateInventory(EnbPacketEnvelope* from) => Create(from, InventoryTable);

    /// <summary>0xEB.</summary>
    public static EnbPacket* CreateMissionLog(EnbPacketEnvelope* from) => Create(from, MissionLogTable);

    private static EnbPacket* Create(EnbPacketEnvelope* from, EnbPacketVt* table)
    {
        var self = EnbPacketBase.Create<EnbGameMasterTextsPacket>(table);
        self->Field0C = 0;
        self->Texts.Construct();
        EnbPacketReader.Network32(from, &self->Field0C);
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        count = (uint)EnbPacketReader.EntriesWithin(from, (int)count, 1);
        for (uint i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbHeapString text = default;
            text.Construct();
            EnbPacketReader.CStringInto(from, &text);
            self->Texts.Append(&text, &Copy, &Destruct);
            text.Destruct();
        }
        return &self->Base;
    }

    private static void Copy(EnbHeapString* to, EnbHeapString* from) => to->ConstructCopy(in *from);
    private static void Destruct(EnbHeapString* text) => text->Destruct();

    /// <summary>0086F840 with 0086FAA0, 0086FF10 with 00870170.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbGameMasterTextsPacket*)self)->Texts.Destruct(&Destruct);
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>0086FC50, 00870320.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        ref var texts = ref ((EnbGameMasterTextsPacket*)packet)->Texts;
        int size = 8;
        for (var text = texts.First; text != texts.Last; text++) size += (int)text->Length + 1;
        return size;
    }
}
