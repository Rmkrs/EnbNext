using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>FrustumClass (CameraClass +0xC8 and +0x1D0), built by 008DD7A0: +0x00 the transform, +0x30 six planes
/// {normal, d} at stride 0x10, +0x90 eight corners in world space, +0xF0 / +0xFC the corners' box.</summary>
public sealed class EnbFrustumClass
{
    /// <summary>DAT_00B0C9C8 = 1e-6f (bits 0x358637BD), the tolerance 008E2000 compares against.</summary>
    public static float Epsilon = 1e-6f;

    /// <summary>+0x00..+0x2C.</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x30..+0x8C: (normal x, y, z, d).</summary>
    public Vector4[] Planes = new Vector4[6];

    /// <summary>008E3470: s = ((nz * cz + ny * cy) + nx * cx) - d in float, in that order (plane {nx, ny, nz, d}); s &gt; r
    /// gives 1 (outside), s &lt; -r gives 2 (inside), anything else 8 (overlap). A NaN s fails the first compare and, with
    /// FCOMPP's unordered C0, takes the second branch: 2.</summary>
    public static int TestPlaneSphere(Vector4 plane, in EnbSphereClass sphere)
    {
        var c = sphere.Center;
        float s = plane.Z * c.Z;
        s += plane.Y * c.Y;
        s += plane.X * c.X;
        s -= plane.W;
        float r = sphere.Radius;
        if (s > r) return 1;
        if (!(s >= -r)) return 2;
        return 8;
    }

    /// <summary>008E1FB0: the six planes (+0x30, stride 16) in order through 008E3470; a plane giving 1 returns 1 at once,
    /// the rest are OR-ed: all 2 gives 2 (inside), else 8 (overlap).</summary>
    public int TestSphere(in EnbSphereClass sphere)
    {
        int all = 0;
        for (int i = 0; i < 6; i++)
        {
            int r = TestPlaneSphere(Planes[i], sphere);
            if (r == 1) return 1;
            all |= r;
        }
        return all == 2 ? 2 : 8;
    }
    /// <summary>+0x90..+0xEC: near 0..3, far 4..7.</summary>
    public Vector3[] Corners = new Vector3[8];
    /// <summary>+0xF0: the corners' minimum.</summary>
    public Vector3 BoundsMin;
    /// <summary>+0xFC: the corners' maximum.</summary>
    public Vector3 BoundsMax;

    /// <summary>008DD7A0(transform, view-plane min, max (camera +0xA0 / +0xA8), -znear, -zfar), as its decompile
    /// does it, the sums in the raw's order. DAT_00AE7244 is 0.0f.</summary>
    public void Build(in EnbMatrix3D transform, Vector2 viewPlaneMin, Vector2 viewPlaneMax, float negZNear, float negZFar)
    {
        Transform = transform;
        MakeCorners(Corners, in transform, viewPlaneMin, viewPlaneMax, negZNear, negZFar);
        var c = Corners;
        Planes[0] = Plane(0, c[0], c[1] - c[0], c[3] - c[0]);
        Planes[1] = Plane(1, c[0], c[4] - c[0], c[5] - c[0]);
        Planes[2] = Plane(2, c[0], c[2] - c[0], c[6] - c[0]);
        Planes[3] = Plane(3, c[2], c[3] - c[2], c[7] - c[2]);
        Planes[4] = Plane(4, c[1], c[5] - c[1], c[7] - c[1]);
        Planes[5] = Plane(5, c[4], c[6] - c[4], c[7] - c[4]);
        MakeBox(c, out BoundsMin, out BoundsMax);
    }

    /// <summary>What 008DD7A0 puts into +0xF0 and +0xFC, for one who asks for the box alone (006B9BF0): the same corners, on the stack.</summary>
    public static void BoxOf(in EnbMatrix3D transform, Vector2 viewPlaneMin, Vector2 viewPlaneMax, float negZNear, float negZFar, out Vector3 min, out Vector3 max)
    {
        Span<Vector3> corners = stackalloc Vector3[8];
        MakeCorners(corners, in transform, viewPlaneMin, viewPlaneMax, negZNear, negZFar);
        MakeBox(corners, out min, out max);
    }

