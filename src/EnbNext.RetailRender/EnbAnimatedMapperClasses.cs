using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The Grid mapper (attr 0x70000; ctor 00932F30, vtable 00B10F48, 0x30 bytes; not a Scale mapper): +0x0C direction,
/// +0x10 the ms per frame, +0x14 1 / width, +0x18 Log2Width, +0x1C Last, +0x20 Offset, +0x24 the accumulated ms, +0x28
/// the frame, +0x2C the time stamp. Clone 00932E80, IsTimeVariant 009305D0 (true), Apply 00933060 (009322F0's code),
/// Reset 00933700, NeedsNormals 009305B0 (false), matrix 00933740.</summary>
public class EnbGridMapperClass : EnbTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00932E70 (vtable 00B10F48): 9.</summary>
    public override int GetMapperId() => 9;

    /// <summary>+0x0C: 1, -1 or 0.</summary>
    public int Direction;
    /// <summary>+0x10: ms per frame (an unsigned divisor).</summary>
    public int Period;
    /// <summary>+0x14: 1.0f / (1 &lt;&lt; Log2Width).</summary>
    public float Step;
    /// <summary>+0x18.</summary>
    public int Log2Width;
    /// <summary>+0x1C: the frame count.</summary>
    public uint Last;
    /// <summary>+0x20: the first frame.</summary>
    public uint Offset;
    /// <summary>+0x24.</summary>
    public uint Accumulated;
    /// <summary>+0x28.</summary>
    public uint Frame;
    /// <summary>+0x2C: DAT_00BFAE3C when last stamped.</summary>
    public uint Time;

    /// <summary>00932F30(args, "Args", stage): 00932150(stage); FPS (00BA1D40, 1.0), Log2Width (00BBAF9C, 1), Last
    /// (00BBAF94, 0) into +0x1C, Offset (00B9231C, 0) into +0x20; then 00933840(FPS, Log2Width).</summary>
    public EnbGridMapperClass(EnbMapperArgs args, uint stage, uint now) : base(stage)
    {
        float fps = args.GetFloat("FPS"u8, 1f);
        int log2Width = args.GetInt("Log2Width"u8, 1);
        Last = unchecked((uint)args.GetInt("Last"u8, 0));
        Offset = unchecked((uint)args.GetInt("Offset"u8, 0));
        Init(fps, log2Width, now);
    }

    /// <summary>The Grid part of the direct constructors 00939EE0 / 0093A890: 00932150(stage), +0x1C = last, +0x20 =
    /// offset, then 00933840(fps, log2Width).</summary>
    protected EnbGridMapperClass(float fps, int log2Width, uint last, uint offset, uint stage, uint now) : base(stage)
    {
        Last = last;
        Offset = offset;
        Init(fps, log2Width, now);
    }

    /// <summary>00932FD0 / 00932E80's body: the stage and +0x0C..+0x20 copied, +0x24 = 0, the frame as Reset sets it
    /// (Offset, or Last - Offset - 1 for a negative direction), +0x2C = now.</summary>
    protected EnbGridMapperClass(EnbGridMapperClass source, uint now) : base(source)
    {
        Direction = source.Direction;
        Period = source.Period;
        Step = source.Step;
        Log2Width = source.Log2Width;
        Last = source.Last;
        Offset = source.Offset;
        Accumulated = 0;
        Frame = Direction >= 0 ? Offset : unchecked(Last - Offset - 1);
        Time = now;
    }

    /// <summary>00933820(fps) (RET 4): 00933840 with the width it has.</summary>
    public void SetFramesPerSecond(float fps, uint now) => Init(fps, Log2Width, now);

    /// <summary>00933840(fps, log2Width) (asm 00933840..0093392F): w = 1 &lt;&lt; (log2Width &amp; 31); Last = w * w
    /// when 0; Offset %= Last (unsigned); +0x18 = log2Width, +0x2C = now, +0x14 = 1.0f / w; fps equal to 0 (or
    /// unordered): direction 0, period 1, frame Offset; below 0: direction -1, period = __ftol(1000.0 / |fps|), frame =
    /// Last - Offset - 1; else direction 1, the same period, frame Offset; accumulated 0.</summary>
    private void Init(float fps, int log2Width, uint now)
    {
        uint w = 1u << (log2Width & 31);
        if (Last == 0) Last = unchecked(w * w);
        Offset %= Last;
        Log2Width = log2Width;
        Time = now;
        Step = 1f / w;
        if (fps == 0f || float.IsNaN(fps))
        {
            Direction = 0;
            Period = 1;
            Frame = Offset;
            Accumulated = 0;
            return;
        }
        Direction = fps < 0f ? -1 : 1;
        Period = unchecked((int)EnbX87.Ftol(1000f / MathF.Abs(fps)));
        Accumulated = 0;
        Frame = fps < 0f ? unchecked(Last - Offset - 1) : Offset;
    }

    /// <summary>00932E80: a 0x30 copy stamped with the current sync time.</summary>
    public override EnbTextureMapperClass Clone() => new EnbGridMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00933700: accumulated 0; frame Offset (direction &gt;= 0) or Last - Offset - 1; +0x2C = now.</summary>
    public override void Reset(uint now)
    {
        Accumulated = 0;
        Frame = Direction >= 0 ? Offset : unchecked(Last - Offset - 1);
        Time = now;
    }

    /// <summary>00933740: the frame advanced (AdvanceFrame); the identity with m2 = (frame &amp; mask) * step and m6 =
    /// ((frame &gt;&gt; log2Width) &amp; mask) * step, each an exact integer times the float rounded once.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        var (column, row) = AdvanceFrame(dx8.TextureClock);
        var m = Matrix4x4.Identity;
        m.M13 = EnbX87.MulU32(column, Step);
        m.M23 = EnbX87.MulU32(row, Step);
        return m;
    }

    /// <summary>00933740's frame step, shared by 00937900 / 009380A0 (asm 00933740..009337B7): accumulated += now -
    /// +0x2C, +0x2C = now; frame = ((accumulated / period) * direction + frame) % Last in unsigned 32-bit arithmetic,
    /// plus Last when the remainder reads negative as a signed value; accumulated %= period; mask = ~(-1 &lt;&lt; (log2Width
    /// &amp; 31)); the column frame &amp; mask and the row ((mask &lt;&lt; s) &amp; frame) &gt;&gt; s.</summary>
    internal (uint Column, uint Row) AdvanceFrame(uint now)
    {
        uint accumulated = unchecked(Accumulated + (now - Time));
        Time = now;
        Accumulated = accumulated;
        uint period = unchecked((uint)Period);
        uint step = unchecked(accumulated / period * (uint)Direction + Frame);
        uint remainder = step % Last;
        Frame = (int)remainder < 0 ? unchecked(Last + remainder) : remainder;
        Accumulated = accumulated % period;
        int shift = Log2Width & 31;
        uint mask = ~(0xFFFFFFFFu << shift);
        return (Frame & mask, ((mask << shift) & Frame) >> shift);
    }
}

