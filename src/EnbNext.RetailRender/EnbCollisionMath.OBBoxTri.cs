using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>The twelve projections at +0x44 of the sweep's context.</summary>
[InlineArray(12)]
public struct EnbSweepDots
{
    private float _e0;
}

/// <summary>The nine cross axes at +0x74 of the sweep's context.</summary>
[InlineArray(9)]
public struct EnbSweepCrossAxes
{
    private Vector3 _e0;
}

/// <summary>The 0x150-byte stack context of the oriented box / triangle sweep 008CCBE0 (its local_150), laid out as
/// 008CF4D0 / 008CF690 / 008CF760 read it: byte +0x00 StartInside (1 until an axis can separate), +0x04 Fraction
/// (-1.0 after setup), +0x08 HitAxis, +0x0C HitSub, +0x10 HitSide (the axis, sub-case and side kept by 008CF690 when a
/// larger fraction is found), +0x14 Side, +0x18 AxisId, +0x1C Sub (those of the axis under test), +0x20 Axis (the
/// signed axis under test), +0x2C D = v0 - box centre, +0x38 Move = box move - triangle move, +0x44..+0x70 the twelve
/// projections (Dots[k] at +0x44 + 4k: k 0 / 1 = A0.E0 / A0.E1, 3 / 4 the same for A1, 6 / 7 for A2, 9..11 = A0..A2 . N),
/// +0x74 the nine cross axes, +0xE0 the box axes A0 / A1 / A2 (basis columns), +0x104 the edges E0 = v1 - v0,
/// E1 = v2 - v0, E2 = E1 - E0, +0x128 the triangle normal N, +0x134 the contact scratch of 008CF760; +0x140 the box,
/// +0x144 the triangle (+4 / +8 / +0xC its vertices), +0x148 the box move, +0x14C the triangle move. A value on the
/// cast's stack as in retail, passed by ref.</summary>
public struct EnbOBBoxTriSweep
{
    public bool StartInside;
    public float Fraction;
    public int HitAxis;
    public int HitSub;
    public int HitSide;
    public int Side;
    public int AxisId;
    public int Sub;
    public Vector3 Axis;
    public Vector3 D;
    public Vector3 Move;
    public EnbSweepDots Dots;
    public EnbSweepCrossAxes Cross;
    public Vector3 A0, A1, A2;
    public Vector3 E0, E1, E2;
    public Vector3 N;
    public Vector3 Contact;
    public EnbOBBoxClass Box;
    public Vector3 V0, V1, V2;
    public Vector3 BoxMove;
    public Vector3 TriMove;
    /// <summary>The triangle's normal (its +0, read by the tail of 008CCBE0 and the normal axis's hit).</summary>
    public Vector3 TriNormal;
}

public static partial class EnbCollisionMath
{
    /// <summary>00B0C64C (0x3A83126F, 0.001): 008CF690's tolerance per unit of axis length.</summary>
    private static readonly float OBBoxTriTolerance = BitConverter.Int32BitsToSingle(0x3A83126F);

    /// <summary>The context 008CCBE0 fills before 008CF4D0: box +0x140, triangle +0x144, box move +0x148, triangle move
    /// +0x14C; then 008CF4D0 runs.</summary>
    public static EnbOBBoxTriSweep OBBoxTriSweepBegin(in EnbOBBoxClass box, Vector3 boxMove, Vector3 v0, Vector3 v1,
        Vector3 v2, Vector3 triMove)
    {
        var s = new EnbOBBoxTriSweep { Box = box, V0 = v0, V1 = v1, V2 = v2, BoxMove = boxMove, TriMove = triMove };
        OBBoxTriSweepSetup(ref s);
        return s;
    }

