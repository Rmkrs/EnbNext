using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>LineSegClass (0x34): P0 +0x00, P1 +0x0C, the delta P1 - P0 +0x18, the unit direction +0x24, the length +0x30.</summary>
public struct EnbLineSegClass
{
    public Vector3 P0;
    public Vector3 P1;
    public Vector3 Delta;
    public Vector3 Direction;
    public float Length;
}

/// <summary>CastResultStruct (0x28): byte +0x00 StartBad, +0x04 Fraction, +0x08 Normal, +0x14 SurfaceType, byte +0x18
/// ComputeContactPoint, +0x1C ContactPoint.</summary>
public struct EnbCastResultStruct
{
    public bool StartBad;
    public float Fraction;
    public Vector3 Normal;
    public int SurfaceType;
    public bool ComputeContactPoint;
    public Vector3 ContactPoint;
}

/// <summary>The CollisionMath line / sphere cast.</summary>
public static partial class EnbCollisionMath
{
    private static readonly float One = BitConverter.UInt32BitsToSingle(0x3F800000); // 00AE7240

    /// <summary>008C9370(ray, sphere, result), in its asm's float order: d = centre - P0; t = (dz*Dz + dy*Dy) + dx*Dx;
    /// disc = r*r - (((dz*dz + dy*dy) + dx*dx) - t*t); disc &lt; 0 or unordered -> false. s = FSQRT(disc) stored as
    /// float; f = (t - s) / length; f &lt; 0 (or unordered) -> f = (s + t) / length, which again &lt; 0 (or unordered) ->
    /// false. Not f &lt; Fraction (FCOM / TEST AH,0x01: unordered passes) -> false. Fraction = f; with k = t - s (both
    /// branches): the hit h = k * Dir + P0 per axis, Normal = (h - centre) * (1.0 / r) (1/r rounded first); with
    /// ComputeContactPoint the point = Fraction * Delta + P0. True.</summary>
    public static bool CastLineSphere(in EnbLineSegClass ray, in EnbSphereClass sphere, ref EnbCastResultStruct result)
    {
        float dx = sphere.Center.X - ray.P0.X;
        float dy = sphere.Center.Y - ray.P0.Y;
        float dz = sphere.Center.Z - ray.P0.Z;
        float t = dz * ray.Direction.Z + dy * ray.Direction.Y;
        t = t + dx * ray.Direction.X;
        float r = sphere.Radius;
        float rr = r * r;
        float l = dz * dz + dy * dy;
        l = l + dx * dx;
        float disc = rr - (l - t * t);
        if (!(disc >= 0f)) return false;
        float s = (float)Math.Sqrt(disc);
        float k = t - s;
        float f = k / ray.Length;
        if (!(f >= 0f))
        {
            f = (s + t) / ray.Length;
            if (!(f >= 0f)) return false;
        }
        if (f >= result.Fraction) return false;
        result.Fraction = f;
        float kx = k * ray.Direction.X;
        float ky = k * ray.Direction.Y;
        float kz = k * ray.Direction.Z;
        float hx = kx + ray.P0.X;
        float hy = ky + ray.P0.Y;
        float hz = kz + ray.P0.Z;
        float nx = hx - sphere.Center.X;
        float ny = hy - sphere.Center.Y;
        float nz = hz - sphere.Center.Z;
        float inverse = One / r;
        result.Normal = new Vector3(nx * inverse, ny * inverse, nz * inverse);
        if (result.ComputeContactPoint)
        {
            float frac = result.Fraction;
            float px = frac * ray.Delta.X;
            float py = frac * ray.Delta.Y;
            float pz = frac * ray.Delta.Z;
            result.ContactPoint = new Vector3(px + ray.P0.X, py + ray.P0.Y, pz + ray.P0.Z);
        }
        return true;
    }

    private static readonly float Zero = BitConverter.UInt32BitsToSingle(0x00000000); // 00AE7244

    /// <summary>008C91E0(ray, triangle, result) (cdecl), in its asm's x87 order (008C91E0..008C936F). The triangle is
    /// TriClass {N*, V0*, V1*, V2*}; N is copied first. d = (V0.y*N.y + V0.z*N.z) + N.x*V0.x; den = (N.z*Delta.z +
    /// N.y*Delta.y) + N.x*Delta.x (the LineSeg's +0x18): equal to 0.0f (or unordered: FCOM, TEST AH,0x40) -> false.
    /// t = -(((N.z*P0.z + N.y*P0.y) + N.x*P0.x) - d) / den, stored as float; t &lt; 0 (or unordered) -> false; t &gt; 1.0f
    /// (TEST AH,0x41) -> false. The point (t*Delta.x + P0.x, t*Delta.y + P0.y, t*Delta.z + P0.z) through
    /// <see cref="PointInTriangle"/> (008E1730); outside -> false. t not below Fraction (FCOMP, TEST AH,0x01; an
    /// unordered Fraction passes) -> false. Fraction = t, Normal = N; with ComputeContactPoint the contact is
    /// Fraction * Delta + P0 per axis. True. The surface type is the caller's.</summary>
    public static bool CastTriangle(in EnbLineSegClass ray, Vector3 n, Vector3 v0, Vector3 v1, Vector3 v2, ref EnbCastResultStruct result)
    {
        float d = v0.Y * n.Y + v0.Z * n.Z;
        d = d + n.X * v0.X;
        float den = n.Z * ray.Delta.Z + n.Y * ray.Delta.Y;
        den = den + n.X * ray.Delta.X;
        if (den == Zero || float.IsNaN(den)) return false;
        float num = n.Z * ray.P0.Z + n.Y * ray.P0.Y;
        num = num + n.X * ray.P0.X;
        float t = -(num - d) / den;
        if (!(t >= Zero)) return false;
        if (t > One) return false;
        float px = t * ray.Delta.X + ray.P0.X;
        float py = t * ray.Delta.Y + ray.P0.Y;
        float pz = t * ray.Delta.Z + ray.P0.Z;
        if (!PointInTriangle(n, v0, v1, v2, new Vector3(px, py, pz))) return false;
        if (t >= result.Fraction) return false;
        result.Fraction = t;
        result.Normal = n;
        if (result.ComputeContactPoint)
        {
            float f = result.Fraction;
            float cx = f * ray.Delta.X + ray.P0.X;
            float cy = f * ray.Delta.Y + ray.P0.Y;
            float cz = f * ray.Delta.Z + ray.P0.Z;
            result.ContactPoint = new Vector3(cx, cy, cz);
        }
        return true;
    }

    /// <summary>The axis tables of 0092B390 / 009B3A20 for the six rays d = 0..5 (00B10C98 = 00B10D38: the ray's axis;
    /// 00B10CB0 = 00B10D50 and 00B10CC8 = 00B10D68: the two other axes; 00B10CE0 = 00B10D80: the sign index into
    /// 00B10D30 {-1.0f, 1.0f}), client.exe values.</summary>
    public static readonly int[] RayAxis = [0, 0, 1, 1, 2, 2], RayU = [1, 1, 2, 2, 0, 0], RayV = [2, 2, 0, 0, 1, 1], RaySign = [1, 0, 1, 0, 1, 0];
    /// <summary>00B10D30: -1.0f, 1.0f.</summary>
    public static readonly float[] RaySignValue = [BitConverter.UInt32BitsToSingle(0xBF800000), BitConverter.UInt32BitsToSingle(0x3F800000)];