    private static void MakeCorners(Span<Vector3> corners, in EnbMatrix3D m, Vector2 viewPlaneMin, Vector2 viewPlaneMax, float negZNear, float negZFar)
    {
        if (0f < negZNear && 0f < negZFar) { negZNear = -negZNear; negZFar = -negZFar; }
        // Near corners at +0x90/+0x9C/+0xA8/+0xB4, far at +0xC0/+0xCC/+0xD8/+0xE4: (x, y, 1) times the depth.
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? viewPlaneMin.X : viewPlaneMax.X, y = i < 2 ? viewPlaneMax.Y : viewPlaneMin.Y;
            corners[i] = new Vector3(negZNear * x, negZNear * y, negZNear * 1f);
            corners[i + 4] = new Vector3(negZFar * x, negZFar * y, negZFar * 1f);
        }
        for (int i = 0; i < 8; i++)
        {
            var p = corners[i];
            corners[i] = new Vector3(
                p.Y * m.M12 + p.X * m.M11 + p.Z * m.M13 + m.M14,
                p.X * m.M21 + p.Z * m.M23 + p.Y * m.M22 + m.M24,
                p.X * m.M31 + p.Z * m.M33 + p.Y * m.M32 + m.M34);
        }
    }

    private static void MakeBox(ReadOnlySpan<Vector3> c, out Vector3 min, out Vector3 max)
    {
        min = max = c[0];
        for (int i = 1; i < 8; i++)
        {
            // Below or no number (TEST AH,0x1); the maximum strictly above (TEST AH,0x41).
            if (!(c[i].X >= min.X)) min.X = c[i].X;
            if (max.X < c[i].X) max.X = c[i].X;
            if (!(c[i].Y >= min.Y)) min.Y = c[i].Y;
            if (max.Y < c[i].Y) max.Y = c[i].Y;
            if (!(c[i].Z >= min.Z)) min.Z = c[i].Z;
            if (max.Z < c[i].Z) max.Z = c[i].Z;
        }
    }

    private static float LengthXZY(Vector3 n) => n.X * n.X + n.Z * n.Z + n.Y * n.Y;
    /// <summary>The sum of plane 1: z*z + y*y + x*x.</summary>
    private static float LengthZYX(Vector3 n) => n.Z * n.Z + n.Y * n.Y + n.X * n.X;

    /// <summary>004481E0: the vector normalised in place: the length sum x*x + y*y + z*z in float (raw), nothing when it is
    /// 0.0f, otherwise each component times the 00447C40 result, stored as float.</summary>
    public static Vector3 Normalize(Vector3 v)
    {
        float length2 = v.X * v.X + v.Y * v.Y + v.Z * v.Z;
        if (length2 == 0f) return v;
        double scale = EnbCollisionMath.InvSqrt(length2);
        return new Vector3((float)(scale * v.X), (float)(scale * v.Y), (float)(scale * v.Z));
    }

    /// <summary>One plane of 008DD7A0: n = e2 x e1 (as the decompile writes it); all zero gives (0, 0, 1, 0); otherwise n
    /// is scaled by EnbCollisionMath.InvSqrt(|n|^2) (00447C40; plane 5 goes through 004481E0) and d is n . corner; the order of both sums is
    /// the raw's for each plane, which the decompile does not show.</summary>
    private static Vector4 Plane(int plane, Vector3 c, Vector3 e1, Vector3 e2)
    {
        var n = new Vector3(e2.Y * e1.Z - e2.Z * e1.Y, e2.Z * e1.X - e1.Z * e2.X, e1.Y * e2.X - e2.Y * e1.X);
        if (n.X == 0f && n.Y == 0f && n.Z == 0f) return new Vector4(0f, 0f, 1f, 0f);
        float length2 = plane == 5 ? n.X * n.X + n.Y * n.Y + n.Z * n.Z : plane == 1 ? LengthZYX(n) : LengthXZY(n);
        if (length2 != 0f)
        {
            double scale = EnbCollisionMath.InvSqrt(length2);
            n = new Vector3((float)(scale * n.X), (float)(scale * n.Y), (float)(scale * n.Z));
        }
        return new Vector4(n, plane switch
        {
            1 => n.Z * c.Z + n.Y * c.Y + n.X * c.X,
            2 => n.Y * c.Y + n.X * c.X + n.Z * c.Z,
            3 => n.Y * c.Y + n.Z * c.Z + n.X * c.X,
            _ => n.Z * c.Z + n.X * c.X + n.Y * c.Y, // 0 and 4; 5 begins with x, which is the same sum
        });
    }


    /// <summary>008E2000(frustum, box): per plane the extent signed by the normal's sign bits; the nearest corner in front
    /// (n.p - d &gt; ε) returns 1 (outside); otherwise 2 (inside) when every far corner is below -ε, else 8.</summary>
    public int TestBox(in EnbAABoxClass box)
    {
        uint mask = 0;
        for (int i = 0; i < 6; i++)
        {
            var plane = Planes[i];
            float ex = float.IsNegative(plane.X) ? -box.Extent.X : box.Extent.X;
            float ey = float.IsNegative(plane.Y) ? -box.Extent.Y : box.Extent.Y;
            float ez = float.IsNegative(plane.Z) ? -box.Extent.Z : box.Extent.Z;
            float near = (-ez + box.Center.Z) * plane.Z + (-ex + box.Center.X) * plane.X + (-ey + box.Center.Y) * plane.Y - plane.W;
            if (Epsilon < near) return 1;
            float far = (ey + box.Center.Y) * plane.Y + (ez + box.Center.Z) * plane.Z + (ex + box.Center.X) * plane.X - plane.W;
            mask |= Epsilon < far || -Epsilon <= far ? 8u : 2u;
        }
        return mask != 2 ? 8 : 2;
    }
}
