using System.Numerics;

namespace EnbNext.RetailRender;

public static partial class EnbCollisionMath
{
    /// <summary>The globals 00BF9768..00BF9890, the context of the axis-aligned box / triangle sweep 008C9BD0, in the order of
    /// 008CCBE0's stack context (00BF9768 StartInside, 00BF976C Fraction, 00BF9770 HitAxis, 00BF9774 HitSide, 00BF9778
    /// HitSub, 00BF977C AxisId, 00BF9780 Side, 00BF9784 Sub, 00BF9788 Axis, 00BF9794 D, 00BF97A0 Move, 00BF97DC the nine
    /// cross axes, 00BF9848 the edges, 00BF986C N). One for the process, as in retail. The edge copies 00BF97AC..00BF97CC and
    /// the normal's 00BF97D0 are the projections on the three world axes; nothing else reads them.</summary>
    private static EnbOBBoxTriSweep s_aaboxTri;

    /// <summary>00B0C624 (0x322BCC76, 1e-8): the squared length a cross axis must be above.</summary>
    private static readonly float AABoxTriAxisEpsilon = BitConverter.UInt32BitsToSingle(0x322BCC76);

    /// <summary>008C9BD0(box, move, triangle, result) (cdecl): the axis-aligned box swept by its move against the
    /// still triangle (TriClass: +0 its normal, +4 / +8 / +0xC its vertices). HitAxis, HitSub, HitSide = 0, StartInside = 1,
    /// Fraction = -0.01 (0xBC23D70A); D = v0 - the centre, E0 = v1 - v0, E1 = v2 - v0, E2 = E1 - E0, N = E0 x E1. Then the
    /// axes (<see cref="AABoxTriAxes"/>), and the tail 008CB710: a fraction below 0 (or unordered) becomes 0; StartInside
    /// still set -> StartBad 1, Fraction 0, the normal the triangle's, true. A fraction above the result's (TEST AH,0x41:
    /// unordered goes on) or not below 1.0 -> false. The normal by HitAxis (jump table 008CBBC0): 0 N and 1 -HitSide * N,
    /// both scaled by 00447C40 of (z*z + y*y) + x*x unless that is 0 or unordered; 2..4 -HitSide on the world axis; 5..13
    /// -HitSide * the cross axis through 004481E0; no other value is stored. It replaces the result's when |fraction - the
    /// result's| is above 1e-4 (00AE7840), else only when the old one's (z + y) + x dot with the move is above the new one's
    /// (y + x) + z. The result's fraction = the fraction; true. No contact point is made here.</summary>
    public static bool CastAABoxTriangle(in EnbAABoxClass box, Vector3 move, Vector3 triNormal, Vector3 v0, Vector3 v1, Vector3 v2,
        ref EnbCastResultStruct result)
    {
        ref var s = ref s_aaboxTri;
        s.HitAxis = 0;
        s.HitSub = 0;
        s.HitSide = 0;
        s.StartInside = true;
        s.Fraction = BitConverter.UInt32BitsToSingle(0xBC23D70A);
        s.D = new Vector3(v0.X - box.Center.X, v0.Y - box.Center.Y, v0.Z - box.Center.Z);
        s.Move = move;
        Vector3 e0 = new(v1.X - v0.X, v1.Y - v0.Y, v1.Z - v0.Z);
        Vector3 e1 = new(v2.X - v0.X, v2.Y - v0.Y, v2.Z - v0.Z);
        s.E0 = e0;
        s.E1 = e1;
        s.E2 = new Vector3(e1.X - e0.X, e1.Y - e0.Y, e1.Z - e0.Z);
        s.N = new Vector3(e1.Z * e0.Y - e0.Z * e1.Y, e0.Z * e1.X - e1.Z * e0.X, e1.Y * e0.X - e0.Y * e1.X);
        AABoxTriAxes(ref s, box.Extent);

        if (!(s.Fraction >= Zero)) s.Fraction = Zero;
        if (s.StartInside)
        {
            result.StartBad = true;
            result.Fraction = Zero;
            result.Normal = triNormal;
            return true;
        }
        if (s.Fraction > result.Fraction) return false;
        if (s.Fraction >= One) return false;

        float f = -s.HitSide;
        var n = s.HitAxis switch
        {
            0 => ScaledByInvSqrt(s.N),
            1 => ScaledByInvSqrt(Scaled(f, s.N)),
            2 => new Vector3(f, 0f, 0f),
            3 => new Vector3(0f, f, 0f),
            4 => new Vector3(0f, 0f, f),
            _ => EnbFrustumClass.Normalize(Scaled(f, s.Cross[CrossSlot(s.HitAxis)])),
        };
        float diff = MathF.Abs(s.Fraction - result.Fraction);
        if (!(diff > OBBoxTriTieWindow))
        {
            Vector3 r = result.Normal;
            float newDot = n.Y * move.Y + n.X * move.X + n.Z * move.Z;
            float oldDot = r.Z * move.Z + r.Y * move.Y + r.X * move.X;
            if (oldDot > newDot) result.Normal = n;
        }
        else result.Normal = n;
        result.Fraction = s.Fraction;
        return true;
    }

