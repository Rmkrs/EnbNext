using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the update of an object that stands still holds from +0x10 on.</summary>
public struct EnbConstantPositionalData
{
    /// <summary>+0x10</summary>
    public Vector3 Position;
    /// <summary>+0x1C</summary>
    public Quaternion Orientation;
}

/// <summary>An object that stands still (0x40 bytes, vtable 00B02728, kind 1).</summary>
public unsafe struct EnbFixedPositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x34</summary>
    public Vector3 Position;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbFixedPositionState));
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &EnbPositionState.Zero;
        t->GetTurnRate = &EnbPositionState.Zero;
        return t;
    }

    /// <summary>ConstructStaticTransformPositionState 00714B50</summary>
    public static EnbPositionState* New(EnbConstantPositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbFixedPositionState>();
        self->Base.Vt = s_table;
        Update(&self->Base, data);
        return &self->Base;
    }

    /// <summary>00714D50</summary>
    public static void Update(EnbPositionState* s, EnbConstantPositionalData* data)
    {
        var self = (EnbFixedPositionState*)s;
        self->Position = data->Position;
        self->Transform = EnbSpatialKey.Place(data->Orientation, data->Position);
    }

    /// <summary>00714BE0</summary>
    private static int Kind(EnbPositionState* s) => 1;
    /// <summary>00714C00</summary>
    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time) => *result = ((EnbFixedPositionState*)s)->Transform;
    /// <summary>00714C70</summary>
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time) => *result = ((EnbFixedPositionState*)s)->Position;
}

/// <summary>In a straight line from one point toward another and on behind it (0x34 bytes, vtable 00B0292C, kind 0xC); two camera moves (00792750,
/// 00795C80) fly a ship with it. The state from before stays beside it and is not its own.</summary>
public unsafe struct EnbLinePositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4 / +0x10</summary>
    public Vector3 From, To;
    /// <summary>+0x1C: per ms.</summary>
    public float Speed;
    /// <summary>+0x20</summary>
    public uint Time;
    /// <summary>+0x24</summary>
    public EnbPositionState* Previous;
    /// <summary>+0x28: of length 1, or 0 when both points are one.</summary>
    public Vector3 Direction;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbLinePositionState));
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &GetVelocity;
        t->GetTurnRate = &EnbPositionState.Zero;
        t->SetPrevious = &SetPrevious;
        t->GetPrevious = &GetPrevious;
        t->KeepsPrevious = &EnbPositionState.Yes;
        return t;
    }

    /// <summary>ConstructConstantVelocityPositionState 00718160</summary>
    public static EnbPositionState* New(Vector3 from, Vector3 to, float speed, uint time, EnbPositionState* previous)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbLinePositionState>();
        self->From = from;
        self->To = to;
        self->Speed = speed;
        self->Time = time;
        self->Previous = previous;
        self->Base.Vt = s_table;
        float x = to.X - from.X, y = to.Y - from.Y, z = to.Z - from.Z;
        self->Direction = EnbPositionState.Normalized(x, y, z, x * x + y * y + z * z);
        return &self->Base;
    }

    /// <summary>00718350</summary>
    private static int Kind(EnbPositionState* s) => 0xC;

    /// <summary>00718370: it looks from where it is at the second point, so it turns round when it has passed it.</summary>
    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        Vector3 position;
        s->Vt->GetPosition(s, &position, time);
        *result = EnbMatrix3D.BuildTransformBetweenPoints(position, ((EnbLinePositionState*)s)->To, 0f);
    }

    /// <summary>00718410 (raw): the time gone by without a sign and exact, each product rounded once.</summary>
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbLinePositionState*)s;
        Vector3 v;
        s->Vt->GetVelocity(s, &v, time);
        uint gone = time - self->Time;
        *result = new Vector3(EnbX87.MulU32(gone, v.X) + self->From.X, EnbX87.MulU32(gone, v.Y) + self->From.Y, EnbX87.MulU32(gone, v.Z) + self->From.Z);
    }

    /// <summary>007184A0</summary>
    private static void GetVelocity(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbLinePositionState*)s;
        *result = new Vector3(self->Speed * self->Direction.X, self->Speed * self->Direction.Y, self->Speed * self->Direction.Z);
    }

    /// <summary>007182C0</summary>
    private static void SetPrevious(EnbPositionState* s, EnbPositionState* previous) => ((EnbLinePositionState*)s)->Previous = previous;
    /// <summary>007182A0</summary>
    private static EnbPositionState* GetPrevious(EnbPositionState* s) => ((EnbLinePositionState*)s)->Previous;
}

