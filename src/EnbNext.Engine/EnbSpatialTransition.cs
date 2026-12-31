using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>From one state to another over a time, a straight mix of what both say at the moment asked (0x14 bytes, vtable 00B024F8; its
/// derived class is <see cref="EnbFixedSpatialTransition"/>). It owns both.</summary>
public unsafe struct EnbSpatialTransition
{
    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4 / +8</summary>
    public EnbSpatialState* Start, End;
    /// <summary>+0xC / +0x10</summary>
    public uint StartTime, EndTime;

    internal static readonly EnbSpatialStateVt* Table = MakeTable(typeof(EnbSpatialTransition));

    internal static EnbSpatialStateVt* MakeTable(Type owner)
    {
        var t = EnbSpatialState.MakeTable(owner);
        t->Delete = &DeleteThis;
        t->GetTurnTarget = &GetTurnTarget;
        t->Sample = &Sample;
        t->SetControls = &SetControls;
        t->LevelOut = &LevelOut;
        t->Resolve = &Resolve;
        return t;
    }

    /// <summary>SimplePositionalUpdateTransitionCtor 007125F0</summary>
    public static EnbSpatialState* New(EnbSpatialState* start, EnbSpatialState* end, uint startTime, uint endTime)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbSpatialTransition>();
        self->Construct(start, end, startTime, endTime);
        return &self->Base;
    }

    internal void Construct(EnbSpatialState* start, EnbSpatialState* end, uint startTime, uint endTime)
    {
        Start = start;
        End = end;
        StartTime = startTime;
        EndTime = endTime;
        Base.Vt = Table;
        RequireBoth(0x598);
        if (EndTime < StartTime) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.EndAfterStartText, EnbSpatialState.File, 0x599);
    }

    private readonly void RequireBoth(int line)
    {
        if (Start == null || End == null) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.StartAndEndText, EnbSpatialState.File, line);
    }

    /// <summary>007126C0, 00712EE0</summary>
    private static void* DeleteThis(EnbSpatialState* node, byte flags)
    {
        var self = (EnbSpatialTransition*)node;
        EnbSpatialState.Delete(self->Start);
        EnbSpatialState.Delete(self->End);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return node;
    }

    /// <summary>The state that alone holds at a time: the start until the start time, the end from the end time on, else null. One that is
    /// not there is reported, and the call on it then fails as in retail.</summary>
    internal static bool IsOutside(EnbSpatialState* start, EnbSpatialState* end, uint time, uint startTime, uint endTime, int startLine, int endLine, out EnbSpatialState* only)
    {
        only = null;
        if (time <= startTime)
        {
            if (start == null) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.StartText, EnbSpatialState.File, startLine);
            only = start;
            return true;
        }
        if (time < endTime) return false;
        if (end == null) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.EndText, EnbSpatialState.File, endLine);
        only = end;
        return true;
    }

    /// <summary>00712780</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbSpatialTransition*)node;
        if (IsOutside(self->Start, self->End, time, self->StartTime, self->EndTime, 0x5B5, 0x5BC, out var only))
        {
            only->Vt->Sample(only, time, position, orientation, velocity, speed, turnRate, ahead);
            return;
        }
        self->RequireBoth(0x5C8);
        EnbSpatialSample a = default, b = default;
        self->Start->Vt->Sample(self->Start, time, position != null ? &a.Position : null, orientation != null ? &a.Orientation : null,
            velocity != null ? &a.Velocity : null, speed != null ? &a.Speed : null, turnRate != null ? &a.TurnRate : null, ahead);
        self->End->Vt->Sample(self->End, time, position != null ? &b.Position : null, orientation != null ? &b.Orientation : null,
            velocity != null ? &b.Velocity : null, speed != null ? &b.Speed : null, turnRate != null ? &b.TurnRate : null, ahead);
        float f = EnbSpatialState.Fraction(time, self->StartTime, self->EndTime);
        if (position != null) *position = EnbSpatialState.Mix(a.Position, b.Position, f);
        if (orientation != null) *orientation = EnbSpatialState.Mix(a.Orientation, b.Orientation, f);
        if (velocity != null) *velocity = EnbSpatialState.Mix(a.Velocity, b.Velocity, f);
        // Retail's own slip (raw 00712AC0..00712AD0): it mixes the end's speed with itself; the start's is asked and not read.
        if (speed != null) *speed = EnbSpatialState.Mix(b.Speed, b.Speed, f);
        if (turnRate != null) *turnRate = EnbSpatialState.Mix(a.TurnRate, b.TurnRate, f);
    }

    /// <summary>00712C10, 007132A0</summary>
    private static void GetTurnTarget(EnbSpatialState* node, Vector3* result, uint time)
    {
        var self = (EnbSpatialTransition*)node;
        var state = self->End != null ? self->End : self->Start;
        if (state == null) *result = Vector3.Zero;
        else state->Vt->GetTurnTarget(state, result, time);
    }

    /// <summary>00712C60: to both.</summary>
    internal static void SetControls(EnbSpatialState* node, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate)
    {
        var self = (EnbSpatialTransition*)node;
        self->RequireBoth(0x5F5);
        self->Start->Vt->SetControls(self->Start, time, speed, acceleration, yawRate, pitchRate);
        self->End->Vt->SetControls(self->End, time, speed, acceleration, yawRate, pitchRate);
    }

    /// <summary>00712CF0: to both.</summary>
    internal static void LevelOut(EnbSpatialState* node, uint time, float rate)
    {
        var self = (EnbSpatialTransition*)node;
        self->RequireBoth(0x5FE);
        self->Start->Vt->LevelOut(self->Start, time, rate);
        self->End->Vt->LevelOut(self->End, time, rate);
    }

    /// <summary>ResolveInterpolatedSpatialStateAtTime 00712D60: over, it hands out its end and deletes itself with its start.</summary>
    private static EnbSpatialState* Resolve(EnbSpatialState* node, uint time)
    {
        var self = (EnbSpatialTransition*)node;
        if (time >= self->EndTime)
        {
            var end = self->End;
            self->End = null;
            node->Vt->Delete(node, 1);
            return end;
        }
        self->Start = self->Start->Vt->Resolve(self->Start, time);
        return node;
    }
}

