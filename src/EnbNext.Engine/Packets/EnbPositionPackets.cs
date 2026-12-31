using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

// The packets that move objects: 0x08, 0x3E, 0x3F, 0x40, 0x41, 0x46 (packets/pkup.cpp). The names of the fields are those of
// retail's log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>What 0x08 and 0x3E do with numbers that are not finite: they report them and go on with them.</summary>
internal static unsafe class EnbPositionCheck
{
    private const uint File = 0x00BB6770;

    /// <summary>One report for a field of <paramref name="count"/> numbers, at the first that is infinite or no number.</summary>
    public static void Finite(void* numbers, int count, uint text, int line)
    {
        for (int i = 0; i < count; i++)
        {
            if ((((uint*)numbers)[i] & 0x7F800000) != 0x7F800000) continue;
            EnbRetailReport.ReportAssertionFailure(text, File, line);
            return;
        }
    }
}

/// <summary>0x08 Simple_Positional_Update (constructor 008AC1B0, table 00B0C0E8).</summary>
public unsafe struct EnbSimplePositionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public uint TimeStamp;              // +0x10
    public Vector3 Position;            // +0x14
    public Quaternion Orientation;      // +0x20
    public Vector3 Velocity;            // +0x30
    public int Slot18, Slot1C;          // +0x3C, +0x40: what vt+0x18 and vt+0x1C answer; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSimplePositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSimplePositionPacket>(Table);
        Read(self, from);
        return &self->Base;
    }

    /// <summary>The constructor behind the base; 0x46 starts with it.</summary>
    internal static void Read(EnbSimplePositionPacket* self, EnbPacketEnvelope* from)
    {
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->Position, 12);
        EnbPacketReader.Bytes(from, &self->Orientation, 16);
        EnbPacketReader.Bytes(from, &self->Velocity, 12);
        EnbPositionCheck.Finite(&self->Position, 3, 0x00BB67D8, 0x5F);
        EnbPositionCheck.Finite(&self->Orientation, 4, 0x00BB67BC, 0x60);
        EnbPositionCheck.Finite(&self->Velocity, 3, 0x00BB67A4, 0x61);
    }

    private static int BodySize(EnbPacket* self) => 0x30;   // 008AC510

    /// <summary>ProcessSimplePositionalUpdatePacket 00733DC0: a place, a turn or a speed that is not finite is reported and the update dropped.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbSimplePositionPacket*)packet;
        var client = (EnbClientBase)to;
        if (!EnbPositionProcess.AreFinite((float*)&self->Position, 10))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9554C, EnbPacketProcess.File, 0x17B);
            return true;
        }
        self->TimeStamp = client.ToClientTime(self->TimeStamp);
        bool refused = EnbPositionUpdateChecks.RefusesTime(client, self->TimeStamp);
        client.CountDrift(self->TimeStamp, refused);
        if (client.FindClientObjectByObjectId((uint)self->GameId) is { } obj && !refused && !EnbPositionUpdateChecks.RefusesLink(client, (uint)self->GameId, null))
            EnbPositionProcess.Put(obj, EnbPositionProcess.Simple, client, (EnbSimplePositionalData*)&self->TimeStamp, &Update, &Make);
        return true;
    }

    private static void Update(EnbPositionState* state, EnbClientBase client, EnbSimplePositionalData* data) => EnbSimplePositionState.Update(state, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbSimplePositionalData* data) => EnbSimplePositionState.New(data);
}