    private static Vector3 ScaledByInvSqrt(Vector3 n)
    {
        float length2 = n.Z * n.Z + n.Y * n.Y + n.X * n.X;
        if (length2 == 0f || float.IsNaN(length2)) return n;
        float k = InvSqrt(length2);
        return new Vector3(k * n.X, n.Y * k, n.Z * k);
    }

    /// <summary>The axes of 008C9BD0 in the asm's order, up to the first whose test <see cref="AABoxTriAxisTest"/>
    /// gives true: 1 the triangle's normal, 2..4 the world axes, 5, 8, 11 / 6, 9, 12 / 7, 10, 13 the x /
    /// y / z axis across E0, E1, E2. When one of them separates at the start (StartInside clear), the move across the x, y
    /// and z axis too, under AxisId = HitAxis and Sub = HitSub.</summary>
    private static void AABoxTriAxes(ref EnbOBBoxTriSweep s, Vector3 ext)
    {
        Vector3 n = s.N, d = s.D, m = s.Move, e0 = s.E0, e1 = s.E1, e2 = s.E2;

        s.Axis = n;
        s.AxisId = 1;
        float dist = d.Z * n.Z + d.Y * n.Y + d.X * n.X;
        float travel = m.Z * n.Z + m.Y * n.Y + m.X * n.X;
        AABoxTriSide(ref s, ref dist, ref travel);
        s.Sub = 0;
        float r = MathF.Abs(n.Y) * ext.Y + MathF.Abs(n.Z) * ext.Z + MathF.Abs(n.X) * ext.X;
        if (AABoxTriAxisTest(ref s, dist, r, r + travel)) return;

        s.AxisId = 2;
        if (WorldAxisStep(ref s, Vector3.UnitX, d.X, m.X, e0.X, e1.X, ext.X)) return;
        s.AxisId = 3;
        if (WorldAxisStep(ref s, Vector3.UnitY, d.Y, m.Y, e0.Y, e1.Y, ext.Y)) return;
        s.AxisId = 4;
        if (WorldAxisStep(ref s, Vector3.UnitZ, d.Z, m.Z, e0.Z, e1.Z, ext.Z)) return;

        if (AcrossX(ref s, 5, e0, n.X, 2, ext) || AcrossX(ref s, 8, e1, -n.X, 1, ext) || AcrossX(ref s, 11, e2, -n.X, 1, ext)) return;
        if (AcrossY(ref s, 6, e0, n.Y, 2, ext) || AcrossY(ref s, 9, e1, -n.Y, 1, ext) || AcrossY(ref s, 12, e2, -n.Y, 1, ext)) return;
        if (AcrossZ(ref s, 7, e0, n.Z, 2, ext) || AcrossZ(ref s, 10, e1, -n.Z, 1, ext) || AcrossZ(ref s, 13, e2, -n.Z, 1, ext)) return;
        if (s.StartInside) return;

        // The move across the x axis: (0, -M.z, M.y).
        s.Sub = s.HitSub;
        s.AxisId = s.HitAxis;
        s.Axis = new Vector3(0f, -m.Z, m.Y);
        if (s.Axis.Y * s.Axis.Y + m.Y * m.Y > AABoxTriAxisEpsilon)
        {
            dist = d.Z * m.Y + d.Y * s.Axis.Y;
            travel = (s.Axis.Y + m.Z) * m.Y;
            AABoxTriSide(ref s, ref dist, ref travel);
            Vector3 a = s.Axis;
            r = MathF.Abs(a.Z) * ext.Z + MathF.Abs(a.Y) * ext.Y + 0f * ext.X;
            if (MoveAxisTest(ref s, dist, r, travel + r, a.Z * e0.Z + a.Y * e0.Y, a.Z * e1.Z + a.Y * e1.Y)) return;
        }

        // Across the y axis: (M.z, 0, -M.x).
        s.Axis = new Vector3(m.Z, 0f, -m.X);
        if (s.Axis.Z * s.Axis.Z + s.Axis.X * s.Axis.X > AABoxTriAxisEpsilon)
        {
            dist = s.Axis.Z * d.Z + d.X * s.Axis.X;
            travel = s.Axis.X * m.X + s.Axis.Z * m.Z;
            AABoxTriSide(ref s, ref dist, ref travel);
            Vector3 a = s.Axis;
            r = MathF.Abs(a.Z) * ext.Z + 0f * ext.Y + MathF.Abs(a.X) * ext.X;
            if (MoveAxisTest(ref s, dist, r, travel + r, a.Z * e0.Z + a.X * e0.X, a.Z * e1.Z + a.X * e1.X)) return;
        }

        // Across the z axis: (-M.y, M.x, 0); its test is inline, the same instructions as 008CBC00.
        s.Axis = new Vector3(-m.Y, m.X, 0f);
        if (s.Axis.Y * s.Axis.Y + s.Axis.X * s.Axis.X > AABoxTriAxisEpsilon)
        {
            dist = d.X * s.Axis.X + d.Y * s.Axis.Y;
            travel = s.Axis.Y * m.Y + s.Axis.X * m.X;
            AABoxTriSide(ref s, ref dist, ref travel);
            Vector3 a = s.Axis;
            r = 0f * ext.Z + MathF.Abs(a.Y) * ext.Y + MathF.Abs(a.X) * ext.X;
            MoveAxisTest(ref s, dist, r, travel + r, a.Y * e0.Y + a.X * e0.X, a.Y * e1.Y + a.X * e1.X);
        }
    }

