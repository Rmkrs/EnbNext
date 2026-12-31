using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// What the client sends of the player's actions, his items and the station. As EnbSentPackets: made on the stack, the connection asks vt+4 for the envelope.

/// <summary>0x2C Action (constructor 00876360, table 00B09C14): what the player does with an object.</summary>
public unsafe struct EnbActionPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Action;                  // +0x10
    public uint Target;                 // +0x14
    public int Value;                   // +0x18

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbActionPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbActionPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>008764C0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbActionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x2C);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Action, 4);
        EnbPacketWriter.Bytes(to, &self->Target, 4);
        EnbPacketWriter.Bytes(to, &self->Value, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x10;    // 008765B0
}

/// <summary>0x5A (constructor 008AEAE0, table 00B0C234): the verbs of an object, or no more of them. The two ids go in network order, the kind does not.</summary>
public unsafe struct EnbVerbRequestPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Target;                 // +0x10
    public int Kind;                    // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbVerbRequestPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbVerbRequestPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>008AEC00.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbVerbRequestPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x5A);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, &self->Target);
        EnbPacketWriter.Bytes(to, &self->Kind, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 008AED00
}

/// <summary>0x27 (constructor 00894CA0, table 00B0AE34): items from one place to another, all in network order.</summary>
public unsafe struct EnbInventoryTransactionPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint From;                   // +0x10
    public uint FromSlot;               // +0x14
    public uint To;                     // +0x18
    public uint ToSlot;                 // +0x1C
    public uint Count;                  // +0x20

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbInventoryTransactionPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbInventoryTransactionPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>00894E30.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbInventoryTransactionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x27);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, &self->From);
        EnbPacketWriter.Network32(to, &self->FromSlot);
        EnbPacketWriter.Network32(to, &self->To);
        EnbPacketWriter.Network32(to, &self->ToSlot);
        EnbPacketWriter.Network32(to, &self->Count);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x18;    // 00894F50
}

/// <summary>0x28 (constructor 00894FC0, table 00B0AE64): an inventory in another order, all in network order.</summary>
public unsafe struct EnbInventorySortPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Inventory;              // +0x10
    public uint First;                  // +0x14
    public uint Second;                 // +0x18
    public uint Third;                  // +0x1C
    public byte Reverse;                // +0x20

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbInventorySortPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbInventorySortPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>00895150.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbInventorySortPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x28);
        EnbPacketWriter.Network32(to, &self->Id);
        EnbPacketWriter.Network32(to, &self->Inventory);
        EnbPacketWriter.Network32(to, &self->First);
        EnbPacketWriter.Network32(to, &self->Second);
        EnbPacketWriter.Network32(to, &self->Third);
        EnbPacketWriter.Boolean(to, &self->Reverse);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x15;    // 00895260
}

/// <summary>0x29 (constructor 00895C00, table 00B0AEC4): bits of the state of an item, on or off.</summary>
public unsafe struct EnbItemStatesPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public uint Mask;                   // +0x10
    public byte On;                     // +0x14
    public byte Kind;                   // +0x15
    public byte Slot;                   // +0x16

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbItemStatesPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbItemStatesPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>00895D70.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbItemStatesPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x29);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Mask, 4);
        EnbPacketWriter.Bytes(to, &self->On, 1);
        EnbPacketWriter.Bytes(to, &self->Kind, 1);
        EnbPacketWriter.Bytes(to, &self->Slot, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0xB;    // 00895E60
}

/// <summary>0x5D (constructor 008AE810, table 00B0C204): an item is used.</summary>
public unsafe struct EnbUseItemPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public byte Inventory;              // +0x10
    public byte Slot;                   // +0x11

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbUseItemPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbUseItemPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>008AE970.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbUseItemPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x5D);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Inventory, 1);
        EnbPacketWriter.Bytes(to, &self->Slot, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x6;    // 008AEA50
}

/// <summary>0x4E (constructor 008A2D70, table 00B0B868): into a station, out of it, and what is done in it.</summary>
public unsafe struct EnbStationActionPacket
{
    public EnbPacket Base;
    public uint Id;                     // +0x0C
    public int Station;                 // +0x10
    public byte Action;                 // +0x14

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbStationActionPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbStationActionPacket* self)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
    }

    /// <summary>008A2EB0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbStationActionPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x4E);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        EnbPacketWriter.Bytes(to, &self->Station, 4);
        EnbPacketWriter.Bytes(to, &self->Action, 1);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 0x9;    // 008A2F90
}

/// <summary>0x68 (constructor 00887CC0, table 00B0A698 over 0x67's 00B0A65C): something was done with a gadget of that name. The name is the sender's.</summary>
public unsafe struct EnbGadgetDonePacket
{
    public EnbPacket Base;
    public int Action;                  // +0x0C
    public byte* Name;                  // +0x10
    public short NameSize;              // +0x14: with its 0
    public uint Id;                     // +0x18

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbGadgetDonePacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbGadgetDonePacket* self, uint id, int action, byte* name)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Action = action;
        self->Name = name;
        self->NameSize = (short)EnbPacketWriter.CStringSize(name);
        self->Id = id;
        self->Base.Vt = Table;
    }

    /// <summary>00887EC0 over 00887B30.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbGadgetDonePacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x68);
        EnbPacketWriter.Bytes(to, &self->NameSize, 2);
        EnbPacketWriter.Bytes(to, &self->Action, 4);
        EnbPacketWriter.Bytes(to, self->Name, self->NameSize);
        EnbPacketWriter.Bytes(to, &self->Id, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => ((EnbGadgetDonePacket*)self)->NameSize + 0xA;   // 00887EA0
}

/// <summary>0x82 (constructor 008A0380, table 00B0B5F4): the ship as the player has bought it; the id behind it in network order.</summary>
public unsafe struct EnbShipLooksPacket
{
    public EnbPacket Base;
    public EnbShipData Ship;            // +0x0C
    public uint Id;                     // +0x16C

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbShipLooksPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbShipLooksPacket* self, uint id, EnbShipData* ship)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Id = id;
        self->Ship = *ship;
        self->Ship.Vt = EnbShipData.Table;
        self->Base.Vt = Table;
    }

    /// <summary>008A05F0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbShipLooksPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x82);
        EnbPacketWriter.Part(to, &self->Ship);
        EnbPacketWriter.Network32(to, &self->Id);
        return to;
    }

    private static int BodySize(EnbPacket* self) => EnbShipData.WireSize + 4;       // 008A06C0
}
