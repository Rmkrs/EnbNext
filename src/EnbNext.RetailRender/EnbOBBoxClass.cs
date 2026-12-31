using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>OBBoxClass (0x3C): +0x00..+0x20 the basis, a row-major 3x3 whose columns are the box's axes; +0x24 the
/// centre; +0x30 the extent along each axis.</summary>
public struct EnbOBBoxClass
{
    /// <summary>+0x00..+0x20, row-major.</summary>
    public float M11, M12, M13, M21, M22, M23, M31, M32, M33;
    /// <summary>+0x24.</summary>
    public Vector3 Center;
    /// <summary>+0x30.</summary>
    public Vector3 Extent;

    /// <summary>Axis j of the box: column j of the basis (+0x00 + j*4, +0x0C + j*4, +0x18 + j*4).</summary>
    public readonly Vector3 Axis(int j) => j switch
    {
        0 => new Vector3(M11, M21, M31),
        1 => new Vector3(M12, M22, M32),
        _ => new Vector3(M13, M23, M33),
    };

    /// <summary>008D7BA0: the box's extent along the world axes, row by row: (|M13 * e.z| + |M12 * e.y|) + |M11 * e.x|,
    /// the same for rows 2 and 3 (the decompiled order).</summary>
    public readonly Vector3 WorldExtent()
        => new(MathF.Abs(M13 * Extent.Z) + MathF.Abs(M12 * Extent.Y) + MathF.Abs(M11 * Extent.X),
               MathF.Abs(M23 * Extent.Z) + MathF.Abs(M22 * Extent.Y) + MathF.Abs(M21 * Extent.X),
               MathF.Abs(M33 * Extent.Z) + MathF.Abs(M32 * Extent.Y) + MathF.Abs(M31 * Extent.X));

    /// <summary>The axis-aligned box around it as the overlap slots vt+0xDC / vt+0xE0 of the meshes make it (inline in 009409B0,
    /// 00940B40, 00A099D0, 00A09B90): the same centre; per row the sum from 0 of |basis * extent| in column order.</summary>
    public readonly EnbAABoxClass ColumnBounds()
    {
        float x = MathF.Abs(M11 * Extent.X) + MathF.Abs(M12 * Extent.Y); x = x + MathF.Abs(M13 * Extent.Z);
        float y = MathF.Abs(M21 * Extent.X) + MathF.Abs(M22 * Extent.Y); y = y + MathF.Abs(M23 * Extent.Z);
        float z = MathF.Abs(M31 * Extent.X) + MathF.Abs(M32 * Extent.Y); z = z + MathF.Abs(M33 * Extent.Z);
        return new EnbAABoxClass { Center = Center, Extent = new Vector3(x, y, z) };
    }
}

/// <summary>Storage for one OBBoxClass that other objects point at by address, as the material pass +0x34 points at a
/// TexProjectClass's +0x8C box.</summary>
public sealed class EnbOBBoxSlot
{
    /// <summary>The box.</summary>
    public EnbOBBoxClass Box;
}

/// <summary>The oriented-box separating-axis test 008C43E0 over the 0x80-byte stack block that its callers build on the stack:
/// +0x00 D (B's centre minus A's), +0x0C A's three axes, +0x30 B's three axes, +0x54 the nine dots dot(A_i, B_j) at
/// 3i + j, +0x78 box A, +0x7C box B (extents at box +0x30). It returns a clean bool in AL:
/// false as soon as an axis separates, true after all fifteen.</summary>
public static class EnbOBBoxIntersection
{
    /// <summary>DAT_00B0C624 (0x322BCC76, about 1e-8): a cross axis is used only when its squared length is above it.</summary>
    public static readonly float CrossAxisEpsilon = BitConverter.Int32BitsToSingle(0x322BCC76);

    [InlineArray(9)]
    private struct Dots
    {
        private float _e0;
    }

    private struct Test
    {
        public Vector3 D;
        public Vector3 A0, A1, A2, B0, B1, B2;
        public Dots Dot;
        public Vector3 AE, BE;
    }

