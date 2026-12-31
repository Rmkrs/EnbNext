using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>MeshClass Cast_AABox 009407E0, Intersect_AABox 009409B0 and Intersect_OBBox 00940B40.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshBoxCollisionTests
{
    // One triangle across x = 2, the mesh turned a quarter about z and moved: it stands across y = 22.
    private static EnbMeshClass Mesh(bool tree)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], PolygonSurfaceTypes = [7],
            Positions = [new(2, -1, -1), new(2, 1, -1), new(2, 0, 1)], Normals = EnbShareBuffer<Vector3>.MakeZeroed(3),
        };
        if (tree) model.BuildAABTree();
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetCollisionType(2);
        mesh.Transform = new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1, M14 = 10, M24 = 20, M34 = 30 };
        return mesh;
    }

    private static EnbAABoxCollisionTest Sweep(Vector3 move, int type = 2)
    {
        var centre = new Vector3(10, 20, 30);
        var extent = new Vector3(0.5f);
        return new()
        {
            Result = new EnbCastResultStruct { Fraction = 1f }, CollisionType = type, Move = move,
            Box = new EnbAABoxClass { Center = centre, Extent = extent },
            SweepMin = Vector3.Min(centre, centre + move) - extent, SweepMax = Vector3.Max(centre, centre + move) + extent,
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_box_cast(bool tree)
    {
        var mesh = Mesh(tree);
        var test = Sweep(new Vector3(0, 3, 0));
        Assert.True(mesh.CastAABox(ref test));
        Assert.Same(mesh, test.CollidedRenderObj);
        Assert.Equal((0.5f, 7), (test.Result.Fraction, (int)test.Result.SurfaceType));
        Assert.Equal(0f, Vector3.Distance(-Vector3.UnitY, test.Result.Normal), 1e-6f);

        test = Sweep(new Vector3(0, -3, 0));
        Assert.False(mesh.CastAABox(ref test));
        Assert.Null(test.CollidedRenderObj);
        test = Sweep(new Vector3(0, 3, 0), type: 4);
        Assert.False(mesh.CastAABox(ref test));
        test = Sweep(new Vector3(0, 3, 0));
        test.Result.StartBad = true;
        Assert.False(mesh.CastAABox(ref test));
        Assert.Equal((1f, null), (test.Result.Fraction, test.CollidedRenderObj));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_overlaps(bool tree)
    {
        var mesh = Mesh(tree);
        bool AABox(Vector3 c, float e, int type = 2) => mesh.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = type,
            Box = new EnbAABoxClass { Center = c, Extent = new Vector3(e) } });
        // Turned by an eighth about z: its reach along y is e * sqrt(2).
        float h = MathF.Sqrt(0.5f);
        bool OBBox(Vector3 c, float e, int type = 2) => mesh.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = type,
            Box = new EnbOBBoxClass { M11 = h, M12 = -h, M21 = h, M22 = h, M33 = 1, Center = c, Extent = new Vector3(e) } });
        Assert.True(AABox(new Vector3(10, 22, 30), 0.25f));
        Assert.True(OBBox(new Vector3(10, 22, 30), 0.25f));
        // 0.3 before the triangle's plane: within the turned box's reach (0.354) but not the straight one's.
        Assert.False(AABox(new Vector3(10, 21.7f, 30), 0.25f));
        Assert.True(OBBox(new Vector3(10, 21.7f, 30), 0.25f));
        Assert.False(OBBox(new Vector3(10, 21.6f, 30), 0.25f));
        // Where the triangle stands without the transform there is nothing.
        Assert.False(AABox(new Vector3(2, 0, 0), 0.25f));
        Assert.False(OBBox(new Vector3(2, 0, 0), 0.25f));
        Assert.False(AABox(new Vector3(10, 22, 30), 0.25f, type: 4));
        Assert.False(OBBox(new Vector3(10, 22, 30), 0.25f, type: 4));
    }
}