/// <summary>The attr 0xE0000 mapper: the Grid constructor 00932F30 with vtable 00B10DE0 (0092F2A0 rewrites it): clone
/// 00930780 (00932FD0), Apply 00937250 (TCI 0x10000), NeedsNormals 009307B0 (true), matrix 00937900.</summary>
public sealed class EnbGridClassicEnvironmentMapperClass : EnbGridMapperClass
{
    /// <summary>vt+8 Mapper_ID 00930770 (vtable 00B10DE0): 16.</summary>
    public override int GetMapperId() => 16;

    public EnbGridClassicEnvironmentMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now) { }

    private EnbGridClassicEnvironmentMapperClass(EnbGridClassicEnvironmentMapperClass source, uint now) : base(source, now) { }

    /// <summary>00930780.</summary>
    public override EnbTextureMapperClass Clone() => new EnbGridClassicEnvironmentMapperClass(this, ConstructionTime());

    /// <summary>00937250: 009322F0's transform part, TSS 0x0B = 0x10000 (CAMERASPACENORMAL), TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x10000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    public override bool NeedsNormals() => true;

    /// <summary>00937900: GridEnvironmentMatrix.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => GridEnvironmentMatrix(this, dx8.TextureClock);

    /// <summary>00937900 / 009380A0 (asm 00937951..009379DB): the frame step, half = step * 0.5f; m0 = m5 = half, m3 =
    /// column * step + half, m7 = row * step + half, m10 = m15 = 1, the rest 0.</summary>
    internal static Matrix4x4 GridEnvironmentMatrix(EnbGridMapperClass grid, uint now)
    {
        var (column, row) = grid.AdvanceFrame(now);
        float half = grid.Step * 0.5f;
        float m7 = EnbX87.MulU32(row, grid.Step) + half;
        float m3 = EnbX87.MulU32(column, grid.Step) + half;
        return new Matrix4x4(half, 0, 0, m3, 0, half, 0, m7, 0, 0, 1f, 0, 0, 0, 0, 1f);
    }
}

