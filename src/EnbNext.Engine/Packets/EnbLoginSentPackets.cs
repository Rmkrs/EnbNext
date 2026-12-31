using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends on its way in: to the global server 0x00, 0x6D, 0x6E, 0x71, 0x72 and 0x77, to the master server 0x35, to a sector's server 0x02. As EnbSentPackets: made on the stack, the connection
// asks vt+4 for the envelope. A name, a password or a ticket goes into no text, report or exception. Not as in retail: a block that held one is cleared before it is freed, here and in EnbPacketEnvelope.Delete.

/// <summary>What the login task sends, each to the connection it is given.</summary>
public static unsafe class EnbLoginSends
{
    /// <summary>In 007698E0, with the two numbers 004456C0 answers (00BDBE78, set by 00445630).</summary>
    public static void Version(EnbConnection* to)
    {
        EnbVersionRequestPacket packet;
        EnbVersionRequestPacket.Construct(&packet, EnbVersionRequestPacket.ClientMajor, EnbVersionRequestPacket.ClientMinor);
        to->Vt->SendPacket(to, &packet.Base);
    }

    /// <summary>In 00768B00: the ticket and "123456" (00B9BB80), both with their 0.</summary>
    public static void Ticket(EnbConnection* to, byte* ticket, byte* second)
    {
        EnbGlobalConnectPacket packet;
        EnbGlobalConnectPacket.Construct(&packet, ticket, second);
        to->Vt->SendPacket(to, &packet.Base);
        EnbGlobalConnectPacket.Destruct(&packet);
    }

    /// <summary>In 007692A0: into the game with the character of that slot.</summary>
    public static void Enter(EnbConnection* to, int slot)
    {
        EnbGlobalTicketRequestPacket packet;
        EnbGlobalTicketRequestPacket.Construct(&packet, slot);
        to->Vt->SendPacket(to, &packet.Base);
    }

    /// <summary>In 007683F0.</summary>
    public static void Delete(EnbConnection* to, int slot)
    {
        EnbDeleteAvatarPacket packet;
        EnbDeleteAvatarPacket.Construct(&packet, slot);
        to->Vt->SendPacket(to, &packet.Base);
    }

    /// <summary>In 007689E0: a character for that slot.</summary>
    public static void Create(EnbConnection* to, int server, int slot, byte* userName, EnbClientAvatarData? looks, EnbShipData* ship, bool skipsTutorial)
    {
        EnbCreateAvatarPacket packet;
        EnbCreateAvatarPacket.Construct(&packet, server, slot, userName, looks, ship, skipsTutorial);
        to->Vt->SendPacket(to, &packet.Base);
        EnbCreateAvatarPacket.Destruct(&packet);
    }

    /// <summary>In 0076B330: the member who has told the player of the game. (The task clears its +0x1140 before it.)</summary>
    public static void Referral(EnbConnection* to, byte* member)
    {
        EnbReferralPacket packet;
        EnbReferralPacket.Construct(&packet, member);
        to->Vt->SendPacket(to, &packet.Base);
        EnbReferralPacket.Destruct(&packet);
    }

    internal static void Clear(void* block, int size) => System.Security.Cryptography.CryptographicOperations.ZeroMemory(new Span<byte>(block, size));
}

/// <summary>0x00 VersionRequest (constructor 008B15F0, table 00B0C2D0), in network order.</summary>
public unsafe struct EnbVersionRequestPacket
{
    /// <summary>00445630 writes them into 00BDBE78 and 00BDBE7C.</summary>
    public const int ClientMajor = 0x2A, ClientMinor = 0;

    public EnbPacket Base;
    public int Major;                   // +0x0C
    public int Minor;                   // +0x10

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbVersionRequestPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbVersionRequestPacket* self, int major, int minor)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Major = major;
        self->Minor = minor;
        self->Base.Vt = Table;
    }

    /// <summary>008B1710.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbVersionRequestPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x00);
        EnbPacketWriter.Network32(to, (uint*)&self->Major);
        EnbPacketWriter.Network32(to, (uint*)&self->Minor);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008B17E0
}

