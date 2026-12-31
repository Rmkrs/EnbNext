using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0x12C SplineRandomSeekEffect (vtable 00B00484; constructor 006F0FD0 over 006EF910) effect class 6
/// (006EB330) makes: +0xE4 ChangeTime (ms), +0xE8 the distance (MaxErrorDist), +0xEC the Catmull-Rom spline (vtable
/// 00B004D0) of random knots 006F1590 builds. Its slots (/ b): vt+0 006F11D0, vt+0xC 006F1320, vt+0x1C 006F1390;
/// the rest are the seek base's.</summary>
public sealed class EnbSplineRandomSeekEffect : EnbSeekEffectBase
{
    /// <summary>00BE6CC8: the Random3Class the knots draw from, built (seed 0, index 0) by 006F0FB0.</summary>
    public static readonly EnbRandom3Class KnotRandom = new(0, 0);

    private static readonly float AngleScale = BitConverter.UInt32BitsToSingle(0x30C90FDB);  // 00B0037C (2pi / 2^32)
    private static readonly float MaxChangeTime = BitConverter.UInt32BitsToSingle(0x4A742400);  // 00B00130 (4000000)

    /// <summary>+0xE4: the change time in ms (at least 100).</summary>
    public uint ChangeTime;
    /// <summary>+0xE8: the knot distance (not below 0).</summary>
    public float Distance;
    /// <summary>+0xEC.</summary>
    public readonly EnbCatmullRomSpline3DClass Spline = new();

    /// <summary>The destructor 006F1250 (fastcall; vt+0 006F11D0 over it): the spline's tangents (+0x114, vtable 00B00544) and
    /// its Curve3DClass part 008D3C40 (+0xEC) (<see cref="EnbCatmullRomSpline3DClass.Destruct"/>), then the 00B00238 destructor
    /// 006EFA70.</summary>
    protected internal override void Destruct()
    {
        Spline.Destruct();
        base.Destruct();
    }

