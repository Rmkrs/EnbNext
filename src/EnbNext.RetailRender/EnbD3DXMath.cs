using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The statically linked D3DX helpers the sorting renderer calls, with retail's float summation order (x87 at
/// 24-bit precision: every step rounds to float). Matrix element [i, j] is float i*4 + j of the D3D matrix.</summary>
public static class EnbD3DXMath
{
    /// <summary>008E5FFC(out, a, b) = a * b: per element (asm 008E6093..008E60C0) p0 = a[i,0]*b[0,j], p1 = a[i,1]*b[1,j],
    /// p2 = a[i,2]*b[2,j], p3 = a[i,3]*b[3,j], out[i,j] = (p0 + p2) + (p1 + p3). Retail goes through a copy when out
    /// aliases b; the port returns a new matrix, so aliasing cannot arise.</summary>
    public static Matrix4x4 MatrixMultiply(in Matrix4x4 a, in Matrix4x4 b)
    {
        var r = new Matrix4x4();
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                float p0 = a[i, 0] * b[0, j];
                float p1 = a[i, 1] * b[1, j];
                float p2 = a[i, 2] * b[2, j];
                float p3 = a[i, 3] * b[3, j];
                float s02 = p0 + p2;
                float s13 = p1 + p3;
                r[i, j] = s02 + s13;
            }
        }
        return r;
    }

    /// <summary>008E5971(out, v, m), the point transform to a 4-vector: out[j] = ((x*m[0,j] + y*m[1,j]) + z*m[2,j]) +
    /// m[3,j] (asm 008E597D..008E59E8).</summary>
    public static Vector4 Vec3Transform(Vector3 v, in Matrix4x4 m)
    {
        var r = new Vector4();
        for (int j = 0; j < 4; j++)
        {
            float x = v.X * m[0, j];
            float y = v.Y * m[1, j];
            float z = v.Z * m[2, j];
            float s = x + y;
            s += z;
            s += m[3, j];
            r[j] = s;
        }
        return r;
    }
}
