using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The target, the galaxy map and the navigation points: 0x19, 0x97, 0x99, 0x9A, 0x9C. The names of the fields are those of retail's log texts
// (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>0x19 Set_Target (constructor 008A8420, table 00B0BD50).</summary>
public unsafe struct EnbSetTargetPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C
    public int TargetId;                // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSetTargetPacket), &EnbNavigationProcess.SetTarget, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSetTargetPacket>(Table);
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &self->TargetId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008A8590
}

/// <summary>0x97 GalaxyMap (constructor 00870FD0, table 00B0992C): a block as large as its second field says. Not as in retail: a
/// size the frame does not hold is refused, and the packet has no block.</summary>
public unsafe struct EnbGalaxyMapPacket
{
    public EnbPacket Base;
    public int Type;                    // +0x0C: -1 before it is read
    public byte* Data;                  // +0x10
    public int DataSize;                // +0x14: 0 before it is read
    public int Slot18;                  // +0x18: what vt+0x18 answers; 0

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbGalaxyMapPacket), &EnbNavigationProcess.GalaxyMap, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbGalaxyMapPacket>(Table);
        self->Data = null;
        self->DataSize = 0;
        self->Slot18 = 0;
        self->Type = -1;
        EnbPacketReader.Bytes(from, &self->Type, 4);
        EnbPacketReader.Bytes(from, &self->DataSize, 4);
        self->DataSize = EnbPacketReader.Within(from, self->DataSize);
        if (self->DataSize == 0) return &self->Base;
        self->Data = (byte*)EnbRetailHeap.AllocateMemory((uint)self->DataSize);
        EnbPacketReader.Bytes(from, self->Data, self->DataSize);
        return &self->Base;
    }

    /// <summary>00870FA0 with 00871180.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbGalaxyMapPacket*)self)->Data);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbGalaxyMapPacket*)self)->DataSize + 8;     // 008711C0
}

/// <summary>0x99 Navigation (constructor 0089E9F0, table 00B0B4A4).</summary>
public unsafe struct EnbNavigationPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C: 0 before it is read
    public float Signature;             // +0x10: 0 before it is read
    public byte PlayerHasVisited;       // +0x14: 0 before it is read
    public int NavType;                 // +0x18: -1 before it is read
    public byte IsHuge;                 // +0x1C: 0 before it is read
    public int Slot18;                  // +0x20: what vt+0x18 answers; -1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNavigationPacket), &EnbNavigationProcess.Navigation, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNavigationPacket>(Table);
        self->GameId = 0;
        self->Signature = 0f;
        self->PlayerHasVisited = 0;
        self->IsHuge = 0;
        self->NavType = -1;
        self->Slot18 = -1;
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->Signature, 4);
        EnbPacketReader.Bytes(from, &self->PlayerHasVisited, 1);
        EnbPacketReader.Bytes(from, &self->NavType, 4);
        EnbPacketReader.Bytes(from, &self->IsHuge, 1);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 14;     // 0089EBD0
}

/// <summary>0x9A NavDelete (constructor 0089ED50, table 00B0B4D4).</summary>
public unsafe struct EnbNavigationDeletePacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C: 0 before it is read
    public int Slot18;                  // +0x10: what vt+0x18 answers; -1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNavigationDeletePacket), &EnbNavigationProcess.NavigationDelete, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNavigationDeletePacket>(Table);
        self->GameId = 0;
        self->Slot18 = -1;
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 0089EEA0
}

/// <summary>0x9C Warp_Index (constructor 008B1EB0, table 00B0C360).</summary>
public unsafe struct EnbWarpIndexPacket
{
    public EnbPacket Base;
    public int Index;                   // +0x0C: -1 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbWarpIndexPacket), &EnbNavigationProcess.WarpIndex, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbWarpIndexPacket>(Table);
        self->Index = -1;
        EnbPacketReader.Bytes(from, &self->Index, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008B2000
}
