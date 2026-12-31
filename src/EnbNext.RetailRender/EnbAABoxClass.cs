using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>AABoxClass (0x18), as RenderObjClass keeps it at +0x5C (centre +0x5C.., extent +0x68..).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbAABoxClass
{
    public Vector3 Center;
    public Vector3 Extent;

    /// <summary>008C2E80(M, min, max, lo, hi): lo = hi = the translation (M[i][3]); then per row i and column j, a =
    /// min[j] * M[i][j], b = M[i][j] * max[j]: b &lt;= a -> lo[i] += b, hi[i] += a; else lo[i] += a, hi[i] += b.</summary>
    public static void TransformMinMaxAABox(in EnbMatrix3D m, Vector3 min, Vector3 max, out Vector3 lo, out Vector3 hi)
    {
        ReadOnlySpan<float> rows = [m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33];
        ReadOnlySpan<float> mn = [min.X, min.Y, min.Z], mx = [max.X, max.Y, max.Z];
        Span<float> l = [m.M14, m.M24, m.M34], h = [m.M14, m.M24, m.M34];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                float a = mn[j] * rows[3 * i + j];
                float b = rows[3 * i + j] * mx[j];
                if (b <= a) { l[i] = b + l[i]; h[i] = a + h[i]; }
                else { l[i] = a + l[i]; h[i] = b + h[i]; }
            }
        lo = new Vector3(l[0], l[1], l[2]);
        hi = new Vector3(h[0], h[1], h[2]);
    }

    /// <summary>TransformBoundingBox 008C2F30(M, c, e, c_out, e_out): c_out[i] = ((M[i][3] + M[i][0] c[0]) + M[i][1] c[1]) + M[i][2] c[2], in this order; e_out[i] =
    /// sum |M[i][j]| e[j].</summary>
    public static EnbAABoxClass TransformBoundingBox(in EnbMatrix3D m, in EnbAABoxClass box)
    {
        var c = box.Center; var e = box.Extent;
        return new EnbAABoxClass
        {
            Center = new Vector3(
                ((m.M14 + m.M11 * c.X) + m.M12 * c.Y) + m.M13 * c.Z,
                ((m.M24 + m.M21 * c.X) + m.M22 * c.Y) + m.M23 * c.Z,
                ((m.M34 + m.M31 * c.X) + m.M32 * c.Y) + m.M33 * c.Z),
            Extent = new Vector3(
                MathF.Abs(m.M11) * e.X + MathF.Abs(m.M12) * e.Y + MathF.Abs(m.M13) * e.Z,
                MathF.Abs(m.M21) * e.X + MathF.Abs(m.M22) * e.Y + MathF.Abs(m.M23) * e.Z,
                MathF.Abs(m.M31) * e.X + MathF.Abs(m.M32) * e.Y + MathF.Abs(m.M33) * e.Z),
        };
    }
}
