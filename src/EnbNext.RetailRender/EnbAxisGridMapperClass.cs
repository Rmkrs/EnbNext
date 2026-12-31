using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The attr 0x140000 mapper (ctor 0093A9C0, vtable 00B110EC, 0x34 bytes): the Grid fields through 00933840 and
/// +0x30 an axis picked by the first character of "Axis" (00B9B3FC, default "Z" 00B6E624): 'X' / 'x' 0, 'Y' / 'y' 1,
/// anything else 2. Clone 0093A900, IsTimeVariant 009305D0 (true), Apply 0093AB90, Reset 00933700, NeedsNormals 009398E0
/// (true), matrix 00939AD0: a grid cell projected along the axis from camera space.</summary>
public class EnbAxisGridMapperClass : EnbGridMapperClass
{
    /// <summary>vt+8 Mapper_ID 0093A8F0 (vtable 00B110EC): 22.</summary>
    public override int GetMapperId() => 22;

    /// <summary>+0x30: 0 X, 1 Y, 2 Z.</summary>
    public int Axis;

    /// <summary>0093A9C0: the Grid reads and 00933840, +0x30 = 2, then IniGetString("Axis", "Z", 2 bytes) and its first
    /// character.</summary>
    public EnbAxisGridMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now)
    {
        Axis = args.GetFirst("Axis"u8, (byte)'Z') switch
        {
            (byte)'X' or (byte)'x' => 0,
            (byte)'Y' or (byte)'y' => 1,
            _ => 2,
        };
    }

    /// <summary>0093A890(fps, log2Width, last, offset, axis, stage) (thiscall): reference 1, +8 = stage (1 when above 1,
    /// unsigned), +0x1C = last, +0x20 = offset, 00933840(fps, log2Width), vtable 00B110EC, +0x30 = axis.</summary>
    public EnbAxisGridMapperClass(float fps, int log2Width, uint last, uint offset, int axis, uint stage, uint now)
        : base(fps, log2Width, last, offset, stage, now) => Axis = axis;

    protected EnbAxisGridMapperClass(EnbAxisGridMapperClass source, uint now) : base(source, now) => Axis = source.Axis;

    /// <summary>0093A900: the Grid copy (accumulated 0, the frame as Reset sets it, +0x2C = now) and +0x30.</summary>
    public override EnbTextureMapperClass Clone() => new EnbAxisGridMapperClass(this, ConstructionTime());

    /// <summary>0093AB90: 009322F0's transform part, TSS 0x0B = 0x30000 (not the argument), TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x30000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    public override bool NeedsNormals() => true;

    /// <summary>00939AD0 (asm 00939AD0..00939EDC): D is the cached view 00BFFE8C as the wrapper holds it (D3D layout), or
    /// the identity when the dirty bit 0x80000 says so; the frame step of 00933740; h = step * 0.5f. Row 0 weighs D's
    /// second row by a and its first by b (X: a = h, b = 0; Y, Z: a = 0, b = h), row 1 weighs D's second row by c and its
    /// third by d (X, Y: c = 0, d = h; Z: c = h, d = 0), each sum then plus 0 twice as the x87 code adds its zero terms;
    /// m3 = h + column * step, m7 = h + row * step, row 2 D's third row (plus zeros), m11 = 0, row 3 (0, 0, 0, 1).</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        Matrix4x4 d = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        var (column, row) = AdvanceFrame(dx8.TextureClock);
        float m2 = EnbX87.MulU32(column, Step);
        float m6 = EnbX87.MulU32(row, Step);
        float h = Step * 0.5f;
        float a = Axis == 0 ? h : 0f, b = Axis == 0 ? 0f : h;
        float c = Axis == 2 ? h : 0f, e = Axis == 2 ? 0f : h;
        var m = new Matrix4x4();
        m.M11 = d.M21 * a + d.M11 * b + 0f + 0f;
        m.M12 = d.M12 * b + d.M22 * a + 0f + 0f;
        m.M13 = d.M13 * b + d.M23 * a + 0f + 0f;
        m.M14 = h + m2;
        m.M21 = d.M21 * c + d.M31 * e + 0f + 0f;
        m.M22 = d.M22 * c + d.M32 * e + 0f + 0f;
        m.M23 = d.M23 * c + d.M33 * e + 0f + 0f;
        m.M24 = h + m6;
        m.M31 = 0f + 0f + d.M31;
        m.M32 = d.M32 + 0f + 0f;
        m.M33 = d.M33 + 0f + 0f;
        m.M34 = 0f;
        m.M41 = 0f + 0f + 0f;
        m.M42 = 0f + 0f + 0f;
        m.M43 = 0f + 0f + 0f;
        m.M44 = 1f;
        return m;
    }
}

/// <summary>The attr 0x130000 mapper (ctor 0093A010: the same reads as 0093A9C0, vtable 00B110C8): clone 00939F50, Apply
/// 0093A1E0 (TCI 0x10000), the rest as 0x140000 (00933700, 009398E0, 00939AD0).</summary>
public sealed class EnbAxisGridClassicMapperClass : EnbAxisGridMapperClass
{
    /// <summary>vt+8 Mapper_ID 00939F40 (vtable 00B110C8): 21.</summary>
    public override int GetMapperId() => 21;

    public EnbAxisGridClassicMapperClass(EnbMapperArgs args, uint stage, uint now) : base(args, stage, now) { }

    /// <summary>00939EE0(fps, log2Width, last, offset, axis, stage) (thiscall): 0093A890's body with the vtable
    /// 00B110C8.</summary>
    public EnbAxisGridClassicMapperClass(float fps, int log2Width, uint last, uint offset, int axis, uint stage, uint now)
        : base(fps, log2Width, last, offset, axis, stage, now) { }

    private EnbAxisGridClassicMapperClass(EnbAxisGridClassicMapperClass source, uint now) : base(source, now) { }

    /// <summary>00939F50.</summary>
    public override EnbTextureMapperClass Clone() => new EnbAxisGridClassicMapperClass(this, ConstructionTime());

    /// <summary>0093A1E0: 009322F0's transform part, TSS 0x0B = 0x10000 (CAMERASPACENORMAL), TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x10000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }
}
