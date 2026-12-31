using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vtable of a state node (extrap.cpp; 11 slots; the names are this port's).</summary>
public unsafe struct EnbSpatialStateVt
{
    /// <summary>+0: the scalar deleting destructor.</summary>
    public delegate*<EnbSpatialState*, byte, void*> Delete;
    /// <summary>+4; this and the next four give one value of <see cref="Sample"/> each.</summary>
    public delegate*<EnbSpatialState*, Vector3*, uint, void> GetPosition;
    /// <summary>+8</summary>
    public delegate*<EnbSpatialState*, Quaternion*, uint, void> GetOrientation;
    /// <summary>+0xC</summary>
    public delegate*<EnbSpatialState*, Vector3*, uint, void> GetVelocity;
    /// <summary>+0x10</summary>
    public delegate*<EnbSpatialState*, uint, float> GetSpeed;
    /// <summary>+0x14</summary>
    public delegate*<EnbSpatialState*, Vector3*, uint, void> GetTurnRate;
    /// <summary>+0x18: the angles the turn ends at: (0, pitch, yaw).</summary>
    public delegate*<EnbSpatialState*, Vector3*, uint, void> GetTurnTarget;
    /// <summary>+0x1C (time, position, orientation, velocity, speed, turn rate, ahead): any of the five may be null. With
    /// <c>ahead</c> the node's own state does not move on, so an earlier time can still be asked afterwards.</summary>
    public delegate*<EnbSpatialState*, uint, Vector3*, Quaternion*, Vector3*, float*, Vector3*, bool, void> Sample;
    /// <summary>+0x20 (time, speed, acceleration, yaw rate, pitch rate), each null when it stays.</summary>
    public delegate*<EnbSpatialState*, uint, float*, float*, float*, float*, void> SetControls;
    /// <summary>+0x24 (time, rate): turn level.</summary>
    public delegate*<EnbSpatialState*, uint, float, void> LevelOut;
    /// <summary>+0x28 (time): the node to go on with; one that is over deletes itself and gives its end.</summary>
    public delegate*<EnbSpatialState*, uint, EnbSpatialState*> Resolve;
}

/// <summary>A state node (extrap.cpp; vtable 00B02398): where an object is and how it moves at a time in ms. A position state
/// (<see cref="EnbPositionState"/>) owns one, and nodes own nodes. They live on the retail heap, made by the positional packets
/// and freed by their owner.</summary>
public unsafe struct EnbSpatialState
{
    internal const uint File = 0x00B946D4, BadCall = 0x00B6E944, StartAndEndText = 0x00B94810, EndAfterStartText = 0x00B947F4,
        StartText = 0x00B94838, EndText = 0x00B9482C;

    /// <summary>+0</summary>
    public EnbSpatialStateVt* Vt;

    /// <summary>vt+0(1); nothing for null, as every call site tests first.</summary>
    public static void Delete(EnbSpatialState* self)
    {
        if (self != null) self->Vt->Delete(self, 1);
    }

    /// <summary>The slots a class keeps from 00B02398; +0 and +0x1C are always its own.</summary>
    internal static EnbSpatialStateVt* MakeTable(Type owner)
    {
        var t = EnbRetailHeap.StaticTable<EnbSpatialStateVt>(owner);
        t->GetPosition = &PositionOf;
        t->GetOrientation = &OrientationOf;
        t->GetVelocity = &VelocityOf;
        t->GetSpeed = &SpeedOf;
        t->GetTurnRate = &TurnRateOf;
        t->GetTurnTarget = &NoTurnTarget;
        t->SetControls = &NoControls;
        t->LevelOut = &NoLevelOut;
        t->Resolve = &Same;
        return t;
    }

    /// <summary>0070F040</summary>
    private static void PositionOf(EnbSpatialState* self, Vector3* result, uint time)
    {
        Vector3 v;
        self->Vt->Sample(self, time, &v, null, null, null, null, false);
        *result = v;
    }

    /// <summary>0070F090</summary>
    private static void OrientationOf(EnbSpatialState* self, Quaternion* result, uint time)
    {
        Quaternion q;
        self->Vt->Sample(self, time, null, &q, null, null, null, false);
        *result = q;
    }

    /// <summary>0070F100</summary>
    private static void VelocityOf(EnbSpatialState* self, Vector3* result, uint time)
    {
        Vector3 v;
        self->Vt->Sample(self, time, null, null, &v, null, null, false);
        *result = v;
    }

    /// <summary>0070F150</summary>
    private static float SpeedOf(EnbSpatialState* self, uint time)
    {
        float speed;
        self->Vt->Sample(self, time, null, null, null, &speed, null, false);
        return speed;
    }

    /// <summary>0070F180</summary>
    private static void TurnRateOf(EnbSpatialState* self, Vector3* result, uint time)
    {
        Vector3 v;
        self->Vt->Sample(self, time, null, null, null, null, &v, false);
        *result = v;
    }

    /// <summary>0070F2D0, 0070F4C0</summary>
    private static void NoTurnTarget(EnbSpatialState* self, Vector3* result, uint time) => *result = Vector3.Zero;

    /// <summary>0070F1D0: "Bad function call"; its line for the debug log is not ported.</summary>
    private static void NoControls(EnbSpatialState* self, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate)
        => EnbRetailReport.ReportAssertionFailure(BadCall, File, 0xEE);

    /// <summary>0070F210: as 0070F1D0.</summary>
    private static void NoLevelOut(EnbSpatialState* self, uint time, float rate) => EnbRetailReport.ReportAssertionFailure(BadCall, File, 0xF6);

    /// <summary>0070F300</summary>
    private static EnbSpatialState* Same(EnbSpatialState* self, uint time) => self;

    /// <summary>The destructor of a node that owns nothing (0070F350, 007135A0, 007143C0).</summary>
    internal static void* DeletePlain(EnbSpatialState* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>The object of an id at the client a node was made with (00727070).</summary>
    internal static EnbClientGameObject? FindObject(nint client, uint id) => EnbClientBase.FromAddress(client).FindClientObjectByObjectId(id);

    /// <summary>The most questions through another object that one question to a state may take: up to <see cref="EnbPositionUpdateChecks.MostQuestions"/> states, each asked for its place, its velocity
    /// and its turn. Not in retail.</summary>
    internal const int MostAsked = 3 * EnbPositionUpdateChecks.MostQuestions;

    [ThreadStatic] private static int s_deep, s_asked;
    [ThreadStatic] private static bool s_stopped;

    /// <summary>Not in retail: a state that asks another object where it is begins here and ends with <see cref="EndsAsking"/>. False, after a report, for more than <see
    /// cref="EnbPositionUpdateChecks.MostDepth"/> in one another or more than <see cref="MostAsked"/> in all. No link makes a ring (<see cref="EnbPositionUpdateChecks.RefusesLink"/>); one that is
    /// there all the same would fill the stack and end the process.</summary>
    internal static bool BeginsAsking()
    {
        if (s_deep == 0) s_asked = 0;
        if (s_stopped) return false;
        if (s_deep >= EnbPositionUpdateChecks.MostDepth || ++s_asked > MostAsked)
        {
            s_stopped = true;
            EnbPositionUpdateChecks.Report();
            return false;
        }
        s_deep++;
        return true;
    }

    /// <summary>Whether the answer counts. Once one was stopped none does, up to the state that was asked first, so that each stays where it was.</summary>
    internal static bool EndsAsking()
    {
        bool counts = !s_stopped;
        if (--s_deep == 0) s_stopped = false;
        return counts;
    }

    internal static bool Finite(float f) => (BitConverter.SingleToUInt32Bits(f) & 0x7F800000u) != 0x7F800000u;

    internal static bool Finite(Vector3* v) => Finite(v->X) && Finite(v->Y) && Finite(v->Z);

    internal static bool Finite(Quaternion* q) => Finite(q->X) && Finite(q->Y) && Finite(q->Z) && Finite(q->W);

    /// <summary>FILD of the time gone by (without a sign), FIDIV by the time there is: rounded once.</summary>
    internal static float Fraction(uint time, uint start, uint end) => EnbX87.DivU32ByI32(time - start, unchecked((int)(end - start)));

    /// <summary>(b - a) * f + a</summary>
    internal static float Mix(float a, float b, float f) => (b - a) * f + a;

    internal static Vector3 Mix(Vector3 a, Vector3 b, float f) => new(Mix(a.X, b.X, f), Mix(a.Y, b.Y, f), Mix(a.Z, b.Z, f));

    /// <summary>The orientation between two: the first itself when every component is within 1e-4 (00AE7840; unordered counts as
    /// within), else InterpolateOrientationQuaternion 008D23C0.</summary>
    internal static Quaternion Mix(Quaternion a, Quaternion b, float f)
    {
        const float near = 1e-4f;
        if (MathF.Abs(a.X - b.X) >= near || MathF.Abs(a.Y - b.Y) >= near || MathF.Abs(a.Z - b.Z) >= near || MathF.Abs(a.W - b.W) >= near)
            return EnbNext.Rendering.EnbRetailDirectQuaternionInterpolation.Interpolate(a, b, f);
        return a;
    }

    /// <summary>Each component times a whole number of ms: the first with the exact number (still on the x87 stack), the others with
    /// it rounded to a float (007119B0, 00712480).</summary>
    internal static Vector3 PerSpan(Vector3 v, uint span)
    {
        float rounded = span;
        return new Vector3(EnbX87.MulToFloat(v.X, span), rounded * v.Y, rounded * v.Z);
    }
}

/// <summary>What a simple positional update holds from +0x10 on.</summary>
public struct EnbSimplePositionalData
{
    /// <summary>+0x10</summary>
    public uint Time;
    /// <summary>+0x14</summary>
    public Vector3 Position;
    /// <summary>+0x20</summary>
    public Quaternion Orientation;
    /// <summary>+0x30: per ms.</summary>
    public Vector3 Velocity;
}

/// <summary>A state that goes on in a straight line (0x30 bytes, constructor 0070F250, vtable 00B02364).</summary>
public unsafe struct EnbSimpleSpatialState
{
    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4..+0x2C: the update as it came.</summary>
    public EnbSimplePositionalData Data;

    private static readonly EnbSpatialStateVt* s_table = MakeTable();

    private static EnbSpatialStateVt* MakeTable()
    {
        var t = EnbSpatialState.MakeTable(typeof(EnbSimpleSpatialState));
        t->Delete = &EnbSpatialState.DeletePlain;
        t->Sample = &Sample;
        return t;
    }

    public static EnbSpatialState* New(EnbSimplePositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbSimpleSpatialState>();
        self->Base.Vt = s_table;
        self->Data = *data;
        return &self->Base;
    }

    /// <summary>0070F3A0: position + velocity * t. t has a sign, so an earlier time lies behind.</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        ref var d = ref ((EnbSimpleSpatialState*)node)->Data;
        if (position != null)
        {
            double t = (int)(time - d.Time);
            *position = new Vector3(EnbX87.MulToFloat(d.Velocity.X, t) + d.Position.X, EnbX87.MulToFloat(d.Velocity.Y, t) + d.Position.Y,
                EnbX87.MulToFloat(d.Velocity.Z, t) + d.Position.Z);
        }
        if (orientation != null) *orientation = d.Orientation;
        if (velocity != null) *velocity = d.Velocity;
        if (speed != null)
        {
            var v = d.Velocity;
            *speed = MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        }
        if (turnRate != null) *turnRate = Vector3.Zero;
    }
}