/// <summary>0x3E Advanced_Positional_Update (constructor 008ACAB0, table 00B0C11C): flags of two bytes (nine of them, vt+0x28), then
/// the fields that are always there and those whose flag is set. Everything is 0 before, the period 500.</summary>
public unsafe struct EnbAdvancedPositionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public uint TimeStamp;              // +0x10
    public Vector3 Position;            // +0x14
    public Quaternion Orientation;      // +0x20
    public float CurrentSpeed;          // +0x30: flag 0
    public float SetSpeed;              // +0x34: flag 1, else the current speed
    public float Acceleration;          // +0x38: flag 2
    public float RotY;                  // +0x3C: flag 3
    public float DesiredY;              // +0x40: flag 4, else pi with the sign of RotY
    public float RotZ;                  // +0x44: flag 5
    public float DesiredZ;              // +0x48: flag 6, else 1000 with the sign of RotZ
    public Vector3 ImpartedVelocity;    // +0x4C: flag 7
    public float ImpartedSpin;          // +0x58: flag 7
    public float ImpartedRoll;          // +0x5C: flag 7
    public float ImpartedPitch;         // +0x60: flag 7
    public uint MovementId;             // +0x64
    public uint UpdatePeriod;           // +0x68: flag 8
    public int Slot18, Slot1C;          // +0x6C, +0x70: what vt+0x18 and vt+0x1C answer; 0

    private const uint FlagCount = 9;   // vt+0x28, 008AD9D0

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbAdvancedPositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbAdvancedPositionPacket>(Table);
        var head = self->Base;
        *self = default;
        self->Base = head;
        self->UpdatePeriod = 500;
        uint flags = 0;
        EnbPacketReader.Flags(from, FlagCount, &flags);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->Position, 12);
        EnbPacketReader.Bytes(from, &self->Orientation, 16);
        EnbPacketReader.Bytes(from, &self->MovementId, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 0, &self->CurrentSpeed, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 1, &self->SetSpeed, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 2, &self->Acceleration, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 3, &self->RotY, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 4, &self->DesiredY, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 5, &self->RotZ, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 6, &self->DesiredZ, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 7, &self->ImpartedVelocity, 12);
        EnbPacketReader.BytesIfFlag(from, flags, 7, &self->ImpartedSpin, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 7, &self->ImpartedRoll, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 7, &self->ImpartedPitch, 4);
        EnbPacketReader.BytesIfFlag(from, flags, 8, &self->UpdatePeriod, 4);
        if (!EnbPacketReader.HasFlag(flags, 1)) *(uint*)&self->SetSpeed = *(uint*)&self->CurrentSpeed;    // moved as a whole number
        if (!EnbPacketReader.HasFlag(flags, 4)) self->DesiredY = self->RotY > 0f ? MathF.PI : -MathF.PI;  // 00AE78F8, 00B0247C
        if (!EnbPacketReader.HasFlag(flags, 6)) self->DesiredZ = self->RotZ > 0f ? 1000f : -1000f;        // 00AE73B4, 00B02468
        EnbPositionCheck.Finite(&self->ImpartedVelocity, 3, 0x00BB6B34, 0x115);
        EnbPositionCheck.Finite(&self->ImpartedSpin, 1, 0x00BB6B08, 0x116);
        EnbPositionCheck.Finite(&self->ImpartedRoll, 1, 0x00BB6ADC, 0x117);
        EnbPositionCheck.Finite(&self->ImpartedPitch, 1, 0x00BB6AAC, 0x118);
        EnbPositionCheck.Finite(&self->RotZ, 1, 0x00BB6A88, 0x119);
        EnbPositionCheck.Finite(&self->RotY, 1, 0x00BB6A64, 0x11A);
        EnbPositionCheck.Finite(&self->Acceleration, 1, 0x00BB6A38, 0x11B);
        EnbPositionCheck.Finite(&self->CurrentSpeed, 1, 0x00BB6A0C, 0x11C);
        EnbPositionCheck.Finite(&self->SetSpeed, 1, 0x00BB69E4, 0x11D);
        return &self->Base;
    }

    /// <summary>008AD9A0: the size the packet would have when it is written again, from its fields (008AD300, 008AD220). It is not always
    /// that of the frame: a flag whose field holds the default does not count.</summary>
    private static int BodySize(EnbPacket* self)
    {
        uint flags = FlagsOf((EnbAdvancedPositionPacket*)self);
        int size = 2 + 0x28;            // 00887880: two bytes for nine flags
        for (byte bit = 0; bit < FlagCount; bit++)
        {
            if (EnbPacketReader.HasFlag(flags, bit)) size += bit == 7 ? 24 : 4;
        }
        return size;
    }

    /// <summary>ProcessAdvancedPositionalUpdatePacket 00734130: as 0x08, but only the place, the turn, the speed and the push are looked at. The player's
    /// own ship has a state of its own, and every 33rd update of it asks for the server's time.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbAdvancedPositionPacket*)packet;
        var client = (EnbClientBase)to;
        if (!EnbPositionProcess.AreFinite((float*)&self->Position, 8) || !EnbPositionProcess.AreFinite((float*)&self->ImpartedVelocity, 3))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B955E4, EnbPacketProcess.File, 0x199);
            return true;
        }
        self->TimeStamp = client.ToClientTime(self->TimeStamp);
        bool refused = EnbPositionUpdateChecks.RefusesTime(client, self->TimeStamp);
        client.CountDrift(self->TimeStamp, refused);
        if (client.FindClientObjectByObjectId((uint)self->GameId) is not { } obj) return true;
        bool own = (uint)self->GameId == client.PlayerObjectId;
        if (own) client.CountOwnUpdate(ref client.OwnUpdates3E);
        if (refused || EnbPositionUpdateChecks.RefusesTimeOffset((int)self->UpdatePeriod)
            || EnbPositionUpdateChecks.RefusesLink(client, (uint)self->GameId, null)) return true;
        self->TimeStamp = EnbPositionUpdateChecks.TimeToStepFrom(client, self->TimeStamp);
        var data = (EnbAdvancedPositionalData*)&self->TimeStamp;
        if (own) EnbPositionProcess.PutUnder(obj, EnbPositionProcess.LocalPlayer, client, data, &UpdateOwn, &MakeOwn);
        else EnbPositionProcess.PutUnder(obj, EnbPositionProcess.Ship, client, data, &Update, &Make);
        return true;
    }

    private static void UpdateOwn(EnbPositionState* state, EnbClientBase client, EnbAdvancedPositionalData* data) => EnbLocalPlayerPositionState.Update(state, data, client.FrameTime);
    private static EnbPositionState* MakeOwn(EnbClientBase client, EnbAdvancedPositionalData* data) => EnbLocalPlayerPositionState.New(client.FrameTime, data);
    private static void Update(EnbPositionState* state, EnbClientBase client, EnbAdvancedPositionalData* data) => EnbShipPositionState.Update(state, client.FrameTime, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbAdvancedPositionalData* data) => EnbShipPositionState.New(client.FrameTime, data);

    /// <summary>008AD300, the comparisons as its FCOMs take a number that is none.</summary>
    private static uint FlagsOf(EnbAdvancedPositionPacket* self)
    {
        const double SpeedStep = 0.00009999999747378752;    // 00AE7850
        uint flags = 0;
        bool speed = MathF.Abs(self->SetSpeed - self->CurrentSpeed) >= SpeedStep;
        if (self->CurrentSpeed is < 0f or > 0f) flags |= 1 << 0;
        if (speed) flags |= 1 << 1;
        if (self->Acceleration is < 0f or > 0f && speed) flags |= 1 << 2;
        if (Counts(self->RotY)) flags |= 1 << 3;
        if (Counts(self->RotY) && !IsDefault(self->RotY, self->DesiredY, 0x40490FDB)) flags |= 1 << 4;
        if (Counts(self->RotZ)) flags |= 1 << 5;
        if (Counts(self->RotZ) && !IsDefault(self->RotZ, self->DesiredZ, 0x447A0000)) flags |= 1 << 6;
        float* velocity = &self->ImpartedVelocity.X;
        if (MathF.Abs(velocity[0]) >= Small || MathF.Abs(velocity[1]) >= Small || MathF.Abs(velocity[2]) >= Small
            || Counts(self->ImpartedSpin) || Counts(self->ImpartedRoll) || Counts(self->ImpartedPitch)) flags |= 1 << 7;
        if (self->UpdatePeriod != 500) flags |= 1 << 8;
        return flags;
    }

    private const float Small = 9.999999974752427e-7f;      // 00B0C0AC

    private static bool Counts(float value) => !(Small > MathF.Abs(value));

    /// <summary>The wanted turn is what the constructor puts there without one: the same sign, compared by its bits.</summary>
    private static bool IsDefault(float turn, float wanted, int bits)
    {
        int value = BitConverter.SingleToInt32Bits(wanted);
        return turn > 0f && value == bits || !(turn >= 0f) && value == (bits | int.MinValue);
    }
}

