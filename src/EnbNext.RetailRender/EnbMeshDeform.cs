using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The rigid skin deform: 008D3260 (points through a 3x4) and 00958B90 (a model's vertices through their bones'
/// pivot transforms).</summary>
public static class EnbMeshDeform
{
    /// <summary>008D3260(out, in, m, count): per point, in the asm's order with every step rounded to float (x87 at 24-bit
    /// precision; float arithmetic gives the same single roundings): x' = ((m2*z + m1*y) + m0*x) + m3,
    /// y' = ((m6*z + m4*x) + m5*y) + m7, z' = ((m10*z + m8*x) + m9*y) + m11. All three are computed before the point is
    /// stored, so out may be in itself (whole points).</summary>
    public static void Transform3x4(Span<Vector3> output, ReadOnlySpan<Vector3> input, in EnbMatrix3D m, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = input[i];
            float x = ((m.M13 * p.Z + m.M12 * p.Y) + m.M11 * p.X) + m.M14;
            float y = ((m.M23 * p.Z + m.M21 * p.X) + m.M22 * p.Y) + m.M24;
            float z = ((m.M33 * p.Z + m.M31 * p.X) + m.M32 * p.Y) + m.M34;
            output[i] = new Vector3(x, y, z);
        }
    }

    /// <summary>The pivot of a vertex. The model and the tree come from files of their own and meet only here, so its number cannot be held against the
    /// tree when it is read; retail reads past the tree's pivots, here it is the root (refused).</summary>
    internal static ref readonly EnbPivotClass Bone(EnbHTreeClass htree, ushort bone) => ref htree.Pivots[bone < htree.PivotCount ? bone : 0];

    /// <summary>00958B90(model, positionsOut, normalsOut, htree): n = the model's vertex count (+0x28); the positions (+0x30),
    /// normals (+0x34) and bone indices (+0x40, u16) taken in runs of consecutive vertices with one bone; per run the bone's
    /// pivot transform (htree +0x14 + bone * 0xB0 + 0x48) copied, the positions through 008D3260, then the copy's
    /// translation (m3, m7, m11) set to 0 and the normals through 008D3260 (not renormalised).</summary>
    public static void DeformRigid(EnbMeshModelClass model, Span<Vector3> positionsOut, Span<Vector3> normalsOut, EnbHTreeClass htree)
    {
        int n = model.VertexCount;
        Span<Vector3> positions = model.Positions;
        Span<Vector3> normals = model.Normals;
        Span<ushort> bones = model.VertexInfluences;
        int start = 0;
        while (start < n)
        {
            ushort bone = bones[start];
            EnbMatrix3D m = Bone(htree, bone).Transform;
            int end = start;
            while (end < n && bones[end] == bone) end++;
            int run = end - start;
            Transform3x4(positionsOut[start..], positions[start..], m, run);
            m.M14 = 0f;
            m.M24 = 0f;
            m.M34 = 0f;
            Transform3x4(normalsOut[start..], normals[start..], m, run);
            start = end;
        }
    }
}
