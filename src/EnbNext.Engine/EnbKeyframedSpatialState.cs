using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A state between two keyframes of 100 ms (0x14 bytes, base vtable 00B023CC). Its classes: 00B0242C over the keyframe of a
/// ship (<see cref="EnbShipKey"/>), which takes the controls, and 00B025C8 over that of a component (<see cref="EnbComponentKey"/>).</summary>
public unsafe struct EnbKeyframedSpatialState
{
    private const uint PositionText = 0x00B947B0, OrientationText = 0x00B94794, VelocityText = 0x00B94778, SpeedText = 0x00B94750,
        TurnRateText = 0x00B94738, CurrentText = 0x00B73810;
    private const float PerMs = 0.01f;

    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4: the last key at or before the time asked.</summary>
    public EnbSpatialKey* Current;
    /// <summary>+8: the one after it, or null.</summary>
    public EnbSpatialKey* Next;
    /// <summary>+0xC / +0x10: the same two for questions ahead, copies made when they are needed.</summary>
    public EnbSpatialKey* CurrentAhead, NextAhead;

    private static readonly EnbSpatialStateVt* s_shipTable = MakeTable(typeof(EnbShipKey), true);
    internal static readonly EnbSpatialStateVt* ComponentTable = MakeTable(typeof(EnbComponentKey), false);

    private static EnbSpatialStateVt* MakeTable(Type owner, bool ship)
    {
        var t = EnbSpatialState.MakeTable(owner);
        t->Delete = &DeleteThis;
        t->GetTurnTarget = &GetTurnTarget;
        t->Sample = &Sample;
        if (!ship) return t;
        t->SetControls = &SetControls;
        t->LevelOut = &LevelOut;
        return t;
    }

