using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The attr 0xC0000 / 0xD0000 mappers: ctor 00936070 (0x10 bytes; +0x0C the axis from the first character of
/// "Axis" (00B9B3FC, default "Z" 00B6E624): 'X' / 'x' 0, 'Y' / 'y' 1, else 2), whose vtable 0092F2A0 replaces by 00B10E04
/// (0xC0000) or 00B10E28 (0xD0000). IsTimeVariant 00404FED (false), Reset 00412CF6 (nothing), NeedsNormals 00930650
/// (true), matrix 00936160: a half-bias projection along the axis, turned into camera space by the cached view.</summary>
public abstract class EnbAxisProjectionMapperClass : EnbTextureMapperClass
{
    /// <summary>+0x0C: 0 X, 1 Y, 2 Z.</summary>
    public int Axis;

    /// <summary>00936070: the base (stage clamped), +0x0C = 2, then IniGetString("Axis", "Z", 2 bytes) and its first
    /// character.</summary>
    protected EnbAxisProjectionMapperClass(EnbMapperArgs args, uint stage) : base(stage)
    {
        Axis = args.GetFirst("Axis"u8, (byte)'Z') switch
        {
            (byte)'X' or (byte)'x' => 0,
            (byte)'Y' or (byte)'y' => 1,
            _ => 2,
        };
    }

    /// <summary>00930670 / 00930710: the stage and +0x0C copied.</summary>
    protected EnbAxisProjectionMapperClass(EnbAxisProjectionMapperClass source) : base(source) => Axis = source.Axis;

    public override bool NeedsNormals() => true;

    /// <summary>00936160 (asm 00936160..009364DE): T starts as the identity with, by axis, row 0 = (0, 0.5, 0, 0.5) for X
    /// and (0.5, 0, 0, 0.5) otherwise, row 1 = (0, 0, 0.5, 0.5) for X and Y and (0, 0.5, 0, 0.5) for Z; D is the cached
    /// view 00BFFE8C as the wrapper holds it, or the identity when the dirty bit 0x80000 says so. Each of T's rows is
    /// replaced by its first three elements times D's first three rows, summed in the order the x87 code adds them and
    /// then plus 0; the fourth column stays.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        var t = Matrix4x4.Identity;
        t.M11 = Axis == 0 ? 0f : 0.5f;
        t.M12 = Axis == 0 ? 0.5f : 0f;
        t.M14 = 0.5f;
        t.M22 = Axis == 2 ? 0.5f : 0f;
        t.M23 = Axis == 2 ? 0f : 0.5f;
        t.M24 = 0.5f;
        Matrix4x4 d = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        var m = t;
        m.M11 = d.M21 * t.M12 + d.M31 * t.M13 + d.M11 * t.M11 + 0f;
        m.M12 = d.M22 * t.M12 + d.M32 * t.M13 + d.M12 * t.M11 + 0f;
        m.M13 = d.M23 * t.M12 + d.M33 * t.M13 + d.M13 * t.M11 + 0f;
        m.M21 = d.M31 * t.M23 + d.M21 * t.M22 + d.M11 * t.M21 + 0f;
        m.M22 = d.M12 * t.M21 + d.M22 * t.M22 + d.M32 * t.M23 + 0f;
        m.M23 = d.M13 * t.M21 + d.M23 * t.M22 + d.M33 * t.M23 + 0f;
        m.M31 = d.M11 * t.M31 + d.M21 * t.M32 + d.M31 * t.M33 + 0f;
        m.M32 = d.M12 * t.M31 + d.M32 * t.M33 + d.M22 * t.M32 + 0f;
        m.M33 = d.M13 * t.M31 + d.M33 * t.M33 + d.M23 * t.M32 + 0f;
        m.M41 = d.M21 * t.M42 + d.M31 * t.M43 + d.M11 * t.M41 + 0f;
        m.M42 = d.M12 * t.M41 + d.M22 * t.M42 + d.M32 * t.M43 + 0f;
        m.M43 = d.M13 * t.M41 + d.M23 * t.M42 + d.M33 * t.M43 + 0f;
        return m;
    }

    /// <summary>009364F0 / 00936BA0: 009322F0's transform part, TSS 0x0B = the coordinate source, TSS 0x18 = 2.</summary>
    protected void ApplyWithSource(EnbDX8Wrapper dx8, uint source)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, source);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }
}