/// <summary>0x3F Planet_Positional_Update (constructor 008ADDF0, table 00B0C16C).</summary>
public unsafe struct EnbPlanetPositionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public uint TimeStamp;              // +0x10
    public Vector3 Position;            // +0x14
    public int OrbitId;                 // +0x20
    public float OrbitDistance;         // +0x24
    public float OrbitAngle;            // +0x28
    public float OrbitRate;             // +0x2C
    public float RotateAngle;           // +0x30
    public float RotateRate;            // +0x34
    public float TiltAngle;             // +0x38

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbPlanetPositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbPlanetPositionPacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->TimeStamp, 4);
        EnbPacketReader.Bytes(from, &self->Position, 12);
        EnbPacketReader.Bytes(from, &self->OrbitId, 4);
        EnbPacketReader.Bytes(from, &self->OrbitDistance, 4);
        EnbPacketReader.Bytes(from, &self->OrbitAngle, 4);
        EnbPacketReader.Bytes(from, &self->OrbitRate, 4);
        EnbPacketReader.Bytes(from, &self->RotateAngle, 4);
        EnbPacketReader.Bytes(from, &self->RotateRate, 4);
        EnbPacketReader.Bytes(from, &self->TiltAngle, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x30;   // 008AE090

    /// <summary>00734A40. Its time counts for no drift.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbPlanetPositionPacket*)packet;
        var client = (EnbClientBase)to;
        self->TimeStamp = client.ToClientTime(self->TimeStamp);
        if (client.FindClientObjectByObjectId((uint)self->GameId) is not { } obj) return true;
        if (EnbPositionUpdateChecks.RefusesTime(client, self->TimeStamp)) return true;
        if (EnbPositionUpdateChecks.RefusesLink(client, (uint)self->GameId, EnbPositionUpdateChecks.NoneFor0((uint)self->OrbitId))) return true;
        EnbPositionProcess.Put(obj, EnbPositionProcess.Planet, client, (EnbPlanetPositionalData*)&self->TimeStamp, &Update, &Make);
        return true;
    }

    private static void Update(EnbPositionState* state, EnbClientBase client, EnbPlanetPositionalData* data) => EnbPlanetPositionState.Update(state, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbPlanetPositionalData* data) => EnbPlanetPositionState.New(data, client.Address);
}