    /// <summary>008CF4D0 (__fastcall, the context in ECX): +8 / +0xC / +0x10 = 0, +0 = 1, +4 = -1.0; D = v0 -
    /// centre, Move = box move - triangle move, E0 = v1 - v0, E1 = v2 - v0, E2 = E1 - E0 (each a float subtraction,
    /// stored); the box axes are the basis columns (+0 / +0xC / +0x18, then +4.. +8..); N = (E1.z*E0.y - E0.z*E1.y,
    /// E0.z*E1.x - E0.x*E1.z, E0.x*E1.y - E1.x*E0.y).</summary>
    public static void OBBoxTriSweepSetup(ref EnbOBBoxTriSweep s)
    {
        s.HitAxis = 0;
        s.HitSub = 0;
        s.HitSide = 0;
        s.StartInside = true;
        s.Fraction = BitConverter.UInt32BitsToSingle(0xBF800000);
        Vector3 c = s.Box.Center;
        s.D = new Vector3(s.V0.X - c.X, s.V0.Y - c.Y, s.V0.Z - c.Z);
        s.Move = new Vector3(s.BoxMove.X - s.TriMove.X, s.BoxMove.Y - s.TriMove.Y, s.BoxMove.Z - s.TriMove.Z);
        Vector3 e0 = new(s.V1.X - s.V0.X, s.V1.Y - s.V0.Y, s.V1.Z - s.V0.Z);
        Vector3 e1 = new(s.V2.X - s.V0.X, s.V2.Y - s.V0.Y, s.V2.Z - s.V0.Z);
        s.E0 = e0;
        s.E1 = e1;
        s.E2 = new Vector3(e1.X - e0.X, e1.Y - e0.Y, e1.Z - e0.Z);
        EnbOBBoxClass b = s.Box;
        s.A0 = new Vector3(b.M11, b.M21, b.M31);
        s.A1 = new Vector3(b.M12, b.M22, b.M32);
        s.A2 = new Vector3(b.M13, b.M23, b.M33);
        s.N = new Vector3(e1.Z * e0.Y - e0.Z * e1.Y, e0.Z * e1.X - e0.X * e1.Z, e0.X * e1.Y - e1.X * e0.Y);
    }

    /// <summary>008CF690(context, a, b, c) (cdecl; asm 008CF690..008CF75B): q = a - b (stored); the threshold is 0.0
    /// when q is above 0 (TEST AH,0x41), else sqrt((x*x + y*y) + z*z of the axis under test, stored) * 0.001 (00B0C64C);
    /// -threshold not below q (FCOMP, TEST AH,1: unordered goes on) -> false, nothing written. Else StartInside = 0;
    /// e = c - b; e not above 0 (or unordered) -> Fraction = 1.0, HitAxis = AxisId, true; t = q / e; t not below 1.0
    /// -> the same, true; t above Fraction (TEST AH,0x41: equal or unordered keeps it) -> Fraction = t, HitAxis =
    /// AxisId, HitSide = Side, HitSub = Sub; false.</summary>
    public static bool OBBoxTriAxisTest(ref EnbOBBoxTriSweep s, float a, float b, float c)
    {
        float q = a - b;
        float threshold = Zero;
        if (!(q > Zero))
        {
            Vector3 x = s.Axis;
            float len2 = x.X * x.X + x.Y * x.Y + x.Z * x.Z;
            float len = MathF.Sqrt(len2);
            threshold = len * OBBoxTriTolerance;
        }
        return TriAxisSeparates(ref s, q, threshold, b, c);
    }

    // The part 008CF690 and 008CBC00 share after the threshold.
    private static bool TriAxisSeparates(ref EnbOBBoxTriSweep s, float q, float threshold, float b, float c)
    {
        if (-threshold >= q) return false;
        s.StartInside = false;
        float e = c - b;
        if (!(e > Zero))
        {
            s.Fraction = One;
            s.HitAxis = s.AxisId;
            return true;
        }
        float t = q / e;
        if (t >= One)
        {
            s.Fraction = One;
            s.HitAxis = s.AxisId;
            return true;
        }
        if (t > s.Fraction)
        {
            s.Fraction = t;
            s.HitAxis = s.AxisId;
            s.HitSide = s.Side;
            s.HitSub = s.Sub;
        }
        return false;
    }