/// <summary>The attr 0xF0000 mapper: the Grid constructor with vtable 00B10DBC: clone 009307F0 (00932FD0), Apply
/// 009379F0 (TCI 0x30000), NeedsNormals 00930820 (true), matrix 009380A0 (the same code as 00937900).</summary>
public sealed class EnbGridEnvironmentMapperClass : EnbGridMapperClass
{
    /// <summary>vt+8 Mapper_ID 009307E0 (vtable 00B10DBC): 17.</summary>
    public override int GetMapperId() => 17;

    public EnbGridEnvironmentMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now) { }

    private EnbGridEnvironmentMapperClass(EnbGridEnvironmentMapperClass source, uint now) : base(source, now) { }

    /// <summary>009307F0.</summary>
    public override EnbTextureMapperClass Clone() => new EnbGridEnvironmentMapperClass(this, ConstructionTime());

    /// <summary>009379F0: 009322F0's transform part, TSS 0x0B = 0x30000 (CAMERASPACEREFLECTIONVECTOR), TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x30000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    public override bool NeedsNormals() => true;

    /// <summary>009380A0.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
        => EnbGridClassicEnvironmentMapperClass.GridEnvironmentMatrix(this, dx8.TextureClock);
}

/// <summary>The Rotate mapper (attr 0x80000; ctor 00933B20, vtable 00B10F78, 0x28 bytes): the Scale base, +0x14 the angle,
/// +0x18 radians per ms, +0x1C / +0x20 the centre, +0x24 the time stamp. Clone 00933A80, IsTimeVariant 00933AF0 (true),
/// Apply 009322F0, Reset 00933C40, NeedsNormals 009305B0 (false), matrix 00933C50.</summary>
public sealed class EnbRotateMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00933A70 (vtable 00B10F78): 10.</summary>
    public override int GetMapperId() => 10;

    /// <summary>+0x14.</summary>
    public float Angle;
    /// <summary>+0x18: Speed * 0.0062831854f (00B10F9C).</summary>
    public float Speed;
    /// <summary>+0x1C.</summary>
    public float UCenter;
    /// <summary>+0x20.</summary>
    public float VCenter;
    /// <summary>+0x24.</summary>
    public uint Time;

    /// <summary>00933B20: the Scale base, angle 0, +0x24 = now, Speed (00B91180, 0.1) * 0.0062831854f, UCenter
    /// (00BBAFB0, 0), VCenter (00BBAFA8, 0).</summary>
    public EnbRotateMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        Angle = 0f;
        Time = now;
        Speed = args.GetFloat("Speed"u8, 0.1f) * 0.0062831854f;
        UCenter = args.GetFloat("UCenter"u8, 0f);
        VCenter = args.GetFloat("VCenter"u8, 0f);
    }

    private EnbRotateMapperClass(EnbRotateMapperClass source, uint now) : base(source)
    {
        Angle = 0f;
        Speed = source.Speed;
        UCenter = source.UCenter;
        VCenter = source.VCenter;
        Time = now;
    }

    /// <summary>00933A80: the stage, scales, speed and centre copied, angle 0, +0x24 = now.</summary>
    public override EnbTextureMapperClass Clone() => new EnbRotateMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00933C40: angle 0, +0x24 = now.</summary>
    public override void Reset(uint now)
    {
        Angle = 0f;
        Time = now;
    }

    /// <summary>00933C50 (asm 00933C50..00933D58): x = dt * speed + angle (dt an unsigned FILD); r = __CIfmod 00A26E5A(x,
    /// 6.2831854820251465 (double 00B10FA0)), exact; angle = (float)r, or (float)(r + 6.2831855f (00AE9B28)) when r is
    /// below 0 (or unordered); c = cos(angle), s = sin(angle), each stored as float (FCOS / FSIN); the identity with m0 =
    /// c*US, m1 = -(s*US), m2 = -(((c*uc - s*vc) - uc) * US), m4 = s*VS, m5 = c*VS, m6 = -(((s*uc + c*vc) - vc) * VS).
    /// FPREM in __CIfmod is exact, so the double remainder stands for the register; the wrap is one 24-bit FADD of it.
    /// FCOS / FSIN are not affected by precision control: Math.Cos / Math.Sin stand for the extended results.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        float x = EnbX87.MulU32(dt, Speed) + Angle;
        double r = EnbX87.CrtFmod(x, 6.2831854820251465); // 00933C7B FLD double 00B10FA0, CALL 00A26E5A
        Angle = (float)r;
        if (!(r >= 0)) Angle = EnbX87.AddToFloat(r, 6.2831855f);
        float c = (float)Math.Cos(Angle);
        float s = (float)Math.Sin(Angle);
        var m = Matrix4x4.Identity;
        float t = c * UCenter;
        t -= s * VCenter;
        t -= UCenter;
        t *= UScale;
        m.M13 = -t;
        m.M12 = -(s * UScale);
        m.M11 = c * UScale;
        t = s * UCenter;
        t += c * VCenter;
        t -= VCenter;
        t *= VScale;
        m.M23 = -t;
        m.M22 = c * VScale;
        m.M21 = s * VScale;
        return m;
    }
}