/// <summary>What a state says at one time.</summary>
public struct EnbSpatialSample
{
    /// <summary>+0</summary>
    public Vector3 Position;
    /// <summary>+0xC</summary>
    public Vector3 Velocity;
    /// <summary>+0x18</summary>
    public Quaternion Orientation;
    /// <summary>+0x28</summary>
    public float Speed;
    /// <summary>+0x2C</summary>
    public Vector3 TurnRate;
}

/// <summary>A transition between what the start says at the start time and the end at the end time, both asked once (0x84 bytes, vtable
/// 00B0252C).</summary>
public unsafe struct EnbFixedSpatialTransition
{
    /// <summary>+0..+0x10</summary>
    public EnbSpatialTransition Base;
    /// <summary>+0x14 / +0x4C</summary>
    public EnbSpatialSample From, To;

    internal static readonly EnbSpatialStateVt* Table = MakeTable();

    private static EnbSpatialStateVt* MakeTable()
    {
        var t = EnbSpatialTransition.MakeTable(typeof(EnbFixedSpatialTransition));
        t->Sample = &Sample;
        t->SetControls = &SetControls;
        t->LevelOut = &LevelOut;
        return t;
    }

    /// <summary>00712DB0</summary>
    public static EnbSpatialState* New(EnbSpatialState* start, EnbSpatialState* end, uint startTime, uint endTime)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbFixedSpatialTransition>();
        self->Base.Construct(start, end, startTime, endTime);
        self->Base.Base.Vt = Table;
        self->Ask(startTime, endTime);
        return &self->Base.Base;
    }

    // Itself asked at both times: at the start time and before the start answers, from the end time on the end.
    private void Ask(uint startTime, uint endTime)
    {
        fixed (EnbFixedSpatialTransition* self = &this)
        {
            var node = &self->Base.Base;
            Ask(node, startTime, &self->From);
            Ask(node, endTime, &self->To);
            self->Base.StartTime = startTime;
            self->Base.EndTime = endTime;
        }
    }

    private static void Ask(EnbSpatialState* node, uint time, EnbSpatialSample* s)
        => node->Vt->Sample(node, time, &s->Position, &s->Orientation, &s->Velocity, &s->Speed, &s->TurnRate, true);

    /// <summary>SampleInterpolatedSpatialStateAtTime 00712FA0</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbFixedSpatialTransition*)node;
        ref var t = ref self->Base;
        if (EnbSpatialTransition.IsOutside(t.Start, t.End, time, t.StartTime, t.EndTime, 0x62F, 0x636, out var only))
        {
            only->Vt->Sample(only, time, position, orientation, velocity, speed, turnRate, ahead);
            return;
        }
        ref var a = ref self->From;
        ref var b = ref self->To;
        float f = EnbSpatialState.Fraction(time, t.StartTime, t.EndTime);
        if (position != null) *position = EnbSpatialState.Mix(a.Position, b.Position, f);
        if (orientation != null) *orientation = EnbSpatialState.Mix(a.Orientation, b.Orientation, f);
        if (velocity != null) *velocity = EnbSpatialState.Mix(a.Velocity, b.Velocity, f);
        if (speed != null) *speed = EnbSpatialState.Mix(a.Speed, b.Speed, f);
        if (turnRate != null) *turnRate = EnbSpatialState.Mix(a.TurnRate, b.TurnRate, f);
    }

    // The base's, then both ends asked anew. The first question is still answered with the old times and ends, so inside the transition it
    // gives where the object is now; the new start is written over the old one before the second.
    /// <summary>00713370</summary>
    private static void SetControls(EnbSpatialState* node, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate)
    {
        EnbSpatialTransition.SetControls(node, time, speed, acceleration, yawRate, pitchRate);
        var self = (EnbFixedSpatialTransition*)node;
        self->Ask(time, self->Base.EndTime);
    }

    /// <summary>00713450</summary>
    private static void LevelOut(EnbSpatialState* node, uint time, float rate)
    {
        EnbSpatialTransition.LevelOut(node, time, rate);
        var self = (EnbFixedSpatialTransition*)node;
        self->Ask(time, self->Base.EndTime);
    }
}