    /// <summary>008CCBE0 part 1 (raw 008CCC47..008CD3F5): the triangle normal and the three box axes, in the
    /// asm's order; true as soon as 008CF690 returns true (the jump to LAB_008CEF8B). Axis 1: Axis = N, AxisId 1, the
    /// projections Dots[9] = (A0.x*N.x + A0.z*N.z) + A0.y*N.y, Dots[10] / [11] = (A.z*N.z + A.y*N.y) + A.x*N.x, d =
    /// (D.z*N.z + D.y*N.y) + D.x*N.x, m = (M.z*N.z + M.y*N.y) + M.x*N.x; d not at or above 0 (TEST AH,1, unordered too)
    /// negates d, m and the axis with Side -1, else Side 1; Sub 0; r = (|Dots[11]|*ext.z + |Dots[10]|*ext.y) +
    /// |Dots[9]|*ext.x (stored); 008CF690(d, r, r + m). Axes 2..4 (A0, A1, A2 with ext.x / .y / .z): the two vertex
    /// projections p0 / p1 stored un-negated in Dots, d and m; the same sign step negating p0 / p1 too; Sub 0, min 0,
    /// p0 below 0 (or unordered) -> min p0, Sub 1; p1 below min (or unordered) -> min p1, Sub 2; 008CF690(min + d, ext,
    /// m + ext).</summary>
    public static bool OBBoxTriNormalAndBoxAxes(ref EnbOBBoxTriSweep s)
    {
        Vector3 n = s.N, dv = s.D, mv = s.Move, a0 = s.A0, a1 = s.A1, a2 = s.A2, e0 = s.E0, e1 = s.E1;
        Vector3 ext = s.Box.Extent;

        // Axis 1: the triangle normal.
        s.Axis = n;
        s.AxisId = 1;
        s.Dots[9] = a0.X * n.X + a0.Z * n.Z + a0.Y * n.Y;
        s.Dots[10] = a1.Z * n.Z + a1.Y * n.Y + a1.X * n.X;
        s.Dots[11] = a2.Z * n.Z + a2.Y * n.Y + a2.X * n.X;
        float d = dv.Z * n.Z + dv.Y * n.Y + dv.X * n.X;
        float m = mv.Z * n.Z + mv.Y * n.Y + mv.X * n.X;
        if (!(d >= Zero))
        {
            d = -d;
            m = -m;
            s.Axis = new Vector3(-n.X, -n.Y, -n.Z);
            s.Side = -1;
        }
        else
        {
            s.Side = 1;
        }
        s.Sub = 0;
        float r = MathF.Abs(s.Dots[11]) * ext.Z + MathF.Abs(s.Dots[10]) * ext.Y + MathF.Abs(s.Dots[9]) * ext.X;
        float rm = r + m;
        if (OBBoxTriAxisTest(ref s, d, r, rm)) return true;

        // Axis 2: A0.
        s.Axis = a0;
        s.AxisId = 2;
        float p0 = s.Dots[0] = e0.X * a0.X + e0.Z * a0.Z + e0.Y * a0.Y;
        float p1 = s.Dots[1] = a0.X * e1.X + e1.Z * a0.Z + e1.Y * a0.Y;
        d = dv.Z * a0.Z + dv.Y * a0.Y + dv.X * a0.X;
        m = mv.Z * a0.Z + mv.Y * a0.Y + a0.X * mv.X;
        if (BoxAxisStep(ref s, a0, d, m, p0, p1, ext.X)) return true;

        // Axis 3: A1.
        s.Axis = a1;
        s.AxisId = 3;
        p0 = s.Dots[3] = a1.Z * e0.Z + a1.Y * e0.Y + a1.X * e0.X;
        p1 = s.Dots[4] = a1.X * e1.X + e1.Y * a1.Y + e1.Z * a1.Z;
        d = dv.X * a1.X + dv.Y * a1.Y + dv.Z * a1.Z;
        m = a1.Z * mv.Z + a1.Y * mv.Y + a1.X * mv.X;
        if (BoxAxisStep(ref s, a1, d, m, p0, p1, ext.Y)) return true;

        // Axis 4: A2.
        s.Axis = a2;
        s.AxisId = 4;
        p0 = s.Dots[6] = a2.Z * e0.Z + a2.Y * e0.Y + a2.X * e0.X;
        p1 = s.Dots[7] = a2.X * e1.X + e1.Y * a2.Y + e1.Z * a2.Z;
        d = dv.X * a2.X + dv.Y * a2.Y + dv.Z * a2.Z;
        m = a2.Z * mv.Z + a2.Y * mv.Y + a2.X * mv.X;
        return BoxAxisStep(ref s, a2, d, m, p0, p1, ext.Z);
    }

    // One box axis of 008CCBE0 (008CCE74.., 008CD04B.., 008CD226..): the sign step, then c = m + ext (FADD, stored),
    // the min over 0, p0, p1 with its Sub, and 008CF690(min + d, ext, c).
    private static bool BoxAxisStep(ref EnbOBBoxTriSweep s, Vector3 axis, float d, float m, float p0, float p1, float ext)
    {
        if (!(d >= Zero))
        {
            d = -d;
            m = -m;
            p0 = -p0;
            p1 = -p1;
            s.Axis = new Vector3(-axis.X, -axis.Y, -axis.Z);
            s.Side = -1;
        }
        else
        {
            s.Side = 1;
        }
        float c = m + ext;
        s.Sub = 0;
        float min = Zero;
        if (!(p0 >= Zero))
        {
            min = p0;
            s.Sub = 1;
        }
        if (!(p1 >= min))
        {
            min = p1;
            s.Sub = 2;
        }
        float a = min + d;
        return OBBoxTriAxisTest(ref s, a, ext, c);
    }

