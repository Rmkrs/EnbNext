using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The geometry base's axis-aligned box cast 0092AED0 and oriented box overlap 0092AEA0, by brute force and through the
/// AABTree.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshGeometryBoxCastTests
{
    // Two triangles: a small one across x = 2 (surface 7) and one across y = -3 (surface 9).
    private static EnbMeshModelClass Model(bool tree)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 6, PolygonCount = 2, PolygonIndices = [0, 1, 2, 3, 4, 5], PolygonSurfaceTypes = [7, 9],
            Positions = [new(2, -1, -1), new(2, 1, -1), new(2, 0, 1), new(-1, -3, -1), new(1, -3, -1), new(0, -3, 1)],
            Normals = EnbShareBuffer<Vector3>.MakeZeroed(6),
        };
        if (tree) model.BuildAABTree();
        return model;
    }

    private static EnbAABoxCollisionTest Test(Vector3 centre, Vector3 move)
    {
        var extent = new Vector3(0.5f);
        return new()
        {
            Result = new EnbCastResultStruct { Fraction = 1f }, Box = new EnbAABoxClass { Center = centre, Extent = extent }, Move = move,
            SweepMin = Vector3.Min(centre, centre + move) - extent, SweepMax = Vector3.Max(centre, centre + move) + extent,
        };
    }

    // The transform (x, y) -> turned by quarters about z, then moved.
    private static EnbMatrix3D Turned(int quarters, Vector3 at)
    {
        var (c, s) = quarters switch { 0 => (1f, 0f), 1 => (0f, 1f), 2 => (-1f, 0f), _ => (0f, -1f) };
        return new EnbMatrix3D { M11 = c, M12 = -s, M21 = s, M22 = c, M33 = 1, M14 = at.X, M24 = at.Y, M34 = at.Z };
    }

    private static Vector3 Rotate(in EnbMatrix3D m, Vector3 v) => new(m.M11 * v.X + m.M12 * v.Y + m.M13 * v.Z,
        m.M21 * v.X + m.M22 * v.Y + m.M23 * v.Z, m.M31 * v.X + m.M32 * v.Y + m.M33 * v.Z);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_quarter_turn_hits_the_same_triangle(bool tree)
    {
        var model = Model(tree);
        for (int q = 0; q < 4; q++)
        {
            var m = Turned(q, new Vector3(10, 20, 30));
            // From the model's origin along its x axis to the triangle at x = 2: 1.5 of 3.
            var test = Test(new Vector3(10, 20, 30), Rotate(m, new Vector3(3, 0, 0)));
            Assert.True(model.CastAABoxInSpace(ref test, m));
            Assert.Equal((0.5f, 7), (test.Result.Fraction, (int)test.Result.SurfaceType));
            Assert.Equal(0f, Vector3.Distance(Rotate(m, -Vector3.UnitX), test.Result.Normal), 1e-6f);
            // Along minus y to the one at y = -3.
            test = Test(new Vector3(10, 20, 30), Rotate(m, new Vector3(0, -4, 0)));
            Assert.True(model.CastAABoxInSpace(ref test, m));
            Assert.Equal((0.625f, 9), (test.Result.Fraction, (int)test.Result.SurfaceType));
            Assert.Equal(0f, Vector3.Distance(Rotate(m, Vector3.UnitY), test.Result.Normal), 1e-6f);
            // The other way there is nothing.
            test = Test(new Vector3(10, 20, 30), Rotate(m, new Vector3(-3, 0, 0)));
            Assert.False(model.CastAABoxInSpace(ref test, m));
            Assert.Equal(1f, test.Result.Fraction);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Any_other_transform_goes_through_the_oriented_cast(bool tree)
    {
        var model = Model(tree);
        // A quarter turn about x: the model's x axis stays, its y axis is the world's z.
        var m = new EnbMatrix3D { M11 = 1, M23 = -1, M32 = 1, M14 = 5 };
        var test = Test(new Vector3(5, 0, 0), new Vector3(3, 0, 0));
        test.Result.ComputeContactPoint = true;
        Assert.True(model.CastAABoxInSpace(ref test, m));
        Assert.Equal((0.5f, 7), (test.Result.Fraction, (int)test.Result.SurfaceType));
        Assert.Equal(0f, Vector3.Distance(-Vector3.UnitX, test.Result.Normal), 1e-6f);
        Assert.Equal(7f, test.Result.ContactPoint.X, 1e-5f);
        test = Test(new Vector3(5, 0, 0), new Vector3(0, 0, -4));
        Assert.True(model.CastAABoxInSpace(ref test, m));
        Assert.Equal((0.625f, 9), (test.Result.Fraction, (int)test.Result.SurfaceType));
        Assert.Equal(0f, Vector3.Distance(Vector3.UnitZ, test.Result.Normal), 1e-6f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_start_on_a_triangle_ends_the_cast(bool tree)
    {
        var test = Test(new Vector3(1.75f, 0, 0), new Vector3(1, 0, 0));
        Assert.True(Model(tree).CastAABoxInSpace(ref test, Turned(0, Vector3.Zero)));
        Assert.Equal((true, 0f), (test.Result.StartBad, test.Result.Fraction));
    }

    [Fact]
    public void The_turns_keep_the_sweep_in_order()
    {
        for (int turn = 1; turn < 4; turn++)
        {
            var test = Test(new Vector3(1, 2, 3), new Vector3(4, -5, 6));
            test.Box.Extent = new Vector3(0.25f, 0.5f, 0.75f);
            var before = test;
            test.Turn(turn);
            Assert.Equal(turn == 2 ? new Vector3(0.25f, 0.5f, 0.75f) : new Vector3(0.5f, 0.25f, 0.75f), test.Box.Extent);
            var m = Turned(turn, Vector3.Zero);
            Assert.Equal(Rotate(m, before.Box.Center), test.Box.Center);
            Assert.Equal(Rotate(m, before.Move), test.Move);
            var (a, b) = (Rotate(m, before.SweepMin), Rotate(m, before.SweepMax));
            Assert.Equal((Vector3.Min(a, b), Vector3.Max(a, b)), (test.SweepMin, test.SweepMax));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Oriented_box_overlap(bool tree)
    {
        var model = Model(tree);
        bool At(Vector3 centre, float extent)
        {
            var box = new EnbOBBoxClass { M11 = 1, M22 = 1, M33 = 1, Center = centre, Extent = new Vector3(extent) };
            return model.IntersectOBBox(box, new EnbAABoxClass { Center = centre, Extent = box.WorldExtent() });
        }
        Assert.True(At(new Vector3(2, 0, 0), 0.5f));
        Assert.True(At(new Vector3(0, -3.25f, 0), 0.5f));
        Assert.False(At(Vector3.Zero, 0.5f));
        Assert.True(At(Vector3.Zero, 3.5f));
        // Inside the bounds of the triangle at x = 2 but beside its slanted edge.
        Assert.False(At(new Vector3(2, 0.9f, 0.9f), 0.1f));
    }
}
