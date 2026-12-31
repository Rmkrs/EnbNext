using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>Retail keeps the contexts of its sweeps and overlap tests on the stack (the axis-aligned sweep in globals), so
/// no cast or overlap allocates. The results themselves are pinned by the tests of each function.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCollisionNoAllocationTests
{
    private static readonly EnbMatrix3D Tilted = new() { M11 = 1, M23 = -1, M32 = 1, M14 = 0.5f };

    private static EnbOBBoxClass Oriented(Vector3 centre) => new()
    {
        M11 = 0.8f, M12 = -0.6f, M21 = 0.6f, M22 = 0.8f, M33 = 1, Center = centre, Extent = new Vector3(0.5f),
    };

    private static void AllocatesNothing(Action action)
    {
        action();
        EnbAllocations.None(100, action);
    }

    [Fact]
    public void The_triangle_sweeps()
    {
        AllocatesNothing(() =>
        {
            // A face, an edge with its contact point (HitAxis 5 and up) and a miss.
            for (int i = 0; i < 3; i++)
            {
                var result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
                var move = i == 2 ? new Vector3(-3, 0, 0) : new Vector3(3, i, 0);
                EnbCollisionMath.CastOBBoxTriangle(Oriented(Vector3.Zero), move, -Vector3.UnitX, new Vector3(2, -1, -1 + i),
                    new Vector3(2 + i, 1, -1), new Vector3(2, 0, 1), Vector3.Zero, ref result);
                result = new EnbCastResultStruct { Fraction = 1f };
                EnbCollisionMath.CastAABoxTriangle(new EnbAABoxClass { Extent = new Vector3(0.5f) }, move, -Vector3.UnitX,
                    new Vector3(2, -1, -1), new Vector3(2, 1, -1), new Vector3(2, 0, 1), ref result);
            }
        });
    }

    [Fact]
    public void The_box_sweeps_and_overlaps()
    {
        var target = new EnbAABoxClass { Center = new Vector3(3, 0.25f, 0), Extent = new Vector3(0.5f) };
        AllocatesNothing(() =>
        {
            var move = new Vector3(4, 0, 0.5f);
            var a = Oriented(Vector3.Zero);
            var b = Oriented(target.Center);
            var result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
            EnbCollisionMath.CastOBBoxAABox(a, move, target, ref result);
            result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
            EnbCollisionMath.CastAABoxOBBox(new EnbAABoxClass { Extent = Vector3.One }, move, b, ref result);
            result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
            EnbCollisionMath.CastOBBoxOBBox(a, move, b, ref result);
            EnbOBBoxIntersection.Intersects(a, target);
            EnbOBBoxIntersection.Intersects(target, a);
            EnbOBBoxIntersection.Intersects(a, b);
            EnbAABoxClass.TransformMinMaxAABox(Tilted, -Vector3.One, Vector3.One, out _, out _);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_mesh_casts(bool tree)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 6, PolygonCount = 2, PolygonIndices = [0, 1, 2, 3, 4, 5], PolygonSurfaceTypes = [7, 9],
            Positions = [new(2, -1, -1), new(2, 1, -1), new(2, 0, 1), new(-1, -3, -1), new(1, -3, -1), new(0, -3, 1)],
            Normals = EnbShareBuffer<Vector3>.MakeZeroed(6),
        };
        if (tree) model.BuildAABTree();
        int hits = 0;
        AllocatesNothing(() =>
        {
            for (int i = 0; i < 2; i++)
            {
                var test = new EnbAABoxCollisionTest
                {
                    Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true }, Move = new Vector3(4, 0, 0),
                    Box = new EnbAABoxClass { Extent = new Vector3(0.5f) }, SweepMin = new Vector3(-0.5f), SweepMax = new Vector3(4.5f, 0.5f, 0.5f),
                };
                if (model.CastAABoxInSpace(ref test, i == 0 ? EnbMatrix3D.Identity : Tilted)) hits++;
            }
            var box = Oriented(new Vector3(2, 0, 0));
            if (model.IntersectOBBox(box, new EnbAABoxClass { Center = box.Center, Extent = box.WorldExtent() })) hits++;
        });
        Assert.Equal(3 * 101, hits);
    }
}
