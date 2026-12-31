using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The Random mapper (attr 0x100000; ctor 00938D50, vtable 00B1105C, 0x34 bytes): the Scale base, +0x14 steps per
/// ms, +0x18 the accumulated ms, +0x1C the angle, +0x20 / +0x24 the drawn offsets, +0x28 / +0x2C the per-ms drifts, +0x30
/// the time stamp. Clone 00938C80, IsTimeVariant 00938D20 (true), Apply 009322F0, Reset 00938F10, NeedsNormals 009305B0
/// (false), matrix 00938F20. Every draw comes from the process-wide generator DAT_00C00720.</summary>
public sealed class EnbRandomMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00938C70 (vtable 00B1105C): 18.</summary>
    public override int GetMapperId() => 18;

    /// <summary>+0x14: FPS * 0.001f (00AEDC40).</summary>
    public float StepsPerMs;
    /// <summary>+0x18.</summary>
    public float Accumulated;
    /// <summary>+0x1C: a draw times 6.2831855f (00AE9B28).</summary>
    public float Angle;
    /// <summary>+0x20 / +0x24: draws in [0, 1].</summary>
    public float U, V;
    /// <summary>+0x28 / +0x2C: UPerSec / VPerSec * 0.001f.</summary>
    public float UPerMs, VPerMs;
    /// <summary>+0x30.</summary>
    public uint Time;

    /// <summary>00938D50: the Scale base, +0x18 = 0, +0x30 = now, FPS (00BA1D40, 0), UPerSec (00BBAF8C, 0) and VPerSec
    /// (00BBAF84, 0) each * 0.001f, then three draws: angle, u, v.</summary>
    public EnbRandomMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        Accumulated = 0f;
        Time = now;
        StepsPerMs = args.GetFloat("FPS"u8, 0f) * 0.001f;
        UPerMs = args.GetFloat("UPerSec"u8, 0f) * 0.001f;
        VPerMs = args.GetFloat("VPerSec"u8, 0f) * 0.001f;
        Draw();
    }

    private EnbRandomMapperClass(EnbRandomMapperClass source, uint now) : base(source)
    {
        StepsPerMs = source.StepsPerMs;
        Accumulated = 0f;
        UPerMs = source.UPerMs;
        VPerMs = source.VPerMs;
        Time = now;
        Draw();
    }

    /// <summary>00938D50 / 00938C80 / 00938F20's three draws of 009D0580 in order: +0x1C = draw * 6.2831855f, +0x20, +0x24.</summary>
    private void Draw()
    {
        var random = EnbRandomGenerator.Shared;
        Angle = random.NextFloat() * 6.2831855f;
        U = random.NextFloat();
        V = random.NextFloat();
    }

    /// <summary>00938C80: the stage, scales, rate and drifts copied, +0x18 = 0, +0x30 = now, three fresh draws.</summary>
    public override EnbTextureMapperClass Clone() => new EnbRandomMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00938F10: +0x18 = 0, +0x30 = now; the drawn values stay.</summary>
    public override void Reset(uint now)
    {
        Accumulated = 0f;
        Time = now;
    }

    /// <summary>00938F20 (asm 00938F20..00939045): acc = dt + acc (an unsigned FILD, rounded once), stored; when the rate is
    /// not 0 (the FCOMP equal test, which unordered also takes): n = __ftol(acc * rate), and when n != 0 three new draws
    /// and acc = acc - n / rate (FILD / FDIV / FSUBR, rounded once each). c = FCOS(angle), s = FSIN(angle); the identity
    /// with m0 = c*US, m1 = -(s*VS), m4 = s*US, m5 = c*VS, m6 = fmod(VPerMs*acc + v, 1.0) and m2 = fmod(UPerMs*acc + u,
    /// 1.0) (00A26E5A with the double 00AE9AA0, exact).</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        Accumulated = EnbX87.AddU32(dt, Accumulated);
        if (StepsPerMs != 0f && !float.IsNaN(StepsPerMs))
        {
            int n = unchecked((int)EnbX87.Ftol(Accumulated * StepsPerMs));
            if (n != 0)
            {
                Draw();
                Accumulated -= EnbX87.DivI32(n, StepsPerMs);
            }
        }
        // FCOS / FSIN are not affected by precision control and stay in the registers: Math.Cos / Math.Sin stand for the
        // extended results, and each FMUL by a scale rounds once.
        double c = Math.Cos(Angle);
        double s = Math.Sin(Angle);
        var m = Matrix4x4.Identity;
        m.M11 = EnbX87.MulToFloat(c, UScale);
        m.M12 = -EnbX87.MulToFloat(s, VScale);
        m.M21 = EnbX87.MulToFloat(s, UScale);
        m.M22 = EnbX87.MulToFloat(c, VScale);
        // 00939009..0093903A: FLD +0x2C, FMUL +0x18, FADD +0x24, FLD double 1.0 (00AE9AA0), CALL 00A26E5A, FSTP float
        // (M23, [ESI + 0x18]); then +0x28, +0x18, +0x20 the same way into M13 ([ESI + 8]).
        m.M23 = (float)EnbX87.CrtFmod(VPerMs * Accumulated + V, 1.0);
        m.M13 = (float)EnbX87.CrtFmod(UPerMs * Accumulated + U, 1.0);
        return m;
    }
}
