using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The 4x4 product 008DE8F0(a, b, out) (cdecl): out = a * b row-major, each element a float sum of
/// four products in the asm's order (the products themselves commute exactly).</summary>
public static class EnbMatrix4
{
    /// <summary>008DE8F0: element (r, c) = the four a[r][k] * b[k][c] summed left to right in the order of k the asm
    /// uses: row 0 c0 k 0,2,1,3; c1 2,0,1,3; c2 0,2,1,3; c3 3,1,0,2; rows 1..3 c0 1,3,2,0; c1 1,0,3,2; c2 1,3,2,0; c3
    /// 0,3,2,1. Every element stored as a float.</summary>
    public static Matrix4x4 Multiply(in Matrix4x4 a, in Matrix4x4 b)
    {
        Matrix4x4 o = default;
        o.M11 = ((a.M11 * b.M11 + a.M13 * b.M31) + a.M12 * b.M21) + a.M14 * b.M41;
        o.M12 = ((a.M13 * b.M32 + a.M11 * b.M12) + a.M12 * b.M22) + a.M14 * b.M42;
        o.M13 = ((a.M11 * b.M13 + a.M13 * b.M33) + a.M12 * b.M23) + a.M14 * b.M43;
        o.M14 = ((a.M14 * b.M44 + a.M12 * b.M24) + a.M11 * b.M14) + a.M13 * b.M34;
        o.M21 = ((a.M22 * b.M21 + a.M24 * b.M41) + a.M23 * b.M31) + a.M21 * b.M11;
        o.M22 = ((a.M22 * b.M22 + a.M21 * b.M12) + a.M24 * b.M42) + a.M23 * b.M32;
        o.M23 = ((a.M22 * b.M23 + a.M24 * b.M43) + a.M23 * b.M33) + a.M21 * b.M13;
        o.M24 = ((a.M21 * b.M14 + a.M24 * b.M44) + a.M23 * b.M34) + a.M22 * b.M24;
        o.M31 = ((a.M32 * b.M21 + a.M34 * b.M41) + a.M33 * b.M31) + a.M31 * b.M11;
        o.M32 = ((a.M32 * b.M22 + a.M31 * b.M12) + a.M34 * b.M42) + a.M33 * b.M32;
        o.M33 = ((a.M32 * b.M23 + a.M34 * b.M43) + a.M33 * b.M33) + a.M31 * b.M13;
        o.M34 = ((a.M31 * b.M14 + a.M34 * b.M44) + a.M33 * b.M34) + a.M32 * b.M24;
        o.M41 = ((a.M42 * b.M21 + a.M44 * b.M41) + a.M43 * b.M31) + a.M41 * b.M11;
        o.M42 = ((a.M42 * b.M22 + a.M41 * b.M12) + a.M44 * b.M42) + a.M43 * b.M32;
        o.M43 = ((a.M42 * b.M23 + a.M44 * b.M43) + a.M43 * b.M33) + a.M41 * b.M13;
        o.M44 = ((a.M41 * b.M14 + a.M44 * b.M44) + a.M43 * b.M34) + a.M42 * b.M24;
        return o;
    }
}

/// <summary>The 0xA8 matrix mapper that wraps another mapper (vtable 00B12ED0; constructor 009809E0(mapper, stage)): the
/// MatrixMapperClass fields of 0097F5E0 written inline over 00932150(stage), +0xA4 the wrapped mapper (a reference held).
/// Slots: vt+4 00980C40, vt+0xC 00980AB0, vt+0x14 00980E50, vt+0x20 00981030; vt+8 009306B0, vt+0x10 0045D6D0, vt+0x18
/// 0045D6F0 and vt+0x1C 009305B0 as MatrixMapperClass's. The PassEffect (006ED6C0) puts one over a vertex material's
/// stage mapper.</summary>
public sealed class EnbNestedMatrixMapperClass : EnbMatrixMapperClass
{
    /// <summary>+0xA4: the wrapped mapper (null allowed).</summary>
    public EnbTextureMapperClass? Inner;

    /// <summary>009809E0(mapper, stage) (thiscall): 00932150(stage); +0x0C / +0x10 = 0, +0x14 and +0x54 the identity,
    /// +0x94..+0x9C = 0, +0xA0 = 0.5f; +0xA4 = mapper; the vtable 00B12ED0; the mapper's reference + 1 when set.</summary>
    public EnbNestedMatrixMapperClass(EnbTextureMapperClass? mapper, uint stage) : base(stage)
    {
        Inner = mapper;
        mapper?.AddRef();
    }

    private EnbNestedMatrixMapperClass(EnbNestedMatrixMapperClass source) : base(source)
    {
        var inner = source.Inner?.Clone();
        Inner = inner;
        inner?.AddRef();
    }

    /// <summary>vt+0xC 00980AB0 (fastcall): AllocateMemory(0xA8); reference 1, the stage and +0x0C..+0xA0 copied as they
    /// are; +0xA4 = the wrapped mapper's vt+0xC (its clone; none -&gt; 0), its reference + 1 when set (the clone keeps the
    /// 1 its own constructor gave it, so it ends at 2 as in retail).</summary>
    public override EnbTextureMapperClass Clone() => new EnbNestedMatrixMapperClass(this);

    /// <summary>vt+0x14 00980E50(texCoordIndex) (fastcall, RET 4): no wrapped mapper -&gt; 0097FA50. Else n = its
    /// vt+0x20; the sixteen floats of +0x54 saved; t = {+0x54 row 0, row 1, row 3, row 3}; +0x54 = 008DE8F0(n, t);
    /// 0097FA50(texCoordIndex); +0x54 restored from the saved floats.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        if (Inner is not { } inner)
        {
            base.Apply(dx8, texCoordIndex);
            return;
        }
        var n = inner.ComputeTextureMatrix(dx8);
        var saved = ViewSpaceProjection;
        var t = RowsZeroOneThreeThree(saved);
        ViewSpaceProjection = EnbMatrix4.Multiply(n, t);
        base.Apply(dx8, texCoordIndex);
        ViewSpaceProjection = saved;
    }

    /// <summary>vt+0x20 00981030(out) (thiscall, RET 4): no wrapped mapper -&gt; the sixteen floats of +0x54; else
    /// 008DE8F0(its vt+0x20, {+0x54 row 0, row 1, row 3, row 3}).</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        if (Inner is not { } inner) return ViewSpaceProjection;
        var n = inner.ComputeTextureMatrix(dx8);
        return EnbMatrix4.Multiply(n, RowsZeroOneThreeThree(ViewSpaceProjection));
    }

    private static Matrix4x4 RowsZeroOneThreeThree(in Matrix4x4 m) => new(
        m.M11, m.M12, m.M13, m.M14,
        m.M21, m.M22, m.M23, m.M24,
        m.M41, m.M42, m.M43, m.M44,
        m.M41, m.M42, m.M43, m.M44);

    /// <summary>vt+4 00980C40: the vtable 00B12ED0; +0xA4 released when set and cleared; then the base vtable 00AE7FB0
    /// (no MatrixMapperClass body runs).</summary>
    protected override void Destruct()
    {
        if (Inner is { } inner)
        {
            inner.ReleaseRef();
            Inner = null;
        }
    }
}
