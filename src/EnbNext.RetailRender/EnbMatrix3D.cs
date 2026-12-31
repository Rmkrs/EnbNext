using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>Matrix3D: retail's 3x4 row-major float matrix (0x30 bytes), as RenderObjClass keeps it at +0x1C..+0x48
/// (translation +0x28/+0x38/+0x48).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbMatrix3D
{
    public float M11, M12, M13, M14;
    public float M21, M22, M23, M24;
    public float M31, M32, M33, M34;

    /// <summary>The identity: diagonal 1.0f, the rest 0.</summary>
    public static EnbMatrix3D Identity => new() { M11 = 1f, M22 = 1f, M33 = 1f };

    /// <summary>The identity test inlined in 00941C20 and 00941CF0: each element compared as its 32-bit pattern with 0 or
    /// 0x3F800000 (no epsilon; -0.0f is not identity).</summary>
    public readonly bool IsIdentityBits()
        => Zero(M12) && Zero(M13) && Zero(M14) && Zero(M21) && Zero(M23) && Zero(M24) && Zero(M31) && Zero(M32) && Zero(M34)
           && One(M11) && One(M22) && One(M33);

    /// <summary>BuildTransformBetweenPoints 008C29B0(this, p0, p1, angle), in its x87 order (asm 008C29B0..008C2BB5):
    /// d = p1 - p0; len = sqrt((dz*dz + dx*dx) + dy*dy), lxy = sqrt(dx*dx + dy*dy); len equal to 0.0f (or unordered: FCOMP
    /// with TEST AH,0x40) gives c = 1, s = 0, else c = lxy / len, s = dz / len; lxy likewise gives cy = 1.0f
    /// (00AE7240), sy = 0, else sy = dy / lxy, cy = dx / lxy. The identity, its translation row by row
    /// ((x*m0 + z*m2) + y*m1) + m3, ((z*m6 + y*m5) + m4*x) + m7, ((m8*x + z*m10) + y*m9) + m11; per row (a, b) =
    /// (m[r,0], m[r,1]): m[r,0] = a*cy + b*sy, m[r,1] = b*cy - a*sy; then with n = -s per row (a, b) = (m[r,0], m[r,2]):
    /// m[r,0] = a*c - b*n, m[r,2] = a*n + b*c; last MatrixApplyRotationA 00409D72 -> 0069F3B0(angle).</summary>
    public static EnbMatrix3D BuildTransformBetweenPoints(System.Numerics.Vector3 p0, System.Numerics.Vector3 p1, float angle)
    {
        float dx = p1.X - p0.X;
        float dy = p1.Y - p0.Y;
        float dz = p1.Z - p0.Z;
        float dy2 = dy * dy;
        float dx2 = dx * dx;
        float sum = dz * dz;
        sum += dx2;
        sum += dy2;
        float len = MathF.Sqrt(sum);
        float lxy = MathF.Sqrt(dx2 + dy2);
        float c, s;
        if (len == 0f || float.IsNaN(len)) { s = 0f; c = 1f; }
        else { s = dz / len; c = lxy / len; }
        float cy, sy;
        if (lxy == 0f || float.IsNaN(lxy)) { sy = 0f; cy = 1f; }
        else { sy = dy / lxy; cy = dx / lxy; }
        var m = Identity;
        float t = p0.X * m.M11;
        t += p0.Z * m.M13;
        t += p0.Y * m.M12;
        m.M14 = t + m.M14;
        t = p0.Z * m.M23;
        t += p0.Y * m.M22;
        t += m.M21 * p0.X;
        m.M24 = t + m.M24;
        t = m.M31 * p0.X;
        t += p0.Z * m.M33;
        t += p0.Y * m.M32;
        m.M34 = t + m.M34;
        RotateZ(ref m.M11, ref m.M12, cy, sy);
        RotateZ(ref m.M21, ref m.M22, cy, sy);
        RotateZ(ref m.M31, ref m.M32, cy, sy);
        float n = -s;
        RotateY(ref m.M11, ref m.M13, c, n);
        RotateY(ref m.M21, ref m.M23, c, n);
        RotateY(ref m.M31, ref m.M33, c, n);
        ApplyRotationA(ref m, angle);
        return m;
    }

    // 008C29B0's first rotation of a row: a*cy + b*sy, then b*cy - a*sy.
    private static void RotateZ(ref float a, ref float b, float cy, float sy)
    {
        float oa = a, ob = b;
        float p = oa * cy;
        a = p + ob * sy;
        float q = ob * cy;
        b = q - oa * sy;
    }

    // 008C29B0's second rotation of a row with n = -s: a*c - b*n, then a*n + b*c.
    private static void RotateY(ref float a, ref float b, float c, float n)
    {
        float oa = a, ob = b;
        float p = oa * c;
        a = p - ob * n;
        float q = oa * n;
        b = q + ob * c;
    }

    /// <summary>MatrixApplyRotationA 0069F3B0(angle) (thunk 00409D72): FSIN / FCOS of the angle, then per row (a, b) =
    /// (m[r,1], m[r,2]): m[r,1] = a*cos + b*sin, m[r,2] = b*cos - a*sin. Both stay extended, as in <see
    /// cref="ApplyRotationB"/>: Math.Sin / Math.Cos stand for them, and each product is rounded once.</summary>
    public static void ApplyRotationA(ref EnbMatrix3D m, float angle)
    {
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        RotateX(ref m.M12, ref m.M13, cos, sin);
        RotateX(ref m.M22, ref m.M23, cos, sin);
        RotateX(ref m.M32, ref m.M33, cos, sin);
    }

    /// <summary>MatrixApplyRotationB 00577940(angle) (thunk 0041886D): c = FCOS, s = FSIN of the float angle, both left
    /// extended (they ignore the 24-bit precision control: Math.Cos / Math.Sin of the double stand for them); per row
    /// (a, b) = (m[r,0], m[r,1]): m[r,0] = b * s + a * c, m[r,1] = b * c - a * s, each product rounded once
    /// (EnbX87.MulToFloat), the sum / difference at 24 bits.</summary>
    public static void ApplyRotationB(ref EnbMatrix3D m, float angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        RotateB(ref m.M11, ref m.M12, c, s);
        RotateB(ref m.M21, ref m.M22, c, s);
        RotateB(ref m.M31, ref m.M32, c, s);
    }

    private static void RotateB(ref float a, ref float b, double c, double s)
    {
        float oa = a, ob = b;
        a = EnbX87.MulToFloat(ob, s) + EnbX87.MulToFloat(oa, c);
        b = EnbX87.MulToFloat(ob, c) - EnbX87.MulToFloat(oa, s);
    }

    private static void RotateX(ref float a, ref float b, double cos, double sin)
    {
        float oa = a, ob = b;
        a = EnbX87.MulToFloat(oa, cos) + EnbX87.MulToFloat(ob, sin);
        b = EnbX87.MulToFloat(ob, cos) - EnbX87.MulToFloat(oa, sin);
    }

    /// <summary>00551270(angle) (thunk 004163B0): FSIN / FCOS of the angle, both left extended; per row (a, c) = (m[r,0], m[r,2]): m[r,0] = a * cos - c * sin, m[r,2] = a
    /// * sin + c * cos, each product rounded once.</summary>
    public static void ApplyRotationC(ref EnbMatrix3D m, float angle)
    {
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        RotateC(ref m.M11, ref m.M13, cos, sin);
        RotateC(ref m.M21, ref m.M23, cos, sin);
        RotateC(ref m.M31, ref m.M33, cos, sin);
    }

    private static void RotateC(ref float a, ref float c, double cos, double sin)
    {
        float oa = a, oc = c;
        a = EnbX87.MulToFloat(oa, cos) - EnbX87.MulToFloat(oc, sin);
        c = EnbX87.MulToFloat(oa, sin) + EnbX87.MulToFloat(oc, cos);
    }

    /// <summary>IsTransformBasisOrthonormal 008C2FC0: the products of rows 0 and 1, 1 and 2, 0 and 2 not above 1e-4 (00AE7840;
    /// one far below 0 passes), then each row's squared length within 1e-4 of 1. An unordered value passes every
    /// test.</summary>
    public readonly bool IsBasisOrthonormal()
    {
        const float eps = 1e-4f;
        if (M23 * M13 + M22 * M12 + M21 * M11 > eps) return false;
        if (M33 * M23 + M32 * M22 + M31 * M21 > eps) return false;
        if (M33 * M13 + M32 * M12 + M31 * M11 > eps) return false;
        if (MathF.Abs(M13 * M13 + M12 * M12 + M11 * M11 - 1f) > eps) return false;
        if (MathF.Abs(M23 * M23 + M22 * M22 + M21 * M21 - 1f) > eps) return false;
        return !(MathF.Abs(M33 * M33 + M32 * M32 + M31 * M31 - 1f) > eps);
    }

    /// <summary>RepairTransformBasisOrResetIdentity 008C3180: row 0 keeps its direction, row 2 = row 0 x row 1, row 1 = row 2 x row
    /// 0, each at length 1; the translation stays. A length below 1e-4 (or unordered) gives the whole identity, translation
    /// 0.</summary>
    public void RepairBasis()
    {
        const float eps = 1e-4f;
        float ax = M11, ay = M12, az = M13;
        float cx = M23 * ay - M22 * az, cy = M21 * az - M23 * ax, cz = M22 * ax - M21 * ay;
        float bx = cy * az - cz * ay, by = cz * ax - cx * az, bz = cx * ay - cy * ax;
        float la = MathF.Sqrt(az * az + ay * ay + ax * ax);
        float lb = MathF.Sqrt(bz * bz + by * by + bx * bx);
        float lc = MathF.Sqrt(cz * cz + cy * cy + cx * cx);
        if (!(la >= eps) || !(lb >= eps) || !(lc >= eps))
        {
            this = Identity;
            return;
        }
        la = 1f / la;
        lb = 1f / lb;
        lc = 1f / lc;
        M11 = la * ax; M12 = la * ay; M13 = la * az;
        M21 = lb * bx; M22 = lb * by; M23 = lb * bz;
        M31 = lc * cx; M32 = lc * cy; M33 = lc * cz;
    }

    /// <summary>008C2BD0: the orthonormal inverse: the rotation transposed and the translation -(R^T t), the rotation by
    /// 008C26C0 on the transposed rows in its asm order (008C26C0..008C270E): row r = (m[r,2] * t.z + m[r,0] * t.x) +
    /// m[r,1] * t.y for rows 1 and 2, (m[0,2] * t.z + m[0,1] * t.y) + t.x * m[0,0] for row 0 (m the transposed basis).</summary>
    public readonly EnbMatrix3D OrthonormalInverse() => new()
    {
        M11 = M11, M12 = M21, M13 = M31, M14 = -((M31 * M34 + M21 * M24) + M14 * M11),
        M21 = M12, M22 = M22, M23 = M32, M24 = -((M32 * M34 + M12 * M14) + M22 * M24),
        M31 = M13, M32 = M23, M33 = M33, M34 = -((M33 * M34 + M13 * M14) + M23 * M24),
    };

    /// <summary>008C26C0(out, v) (from its asm, 008C26C0..008C270E): the rotation of v: ((m13 v.z + m12 v.y) + v.x m11,
    /// (m23 v.z + m21 v.x) + m22 v.y, (m33 v.z + m31 v.x) + m32 v.y).</summary>
    public readonly System.Numerics.Vector3 RotateVector(System.Numerics.Vector3 v) => new(
        M13 * v.Z + M12 * v.Y + v.X * M11,
        M23 * v.Z + M21 * v.X + M22 * v.Y,
        M33 * v.Z + M31 * v.X + M32 * v.Y);

    private static bool Zero(float value) => BitConverter.SingleToInt32Bits(value) == 0;
    private static bool One(float value) => BitConverter.SingleToInt32Bits(value) == 0x3F800000;

    /// <summary>007E6E40(out, a, b): a * b as 3x4 matrices, each element a float sum in the raw's order (rows 0 and 1:
    /// (b0 * a0 + b2 * a2) + b1 * a1; row 2: (b2 * a2 + b1 * a1) + b0 * a0; a number is the row of b and the column of a);
    /// the translation adds a's own last.</summary>
    public static EnbMatrix3D Multiply(in EnbMatrix3D a, in EnbMatrix3D b) => new()
    {
        M11 = b.M11 * a.M11 + b.M31 * a.M13 + b.M21 * a.M12,
        M12 = b.M12 * a.M11 + b.M32 * a.M13 + b.M22 * a.M12,
        M13 = b.M13 * a.M11 + b.M33 * a.M13 + b.M23 * a.M12,
        M14 = b.M14 * a.M11 + b.M34 * a.M13 + b.M24 * a.M12 + a.M14,
        M21 = b.M11 * a.M21 + b.M31 * a.M23 + b.M21 * a.M22,
        M22 = b.M12 * a.M21 + b.M32 * a.M23 + b.M22 * a.M22,
        M23 = b.M13 * a.M21 + b.M33 * a.M23 + b.M23 * a.M22,
        M24 = b.M14 * a.M21 + b.M34 * a.M23 + b.M24 * a.M22 + a.M24,
        M31 = b.M31 * a.M33 + b.M21 * a.M32 + b.M11 * a.M31,
        M32 = b.M32 * a.M33 + b.M22 * a.M32 + b.M12 * a.M31,
        M33 = b.M33 * a.M33 + b.M23 * a.M32 + b.M13 * a.M31,
        M34 = b.M34 * a.M33 + b.M24 * a.M32 + b.M14 * a.M31 + a.M34,
    };

    /// <summary>008C2CD0(a, b, out): a * b as 3x4 matrices (out may be a: a is copied first), each element in the asm's
    /// order with every step a float: ((b0j * ai0 + b2j * ai2) + b1j * ai1), and for the translation column + ai3 last.</summary>
    public static EnbMatrix3D MultiplyTransform(in EnbMatrix3D a, in EnbMatrix3D b)
    {
        static float E(float ai0, float ai1, float ai2, float b0, float b1, float b2) => (b0 * ai0 + b2 * ai2) + b1 * ai1;
        return new EnbMatrix3D
        {
            M11 = E(a.M11, a.M12, a.M13, b.M11, b.M21, b.M31),
            M21 = E(a.M21, a.M22, a.M23, b.M11, b.M21, b.M31),
            M31 = E(a.M31, a.M32, a.M33, b.M11, b.M21, b.M31),
            M12 = E(a.M11, a.M12, a.M13, b.M12, b.M22, b.M32),
            M22 = E(a.M21, a.M22, a.M23, b.M12, b.M22, b.M32),
            M32 = E(a.M31, a.M32, a.M33, b.M12, b.M22, b.M32),
            M13 = E(a.M11, a.M12, a.M13, b.M13, b.M23, b.M33),
            M23 = E(a.M21, a.M22, a.M23, b.M13, b.M23, b.M33),
            M33 = E(a.M31, a.M32, a.M33, b.M13, b.M23, b.M33),
            M14 = E(a.M11, a.M12, a.M13, b.M14, b.M24, b.M34) + a.M14,
            M24 = E(a.M21, a.M22, a.M23, b.M14, b.M24, b.M34) + a.M24,
            M34 = E(a.M31, a.M32, a.M33, b.M14, b.M24, b.M34) + a.M34,
        };
    }

    /// <summary>008C33B0(out, a, b, part): the translation (b - a) * part + a per axis, the rotation between their quaternions (008D2710) by <see cref="Interpolate(System.Numerics.Quaternion, System.Numerics.Quaternion, float)"/>.</summary>
    public static EnbMatrix3D Interpolate(in EnbMatrix3D a, in EnbMatrix3D b, float part)
    {
        var to = EnbParticleEmitterClass.ExtractOrientation(b);
        var m = FromQuaternion(Interpolate(EnbParticleEmitterClass.ExtractOrientation(a), to, part));
        m.M14 = (float)((float)(b.M14 - a.M14) * part) + a.M14;
        m.M24 = (float)((float)(b.M24 - a.M24) * part) + a.M24;
        m.M34 = (float)((float)(b.M34 - a.M34) * part) + a.M34;
        return m;
    }

    /// <summary>InterpolateOrientationQuaternion 008D23C0(out, a, b, part): cos = ((ax * bx + az * bz) + ay * by) + bw * aw, below 0 or no number the second one is turned round. 1 - cos below
    /// 1e-8 (00B0C624) or no number: 1 - part and part. Else theta = acos (00A26B20), and the sines of theta - theta * part and theta * part times 1 / sin(theta), every step stored as a
    /// float.</summary>
    public static System.Numerics.Quaternion Interpolate(System.Numerics.Quaternion a, System.Numerics.Quaternion b, float part)
    {
        float cos = a.X * b.X + a.Z * b.Z;
        cos += a.Y * b.Y;
        cos += b.W * a.W;
        bool turned = !(cos >= 0f);
        if (turned) cos = -cos;
        float first, second;
        if (!((float)(1f - cos) >= 1e-8f))
        {
            first = 1f - part;
            second = part;
        }
        else
        {
            float theta = (float)EnbX87.CrtAcos(cos);
            float inverse = 1f / (float)Math.Sin(theta);
            float to = theta * part, from = theta - to;
            first = (float)Math.Sin(from) * inverse;
            second = (float)Math.Sin(to) * inverse;
        }
        if (turned) second = -second;
        return new System.Numerics.Quaternion(first * a.X + second * b.X, first * a.Y + second * b.Y, first * a.Z + second * b.Z, second * b.W + first * a.W);
    }

    /// <summary>QuaternionToMatrix3x4Basis 008D2C10(q) as a Matrix3D: the rotation of q (x, y, z, w as stored, not
    /// normalized) with no translation, from the shared port of that function.</summary>
    public static EnbMatrix3D FromQuaternion(System.Numerics.Quaternion q)
    {
        var m = EnbNext.Rendering.EnbRetailQuaternionConversions.QuaternionBasis(q);
        // The shared port returns the rows as a System.Numerics matrix's columns.
        return new EnbMatrix3D
        {
            M11 = m.M11, M12 = m.M21, M13 = m.M31, M14 = m.M41,
            M21 = m.M12, M22 = m.M22, M23 = m.M32, M24 = m.M42,
            M31 = m.M13, M32 = m.M23, M33 = m.M33, M34 = m.M43,
        };
    }
}
