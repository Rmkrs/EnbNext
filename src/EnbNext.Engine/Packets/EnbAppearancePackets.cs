using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The looks of an avatar and the parts of an object: 0x61 and 0xB4.

/// <summary>0x61 Avatar Description (constructor 00877A60, table 00B09D4C).</summary>
public unsafe struct EnbAvatarDescriptionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public EnbAvatarData Avatar;        // +0x10
    public int Slot18;                  // +0x11C: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbAvatarDescriptionPacket), &Process, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbAvatarDescriptionPacket>(Table);
        EnbAvatarData.Construct(&self->Avatar);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.PartOrNothing(from, &self->Avatar);
        return &self->Base;
    }

    /// <summary>008779C0 with 008779F0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbAvatarDescriptionPacket*)self)->Avatar.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => 0x110;  // 00877BF0: whatever the length of the name

    /// <summary>00733B10: the avatar of an object, made once (CreateAndCacheAvatar 0074C3B0). The two names (+0xD4, +0xE8 of the data) go over as
    /// their 0x14 bytes each, with or without a 0 (<see cref="EnbClientAvatarData.FullName"/>).</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbAvatarDescriptionPacket*)packet;
        var client = (EnbClientBase)to;
        var sclient = (IEnbPacketSClient)client.GetSClient()!;
        uint id = (uint)self->GameId;
        if (sclient.Avatars.Find(id) == null) sclient.Avatars.CreateAndCacheAvatar(client.PlayerObjectId, id, EnbClientAvatarData.From(&self->Avatar), sclient.Bridge128C);
        return true;
    }
}

/// <summary>An entry of 0xB4 (0x14 bytes): a name and a number.</summary>
public unsafe struct EnbSubPart
{
    public EnbHeapString Name;          // +0x00
    public uint Value;                  // +0x10

    /// <summary>00876180.</summary>
    internal static void Copy(EnbSubPart* to, EnbSubPart* from)
    {
        to->Name.ConstructCopy(in from->Name);
        to->Value = from->Value;
    }

    /// <summary>008759F0.</summary>
    internal static void Destruct(EnbSubPart* self) => self->Name.Destruct();
}

/// <summary>0xB4 Sub Parts (constructor 008756B0, table 00B09BE4): the numbers in network order, the names with their 0.</summary>
public unsafe struct EnbSubPartsPacket
{
    public EnbPacket Base;
    public uint GameId;                 // +0x0C: -1 before it is read
    public int Slot18;                  // +0x10: what vt+0x18 answers; -1
    public EnbHeapVector<EnbSubPart> Parts;     // +0x14

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSubPartsPacket), &Process, &BodySize, &Delete);

    /// <summary>The entries end where the frame ends: past it retail goes on for as many as the count says, each with a name out of whatever
    /// its block held, up to two thousand million of them; the port stops (such a count is refused).</summary>
    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSubPartsPacket>(Table);
        self->Slot18 = -1;
        self->GameId = 0xFFFFFFFF;
        self->Parts.Construct();
        EnbPacketReader.Network32(from, &self->GameId);
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        for (int i = 0; i < (int)count && EnbPacketReader.HasMore(from); i++)
        {
            byte* text = EnbPacketReader.CString(from);
            uint value = 0;
            EnbPacketReader.Network32(from, &value);
            EnbSubPart part = default;
            EnbHeapString name = default;
            name.Construct(text);
            part.Name.ConstructCopy(in name);
            part.Value = value;
            self->Parts.Append(&part, &EnbSubPart.Copy, &EnbSubPart.Destruct);
            part.Name.Destruct();
            name.Destruct();
            EnbRetailHeap.FreeMemory(text);
        }
        return &self->Base;
    }

    /// <summary>00875590 with 008755C0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbSubPartsPacket*)self)->Parts.Destruct(&EnbSubPart.Destruct);
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>00875CA0.</summary>
    private static int BodySize(EnbPacket* self)
    {
        ref var parts = ref ((EnbSubPartsPacket*)self)->Parts;
        int size = 8;
        for (var part = parts.First; part != parts.Last; part++) size += EnbPacketWriter.CStringSize(part->Name.CStr()) + 4;
        return size;
    }

    /// <summary>00733A50: the parts go to the object (006FEF70).</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        ((EnbClientBase)to).FindClientObjectByObjectId(((EnbSubPartsPacket*)packet)->GameId)?.SetParts(&((EnbSubPartsPacket*)packet)->Parts);
        return true;
    }
}