/// <summary>0x6D GlobalConnect (constructor 00863400, destructor 00863570, table 00B09398): the ticket and a second text, copies of its own (009D05B0).</summary>
public unsafe struct EnbGlobalConnectPacket
{
    public EnbPacket Base;
    public byte* Ticket;                // +0x0C
    public byte* Second;                // +0x10

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGlobalConnectPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGlobalConnectPacket* self, byte* ticket, byte* second)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Ticket = Copy(ticket);
        self->Second = Copy(second);
        self->Base.Vt = Table;
    }

    // 009D05B0 (none for none; the writer then reports it and reads through it, as in retail)
    private static byte* Copy(byte* text)
    {
        if (text == null) return null;
        int size = EnbPacketWriter.CStringSize(text);
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)size);
        EnbSecretBytes.Copy(text, copy, size);
        return copy;
    }

    /// <summary>00863570: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbGlobalConnectPacket* self)
    {
        Free(self->Ticket);
        Free(self->Second);
        self->Ticket = null;
        self->Second = null;
    }

    private static void Free(byte* text)
    {
        if (text != null) EnbLoginSends.Clear(text, EnbPacketWriter.CStringSize(text));
        EnbRetailHeap.FreeMemory(text);
    }

    /// <summary>008635B0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGlobalConnectPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x6D);
        EnbPacketWriter.CountedCString(to, self->Ticket);
        EnbPacketWriter.CountedCString(to, self->Second);
        return to;
    }

    /// <summary>00863680.</summary>
    private static int BodySize(EnbPacket* packet) => EnbPacketWriter.CStringSize(((EnbGlobalConnectPacket*)packet)->Ticket) + EnbPacketWriter.CStringSize(((EnbGlobalConnectPacket*)packet)->Second) + 8;
}

/// <summary>0x6E GlobalTicketRequest (constructor 00867860, table 00B096B8), in network order.</summary>
public unsafe struct EnbGlobalTicketRequestPacket
{
    public EnbPacket Base;
    public int Slot;                    // +0x0C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGlobalTicketRequestPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGlobalTicketRequestPacket* self, int slot)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Slot = slot;
        self->Base.Vt = Table;
    }

    /// <summary>00867960.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0x6E);
        EnbPacketWriter.Network32(to, (uint*)&((EnbGlobalTicketRequestPacket*)packet)->Slot);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00867A20
}

/// <summary>0x71 (constructor 008647B0, table 00B09460), in network order: the character of a slot goes. (+0x10 is 0 and is not sent.)</summary>
public unsafe struct EnbDeleteAvatarPacket
{
    public EnbPacket Base;
    public int Slot;                    // +0x0C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbDeleteAvatarPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbDeleteAvatarPacket* self, int slot)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Slot = slot;
        self->Base.Vt = Table;
    }

    /// <summary>008648D0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0x71);
        EnbPacketWriter.Network32(to, (uint*)&((EnbDeleteAvatarPacket*)packet)->Slot);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00864990
}

/// <summary>0x72 (constructor 00864090, destructor 00864590, table 00B09430): a new character. Its size is said as if the looks took what they take in memory (0x10C), so 0x21B bytes go out whatever is written: 0x200 and the name
/// of the skeleton. Not as in retail: what is not written is 0; retail sends what the heap block held.</summary>
public unsafe struct EnbCreateAvatarPacket
{
    public EnbPacket Base;
    public int Server;                  // +0x0C
    public int Slot;                    // +0x10
    public int SkipsTutorial;           // +0x14
    public fixed byte UserName[0x41];   // +0x18
    public EnbAvatarData Looks;         // +0x5C
    public EnbShipData Ship;            // +0x168

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbCreateAvatarPacket), &MakeEnvelope, &BodySize);

    /// <summary>The name is cut at 0x40 letters (strncpy, 00A26770). No looks: those of the constructor 004BEB50.</summary>
    public static void Construct(EnbCreateAvatarPacket* self, int server, int slot, byte* userName, EnbClientAvatarData? looks, EnbShipData* ship, bool skipsTutorial)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Server = server;
        self->Slot = slot;
        self->SkipsTutorial = skipsTutorial ? 1 : 0;
        if (looks == null) EnbAvatarData.Construct(&self->Looks);
        else EnbAvatarData.ConstructCopy(&self->Looks, looks);
        CopyName(self->UserName, userName);
        self->Ship = *ship;
        self->Ship.Vt = EnbShipData.Table;
        self->Base.Vt = Table;
    }

    // strncpy(to, text, 0x40) and a 0 behind it
    internal static void CopyName(byte* to, byte* text)
    {
        int i = 0;
        for (; i < 0x40 && text[i] != 0; i++) to[i] = text[i];
        for (; i < 0x41; i++) to[i] = 0;
    }

    /// <summary>00864590: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbCreateAvatarPacket* self)
    {
        self->Looks.Destruct();
        EnbLoginSends.Clear(self->UserName, 0x41);
    }

    /// <summary>00864610.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbCreateAvatarPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x72);
        new Span<byte>(to->Buffer.Data, to->Buffer.Capacity).Clear();
        EnbPacketWriter.Network32(to, (uint*)&self->Server);
        EnbPacketWriter.Network32(to, (uint*)&self->Slot);
        EnbPacketWriter.Network32(to, (uint*)&self->SkipsTutorial);
        EnbPacketWriter.Bytes(to, self->UserName, 0x41);
        EnbPacketWriter.Part(to, &self->Looks);
        EnbPacketWriter.Part(to, &self->Ship);
        return to;
    }

    private static int BodySize(EnbPacket* self) => EnbShipData.WireSize + 0x159;   // 00864720
}