/// <summary>The attr 0xC0000 mapper: 00936070 with vtable 00B10E04: clone 00930670, Apply 009364F0 (TCI 0x10000).</summary>
public sealed class EnbAxisClassicEnvironmentMapperClass : EnbAxisProjectionMapperClass
{
    /// <summary>vt+8 Mapper_ID 00930660 (vtable 00B10E04): 14.</summary>
    public override int GetMapperId() => 14;

    public EnbAxisClassicEnvironmentMapperClass(EnbMapperArgs args, uint stage) : base(args, stage) { }

    private EnbAxisClassicEnvironmentMapperClass(EnbAxisClassicEnvironmentMapperClass source) : base(source) { }

    /// <summary>00930670.</summary>
    public override EnbTextureMapperClass Clone() => new EnbAxisClassicEnvironmentMapperClass(this);

    /// <summary>009364F0.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex) => ApplyWithSource(dx8, 0x10000);
}

/// <summary>The attr 0xD0000 mapper: 00936070 with vtable 00B10E28: clone 00930710, Apply 00936BA0 (TCI 0x30000).</summary>
public sealed class EnbAxisEnvironmentMapperClass : EnbAxisProjectionMapperClass
{
    /// <summary>vt+8 Mapper_ID 00930700 (vtable 00B10E28): 15.</summary>
    public override int GetMapperId() => 15;

    public EnbAxisEnvironmentMapperClass(EnbMapperArgs args, uint stage) : base(args, stage) { }

    private EnbAxisEnvironmentMapperClass(EnbAxisEnvironmentMapperClass source) : base(source) { }

    /// <summary>00930710.</summary>
    public override EnbTextureMapperClass Clone() => new EnbAxisEnvironmentMapperClass(this);

    /// <summary>00936BA0.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex) => ApplyWithSource(dx8, 0x30000);
}

/// <summary>The attr 0x110000 mapper (ctor 009357A0, vtable 00B11014, 0x1C bytes): +0x0C the time stamp, +0x10 VPerSec,
/// +0x14 the running v (VStart at first), byte +0x18 UseReflect. Clone 00935700, IsTimeVariant 00935760 (true), Apply
/// 00935880, Reset 00935FD0, NeedsNormals 00935770 (true), matrix 00935FE0.</summary>
public sealed class EnbScrollingEnvironmentMapperClass : EnbTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 009356F0 (vtable 00B11014): 19.</summary>
    public override int GetMapperId() => 19;

    /// <summary>+0x0C.</summary>
    public uint Time;
    /// <summary>+0x10: units per second, read as written.</summary>
    public float VPerSec;
    /// <summary>+0x14.</summary>
    public float V;
    /// <summary>byte +0x18.</summary>
    public bool UseReflect;

    /// <summary>009357A0: the base (stage clamped), +0x0C = now, VPerSec (00BBAF84, 0), VStart (00BBB010, 0) into +0x14,
    /// UseReflect (00BBB004, 009CB860, false).</summary>
    public EnbScrollingEnvironmentMapperClass(EnbMapperArgs args, uint stage, uint now) : base(stage)
    {
        Time = now;
        VPerSec = args.GetFloat("VPerSec"u8, 0f);
        V = args.GetFloat("VStart"u8, 0f);
        UseReflect = args.GetBool("UseReflect"u8, false);
    }

    private EnbScrollingEnvironmentMapperClass(EnbScrollingEnvironmentMapperClass source, uint now) : base(source)
    {
        Time = now;
        VPerSec = source.VPerSec;
        V = source.V;
        UseReflect = source.UseReflect;
    }

    /// <summary>00935700: the stage, VPerSec, the running v and UseReflect copied, +0x0C = now.</summary>
    public override EnbTextureMapperClass Clone() => new EnbScrollingEnvironmentMapperClass(this, ConstructionTime());

    public override bool IsTimeVariant() => true;

    public override bool NeedsNormals() => true;

    /// <summary>00935FD0: +0x14 = 0, +0x0C = now.</summary>
    public override void Reset(uint now)
    {
        V = 0f;
        Time = now;
    }

    /// <summary>00935880: 009322F0's transform part, TSS 0x0B = 0x30000 with UseReflect, else 0x10000; TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, UseReflect ? 0x30000u : 0x10000u);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    /// <summary>00935FE0 (asm 00935FE0..00936069): v = dt * 0.001f (00AE7E14) * VPerSec + v (dt an unsigned FILD, each
    /// step rounded), stored; v = v - floor(v) (00A26D75), stored; the matrix is 0 but for m2 = m3 = 0.5, m7 = v, m10 =
    /// m15 = 1.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - Time);
        Time = now;
        V = EnbX87.MulU32(dt, 0.001f) * VPerSec + V;
        V -= (float)EnbX87.CrtFloor(V);
        var m = new Matrix4x4();
        m.M13 = 0.5f;
        m.M14 = 0.5f;
        m.M24 = V;
        m.M33 = 1f;
        m.M44 = 1f;
        return m;
    }
}

