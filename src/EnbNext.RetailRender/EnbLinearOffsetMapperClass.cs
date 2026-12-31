using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The LinearOffset mapper (attr 0x40000; ctor 00932B40, vtable 00B10F24, 0x34 bytes): the Scale base, +0x14 / +0x18
/// the running u / v offset, +0x1C / +0x20 the per-ms rates, +0x24 the time stamp, +0x28 / +0x2C the configured offsets,
/// byte +0x30 ClampFix. Clone 00932AA0, IsTimeVariant 009305C0 (true), Apply 009322F0, Reset 00932CC0, NeedsNormals
/// 009305B0 (false), matrix 00932CE0.</summary>
public class EnbLinearOffsetMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00932A90 (vtable 00B10F24): 1.</summary>
    public override int GetMapperId() => 1;

    /// <summary>+0x14.</summary>
    public float UCurrent;
    /// <summary>+0x18.</summary>
    public float VCurrent;
    /// <summary>+0x1C: UPerSec * -0.001f (00AEAA1C).</summary>
    public float UPerMs;
    /// <summary>+0x20: VPerSec * -0.001f.</summary>
    public float VPerMs;
    /// <summary>+0x24: DAT_00BFAE3C when last stamped.</summary>
    public uint Time;
    /// <summary>+0x28.</summary>
    public float UOffset;
    /// <summary>+0x2C.</summary>
    public float VOffset;
    /// <summary>byte +0x30.</summary>
    public bool ClampFix;

    /// <summary>00932B40(args, "Args", stage): the Scale base (UScale / VScale), +0x24 = now, +0x1C = UPerSec (00BBAF8C,
    /// 0) * -0.001f, +0x20 = VPerSec (00BBAF84, 0) * -0.001f, +0x28 / +0x14 = UOffset (00BBAF7C, 0), +0x2C / +0x18 =
    /// VOffset (00BBAF74, 0), +0x30 = ClampFix (00BBAF68, 009CB860, false).</summary>
    public EnbLinearOffsetMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        Time = now;
        float uPerSec = args.GetFloat("UPerSec"u8, 0f);
        float vPerSec = args.GetFloat("VPerSec"u8, 0f);
        UPerMs = uPerSec * -0.001f;
        VPerMs = vPerSec * -0.001f;
        float uOffset = args.GetFloat("UOffset"u8, 0f);
        float vOffset = args.GetFloat("VOffset"u8, 0f);
        VOffset = vOffset;
        UOffset = uOffset;
        UCurrent = uOffset;
        VCurrent = VOffset;
        ClampFix = args.GetBool("ClampFix"u8, false);
    }

    /// <summary>009329F0(rates, offsets, clampFix, scale, stage) (thiscall): reference 1, +8 = the stage (1 when above 1,
    /// unsigned), +0xC / +0x10 = the scale, +0x24 = now (DAT_00BFAE3C), +0x28 / +0x2C = the offsets, byte +0x30 =
    /// clampFix, +0x14 / +0x18 = +0x28 / +0x2C, +0x1C = rates.x * -0.001f, +0x20 = rates.y * -0.001f (00AEAA1C).</summary>
    public EnbLinearOffsetMapperClass(Vector2 rates, Vector2 offsets, bool clampFix, Vector2 scale, uint stage, uint now)
        : base(scale, stage)
    {
        Time = now;
        UOffset = offsets.X;
        VOffset = offsets.Y;
        ClampFix = clampFix;
        UCurrent = UOffset;
        VCurrent = VOffset;
        float vRate = rates.Y * -0.001f;
        UPerMs = rates.X * -0.001f;
        VPerMs = vRate;
    }

    /// <summary>00932C50 (and 00932AA0's body): the stage, scales and rates copied, +0x24 = now, the offsets and
    /// ClampFix copied, and the running offsets set back to the configured ones.</summary>
    protected EnbLinearOffsetMapperClass(EnbLinearOffsetMapperClass source, uint now) : base(source)
    {
        UPerMs = source.UPerMs;
        VPerMs = source.VPerMs;
        Time = now;
        UOffset = source.UOffset;
        VOffset = source.VOffset;
        ClampFix = source.ClampFix;
        UCurrent = UOffset;
        VCurrent = VOffset;
    }

    /// <summary>00932AA0: a 0x34 copy stamped with the current sync time.</summary>
    public override EnbTextureMapperClass Clone() => new EnbLinearOffsetMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00932CC0: the running offsets 0 (not the configured ones), +0x24 = now.</summary>
    public override void Reset(uint now)
    {
        UCurrent = 0f;
        VCurrent = 0f;
        Time = now;
    }

    /// <summary>00932CE0 (asm 00932CE0..00932E1A): dt = now - +0x24 as an unsigned 64-bit FILD; u = dt*UPerMs + UCurrent,
    /// v = dt*VPerMs + VCurrent; then, without ClampFix, u - floor(u) and v - floor(v) (00A26D75); with it, u below -UScale
    /// (or unordered) becomes -UScale and above UScale becomes UScale, v likewise with VScale. The identity with m0 =
    /// UScale, m2 = u, m5 = VScale, m6 = v; UCurrent = u, VCurrent = v, +0x24 = now.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        var (u, v) = Advance(now);
        var m = Matrix4x4.Identity;
        m.M13 = u;
        m.M11 = UScale;
        m.M23 = v;
        m.M22 = VScale;
        UCurrent = u;
        VCurrent = v;
        Time = now;
        return m;
    }

    /// <summary>The offsets 00932CE0 and 00938840 both compute before their matrices.</summary>
    protected (float U, float V) Advance(uint now)
    {
        uint dt = unchecked(now - Time);
        float u = EnbX87.MulU32(dt, UPerMs) + UCurrent;
        float v = EnbX87.MulU32(dt, VPerMs) + VCurrent;
        if (!ClampFix)
        {
            u -= (float)EnbX87.CrtFloor(u);
            v -= (float)EnbX87.CrtFloor(v);
            return (u, v);
        }
        float uLow = -UScale;
        if (!(u >= uLow)) u = uLow;
        else if (u > UScale) u = UScale;
        float vLow = -VScale;
        if (!(v >= vLow)) v = vLow;
        else if (v > VScale) v = VScale;
        return (u, v);
    }
}