/// <summary>The Sine mapper (attr 0x90000; ctor 00933EA0, vtable 00B10FA8, 0x34 bytes): the Scale base, +0x14 UAmp, +0x18
/// UFreq, +0x1C UPhase, +0x20 VAmp, +0x24 VFreq, +0x28 VPhase, +0x2C the accumulated phase, +0x30 the time stamp. Clone
/// 00933DF0, IsTimeVariant 00933E70 (true), Apply 009322F0, Reset 00934000, NeedsNormals 009305B0 (false), matrix
/// 00934010.</summary>
public sealed class EnbSineMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00933DE0 (vtable 00B10FA8): 11.</summary>
    public override int GetMapperId() => 11;

    public float UAmp, UFreq, UPhase, VAmp, VFreq, VPhase;
    /// <summary>+0x2C.</summary>
    public float Accumulated;
    /// <summary>+0x30.</summary>
    public uint Time;

    /// <summary>00933EA0: the Scale base, +0x2C = 0, +0x30 = now, UAmp (00BBAFE0, 1), UFreq (1), UPhase (0), VAmp
    /// (00BBAFC8, 1), VFreq (1), VPhase (0).</summary>
    public EnbSineMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        Accumulated = 0f;
        Time = now;
        UAmp = args.GetFloat("UAmp"u8, 1f);
        UFreq = args.GetFloat("UFreq"u8, 1f);
        UPhase = args.GetFloat("UPhase"u8, 0f);
        VAmp = args.GetFloat("VAmp"u8, 1f);
        VFreq = args.GetFloat("VFreq"u8, 1f);
        VPhase = args.GetFloat("VPhase"u8, 0f);
    }

    private EnbSineMapperClass(EnbSineMapperClass source, uint now) : base(source)
    {
        (UAmp, UFreq, UPhase, VAmp, VFreq, VPhase) = (source.UAmp, source.UFreq, source.UPhase, source.VAmp, source.VFreq, source.VPhase);
        Accumulated = 0f;
        Time = now;
    }

    /// <summary>00933DF0: everything copied, +0x2C = 0, +0x30 = now.</summary>
    public override EnbTextureMapperClass Clone() => new EnbSineMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00934000: +0x2C = 0, +0x30 = now.</summary>
    public override void Reset(uint now)
    {
        Accumulated = 0f;
        Time = now;
    }

    /// <summary>00934010 (asm 00934010..009340C8): acc = dt * 0.0062831854f (00B0012C) + acc (dt an unsigned FILD), stored;
    /// u = sin(acc*UFreq + UPhase*pi (00AE78F8)) * UAmp, v = sin(acc*VFreq + VPhase*pi) * VAmp (FSIN on the rounded
    /// argument, then the product rounded); the identity with m0 = US, m2 = u, m5 = VS, m6 = v.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        float acc = EnbX87.MulU32(dt, 0.0062831854f) + Accumulated;
        Accumulated = acc;
        float uArg = acc * UFreq + UPhase * 3.1415927f;
        // FSIN is not affected by precision control (Math.Sin stands for it); the FMUL by the amplitude rounds once.
        float u = EnbX87.MulToFloat(Math.Sin(uArg), UAmp);
        float vArg = acc * VFreq + VPhase * 3.1415927f;
        float v = EnbX87.MulToFloat(Math.Sin(vArg), VAmp);
        var m = Matrix4x4.Identity;
        m.M13 = u;
        m.M11 = UScale;
        m.M23 = v;
        m.M22 = VScale;
        return m;
    }
}

