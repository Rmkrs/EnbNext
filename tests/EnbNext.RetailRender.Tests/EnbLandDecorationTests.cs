using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>0047C6A0: a decoration mesh appended to the vertex and index vectors, with the MSVC 6 vector growth
/// of 0047DE10 / 0047E150. Expected values are worked by hand in the asm's float order.</summary>
public sealed class EnbLandDecorationTests
{
    private static EnbMeshClass Mesh(Vector3[] positions, ushort[]? triangles, Vector3[]? normals = null, Vector2[]? uvs = null)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = positions.Length,
            PolygonCount = triangles is null ? 0 : triangles.Length / 3,
            PolygonIndices = triangles is null ? default : [.. triangles],
            Positions = [.. positions],
            Normals = normals is null ? default : [.. normals],
        };
        model.CurrentMaterial.UVSetIndex[0] = uvs is null ? -1 : 1;
        model.CurrentMaterial.UVArrays[1] = EnbShareBuffer.CreateHashed(uvs);
        return new EnbMeshClass { Model = model };
    }

    // 90 degrees about z, then (10, 20, 30).
    private static readonly EnbMatrix3D Turn = new() { M12 = -1f, M14 = 10f, M21 = 1f, M24 = 20f, M33 = 1f, M34 = 30f };

    [Fact]
    public void VerticesAreScaledTransformedAndIndicesOffset()
    {
        var mesh = Mesh([new(1, 2, 3), new(4, 5, 6), new(0, 0, 0)], [0, 2, 1],
            [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)], [new(0.5f, 0.25f), new(1f, 0f), new(0f, 1f)]);
        var vertices = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationVertex>();
        var indices = new EnbNext.RetailMath.EnbHeapVector<ushort>();
        Assert.Equal(2, EnbLandDecorations.AppendMesh(mesh, ref vertices, ref indices, 5, Turn, 2f));
        Assert.Equal(3, vertices.Count);
        // (2, 4, 6): x = (6 * 0 + 4 * -1) + 2 * 0 + 10, y = (2 * 1 + 6 * 0) + 4 * 0 + 20, z = 6 + 30.
        Assert.Equal(new Vector3(6f, 22f, 36f), vertices[0].Position);
        Assert.Equal(new Vector3(0f, 1f, 0f), vertices[0].Normal);
        Assert.Equal(new Vector2(0.5f, 0.25f), vertices[0].UV);
        Assert.Equal(new Vector3(0f, 28f, 42f), vertices[1].Position);
        Assert.Equal(new Vector3(-1f, 0f, 0f), vertices[1].Normal);
        Assert.Equal(new Vector3(10f, 20f, 30f), vertices[2].Position);
        Assert.Equal(new ushort[] { 5, 7, 6 }, indices.Items());
    }

    [Fact]
    public void ThePointSumsRunInTheAsmOrder()
    {
        // x row: (z m13 + y m12) + x m11 = (1 - 1e8) + 1e8 = 0 at float precision (x m11 first would give 1).
        var tm = new EnbMatrix3D { M11 = 1f, M12 = -1f, M13 = 1f, M22 = 1f, M33 = 1f };
        var mesh = Mesh([new(1e8f, 1e8f, 1f)], [0, 0, 0]);
        var vertices = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationVertex>();
        var none = new EnbNext.RetailMath.EnbHeapVector<ushort>();
        EnbLandDecorations.AppendMesh(mesh, ref vertices, ref none, 0, tm, 1f);
        Assert.Equal(0f, vertices[0].Position.X);
        // Without normals or UVs both are 0.
        Assert.Equal(Vector3.Zero, vertices[0].Normal);
        Assert.Equal(Vector2.Zero, vertices[0].UV);
    }

    [Fact]
    public void NoTrianglesGiveZeroAndAppendNothing()
    {
        var vertices = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationVertex>();
        var indices = new EnbNext.RetailMath.EnbHeapVector<ushort>();
        Assert.Equal(0, EnbLandDecorations.AppendMesh(Mesh([new(1, 2, 3)], null), ref vertices, ref indices, 0, Turn, 1f));
        Assert.Equal((0, 0), (vertices.Count, indices.Count));
        // Bits 0x4 recomputes the normals first (0092C220): a degenerate triangle gives a zero normal.
        var recompute = Mesh([new(1, 2, 3)], [0, 0, 0], [new(5f, 5f, 5f)]);
        recompute.Model!.Bits |= EnbMeshModelBits.RecomputeNormals;
        EnbLandDecorations.AppendMesh(recompute, ref vertices, ref indices, 0, Turn, 1f);
        Assert.Equal(Vector3.Zero, vertices[0].Normal);
        Assert.Equal(0u, (uint)(recompute.Model.Bits & EnbMeshModelBits.RecomputeNormals));
    }

    [Fact]
    public void TheVectorGrowsByItsCountOrN()
    {
        var v = new EnbStdVector<ushort>();
        var capacities = new List<int>();
        for (ushort i = 0; i < 5; i++)
        {
            v.PushBack(i);
            capacities.Add(v.Capacity);
        }
        Assert.Equal(new[] { 1, 2, 4, 4, 8 }, capacities);
        v.Insert(1, 4, 9);
        Assert.Equal(new ushort[] { 0, 9, 9, 9, 9, 1, 2, 3, 4 }, v.AsSpan().ToArray());
        // 4 above the room of 3: 5 + max(5, 4).
        Assert.Equal(10, v.Capacity);
        v.Insert(9, 2, 7);
        Assert.Equal(18, v.Capacity);
        Assert.Equal(11, v.Count);
    }
}
