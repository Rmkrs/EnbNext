using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0x114 LinearRandomSeekEffect (vtable 00B00560; constructor 006F1760 over 006EF910) effect class 7
/// (006EB590) makes: +0xE4 ChangeTime (ms), +0xE8 TimeToChange (ms), +0xEC the distance (MaxErrorDist), +0xF0 the
/// linear curve (vtable 00B005AC) of random knots 006F1C40 builds. Its slots: vt+0 006F1970, vt+0xC 006F1A60,
/// vt+0x1C 006F1AD0; the rest are the seek base's.</summary>
public sealed class EnbLinearRandomSeekEffect : EnbSeekEffectBase
{
    /// <summary>00BE6CD0: the Random3Class the knots draw from, built (seed 0, index 0) by 006F1740.</summary>
    public static readonly EnbRandom3Class KnotRandom = new(0, 0);

    private static readonly float AngleScale = BitConverter.UInt32BitsToSingle(0x30C90FDB);  // 00B00380 / 00B00384 (2pi / 2^32)
    private static readonly float MinGap = BitConverter.UInt32BitsToSingle(0x3D4CCCCD);  // 00AE9AE4 (0.05)
    private static readonly float MaxChangeTime = BitConverter.UInt32BitsToSingle(0x4A742400);  // 00B00130 (4000000)

    /// <summary>+0xE4: the change time in ms (at least 100).</summary>
    public uint ChangeTime;
    /// <summary>+0xE8: the time to change in ms (at least 100).</summary>
    public uint TimeToChange;
    /// <summary>+0xEC: the knot distance (not below 0).</summary>
    public float Distance;
    /// <summary>+0xF0.</summary>
    public readonly EnbLinearCurve3DClass Curve = new();

    /// <summary>The destructor 006F19C0 (fastcall; vt+0 006F1970 over it): 008D3C40 on the +0xF0 curve, then the
    /// 00B00238 destructor 006EFA70.</summary>
    protected internal override void Destruct()
    {
        Curve.Destruct();
        base.Destruct();
    }