    internal static float Component(Vector3 v, int i) => i switch { 0 => v.X, 1 => v.Y, _ => v.Z };
    internal static float Component(Vector4 v, int i) => i switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };

    /// <summary>0092B5E0(a, b, c, point, u, v, &amp;flags) (cdecl): the point in the triangle on the axes
    /// u / v. e1 = b - a, e2 = c - b, e3 = a - c (stored floats); det = (c.u - a.u) * e1.v - (c.v - a.v) * e1.u. det not
    /// 0.0f (TEST AH,0x40; unordered counts as 0): s = 1.0f when det is above 0 (TEST AH,0x41), else -1.0f (00AE784C);
    /// per edge k (from a, b, c) d = e.v * (p.u - start.u) - (p.v - start.v) * e.u, stored as a float; d * s below 0
    /// (TEST AH,0x01, unordered included) -> false; then any d equal to 0.0f sets flags bit 1, and true. det 0: A = e1.v
    /// * e1.v + e1.u * e1.u, B = the same of e2; A above B -> edge 1 (from a) with A as its length, else edge 3 (from c)
    /// with B as its length (the code compares B with itself where e3's length belongs, so edge 2 is never chosen); a
    /// length of 0.0f (or unordered): y * y + x * x of the point from the start equal to 0.0f (or unordered) sets bit 1
    /// and gives true, else false; otherwise the cross e.v * x - y * e.u must be 0.0f (or unordered), then y * y + x * x
    /// and (y - e.v)^2 + (x - e.u)^2 both not above the length (TEST AH,0x41) set bit 1 and give true; else false.</summary>
    public static bool AxisPointInTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 p, int u, int v, ref byte flags)
    {
        float au = Component(a, u), av = Component(a, v), bu = Component(b, u), bv = Component(b, v);
        float cu = Component(c, u), cv = Component(c, v), pu = Component(p, u), pv = Component(p, v);
        float e1u = bu - au, e1v = bv - av, e2u = cu - bu, e2v = cv - bv, e3u = au - cu, e3v = av - cv;
        float det = (cu - au) * e1v - (cv - av) * e1u;
        if (!(det == 0f || float.IsNaN(det)))
        {
            float s = det > 0f ? One : BitConverter.UInt32BitsToSingle(0xBF800000); // 00AE7240 / 00AE784C
            float d1 = e1v * (pu - au) - (pv - av) * e1u;
            float t = d1 * s;
            if (t < 0f || float.IsNaN(t)) return false;
            float d2 = e2v * (pu - bu) - (pv - bv) * e2u;
            t = d2 * s;
            if (t < 0f || float.IsNaN(t)) return false;
            float d3 = e3v * (pu - cu) - (pv - cv) * e3u;
            t = d3 * s;
            if (t < 0f || float.IsNaN(t)) return false;
            if (d1 == 0f || d2 == 0f || d3 == 0f) flags |= 1;
            return true;
        }
        float lenA = e1v * e1v + e1u * e1u;
        float lenB = e2v * e2v + e2u * e2u;
        float eu, ev, x, y, len;
        if (lenA > lenB)
        {
            eu = e1u; ev = e1v; x = pu - au; y = pv - av; len = lenA;
        }
        else
        {
            eu = e3u; ev = e3v; x = pu - cu; y = pv - cv; len = lenB;
        }
        if (len == 0f || float.IsNaN(len))
        {
            float r = y * y + x * x;
            if (!(r == 0f || float.IsNaN(r))) return false;
            flags |= 1;
            return true;
        }
        float cross = ev * x - y * eu;
        if (!(cross == 0f || float.IsNaN(cross))) return false;
        float x2 = x - eu, y2 = y - ev;
        float r0 = y * y + x * x;
        if (r0 > len) return false;
        float r1 = y2 * y2 + x2 * x2;
        if (r1 > len) return false;
        flags |= 1;
        return true;
    }

    /// <summary>The plane step 0092B390 and 009B3F90 share after 0092B5E0 gave true (local: its flags): s = (((N.z * p.z +
    /// p.y * N.y) + N.x * p.x) + D) * 00B10D30[sign] * N[axis]; below 0.0f (TEST AH,0x01, unordered included) -> a
    /// crossing, flags |= local bit 1; equal to 0.0f: N[axis] not 0.0f -> a crossing, flags |= (local bit 1) | 2, else
    /// 008E1730 (<see cref="PointInTriangle"/>) on {N, V0, V1, V2} sets flags bit 2 when inside (no crossing); above 0.0f
    /// -> none. Returns the crossing (0 / 1).</summary>
    public static int AxisPlaneCrossing(Vector4 plane, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 p, int axis, int sign, byte local, ref byte flags)
    {
        float s = plane.Z * p.Z + p.Y * plane.Y;
        s = s + plane.X * p.X;
        s = s + plane.W;
        s = s * RaySignValue[sign];
        float na = Component(plane, axis);
        s = s * na;
        if (s < 0f || float.IsNaN(s))
        {
            flags |= (byte)(local & 1);
            return 1;
        }
        if (s != 0f) return 0;
        if (na != 0f)
        {
            flags |= (byte)((local & 1) | 2);
            return 1;
        }
        if (PointInTriangle(new Vector3(plane.X, plane.Y, plane.Z), v0, v1, v2, p)) flags |= 2;
        return 0;
    }

    /// <summary>008E1730(point) on TriClass {N*, V0*, V1*, V2*} (asm 008E1730..008E1874): the major axis of |N| (y only
    /// when |N.y| &gt; |N.x|, z only when |N.z| &gt; the larger; FCOMP with TEST AH,0x41) drops out: x -> (i, j) = (1, 2),
    /// y -> (0, 2), z -> (0, 1). Per edge k = 0..2 from V[k] to V[(k + 1) % 3]: e = Vb - Va, p = point - Va, the flag is
    /// (p[j]*e[i] - p[i]*e[j]) not below 0.0f (TEST AH,0x01: unordered gives 0). Inside when the three flags agree.</summary>
    public static bool PointInTriangle(Vector3 n, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 point)
    {
        float ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
        int axis = 0;
        float max = ax;
        if (ay > max) { max = ay; axis = 1; }
        if (az > max) axis = 2;
        int i = axis == 0 ? 1 : 0;
        int j = axis == 2 ? 1 : 2;
        Span<Vector3> v = [v0, v1, v2];
        Span<bool> flags = stackalloc bool[3];
        for (int k = 0; k < 3; k++)
        {
            var a = v[k];
            var b = v[(k + 1) % 3];
            float ei = b[i] - a[i];
            float ej = b[j] - a[j];
            float pi = point[i] - a[i];
            float pj = point[j] - a[j];
            float cross = pj * ei - pi * ej;
            flags[k] = cross >= Zero;
        }
        return flags[0] == flags[1] && flags[1] == flags[2];
    }

    /// <summary>008E2450(box, ray) (cdecl; box = centre +0, extent +0xC), in its asm's order (008E2450..008E2825).
    /// Each end point inside (|P - c| not above the extent on every axis, FCOMP with TEST AH,0x41) counts one: two -> 2,
    /// one -> 8. Then per axis with d = P0 - c (x, y, z) and the LineSeg's Delta: d &gt; 0 -> m = Delta below 0 ? Delta :
    /// 0.0f, d above e - m -> 1; else m = Delta above 0 ? Delta : 0.0f, m + e below -d (or unordered) -> 1. Then the three cross axes
    /// with the unit direction D: |D.y*e.z| + |-D.z*e.y| below (or unordered with) |D.y*d.z + -D.z*d.y| -> 1; |-D.x*e.z| + |D.z*e.x| below
    /// |-D.x*d.z + D.z*d.x| -> 1; |D.x*e.y| + |-D.y*e.x| below |D.x*d.y + -D.y*d.x| -> 1, else 8.</summary>
    public static int OverlapBoxLine(Vector3 center, Vector3 extent, in EnbLineSegClass ray)
    {
        int inside = 0;
        float dx = ray.P0.X - center.X;
        if (!(Math.Abs(dx) > extent.X) && !(Math.Abs(ray.P0.Y - center.Y) > extent.Y) && !(Math.Abs(ray.P0.Z - center.Z) > extent.Z))
            inside++;
        if (!(Math.Abs(ray.P1.X - center.X) > extent.X) && !(Math.Abs(ray.P1.Y - center.Y) > extent.Y) && !(Math.Abs(ray.P1.Z - center.Z) > extent.Z))
            inside++;
        if (inside == 2) return 2;
        if (inside == 1) return 8;
        float dy = ray.P0.Y - center.Y;
        float dz = ray.P0.Z - center.Z;
        if (AxisSeparates(dx, ray.Delta.X, extent.X)) return 1;
        if (AxisSeparates(dy, ray.Delta.Y, extent.Y)) return 1;
        if (AxisSeparates(dz, ray.Delta.Z, extent.Z)) return 1;
        var dir = ray.Direction;
        float a = -dir.Z, b = dir.Y;
        if (!(Math.Abs(b * extent.Z) + Math.Abs(a * extent.Y) >= Math.Abs(b * dz + a * dy))) return 1;
        a = dir.Z; b = -dir.X;
        if (!(Math.Abs(b * extent.Z) + Math.Abs(a * extent.X) >= Math.Abs(b * dz + a * dx))) return 1;
        a = -dir.Y; b = dir.X;
        return !(Math.Abs(b * extent.Y) + Math.Abs(a * extent.X) >= Math.Abs(b * dy + a * dx)) ? 1 : 8;
    }

    // One axis of 008E2450's slab test (e.g. 008E255E..008E25EA for x).
    private static bool AxisSeparates(float d, float delta, float extent)
    {
        if (d > Zero)
        {
            float m = delta < Zero || float.IsNaN(delta) ? delta : Zero;
            return d > extent - m;
        }
        float k = delta > Zero ? delta : Zero;
        return !(k + extent >= -d);
    }

    /// <summary>00BF9640: the six box face normals the static initializer 008C8F90 writes, (-1, 0, 0), (1, 0, 0),
    /// (0, -1, 0), (0, 1, 0), (0, 0, -1), (0, 0, 1); index = side + axis * 2.</summary>
    public static readonly Vector3[] BoxNormals =
        [new(-1f, 0f, 0f), new(1f, 0f, 0f), new(0f, -1f, 0f), new(0f, 1f, 0f), new(0f, 0f, -1f), new(0f, 0f, 1f)];

    /// <summary>008C9500(ray, box, result) (cdecl; box = centre +0, extent +0xC), in its asm's order (008C9500..008C9767):
    /// min = c - e, max = e + c; per axis P0 not at or above min (FCOM C0, unordered too) -&gt; side 0, candidate min, not
    /// inside; else P0 above max -&gt; side 1, candidate max, not inside; else side 2. All inside: StartBad = 1, true. Per
    /// axis t = (candidate - P0) / Delta, or -1.0 for side 2 or a Delta equal to 0 (C3, unordered too). The axis of the
    /// largest t (a later one only when strictly greater); t not at or above 0 -&gt; false. Each other axis Delta * t + P0
    /// must be at or above its min and not above its max, else false. t not below Fraction -&gt; false (unordered counts as
    /// below). Fraction = t, Normal = 00BF9640[side + axis * 2]; with ComputeContactPoint the point Fraction * Delta + P0
    /// (y first, then x, then z). True.</summary>
    public static bool CastLineAABox(in EnbLineSegClass ray, Vector3 center, Vector3 extent, ref EnbCastResultStruct result)
    {
        Span<float> min = [center.X - extent.X, center.Y - extent.Y, center.Z - extent.Z];
        Span<float> max = [extent.X + center.X, extent.Y + center.Y, extent.Z + center.Z];
        Span<float> p0 = [ray.P0.X, ray.P0.Y, ray.P0.Z];
        Span<float> dp = [ray.Delta.X, ray.Delta.Y, ray.Delta.Z];
        Span<int> side = stackalloc int[3];
        Span<float> candidate = stackalloc float[3];
        bool inside = true;
        for (int i = 0; i < 3; i++)
        {
            if (!(p0[i] >= min[i])) { side[i] = 0; candidate[i] = min[i]; inside = false; }
            else if (p0[i] > max[i]) { side[i] = 1; candidate[i] = max[i]; inside = false; }
            else side[i] = 2;
        }
        if (inside)
        {
            result.StartBad = true;
            return true;
        }
        Span<float> t = stackalloc float[3];
        for (int i = 0; i < 3; i++)
            t[i] = side[i] == 2 || dp[i] == 0f || float.IsNaN(dp[i]) ? -1f : (candidate[i] - p0[i]) / dp[i];
        int which = 0;
        for (int i = 1; i < 3; i++)
            if (t[i] > t[which]) which = i;
        if (!(t[which] >= 0f)) return false;
        for (int i = 0; i < 3; i++)
        {
            if (i == which) continue;
            float coord = dp[i] * t[which] + p0[i];
            if (!(coord >= min[i])) return false;
            if (coord > max[i]) return false;
        }
        if (t[which] >= result.Fraction) return false;
        result.Fraction = t[which];
        result.Normal = BoxNormals[side[which] + which * 2];
        if (result.ComputeContactPoint)
        {
            float f = result.Fraction;
            float x = f * ray.Delta.X;
            float y = f * ray.Delta.Y + ray.P0.Y;
            float z = f * ray.Delta.Z + ray.P0.Z;
            result.ContactPoint = new Vector3(x + ray.P0.X, y, z);
        }
        return true;
    }

    /// <summary>008C9770(ray, box, result) (cdecl; box an OBBoxClass), in its asm's order (008C9770..008C9BB0): min = c - e,
    /// max = e + c (per axis); r = P0 - c; P0' = each axis of the basis (column j) dotted with r as (b0j * r.x + b2j * r.z)
    /// + b1j * r.y, plus c; Delta' = (b2j * D.z + b1j * D.y) + b0j * D.x. Then the line / box slab test as 008C9500 on
    /// (P0', Delta') against [min, max]: the sides, StartBad, t, the strictly largest t, t not at or above 0 false, the
    /// other axes Delta' * t + P0' inside else false, t not below Fraction false. Fraction = t; Normal = the box axis of
    /// that slab (basis column), negated for side 0; with ComputeContactPoint the point Fraction * Delta + P0 on the
    /// untransformed ray (x, y, z each one FMUL then one FADD). True.</summary>
    public static bool CastLineOBBox(in EnbLineSegClass ray, in EnbOBBoxClass box, ref EnbCastResultStruct result)
    {
        var c = box.Center;
        var e = box.Extent;
        Span<float> min = [c.X - e.X, c.Y - e.Y, c.Z - e.Z];
        Span<float> max = [e.X + c.X, e.Y + c.Y, e.Z + c.Z];
        float rx = ray.P0.X - c.X;
        float ry = ray.P0.Y - c.Y;
        float rz = ray.P0.Z - c.Z;
        // 008C9855..008C98E7.
        float px = box.M11 * rx + box.M31 * rz; px = px + box.M21 * ry;
        float py = box.M12 * rx + box.M32 * rz; py = py + box.M22 * ry;
        float pz = box.M13 * rx + box.M33 * rz; pz = pz + box.M23 * ry;
        Span<float> p0 = [px + c.X, py + c.Y, pz + c.Z];
        // 008C9932..008C99A0.
        var d = ray.Delta;
        float dx = box.M31 * d.Z + box.M21 * d.Y; dx = dx + box.M11 * d.X;
        float dy = box.M32 * d.Z + box.M22 * d.Y; dy = dy + box.M12 * d.X;
        float dz = box.M33 * d.Z + box.M23 * d.Y; dz = dz + box.M13 * d.X;
        Span<float> dp = [dx, dy, dz];
        Span<int> side = stackalloc int[3];
        Span<float> candidate = stackalloc float[3];
        bool inside = true;
        for (int i = 0; i < 3; i++)
        {
            if (!(p0[i] >= min[i])) { side[i] = 0; candidate[i] = min[i]; inside = false; }
            else if (p0[i] > max[i]) { side[i] = 1; candidate[i] = max[i]; inside = false; }
            else side[i] = 2;
        }
        if (inside)
        {
            result.StartBad = true;
            return true;
        }
        Span<float> t = stackalloc float[3];
        for (int i = 0; i < 3; i++)
            t[i] = side[i] == 2 || dp[i] == 0f || float.IsNaN(dp[i]) ? -1f : (candidate[i] - p0[i]) / dp[i];
        int which = 0;
        for (int i = 1; i < 3; i++)
            if (t[i] > t[which]) which = i;
        if (!(t[which] >= 0f)) return false;
        for (int i = 0; i < 3; i++)
        {
            if (i == which) continue;
            float coord = dp[i] * t[which] + p0[i];
            if (!(coord >= min[i])) return false;
            if (coord > max[i]) return false;
        }
        if (t[which] >= result.Fraction) return false;
        result.Fraction = t[which];
        var n = box.Axis(which);
        if (side[which] == 0) n = new Vector3(-n.X, -n.Y, -n.Z);
        result.Normal = n;
        if (result.ComputeContactPoint)
        {
            float f = result.Fraction;
            float x = f * ray.Delta.X;
            float y = f * ray.Delta.Y;
            float z = f * ray.Delta.Z;
            result.ContactPoint = new Vector3(x + ray.P0.X, y + ray.P0.Y, z + ray.P0.Z);
        }
        return true;
    }

    /// <summary>00AE7840 (0x38D1B717, 1e-4): the AABox sweep's separation slack.</summary>
    private static readonly float SweepEpsilon = BitConverter.UInt32BitsToSingle(0x38D1B717);

    /// <summary>008E22D0(a, b) (cdecl; centre +0, extent +0xC), in its asm's order: per axis x, y, z d = b.c - a.c and
    /// a.e + b.e; a sum below |d| (FCOMP C0, unordered too) is false; true after the three.</summary>
    public static bool IntersectAABoxes(in EnbAABoxClass a, in EnbAABoxClass b)
    {
        float dx = b.Center.X - a.Center.X;
        float dy = b.Center.Y - a.Center.Y;
        float dz = b.Center.Z - a.Center.Z;
        if (!(a.Extent.X + b.Extent.X >= MathF.Abs(dx))) return false;
        if (!(a.Extent.Y + b.Extent.Y >= MathF.Abs(dy))) return false;
        if (!(a.Extent.Z + b.Extent.Z >= MathF.Abs(dz))) return false;
        return true;
    }

    /// <summary>008E2B60(box, move, target, result) (cdecl) with its third axis 008E2DF0, in the asm's order
    /// (008E2B60..008E2DE9, 008E2DF0..008E2EDA). The stack block: byte +0 inside (1), +4 the largest fraction (0), +8 the
    /// axis (-1), +0xC the side (not written before an axis sets it), +0x10 C = target.c - box.c, +0x1C V = -move. Per
    /// axis c1 = V + C (008E2DF0: C + V), r = box.e + target.e (008E2DF0: target.e + box.e): C + 1e-4 above r -&gt; not
    /// inside; c1 above r ends the sweep with fraction 1.0; else t = (r - C) / (c1 - C), kept with side 1 when above the
    /// bound. Else C - 1e-4 not at or above -r -&gt; not inside; c1 not at or above -r ends with 1.0; else t = (-r - C) /
    /// (c1 - C), kept with side -1 when above the bound. The bound is 0 for x, the largest fraction for y and z (008E2DF0's
    /// end sets that fraction to 1.0 and the sweep goes on to the inside test). Inside: StartBad = 1, Fraction = 0, true.
    /// Then the fraction not below Fraction (unordered counts as below) is false; else Fraction = it, Normal = 0, and the
    /// float of -side goes to Normal[axis]; an axis of -1 (only an x end with a Fraction above 1.0) writes it over the
    /// Fraction (+4), with the never-written side read as 0 here (retail reads stale stack).</summary>
    public static bool CastAABoxAABox(in EnbAABoxClass box, Vector3 move, in EnbAABoxClass target, ref EnbCastResultStruct result)
    {
        bool inside = true;
        float maxFrac = 0f;
        int axis = -1;
        int side = 0;
        Span<float> c = [target.Center.X - box.Center.X, target.Center.Y - box.Center.Y, target.Center.Z - box.Center.Z];
        Span<float> v = [-move.X, -move.Y, -move.Z];
        Span<float> e1 = [box.Extent.X, box.Extent.Y, box.Extent.Z];
        Span<float> e2 = [target.Extent.X, target.Extent.Y, target.Extent.Z];
        float t = 0f;
        bool ended = false;
        for (int i = 0; i < 3 && !ended; i++)
        {
            float c1 = i == 2 ? c[i] + v[i] : v[i] + c[i];
            float r = i == 2 ? e2[i] + e1[i] : e1[i] + e2[i];
            float bound = i == 0 ? Zero : maxFrac;
            if (c[i] + SweepEpsilon > r)
            {
                inside = false;
                if (c1 > r) { ended = true; break; }
                float f = (r - c[i]) / (c1 - c[i]);
                if (f > bound) { maxFrac = f; axis = i; side = 1; }
            }
            else
            {
                float nr = -r;
                if (c[i] - SweepEpsilon >= nr) continue;
                inside = false;
                if (!(c1 >= nr)) { ended = true; break; }
                float f = (nr - c[i]) / (c1 - c[i]);
                if (f > bound) { maxFrac = f; axis = i; side = -1; }
            }
        }
        if (ended)
        {
            // 008E2B60's x / y ends go straight to the fraction test with 1.0; 008E2DF0's end stores 1.0 as the largest
            // fraction, and inside is already clear on every end.
            t = One;
        }
        else
        {
            if (inside)
            {
                result.StartBad = true;
                result.Fraction = 0f;
                return true;
            }
            t = maxFrac;
        }
        if (t >= result.Fraction) return false;
        result.Fraction = t;
        result.Normal = Vector3.Zero;
        float n = -side;
        if (axis == 0) result.Normal.X = n;
        else if (axis == 1) result.Normal.Y = n;
        else if (axis == 2) result.Normal.Z = n;
        else result.Fraction = n;
        return true;
    }

    /// <summary>00447C40(x) (thunk 00405F1A): the reciprocal square root, y = bits (0xBE6EB508 - bits(x)) &gt;&gt; 1, h =
    /// bits(x) - 0x800000 (x / 2), then three steps q0 = (y * y) * h, k0 = 1.5 - q0, q1 = (q0 * k0) * k0, k1 = 1.5 - q1,
    /// q2 = (q1 * k1) * k1, k2 = 1.5 - q2; ((y * k0) * k1) * k2 (asm 00447C40..00447C8F).</summary>
    public static float InvSqrt(float x)
    {
        uint bits = BitConverter.SingleToUInt32Bits(x);
        float y = BitConverter.UInt32BitsToSingle((0xBE6EB508u - bits) >> 1);
        float h = BitConverter.UInt32BitsToSingle(bits - 0x800000u);
        float c = 1.5f;
        float q0 = y * y * h;
        float k0 = c - q0;
        float q1 = q0 * k0 * k0;
        float k1 = c - q1;
        float q2 = q1 * k1 * k1;
        float k2 = c - q2;
        return y * k0 * k1 * k2;
    }

    /// <summary>The 0xB4-byte stack block of the oriented box sweep 008C5460: +0 inside (1), +4 the largest fraction (0),
    /// +8 the axis (0), +0xC the side (not written until an axis sets it; 0 here), +0x10 the test number, +0x14 the axis
    /// under test, +0x20 C = B centre - A centre, +0x2C V = velocity - move, +0x38 A's three axes, +0x5C B's, +0x80 the nine
    /// dots dot(A_i, B_j) at 3i + j, +0xA4 box A (centre +0x24, extent +0x30), +0xA8 the move, +0xAC box B, +0xB0 B's
    /// velocity (0 from every wrapper here). A value on the stack as in retail, passed by ref.</summary>
    private struct ObbSweep
    {
        public bool Inside;
        public float Frac;
        public int Axis;
        public int Side;
        public int Test;
        public Vector3 C, V, EA, EB, Move, CA, CB, VelB;
        public SweepAxes A;
        public SweepAxes B;
        public SweepBoxDots D;
    }

    // A box's three axes (+0x38 / +0x5C of the block).
    [InlineArray(3)]
    private struct SweepAxes
    {
        private Vector3 _e0;
    }

    // The nine dots at +0x80.
    [InlineArray(9)]
    private struct SweepBoxDots
    {
        private float _e0;
    }

    // (a.z * b.z + a.y * b.y) + a.x * b.x: the order every dot of 008C5460 / 008C7100 / 008C72F0 uses.
    private static float Dot3(Vector3 a, Vector3 b) => a.Z * b.Z + a.Y * b.Y + a.X * b.X;

    // (a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x): every cross product of 008C5460.
    private static Vector3 Cross3(Vector3 a, Vector3 b)
        => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    /// <summary>The slab test that 008C6FD0, 008C7100, 008C72F0 and 008C5460's move axes share (asm 008C6FD0..008C70FE):
    /// u0 + 1e-4 above r -&gt; not inside; u1 above r ends with fraction 1.0 (true); else |u1 - u0| above 0 gives t = (r -
    /// u0) / (u1 - u0), kept with side 1 and the axis = the test number when above the largest fraction. Else u0 - 1e-4 not
    /// at or above -r -&gt; not inside; u1 not at or above -r ends with 1.0; else t = (-r - u0) / (u1 - u0), side -1.</summary>
    private static bool SweepSlab(ref ObbSweep s, float r, float u0, float u1)
    {
        if (u0 + SweepEpsilon > r)
        {
            s.Inside = false;
            if (u1 > r) { s.Frac = One; return true; }
            float d = u1 - u0;
            if (!(MathF.Abs(d) > Zero)) return false;
            float t = (r - u0) / d;
            if (t > s.Frac) { s.Side = 1; s.Frac = t; s.Axis = s.Test; }
            return false;
        }
        float nr = -r;
        if (u0 - SweepEpsilon >= nr) return false;
        s.Inside = false;
        if (!(u1 >= nr)) { s.Frac = One; return true; }
        float d2 = u1 - u0;
        if (!(MathF.Abs(d2) > Zero)) return false;
        float t2 = (nr - u0) / d2;
        if (t2 > s.Frac) { s.Side = -1; s.Frac = t2; s.Axis = s.Test; }
        return false;
    }

    private static float Comp(Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;

    // The cross axes 7..15 (A_i x B_j): the two A-extent terms (extent component, dot index) and the two B ones, as the
    // asm reads them (008C5613..008C61AC).
    private static readonly int[,] CrossTerms =
    {
        { 1, 6, 2, 3, 1, 2, 2, 1 }, { 1, 7, 2, 4, 0, 2, 2, 0 }, { 1, 8, 2, 5, 0, 1, 1, 0 },
        { 0, 6, 2, 0, 1, 5, 2, 4 }, { 0, 7, 2, 1, 0, 5, 2, 3 }, { 0, 8, 2, 2, 0, 4, 1, 3 },
        { 0, 3, 1, 0, 1, 8, 2, 7 }, { 0, 4, 1, 1, 0, 8, 2, 6 }, { 0, 5, 1, 2, 0, 7, 1, 6 },
    };

    /// <summary>008C5460(block, result) in its asm's order (008C5460..008C6F88): test 1..3 the faces of A (008C7100, each
    /// after its row of dots), 4..6 the faces of B (008C72F0), 7..15 the cross axes A_i x B_j through 008C6FD0 when their
    /// squared length (y first for 14) is above 00B0C624; then, unless the result's StartBad is set, the cross products
    /// of A's axes with the move, under the current axis number, with the move-axis radius ((pA2 eA.z + pA1 eA.y) + pA0
    /// eA.x) + ((pB2 eB.z + pB1 eB.y) + pB0 eB.x). Any test ending with 1.0 stops the rest. Inside: StartBad = 1, Fraction
    /// = 0, true. Else the fraction not below Fraction (unordered counts as below) is false; Fraction = it; the normal by
    /// the axis: 1..6 the face axis, 7..15 the cross product scaled by 00447C40 of its squared length when that is not 0
    /// (other axes leave the result's normal); then each component times the float of -side; ComputeContactPoint goes to
    /// 008C74E0 (ContactPoint). True.</summary>
    private static bool SweepOBBoxes(ref ObbSweep s, ref EnbCastResultStruct result)
    {
        bool ended = Faces(ref s) || Crosses(ref s) || (!result.StartBad && MoveAxes(ref s));
        _ = ended;
        if (s.Inside)
        {
            result.StartBad = true;
            result.Fraction = 0f;
            return true;
        }
        if (s.Frac >= result.Fraction) return false;
        result.Fraction = s.Frac;
        int axis = s.Axis;
        if (axis >= 1 && axis <= 3) result.Normal = s.A[axis - 1];
        else if (axis >= 4 && axis <= 6) result.Normal = s.B[axis - 4];
        else if (axis >= 7 && axis <= 15)
        {
            var n = Cross3(s.A[(axis - 7) / 3], s.B[(axis - 7) % 3]);
            result.Normal = n;
            float lenSq = n.X * n.X + n.Y * n.Y + n.Z * n.Z;
            if (!(lenSq == 0f || float.IsNaN(lenSq)))
            {
                float r = InvSqrt(lenSq);
                result.Normal = new Vector3(r * n.X, r * n.Y, r * n.Z);
            }
        }
        float sign = -s.Side;
        var m = result.Normal;
        result.Normal = new Vector3(sign * m.X, sign * m.Y, sign * m.Z);
        if (result.ComputeContactPoint) ContactPoint(ref s, ref result);
        return true;
    }

    // 008C74E0's stack slots [ESP+0x18] / [ESP+0x1C] / [ESP+0x20] (after its SUB ESP,0x34 and two PUSHes): what the
    // last call on this thread left there, which the axis-0 path reads back. Retail starts them as whatever stack was
    // there; a thread that never ran 008C74E0 reads 0 here.
    [ThreadStatic] private static float t_stack18, t_stack1C, t_stack20;

    /// <summary>The residue of 008C74E0's three stack slots on this thread (x0 [ESP+0x18], x1 [ESP+0x1C], x2
    /// [ESP+0x20]).</summary>
    public static Vector3 StackResidue => new(t_stack18, t_stack1C, t_stack20);

    // The sign select of 008C74E0 (FCOM 00AE7244, FNSTSW, TEST AH,0x41 then TEST AH,0x1): above 0 the side, 0 gives 0
    // (00AE7244), below 0 or unordered the negated side.
    private static float SignSel(float d, float side) => d > Zero ? side : d == Zero ? Zero : -side;

    /// <summary>008C74E0(block, result) in its asm's order (008C74E0..008C8835). Axis 7 and up first take D = (frac * B's velocity
    /// (+0xB0) + B centre) - (frac * move + A centre). The jump table 008C8838 by axis - 1: 1..3 (A faces) take x_j = -sel(dot
    /// row, side), y = B extent * x, the point B rotation * y + B centre + Fraction * B's velocity; 4..6 (B faces) take x_k =
    /// sel(dot column, side), y = A extent * x, A rotation * y + A centre + Fraction * move; 7..15 (A_i x B_j) take two of A's
    /// three parameters from the signs and A's extent, solve the third over 1 - d^2 (0 when its absolute value is not above 0;
    /// axis 11 divides by 1 / (1 - d^2), as retail does), and end with A centre + x0 A0 + x2 A2 + x1 A1 + Fraction * move. Any
    /// other axis (0) jumps to 008C878A, which loads x0 from [ESP+0x18] and the tail reads x1 [ESP+0x1C] and x2 [ESP+0x20]: three
    /// stack slots that path never writes. They are modelled as the per-thread residue of what 008C74E0 last left in them
    /// (StackResidue).</summary>
    private static void ContactPoint(ref ObbSweep s, ref EnbCastResultStruct result)
    {
        int axis = s.Axis;
        float dx = 0f, dy = 0f, dz = 0f;
        if (axis >= 7)
        {
            float f = s.Frac;
            float ax = f * s.Move.X + s.CA.X, ay = f * s.Move.Y + s.CA.Y, az = f * s.Move.Z + s.CA.Z;
            float bx = f * s.VelB.X + s.CB.X, by = f * s.VelB.Y + s.CB.Y, bz = f * s.VelB.Z + s.CB.Z;
            dx = bx - ax;
            dy = by - ay;
            dz = bz - az;
            // 008C7577 / 008C7582: bx and by pass through [ESP+0x18] / [ESP+0x1C].
            t_stack18 = bx;
            t_stack1C = by;
        }
        float side = s.Side;
        ref SweepBoxDots d = ref s.D;
        Vector3 a0 = s.A[0], a1 = s.A[1], a2 = s.A[2];
        float fr;
        if (axis >= 1 && axis <= 3)
        {
            // 008C75BC: the point on B.
            int i = 3 * (axis - 1);
            float y0 = s.EB.X * -SignSel(d[i], side), y1 = s.EB.Y * -SignSel(d[i + 1], side), y2 = s.EB.Z * -SignSel(d[i + 2], side);
            // 008C7626..008C764F: y lives in [ESP+0x18] / [ESP+0x1C] / [ESP+0x20].
            t_stack18 = y0;
            t_stack1C = y1;
            t_stack20 = y2;
            Vector3 b0 = s.B[0], b1 = s.B[1], b2 = s.B[2];
            float px = (b2.X * y2 + b1.X * y1) + b0.X * y0;
            float py = (b2.Y * y2 + b1.Y * y1) + b0.Y * y0;
            float pz = (b2.Z * y2 + b1.Z * y1) + b0.Z * y0;
            px += s.CB.X;
            py = s.CB.Y + py;
            pz = s.CB.Z + pz;
            fr = result.Fraction;
            result.ContactPoint = new Vector3(fr * s.VelB.X + px, fr * s.VelB.Y + py, fr * s.VelB.Z + pz);
            return;
        }
        if (axis >= 4 && axis <= 6)
        {
            // 008C7711: the point on A.
            int j = axis - 4;
            float y0 = s.EA.X * SignSel(d[j], side), y1 = s.EA.Y * SignSel(d[j + 3], side), y2 = s.EA.Z * SignSel(d[j + 6], side);
            float px = (a2.X * y2 + a1.X * y1) + a0.X * y0;
            float py = (a2.Y * y2 + a0.Y * y0) + a1.Y * y1;
            float pz = (a2.Z * y2 + a0.Z * y0) + a1.Z * y1;
            px = s.CA.X + px;
            py = s.CA.Y + py;
            pz = s.CA.Z + pz;
            fr = result.Fraction;
            result.ContactPoint = new Vector3(fr * s.Move.X + px, fr * s.Move.Y + py, fr * s.Move.Z + pz);
            return;
        }
        float x0, x1, x2, w, q, den, p, c;
        Vector3 ea = s.EA, eb = s.EB;
        switch (axis)
        {
            case 7: // 008C785E
                x1 = -(SignSel(d[6], side) * ea.Y);
                x2 = SignSel(d[3], side) * ea.Z;
                w = -(SignSel(d[2], side) * eb.Y);
                q = SignSel(d[1], side) * eb.Z;
                den = One - d[0] * d[0];
                if (!(MathF.Abs(den) > Zero)) { x0 = Zero; break; }
                c = (dz * a0.Z + dy * a0.Y) + dx * a0.X;
                p = -s.B[0].X * dx + x2 * d[6];
                p = p + x1 * d[3];
                p = p + -s.B[0].Z * dz;
                p = p + -s.B[0].Y * dy;
                c = p * d[0] + c;
                c = c + q * d[2];
                c = c + w * d[1];
                x0 = c / den;
                break;
            case 8: // 008C7A07
                x1 = -(SignSel(d[7], side) * ea.Y);
                x2 = SignSel(d[4], side) * ea.Z;
                w = SignSel(d[2], side) * eb.X;
                q = -(SignSel(d[0], side) * eb.Z);
                den = One - d[1] * d[1];
                if (!(MathF.Abs(den) > Zero)) { x0 = Zero; break; }
                c = (dz * a0.Z + dy * a0.Y) + dx * a0.X;
                p = -s.B[1].X * dx + -s.B[1].Z * dz;
                p = p + -s.B[1].Y * dy;
                p = p + x2 * d[7];
                p = p + x1 * d[4];
                c = p * d[1] + c;
                c = c + q * d[2];
                c = c + w * d[0];
                x0 = c / den;
                break;
            case 9: // 008C7BAF
                x1 = -(SignSel(d[8], side) * ea.Y);
                x2 = SignSel(d[5], side) * ea.Z;
                w = -(SignSel(d[1], side) * eb.X);
                q = SignSel(d[0], side) * eb.Y;
                den = One - d[2] * d[2];
                if (!(MathF.Abs(den) > Zero)) { x0 = Zero; break; }
                c = (dz * a0.Z + dy * a0.Y) + dx * a0.X;
                p = -s.B[2].X * dx + x2 * d[8];
                p = p + x1 * d[5];
                p = p + -s.B[2].Z * dz;
                p = p + -s.B[2].Y * dy;
                c = p * d[2] + c;
                c = c + q * d[1];
                c = c + w * d[0];
                x0 = c / den;
                break;
            case 10: // 008C7D67
                x0 = SignSel(d[6], side) * ea.X;
                x2 = -(SignSel(d[0], side) * ea.Z);
                w = -(SignSel(d[5], side) * eb.Y);
                q = SignSel(d[4], side) * eb.Z;
                den = One - d[3] * d[3];
                if (!(MathF.Abs(den) > Zero)) { x1 = Zero; break; }
                c = (dz * a1.Z + dy * a1.Y) + dx * a1.X;
                p = -s.B[0].X * dx + x2 * d[6];
                p = p + -s.B[0].Z * dz;
                p = p + -s.B[0].Y * dy;
                p = p + x0 * d[0];
                c = p * d[3] + c;
                c = c + q * d[5];
                c = c + w * d[4];
                x1 = c / den;
                break;
            case 11: // 008C7F05
                x0 = SignSel(d[7], side) * ea.X;
                x2 = -(SignSel(d[1], side) * ea.Z);
                w = SignSel(d[5], side) * eb.X;
                q = -(SignSel(d[3], side) * eb.Z);
                den = One / (One - d[4] * d[4]);
                if (!(MathF.Abs(den) > Zero)) { x1 = Zero; break; }
                c = (dz * a1.Z + dy * a1.Y) + dx * a1.X;
                p = x0 * d[1] + -s.B[1].Z * dz;
                p = p + -s.B[1].Y * dy;
                p = p + -s.B[1].X * dx;
                p = p + x2 * d[7];
                c = p * d[4] + c;
                c = c + q * d[5];
                c = c + w * d[3];
                x1 = c / den;
                break;
            case 12: // 008C80C0
                x0 = SignSel(d[8], side) * ea.X;
                x2 = -(SignSel(d[2], side) * ea.Z);
                w = -(SignSel(d[4], side) * eb.X);
                q = SignSel(d[3], side) * eb.Y;
                den = One - d[5] * d[5];
                if (!(MathF.Abs(den) > Zero)) { x1 = Zero; break; }
                c = (dz * a1.Z + dy * a1.Y) + dx * a1.X;
                p = x0 * d[2] + x2 * d[8];
                p = p + -s.B[2].Z * dz;
                p = p + -s.B[2].Y * dy;
                p = p + -s.B[2].X * dx;
                c = p * d[5] + c;
                c = c + w * d[3];
                c = c + q * d[4];
                x1 = c / den;
                break;
            case 13: // 008C8283
                x0 = -(SignSel(d[3], side) * ea.X);
                x1 = SignSel(d[0], side) * ea.Y;
                w = -(SignSel(d[8], side) * eb.Y);
                q = SignSel(d[7], side) * eb.Z;
                den = One - d[6] * d[6];
                if (!(MathF.Abs(den) > Zero)) { x2 = Zero; break; }
                c = (dz * a2.Z + dy * a2.Y) + dx * a2.X;
                p = x1 * d[3] + -s.B[0].Z * dz;
                p = p + -s.B[0].Y * dy;
                p = p + -s.B[0].X * dx;
                p = p + x0 * d[0];
                c = p * d[6] + c;
                c = c + q * d[8];
                c = c + w * d[7];
                x2 = c / den;
                break;
            case 14: // 008C8424
                x0 = -(SignSel(d[4], side) * ea.X);
                x1 = SignSel(d[1], side) * ea.Y;
                w = SignSel(d[8], side) * eb.X;
                q = -(SignSel(d[6], side) * eb.Z);
                den = One - d[7] * d[7];
                if (!(MathF.Abs(den) > Zero)) { x2 = Zero; break; }
                c = (dz * a2.Z + dy * a2.Y) + dx * a2.X;
                p = x0 * d[1] + -s.B[1].X * dx;
                p = p + -s.B[1].Z * dz;
                p = p + -s.B[1].Y * dy;
                p = p + x1 * d[4];
                c = p * d[7] + c;
                c = c + w * d[6];
                c = c + q * d[8];
                x2 = c / den;
                break;
            case 15: // 008C85D4
                x0 = -(SignSel(d[5], side) * ea.X);
                x1 = SignSel(d[2], side) * ea.Y;
                w = -(SignSel(d[7], side) * eb.X);
                q = SignSel(d[6], side) * eb.Y;
                den = One - d[8] * d[8];
                if (!(MathF.Abs(den) > Zero)) { x2 = Zero; break; }
                c = (dz * a2.Z + dy * a2.Y) + dx * a2.X;
                p = x0 * d[2] + x1 * d[5];
                p = p + -s.B[2].X * dx;
                p = p + -s.B[2].Z * dz;
                p = p + -s.B[2].Y * dy;
                c = p * d[8] + c;
                c = c + w * d[6];
                c = c + q * d[7];
                x2 = c / den;
                break;
            default:
                // 008C878A: FLD [ESP+0x18]; the tail reads [ESP+0x1C] and [ESP+0x20]; nothing on this path writes them.
                x0 = t_stack18;
                x1 = t_stack1C;
                x2 = t_stack20;
                break;
        }
        if (axis >= 7 && axis <= 15)
        {
            // Every 7..15 path stores x1 in [ESP+0x1C] and x2 in [ESP+0x20] (x0 stays on the FPU stack).
            t_stack1C = x1;
            t_stack20 = x2;
        }
        // 008C878E.
        float rx = ((x0 * a0.X + x2 * a2.X) + x1 * a1.X) + s.CA.X;
        float ry = ((x0 * a0.Y + x2 * a2.Y) + x1 * a1.Y) + s.CA.Y;
        float rz = ((x0 * a0.Z + x2 * a2.Z) + x1 * a1.Z) + s.CA.Z;
        fr = result.Fraction;
        result.ContactPoint = new Vector3(fr * s.Move.X + rx, fr * s.Move.Y + ry, fr * s.Move.Z + rz);
    }


    private static bool Faces(ref ObbSweep s)
    {
        for (int i = 0; i < 3; i++)
        {
            s.Test = 1 + i;
            for (int j = 0; j < 3; j++) s.D[3 * i + j] = Dot3(s.A[i], s.B[j]);
            // 008C7100(block, i).
            float r = Comp(s.EA, i) + (MathF.Abs(s.EB.Z * s.D[3 * i + 2]) + MathF.Abs(s.EB.Y * s.D[3 * i + 1]) + MathF.Abs(s.EB.X * s.D[3 * i]));
            float u0 = Dot3(s.C, s.A[i]);
            float u1 = Dot3(s.V, s.A[i]) + u0;
            if (SweepSlab(ref s, r, u0, u1)) return true;
        }
        for (int j = 0; j < 3; j++)
        {
            s.Test = 4 + j;
            // 008C72F0(block, j).
            float r = Comp(s.EB, j) + (MathF.Abs(s.D[6 + j] * s.EA.Z) + MathF.Abs(s.D[3 + j] * s.EA.Y) + MathF.Abs(s.D[j] * s.EA.X));
            float u0 = Dot3(s.B[j], s.C);
            float u1 = Dot3(s.V, s.B[j]) + u0;
            if (SweepSlab(ref s, r, u0, u1)) return true;
        }
        return false;
    }

    private static bool Crosses(ref ObbSweep s)
    {
        for (int k = 0; k < 9; k++)
        {
            var n = Cross3(s.A[k / 3], s.B[k % 3]);
            s.Test = 7 + k;
            float lenSq = k == 7 ? n.Y * n.Y + n.Z * n.Z + n.X * n.X : n.X * n.X + n.Y * n.Y + n.Z * n.Z;
            if (!(lenSq > EnbOBBoxIntersection.CrossAxisEpsilon)) continue;
            float ra = MathF.Abs(Comp(s.EA, CrossTerms[k, 0]) * s.D[CrossTerms[k, 1]])
                     + MathF.Abs(Comp(s.EA, CrossTerms[k, 2]) * s.D[CrossTerms[k, 3]]);
            float rb = MathF.Abs(Comp(s.EB, CrossTerms[k, 4]) * s.D[CrossTerms[k, 5]])
                     + MathF.Abs(Comp(s.EB, CrossTerms[k, 6]) * s.D[CrossTerms[k, 7]]);
            float u0 = Dot3(s.C, n);
            float u1 = Dot3(s.V, n) + u0;
            // 008C6FD0(block, ra, rb, u0, u1): r = ra + rb.
            if (SweepSlab(ref s, ra + rb, u0, u1)) return true;
        }
        return false;
    }

    private static bool MoveAxes(ref ObbSweep s)
    {
        s.Test = s.Axis;
        for (int i = 0; i < 3; i++)
        {
            var n = Cross3(s.A[i], s.Move);
            float lenSq = n.X * n.X + n.Y * n.Y + n.Z * n.Z;
            if (!(lenSq > EnbOBBoxIntersection.CrossAxisEpsilon)) continue;
            float pa0 = MathF.Abs(Dot3(s.A[0], n)), pa1 = MathF.Abs(Dot3(s.A[1], n)), pa2 = MathF.Abs(Dot3(s.A[2], n));
            float pb0 = MathF.Abs(Dot3(s.B[0], n)), pb1 = MathF.Abs(Dot3(s.B[1], n)), pb2 = MathF.Abs(Dot3(s.B[2], n));
            float u0 = Dot3(s.C, n);
            float u1 = Dot3(s.V, n) + u0;
            float r = (pa2 * s.EA.Z + pa1 * s.EA.Y + pa0 * s.EA.X) + (pb2 * s.EB.Z + pb1 * s.EB.Y + pb0 * s.EB.X);
            if (SweepSlab(ref s, r, u0, u1)) return true;
        }
        return false;
    }

    private static SweepAxes IdentityAxes => ThreeAxes(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);

    private static ObbSweep NewSweep(in SweepAxes aAxes, Vector3 aCenter, Vector3 aExtent, in SweepAxes bAxes, Vector3 bCenter,
        Vector3 bExtent, Vector3 move)
    {
        return new ObbSweep
        {
            Inside = true,
            C = new Vector3(bCenter.X - aCenter.X, bCenter.Y - aCenter.Y, bCenter.Z - aCenter.Z),
            V = new Vector3(0f - move.X, 0f - move.Y, 0f - move.Z),
            EA = aExtent,
            EB = bExtent,
            Move = move,
            CA = aCenter,
            CB = bCenter,
            VelB = Vector3.Zero,
            A = aAxes,
            B = bAxes,
        };
    }

    private static SweepAxes Axes(in EnbOBBoxClass b) => ThreeAxes(b.Axis(0), b.Axis(1), b.Axis(2));

    private static SweepAxes ThreeAxes(Vector3 x, Vector3 y, Vector3 z)
    {
        SweepAxes a = default;
        a[0] = x;
        a[1] = y;
        a[2] = z;
        return a;
    }

    /// <summary>008C89B0(obb, move, aab, velocity 0, result): A = the moving OBBox's columns, B = the AABox with identity
    /// axes, then 008C5460.</summary>
    public static bool CastOBBoxAABox(in EnbOBBoxClass box, Vector3 move, in EnbAABoxClass target, ref EnbCastResultStruct result)
    {
        var s = NewSweep(Axes(box), box.Center, box.Extent, IdentityAxes, target.Center, target.Extent, move);
        return SweepOBBoxes(ref s, ref result);
    }

    /// <summary>008C8B90(aab, move, obb, velocity 0, result): A = the moving AABox with identity axes, B = the OBBox's
    /// columns, then 008C5460.</summary>
    public static bool CastAABoxOBBox(in EnbAABoxClass box, Vector3 move, in EnbOBBoxClass target, ref EnbCastResultStruct result)
    {
        var s = NewSweep(IdentityAxes, box.Center, box.Extent, Axes(target), target.Center, target.Extent, move);
        return SweepOBBoxes(ref s, ref result);
    }

    /// <summary>008C8880(obb, move, obb, velocity 0, result): A and B the two boxes' columns, then 008C5460.</summary>
    public static bool CastOBBoxOBBox(in EnbOBBoxClass box, Vector3 move, in EnbOBBoxClass target, ref EnbCastResultStruct result)
    {
        var s = NewSweep(Axes(box), box.Center, box.Extent, Axes(target), target.Center, target.Extent, move);
        return SweepOBBoxes(ref s, ref result);
    }

    /// <summary>008DE2E0(this, src, matrix) (asm 008DE2E0..008DE46B): P0 and P1 through the 3x4 matrix, Delta = P1' -
    /// P0', the direction through its rotation, the length copied. Each row's sum in the asm's order (see the body).</summary>
    public static EnbLineSegClass TransformLineSeg(in EnbLineSegClass src, in EnbMatrix3D m)
    {
        var p = src.P0;
        float x0 = m.M11 * p.X + m.M12 * p.Y; x0 = x0 + m.M13 * p.Z; x0 = x0 + m.M14;
        float y0 = m.M21 * p.X + p.Z * m.M23; y0 = y0 + p.Y * m.M22; y0 = y0 + m.M24;
        float z0 = p.Z * m.M33 + m.M32 * p.Y; z0 = z0 + m.M31 * p.X; z0 = z0 + m.M34;
        p = src.P1;
        float x1 = p.Y * m.M12 + p.X * m.M11; x1 = x1 + m.M13 * p.Z; x1 = x1 + m.M14;
        float y1 = p.Z * m.M23 + p.Y * m.M22; y1 = y1 + p.X * m.M21; y1 = y1 + m.M24;
        float z1 = p.Z * m.M33 + p.Y * m.M32; z1 = z1 + p.X * m.M31; z1 = z1 + m.M34;
        var d = src.Direction;
        float dx = d.Y * m.M12 + m.M11 * d.X; dx = dx + m.M13 * d.Z;
        float dy = m.M21 * d.X + d.Z * m.M23; dy = dy + d.Y * m.M22;
        float dz = d.Z * m.M33 + d.Y * m.M32; dz = dz + m.M31 * d.X;
        return new EnbLineSegClass
        {
            P0 = new Vector3(x0, y0, z0),
            P1 = new Vector3(x1, y1, z1),
            Delta = new Vector3(x1 - x0, y1 - y0, z1 - z0),
            Direction = new Vector3(dx, dy, dz),
            Length = src.Length,
        };
    }
}
