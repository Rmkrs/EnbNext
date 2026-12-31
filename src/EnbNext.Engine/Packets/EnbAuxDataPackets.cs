using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// The data of the game objects, the items and how the player stands to an object: 0x1B, 0x1C, 0x25, 0x89, 0x8A, 0x8B. A field without a comment
// "never set" is read from the frame in the order of the constructor.

/// <summary>0x1B AuxData (constructor 00876E90, table 00B09CA4) and 0x1C AuxDataPlayerVar (00877230, 00B09CE0), which read the same: an id
/// and a block with its length in two bytes, which the AuxData tree reads later. The server says 6 bytes more than there are in the state of a
/// ship's engines (1733 of 34,424 in the recorded sessions): retail takes the block as long as it is said and fills what came, and the tree
/// is read before it gets to the rest. Here the block is what came, so a tree that wants more ends there; without a byte there is no block.</summary>
public unsafe struct EnbAuxDataPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public short DataSize;              // +0x10
    public byte* Data;                  // +0x14
    public int Slot18;                  // +0x18: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbAuxDataPacket), &EnbAuxDataProcess.AuxData, &BodySize, &Delete);
    /// <summary>The table of 0x1C.</summary>
    public static readonly EnbPacketVt* PlayerVarTable = EnbPacketBase.MakeTable(typeof(EnbAuxDataPacket), &EnbAuxDataProcess.PlayerVar, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from, EnbPacketVt* table)
    {
        var self = EnbPacketBase.Create<EnbAuxDataPacket>(table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->DataSize, 2);
        self->Data = null;
        self->DataSize = (short)EnbPacketReader.Within(from, self->DataSize);
        if (self->DataSize == 0) return &self->Base;
        self->Data = (byte*)EnbRetailHeap.AllocateMemory((uint)self->DataSize);
        EnbPacketReader.Bytes(from, self->Data, self->DataSize);
        return &self->Base;
    }

    /// <summary>00876E60 with 00876F60; 00877200 with 00877300.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbAuxDataPacket*)self)->Data);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbAuxDataPacket*)self)->DataSize + 6;    // 00877080
}

/// <summary>0x25 ItemBase (constructor 008955C0, table 00B0AE94).</summary>
public unsafe struct EnbItemBasePacket
{
    public EnbPacket Base;
    public int Slot18;                  // +0x0C: what vt+0x18 answers; never set
    public uint ItemId;                 // +0x10
    public int Field14;                 // +0x14
    public int Field18;                 // +0x18
    public int ItemType;                // +0x1C
    public EnbHeapString Name;          // +0x20
    public EnbHeapString Text30;        // +0x30
    public EnbHeapString Text40;        // +0x40
    public int Field50;                 // +0x50
    public int Field54;                 // +0x54
    public short Field58;               // +0x58
    public short Field5A;               // +0x5A
    public short Field5C;               // +0x5C
    public int Field60;                 // +0x60: 0 when the frame has nothing for it
    public int Field64;                 // +0x64
    public EnbItemInfo* Info;           // +0x68: counted

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbItemBasePacket), &EnbAuxDataProcess.ItemBase, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbItemBasePacket>(Table);
        self->Name.Construct();
        self->Text30.Construct();
        self->Text40.Construct();
        self->Info = EnbItemInfo.Create();      // counted by a pointer on the stack, handed over
        EnbPacketReader.Network32(from, &self->ItemId);
        EnbPacketReader.Bytes(from, &self->Field14, 4);
        EnbPacketReader.Bytes(from, &self->Field18, 4);
        EnbPacketReader.Bytes(from, &self->ItemType, 4);
        EnbItemInfo.Read(self->Info, from);
        EnbPacketReader.Network16(from, (ushort*)&self->Field58);
        EnbPacketReader.Network16(from, (ushort*)&self->Field5A);
        EnbPacketReader.Network16(from, (ushort*)&self->Field5C);
        EnbPacketReader.Network32(from, (uint*)&self->Field50);
        EnbPacketReader.Network32(from, (uint*)&self->Field54);
        uint value = 0;                         // retail's local, which nothing has written before
        EnbPacketReader.Network32(from, &value);
        self->Field60 = (int)value;
        EnbPacketReader.Bytes(from, &self->Field64, 4);
        EnbPacketReader.SharedString(from, &self->Name);
        EnbPacketReader.SharedString(from, &self->Text30);
        EnbPacketReader.SharedString(from, &self->Text40);
        return &self->Base;
    }

    /// <summary>00895590 with 00895820.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbItemBasePacket*)packet;
        EnbHeapRefCountClass.ReleaseRef(&self->Info->Counted);
        self->Text40.Destruct();
        self->Text30.Destruct();
        self->Name.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>00895AF0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbItemBasePacket*)packet;
        return EnbPacketWriter.SharedStringSize(&self->Text40) + EnbPacketWriter.SharedStringSize(&self->Text30) + EnbPacketWriter.SharedStringSize(&self->Name)
            + 0x26 + EnbItemInfo.Size(self->Info);
    }
}

