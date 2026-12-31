using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vtable of a keyframe (base 00B02400; 9 slots; the names are this port's).</summary>
public unsafe struct EnbSpatialKeyVt
{
    /// <summary>+0</summary>
    public delegate*<EnbSpatialKey*, byte, void*> Delete;
    /// <summary>+4: on to a time, in steps of 100 ms.</summary>
    public delegate*<EnbSpatialKey*, uint, void> MoveTo;
    /// <summary>+8: 100 ms on.</summary>
    public delegate*<EnbSpatialKey*, void> Step;
    /// <summary>+0xC</summary>
    public delegate*<EnbSpatialKey*, EnbSpatialKey*> Clone;
    /// <summary>+0x10</summary>
    public delegate*<EnbSpatialKey*, EnbMatrix3D*> GetTransform;
    /// <summary>+0x14; this and the next three per 100 ms.</summary>
    public delegate*<EnbSpatialKey*, Vector3*, void> GetVelocity;
    /// <summary>+0x18</summary>
    public delegate*<EnbSpatialKey*, float> GetSpeed;
    /// <summary>+0x1C</summary>
    public delegate*<EnbSpatialKey*, Vector3*, void> GetTurnRate;
    /// <summary>+0x20: an angle, not a rate.</summary>
    public delegate*<EnbSpatialKey*, Vector3*, void> GetTurnTarget;
}

/// <summary>A keyframe: the state of an object at one time, which moves on in steps of 100 ms (base 00B02400).</summary>
public unsafe struct EnbSpatialKey
{
    /// <summary>What a step takes in ms.</summary>
    internal const uint StepTime = 100;

    /// <summary>+0</summary>
    public EnbSpatialKeyVt* Vt;
    /// <summary>+4</summary>
    public uint Time;
    /// <summary>+8..+0x34</summary>
    public EnbMatrix3D Transform;

    public static void Delete(EnbSpatialKey* self)
    {
        if (self != null) self->Vt->Delete(self, 1);
    }

    /// <summary>00710080, 007109D0, 00713F00</summary>
    internal static void* DeletePlain(EnbSpatialKey* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>007100E0: steps until the time is reached; an earlier time changes nothing.</summary>
    internal static void StepTo(EnbSpatialKey* self, uint time)
    {
        while (self->Time < time) self->Vt->Step(self);
    }

    /// <summary>The time as the key's own steps reach it: at most <paramref name="time"/>, less than a step before it. One before the start of the
    /// clock is the start: in retail it is 2^32 ms more, and the key takes some 43 million steps.</summary>
    internal readonly uint LastStep(uint time)
    {
        uint past = (time - Time) % StepTime;
        return time < past ? 0 : time - past;
    }

    /// <summary>008D2C10, then the translation written over: the transform of an update.</summary>
    internal static EnbMatrix3D Place(Quaternion orientation, Vector3 position)
    {
        var m = EnbMatrix3D.FromQuaternion(orientation);
        m.M14 = position.X;
        m.M24 = position.Y;
        m.M34 = position.Z;
        return m;
    }
}

/// <summary>What an advanced positional update holds from +0x10 on; rates per ms.</summary>
public struct EnbAdvancedPositionalData
{
    /// <summary>+0x10</summary>
    public uint Time;
    /// <summary>+0x14</summary>
    public Vector3 Position;
    /// <summary>+0x20</summary>
    public Quaternion Orientation;
    /// <summary>+0x30 / +0x34 / +0x38</summary>
    public float Speed, SpeedTarget, Acceleration;
    /// <summary>+0x3C / +0x40: the pitch's rate and the angle it ends at.</summary>
    public float PitchRate, PitchTarget;
    /// <summary>+0x44 / +0x48: the same of the yaw.</summary>
    public float YawRate, YawTarget;
    /// <summary>+0x4C: a push beside the own speed; it dies away.</summary>
    public Vector3 Drift;
    /// <summary>+0x58 / +0x5C / +0x60: spins that die away.</summary>
    public float YawSpin, RollSpin, PitchSpin;
    /// <summary>+0x64: how many movements the player had sent.</summary>
    public uint Sequence;
    /// <summary>+0x68: how far behind the time the object is shown, in ms.</summary>
    public int TimeOffset;
}

/// <summary>The keyframe of a ship (0xA0 bytes, vtable 00B02480): forward along its x axis at a speed that nears a target, with yaw,
/// pitch, a drift and three spins. Rates per step.</summary>
public unsafe struct EnbShipKey
{
    private const float FullTurn = 3.1415927f, MaximumPitch = 1.2217305f, RollBack = 1f / 2048f;
    // Doubles in retail, each a float's value.
    private const double SmallSpeed = 9.999999747378752e-5, Small = 9.999999974752427e-7;

    /// <summary>+0..+0x34</summary>
    public EnbSpatialKey Base;
    /// <summary>+0x38 / +0x3C</summary>
    public float Speed, SpeedTarget;
    /// <summary>+0x40</summary>
    public bool IsAccelerating;
    /// <summary>+0x44</summary>
    public float Acceleration;
    /// <summary>+0x48</summary>
    public bool IsYawing;
    /// <summary>+0x4C / +0x50 / +0x54</summary>
    public float Yaw, YawRate, YawTarget;
    /// <summary>+0x58</summary>
    public bool IsPitching;
    /// <summary>+0x5C / +0x60 / +0x64</summary>
    public float Pitch, PitchRate, PitchTarget;
    /// <summary>+0x68</summary>
    public bool IsDrifting;
    /// <summary>+0x6C</summary>
    public Vector3 Drift;
    /// <summary>+0x78: what is left of the drift after a step.</summary>
    public float DriftKept;
    /// <summary>+0x7C</summary>
    public bool HasYawSpin;
    /// <summary>+0x80 / +0x84</summary>
    public float YawSpin, YawSpinKept;
    /// <summary>+0x88</summary>
    public bool HasRollSpin;
    /// <summary>+0x8C / +0x90</summary>
    public float RollSpin, RollSpinKept;
    /// <summary>+0x94</summary>
    public bool HasPitchSpin;
    /// <summary>+0x98 / +0x9C</summary>
    public float PitchSpin, PitchSpinKept;

    /// <summary>pow(0.5, 0.1) of the CRT 00A27C90 at 24 bits, called for every keyframe with a drift (007106DC); the arguments are
    /// constants.</summary>
    private static readonly float s_driftKept = (float)double.Exp2(-0.1f);

    private static readonly EnbSpatialKeyVt* s_table = MakeTable();

    private static EnbSpatialKeyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSpatialKeyVt>(typeof(EnbShipKey));
        t->Delete = &EnbSpatialKey.DeletePlain;
        t->MoveTo = &MoveTo;
        t->Step = &Step;
        t->Clone = &Clone;
        t->GetTransform = &GetTransform;
        t->GetVelocity = &GetVelocity;
        t->GetSpeed = &GetSpeed;
        t->GetTurnRate = &GetTurnRate;
        t->GetTurnTarget = &GetTurnTarget;
        return t;
    }

    // ABS, FCOMP with a double, TEST AH,1: below or unordered; TEST AH,0x41: not above.
    private static bool Below(float v, double limit) => !((double)MathF.Abs(v) >= limit);
    private static bool Above(float v, double limit) => (double)MathF.Abs(v) > limit;

    /// <summary>ConstructSpatialKeyframeFromAdvancedUpdate 00710530. One value stays as the block had it: +0x44 cannot be left unset,
    /// since a difference that is not small is above or below 0.</summary>
    public static EnbSpatialKey* New(EnbAdvancedPositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbShipKey>();
        self->Base.Vt = s_table;
        self->Base.Time = data->Time;
        self->Base.Transform = EnbSpatialKey.Place(data->Orientation, data->Position);
        self->Speed = data->Speed * 100f;
        self->SetSpeedTarget(data->SpeedTarget, data->Acceleration);

        self->Drift = new Vector3(data->Drift.X * 100f, data->Drift.Y * 100f, data->Drift.Z * 100f);
        self->IsDrifting = self->DriftIsFelt();
        self->DriftKept = self->IsDrifting ? s_driftKept : 0f;
        self->YawSpin = data->YawSpin * 100f;
        self->HasYawSpin = Above(self->YawSpin, Small);
        self->YawSpinKept = self->HasYawSpin ? self->DriftKept : 0f;
        self->RollSpin = data->RollSpin * 100f;
        self->HasRollSpin = Above(self->RollSpin, Small);
        self->RollSpinKept = self->HasRollSpin ? self->DriftKept * self->DriftKept : 0f;
        self->PitchSpin = data->PitchSpin * 100f;
        self->HasPitchSpin = Above(self->PitchSpin, Small);
        self->PitchSpinKept = self->HasPitchSpin ? self->DriftKept * self->DriftKept : 0f;

        self->Pitch = (float)EnbX87.CrtAcos(self->Base.Transform.M33);
        if (self->Base.Transform.M31 > 0f) self->Pitch = -self->Pitch;
        self->PitchRate = data->PitchRate * 100f;
        self->IsPitching = Above(self->PitchRate, Small);
        self->PitchTarget = data->PitchTarget;
        if (Above(self->PitchTarget, FullTurn)) self->PitchTarget = self->PitchRate >= 0f ? FullTurn : -FullTurn;

        self->YawRate = data->YawRate * 100f;
        self->Yaw = (float)Math.Atan2(self->Base.Transform.M21, self->Base.Transform.M11);
        self->IsYawing = Above(self->YawRate, Small);
        self->YawTarget = data->YawTarget;
        if (Above(self->YawTarget, 3 * (double)FullTurn))
        {
            float target = MathF.Abs(self->YawTarget);
            self->YawTarget = self->YawRate >= 0f ? target : -target;
        }
        return &self->Base;
    }

    private void SetSpeedTarget(float target, float acceleration)
    {
        SpeedTarget = target * 100f;
        IsAccelerating = true;
        float d = SpeedTarget - Speed;
        if (Below(d, SmallSpeed))
        {
            Acceleration = 0f;
            IsAccelerating = false;
        }
        else if (d > 0f) Acceleration = acceleration * 10000f;
        else if (d < 0f) Acceleration = -acceleration * 10000f;
    }

    private readonly bool DriftIsFelt()
        => MathF.Abs(Drift.X) >= 1e-6f || MathF.Abs(Drift.Y) >= 1e-6f || MathF.Abs(Drift.Z) >= 1e-6f;

    /// <summary>The changes of 007102B0; the caller has moved the key to its last step.</summary>
    internal void SetControls(float* speed, float* acceleration, float* yawRate, float* pitchRate)
    {
        if (speed != null && acceleration != null) SetSpeedTarget(*speed, *acceleration);
        if (yawRate != null)
        {
            YawRate = *yawRate * 100f;
            YawTarget = YawRate >= 0f ? 1000f : -1000f;
            IsYawing = true;
        }
        if (pitchRate != null)
        {
            PitchRate = *pitchRate * 100f;
            PitchTarget = PitchRate >= 0f ? MaximumPitch : -MaximumPitch;
            IsPitching = true;
        }
    }

    /// <summary>The change of 00710410: pitch back to 0.</summary>
    internal void LevelOut(float rate)
    {
        PitchRate = Pitch >= 0f ? -rate : rate;
        IsPitching = true;
        PitchTarget = 0f;
        PitchRate *= 100f;
    }

    // FSIN and FCOS leave extended values; the asm keeps one on the stack and spills the other to a float. (a, b) = (a c - b s, a s + b c).
    private static void Turn(ref float a, ref float b, double c, double s)
    {
        float x = a, y = b;
        a = EnbX87.MulToFloat(x, c) - EnbX87.MulToFloat(y, s);
        b = EnbX87.MulToFloat(x, s) + EnbX87.MulToFloat(y, c);
    }

    // The yaw spills the cosine, the pitch and the roll the sine.
    private static void ApplyYaw(ref EnbMatrix3D m, float angle)
    {
        double c = (float)Math.Cos(angle), s = Math.Sin(angle);
        Turn(ref m.M11, ref m.M21, c, s);
        Turn(ref m.M12, ref m.M22, c, s);
        Turn(ref m.M13, ref m.M23, c, s);
    }

    private static void ApplyPitch(ref EnbMatrix3D m, float angle)
    {
        double c = Math.Cos(angle), s = (float)Math.Sin(angle);
        Turn(ref m.M11, ref m.M13, c, s);
        Turn(ref m.M21, ref m.M23, c, s);
        Turn(ref m.M31, ref m.M33, c, s);
    }

    // (a, b) = (a c + b s, b c - a s).
    private static void ApplyRoll(ref EnbMatrix3D m, float angle)
    {
        double c = Math.Cos(angle), s = (float)Math.Sin(angle);
        Turn(ref m.M13, ref m.M12, c, s);
        Turn(ref m.M23, ref m.M22, c, s);
        Turn(ref m.M33, ref m.M32, c, s);
    }

    // 00711450
    private static void Forward(ref EnbMatrix3D m, float distance)
    {
        m.M14 = distance * m.M11 + m.M14;
        m.M24 = distance * m.M21 + m.M24;
        m.M34 = distance * m.M31 + m.M34;
    }

    /// <summary>AdvanceSpatialKeyframeOneTick 00710A20.</summary>
    private static void Step(EnbSpatialKey* key)
    {
        var self = (EnbShipKey*)key;
        ref var m = ref key->Transform;
        Forward(ref m, self->Speed);
        if (self->IsAccelerating)
        {
            float v = self->Acceleration + self->Speed;
            self->Speed = v;
            if (self->Acceleration > 0f)
            {
                if (v >= self->SpeedTarget) v = self->SpeedTarget;
            }
            else if (!(v > self->SpeedTarget)) v = self->SpeedTarget;
            self->Speed = v;
        }
        if (self->IsDrifting)
        {
            float kept = self->DriftKept;
            self->Drift = new Vector3(kept * self->Drift.X, kept * self->Drift.Y, kept * self->Drift.Z);
            if (self->DriftIsFelt())
            {
                m.M14 = self->Drift.X + m.M14;
                m.M24 = self->Drift.Y + m.M24;
                m.M34 = self->Drift.Z + m.M34;
            }
            else self->IsDrifting = false;
        }
        if (self->IsYawing)
        {
            float left = self->YawTarget - self->Yaw;
            if (MathF.Abs(self->YawRate) > MathF.Abs(left)) self->YawRate = left;
            if (Below(self->YawRate, Small)) self->IsYawing = false;
        }
        if (self->HasYawSpin)
        {
            self->YawSpin = self->YawSpinKept * self->YawSpin;
            if (Below(self->YawSpin, Small)) self->HasYawSpin = false;
        }
        if (self->IsYawing || self->HasYawSpin)
        {
            float angle = self->YawSpin + self->YawRate;
            ApplyYaw(ref m, angle);
            self->Yaw = angle + self->Yaw;
        }
        if (self->HasRollSpin)
        {
            self->RollSpin = self->RollSpinKept * self->RollSpin - m.M32 * RollBack;
            ApplyRoll(ref m, self->RollSpin);
            if (Below(self->RollSpin, Small)) self->HasRollSpin = false;
        }
        if (self->HasPitchSpin)
        {
            self->PitchSpin = self->PitchSpinKept * self->PitchSpin;
            ApplyPitch(ref m, self->PitchSpin);
            if (Below(self->PitchSpin, Small)) self->HasPitchSpin = false;
        }
        if (self->IsPitching)
        {
            self->LimitPitchRate();
            if (Above(self->PitchRate, Small))
            {
                ApplyPitch(ref m, self->PitchRate);
                key->Time += EnbSpatialKey.StepTime;
                self->Pitch += self->PitchRate;
                return;
            }
            self->IsPitching = false;
        }
        key->Time += EnbSpatialKey.StepTime;
    }

    // 00710DA3..00710E5D
    private void LimitPitchRate()
    {
        float left = PitchTarget - Pitch;
        if (!(left * PitchRate >= 0f) || Below(left, Small)) PitchRate = 0f;
        else if (!(MathF.Abs(left) >= MathF.Abs(PitchRate))) PitchRate = left;
        if (Above(Pitch, MaximumPitch))
        {
            if (Pitch * PitchRate > 0f) PitchRate = 0f;
            return;
        }
        float most = MaximumPitch - Pitch, least = -MaximumPitch - Pitch, rate = PitchRate;
        if (!(rate >= least)) rate = least;
        else if (rate > most) rate = most;
        PitchRate = rate;
    }

    /// <summary>RewindSpatialKeyframeOneTick 00711050: a step undone, in the reverse order. The limits are not undone, and a
    /// spin's division is by what was kept, so a spin that is there with nothing kept gives an infinity.</summary>
    private static void StepBack(EnbShipKey* self)
    {
        ref var m = ref self->Base.Transform;
        self->Base.Time -= EnbSpatialKey.StepTime;
        if (self->IsPitching)
        {
            ApplyPitch(ref m, -self->PitchRate);
            self->Pitch -= self->PitchRate;
        }
        if (IsNotZero(self->RollSpin))
        {
            ApplyRoll(ref m, -self->RollSpin);
            self->RollSpin = (m.M32 * RollBack + self->RollSpin) / self->RollSpinKept;
        }
        if (IsNotZero(self->PitchSpin))
        {
            ApplyPitch(ref m, -self->PitchSpin);
            self->PitchSpin = (self->PitchSpin - m.M31 * RollBack) / self->PitchSpinKept;
        }
        if (self->IsYawing || self->HasYawSpin)
        {
            float angle = self->YawSpin + self->YawRate;
            ApplyYaw(ref m, -angle);
            self->Yaw -= angle;
            if (self->HasYawSpin) self->YawSpin /= self->YawSpinKept;
        }
        if (self->IsDrifting)
        {
            m.M14 = -self->Drift.X + m.M14;
            m.M24 = -self->Drift.Y + m.M24;
            m.M34 = -self->Drift.Z + m.M34;
            float grown = 1f / self->DriftKept;
            self->Drift = new Vector3(grown * self->Drift.X, grown * self->Drift.Y, grown * self->Drift.Z);
        }
        if (self->IsAccelerating) self->Speed -= self->Acceleration;
        Forward(ref m, -self->Speed);
    }

    // FCOMP 0.0, TEST AH,0x40: equal and unordered are zero.
    private static bool IsNotZero(float v) => v < 0f || v > 0f;

    /// <summary>AdvanceSpatialKeyframeToTime 00711520: back to an earlier time only while it flies on evenly (no drift, no
    /// acceleration, a speed and a target of it); else an earlier time changes nothing.</summary>
    private static void MoveTo(EnbSpatialKey* key, uint time)
    {
        if (time >= key->Time)
        {
            EnbSpatialKey.StepTo(key, time);
            return;
        }
        var self = (EnbShipKey*)key;
        var d = self->Drift;
        if (d.X * d.X + d.Y * d.Y + d.Z * d.Z > 1e-6f || Above(self->Acceleration, Small) || Below(self->Speed, Small) || Below(self->SpeedTarget, Small)) return;
        // Not before the start of the clock, as at LastStep.
        while (key->Time > time && key->Time >= EnbSpatialKey.StepTime) StepBack(self);
    }

    /// <summary>CloneSpatialKeyframe 007115F0</summary>
    private static EnbSpatialKey* Clone(EnbSpatialKey* key)
    {
        var copy = EnbRetailHeap.AllocateMemory<EnbShipKey>();
        *copy = *(EnbShipKey*)key;
        return &copy->Base;
    }

    /// <summary>GetOrRepairSpatialKeyframeTransform 007117A0</summary>
    private static EnbMatrix3D* GetTransform(EnbSpatialKey* key)
    {
        if (!key->Transform.IsBasisOrthonormal()) key->Transform.RepairBasis();
        return &key->Transform;
    }

    /// <summary>007117D0: q * (speed, 0, 0) * q^-1 + drift, through the quaternion of the transform, in the asm's order (its sums
    /// with 0 kept: they decide the sign of a zero).</summary>
    private static void GetVelocity(EnbSpatialKey* key, Vector3* result)
    {
        var self = (EnbShipKey*)key;
        float speed = self->Speed;
        var q = EnbParticleEmitterClass.ExtractOrientation(key->Transform);
        float a = (0f - 0f) + speed * q.W;
        float b = 0f - (0f - speed * q.Z);
        float c = (0f - speed * q.Y) + 0f;
        float d = -(0f + (speed * q.X + 0f));
        float x = -q.X, y = -q.Y, z = -q.Z;
        *result = new Vector3(
            ((z * b - y * c) + a * q.W) + x * d + self->Drift.X,
            ((b * q.W + y * d) - (z * a - x * c)) + self->Drift.Y,
            (((y * a - x * b) + c * q.W) + z * d) + self->Drift.Z);
    }

    /// <summary>00711930</summary>
    private static float GetSpeed(EnbSpatialKey* key) => ((EnbShipKey*)key)->Speed;

    /// <summary>00711950</summary>
    private static void GetTurnRate(EnbSpatialKey* key, Vector3* result)
        => *result = new Vector3(0f, ((EnbShipKey*)key)->PitchRate, ((EnbShipKey*)key)->YawRate);

    /// <summary>00711980</summary>
    private static void GetTurnTarget(EnbSpatialKey* key, Vector3* result)
        => *result = new Vector3(0f, ((EnbShipKey*)key)->PitchTarget, ((EnbShipKey*)key)->YawTarget);
}

/// <summary>What a component's positional update holds from +0x10 on; rates per ms.</summary>
public struct EnbComponentPositionalData
{
    /// <summary>+0x10</summary>
    public uint Time;
    /// <summary>+0x14</summary>
    public Vector3 Position;
    /// <summary>+0x20</summary>
    public Quaternion Orientation;
    /// <summary>+0x30</summary>
    public Vector3 Velocity;
    /// <summary>+0x3C, +0x40: not read by the state.</summary>
    public uint Word3C, Word40;
    /// <summary>+0x44: times 0.1, what is left of the velocity after a step.</summary>
    public float VelocityKept;
    /// <summary>+0x48: the speed towards the object it is pulled to.</summary>
    public float PullSpeed;
    /// <summary>+0x4C: that object, or 0.</summary>
    public uint PulledToObjectId;
    /// <summary>+0x50: kept by the position state (00717EF0).</summary>
    public uint Word50;
}

/// <summary>The keyframe of a component (0x54 bytes, constructor 00713D70, vtable 00B025FC): a velocity that dies away and a pull
/// towards another object. It never turns.</summary>
public unsafe struct EnbComponentKey
{
    /// <summary>+0..+0x34</summary>
    public EnbSpatialKey Base;
    /// <summary>+0x38</summary>
    public Vector3 Velocity;
    /// <summary>+0x44</summary>
    public float VelocityKept;
    /// <summary>+0x48</summary>
    public float PullSpeed;
    /// <summary>+0x4C</summary>
    public uint PulledToObjectId;
    /// <summary>+0x50: the client (<see cref="EnbClientBase.Address"/>).</summary>
    public nint Client;

    private static readonly EnbSpatialKeyVt* s_table = MakeTable();

    private static EnbSpatialKeyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSpatialKeyVt>(typeof(EnbComponentKey));
        t->Delete = &EnbSpatialKey.DeletePlain;
        t->MoveTo = &EnbSpatialKey.StepTo;
        t->Step = &Step;
        t->Clone = &Clone;
        t->GetTransform = &GetTransform;
        t->GetVelocity = &GetVelocity;
        t->GetSpeed = &GetSpeed;
        t->GetTurnRate = &None;
        t->GetTurnTarget = &None;
        return t;
    }

    public static EnbSpatialKey* New(EnbComponentPositionalData* data, nint client)
    {
        const float tenth = 0.1f;
        var self = EnbRetailHeap.AllocateMemory<EnbComponentKey>();
        self->Base.Vt = s_table;
        self->Base.Time = data->Time;
        self->Base.Transform = EnbSpatialKey.Place(data->Orientation, data->Position);
        self->PullSpeed = data->PullSpeed * tenth;
        self->Velocity = new Vector3(data->Velocity.X * tenth, data->Velocity.Y * tenth, data->Velocity.Z * tenth);
        self->VelocityKept = data->VelocityKept * tenth;
        self->Client = client;
        self->PulledToObjectId = data->PulledToObjectId;
        return &self->Base;
    }

    /// <summary>007140E0: the pull at the key's time; false without an object to be pulled to.</summary>
    private readonly bool TryGetPull(out Vector3 pull)
    {
        pull = default;
        if (PulledToObjectId == 0 || EnbSpatialState.FindObject(Client, PulledToObjectId) is not { } target || target.PositionState == null || !EnbSpatialState.BeginsAsking()) return false;
        Vector3 to;
        bool answered = false;
        try { target.PositionState->Vt->PeekPosition(target.PositionState, &to, Base.Time); }
        finally { answered = EnbSpatialState.EndsAsking(); }
        if (!answered) return false;
        var view = EnbRingRenderObjClass.ObjLookAt(new Vector3(Base.Transform.M14, Base.Transform.M24, Base.Transform.M34), to);
        pull = view.RotateVector(new Vector3(0f, 0f, -PullSpeed));
        return true;
    }

    /// <summary>007141D0</summary>
    private static void Step(EnbSpatialKey* key)
    {
        var self = (EnbComponentKey*)key;
        Vector3 v;
        key->Vt->GetVelocity(key, &v);
        key->Transform.M14 = v.X + key->Transform.M14;
        key->Transform.M24 = v.Y + key->Transform.M24;
        key->Transform.M34 = v.Z + key->Transform.M34;
        float kept = self->VelocityKept;
        self->Velocity = new Vector3(kept * self->Velocity.X, kept * self->Velocity.Y, kept * self->Velocity.Z);
        key->Time += EnbSpatialKey.StepTime;
    }

    /// <summary>00714010</summary>
    private static EnbSpatialKey* Clone(EnbSpatialKey* key)
    {
        var copy = EnbRetailHeap.AllocateMemory<EnbComponentKey>();
        *copy = *(EnbComponentKey*)key;
        return &copy->Base;
    }

    /// <summary>00714250</summary>
    private static EnbMatrix3D* GetTransform(EnbSpatialKey* key) => &key->Transform;

    /// <summary>007142C0</summary>
    private static void GetVelocity(EnbSpatialKey* key, Vector3* result)
    {
        var self = (EnbComponentKey*)key;
        *result = self->TryGetPull(out var pull) ? pull + self->Velocity : self->Velocity;
    }

    /// <summary>00714270</summary>
    private static float GetSpeed(EnbSpatialKey* key)
    {
        Vector3 v;
        key->Vt->GetVelocity(key, &v);
        return MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
    }

    /// <summary>00713ED0, 00710050</summary>
    private static void None(EnbSpatialKey* key, Vector3* result) => *result = Vector3.Zero;
}
