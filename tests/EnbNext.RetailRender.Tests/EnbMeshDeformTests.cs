using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshDeformTests
{
    private sealed class TreeHolder(EnbHTreeClass? tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private static EnbMatrix3D Matrix(params float[] m) => new()
    {
        M11 = m[0], M12 = m[1], M13 = m[2], M14 = m[3],
        M21 = m[4], M22 = m[5], M23 = m[6], M24 = m[7],
        M31 = m[8], M32 = m[9], M33 = m[10], M34 = m[11],
    };

    private static EnbHTreeClass Tree(params EnbMatrix3D[] transforms) => new EnbHTreeClass().SetPivots(transforms.Select((t, i) => new EnbTestPivot { Index = i, Transform = t }).ToArray());

    // 008D3260 for one point, each float step in the asm's order.
    private static Vector3 Reference(in EnbMatrix3D m, Vector3 p)
    {
        float x = m.M13 * p.Z; x += m.M12 * p.Y; x += m.M11 * p.X; x += m.M14;
        float y = m.M23 * p.Z; y += m.M21 * p.X; y += m.M22 * p.Y; y += m.M24;
        float z = m.M33 * p.Z; z += m.M31 * p.X; z += m.M32 * p.Y; z += m.M34;
        return new Vector3(x, y, z);
    }

    [Fact]
    public void TheTransformSumsInTheAsmOrder()
    {
        float tiny = MathF.ScaleB(1f, -24);
        var m = Matrix(1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 1, 0);
        var p = new Vector3(1f, tiny, tiny);
        Span<Vector3> output = stackalloc Vector3[1];
        EnbMeshDeform.Transform3x4(output, [p], m, 1);
        // z + y first keeps both halves of an ulp: 1 + 2^-23. Summing x first loses them.
        Assert.Equal(1f + MathF.ScaleB(1f, -23), output[0].X);
        Assert.Equal(1f, (1f * p.X + 1f * p.Y) + 1f * p.Z);
        // y' adds x before y: (z + x) + y = (2^-24 + 1) + 2^-24 = 1.
        Assert.Equal(1f, output[0].Y);
        Assert.Equal(Reference(m, p), output[0]);
    }

    [Fact]
    public void ARotatedAndTranslatedBoneMatchesTheFloatReference()
    {
        float c = MathF.Cos(0.7f), s = MathF.Sin(0.7f);
        var m = Matrix(c, -s, 0, 10.25f, s, c, 0, -3.5f, 0, 0, 1, 0.125f);
        Vector3[] points = [new(1.1f, 2.3f, -0.7f), new(-5.5f, 0.3f, 9.9f)];
        var output = new Vector3[2];
        EnbMeshDeform.Transform3x4(output, points, m, 2);
        Assert.Equal(Reference(m, points[0]), output[0]);
        Assert.Equal(Reference(m, points[1]), output[1]);
    }

    [Fact]
    public void TheTransformMayWriteOverItsInput()
    {
        var m = Matrix(0, 1, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0);
        Vector3[] points = [new(1, 2, 3)];
        EnbMeshDeform.Transform3x4(points, points, m, 1);
        Assert.Equal(new Vector3(2, 3, 1), points[0]);
    }

    private static EnbMeshModelClass Model() => new()
    {
        VertexCount = 4,
        Positions = [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(1, 1, 1)],
        Normals = [new(0, 0, 1), new(0, 0, 1), new(1, 0, 0), new(0, 1, 0)],
        VertexInfluences = [1, 1, 0, 1],
    };

    [Fact]
    public void RunsOfOneBoneUseThatPivotAndNormalsSkipTheTranslation()
    {
        var tree = Tree(Matrix(1, 0, 0, 100, 0, 1, 0, 200, 0, 0, 1, 300), Matrix(2, 0, 0, 5, 0, 2, 0, 6, 0, 0, 2, 7));
        var positions = new Vector3[4];
        var normals = new Vector3[4];
        EnbMeshDeform.DeformRigid(Model(), positions, normals, tree);
        Assert.Equal([new(7, 6, 7), new(5, 8, 7), new(100, 200, 301), new(7, 8, 9)], positions);
        // Scaled by the bone, not renormalised, no translation.
        Assert.Equal([new(0, 0, 2), new(0, 0, 2), new(1, 0, 0), new(0, 2, 0)], normals);
        // The pivot keeps its translation.
        Assert.Equal(5f, tree.Pivots[1].Transform.M14);
    }

    [Fact]
    public void TheMeshDeformsThroughItsContainersTree()
    {
        var tree = Tree(Matrix(1, 0, 0, 1, 0, 1, 0, 1, 0, 0, 1, 1), Matrix(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0));
        var mesh = new EnbMeshClass { Model = Model(), Container = new TreeHolder(tree) };
        var positions = new Vector3[4];
        var normals = new Vector3[4];
        mesh.DeformUsingParentHierarchy(positions, normals);
        Assert.Equal(new Vector3(1, 1, 2), positions[2]);
        Assert.Equal(new Vector3(1, 1, 1), positions[3]);
        mesh.Container = new TreeHolder(null);
        Assert.ThrowsAny<Exception>(() => mesh.DeformUsingParentHierarchy(positions, normals)); // 0093EF80 uses the null tree blind
    }
}