    /// <summary>006F1760(client, id, start, duration, cycle, robj, changeTime, timeToChange, distance) (thiscall): d = 1 for
    /// -1 or 0, else the duration; 006EF910 with d (the seek base vtable 00B003A0); duration -1 -&gt;
    /// ReportAssertionFailure(0x00B939C0, 00B939E4, 0x27); duration 0 -&gt; (0x00B939AC, 0x28); +0x7C = (+0x7C &amp; ~0x80)
    /// | 0x100; +0xE4 / +0xE8 / +0xEC; the curve (008D3AD0, vtable 00B005AC); the vtable 00B00560. +0xE4 below 100 -&gt;
    /// ReportFailIfTriggered("ChangeTime &lt; 100" 00B93A64, 00B939E4, 0x134) and 100; +0xE8 below 100 -&gt; ("TimeToChange
    /// &lt; 100" 00B93A78, 0x138) and 100; +0xEC below 0 or unordered (FCOMP 0.0 00AE7244, TEST AH,0x1) -&gt; (00B93A4C,
    /// 0x13C) and 0; 006F1C40.</summary>
    public EnbLinearRandomSeekEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject, uint changeTime, uint timeToChange, float distance)
        : base(client, id, startTime, duration == 0xFFFFFFFFu || duration == 0 ? 1u : duration, cycleTime, renderObject)
    {
        if (duration == 0xFFFFFFFFu)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939C0, 0x00B939E4, 0x27);
        if (duration == 0)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939AC, 0x00B939E4, 0x28);
        Flags = (Flags & 0xFFFFFF7Fu) | 0x100u;
        ChangeTime = changeTime;
        TimeToChange = timeToChange;
        Distance = distance;
        if (ChangeTime < 100)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A64, 0x00B939E4, 0x134);
            ChangeTime = 100;
        }
        if (TimeToChange < 100)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A78, 0x00B939E4, 0x138);
            TimeToChange = 100;
        }
        if (!(Distance >= 0f))
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A4C, 0x00B939E4, 0x13C);
            Distance = 0f;
        }
        BuildKnots();
    }

    /// <summary>006F1C40 (fastcall; read by hand with the ESP offsets, B = ESP after SUB 0x3C), in the asm order. B+4 Df =
    /// the duration (FILD qword, FSTP float); B+8 r = +0xEC; c2 = +0xE4 * 2 (32-bit LEA). The duration below c2 (unsigned):
    /// n = 3 and r = (Df / FILD c2) * r (FDIVR, FMUL, stored); else n = duration / +0xE4 + 1 (DIV). +0x7C bit 16 -&gt; n =
    /// 3. T = FILD +0xE8, then FILD n; B+0xC m = n - 1.0 (00AE7240) stored as float; q = (Df - n * T) / m (FMUL ST1, FSUBR,
    /// FDIV, kept on the stack). q below 0.05 (00AE9AE4) or unordered (FCOM, TEST AH,0x1): step = 1.0 / m, B+0x14 = B+0 =
    /// step; vt+0x2C((0, 0, 0), 0); n - 1 above 1: n - 2 times a = FILD 009D0250(00BE6CD0) * 00B00384, vt+0x2C((f, FSIN(a) *
    /// r, FCOS(a) * r), f * Df) (each product rounded once from the unrounded sine / cosine), f += step. Else: i = 1.0 / Df;
    /// B+0xC k = i * T (FMUL ST3); B+0x14 s = i * q; B+0 f = k; vt+0x2C((0, 0, 0), 0); n - 2 times a = FILD
    /// 009D0250(00BE6CD0) * 00B00380, B+0x10 y = FSIN(a) stored as float then * r, B+0x18 z = FCOS(a) * r (rounded once),
    /// vt+0x2C((f, y, z), f * Df), f2 = f + s, vt+0x2C((f2, y, z), f2 * Df), f = f2 + k. Both end with vt+0x2C((1, 0, 0),
    /// Df).</summary>
    internal void BuildKnots()
    {
        uint duration = Duration;
        float durationF = duration;
        float distance = Distance;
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
        uint seek = TimeToChange;
        float segments = (float)((double)count - 1.0);
        float gap = (durationF - EnbX87.MulU32U32(count, seek)) / segments;
        if (!(gap >= MinGap))
        {
            float step = 1f / segments;
            float fraction = step;
            Curve.AddKey(Vector3.Zero, 0f);
            if (count - 1 > 1)
            {
                for (uint left = count - 2; left != 0; left--)
                {
                    float angle = EnbX87.MulI32(KnotRandom.Next(), AngleScale);
                    var p = new Vector3(fraction, EnbX87.MulToFloat(Math.Sin(angle), distance),
                        EnbX87.MulToFloat(Math.Cos(angle), distance));
                    Curve.AddKey(p, fraction * durationF);
                    fraction = fraction + step;
                }
            }
            Curve.AddKey(new Vector3(1f, 0f, 0f), durationF);
            return;
        }
        float inverse = 1f / durationF;
        float hold = EnbX87.MulU32(seek, inverse);
        float move = inverse * gap;
        float at = hold;
        Curve.AddKey(Vector3.Zero, 0f);
        if (count - 1 > 1)
        {
            for (uint left = count - 2; left != 0; left--)
            {
                float angle = EnbX87.MulI32(KnotRandom.Next(), AngleScale);
                float sine = (float)Math.Sin(angle);
                float y = sine * distance;
                float z = EnbX87.MulToFloat(Math.Cos(angle), distance);
                Curve.AddKey(new Vector3(at, y, z), at * durationF);
                float next = at + move;
                Curve.AddKey(new Vector3(next, y, z), next * durationF);
                at = next + hold;
            }
        }
        Curve.AddKey(new Vector3(1f, 0f, 0f), durationF);
    }

    /// <summary>vt+0xC 006F1A60(duration): -1 or 0 -&gt; ReportFailIfTriggered(00B93A14, 00B939E4, 0x38) and 1 (the seek
    /// base's 006F0710 test, inline here), 006E6F10; the curve's vt+0x34 (Clear_Keys); 006F1C40.</summary>
    public override void SetDuration(uint duration)
    {
        base.SetDuration(duration);
        Curve.ClearKeys();
        BuildKnots();
    }

    /// <summary>vt+0x1C 006F1AD0, in the asm order: 006E8890. T = (client +0x10BC - +0x24, FILD qword) stored
    /// as float; P = curve vt+0x14(T). d = +0xB4 - +0xA8 per axis; L = FSQRT((dz*dz + dx*dx) + dy*dy) stored; P.x = L *
    /// P.x. M = 0082ECB0(d, +0xA8); M_i4 = ((M_i3*P.z + M_i2*P.y) + M_i1*P.x) + M_i4 per row; +0xE0 vt+0x50
    /// (Set_Transform) with M.</summary>
    protected internal override void Update()
    {
        base.Update();
        var client = Client!;
        float t = unchecked(client.Time10BC - StartTime);
        Curve.Evaluate(t, out Vector3 p);
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float l = MathF.Sqrt(dz * dz + dx * dx + dy * dy);
        p.X = l * p.X;
        var m = EnbSeekMath.AlignXTo(dx, dy, dz, SourceX, SourceY, SourceZ);
        float py = m.M23 * p.Z + m.M22 * p.Y + m.M21 * p.X + m.M24;
        float pz = m.M33 * p.Z + m.M32 * p.Y + m.M31 * p.X + m.M34;
        float px = m.M13 * p.Z + m.M12 * p.Y + m.M11 * p.X + m.M14;
        m.M14 = px;
        m.M24 = py;
        m.M34 = pz;
        RenderObject.SetTransform(m);
    }

    /// <summary>Effect class 7 006EB590(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its
    /// order: BaseAssetID -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt; ReportFailIfTriggered("!robj"
    /// 00B7200C, 00B92F90, 0x5AB) and null. OneChange, UnaryNextLinkToRObj, ResetMappers (009CB860, false); Distance
    /// (stored as float), ChangeTime, TimeToChange (009CA770, 0.0); each time below 0 or unordered -&gt; 0, above
    /// 00B00130 (4000000) -&gt; 4000000, * 1000.0 (00AE73B4), __ftol; ResetMappers -&gt; 00496AE0(robj, 0). The 0x114
    /// effect 006F1760 (its knots built before the flags below are set); +0x7C bit 16 / 14 / 15 set or cleared by the
    /// three; the creation reference released.</summary>
    public static EnbLinearRandomSeekEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x5AB);
            return null;
        }
        bool oneChange = ini.GetBool(section, "OneChange"u8, false);
        bool unaryNext = ini.GetBool(section, "UnaryNextLinkToRObj"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        float distance = ini.GetFloat(section, "Distance"u8, 0f);
        uint changeMs = ClampedMs(ini.GetFloat(section, "ChangeTime"u8, 0f));
        uint seekMs = ClampedMs(ini.GetFloat(section, "TimeToChange"u8, 0f));
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbLinearRandomSeekEffect(client, id, startTime, duration, cycleTime, robj, changeMs, seekMs, distance);
        effect.Flags = oneChange ? effect.Flags | 0x10000u : effect.Flags & 0xFFFEFFFFu;
        effect.Flags = unaryNext ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }

    /// <summary>006EB590's time clamp: FCOM 0.0, TEST AH,0x1 (below or unordered) -&gt; 0.0; FCOM 00B00130, TEST AH,0x41
    /// clear (above) -&gt; 4000000; FMUL 1000.0 (00AE73B4); __ftol, kept as the low dword.</summary>
    private static uint ClampedMs(float value)
    {
        if (!(value >= 0f)) value = 0f;
        else if (value > MaxChangeTime) value = MaxChangeTime;
        return unchecked((uint)EnbX87.Ftol(value * 1000f));
    }
}