    private static EnbKeyframedSpatialState* New(EnbSpatialStateVt* table, EnbSpatialKey* current)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbKeyframedSpatialState>();
        self->Base.Vt = table;
        self->Next = self->CurrentAhead = self->NextAhead = null;
        self->Current = current;
        return self;
    }

    /// <summary>ConstructKeyframedSpatialStateFromAdvancedUpdate 00710110. Retail makes the state's block before the key's.</summary>
    public static EnbSpatialState* New(EnbAdvancedPositionalData* data)
    {
        var self = New(s_shipTable, null);
        self->Current = EnbShipKey.New(data);
        if (self->Current == null) EnbRetailReport.ReportAssertionFailure(CurrentText, EnbSpatialState.File, 0x2F5);
        return &self->Base;
    }

    /// <summary>00713C80</summary>
    public static EnbSpatialState* New(EnbComponentPositionalData* data, nint client)
    {
        var self = New(ComponentTable, null);
        self->Current = EnbComponentKey.New(data, client);
        return &self->Base;
    }

    /// <summary>CloneKeyframedSpatialState 00710260: a new state with a copy of the current key only.</summary>
    public static EnbSpatialState* Clone(EnbSpatialState* node)
    {
        var self = New(s_shipTable, null);
        var current = ((EnbKeyframedSpatialState*)node)->Current;
        self->Current = current->Vt->Clone(current);
        return &self->Base;
    }

    /// <summary>0070F520, 007101E0, 00713D20 over 0070F550</summary>
    private static void* DeleteThis(EnbSpatialState* node, byte flags)
    {
        var self = (EnbKeyframedSpatialState*)node;
        EnbSpatialKey.Delete(self->Current);
        EnbSpatialKey.Delete(self->Next);
        EnbSpatialKey.Delete(self->CurrentAhead);
        EnbSpatialKey.Delete(self->NextAhead);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return node;
    }

    /// <summary>0070FFE0: the next key's, else the current one's.</summary>
    private static void GetTurnTarget(EnbSpatialState* node, Vector3* result, uint time)
    {
        var self = (EnbKeyframedSpatialState*)node;
        var key = self->Next != null ? self->Next : self->Current;
        if (key == null) *result = Vector3.Zero;
        else key->Vt->GetTurnTarget(key, result);
    }

    private static Vector3 Scaled(Vector3 v) => new(v.X * PerMs, v.Y * PerMs, v.Z * PerMs);

    private static Vector3 MixScaled(Vector3 a, Vector3 b, float f)
        => new(EnbSpatialState.Mix(a.X, b.X, f) * PerMs, EnbSpatialState.Mix(a.Y, b.Y, f) * PerMs, EnbSpatialState.Mix(a.Z, b.Z, f) * PerMs);

    private static Vector3 PositionOf(EnbSpatialKey* key)
    {
        var m = key->Vt->GetTransform(key);
        return new Vector3(m->M14, m->M24, m->M34);
    }

    private static void Require(bool valid, uint text, int line)
    {
        if (!valid) EnbRetailReport.ReportAssertionFailure(text, EnbSpatialState.File, line);
    }

    /// <summary>SampleKeyframedSpatialStateAtTime 0070F630. On a key's own time its values are given; between two they are mixed. A
    /// value that is not finite is reported and given all the same. The time since the key has no sign: for an earlier time the rest is
    /// that of 2^32 more, and 2^32 is 96 past a whole step, so going back by a step mixes over a longer stretch, as in retail.</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbKeyframedSpatialState*)node;
        EnbSpatialKey* key = self->Current;
        if (ahead)
        {
            if (self->CurrentAhead == null || self->CurrentAhead->Time > time)
            {
                EnbSpatialKey.Delete(self->CurrentAhead);
                self->CurrentAhead = null;
                self->CurrentAhead = self->Current->Vt->Clone(self->Current);
            }
            key = self->CurrentAhead;
        }

        uint past = (time - key->Time) % EnbSpatialKey.StepTime;
        if (past == 0)
        {
            key->Vt->MoveTo(key, time);
            if (position != null)
            {
                *position = PositionOf(key);
                Require(EnbSpatialState.Finite(position), PositionText, 0x15D);
            }
            if (orientation != null)
            {
                *orientation = EnbParticleEmitterClass.ExtractOrientation(*key->Vt->GetTransform(key));
                Require(EnbSpatialState.Finite(orientation), OrientationText, 0x163);
            }
            if (velocity != null)
            {
                Vector3 v;
                key->Vt->GetVelocity(key, &v);
                *velocity = Scaled(v);
                Require(EnbSpatialState.Finite(velocity), VelocityText, 0x169);
            }
            if (speed != null)
            {
                *speed = key->Vt->GetSpeed(key) * PerMs;
                Require(EnbSpatialState.Finite(*speed), SpeedText, 0x16F);
            }
            if (turnRate != null)
            {
                Vector3 v;
                key->Vt->GetTurnRate(key, &v);
                *turnRate = Scaled(v);
                Require(EnbSpatialState.Finite(turnRate), TurnRateText, 0x174);
            }
            return;
        }

        uint from = key->LastStep(time), to = from + EnbSpatialKey.StepTime;
        key->Vt->MoveTo(key, from);
        EnbSpatialKey** slot = ahead ? &self->NextAhead : &self->Next;
        if (*slot == null || (*slot)->Time != to)
        {
            EnbSpatialKey.Delete(*slot);
            *slot = null;
            *slot = key->Vt->Clone(key);
            (*slot)->Vt->MoveTo(*slot, to);
        }
        var next = *slot;
        float f = past * PerMs;

        if (position != null)
        {
            var a = PositionOf(key);
            *position = EnbSpatialState.Mix(a, PositionOf(next), f);
            Require(EnbSpatialState.Finite(position), PositionText, 0x18F);
        }
        if (orientation != null)
        {
            var a = EnbParticleEmitterClass.ExtractOrientation(*key->Vt->GetTransform(key));
            *orientation = EnbSpatialState.Mix(a, EnbParticleEmitterClass.ExtractOrientation(*next->Vt->GetTransform(next)), f);
            Require(EnbSpatialState.Finite(orientation), OrientationText, 0x197);
        }
        if (velocity != null)
        {
            Vector3 a, b;
            key->Vt->GetVelocity(key, &a);
            next->Vt->GetVelocity(next, &b);
            *velocity = MixScaled(a, b, f);
            Require(EnbSpatialState.Finite(velocity), VelocityText, 0x1A0);
        }
        if (speed != null)
        {
            float a = key->Vt->GetSpeed(key);
            *speed = EnbSpatialState.Mix(a, next->Vt->GetSpeed(next), f) * PerMs;
            Require(EnbSpatialState.Finite(*speed), SpeedText, 0x1A9);
        }
        if (turnRate != null)
        {
            Vector3 a, b;
            key->Vt->GetTurnRate(key, &a);
            next->Vt->GetTurnRate(next, &b);
            *turnRate = MixScaled(a, b, f);
            Require(EnbSpatialState.Finite(turnRate), TurnRateText, 0x1B1);
        }
    }

    // The key at its last step for a change at the time. What was made of it before (+8, +0xC, +0x10) stays: retail leaves a next key that
    // was made already as it is.
    private static EnbShipKey* KeyAt(EnbSpatialState* node, uint time)
    {
        var key = ((EnbKeyframedSpatialState*)node)->Current;
        key->Vt->MoveTo(key, key->LastStep(time));
        return (EnbShipKey*)key;
    }

    /// <summary>007102B0</summary>
    private static void SetControls(EnbSpatialState* node, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate)
        => KeyAt(node, time)->SetControls(speed, acceleration, yawRate, pitchRate);

    /// <summary>00710410</summary>
    private static void LevelOut(EnbSpatialState* node, uint time, float rate) => KeyAt(node, time)->LevelOut(rate);
}