/// <summary>0x77 (constructor 00866AC0, destructor 0076B400, table 00B04170): the name of the member who told the player of the game.</summary>
public unsafe struct EnbReferralPacket
{
    public EnbPacket Base;
    public EnbHeapString Member;        // +0x0C (+0x1C is 0 and is not sent)

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbReferralPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbReferralPacket* self, byte* member)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Member.Construct(member);
        self->Base.Vt = Table;
    }

    /// <summary>0076B400: it stands on the stack of who sends it, which ends it.</summary>
    public static void Destruct(EnbReferralPacket* self)
    {
        if (self->Member.Length != 0) EnbLoginSends.Clear(self->Member.CStr(), (int)self->Member.Length);     // nobody shares it
        self->Member.Destruct();
    }

    /// <summary>00866CC0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0x77);
        EnbPacketWriter.SharedString(to, &((EnbReferralPacket*)packet)->Member);
        return to;
    }

    private static int BodySize(EnbPacket* packet) => EnbPacketWriter.SharedStringSize(&((EnbReferralPacket*)packet)->Member);  // 00866D80
}

/// <summary>0x35 (constructor 008974C0, destructor 00897650, table 00B0AFB4): what the master server wants to see (ClientTaskProcessJoin 007667F0). (+0x58 is 0 and is not sent.) Its sender is <see cref="EnbGameTask"/>.</summary>
public unsafe struct EnbMasterJoinPacket
{
    public EnbPacket Base;
    public EnbSectorJoinData Join;      // +0x10

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbMasterJoinPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbMasterJoinPacket* self, EnbSectorJoinData* join)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Join = *join;             // 008C1600's like, 00413D54
        self->Join.Vt = EnbSectorJoinData.Table;
        self->Base.Vt = Table;
    }

    /// <summary>00897650 frees nothing.</summary>
    public static void Destruct(EnbMasterJoinPacket* self) => EnbLoginSends.Clear(self->Join.Ticket, 0x14);

    /// <summary>008976C0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var to = EnbPacketEnvelope.Create(packet, 0x35);
        EnbPacketWriter.Part(to, &((EnbMasterJoinPacket*)packet)->Join);
        return to;
    }

    private static int BodySize(EnbPacket* self) => EnbSectorJoinData.WireSize;     // 00897780
}

/// <summary>0x02 (constructor 0089A740, destructor 0089A940, table 00B0B014): what a sector's server wants to see (SClientApplySectorServerRedirect 00766AB0), the client's time, taken when the envelope is made, and the name of a game
/// master of the command line (/GM_NAME). Its sender is <see cref="EnbGameTask"/>.</summary>
public unsafe struct EnbSectorJoinPacket
{
    public EnbPacket Base;
    public EnbSectorJoinData Join;      // +0x10
    public uint Time;                   // +0x58
    public fixed byte MasterName[0x41]; // +0x60
    public int FieldA4;                 // +0xA4: 0 from its only sender

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbSectorJoinPacket), &MakeEnvelope, &BodySize);

    /// <summary>Without a name retail sets its first byte alone, and what the stack held behind it goes out; here it is 0.</summary>
    public static void Construct(EnbSectorJoinPacket* self, EnbSectorJoinData* join, byte* masterName, int fieldA4)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Join = *join;
        self->Join.Vt = EnbSectorJoinData.Table;
        self->FieldA4 = fieldA4;
        self->Time = 0;
        byte none = 0;
        EnbCreateAvatarPacket.CopyName(self->MasterName, masterName == null ? &none : masterName);
        self->Base.Vt = Table;
    }

    /// <summary>0089A940 frees nothing.</summary>
    public static void Destruct(EnbSectorJoinPacket* self) => EnbLoginSends.Clear(self->Join.Ticket, 0x14);

    /// <summary>0089A9B0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbSectorJoinPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x02);
        EnbPacketWriter.Part(to, &self->Join);
        self->Time = EnbTimerOrigin.GetMilliseconds();
        EnbPacketWriter.Bytes(to, &self->Time, 4);
        EnbPacketWriter.Bytes(to, self->MasterName, 0x41);
        EnbPacketWriter.Bytes(to, &self->FieldA4, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => EnbSectorJoinData.WireSize + 0x49;      // 0089AAA0
}