/// <summary>A transition along a cubic curve that leaves the start and meets the end with their velocities (0x78 bytes, constructor 007119B0,
/// vtable 00B024C0); the object looks along the curve, or against it when the end flies backwards.</summary>
public unsafe struct EnbCubicSpatialTransition
{
    private const uint SignText = 0x00B947CC, SignAgainText = 0x00B94874, TimeText = 0x00B94848;

    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4</summary>
    public EnbSpatialState* Start;
    /// <summary>+8</summary>
    public Vector3 StartPosition;
    /// <summary>+0x14: times the time there is.</summary>
    public Vector3 StartVelocity;
    /// <summary>+0x20</summary>
    public uint StartTime;
    /// <summary>+0x24</summary>
    public EnbSpatialState* End;
    /// <summary>+0x28: from the start's position.</summary>
    public Vector3 Distance;
    /// <summary>+0x34: as +0x14.</summary>
    public Vector3 EndVelocity;
    /// <summary>+0x40</summary>
    public uint EndTime;
    /// <summary>+0x44: kept while the object does not move.</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x74</summary>
    public bool IsBackwards;
    /// <summary>+0x75: the controls were changed; every question from then on is answered by the start at the start time.</summary>
    public bool IsHeld;

    internal static readonly EnbSpatialStateVt* Table = MakeTable();

    private static EnbSpatialStateVt* MakeTable()
    {
        var t = EnbSpatialState.MakeTable(typeof(EnbCubicSpatialTransition));
        t->Delete = &DeleteThis;
        t->GetTurnTarget = &GetTurnTarget;
        t->Sample = &Sample;
        t->SetControls = &SetControls;
        t->Resolve = &Resolve;
        return t;
    }