/// <summary>The Step mapper (attr 0xA0000; ctor 00934210, vtable 00B10FCC, 0x34 bytes): the Scale base, +0x14 UStep, +0x18
/// VStep, +0x1C steps per ms, +0x20 / +0x24 the offsets, +0x28 the accumulated ms, +0x2C the time stamp, byte +0x30
/// ClampFix. Clone 00934160, IsTimeVariant 009341E0 (true), Apply 009322F0, Reset 00934360, NeedsNormals 009305B0
/// (false), matrix 00934380.</summary>
public sealed class EnbStepMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00934150 (vtable 00B10FCC): 12.</summary>
    public override int GetMapperId() => 12;

    public float UStep, VStep;
    /// <summary>+0x1C: SPS * 0.001f (00AEDC40).</summary>
    public float StepsPerMs;
    /// <summary>+0x20 / +0x24.</summary>
    public float U, V;
    /// <summary>+0x28.</summary>
    public float Accumulated;
    /// <summary>+0x2C.</summary>
    public uint Time;
    /// <summary>byte +0x30.</summary>
    public bool ClampFix;

    /// <summary>00934210: the Scale base, offsets and accumulated 0, +0x2C = now, UStep (00BBAFF4, 0), VStep (00BBAFEC, 0),
    /// SPS (00BBAFE8, 0) * 0.001f, ClampFix (009CB860, false).</summary>
    public EnbStepMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        U = V = Accumulated = 0f;
        Time = now;
        UStep = args.GetFloat("UStep"u8, 0f);
        VStep = args.GetFloat("VStep"u8, 0f);
        StepsPerMs = args.GetFloat("SPS"u8, 0f) * 0.001f;
        ClampFix = args.GetBool("ClampFix"u8, false);
    }

    private EnbStepMapperClass(EnbStepMapperClass source, uint now) : base(source)
    {
        (UStep, VStep, StepsPerMs) = (source.UStep, source.VStep, source.StepsPerMs);
        U = V = Accumulated = 0f;
        Time = now;
        ClampFix = source.ClampFix;
    }

    /// <summary>00934160: the steps, rate and ClampFix copied, offsets and accumulated 0, +0x2C = now.</summary>
    public override EnbTextureMapperClass Clone() => new EnbStepMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>00934360: +0x2C = now, offsets and accumulated 0.</summary>
    public override void Reset(uint now)
    {
        Time = now;
        U = V = Accumulated = 0f;
    }

    /// <summary>00934380 (asm 00934380..009344DA): acc = dt + acc (an unsigned FILD, rounded once), stored; n = __ftol(acc
    /// * rate) (its low 32 bits); when n != 0: u = n*UStep + u, v = n*VStep + v, acc = acc - n / rate (each integer
    /// product or quotient rounded once). Without ClampFix u - floor(u) and v - floor(v) (00A26D75); with it u clamped to [-US, US]
    /// and v to [-VS, VS] (below or unordered gives the low bound). The identity with m0 = US, m2 = u, m5 = VS, m6 = v.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        Accumulated = EnbX87.AddU32(dt, Accumulated);
        int n = unchecked((int)EnbX87.Ftol(Accumulated * StepsPerMs));
        if (n != 0)
        {
            float du = EnbX87.MulI32(n, UStep);
            float dv = EnbX87.MulI32(n, VStep);
            U = du + U;
            V = dv + V;
            Accumulated -= EnbX87.DivI32(n, StepsPerMs);
        }
        if (!ClampFix)
        {
            U -= (float)EnbX87.CrtFloor(U);
            V -= (float)EnbX87.CrtFloor(V);
        }
        else
        {
            U = Clamp(U, UScale);
            V = Clamp(V, VScale);
        }
        var m = Matrix4x4.Identity;
        m.M13 = U;
        m.M11 = UScale;
        m.M23 = V;
        m.M22 = VScale;
        return m;
    }

    private static float Clamp(float x, float scale)
    {
        float low = -scale;
        if (!(x >= low)) return low;
        return x > scale ? scale : x;
    }
}

