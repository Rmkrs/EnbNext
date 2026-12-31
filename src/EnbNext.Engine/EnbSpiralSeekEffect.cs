using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0xF0 SpiralSeekEffect (vtable 00B00438; constructor 006F0B10 over 006EF910) effect class 5 (006EB150)
/// makes: +0xE4 1 / the duration, +0xE8 SpiralRadius, +0xEC SpiralSpinRate * 2pi/1000 (00B0012C). Its slots: vt+0
/// 006F0C70, vt+0xC 006F0CC0, vt+0x1C 006F0D40; the rest are the seek base's.</summary>
public sealed class EnbSpiralSeekEffect : EnbSeekEffectBase
{
    private static readonly float SpinScale = BitConverter.UInt32BitsToSingle(0x3BCDE32E);  // 00B0012C 0.0062831854

    /// <summary>+0xE4: 1.0 / the duration (+0x28).</summary>
    public float InverseDuration;
    /// <summary>+0xE8: SpiralRadius.</summary>
    public float SpiralRadius;
    /// <summary>+0xEC: SpiralSpinRate * 00B0012C (radians per ms).</summary>
    public float SpinRate;

    /// <summary>006F0B10(client, id, start, duration, cycle, robj, radius, rate) (thiscall): d = 1 for -1 or 0, else the
    /// duration; 006EF910 with d; duration -1 -&gt; ReportAssertionFailure("duration != INFINITE_DURATION" 00B939C0,
    /// 00B939E4, 0x27); duration 0 -&gt; ReportAssertionFailure("duration != 0.0f" 00B939AC, 00B939E4, 0x28); i = 1.0 /
    /// +0x28 (unsigned); +0x7C = (+0x7C &amp; ~0x80) | 0x100; +0xEC = rate, +0xE8 = radius; the vtable 00B00438; +0xE4 =
    /// i.</summary>
    public EnbSpiralSeekEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject, float radius, float rate)
        : base(client, id, startTime, duration == 0xFFFFFFFFu || duration == 0 ? 1u : duration, cycleTime, renderObject)
    {
        if (duration == 0xFFFFFFFFu)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939C0, 0x00B939E4, 0x27);
        if (duration == 0)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939AC, 0x00B939E4, 0x28);
        float i = Reciprocal(Duration);
        Flags = (Flags & 0xFFFFFF7Fu) | 0x100u;
        SpinRate = rate;
        SpiralRadius = radius;
        InverseDuration = i;
    }

    /// <summary>1.0f / an unsigned (an exact FILD qword, one rounded FDIVR at 24 bits: EnbX87.DivByU32).</summary>
    private static float Reciprocal(uint v) => EnbX87.DivByU32(1f, v);

    /// <summary>An unsigned loaded exact (FILD qword) times a float, rounded once at 24 bits (EnbX87.MulU32).</summary>
    private static float MulU(uint v, float a) => EnbX87.MulU32(v, a);

    /// <summary>vt+0xC 006F0CC0(duration): 006F0710's test (-1 or 0 -&gt; report 0x38 and 1), 006E6F10, +0xE4 = 1.0 /
    /// +0x28.</summary>
    public override void SetDuration(uint duration)
    {
        base.SetDuration(duration);
        InverseDuration = Reciprocal(Duration);
    }

    /// <summary>vt+0x1C 006F0D40 (fastcall), in the asm order: 006E8890. f = (client +0x10BC - +0x24, an exact FILD) * +0xE4 stored; w = (+0x28, an exact FILD) * +0xEC; s
    /// = FSIN(w*f) stored, c = FCOS(w*f) kept at full precision (FSIN / FCOS ignore the 24-bit precision control; each product with it rounds once, EnbX87.MulToFloat); B =
    /// ((1 - (f + f)) * +0xE8) * 4.0 (00AEA664); A = ((f - f*f) * +0xE8) * 4.0; a1 = A*s, a2 = A*c; c1 = a2*w + B*s, c2 = B*c - a1*w. d = +0xB4 - +0xA8; L = FSQRT((dz*dz +
    /// dy*dy) + dx*dx) stored; M = 0082ECB0(d, +0xA8); p_i = ((M_i3*a2 + M_i2*a1) + M_i1*(L*f)) + M_i4; v_i = (c2*M_i3 + c1*M_i2) + M_i1*L; +0xE0 vt+0x50 (Set_Transform)
    /// with 0082ECB0(v, p).</summary>
    protected internal override void Update()
    {
        base.Update();
        var client = Client!;
        uint elapsed = unchecked(client.Time10BC - StartTime);
        float f = MulU(elapsed, InverseDuration);
        float w = MulU(Duration, SpinRate);
        float arg = w * f;
        float s = (float)Math.Sin(arg);
        double c = Math.Cos(arg);
        float b = (1f - (f + f)) * SpiralRadius * 4f;
        float a = (f - f * f) * SpiralRadius * 4f;
        float a1 = a * s;
        float a2 = EnbX87.MulToFloat(a, c);
        float c1 = a2 * w + b * s;
        float c2 = EnbX87.MulToFloat(b, c) - a1 * w;
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float l = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
        float lf = l * f;
        var m = EnbSeekMath.AlignXTo(dx, dy, dz, SourceX, SourceY, SourceZ);
        float px = m.M13 * a2 + m.M12 * a1 + m.M11 * lf + m.M14;
        float py = m.M23 * a2 + m.M22 * a1 + m.M21 * lf + m.M24;
        float pz = m.M33 * a2 + m.M32 * a1 + m.M31 * lf + m.M34;
        float vx = c2 * m.M13 + c1 * m.M12 + m.M11 * l;
        float vy = c2 * m.M23 + c1 * m.M22 + m.M21 * l;
        float vz = c2 * m.M33 + c1 * m.M32 + m.M31 * l;
        RenderObject.SetTransform(EnbSeekMath.AlignXTo(vx, vy, vz, px, py, pz));
    }

    /// <summary>Effect class 5 006EB150(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its
    /// order: BaseAssetID -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt; ReportFailIfTriggered("!robj"
    /// 00B7200C, 00B92F90, 0x56A) and null. UnaryNextLinkToRObj, ResetMappers (009CB860, false), SpiralRadius,
    /// SpiralSpinRate (009CA770, 0.0), the rate * 00B0012C (one FMUL stored as float); ResetMappers -&gt;
    /// RenderObjectMakeResourcesInstanceLocal 00496AE0(robj, 0). The 0xF0 effect 006F0B10; +0x7C bit 14 / 15 set or
    /// cleared by the two; the creation reference released.</summary>
    public static EnbSpiralSeekEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x56A);
            return null;
        }
        bool unaryNext = ini.GetBool(section, "UnaryNextLinkToRObj"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        float radius = ini.GetFloat(section, "SpiralRadius"u8, 0f);
        float rate = ini.GetFloat(section, "SpiralSpinRate"u8, 0f) * SpinScale;
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbSpiralSeekEffect(client, id, startTime, duration, cycleTime, robj, radius, rate);
        effect.Flags = unaryNext ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }
}