/// <summary>0x40 Constant_Positional_Update (constructor 008ABBF0, table 00B0C0B4).</summary>
public unsafe struct EnbConstantPositionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public Vector3 Position;            // +0x10
    public Quaternion Orientation;      // +0x1C
    public int Slot18, Slot1C;          // +0x2C, +0x30: what vt+0x18 and vt+0x1C answer; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbConstantPositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbConstantPositionPacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->Position, 12);
        EnbPacketReader.Bytes(from, &self->Orientation, 16);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x20;   // 008ABDB0

    /// <summary>00733C80. The object's vt+0x3C after it is empty in every class (006F2CE0, 0070E530).</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbConstantPositionPacket*)packet;
        var client = (EnbClientBase)to;
        if (client.FindClientObjectByObjectId((uint)self->GameId) is { } obj)
            EnbPositionProcess.Put(obj, EnbPositionProcess.Fixed, client, (EnbConstantPositionalData*)&self->Position, &Update, &Make);
        return true;
    }

    private static void Update(EnbPositionState* state, EnbClientBase client, EnbConstantPositionalData* data) => EnbFixedPositionState.Update(state, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbConstantPositionalData* data) => EnbFixedPositionState.New(data);
}

/// <summary>0x41 FormationPositionalUpdate (constructor 008AE5C0, table 00B0C1D4). Its fields are 0 before they are read.</summary>
public unsafe struct EnbFormationPositionPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public int LeaderId;                // +0x10
    public Vector3 Offset;              // +0x14
    public int Field20;                 // +0x20: never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbFormationPositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbFormationPositionPacket>(Table);
        self->GameId = 0;
        self->LeaderId = 0;
        self->Offset = default;
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->LeaderId, 4);
        EnbPacketReader.Bytes(from, &self->Offset, 12);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x14;   // 008AE770

    /// <summary>00734740: the ship hangs on its leader. The updates of the player's own ship are counted apart from those of 0x3E.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbFormationPositionPacket*)packet;
        var client = (EnbClientBase)to;
        if (client.FindClientObjectByObjectId((uint)self->GameId) is not { } obj) return true;
        bool own = (uint)self->GameId == client.PlayerObjectId;
        if (own) client.CountOwnUpdate(ref client.OwnUpdates41);
        if (EnbPositionUpdateChecks.RefusesLink(client, (uint)self->GameId, (uint)self->LeaderId)) return true;
        var data = (EnbParentRelativeData*)&self->LeaderId;
        if (own) EnbPositionProcess.PutUnder(obj, EnbPositionProcess.LocalPlayer, client, data, &HangOwn, &MakeOwn);
        else EnbPositionProcess.PutUnder(obj, EnbPositionProcess.Ship, client, data, &Hang, &Make);
        return true;
    }

    private static void HangOwn(EnbPositionState* state, EnbClientBase client, EnbParentRelativeData* data) => EnbLocalPlayerPositionState.HangOn(state, data, client);
    private static EnbPositionState* MakeOwn(EnbClientBase client, EnbParentRelativeData* data) => EnbLocalPlayerPositionState.New(client, data);
    private static void Hang(EnbPositionState* state, EnbClientBase client, EnbParentRelativeData* data) => EnbShipPositionState.HangOn(state, client, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbParentRelativeData* data) => EnbShipPositionState.New(client, data);
}