    /// <summary>008CCBE0 part 2 (raw 008CD3F7..008CEF8B): the nine edge-cross axes in the asm's order (ids 5,
    /// 8, 11 = A0 x E0 / E1 / E2, 6, 9, 12 = A1 x .. 7, 10, 13 = A2 x .. each C stored in Cross[] and as the axis with
    /// its id before the length test; 11 first stores Dots[5] = (A1.z*E2.z + A1.x*E2.x) + A1.y*E2.y and Dots[8] =
    /// (A2.x*E2.x + A2.y*E2.y) + A2.z*E2.z, 12 Dots[2] = (A0.y*E2.y + A0.z*E2.z) + A0.x*E2.x); then, when StartInside
    /// is still set, the jump to LAB_008CEF8B; else the three move axes M x A0 / A1 / A2 under AxisId = HitAxis, Sub =
    /// HitSub. True as soon as 008CF690 returns true or StartInside ends the search (both reach LAB_008CEF8B, as the
    /// fall-through does).</summary>
    public static bool OBBoxTriEdgeAndMoveAxes(ref EnbOBBoxTriSweep s)
    {
        Vector3 a0 = s.A0, a1 = s.A1, a2 = s.A2, e0 = s.E0, e1 = s.E1, e2 = s.E2, dv = s.D, mv = s.Move;
        Vector3 ext = s.Box.Extent;
        ref EnbSweepDots k = ref s.Dots;
        Vector3 c;

        // 5: A0 x E0.
        c = CrossAxisBegin(ref s, 5, 0, new Vector3(e0.Z * a0.Y - e0.Y * a0.Z, a0.Z * e0.X - e0.Z * a0.X,
            e0.Y * a0.X - a0.Y * e0.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[3]) * ext.Z + MathF.Abs(k[6]) * ext.Y, k[9], 2))
            return true;