    /// <summary>008C5300(aab, obb): A = the AABox with identity axes, B = the OBBox's columns, D = B centre - A centre.</summary>
    public static bool Intersects(in EnbAABoxClass a, in EnbOBBoxClass b)
    {
        var s = new Test
        {
            D = new Vector3(b.Center.X - a.Center.X, b.Center.Y - a.Center.Y, b.Center.Z - a.Center.Z),
            A0 = Vector3.UnitX, A1 = Vector3.UnitY, A2 = Vector3.UnitZ,
            B0 = b.Axis(0), B1 = b.Axis(1), B2 = b.Axis(2),
            AE = a.Extent, BE = b.Extent,
        };
        return Run(ref s);
    }

    /// <summary>008C51A0(obb, aab): A = the OBBox's columns, B = the AABox with identity axes, D = B centre - A centre.</summary>
    public static bool Intersects(in EnbOBBoxClass a, in EnbAABoxClass b)
    {
        var s = new Test
        {
            D = new Vector3(b.Center.X - a.Center.X, b.Center.Y - a.Center.Y, b.Center.Z - a.Center.Z),
            A0 = a.Axis(0), A1 = a.Axis(1), A2 = a.Axis(2),
            B0 = Vector3.UnitX, B1 = Vector3.UnitY, B2 = Vector3.UnitZ,
            AE = a.Extent, BE = b.Extent,
        };
        return Run(ref s);
    }

    /// <summary>008C50D0(a, b): A = a's columns, B = b's columns, D = b centre - a centre.</summary>
    public static bool Intersects(in EnbOBBoxClass a, in EnbOBBoxClass b)
    {
        var s = new Test
        {
            D = new Vector3(b.Center.X - a.Center.X, b.Center.Y - a.Center.Y, b.Center.Z - a.Center.Z),
            A0 = a.Axis(0), A1 = a.Axis(1), A2 = a.Axis(2),
            B0 = b.Axis(0), B1 = b.Axis(1), B2 = b.Axis(2),
            AE = a.Extent, BE = b.Extent,
        };
        return Run(ref s);
    }

    /// <summary>008E1B00(obb, aab): 8 (overlapping) when 008C51A0 says they intersect, else 1 (outside); never 2.</summary>
    public static int Classify(in EnbOBBoxClass obb, in EnbAABoxClass box) => Intersects(obb, box) ? 8 : 1;