/// <summary>The attr 0x120000 mapper (ctor 00939200, vtable 00B11080, 0x44 bytes): the LinearOffset fields, +0x34 the
/// bump time stamp, +0x38 the bump angle, +0x3C BumpRotation * 6.2831855f (00AE9B28), +0x40 BumpScale. Clone 00939110,
/// IsTimeVariant 009305C0, Apply 00939300, Reset 00932CC0, NeedsNormals 009305B0 (false), matrix 00932CE0.</summary>
public sealed class EnbBumpEnvironmentMapperClass : EnbLinearOffsetMapperClass
{
    /// <summary>vt+8 Mapper_ID 00939100 (vtable 00B11080): 20.</summary>
    public override int GetMapperId() => 20;

    /// <summary>+0x34.</summary>
    public uint BumpTime;
    /// <summary>+0x38.</summary>
    public float BumpAngle;
    /// <summary>+0x3C: radians per second.</summary>
    public float BumpRotation;
    /// <summary>+0x40.</summary>
    public float BumpScale;

    /// <summary>00939200: the LinearOffset ctor 00932B40, +0x34 = now, +0x38 = 0, BumpRotation (00BBB024, 0) *
    /// 6.2831855f, BumpScale (00BBB018, 1).</summary>
    public EnbBumpEnvironmentMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now)
    {
        BumpTime = now;
        BumpAngle = 0f;
        BumpRotation = args.GetFloat("BumpRotation"u8, 0f) * 6.2831855f;
        BumpScale = args.GetFloat("BumpScale"u8, 1f);
    }

    private EnbBumpEnvironmentMapperClass(EnbBumpEnvironmentMapperClass source, uint now) : base(source, now)
    {
        BumpTime = now;
        BumpAngle = 0f;
        BumpRotation = source.BumpRotation;
        BumpScale = source.BumpScale;
    }

    /// <summary>00939110: the LinearOffset copy (running offsets back to the configured ones, time now), +0x34 = now,
    /// +0x38 = 0, rotation and scale copied.</summary>
    public override EnbTextureMapperClass Clone() => new EnbBumpEnvironmentMapperClass(this, ConstructionTime());

    /// <summary>00939300 (asm 00939300..0093968F): the matrix set through 00511E00 (stage + 0x10), TSS 0x0B = the argument
    /// and TSS 0x18 = 2 through 009217E0; then x = dt * rotation * 0.001f + angle (dt an unsigned FILD, each step rounded),
    /// r = fmod(x, 6.2831854820251465) (00A26E5A, exact), angle = (float)r; c = table(((r + 1.5707964f (00AEC884)) *
    /// 162.97466f (00B0C654))) * scale, s = table((r * 162.97466f)) * scale, r still exact in the register for both;
    /// BUMPENVMAT00 (7) = c, 01 (8) = -s, 10 (9) = s, 11 (10) = c through the stage cache, compared as bits.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, (uint)texCoordIndex);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
        uint now = dx8.TextureClock;
        uint dt = unchecked(now - BumpTime);
        BumpTime = now;
        float x = EnbX87.MulU32(dt, BumpRotation) * 0.001f + BumpAngle;
        double r = EnbX87.CrtFmod(x, 6.2831854820251465);
        BumpAngle = (float)r;
        float cosArgument = EnbX87.AddToFloat(r, 1.5707964f) * 162.97466f;
        float c = EnbFastSineTable.Lookup(cosArgument) * BumpScale;
        float s = EnbFastSineTable.Lookup(EnbX87.MulToFloat(r, 162.97466f)) * BumpScale;
        dx8.SetStageStateCached((int)Stage, 7, BitConverter.SingleToUInt32Bits(c));
        dx8.SetStageStateCached((int)Stage, 8, BitConverter.SingleToUInt32Bits(-s));
        dx8.SetStageStateCached((int)Stage, 9, BitConverter.SingleToUInt32Bits(s));
        dx8.SetStageStateCached((int)Stage, 10, BitConverter.SingleToUInt32Bits(c));
    }
}