/// <summary>The ZigZag mapper (attr 0xB0000; ctor 00934640, vtable 00B10FF0, 0x2C bytes): the Scale base, +0x14 / +0x18 the
/// per-ms rates, +0x1C the period in ms, +0x20 half of it, +0x24 the accumulated ms, +0x28 the time stamp. Clone
/// 009345A0, IsTimeVariant 00934610 (true), Apply 009322F0, Reset 009347B0, NeedsNormals 009305B0 (false), matrix
/// 009347C0.</summary>
public sealed class EnbZigZagMapperClass : EnbScaleTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 00934590 (vtable 00B10FF0): 13.</summary>
    public override int GetMapperId() => 13;

    public float UPerMs, VPerMs;
    /// <summary>+0x1C: |Period * 1000.0f| (00AE73B4).</summary>
    public float Period;
    /// <summary>+0x20: Period * 0.5f (00AE7930).</summary>
    public float Half;
    /// <summary>+0x24.</summary>
    public float Accumulated;
    /// <summary>+0x28.</summary>
    public uint Time;

    /// <summary>00934640: the Scale base, +0x24 = 0, +0x28 = now, UPerSec (0) * 0.001f, VPerSec (0) * 0.001f, Period
    /// (00BBAFFC, 0) * 1000.0f negated when below 0 (or unordered), half = period * 0.5f.</summary>
    public EnbZigZagMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage)
    {
        Accumulated = 0f;
        Time = now;
        UPerMs = args.GetFloat("UPerSec"u8, 0f) * 0.001f;
        VPerMs = args.GetFloat("VPerSec"u8, 0f) * 0.001f;
        float period = args.GetFloat("Period"u8, 0f) * 1000f;
        Period = period >= 0f ? period : -period;
        Half = Period * 0.5f;
    }

    private EnbZigZagMapperClass(EnbZigZagMapperClass source, uint now) : base(source)
    {
        (UPerMs, VPerMs, Period, Half) = (source.UPerMs, source.VPerMs, source.Period, source.Half);
        Accumulated = 0f;
        Time = now;
    }

    /// <summary>009345A0: the rates, period and half copied, +0x24 = 0, +0x28 = now.</summary>
    public override EnbTextureMapperClass Clone() => new EnbZigZagMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    /// <summary>009347B0: +0x24 = 0, +0x28 = now.</summary>
    public override void Reset(uint now)
    {
        Accumulated = 0f;
        Time = now;
    }

    /// <summary>009347C0 (asm 009347C0..009348A8): acc = dt + acc (an unsigned FILD, rounded once), stored; with a period
    /// above 0 (ordered): n = __ftol(acc / period) (low 32 bits), acc = acc - n*period (the product rounded once), stored,
    /// t = acc, or period - acc when acc is above half (ordered); u = t*UPerMs, v = t*VPerMs; otherwise u = v = 0. The
    /// identity with m0 = US, m2 = u, m5 = VS, m6 = v.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        float acc = EnbX87.AddU32(dt, Accumulated);
        Accumulated = acc;
        float u = 0f, v = 0f;
        if (Period > 0f)
        {
            int n = unchecked((int)EnbX87.Ftol(acc / Period));
            acc -= EnbX87.MulI32(n, Period);
            Accumulated = acc;
            float t = acc > Half ? Period - acc : acc;
            u = t * UPerMs;
            v = t * VPerMs;
        }
        var m = Matrix4x4.Identity;
        m.M13 = u;
        m.M11 = UScale;
        m.M23 = v;
        m.M22 = VScale;
        return m;
    }
}