/// <summary>Along a spline (0x30 bytes, vtable 00B029C0, kind 0xD), its nose along the way and its up between two; the landings (00793CE0, 00794A90) fly a
/// ship with it. The state from before stays beside it and is not its own.</summary>
public unsafe struct EnbSplinePositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4: its own; the time on it goes from 0 to 1.</summary>
    public EnbHermiteSpline3D* Spline;
    /// <summary>+8 / +0xC</summary>
    public uint StartTime, EndTime;
    /// <summary>+0x10 / +0x1C</summary>
    public Vector3 StartUp, EndUp;
    /// <summary>+0x28</summary>
    public EnbPositionState* Previous;
    /// <summary>+0x2C: 1 over the time from start to end, which counts as 1 ms when it is 0.</summary>
    public float PerMs;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbSplinePositionState));
        t->Delete = &DeleteThis;
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &GetVelocity;
        t->GetTurnRate = &EnbPositionState.Zero;
        t->SetPrevious = &SetPrevious;
        t->GetPrevious = &GetPrevious;
        t->KeepsPrevious = &EnbPositionState.Yes;
        return t;
    }

    /// <summary>00718510. Its maker gives the spline its keys (vt+0x30 007186B0 hands it out: <see cref="Spline"/>).</summary>
    public static EnbSplinePositionState* New(uint startTime, uint endTime, Vector3 startUp, Vector3 endUp, EnbPositionState* previous)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbSplinePositionState>();
        self->StartTime = startTime;
        self->EndTime = endTime;
        self->StartUp = startUp;
        self->EndUp = endUp;
        self->Previous = previous;
        self->Base.Vt = s_table;
        self->Spline = EnbHermiteSpline3D.New();
        uint span = endTime - startTime;
        self->PerMs = (float)(1d / (span == 0 ? 1u : span));
        return self;
    }

    /// <summary>007187A0</summary>
    private static void* DeleteThis(EnbPositionState* s, byte flags)
    {
        var self = (EnbSplinePositionState*)s;
        if (self->Spline != null) EnbHermiteSpline3D.Delete(self->Spline);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return s;
    }

    /// <summary>00718810</summary>
    private static int Kind(EnbPositionState* s) => 0xD;

    // FILD of the time gone by, without a sign, times PerMs.
    private readonly float At(uint time) => EnbX87.MulU32(time - StartTime, PerMs);

    /// <summary>00718830 (raw). The two ups are mixed as if they were rotations with a w of 1 (008D23C0); the port keeps it. The three columns are the way,
    /// up x way, and way x that.</summary>
    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        var self = (EnbSplinePositionState*)s;
        Vector3 position, v;
        s->Vt->GetPosition(s, &position, time);
        s->Vt->GetVelocity(s, &v, time);
        var way = EnbPositionState.Normalized(v.X, v.Y, v.Z, v.Z * v.Z + v.Y * v.Y + v.X * v.X);
        float t = self->At(time);
        if (t > 1f) t = 1f;
        var up = EnbNext.Rendering.EnbRetailDirectQuaternionInterpolation.Interpolate(new Quaternion(self->StartUp, 1f), new Quaternion(self->EndUp, 1f), t);
        float x = way.Z * up.Y - way.Y * up.Z, y = way.X * up.Z - way.Z * up.X, z = way.Y * up.X - way.X * up.Y;
        var side = EnbPositionState.Normalized(x, y, z, z * z + y * y + x * x);
        x = side.Z * way.Y - side.Y * way.Z;
        y = way.Z * side.X - side.Z * way.X;
        z = side.Y * way.X - way.Y * side.X;
        var over = EnbPositionState.Normalized(x, y, z, z * z + y * y + x * x);
        *result = new EnbMatrix3D
        {
            M11 = way.X, M12 = side.X, M13 = over.X, M14 = position.X,
            M21 = way.Y, M22 = side.Y, M23 = over.Y, M24 = position.Y,
            M31 = way.Z, M32 = side.Z, M33 = over.Z, M34 = position.Z,
        };
    }

    /// <summary>00718C40</summary>
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbSplinePositionState*)s;
        self->Spline->Evaluate(self->At(time), out *result);
    }

    /// <summary>00718CC0: the spline's slope, for its time from 0 to 1 and not per ms.</summary>
    private static void GetVelocity(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbSplinePositionState*)s;
        self->Spline->EvaluateDerivative(self->At(time), out *result);
    }

    /// <summary>00718670</summary>
    private static void SetPrevious(EnbPositionState* s, EnbPositionState* previous) => ((EnbSplinePositionState*)s)->Previous = previous;
    /// <summary>00718650</summary>
    private static EnbPositionState* GetPrevious(EnbPositionState* s) => ((EnbSplinePositionState*)s)->Previous;
}