    private static float Dot3(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    // The separation rule (asm 008C4FF3..): overlapping only when d <= r and -r <= d; a NaN separates.
    private static bool Separated(float d, float r) => !(d <= r && -r <= d);

    private static Vector3 A(ref Test s, int i) => i == 0 ? s.A0 : i == 1 ? s.A1 : s.A2;
    private static Vector3 B(ref Test s, int j) => j == 0 ? s.B0 : j == 1 ? s.B1 : s.B2;
    private static float Ext(Vector3 e, int i) => i == 0 ? e.X : i == 1 ? e.Y : e.Z;

    // 008C4F60(s, i): r = A.ext[i] + ((|dot[3i] * B.ext.x| + |dot[3i+1] * B.ext.y|) + |dot[3i+2] * B.ext.z|);
    // d = (A_i.z * D.z + A_i.y * D.y) + A_i.x * D.x.
    private static bool SeparatedOnA(ref Test s, int i)
    {
        var ai = A(ref s, i);
        float r = Ext(s.AE, i) + (MathF.Abs(s.Dot[3 * i] * s.BE.X) + MathF.Abs(s.Dot[3 * i + 1] * s.BE.Y) + MathF.Abs(s.Dot[3 * i + 2] * s.BE.Z));
        float d = ai.Z * s.D.Z + ai.Y * s.D.Y + ai.X * s.D.X;
        return Separated(d, r);
    }

    // 008C5020(s, j): the same with the roles swapped (dot[j], dot[3+j], dot[6+j] against A.ext; B_j against D).
    private static bool SeparatedOnB(ref Test s, int j)
    {
        var bj = B(ref s, j);
        float r = Ext(s.BE, j) + (MathF.Abs(s.Dot[j] * s.AE.X) + MathF.Abs(s.Dot[3 + j] * s.AE.Y) + MathF.Abs(s.Dot[6 + j] * s.AE.Z));
        float d = bj.Z * s.D.Z + bj.Y * s.D.Y + bj.X * s.D.X;
        return Separated(d, r);
    }

    // One cross axis: used only when |c|^2 > DAT_00B0C624 (equal or NaN skips it); r is the four terms in order.
    private static bool SeparatedOnCross(ref Test s, float c0, float c1, float c2, float r0, float r1, float r2, float r3)
    {
        if (!(c0 * c0 + c1 * c1 + c2 * c2 > CrossAxisEpsilon)) return false;
        float r = MathF.Abs(r0) + MathF.Abs(r1) + MathF.Abs(r2) + MathF.Abs(r3);
        float d = c0 * s.D.X + c1 * s.D.Y + c2 * s.D.Z;
        return Separated(d, r);
    }

    // 008C43E0.
    private static bool Run(ref Test s)
    {
        for (int i = 0; i < 3; i++)
        {
            var ai = A(ref s, i);
            for (int j = 0; j < 3; j++) s.Dot[3 * i + j] = Dot3(ai, B(ref s, j));
            if (0f < Ext(s.AE, i) && SeparatedOnA(ref s, i)) return false;
        }
        for (int j = 0; j < 3; j++)
            if (0f < Ext(s.BE, j) && SeparatedOnB(ref s, j)) return false;

        ref var d = ref s.Dot;
        Vector3 a0 = s.A0, a1 = s.A1, a2 = s.A2, b0 = s.B0, b1 = s.B1, b2 = s.B2, ae = s.AE, be = s.BE;
        // A0 x B0 .. A2 x B2, each with the component formulas and radius terms of the decompile.
        if (SeparatedOnCross(ref s, b0.Z * a0.Y - b0.Y * a0.Z, b0.X * a0.Z - b0.Z * a0.X, b0.Y * a0.X - a0.Y * b0.X,
                be.Z * d[1], be.Y * d[2], ae.Z * d[3], ae.Y * d[6])) return false;
        if (SeparatedOnCross(ref s, a0.Y * b1.Z - b1.Y * a0.Z, a0.Z * b1.X - a0.X * b1.Z, b1.Y * a0.X - a0.Y * b1.X,
                ae.Z * d[4], ae.Y * d[7], be.Z * d[0], be.X * d[2])) return false;
        if (SeparatedOnCross(ref s, a0.Y * b2.Z - b2.Y * a0.Z, a0.Z * b2.X - a0.X * b2.Z, b2.Y * a0.X - a0.Y * b2.X,
                ae.Z * d[5], ae.Y * d[8], be.Y * d[0], be.X * d[1])) return false;
        if (SeparatedOnCross(ref s, b0.Z * a1.Y - b0.Y * a1.Z, b0.X * a1.Z - b0.Z * a1.X, a1.X * b0.Y - a1.Y * b0.X,
                ae.Z * d[0], ae.X * d[6], be.Z * d[4], be.Y * d[5])) return false;
        if (SeparatedOnCross(ref s, a1.Y * b1.Z - b1.Y * a1.Z, a1.Z * b1.X - a1.X * b1.Z, b1.Y * a1.X - a1.Y * b1.X,
                ae.Z * d[1], ae.X * d[7], be.Z * d[3], be.X * d[5])) return false;
        if (SeparatedOnCross(ref s, b2.Z * a1.Y - a1.Z * b2.Y, a1.Z * b2.X - a1.X * b2.Z, a1.X * b2.Y - b2.X * a1.Y,
                ae.Z * d[2], ae.X * d[8], be.Y * d[3], be.X * d[4])) return false;
        if (SeparatedOnCross(ref s, b0.Z * a2.Y - b0.Y * a2.Z, a2.Z * b0.X - b0.Z * a2.X, b0.Y * a2.X - a2.Y * b0.X,
                ae.Y * d[0], ae.X * d[3], be.Z * d[7], be.Y * d[8])) return false;
        if (SeparatedOnCross(ref s, b1.Z * a2.Y - b1.Y * a2.Z, b1.X * a2.Z - b1.Z * a2.X, a2.X * b1.Y - a2.Y * b1.X,
                ae.Y * d[1], ae.X * d[4], be.Z * d[6], be.X * d[8])) return false;
        if (SeparatedOnCross(ref s, a2.Y * b2.Z - b2.Y * a2.Z, a2.Z * b2.X - a2.X * b2.Z, b2.Y * a2.X - a2.Y * b2.X,
                ae.Y * d[2], ae.X * d[5], be.Y * d[6], be.X * d[7])) return false;
        return true;
    }
}
