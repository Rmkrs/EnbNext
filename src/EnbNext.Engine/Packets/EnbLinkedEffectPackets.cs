using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine.Packets;

// Effects from an object to something else, and what is painted on an object: 0x0B, 0x0C, 0x0D, 0x0E, 0x10, 0x11, 0xB2. The names of the fields
// are those of retail's log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>What the four linked effects share: the chain of bone names from a text with its 0, and its bytes when it is written.</summary>
internal static unsafe class EnbLinkedEffect
{
    public static void ReadChain(EnbPacketEnvelope* from, EnbBoneNameChain* chain)
    {
        byte* text = EnbPacketReader.CString(from);
        if (text == null) return;
        EnbHeapString name = default;
        name.Construct(text);
        chain->Assign(in name);
        name.Destruct();
        EnbRetailHeap.FreeMemory(text);
    }

    public static int ChainSize(EnbBoneNameChain* chain)
    {
        EnbHeapString text = default;
        chain->ToText(&text);
        int size = EnbPacketWriter.CStringSize(text.CStr());
        text.Destruct();
        return size;
    }
}

/// <summary>0x0B Object_To_Object_Effect (constructor 00883A60, table 00B0A438): flags of two bytes (twelve of them, vt+0x28), the fields
/// that are always there, then those whose flag is set.</summary>
public unsafe struct EnbObjectToObjectEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C: flag 0, else 0
    public uint TimeStamp;              // +0x10: flag 1, else 0
    public int SourceId;                // +0x14
    public EnbBoneNameChain Bones;      // +0x18
    public int TargetId;                // +0x2C
    public short Duration;              // +0x30: flag 2, else 0
    public short Effect;                // +0x32: EffectDescID
    public short Field34;               // +0x34: flag 3, else 0
    public short Field36;               // +0x36: flag 4, else 0
    public bool OutsideTargetRadius;    // +0x38: flag 5 itself
    public Vector3 TargetOffset;        // +0x3C: flag 6, else 0
    public float Scale;                 // +0x48: flag 7, else 1
    public Vector3 HsvShift;            // +0x4C: flags 8, 9 and 10, else 0
    public float Speedup;               // +0x58: flag 11, else 1
    public int Slot18;                  // +0x5C: what vt+0x18 answers; never set

    private const uint FlagCount = 12;  // vt+0x28, 008843F0

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbObjectToObjectEffectPacket), &EnbLinkedEffectProcess.ObjectToObject, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbObjectToObjectEffectPacket>(Table);
        self->EffectId = 0;
        self->TimeStamp = 0;
        self->SourceId = 0;
        self->Bones.Construct();
        self->TargetId = 0;
        self->Duration = 0;
        self->Effect = 0;
        self->Field34 = 0;
        self->Field36 = 0;
        self->OutsideTargetRadius = false;
        self->TargetOffset = default;   // 00BF4160, set to 0 at start-up (008826E0)
        self->Scale = 1f;               // 00B0A394
        self->HsvShift = default;       // 00BF4150 (008826B0)
        self->Speedup = 1f;             // 00B0A398
        uint flags = 0;
        EnbPacketReader.Flags(from, FlagCount, &flags);
        EnbPacketReader.Bytes(from, &self->SourceId, 4);
        EnbPacketReader.Bytes(from, &self->TargetId, 4);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbLinkedEffect.ReadChain(from, &self->Bones);
        EnbPacketReader.BytesIfFlag(from, flags, 0, &self->EffectId, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 1, &self->TimeStamp, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 2, &self->Duration, 2);
        EnbPacketReader.BytesIfFlag(from, flags, 6, &self->TargetOffset, 12);     // before flags 3 and 4
        EnbPacketReader.BytesIfFlag(from, flags, 3, &self->Field34, 2);
        EnbPacketReader.BytesIfFlag(from, flags, 4, &self->Field36, 2);
        EnbPacketReader.BytesIfFlag(from, flags, 7, &self->Scale, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 8, &self->HsvShift.X, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 9, &self->HsvShift.Y, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 10, &self->HsvShift.Z, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 11, &self->Speedup, 4);
        if (EnbPacketReader.HasFlag(flags, 5)) self->OutsideTargetRadius = true;
        return &self->Base;
    }

    /// <summary>008839C0 with 00883A10.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbObjectToObjectEffectPacket*)self)->Bones.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>00884020 (008841D0, 00884050): the size the packet would have when it is written again, from its fields.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbObjectToObjectEffectPacket*)packet;
        int size = 2 + 10 + EnbLinkedEffect.ChainSize(&self->Bones);
        if (self->EffectId != 0) size += 4;
        if (self->TimeStamp != 0) size += 4;
        if (self->Duration != 0) size += 2;
        if (EnbObjectEffectPacket.Differs(self->TargetOffset.X, 0f) || EnbObjectEffectPacket.Differs(self->TargetOffset.Y, 0f)
            || EnbObjectEffectPacket.Differs(self->TargetOffset.Z, 0f)) size += 12;
        if (self->Field34 != 0) size += 2;
        if (self->Field36 != 0) size += 2;
        if (EnbObjectEffectPacket.Differs(self->Scale, 1f)) size += 4;
        if (EnbObjectEffectPacket.Differs(self->HsvShift.X, 0f)) size += 4;
        if (EnbObjectEffectPacket.Differs(self->HsvShift.Y, 0f)) size += 4;
        if (EnbObjectEffectPacket.Differs(self->HsvShift.Z, 0f)) size += 4;
        if (EnbObjectEffectPacket.Differs(self->Speedup, 1f)) size += 4;
        return size;
    }
}

