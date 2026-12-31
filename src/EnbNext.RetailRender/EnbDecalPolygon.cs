using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The clip polygon Add_Decal 009B7250 works in: two SimpleDynVecClass&lt;Vector3&gt; members, +0x00 the
/// positions and +0x10 the normals (0x10 bytes each: vtable, +4 the data, +8 the capacity, +0xC the count). Retail keeps
/// two of them as globals: 00C0CB88 (positions 00C0CB88, normals 00C0CB98) and 00C0CBA8 (00C0CBA8 / 00C0CBB8); the four
/// box planes clip from one into the other and back.</summary>
public sealed class EnbDecalPolygon
{
    /// <summary>00C0CB88.</summary>
    public static readonly EnbDecalPolygon ClipA = new();
    /// <summary>00C0CBA8.</summary>
    public static readonly EnbDecalPolygon ClipB = new();

    /// <summary>+0x00.</summary>
    public EnbHeapSimpleDynVec<Vector3> Positions;
    /// <summary>+0x10.</summary>
    public EnbHeapSimpleDynVec<Vector3> Normals;

    // The front test of 009B6460 (FCOMP with TEST AH,0x41: only an ordered "above" is in front):
    // ((p.y * n.y + p.z * n.z) + p.x * n.x) > d.
    private static bool InFront(Vector3 p, Vector4 plane)
    {
        float dot = p.Y * plane.Y + p.Z * plane.Z;
        dot += p.X * plane.X;
        return dot > plane.W;
    }

    /// <summary>009B6460(plane, dest), in its order: dest's positions and normals emptied (009955E0 without the
    /// shrink). Nothing more unless this polygon has more than two vertices. The previous vertex starts as the last one,
    /// the current as 0; for as many steps as the vertex count each vertex is in front when ((p.y * n.y + p.z * n.z) +
    /// p.x * n.x) is above d (unordered is behind). Both in front: the current position and normal appended (00995570).
    /// Previous in front only: when den = ((c.x - p.x) * n.x + (c.y - p.y) * n.y) + (c.z - p.z) * n.z is neither 0.0f
    /// nor unordered (TEST AH,0x40), t = -(((n.x * p.x + p.z * n.z) + p.y * n.y) - d) / den; the crossing ((c - p) * t)
    /// + p per component for the position and for the normal appended. Current in front only: den = ((c.y - p.y) * n.y +
    /// (c.x - p.x) * n.x) + (c.z - p.z) * n.z, t = -(((p.z * n.z + p.y * n.y) + n.x * p.x) - d) / den, the crossing
    /// appended (its position through the inline growth 00963CF0, its normal through 00995570), then the current
    /// position and normal (inline). A zero denominator leaves t as the last crossing of this call left it; before the
    /// first, nothing in the call has written retail's slot ([ESP+0x10]): 0. The index steps by one modulo the
    /// count.</summary>
    public void Clip(Vector4 plane, EnbDecalPolygon dest)
    {
        dest.Positions.Reset(false);
        dest.Normals.Reset(false);
        int count = Positions.Count;
        if (count <= 2) return;
        int prev = count - 1;
        bool prevIn = InFront(Positions[prev], plane);
        float t = 0f;
        int cur = 0;
        for (int step = 0; step < Positions.Count; step++)
        {
            var c = Positions[cur];
            bool curIn = InFront(c, plane);
            if (prevIn)
            {
                if (curIn)
                {
                    dest.Positions.Add(c);
                    dest.Normals.Add(Normals[cur]);
                }
                else
                {
                    var p = Positions[prev];
                    float den = (c.X - p.X) * plane.X + (c.Y - p.Y) * plane.Y;
                    den += (c.Z - p.Z) * plane.Z;
                    if (!(den == 0f || float.IsNaN(den)))
                    {
                        float num = plane.X * p.X + p.Z * plane.Z;
                        num += p.Y * plane.Y;
                        t = -(num - plane.W) / den;
                    }
                    dest.Positions.Add(Lerp(p, c, t));
                    dest.Normals.Add(Lerp(Normals[prev], Normals[cur], t));
                }
            }
            else if (curIn)
            {
                var p = Positions[prev];
                float den = (c.Y - p.Y) * plane.Y + (c.X - p.X) * plane.X;
                den += (c.Z - p.Z) * plane.Z;
                if (!(den == 0f || float.IsNaN(den)))
                {
                    float num = p.Z * plane.Z + p.Y * plane.Y;
                    num += plane.X * p.X;
                    t = -(num - plane.W) / den;
                }
                dest.Positions.Add(Lerp(p, c, t));
                dest.Normals.Add(Lerp(Normals[prev], Normals[cur], t));
                dest.Positions.Add(Positions[cur]);
                dest.Normals.Add(Normals[cur]);
            }
            prev = cur;
            cur = (cur + 1) % Positions.Count;
            prevIn = curIn;
        }
    }

    // ((c - p) * t) + p per component, each step a float.
    private static Vector3 Lerp(Vector3 p, Vector3 c, float t)
    {
        float x = (c.X - p.X) * t;
        float y = (c.Y - p.Y) * t;
        float z = (c.Z - p.Z) * t;
        return new Vector3(x + p.X, y + p.Y, z + p.Z);
    }
}