    /// <summary>006F0FD0(client, id, start, duration, cycle, robj, changeTime, distance) (thiscall): d = 1 for -1 or 0, else the duration; 006EF910
    /// with d (the seek base vtable 00B003A0); duration -1 -&gt; ReportAssertionFailure(0x00B939C0, 00B939E4, 0x27); duration 0 -&gt; (0x00B939AC,
    /// 0x28); +0x7C = (+0x7C &amp; ~0x80) | 0x100; +0xE4 = changeTime, +0xE8 = distance; the spline (008D3AD0, TangentsDirty 1, the tangent vector);
    /// the vtable 00B00484. +0xE4 below 100 -&gt; ReportFailIfTriggered("ChangeTime &lt; 100" 00B93A64, 00B939E4, 200) and 100; +0xE8 below 0 or
    /// unordered (FCOMP 0.0 00AE7244, TEST AH,0x1) -&gt; ReportFailIfTriggered(00B93A4C, 00B939E4, 0xCC) and 0; 006F1590.</summary>
    public EnbSplineRandomSeekEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject, uint changeTime, float distance)
        : base(client, id, startTime, duration == 0xFFFFFFFFu || duration == 0 ? 1u : duration, cycleTime, renderObject)
    {
        if (duration == 0xFFFFFFFFu)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939C0, 0x00B939E4, 0x27);
        if (duration == 0)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939AC, 0x00B939E4, 0x28);
        Flags = (Flags & 0xFFFFFF7Fu) | 0x100u;
        ChangeTime = changeTime;
        Distance = distance;
        if (ChangeTime < 100)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A64, 0x00B939E4, 200);
            ChangeTime = 100;
        }
        if (!(Distance >= 0f))
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A4C, 0x00B939E4, 0xCC);
            Distance = 0f;
        }
        BuildKnots();
    }

    /// <summary>006F1590 (fastcall; read with the ESP offsets), in the asm order: D = the duration (FILD qword, stored as
    /// float); r = +0xE8; c2 = +0xE4 * 2 (32-bit LEA). The duration below c2 (unsigned): n = 3 and r = (D / FILD c2) * r;
    /// else n = duration / +0xE4 + 1 (DIV). +0x7C bit 16 -&gt; n = 3. step = 1.0 / FILD (n - 1); vt+0x2C((0, 0, 0), 0.0); f
    /// = step; n - 1 above 1: n - 2 times a = FILD 009D0250(00BE6CC8) * 00B0037C, vt+0x2C((f, FSIN(a) * r, FCOS(a) * r), f *
    /// D) (FSIN / FCOS unrounded, each product rounded once), f += step. Last vt+0x2C((1, 0, 0), D).</summary>
    internal void BuildKnots()
    {
        uint duration = Duration;
        float distance = Distance;
        float durationF = duration;
        uint twice = unchecked(ChangeTime * 2u);
        uint count;
        if (duration < twice)
        {
            count = 3;
            distance = EnbX87.DivByU32(durationF, twice) * distance;
        }
        else
        {
            count = duration / ChangeTime + 1;
        }
        if (((Flags >> 16) & 1) != 0) count = 3;
        uint segments = count - 1;
        float step = EnbX87.DivByU32(1f, segments);
        Spline.AddKey(Vector3.Zero, 0f);
        float fraction = step;
        if (segments > 1)
        {
            for (uint left = segments - 1; left != 0; left--)
            {
                int r = KnotRandom.Next();
                float angle = EnbX87.MulI32(r, AngleScale);
                var p = new Vector3(fraction, EnbX87.MulToFloat(Math.Sin(angle), distance),
                    EnbX87.MulToFloat(Math.Cos(angle), distance));
                Spline.AddKey(p, fraction * durationF);
                fraction = fraction + step;
            }
        }
        Spline.AddKey(new Vector3(1f, 0f, 0f), durationF);
    }

    /// <summary>vt+0xC 006F1320(duration): -1 or 0 -&gt; ReportFailIfTriggered(00B93A14, 00B939E4, 0x38) and 1 (the seek
    /// base's 006F0710 test, inline here), 006E6F10; the spline's vt+0x34 (Clear_Keys); 006F1590.</summary>
    public override void SetDuration(uint duration)
    {
        base.SetDuration(duration);
        Spline.ClearKeys();
        BuildKnots();
    }

    /// <summary>vt+0x1C 006F1390, in the asm order: 006E8890. T = (client +0x10BC - +0x24, FILD qword) stored as float; P =
    /// spline vt+0x14(T), V = spline vt+0x38(T). d = +0xB4 - +0xA8 per axis; L = FSQRT((dz*dz + dy*dy) + dx*dx) stored; P.x
    /// *= L, V.x *= L. M = 0082ECB0(d, +0xA8); p_i = ((M_i3*P.z + M_i2*P.y) + M_i1*P.x) + M_i4; v_i = (V.z*M_i3 + V.y*M_i2)
    /// + M_i1*V.x; +0xE0 vt+0x50 (Set_Transform) with 0082ECB0(v, p).</summary>
    protected internal override void Update()
    {
        base.Update();
        var client = Client!;
        float t = unchecked(client.Time10BC - StartTime);
        Spline.Evaluate(t, out Vector3 p);
        Spline.EvaluateDerivative(t, out Vector3 v);
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float l = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
        p.X = p.X * l;
        v.X = v.X * l;
        var m = EnbSeekMath.AlignXTo(dx, dy, dz, SourceX, SourceY, SourceZ);
        float px = m.M13 * p.Z + m.M12 * p.Y + m.M11 * p.X + m.M14;
        float py = m.M23 * p.Z + m.M22 * p.Y + m.M21 * p.X + m.M24;
        float pz = m.M33 * p.Z + m.M32 * p.Y + m.M31 * p.X + m.M34;
        float vx = v.Z * m.M13 + v.Y * m.M12 + m.M11 * v.X;
        float vy = v.Z * m.M23 + v.Y * m.M22 + m.M21 * v.X;
        float vz = v.Z * m.M33 + v.Y * m.M32 + m.M31 * v.X;
        RenderObject.SetTransform(EnbSeekMath.AlignXTo(vx, vy, vz, px, py, pz));
    }

    /// <summary>Effect class 6 006EB330(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its order:
    /// BaseAssetID -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt; ReportFailIfTriggered("!robj" 00B7200C,
    /// 00B92F90, 0x589) and null. OneChange, UnaryNextLinkToRObj, ResetMappers (009CB860, false); Distance, ChangeTime
    /// (009CA770, 0.0); the change time below 0 or unordered -&gt; 0, above 00B00130 (4000000) -&gt; 4000000, * 1000.0
    /// (00AE73B4), __ftol; ResetMappers -&gt; 00496AE0(robj, 0). The 0x12C effect 006F0FD0 (its knots built before the flags
    /// below are set); +0x7C bit 16 / 14 / 15 set or cleared by the three; the creation reference released.</summary>
    public static EnbSplineRandomSeekEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x589);
            return null;
        }
        bool oneChange = ini.GetBool(section, "OneChange"u8, false);
        bool unaryNext = ini.GetBool(section, "UnaryNextLinkToRObj"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        float distance = ini.GetFloat(section, "Distance"u8, 0f);
        float change = ini.GetFloat(section, "ChangeTime"u8, 0f);
        if (!(change >= 0f)) change = 0f;
        else if (change > MaxChangeTime) change = MaxChangeTime;
        uint changeMs = unchecked((uint)EnbX87.Ftol(change * 1000f));
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbSplineRandomSeekEffect(client, id, startTime, duration, cycleTime, robj, changeMs, distance);
        effect.Flags = oneChange ? effect.Flags | 0x10000u : effect.Flags & 0xFFFEFFFFu;
        effect.Flags = unaryNext ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }
}