/// <summary>0x0C Object_To_Effect_Effect (constructor 00884790, table 00B0A46C).</summary>
public unsafe struct EnbObjectToEffectEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C
    public uint TimeStamp;              // +0x10
    public int SourceId;                // +0x14
    public EnbBoneNameChain Bones;      // +0x18
    public int TargetId;                // +0x2C
    public short Duration;              // +0x30
    public short Effect;                // +0x32: EffectDescID
    public short Field34;               // +0x34
    public short Field36;               // +0x36
    public Vector3 TargetOffset;        // +0x38
    public float Scale;                 // +0x44
    public Vector3 HsvShift;            // +0x48
    public float Speedup;               // +0x54
    public int Slot18;                  // +0x58: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbObjectToEffectEffectPacket), &EnbLinkedEffectProcess.ObjectToEffect, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbObjectToEffectEffectPacket>(Table);
        self->Bones.Construct();
        EnbPacketReader.Bytes(from, &self->EffectId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->SourceId, 4);
        EnbLinkedEffect.ReadChain(from, &self->Bones);
        EnbPacketReader.Bytes(from, &self->TargetId, 4);
        EnbFrameTexts.Object((uint)self->TargetId); // Next's own
        EnbPacketReader.Bytes(from, &self->Duration, 2);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbPacketReader.Bytes(from, &self->TargetOffset, 12);
        EnbPacketReader.Bytes(from, &self->Field34, 2);
        EnbPacketReader.Bytes(from, &self->Field36, 2);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        EnbPacketReader.Bytes(from, &self->Speedup, 4);
        return &self->Base;
    }

    /// <summary>008846F0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbObjectToEffectEffectPacket*)self)->Bones.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>00884BC0.</summary>
    private static int BodySize(EnbPacket* self) => EnbLinkedEffect.ChainSize(&((EnbObjectToEffectEffectPacket*)self)->Bones) + 0x38;
}

/// <summary>0x0D Object_To_Point_Effect (constructor 00884FC0, table 00B0A49C).</summary>
public unsafe struct EnbObjectToPointEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C
    public uint TimeStamp;              // +0x10
    public int SourceId;                // +0x14
    public EnbBoneNameChain Bones;      // +0x18
    public Vector3 TargetPoint;         // +0x2C
    public short Duration;              // +0x38
    public short Effect;                // +0x3A: EffectDescID
    public float Scale;                 // +0x3C
    public Vector3 HsvShift;            // +0x40
    public float Speedup;               // +0x4C
    public int Slot18;                  // +0x50: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbObjectToPointEffectPacket), &EnbLinkedEffectProcess.ObjectToPoint, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbObjectToPointEffectPacket>(Table);
        self->Bones.Construct();
        EnbPacketReader.Bytes(from, &self->EffectId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->SourceId, 4);
        EnbLinkedEffect.ReadChain(from, &self->Bones);
        EnbPacketReader.Bytes(from, &self->TargetPoint, 12);
        EnbPacketReader.Bytes(from, &self->Duration, 2);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        EnbPacketReader.Bytes(from, &self->Speedup, 4);
        return &self->Base;
    }

    /// <summary>00884F20.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbObjectToPointEffectPacket*)self)->Bones.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>008853A0.</summary>
    private static int BodySize(EnbPacket* self) => EnbLinkedEffect.ChainSize(&((EnbObjectToPointEffectPacket*)self)->Bones) + 0x30;
}

