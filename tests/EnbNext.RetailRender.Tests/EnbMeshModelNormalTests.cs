using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>0092C220: the mesh model's vt+0x10 recomputes its normals from the triangle planes, through the
/// shade-index map when there is one, then 008D37F0 normalises them; 0092C680 runs it under Bits 0x4.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshModelNormalTests
{
    // A bent quad: two triangles whose planes differ.
    private static EnbMeshModelClass Quad(uint[]? map) => new()
    {
        VertexCount = 4,
        PolygonCount = 2,
        PolygonIndices = [0, 1, 2, 0, 2, 3],
        Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(1f, 1f, 1f), new(0f, 1f, 0f)],
        Normals = [new(9f, 9f, 9f), new(9f, 9f, 9f), new(9f, 9f, 9f), new(9f, 9f, 9f)],
        ShadeIndices = map is null ? default : [.. map],
        Bits = EnbMeshModelBits.RecomputeNormals,
    };

    // 008D37F0's step from its asm: (x*x + y*y) + z*z, then each component times 00447C40's factor.
    private static Vector3 N(Vector3 n)
    {
        float len = (n.X * n.X + n.Y * n.Y) + n.Z * n.Z;
        if (len == 0f) return n;
        double k = EnbCollisionMath.InvSqrt(len);
        return new Vector3((float)(k * n.X), (float)(k * n.Y), (float)(k * n.Z));
    }

    private static (Vector3 P0, Vector3 P1) Planes(EnbMeshModelClass model)
    {
        var planes = new Vector4[2];
        model.ComputePlaneEquations(planes);
        return (new Vector3(planes[0].X, planes[0].Y, planes[0].Z), new Vector3(planes[1].X, planes[1].Y, planes[1].Z));
    }

    [Fact]
    public void EachVertexSumsItsTrianglesPlanes()
    {
        var model = Quad(null);
        var (p0, p1) = Planes(model);
        var normals = model.GetNormals()!;
        Assert.Equal(N(Vector3.Zero + p0 + p1), normals[0]);
        Assert.Equal(N(Vector3.Zero + p0), normals[1]);
        Assert.Equal(N(Vector3.Zero + p0 + p1), normals[2]);
        Assert.Equal(N(Vector3.Zero + p1), normals[3]);
        Assert.Equal(0u, (uint)(model.Bits & EnbMeshModelBits.RecomputeNormals));
        // Without the bit nothing is recomputed.
        normals[1] = new Vector3(7f, 7f, 7f);
        Assert.Equal(new Vector3(7f, 7f, 7f), model.GetNormals()![1]);
    }

    [Fact]
    public void TheShadeIndexMapSharesAndNormalisesTwice()
    {
        // Vertex 2 shades as vertex 0.
        var model = Quad([0, 1, 0, 3]);
        var (p0, p1) = Planes(model);
        var normals = model.GetNormals()!;
        var shared = N(N(((Vector3.Zero + p0) + p0) + p1 + p1));
        Assert.Equal(shared, normals[0]);
        Assert.Equal(N(N(Vector3.Zero + p0)), normals[1]);
        Assert.Equal(shared, normals[2]);
        Assert.Equal(N(N(Vector3.Zero + p1)), normals[3]);
    }

    [Fact]
    public void NoTrianglesOrNoVerticesChangeNothing()
    {
        var model = Quad(null);
        model.PolygonCount = 0;
        Assert.Equal(new Vector3(9f, 9f, 9f), model.GetNormals()![0]);
        Assert.NotEqual(0u, (uint)(model.Bits & EnbMeshModelBits.RecomputeNormals));
    }
}