/// <summary>An object something else moves (0x70 bytes, vtable 00B02A00, kind 0xE): the take-off (00796920) and 007E7780 put its transform in every frame, and
/// its rates come from the last two. The state from before stays beside it and is not its own.</summary>
public unsafe struct EnbHistoryPositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4</summary>
    public EnbPositionState* Previous;
    /// <summary>+8 / +0xC: of the last transform and of the one before.</summary>
    public uint Time, TimeBefore;
    /// <summary>+0x10 / +0x40</summary>
    public EnbMatrix3D Transform, TransformBefore;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbHistoryPositionState));
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &GetVelocity;
        t->GetTurnRate = &GetTurnRate;
        t->SetPrevious = &SetPrevious;
        t->GetPrevious = &GetPrevious;
        t->KeepsPrevious = &EnbPositionState.Yes;
        return t;
    }

    /// <summary>ConstructTransformHistoryPositionState 00718D70</summary>
    public static EnbHistoryPositionState* New(uint time, in EnbMatrix3D transform, EnbPositionState* previous)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbHistoryPositionState>();
        self->Previous = previous;
        self->Time = self->TimeBefore = time;
        self->Transform = self->TransformBefore = transform;
        self->Base.Vt = s_table;
        return self;
    }

    /// <summary>TransformHistoryPositionStateUpdateSnapshot 007191C0 (vt+0x30)</summary>
    public void Update(uint time, in EnbMatrix3D transform)
    {
        TimeBefore = Time;
        TransformBefore = Transform;
        Time = time;
        Transform = transform;
    }

    /// <summary>00718F10</summary>
    private static int Kind(EnbPositionState* s) => 0xE;
    /// <summary>00718F30</summary>
    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time) => *result = ((EnbHistoryPositionState*)s)->Transform;

    /// <summary>00718FA0</summary>
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        ref var m = ref ((EnbHistoryPositionState*)s)->Transform;
        *result = new Vector3(m.M14, m.M24, m.M34);
    }

    /// <summary>00718FD0 (raw): times 1 over the time between, which has no sign.</summary>
    private static void GetVelocity(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbHistoryPositionState*)s;
        uint span = self->Time - self->TimeBefore;
        if (span == 0)
        {
            *result = Vector3.Zero;
            return;
        }
        float perMs = (float)(1d / span);
        ref var a = ref self->Transform;
        ref var b = ref self->TransformBefore;
        *result = new Vector3((a.M14 - b.M14) * perMs, (a.M24 - b.M24) * perMs, (a.M34 - b.M34) * perMs);
    }

    /// <summary>007190E0 (raw): the differences of the roll, the pitch and the yaw, whose angles 008C2690, 008C26A0 and 008C26B0 take from the matrix. The
    /// last angle is rounded to a float, the one before is still extended when it is taken off. Without time between, the differences
    /// themselves.</summary>
    private static void GetTurnRate(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbHistoryPositionState*)s;
        ref var a = ref self->Transform;
        ref var b = ref self->TransformBefore;
        float x = Difference(a.M32, a.M22, b.M32, b.M22);
        float y = Difference(a.M13, a.M33, b.M13, b.M33);
        float z = Difference(a.M21, a.M11, b.M21, b.M11);
        uint span = self->Time - self->TimeBefore;
        if (span != 0)
        {
            float perMs = (float)(1d / span);
            x = perMs * x;
            y = perMs * y;
            z = perMs * z;
        }
        *result = new Vector3(x, y, z);
    }

    private static float Difference(float sine, float cosine, float sineBefore, float cosineBefore)
        => (float)((float)Math.Atan2(sine, cosine) - Math.Atan2(sineBefore, cosineBefore));

    /// <summary>00718E80</summary>
    private static void SetPrevious(EnbPositionState* s, EnbPositionState* previous) => ((EnbHistoryPositionState*)s)->Previous = previous;
    /// <summary>00718E60</summary>
    private static EnbPositionState* GetPrevious(EnbPositionState* s) => ((EnbHistoryPositionState*)s)->Previous;
}