/// <summary>0x0E Object_To_Object_Duration_Linked_Effect (constructor 00885750, table 00B0A4CC).</summary>
public unsafe struct EnbDurationLinkedEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C
    public uint TimeStamp;              // +0x10
    public int SourceId;                // +0x14
    public EnbBoneNameChain Bones;      // +0x18
    public int TargetId;                // +0x2C
    public short DurationEffect;        // +0x30: DurationLinkedEffectDescID
    public short Effect;                // +0x32: EffectDescID
    public short Field34;               // +0x34
    public short Field36;               // +0x36
    public byte OutsideTargetRadius;    // +0x38
    public Vector3 TargetOffset;        // +0x3C
    public float Scale;                 // +0x48
    public Vector3 HsvShift;            // +0x4C
    public float Speedup;               // +0x58
    public int Slot18;                  // +0x5C: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbDurationLinkedEffectPacket), &EnbLinkedEffectProcess.DurationLinked, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbDurationLinkedEffectPacket>(Table);
        self->Bones.Construct();
        EnbPacketReader.Bytes(from, &self->EffectId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->SourceId, 4);
        EnbLinkedEffect.ReadChain(from, &self->Bones);
        EnbPacketReader.Bytes(from, &self->TargetId, 4);
        EnbFrameTexts.Object((uint)self->TargetId); // Next's own
        EnbPacketReader.Bytes(from, &self->DurationEffect, 2);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbPacketReader.Bytes(from, &self->TargetOffset, 12);
        EnbPacketReader.Bytes(from, &self->Field34, 2);
        EnbPacketReader.Bytes(from, &self->Field36, 2);
        EnbPacketReader.Bytes(from, &self->OutsideTargetRadius, 1);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        EnbPacketReader.Bytes(from, &self->Speedup, 4);
        return &self->Base;
    }

    /// <summary>008856B0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbDurationLinkedEffectPacket*)self)->Bones.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>00885BB0.</summary>
    private static int BodySize(EnbPacket* self) => EnbLinkedEffect.ChainSize(&((EnbDurationLinkedEffectPacket*)self)->Bones) + 0x39;
}

/// <summary>An entry of 0x10 (0x18 bytes).</summary>
public struct EnbDecalEntry
{
    public int Field00;                 // +0x00
    public int Field04;                 // +0x04
    public Vector4 Field08;             // +0x08
}

/// <summary>0x10 Decal (constructor 008807B0, table 00B0A200). The count is a signed short; an entry the frame has no bytes for is the one
/// before it once more, as retail reads all of them into the same place on its stack (0 before the first).</summary>
public unsafe struct EnbDecalPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public EnbHeapVector<EnbDecalEntry> Decals;     // +0x10
    public int Slot18;                  // +0x20: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbDecalPacket), &EnbDecalProcess.Decal, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbDecalPacket>(Table);
        self->Decals.Construct();
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        short count = 0;
        EnbPacketReader.Bytes(from, &count, 2);
        self->Decals.Reserve(count);
        EnbDecalEntry entry = default;
        for (int i = 0; i < count; i++)
        {
            EnbPacketReader.Bytes(from, &entry.Field00, 4);
            EnbPacketReader.Bytes(from, &entry.Field04, 4);
            EnbPacketReader.Bytes(from, &entry.Field08, 16);
            self->Decals.Append(&entry);
        }
        return &self->Base;
    }

    /// <summary>00880740 with 00880770.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbDecalPacket*)self)->Decals.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbDecalPacket*)self)->Decals.Count * 0x18 + 6;   // 00880D00
}

/// <summary>An entry of 0x11 (0x20 bytes): two pairs of a number and a colour.</summary>
public struct EnbColorizationEntry
{
    public int Field00;                 // +0x00
    public Vector3 Field04;             // +0x04
    public int Field10;                 // +0x10
    public Vector3 Field14;             // +0x14
}

/// <summary>0x11 Colorization (constructor 0087F510, table 00B0A110): counted and read as 0x10.</summary>
public unsafe struct EnbColorizationPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public EnbHeapVector<EnbColorizationEntry> Regions;     // +0x10
    public int Slot18;                  // +0x20: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbColorizationPacket), &EnbDecalProcess.Colorization, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbColorizationPacket>(Table);
        self->Regions.Construct();
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        short count = 0;
        EnbPacketReader.Bytes(from, &count, 2);
        self->Regions.Reserve(count);
        EnbColorizationEntry entry = default;
        for (int i = 0; i < count; i++)
        {
            EnbPacketReader.Bytes(from, &entry.Field00, 4);
            EnbPacketReader.Bytes(from, &entry.Field04, 12);
            EnbPacketReader.Bytes(from, &entry.Field10, 4);
            EnbPacketReader.Bytes(from, &entry.Field14, 12);
            self->Regions.Append(&entry);
        }
        return &self->Base;
    }

    /// <summary>0087F4A0 with 0087F4D0.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        ((EnbColorizationPacket*)self)->Regions.Destruct();
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbColorizationPacket*)self)->Regions.Count * 0x20 + 6;   // 0087F870
}

/// <summary>0xB2 NameDecal (constructor 00880EE0, table 00B0A230): the name is 32 bytes as they come, with or without a 0.</summary>
public unsafe struct EnbNameDecalPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public fixed byte Name[0x20];       // +0x10
    public Vector3 Rgb;                 // +0x30
    public int Slot18;                  // +0x3C: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbNameDecalPacket), &EnbDecalProcess.NameDecal, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbNameDecalPacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, self->Name, 0x20);
        EnbPacketReader.Bytes(from, &self->Rgb, 12);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x30;   // 00881080
}