/// <summary>The attr 0x30000 mapper: the LinearOffset constructor 00932B40 with vtable 00B10E4C (0092F2A0 rewrites it):
/// clone 00930860 (00932C50), IsTimeVariant 009305C0 (true), Apply 00938190, Reset 00932CC0, NeedsNormals 009305B0
/// (false), matrix 00938840.</summary>
public sealed class EnbScreenMapperClass : EnbLinearOffsetMapperClass
{
    /// <summary>vt+8 Mapper_ID 00930850 (vtable 00B10E4C): 4.</summary>
    public override int GetMapperId() => 4;

    /// <summary>00932B40, then vtable 00B10E4C.</summary>
    public EnbScreenMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now) { }

    private EnbScreenMapperClass(EnbScreenMapperClass source, uint now) : base(source, now) { }

    /// <summary>00930860: 00932C50 into a 0x34 object, then vtable 00B10E4C.</summary>
    public override EnbTextureMapperClass Clone() => new EnbScreenMapperClass(this, ConstructionTime());

    /// <summary>00938190: 009322F0's transform part, then TSS 0x0B = 0x20000 (CAMERASPACEPOSITION, not the argument)
    /// and TSS 0x18 = 0x103 (COUNT3 | PROJECTED).</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x20000);
        dx8.SetStageStateCached((int)Stage, 0x18, 0x103);
    }

    /// <summary>00938840 (asm 00938840..00938BDB): the offsets as 00932CE0 computes them; the device's projection
    /// (GetTransform(3), vt+0x98, call count + 1) transposed; row 0 times UScale and row 1 times VScale, element by
    /// element; then row 0 += row 3 * u and row 1 += row 3 * v (each product rounded, then the sum); UCurrent = u,
    /// VCurrent = v, +0x24 = now.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        var (u, v) = Advance(now);
        var m = Matrix4x4.Transpose(dx8.GetDeviceTransform(3));
        for (int j = 0; j < 4; j++) m[0, j] = UScale * m[0, j];
        for (int j = 0; j < 4; j++) m[1, j] = VScale * m[1, j];
        for (int j = 0; j < 4; j++)
        {
            float p = m[3, j] * u;
            m[0, j] = p + m[0, j];
        }
        for (int j = 0; j < 4; j++)
        {
            float p = m[3, j] * v;
            m[1, j] = p + m[1, j];
        }
        UCurrent = u;
        VCurrent = v;
        Time = now;
        return m;
    }
}