/// <summary>0x89 PlayerObjectRelationship (constructor 00873C30, table 00B09B14).</summary>
public unsafe struct EnbRelationshipPacket
{
    public EnbPacket Base;
    public uint GameId;                 // +0x0C: -1 before it is read
    public int Reaction;                // +0x10: 1 before it is read (00848C80)
    public byte IsAttacking;            // +0x14: 0 before it is read
    public int Slot1C;                  // +0x18: what vt+0x1C answers; -63
    public int Slot18;                  // +0x1C: what vt+0x18 answers; -1

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRelationshipPacket), &EnbNavigationProcess.Relationship, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRelationshipPacket>(Table);
        self->GameId = 0xFFFFFFFF;
        self->Reaction = 1;
        self->IsAttacking = 0;
        self->Slot1C = -63;
        self->Slot18 = -1;
        EnbPacketReader.Network32(from, &self->GameId);
        EnbPacketReader.Bytes(from, &self->Reaction, 4);
        EnbPacketReader.Bytes(from, &self->IsAttacking, 1);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 9;      // 00873DF0
}

/// <summary>An entry of 0x8A (8 bytes).</summary>
public struct EnbReactionUpdate
{
    public uint GameId;                 // +0x00
    public int Reaction;                // +0x04
}

/// <summary>0x8A PlayerObjectReactionUpdate (constructor 00873F70, table 00B09B44). The count has no sign. The entries end where the frame
/// ends, as in 0xB4; all are read into the same place, so what the last one has no bytes for is the one before it.</summary>
public unsafe struct EnbReactionUpdatePacket
{
    public EnbPacket Base;
    public EnbHeapVector<EnbReactionUpdate> Updates;    // +0x0C
    public int Slot1C;                  // +0x1C: what vt+0x1C answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbReactionUpdatePacket), &EnbNavigationProcess.Reactions, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbReactionUpdatePacket>(Table);
        self->Updates.Construct();
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        EnbReactionUpdate update = default;
        update.Reaction = 1;
        for (; count != 0 && EnbPacketReader.HasMore(from); count--)
        {
            EnbPacketReader.Network32(from, &update.GameId);
            EnbPacketReader.Bytes(from, &update.Reaction, 4);
            self->Updates.Append(&update);
        }
        return &self->Base;
    }

    /// <summary>00873F00 with 00873F30.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbReactionUpdatePacket*)self)->Updates.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbReactionUpdatePacket*)self)->Updates.Count * 8 + 4;    // 00874380
}

/// <summary>0x8B PlayerObjectIsAttackingUpdate (constructor 00874BE0, table 00B09B94): one state for a list of objects, counted and ended as
/// in 0x8A.</summary>
public unsafe struct EnbAttackingUpdatePacket
{
    public EnbPacket Base;
    public byte IsAttacking;            // +0x0C
    public EnbHeapVector<uint> GameIds; // +0x10
    public int Slot1C;                  // +0x20: what vt+0x1C answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbAttackingUpdatePacket), &EnbNavigationProcess.Attacking, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbAttackingUpdatePacket>(Table);
        self->GameIds.Construct();
        EnbPacketReader.Bytes(from, &self->IsAttacking, 1);
        uint count = 0, id = 0;
        EnbPacketReader.Network32(from, &count);
        for (; count != 0 && EnbPacketReader.HasMore(from); count--)
        {
            EnbPacketReader.Network32(from, &id);
            self->GameIds.Append(&id);
        }
        return &self->Base;
    }

    /// <summary>00874B70 with 00874BA0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbAttackingUpdatePacket*)self)->GameIds.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbAttackingUpdatePacket*)self)->GameIds.Count * 4 + 5;   // 00874FE0
}