    /// <summary>008CBC00(a, b, c) (cdecl, on the globals 00BF9768..): 008CF690 with the squared length of the axis summed (y*y
    /// + z*z) + x*x and its own copy of the tolerance (00B0C648, 0x3A83126F).</summary>
    private static bool AABoxTriAxisTest(ref EnbOBBoxTriSweep s, float a, float b, float c)
    {
        float q = a - b;
        float threshold = Zero;
        if (!(q > Zero))
        {
            Vector3 x = s.Axis;
            float len2 = x.Y * x.Y + x.Z * x.Z + x.X * x.X;
            float len = MathF.Sqrt(len2);
            threshold = len * OBBoxTriTolerance;
        }
        return TriAxisSeparates(ref s, q, threshold, b, c);
    }

    // One world axis: the sign step with the two edges' projections, then the minimum over 0 and them with its sub-case (1 v1,
    // 2 v2).
    private static bool WorldAxisStep(ref EnbOBBoxTriSweep s, Vector3 axis, float dist, float travel, float p0, float p1, float ext)
    {
        s.Axis = axis;
        AABoxTriSide(ref s, ref dist, ref travel);
        if (s.Side < 0)
        {
            p0 = -p0;
            p1 = -p1;
        }
        float reach = travel + ext;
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
        return AABoxTriAxisTest(ref s, min + dist, ext, reach);
    }

