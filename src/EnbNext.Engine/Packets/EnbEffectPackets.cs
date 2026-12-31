using System.Numerics;
using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

// Effects on one object or at a point, the render states and the damage: 0x09, 0x0A, 0x0F, 0x2F, 0x30, 0x31, 0x32, 0x64. The names of
// the fields are those of retail's log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the
// constructor.

/// <summary>0x09 Object_Effect (constructor 00882980, table 00B0A3A0): flags of one byte (seven of them, vt+0x28), two fields that are
/// always there, then those whose flag is set.</summary>
public unsafe struct EnbObjectEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C: flag 0, else 0
    public uint TimeStamp;              // +0x10: flag 1, else 0
    public int GameId;                  // +0x14
    public short Duration;              // +0x18: flag 2, else 0
    public short Effect;                // +0x1A: EffectDescID, the section of effect.ini
    public float Scale;                 // +0x1C: flag 3, else 1
    public Vector3 HsvShift;            // +0x20: flags 4, 5 and 6, else 0
    public int Slot18;                  // +0x2C: what vt+0x18 answers; never set

    private const uint FlagCount = 7;   // vt+0x28, 00883230

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbObjectEffectPacket), &EnbEffectProcess.ObjectEffect, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbObjectEffectPacket>(Table);
        self->EffectId = 0;
        self->TimeStamp = 0;
        self->GameId = 0;
        self->Duration = 0;
        self->Effect = 0;
        self->Scale = 1f;               // 00B0A394
        self->HsvShift = default;       // 00BF4150, set to 0 at start-up (008826B0)
        uint flags = 0;
        EnbPacketReader.Flags(from, FlagCount, &flags);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbPacketReader.BytesIfFlag(from, flags, 0, &self->EffectId, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 1, &self->TimeStamp, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 2, &self->Duration, 2);
        EnbPacketReader.BytesIfFlag(from, flags, 3, &self->Scale, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 4, &self->HsvShift.X, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 5, &self->HsvShift.Y, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 6, &self->HsvShift.Z, 4);
        return &self->Base;
    }

    /// <summary>00883060: the size the packet would have when it is written again, from its fields. Retail's slip is kept: the third number
    /// of the shift sets flag 5 as well, never flag 6, so its bytes are not counted.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbObjectEffectPacket*)packet;
        int size = 1 + 6;
        if (self->EffectId != 0) size += 4;
        if (self->TimeStamp != 0) size += 4;
        if (self->Duration != 0) size += 2;
        if (Differs(self->Scale, 1f)) size += 4;
        if (Differs(self->HsvShift.X, 0f)) size += 4;
        if (Differs(self->HsvShift.Y, 0f) || Differs(self->HsvShift.Z, 0f)) size += 4;
        return size;
    }

    /// <summary>FCOMP, FNSTSW, TEST AH, 0x40: a number that is none does not differ.</summary>
    internal static bool Differs(float value, float from) => value < from || value > from;
}

/// <summary>0x0A Point_Effect (constructor 008834D0, table 00B0A408).</summary>
public unsafe struct EnbPointEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C
    public uint TimeStamp;              // +0x10
    public Vector3 Location;            // +0x14
    public short Duration;              // +0x20
    public short Effect;                // +0x22: EffectDescID
    public float Scale;                 // +0x24
    public Vector3 HsvShift;            // +0x28

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbPointEffectPacket), &EnbEffectProcess.PointEffect, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbPointEffectPacket>(Table);
        EnbPacketReader.Bytes(from, &self->EffectId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->Location, 12);
        EnbPacketReader.Bytes(from, &self->Duration, 2);
        EnbPacketReader.Bytes(from, &self->Effect, 2);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x28;   // 008836E0
}

/// <summary>0x0F Remove_Effect (constructor 00885E30, table 00B0A4FC).</summary>
public unsafe struct EnbRemoveEffectPacket
{
    public EnbPacket Base;
    public int EffectId;                // +0x0C
    public int Slot18;                  // +0x10: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRemoveEffectPacket), &EnbEffectProcess.RemoveEffect, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRemoveEffectPacket>(Table);
        EnbPacketReader.Bytes(from, &self->EffectId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00885F80
}

/// <summary>0x2F Initialize_Render_State (constructor 008A1A60, table 00B0B718).</summary>
public unsafe struct EnbInitRenderStatePacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public uint RenderStateId;          // +0x10
    public uint LinkId;                 // +0x14
    public int Slot18;                  // +0x18: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbInitRenderStatePacket), &EnbEffectProcess.InitRenderState, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbInitRenderStatePacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->RenderStateId, 4);
        EnbPacketReader.Bytes(from, &self->LinkId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 008A1C00
}

/// <summary>0x30 Activate_Render_State (constructor 008A1D70, table 00B0B748), 0x31 Activate_Next_Render_State_Once (008A2050,
/// 00B0B778) and 0x32 Deactivate_Render_State (008A2330, 00B0B7A8): three classes with the same fields and their own work.</summary>
public unsafe struct EnbRenderStatePacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public uint RenderStateId;          // +0x10
    public int Slot18;                  // +0x14: what vt+0x18 answers; never set

    private struct Activate;
    private struct ActivateNextOnce;
    private struct Deactivate;

    public static readonly EnbPacketVt* ActivateTable = EnbPacketBase.MakeTable(typeof(Activate), &EnbEffectProcess.ActivateRenderState, &BodySize);
    public static readonly EnbPacketVt* ActivateNextOnceTable = EnbPacketBase.MakeTable(typeof(ActivateNextOnce), &EnbEffectProcess.ActivateNextRenderStateOnce, &BodySize);
    public static readonly EnbPacketVt* DeactivateTable = EnbPacketBase.MakeTable(typeof(Deactivate), &EnbEffectProcess.DeactivateRenderState, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from, EnbPacketVt* table)
    {
        var self = EnbPacketBase.Create<EnbRenderStatePacket>(table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->RenderStateId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008A1EE0, 008A21C0, 008A24A0
}

/// <summary>0x64 Client Damage Packet (constructor 00880030, table 00B0A1A0).</summary>
public unsafe struct EnbDamagePacket
{
    public EnbPacket Base;
    public float Damage;                // +0x0C
    public float Modifier;              // +0x10
    public int Type;                    // +0x14
    public int Inflicted;               // +0x18
    public int Source;                  // +0x1C
    public int Victim;                  // +0x20

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbDamagePacket), &EnbDamageProcess.Damage, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbDamagePacket>(Table);
        EnbPacketReader.Bytes(from, &self->Damage, 4);
        EnbPacketReader.Bytes(from, &self->Modifier, 4);
        EnbPacketReader.Bytes(from, &self->Type, 4);
        EnbPacketReader.Bytes(from, &self->Inflicted, 4);
        EnbPacketReader.Bytes(from, &self->Source, 4);
        EnbPacketReader.Bytes(from, &self->Victim, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x18;   // 00880220
}