/// <summary>0x46 Component_Positional_Update (constructor 008AE240, table 00B0C1A0): 0x08 with four fields more.</summary>
public unsafe struct EnbComponentPositionPacket
{
    public EnbSimplePositionPacket Simple;
    public float ImpartedDecay;         // +0x44
    public float TractorSpeed;          // +0x48
    public int TractorId;               // +0x4C
    public int TractorEffectId;         // +0x50

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbComponentPositionPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbComponentPositionPacket>(EnbSimplePositionPacket.Table);
        EnbSimplePositionPacket.Read(&self->Simple, from);
        self->Simple.Base.Vt = Table;
        EnbPacketReader.Bytes(from, &self->ImpartedDecay, 4);
        EnbPacketReader.Bytes(from, &self->TractorSpeed, 4);
        EnbPacketReader.Bytes(from, &self->TractorId, 4);
        EnbPacketReader.Bytes(from, &self->TractorEffectId, 4);
        return &self->Simple.Base;
    }

    private static int BodySize(EnbPacket* self) => 0x40;   // 008AE370

    /// <summary>00734BF0: only a component (006F5A80) has such a state; another object is reported and left alone. Its time counts for no drift.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbComponentPositionPacket*)packet;
        var client = (EnbClientBase)to;
        uint id = (uint)self->Simple.GameId;
        self->Simple.TimeStamp = client.ToClientTime(self->Simple.TimeStamp);
        if (client.FindClientObjectByObjectId(id) is not { } obj) return true;
        if (obj.ObjectType is not (0x04 or 0x23))
        {
            EnbRetailReport.ReportAssertionFailure(0x00B956F4, EnbPacketProcess.File, 0x24B);
            return true;
        }
        if (EnbPositionUpdateChecks.RefusesTime(client, self->Simple.TimeStamp)) return true;
        if (EnbPositionUpdateChecks.RefusesLink(client, id, EnbPositionUpdateChecks.NoneFor0((uint)self->TractorId))) return true;
        self->Simple.TimeStamp = EnbPositionUpdateChecks.TimeToStepFrom(client, self->Simple.TimeStamp);
        EnbPositionProcess.Put(obj, EnbPositionProcess.Component, client, (EnbComponentPositionalData*)&self->Simple.TimeStamp, &Update, &Make);
        return true;
    }

    private static void Update(EnbPositionState* state, EnbClientBase client, EnbComponentPositionalData* data) => EnbComponentPositionState.Update(state, data, client.Address);
    private static EnbPositionState* Make(EnbClientBase client, EnbComponentPositionalData* data) => EnbComponentPositionState.New(data, client.Address);
}