    public static EnbSpatialState* New(EnbSpatialState* start, EnbSpatialState* end, uint startTime, uint endTime)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbCubicSpatialTransition>();
        self->Start = start;
        self->StartTime = startTime;
        self->End = end;
        self->EndTime = endTime;
        self->Base.Vt = Table;
        if (start == null || end == null) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.StartAndEndText, EnbSpatialState.File, 0x4AE);
        if (endTime < startTime) EnbRetailReport.ReportAssertionFailure(EnbSpatialState.EndAfterStartText, EnbSpatialState.File, 0x4AF);
        Quaternion orientation;
        float startSpeed;
        self->Start->Vt->Sample(self->Start, startTime, &self->StartPosition, &orientation, &self->StartVelocity, &startSpeed, null, true);
        self->StartVelocity = EnbSpatialState.PerSpan(self->StartVelocity, endTime - startTime);
        self->Transform = EnbSpatialKey.Place(orientation, self->StartPosition);
        float endSpeed = self->AskEnd(startSpeed, SignText, 0x4BE);
        self->IsBackwards = !(endSpeed >= 0f);
        self->ScaleEnd(endTime - startTime);
        self->IsHeld = false;
        return &self->Base;
    }

    private float AskEnd(float startSpeed, uint text, int line)
    {
        float speed;
        fixed (EnbCubicSpatialTransition* self = &this)
            End->Vt->Sample(End, EndTime, &self->Distance, null, &self->EndVelocity, &speed, null, true);
        if (!(speed * startSpeed >= 0f)) EnbRetailReport.ReportAssertionFailure(text, EnbSpatialState.File, line);
        return speed;
    }

    private void ScaleEnd(uint span)
    {
        float rounded = span;
        Distance -= StartPosition;
        EndVelocity = new Vector3(rounded * EndVelocity.X, rounded * EndVelocity.Y, rounded * EndVelocity.Z);
    }

    /// <summary>00711C50 over 00711C80</summary>
    private static void* DeleteThis(EnbSpatialState* node, byte flags)
    {
        var self = (EnbCubicSpatialTransition*)node;
        EnbSpatialState.Delete(self->Start);
        EnbSpatialState.Delete(self->End);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return node;
    }

    /// <summary>00712170: the cubic between two points with their slopes, and its slope per ms.</summary>
    private readonly void Evaluate(uint time, out Vector3 position, out Vector3 velocity)
    {
        if (time < StartTime || time > EndTime) EnbRetailReport.ReportAssertionFailure(TimeText, EnbSpatialState.File, 0x554);
        float t = EnbSpatialState.Fraction(time, StartTime, EndTime);
        float t2 = t * t, t3 = t2 * t;
        float far = t2 * 3f - (t3 + t3), leave = (t3 - (t2 + t2)) + t, meet = t3 - t2;
        position = new Vector3(
            ((far * Distance.X + leave * StartVelocity.X) + meet * EndVelocity.X) + StartPosition.X,
            ((far * Distance.Y + leave * StartVelocity.Y) + meet * EndVelocity.Y) + StartPosition.Y,
            ((far * Distance.Z + leave * StartVelocity.Z) + meet * EndVelocity.Z) + StartPosition.Z);
        far = t * 6f - t2 * 6f;
        leave = (t2 * 3f - t * 4f) + 1f;
        meet = t2 * 3f - (t + t);
        float perMs = (float)(1.0 / (EndTime - StartTime));
        velocity = new Vector3(
            ((leave * StartVelocity.X + far * Distance.X) + meet * EndVelocity.X) * perMs,
            ((leave * StartVelocity.Y + far * Distance.Y) + meet * EndVelocity.Y) * perMs,
            ((leave * StartVelocity.Z + far * Distance.Z) + meet * EndVelocity.Z) * perMs);
    }

    /// <summary>00711D60</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbCubicSpatialTransition*)node;
        if (self->IsHeld) time = self->StartTime;
        if (EnbSpatialTransition.IsOutside(self->Start, self->End, time, self->StartTime, self->EndTime, 0x4FF, 0x506, out var only))
        {
            only->Vt->Sample(only, time, position, orientation, velocity, speed, turnRate, ahead);
            return;
        }
        self->Evaluate(time, out var p, out var v);
        if (position != null) *position = p;
        if (velocity != null) *velocity = v;
        float square = v.Z * v.Z + v.Y * v.Y + v.X * v.X;
        if (orientation != null)
        {
            var to = self->IsBackwards ? p - v : v + p;
            if (square > 1e-4f) self->Transform = EnbMatrix3D.BuildTransformBetweenPoints(p, to, 0f);
            *orientation = EnbParticleEmitterClass.ExtractOrientation(self->Transform);
        }
        if (speed != null)
        {
            *speed = MathF.Sqrt(square);
            if (self->IsBackwards) *speed = -*speed;
        }
        if (turnRate != null)
        {
            float f = EnbSpatialState.Fraction(time, self->StartTime, self->EndTime);
            Vector3 a, b;
            self->Start->Vt->GetTurnRate(self->Start, &a, time);
            self->End->Vt->GetTurnRate(self->End, &b, time);
            *turnRate = EnbSpatialState.Mix(a, b, f);
        }
    }

    /// <summary>007120A0</summary>
    private static void GetTurnTarget(EnbSpatialState* node, Vector3* result, uint time)
    {
        var self = (EnbCubicSpatialTransition*)node;
        var state = self->End != null ? self->End : self->Start;
        if (state == null) *result = Vector3.Zero;
        else state->Vt->GetTurnTarget(state, result, time);
    }

    /// <summary>007120F0 over 00712480: to both, then a new curve from where the object is.</summary>
    private static void SetControls(EnbSpatialState* node, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate)
    {
        var self = (EnbCubicSpatialTransition*)node;
        if (self->Start != null) self->Start->Vt->SetControls(self->Start, time, speed, acceleration, yawRate, pitchRate);
        if (self->End != null) self->End->Vt->SetControls(self->End, time, speed, acceleration, yawRate, pitchRate);
        Vector3 p, v;
        float startSpeed;
        node->Vt->Sample(node, time, &p, null, &v, &startSpeed, null, true);
        self->StartPosition = p;
        self->StartTime = time;
        uint span = self->EndTime - time;
        self->StartVelocity = EnbSpatialState.PerSpan(v, span);
        self->AskEnd(startSpeed, SignAgainText, 0x588);
        self->ScaleEnd(span);
        self->IsHeld = true;
    }

    /// <summary>00711D10</summary>
    private static EnbSpatialState* Resolve(EnbSpatialState* node, uint time)
    {
        var self = (EnbCubicSpatialTransition*)node;
        if (time >= self->EndTime)
        {
            var end = self->End;
            self->End = null;
            node->Vt->Delete(node, 1);
            return end;
        }
        self->Start = self->Start->Vt->Resolve(self->Start, time);
        return node;
    }
}
