using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The oriented-box / triangle separating-axis test 008D0740(box, tri) (the axis
/// test 008D1BA0), ported from its x87 code in the asm's order. The triangle argument is the TriClass
/// the callers build on the stack ({+0 normal, +4 / +8 / +0xC the three vertex pointers}); 008D0740 reads only the
/// vertices. Thirteen axes in order: the triangle normal, the box's three axes, then the nine cross axes (edges e0 =
/// v1 - v0, e1 = v2 - v0, e2 = e1 - e0 against box axes 0, 1, 2). It returns a clean bool in AL: false (XOR AL,AL) as
/// soon as an axis separates, MOV AL,1 after all thirteen. Every compare against 0.0 (00AE7244) is FCOM / TEST AH,1
/// (an unordered value takes the "below" branch); the cross axes are used only when their squared length is above
/// 00B0C624 (TEST AH,0x41, so equal or unordered skips). The first five cross axes call 008D1BA0; the last four inline
/// it with its tolerance length summed as (y*y + z*z) + x*x instead of (x*x + y*y) + z*z.</summary>
public static class EnbOBBoxTriangleIntersection
{
    /// <summary>00B0C64C (0x3A83126F, 0.001): the separation tolerance per unit of axis length.</summary>
    public static readonly float AxisTolerance = BitConverter.Int32BitsToSingle(0x3A83126F);

    /// <summary>008D0740(box, tri): true when the box and the triangle (v0, v1, v2) overlap.</summary>
    public static bool Intersects(in EnbOBBoxClass box, Vector3 v0, Vector3 v1, Vector3 v2)
    {
        Vector3 ext = box.Extent;
        // D = v0 - centre; e0 = v1 - v0; e1 = v2 - v0; e2 = e1 - e0 (each a float subtraction, stored).
        float dx = v0.X - box.Center.X, dy = v0.Y - box.Center.Y, dz = v0.Z - box.Center.Z;
        float e0x = v1.X - v0.X, e0y = v1.Y - v0.Y, e0z = v1.Z - v0.Z;
        float e1x = v2.X - v0.X, e1y = v2.Y - v0.Y, e1z = v2.Z - v0.Z;
        float e2x = e1x - e0x, e2y = e1y - e0y, e2z = e1z - e0z;
        // The box axes: the basis columns (+0x00 / +0x0C / +0x18, then +0x04.., +0x08..).
        float a0x = box.M11, a0y = box.M21, a0z = box.M31;
        float a1x = box.M12, a1y = box.M22, a1z = box.M32;
        float a2x = box.M13, a2y = box.M23, a2z = box.M33;

        // Axis 1, the triangle normal N = e1 x e0 as the asm forms it.
        float nx = e1z * e0y - e1y * e0z;
        float ny = e1x * e0z - e1z * e0x;
        float nz = e1y * e0x - e1x * e0y;
        float a0n = (a0z * nz + a0y * ny) + a0x * nx;
        float a1n = (a1z * nz + a1y * ny) + a1x * nx;
        float a2n = (a2z * nz + a2y * ny) + a2x * nx;
        float d = (dz * nz + dy * ny) + dx * nx;
        float ax = nx, ay = ny, az = nz;
        if (!(d >= 0f)) { ax = -nx; ay = -ny; az = -nz; d = -d; }
        float radius = (MathF.Abs(a1n) * ext.Y + MathF.Abs(a2n) * ext.Z) + MathF.Abs(a0n) * ext.X;
        if (AxisSeparates(d, radius, ax, ay, az)) return false;

        // Axes 2..4, the box axes: the triangle spans v0 plus min(0, p0, p1) along them.
        float a0e0 = (e0z * a0z + e0y * a0y) + e0x * a0x;
        float a0e1 = (e1z * a0z + e1y * a0y) + e1x * a0x;
        d = (a0x * dx + dz * a0z) + dy * a0y;
        if (BoxAxisSeparates(d, a0e0, a0e1, ext.X, a0x, a0y, a0z)) return false;

        float a1e0 = (a1z * e0z + a1y * e0y) + a1x * e0x;
        float a1e1 = (a1z * e1z + a1y * e1y) + a1x * e1x;
        d = (a1z * dz + a1y * dy) + a1x * dx;
        if (BoxAxisSeparates(d, a1e0, a1e1, ext.Y, a1x, a1y, a1z)) return false;

        float a2e0 = (a2z * e0z + a2y * e0y) + a2x * e0x;
        float a2e1 = (a2z * e1z + a2y * e1y) + a2x * e1x;
        d = (a2z * dz + a2y * dy) + a2x * dx;
        if (BoxAxisSeparates(d, a2e0, a2e1, ext.Z, a2x, a2y, a2z)) return false;

        // Axes 5..13, the cross axes (008D0CEF..). p is the third vertex's offset along the axis (+-dot(A_j, N)).
        float x, y, z;
        x = e0z * a0y - e0y * a0z; y = a0z * e0x - e0z * a0x; z = e0y * a0x - a0y * e0x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, a0n,
                MathF.Abs(a1e0) * ext.Z + MathF.Abs(a2e0) * ext.Y, dx, dy, dz, false)) return false;

        x = e1z * a0y - e1y * a0z; y = e1x * a0z - e1z * a0x; z = e1y * a0x - e1x * a0y;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, -a0n,
                MathF.Abs(a1e1) * ext.Z + MathF.Abs(a2e1) * ext.Y, dx, dy, dz, false)) return false;

        // 008D0FED: the e2 dots with axes 1 and 2 are formed before the length test (used again by axes 10 and 13).
        x = e2z * a0y - e2y * a0z; y = e2x * a0z - e2z * a0x; z = e2y * a0x - e2x * a0y;
        float a1e2 = (a1z * e2z + a1y * e2y) + a1x * e2x;
        float a2e2 = (a2z * e2z + a2y * e2y) + a2x * e2x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, -a0n,
                MathF.Abs(a1e2) * ext.Z + MathF.Abs(a2e2) * ext.Y, dx, dy, dz, false)) return false;

        x = a1y * e0z - a1z * e0y; y = a1z * e0x - a1x * e0z; z = a1x * e0y - a1y * e0x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, a1n,
                MathF.Abs(a0e0) * ext.Z + MathF.Abs(a2e0) * ext.X, dx, dy, dz, false)) return false;

        x = a1y * e1z - a1z * e1y; y = a1z * e1x - a1x * e1z; z = a1x * e1y - a1y * e1x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, -a1n,
                MathF.Abs(a0e1) * ext.Z + MathF.Abs(a2e1) * ext.X, dx, dy, dz, false)) return false;

        // 008D14A4: from here 008D1BA0 is inlined; dot(A0, e2) is formed before the length test.
        x = a1y * e2z - a1z * e2y; y = a1z * e2x - a1x * e2z; z = a1x * e2y - a1y * e2x;
        float a0e2 = (e2z * a0z + e2y * a0y) + e2x * a0x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, -a1n,
                MathF.Abs(a0e2) * ext.Z + MathF.Abs(a2e2) * ext.X, dx, dy, dz, true)) return false;

        x = a2y * e0z - a2z * e0y; y = a2z * e0x - a2x * e0z; z = a2x * e0y - a2y * e0x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, a2n,
                MathF.Abs(a0e0) * ext.Y + MathF.Abs(a1e0) * ext.X, dx, dy, dz, true)) return false;

        // 008D1880: this axis sums its squared length as (x*x + z*z) + y*y.
        x = a2y * e1z - a2z * e1y; y = a2z * e1x - a2x * e1z; z = a2x * e1y - a2y * e1x;
        if (CrossSeparates(x, y, z, (x * x + z * z) + y * y, -a2n,
                MathF.Abs(a0e1) * ext.Y + MathF.Abs(a1e1) * ext.X, dx, dy, dz, true)) return false;

        x = a2y * e2z - a2z * e2y; y = a2z * e2x - a2x * e2z; z = a2x * e2y - a2y * e2x;
        if (CrossSeparates(x, y, z, (z * z + y * y) + x * x, -a2n,
                MathF.Abs(a0e2) * ext.Y + MathF.Abs(a1e2) * ext.X, dx, dy, dz, true)) return false;

        return true;
    }

    /// <summary>A box axis (008D099B..): d &lt; 0 (or unordered) negates the axis, d, p0 and p1; m = 0.0, p0 when
    /// p0 &lt; 0.0 (or unordered), then p1 when p1 &lt; m (or unordered); 008D1BA0(m + d, extent).</summary>
    private static bool BoxAxisSeparates(float d, float p0, float p1, float extent, float x, float y, float z)
    {
        if (!(d >= 0f)) { x = -x; y = -y; z = -z; d = -d; p0 = -p0; p1 = -p1; }
        float m = 0f;
        if (!(p0 >= 0f)) m = p0;
        if (!(p1 >= m)) m = p1;
        return AxisSeparates(m + d, extent, x, y, z);
    }

    /// <summary>A cross axis: used only when its squared length is above 00B0C624; d = (z*Dz + y*Dy) + x*Dx; d &lt; 0
    /// (or unordered) negates the axis, d and p; m = p when p &lt; 0.0 (or unordered), else 0.0; then the axis test on
    /// (m + d, radius), called (008D1BA0) or inlined.</summary>
    private static bool CrossSeparates(float x, float y, float z, float lengthSquared, float p, float radius,
        float dx, float dy, float dz, bool inlined)
    {
        if (!(lengthSquared > EnbOBBoxIntersection.CrossAxisEpsilon)) return false;
        float d = (z * dz + y * dy) + x * dx;
        if (!(d >= 0f)) { x = -x; y = -y; z = -z; d = -d; p = -p; }
        float m = 0f;
        if (!(p >= 0f)) m = p;
        float dist = m + d;
        if (!inlined) return AxisSeparates(dist, radius, x, y, z);
        float t = dist - radius;
        float tolerance = 0f;
        if (!(t > 0f))
        {
            float sq = (y * y + z * z) + x * x;
            float length = MathF.Sqrt(sq);
            tolerance = length * AxisTolerance;
        }
        return !(-tolerance >= t);
    }

    /// <summary>008D1BA0(scratch, dist, radius): t = dist - radius (stored); when t is not above 0.0 (TEST
    /// AH,0x41: below, equal or unordered) the tolerance is sqrt((x*x + y*y) + z*z) (the sum and the root each stored
    /// as float) times 0.001, else 0.0; separated (1) when -tolerance &lt; t or unordered (TEST AH,1). The axis is
    /// the scratch's +0xFC..+0x104, the 008D0740 axis copy.</summary>
    public static bool AxisSeparates(float dist, float radius, float x, float y, float z)
    {
        float t = dist - radius;
        float tolerance = 0f;
        if (!(t > 0f))
        {
            float sq = (x * x + y * y) + z * z;
            float length = MathF.Sqrt(sq);
            tolerance = length * AxisTolerance;
        }
        return !(-tolerance >= t);
    }
}
