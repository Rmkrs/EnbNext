using System.Numerics;

namespace EnbNext.RetailRender;

public static partial class EnbCollisionMath
{
    /// <summary>LineSegClass Find_Intersection 008DE690(other, p1, fraction1, p2, fraction2) (thiscall, RET 0x14): where the
    /// two endless lines come nearest to each other. With u, v the directions (+0x24) and w = other.P0 - P0: n = u x v, t1 = ((w x
    /// v). n) / (n. n); with the parts swapped t2. Either n. n equal to 0 or unordered (TEST AH,0x40: parallel lines) -> false and
    /// nothing written. p1 = t1 * u + P0, p2 = t2 * v + other.P0, fraction1 = t1 / this Length (+0x30). Retail divides the second
    /// fraction by this length too; its caller 00969CA0 passes null for it, so it is left out.</summary>
    public static bool FindIntersection(in EnbLineSegClass self, in EnbLineSegClass other, out Vector3 p1, ref float fraction1, out Vector3 p2)
    {
        Vector3 u = self.Direction, v = other.Direction, a = self.P0, b = other.P0;
        p1 = default;
        p2 = default;

        float nx = (u.Y * v.Z) - (u.Z * v.Y);
        float ny = (u.Z * v.X) - (v.Z * u.X);
        float nz = (u.X * v.Y) - (u.Y * v.X);
        float cx = ((b.Y - a.Y) * v.Z) - ((b.Z - a.Z) * v.Y);
        float cy = ((b.Z - a.Z) * v.X) - ((b.X - a.X) * v.Z);
        float cz = ((b.X - a.X) * v.Y) - ((b.Y - a.Y) * v.X);
        float d1 = ((nz * nz) + (ny * ny)) + (nx * nx);

        float mx = (v.Y * u.Z) - (v.Z * u.Y);
        float my = (v.Z * u.X) - (u.Z * v.X);
        float mz = (u.Y * v.X) - (v.Y * u.X);
        float ex = ((a.Y - b.Y) * u.Z) - ((a.Z - b.Z) * u.Y);
        float ey = ((a.Z - b.Z) * u.X) - ((a.X - b.X) * u.Z);
        float ez = ((a.X - b.X) * u.Y) - ((a.Y - b.Y) * u.X);
        float d2 = ((mz * mz) + (my * my)) + (mx * mx);

        if (d1 == 0f || float.IsNaN(d1)) return false;
        if (d2 == 0f || float.IsNaN(d2)) return false;
        float t1 = (((cz * nz) + (cy * ny)) + (cx * nx)) / d1;
        float t2 = (((ez * mz) + (ey * my)) + (ex * mx)) / d2;
        p1 = new Vector3((t1 * u.X) + a.X, (t1 * u.Y) + a.Y, (t1 * u.Z) + a.Z);
        p2 = new Vector3((t2 * v.X) + b.X, (t2 * v.Y) + b.Y, (t2 * v.Z) + b.Z);
        fraction1 = t1 / self.Length;
        return true;
    }
}