    // The sign step of every axis: a distance not at or above 0 (TEST AH,1: unordered too) negates it, the travel and the
    // axis with Side -1; else Side 1.
    private static void AABoxTriSide(ref EnbOBBoxTriSweep s, ref float dist, ref float travel)
    {
        if (!(dist >= Zero))
        {
            dist = -dist;
            travel = -travel;
            s.Axis = -s.Axis;
            s.Side = -1;
        }
        else s.Side = 1;
    }

    // The three cross axes of a world axis: (0, -e.z, e.y), (e.z, 0, -e.x), (-e.y, e.x, 0).
    private static bool AcrossX(ref EnbOBBoxTriSweep s, int id, Vector3 e, float p, int sub, Vector3 ext)
    {
        Vector3 c = new(0f, -e.Z, e.Y);
        return CrossedAxisTest(ref s, id, c, c.Y * c.Y + c.Z * c.Z, s.D.Z * c.Z + s.D.Y * c.Y, s.Move.Z * c.Z + s.Move.Y * c.Y, p, sub,
            MathF.Abs(e.Y) * ext.Z + MathF.Abs(e.Z) * ext.Y);
    }

    private static bool AcrossY(ref EnbOBBoxTriSweep s, int id, Vector3 e, float p, int sub, Vector3 ext)
    {
        Vector3 c = new(e.Z, 0f, -e.X);
        return CrossedAxisTest(ref s, id, c, c.Z * c.Z + c.X * c.X, c.Z * s.D.Z + c.X * s.D.X, c.Z * s.Move.Z + c.X * s.Move.X, p, sub,
            MathF.Abs(e.X) * ext.Z + MathF.Abs(e.Z) * ext.X);
    }

    private static bool AcrossZ(ref EnbOBBoxTriSweep s, int id, Vector3 e, float p, int sub, Vector3 ext)
    {
        Vector3 c = new(-e.Y, e.X, 0f);
        return CrossedAxisTest(ref s, id, c, c.Y * c.Y + c.X * c.X, c.X * s.D.X + s.D.Y * c.Y, c.X * s.Move.X + c.Y * s.Move.Y, p, sub,
            MathF.Abs(e.X) * ext.Y + MathF.Abs(e.Y) * ext.X);
    }

    // One cross axis: it is stored with its id first; a squared length not above 1e-8 (TEST AH,0x41) skips it (false). The
    // sign step negates p, the third vertex's projection, too; p below 0 (or unordered) is the minimum with its sub-case.
    private static bool CrossedAxisTest(ref EnbOBBoxTriSweep s, int id, Vector3 c, float length2, float dist, float travel, float p, int sub, float r)
    {
        s.Cross[CrossSlot(id)] = c;
        s.Axis = c;
        s.AxisId = id;
        if (!(length2 > AABoxTriAxisEpsilon)) return false;
        AABoxTriSide(ref s, ref dist, ref travel);
        if (s.Side < 0) p = -p;
        s.Sub = 0;
        float reach = travel + r;
        float min = Zero;
        if (!(p >= Zero))
        {
            min = p;
            s.Sub = sub;
        }
        return AABoxTriAxisTest(ref s, min + dist, r, reach);
    }

    // A move axis: the minimum over 0 and the two edges' projections, without a sub-case.
    private static bool MoveAxisTest(ref EnbOBBoxTriSweep s, float dist, float r, float reach, float p0, float p1)
    {
        float min = Zero;
        if (!(p0 >= Zero)) min = p0;
        if (!(p1 >= min)) min = p1;
        return AABoxTriAxisTest(ref s, min + dist, r, reach);
    }
}
