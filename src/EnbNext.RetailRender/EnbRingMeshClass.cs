using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>One RingRenderObjClass LOD mesh (0x38 bytes of the static table BFA980, levels 1..20): +0 the size, +4 the
/// segment count, +8 the face count (2 * segments), +0xC the texture tiling the UVs were last written for, +0x10 / +0x18
/// the inner and outer radii the positions were last scaled to, +0x20 the vertex count (2 * segments + 2), +0x24 the
/// positions, +0x28 the unit circle, +0x2C the normals, +0x30 the UVs, +0x34 the faces. The table lives in BSS, so the
/// tiling and both cached radii start at 0.</summary>
public sealed class EnbRingMeshClass
{
    /// <summary>00AE9B28 (6.2831855).</summary>
    private static readonly float TwoPi = BitConverter.UInt32BitsToSingle(0x40C90FDB);

    public float Size;
    public int Segments;
    public int FaceCount;
    public int TextureTiling;
    public Vector2 InnerRadius;
    public Vector2 OuterRadius;
    public int VertexCount;
    public Vector3[] Positions = [];
    public Vector2[] Circle = [];
    public Vector3[] Normals = [];
    public Vector2[] UVs = [];
    public ushort[] Faces = [];

    /// <summary>00913980: the five arrays freed.</summary>
    public void Free()
    {
        Positions = [];
        Circle = [];
        Normals = [];
        UVs = [];
        Faces = [];
    }

    /// <summary>00913730(size, segments) (asm 009137F7..0091392F): the arrays freed and reallocated; the angle step
    /// 2pi / segments and the u step tiling (+0xC) / segments, both stored as floats. Per vertex pair (angle and u start at
    /// 0, both float accumulators): s = FSIN(angle) stored as a float, x = -s (FCHS), y = FCOS(angle) stored as a float;
    /// both vertices and circle entries (x, y), z 0; the normals (0, 0, 1); UVs (u, 0) and (u, 1). Face i is (i, i + 1,
    /// i + 2).</summary>
    public void Generate(float size, int segments)
    {
        Free();
        Segments = segments;
        Size = size;
        FaceCount = segments * 2;
        VertexCount = segments * 2 + 2;
        Positions = new Vector3[VertexCount];
        Circle = new Vector2[VertexCount];
        Normals = new Vector3[VertexCount];
        UVs = new Vector2[VertexCount];
        Faces = new ushort[FaceCount * 3];
        float angleStep = TwoPi / Segments;
        float uStep = (float)TextureTiling / Segments;
        float u = 0f;
        float angle = 0f;
        for (int i = 0; i < VertexCount; i += 2)
        {
            float s = (float)Math.Sin(angle);
            float x = -s;
            float y = (float)Math.Cos(angle);
            Circle[i] = new Vector2(x, y);
            Positions[i] = new Vector3(x, y, 0f);
            Circle[i + 1] = new Vector2(x, y);
            Positions[i + 1] = new Vector3(x, y, 0f);
            Normals[i] = new Vector3(0f, 0f, 1f);
            Normals[i + 1] = new Vector3(0f, 0f, 1f);
            UVs[i] = new Vector2(u, 0f);
            UVs[i + 1] = new Vector2(u, 1f);
            u = u + uStep;
            angle = angle + angleStep;
        }
        for (int i = 0; i < FaceCount; i++)
        {
            Faces[i * 3] = (ushort)i;
            Faces[i * 3 + 1] = (ushort)(i + 1);
            Faces[i * 3 + 2] = (ushort)(i + 2);
        }
    }

    /// <summary>00913610(inner, outer): when inner differs from +0x10 (y compared first), every even vertex = (circle.x *
    /// inner.x, circle.y * inner.y, 0) and +0x10 = inner; when outer differs from +0x18, every odd vertex likewise with
    /// outer and +0x18 = outer.</summary>
    public void ScaleTo(Vector2 inner, Vector2 outer)
    {
        if (inner.Y != InnerRadius.Y || inner.X != InnerRadius.X)
        {
            for (int i = 0; i < VertexCount; i += 2)
                Positions[i] = new Vector3(Circle[i].X * inner.X, Circle[i].Y * inner.Y, 0f);
            InnerRadius = inner;
        }
        if (outer.Y != OuterRadius.Y || outer.X != OuterRadius.X)
        {
            for (int i = 1; i < VertexCount; i += 2)
                Positions[i] = new Vector3(Circle[i].X * outer.X, Circle[i].Y * outer.Y, 0f);
            OuterRadius = outer;
        }
    }

    /// <summary>00911B30's tiling step (asm 00911C1E..00911C9E): +0xC = tiling; step = (float)tiling / (float)segments
    /// stored as a float; u from 0.0 on the x87 stack, per pair (u, 0) and (u, 1), then u + step.</summary>
    public void ApplyTiling(int tiling)
    {
        TextureTiling = tiling;
        float step = (float)tiling / Segments;
        float u = 0f;
        for (int i = 0; i < VertexCount; i += 2)
        {
            UVs[i] = new Vector2(u, 0f);
            UVs[i + 1] = new Vector2(u, 1f);
            u = u + step;
        }
    }
}