        // 8: A0 x E1.
        c = CrossAxisBegin(ref s, 8, 1, new Vector3(e1.Z * a0.Y - e1.Y * a0.Z, a0.Z * e1.X - e1.Z * a0.X,
            e1.Y * a0.X - a0.Y * e1.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.X * c.X + dv.Z * c.Z + dv.Y * c.Y,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[4]) * ext.Z + MathF.Abs(k[7]) * ext.Y, -k[9], 1))
            return true;

        // 11: A0 x E2.
        c = CrossAxisBegin(ref s, 11, 2, new Vector3(a0.Y * e2.Z - a0.Z * e2.Y, a0.Z * e2.X - a0.X * e2.Z,
            a0.X * e2.Y - a0.Y * e2.X));
        k[5] = a1.Z * e2.Z + a1.X * e2.X + a1.Y * e2.Y;
        k[8] = a2.X * e2.X + a2.Y * e2.Y + a2.Z * e2.Z;
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[8]) * ext.Y + MathF.Abs(k[5]) * ext.Z, -k[9], 1))
            return true;

        // 6: A1 x E0.
        c = CrossAxisBegin(ref s, 6, 3, new Vector3(a1.Y * e0.Z - a1.Z * e0.Y, a1.Z * e0.X - a1.X * e0.Z,
            a1.X * e0.Y - a1.Y * e0.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[6]) * ext.X + MathF.Abs(k[0]) * ext.Z, k[10], 2))
            return true;

        // 9: A1 x E1.
        c = CrossAxisBegin(ref s, 9, 4, new Vector3(e1.Z * a1.Y - e1.Y * a1.Z, a1.Z * e1.X - e1.Z * a1.X,
            e1.Y * a1.X - a1.Y * e1.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[1]) * ext.Z + MathF.Abs(k[7]) * ext.X, -k[10], 1))
            return true;

        // 12: A1 x E2.
        c = CrossAxisBegin(ref s, 12, 5, new Vector3(a1.Y * e2.Z - a1.Z * e2.Y, a1.Z * e2.X - a1.X * e2.Z,
            a1.X * e2.Y - a1.Y * e2.X));
        k[2] = a0.Y * e2.Y + a0.Z * e2.Z + a0.X * e2.X;
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X,
            mv.Z * c.Z + mv.Y * c.Y + c.X * mv.X, MathF.Abs(k[2]) * ext.Z + MathF.Abs(k[8]) * ext.X, -k[10], 1))
            return true;

        // 7: A2 x E0 (its squared length summed (x*x + z*z) + y*y).
        c = CrossAxisBegin(ref s, 7, 6, new Vector3(a2.Y * e0.Z - a2.Z * e0.Y, a2.Z * e0.X - a2.X * e0.Z,
            a2.X * e0.Y - a2.Y * e0.X));
        if (CrossAxisStep(ref s, c, c.X * c.X + c.Z * c.Z + c.Y * c.Y, c.Y * dv.Y + c.Z * dv.Z + dv.X * c.X,
            c.Z * mv.Z + c.Y * mv.Y + c.X * mv.X, MathF.Abs(k[0]) * ext.Y + MathF.Abs(k[3]) * ext.X, k[11], 2))
            return true;

        // 10: A2 x E1.
        c = CrossAxisBegin(ref s, 10, 7, new Vector3(e1.Z * a2.Y - e1.Y * a2.Z, a2.Z * e1.X - e1.Z * a2.X,
            e1.Y * a2.X - a2.Y * e1.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, c.Y * dv.Y + c.X * dv.X + c.Z * dv.Z,
            c.Z * mv.Z + c.Y * mv.Y + c.X * mv.X, MathF.Abs(k[1]) * ext.Y + MathF.Abs(k[4]) * ext.X, -k[11], 1))
            return true;

        // 13: A2 x E2.
        c = CrossAxisBegin(ref s, 13, 8, new Vector3(a2.Y * e2.Z - a2.Z * e2.Y, a2.Z * e2.X - a2.X * e2.Z,
            a2.X * e2.Y - a2.Y * e2.X));
        if (CrossAxisStep(ref s, c, c.Z * c.Z + c.Y * c.Y + c.X * c.X, c.Y * dv.Y + c.X * dv.X + c.Z * dv.Z,
            c.Z * mv.Z + c.Y * mv.Y + c.X * mv.X, MathF.Abs(k[2]) * ext.Y + MathF.Abs(k[5]) * ext.X, -k[11], 1))
            return true;

        // 008CE80A: still inside -> LAB_008CEF8B; else the move axes under the kept axis and sub.
        if (s.StartInside) return true;
        s.Sub = s.HitSub;
        s.AxisId = s.HitAxis;
        if (MoveAxisStep(ref s, new Vector3(mv.Y * a0.Z - mv.Z * a0.Y, mv.Z * a0.X - a0.Z * mv.X,
            a0.Y * mv.X - mv.Y * a0.X))) return true;
        if (MoveAxisStep(ref s, new Vector3(a1.Z * mv.Y - a1.Y * mv.Z, a1.X * mv.Z - a1.Z * mv.X,
            a1.Y * mv.X - a1.X * mv.Y))) return true;
        MoveAxisStep(ref s, new Vector3(a2.Z * mv.Y - a2.Y * mv.Z, a2.X * mv.Z - a2.Z * mv.X,
            a2.Y * mv.X - a2.X * mv.Y));
        return true;
    }

    // A cross axis's id, Cross[slot] and the axis under test, stored before its length test.
    private static Vector3 CrossAxisBegin(ref EnbOBBoxTriSweep s, int id, int slot, Vector3 c)
    {
        s.AxisId = id;
        s.Cross[slot] = c;
        s.Axis = c;
        return c;
    }

    // One edge-cross axis after its C (008CD4C3.. per axis): the squared length not above 00B0C624 (TEST AH,0x41, so
    // equal or unordered) skips it; d not at or above 0 negates d, m, p and the axis (Side -1, else 1); c = m + r;
    // Sub 0, min 0, p below 0 (or unordered) -> min p with the axis's Sub (2 when p is the third vertex's projection,
    // else 1); 008CF690(min + d, r, c).
    private static bool CrossAxisStep(ref EnbOBBoxTriSweep s, Vector3 c, float len2, float d, float m, float r, float p,
        int sub)
    {
        if (!(len2 > EnbOBBoxIntersection.CrossAxisEpsilon)) return false;
        if (!(d >= Zero))
        {
            d = -d;
            m = -m;
            p = -p;
            s.Axis = new Vector3(-c.X, -c.Y, -c.Z);
            s.Side = -1;
        }
        else
        {
            s.Side = 1;
        }
        float cc = m + r;
        s.Sub = 0;
        float min = Zero;
        if (!(p >= Zero))
        {
            min = p;
            s.Sub = sub;
        }
        float a = min + d;
        return OBBoxTriAxisTest(ref s, a, r, cc);
    }

    // One move axis (008CE816.., 008CEAA1.., 008CED1A..): C stored as the axis; the squared length (x*x + z*z) + y*y
    // not above 00B0C624 skips it; d = (D.z*C.z + D.y*C.y) + D.x*C.x, m = (C.z*M.z + C.y*M.y) + C.x*M.x, both negated
    // with the axis (Side -1) when d is not at or above 0; r = (|A2.C|*ext.z + |A1.C|*ext.y) + |A0.C|*ext.x from the
    // signed axis (A0.C = (A0.x*C.x + C.z*A0.z) + C.y*A0.y, A1 / A2 . C = (A.z*C.z + A.y*C.y) + A.x*C.x); c = m + r;
    // min over 0, p0 = (E0.x*C.x + C.z*E0.z) + C.y*E0.y, p1 = (E1.z*C.z + E1.y*C.y) + C.x*E1.x (below or unordered
    // replaces, Sub unchanged); 008CF690(d + min, r, c).
    private static bool MoveAxisStep(ref EnbOBBoxTriSweep s, Vector3 c)
    {
        s.Axis = c;
        float len2 = c.X * c.X + c.Z * c.Z + c.Y * c.Y;
        if (!(len2 > EnbOBBoxIntersection.CrossAxisEpsilon)) return false;
        Vector3 dv = s.D, mv = s.Move;
        float d = dv.Z * c.Z + dv.Y * c.Y + dv.X * c.X;
        float m = c.Z * mv.Z + c.Y * mv.Y + c.X * mv.X;
        if (!(d >= Zero))
        {
            d = -d;
            m = -m;
            c = new Vector3(-c.X, -c.Y, -c.Z);
            s.Axis = c;
            s.Side = -1;
        }
        else
        {
            s.Side = 1;
        }
        Vector3 a0 = s.A0, a1 = s.A1, a2 = s.A2, e0 = s.E0, e1 = s.E1, ext = s.Box.Extent;
        float p0a = a0.X * c.X + c.Z * a0.Z + c.Y * a0.Y;
        float p1a = a1.Z * c.Z + a1.Y * c.Y + a1.X * c.X;
        float p2a = a2.Z * c.Z + a2.Y * c.Y + a2.X * c.X;
        float r = MathF.Abs(p2a) * ext.Z + MathF.Abs(p1a) * ext.Y + MathF.Abs(p0a) * ext.X;
        float cc = m + r;
        float min = Zero;
        float p0 = e0.X * c.X + c.Z * e0.Z + c.Y * e0.Y;
        if (!(p0 >= Zero)) min = p0;
        float p1 = e1.Z * c.Z + e1.Y * c.Y + c.X * e1.X;
        if (!(p1 >= min)) min = p1;
        float a = d + min;
        return OBBoxTriAxisTest(ref s, a, r, cc);
    }

    /// <summary>00AE7840 (0x38D1B717, 1e-4): the fraction tie window of the tail of 008CCBE0.</summary>
    private static readonly float OBBoxTriTieWindow = BitConverter.Int32BitsToSingle(0x38D1B717);

    /// <summary>008CCBE0(box, move, triangle, triangle move, result): the oriented box swept by its move against the
    /// triangle (TriClass: +0 its normal, +4 / +8 / +0xC its vertices) swept by its own move. The context is set up
    /// (008CF4D0), axes 1..4 (<see cref="OBBoxTriNormalAndBoxAxes"/>) and, unless one ended the search, the cross and
    /// move axes (<see cref="OBBoxTriEdgeAndMoveAxes"/>), then the tail LAB_008CEF8B (<see cref="OBBoxTriFinish"/>).
    /// </summary>
    public static bool CastOBBoxTriangle(in EnbOBBoxClass box, Vector3 boxMove, Vector3 triNormal, Vector3 v0,
        Vector3 v1, Vector3 v2, Vector3 triMove, ref EnbCastResultStruct result)
    {
        var s = OBBoxTriSweepBegin(box, boxMove, v0, v1, v2, triMove);
        s.TriNormal = triNormal;
        if (!OBBoxTriNormalAndBoxAxes(ref s)) OBBoxTriEdgeAndMoveAxes(ref s);
        return OBBoxTriFinish(ref s, ref result);
    }

    /// <summary>The tail LAB_008CEF8B of 008CCBE0 (raw 008CEF8B..008CF490): HitAxis 0 sets StartInside; StartInside ->
    /// StartBad 1, Fraction 0, the normal = the triangle's normal, true. Else the context's fraction below 0 (or
    /// unordered) becomes 0, one not below 1.0 is false; above the result's Fraction (TEST AH,0x41: equal or unordered
    /// goes on) false. The normal by HitAxis (jump table 008CF494): the float of -HitSide times the triangle normal (1),
    /// A0 / A1 / A2 (2..4), or the cross axis (5..13: Cross[0, 3, 6, 1, 4, 7, 2, 5, 8]) normalised by 004481E0; it
    /// replaces the result's normal when |fraction - Fraction| (stored, abs) is above 1e-4 (00AE7840), else (equal or
    /// unordered) only when the old normal's (R.z*M.z + R.y*M.y) + M.x*R.x is above the new one's (n.z*M.z + n.y*M.y)
    /// + n.x*M.x (FCOMPP, TEST AH,0x41), M the box move. Fraction = the fraction; the contact 008CF760 when
    /// ComputeContactPoint; true.</summary>
    public static bool OBBoxTriFinish(ref EnbOBBoxTriSweep s, ref EnbCastResultStruct result)
    {
        if (s.HitAxis == 0) s.StartInside = true;
        if (s.StartInside)
        {
            result.StartBad = true;
            result.Fraction = Zero;
            result.Normal = s.TriNormal;
            return true;
        }
        if (!(s.Fraction >= Zero)) s.Fraction = Zero;
        else if (!(s.Fraction < One)) return false;
        if (s.Fraction > result.Fraction) return false;

        float f = -s.HitSide;
        Vector3 n;
        switch (s.HitAxis)
        {
            case 1: n = Scaled(f, s.TriNormal); break;
            case 2: n = Scaled(f, s.A0); break;
            case 3: n = Scaled(f, s.A1); break;
            case 4: n = Scaled(f, s.A2); break;
            case >= 5 and <= 13:
                n = EnbFrustumClass.Normalize(Scaled(f, s.Cross[CrossSlot(s.HitAxis)]));
                break;
            default:
                // The table's default writes no normal and the code after the switch runs: the stack normal holds 0
                // (nothing in the call wrote it).
                n = Vector3.Zero;
                break;
        }

        float diff = MathF.Abs(s.Fraction - result.Fraction);
        bool replace;
        if (diff > OBBoxTriTieWindow)
        {
            replace = true;
        }
        else
        {
            Vector3 m = s.BoxMove, r = result.Normal;
            float newDot = n.Z * m.Z + n.Y * m.Y + n.X * m.X;
            float oldDot = r.Z * m.Z + r.Y * m.Y + m.X * r.X;
            replace = oldDot > newDot;
        }
        if (replace) result.Normal = n;
        result.Fraction = s.Fraction;
        if (result.ComputeContactPoint) OBBoxTriContact(ref s, ref result);
        return true;
    }

    // f * v per component (FILD of -side, FMUL).
    private static Vector3 Scaled(float f, Vector3 v) => new(f * v.X, f * v.Y, f * v.Z);

    // Cross[] slot of a cross axis id: 5, 8, 11 -> 0, 1, 2; 6, 9, 12 -> 3, 4, 5; 7, 10, 13 -> 6, 7, 8.
    private static int CrossSlot(int id) => 3 * ((id - 5) % 3) + (id - 5) / 3;

    // 008D02A0 and its inline copies: v above 0 -> side, below 0 or unordered -> -side, else 0 (FILD).
    private static float SideSign(float v, int side) => v > Zero ? side : !(v >= Zero) ? -side : Zero;

    /// <summary>008CF760(context, result) (008D02A0 / 008D02E0 / 008D0510 in): HitAxis above 4 first stores the
    /// triangle-to-box offset +0x134 = (Fraction*T + v0) - (Fraction*B + centre) per component. 0 -> nothing; 2..4 the
    /// vertex by HitSub (0 v0, 1 v1, else v2) + Fraction*T, done. 1: the box point o[i] = sign(Dots[9 + i]) * ext[i];
    /// 5..13 (box axis i, edge j = (id - 5) % 3, (id - 5) / 3; 5, 8, 11, 6 inline, 9 / 12 008D02E0, 7 / 10 / 13
    /// 008D0510): the two other components from the signs of the stored projections, then o[i] from the
    /// edge-against-edge solve over dotN(C) = (N.z*C.z + N.y*C.y) + N.x*C.x (0 when |den| is not above 0). Then each
    /// component clamped to +/-ext (above -> ext; below -ext or unordered -> -ext), the point ((o.z*A2 + o.y*A1) +
    /// o.x*A0) + centre per component, + Fraction*B.</summary>
    public static void OBBoxTriContact(ref EnbOBBoxTriSweep s, ref EnbCastResultStruct result)
    {
        float fr = result.Fraction;
        Vector3 c = s.Box.Center, bm = s.BoxMove, tm = s.TriMove;
        if (s.HitAxis >= 5)
        {
            float px = fr * bm.X + c.X;
            float py = fr * bm.Y + c.Y;
            float tx = fr * tm.X + s.V0.X;
            float ty = fr * tm.Y + s.V0.Y;
            float tz = fr * tm.Z + s.V0.Z;
            float dy = ty - py;
            float dz = tz - (fr * bm.Z + c.Z);
            s.Contact = new Vector3(tx - px, dy, dz);
        }
        Vector3 ext = s.Box.Extent;
        Span<float> o = stackalloc float[3];
        switch (s.HitAxis)
        {
            case 0:
                return;
            case 1:
                o[0] = SideSign(s.Dots[9], s.HitSide) * ext.X;
                o[1] = SideSign(s.Dots[10], s.HitSide) * ext.Y;
                o[2] = SideSign(s.Dots[11], s.HitSide) * ext.Z;
                break;
            case 2:
            case 3:
            case 4:
            {
                Vector3 v = s.HitSub == 0 ? s.V0 : s.HitSub == 1 ? s.V1 : s.V2;
                result.ContactPoint = new Vector3(fr * tm.X + v.X, fr * tm.Y + v.Y, fr * tm.Z + v.Z);
                return;
            }
            case >= 5 and <= 13:
                EdgeContact(ref s, o, (s.HitAxis - 5) % 3, (s.HitAxis - 5) / 3);
                break;
            default:
                break; // no case: o stays 0 and the code after the switch runs
        }

        float ex = ext.X, ey = ext.Y, ez = ext.Z;
        float ox = o[0] > ex ? ex : !(o[0] >= -ex) ? -ex : o[0];
        float oy = o[1] > ey ? ey : !(o[1] >= -ey) ? -ey : o[1];
        float oz = o[2] > ez ? ez : !(o[2] >= -ez) ? -ez : o[2];
        Vector3 a0 = s.A0, a1 = s.A1, a2 = s.A2;
        float cx = oz * a2.X + oy * a1.X + ox * a0.X + c.X;
        float cy = oz * a2.Y + oy * a1.Y + ox * a0.Y + c.Y;
        float cz = oz * a2.Z + oy * a1.Z + ox * a0.Z + c.Z;
        result.ContactPoint = new Vector3(fr * bm.X + cx, fr * bm.Y + cy, fr * bm.Z + cz);
    }

    // The edge-against-edge solve of 008CF760 cases 5..13 (box axis i, triangle edge j).
    private static void EdgeContact(ref EnbOBBoxTriSweep s, Span<float> o, int i, int j)
    {
        Vector3 ext = s.Box.Extent;
        int side = s.HitSide;
        ref EnbSweepDots k = ref s.Dots;
        int a, b;
        if (i == 0)
        {
            o[1] = -(SideSign(k[6 + j], side) * ext.Y);
            o[2] = SideSign(k[3 + j], side) * ext.Z;
            a = 1;
            b = 2;
        }
        else if (i == 1)
        {
            o[0] = SideSign(k[6 + j], side) * ext.X;
            o[2] = -(SideSign(k[j], side) * ext.Z);
            a = 0;
            b = 2;
        }
        else
        {
            o[0] = -(SideSign(k[3 + j], side) * ext.X);
            o[1] = SideSign(k[j], side) * ext.Y;
            a = 0;
            b = 1;
        }
        float scale = s.HitSub == 0 ? Zero : One;
        Vector3 n = s.N;
        float den = DotN(n, s.Cross[3 * i + j]);
        if (!(MathF.Abs(den) > Zero))
        {
            o[i] = 0f;
            return;
        }
        Vector3 e = j == 0 ? s.E0 : j == 1 ? s.E1 : s.E2;
        Vector3 p = s.Contact;
        float t = (e.Y * p.X - p.Y * e.X) * n.Z + (e.X * p.Z - p.X * e.Z) * n.Y + (p.Y * e.Z - e.Y * p.Z) * n.X;
        float n2k = (n.X * n.X + n.Y * n.Y + n.Z * n.Z) * scale;
        t = j == 0 ? t - n2k : n2k + t;
        t = t - DotN(n, s.Cross[3 * a + j]) * o[a];
        o[i] = (t - DotN(n, s.Cross[3 * b + j]) * o[b]) / den;
    }

    // (N.z*C.z + N.y*C.y) + N.x*C.x: every normal dot of 008CF760 / 008D02E0 / 008D0510.
    private static float DotN(Vector3 n, Vector3 c) => n.Z * c.Z + n.Y * c.Y + n.X * c.X;
}
