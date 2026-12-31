using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The influence boundary test: MeshClass 0093EC20, the model's inside test 0092AD70 over six axis rays (0092B390 brute
// force, AABTree 009B3A20 / 009B3F90), the projected triangle test 0092B5E0 and the plane step.
[Collection("RetailRenderStatics")]
public sealed class EnbBoundaryInsideTests
{
    // A closed octahedron (vertices on the axes, x at +-sx), every triangle wound outward (0092C090's normal a x b points
    // out). No face is parallel to an axis, so no face projects onto a line along a ray (a projected line reaches
    // 0092B5E0's degenerate path, whose edge-3 length is edge 2's in retail).
    private static EnbMeshClass Box(float sx = 1f, bool tree = false)
    {
        Vector3[] p = [new(sx, 0, 0), new(-sx, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
        ushort[] t = [0, 2, 4, 1, 4, 2, 0, 4, 3, 0, 5, 2, 1, 3, 4, 1, 2, 5, 0, 3, 5, 1, 5, 3];
        var model = new EnbMeshModelClass { Name = "OCTA", VertexCount = 6, PolygonCount = 8, PolygonIndices = [.. t], Positions = [.. p] };
        if (tree) model.BuildAABTree();
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetTransform(EnbMatrix3D.Identity);
        return mesh;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APointInsideTheBoxIsInsideAndOneOutsideIsNot(bool tree)
    {
        var mesh = Box(tree: tree);
        Assert.Equal(tree, mesh.Model!.AABTree is not null);
        Assert.True(mesh.ContainsPoint(new Vector3(0.1f, 0.2f, 0.3f)));
        Assert.False(mesh.ContainsPoint(new Vector3(3f, 0.2f, 0.3f)));
        Assert.False(mesh.ContainsPoint(new Vector3(0.1f, -1.5f, 0.3f)));
        // Each ray from the inside crosses the one face ahead of it; from outside +x the -x ray crosses both x faces.
        for (int d = 0; d < 6; d++)
        {
            byte flags = 0xFF;
            Assert.Equal(1, mesh.Model.CountAxisCrossings(new Vector3(0.1f, 0.2f, 0.3f), d, ref flags));
            Assert.Equal(0, flags);
        }
        byte f = 0;
        Assert.Equal(0, mesh.Model.CountAxisCrossings(new Vector3(3f, 0.2f, 0.3f), 0, ref f));
        Assert.Equal(2, mesh.Model.CountAxisCrossings(new Vector3(3f, 0.2f, 0.3f), 1, ref f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARayThroughASharedEdgeCountsBothTrianglesAndWeighsTheRayAtATenth(bool tree)
    {
        var mesh = Box(tree: tree);
        var p = new Vector3(0f, 0.2f, 0.3f); // on the edge x = 0 between the +x and -x faces
        byte flags = 0;
        Assert.Equal(2, mesh.Model!.CountAxisCrossings(p, 4, ref flags));
        Assert.Equal(1, flags);
        // The x rays odd at 1.0 against the four others even at 0.1: inside.
        Assert.True(mesh.ContainsPoint(p));
    }

    [Fact]
    public void AnAxisParallelFaceGoesThroughTheDegeneratePathWithTheWrongLength()
    {
        // The -y face triangle (-1,-1,-1), (1,-1,1), (-1,-1,1) on the axes x / y: a and c project to one point, so edge 3
        // is zero, its cross is 0 and only the distances to c and a against edge 2's length (4) decide.
        byte f = 0;
        Assert.True(EnbCollisionMath.AxisPointInTriangle(new(-1, -1, -1), new(1, -1, 1), new(-1, -1, 1), new(0.2f, 0.2f, 0.3f), 0, 1, ref f));
        Assert.Equal(1, f);
        f = 0;
        Assert.False(EnbCollisionMath.AxisPointInTriangle(new(-1, -1, -1), new(1, -1, 1), new(-1, -1, 1), new(0.9f, 0.9f, 0f), 0, 1, ref f));
    }

    [Fact]
    public void ThePointGoesIntoTheMeshSpaceThroughTheTransposedRotation()
    {
        var mesh = Box(sx: 2f);
        // 90 degrees about z, then moved by (10, 0, 0): the local point is (dy, -dx, dz).
        mesh.SetTransform(new EnbMatrix3D { M11 = 0f, M12 = -1f, M14 = 10f, M21 = 1f, M22 = 0f, M33 = 1f });
        Assert.True(mesh.ContainsPoint(new Vector3(10.1f, 1.5f, 0.1f)));   // local (1.5, -0.1, 0.1)
        Assert.False(mesh.ContainsPoint(new Vector3(11.5f, 0.2f, 0.1f)));  // local (0.2, -1.5, 0.1)
        Assert.False(mesh.ContainsPoint(new Vector3(0.1f, 0.2f, 0.3f)));
    }

    [Fact]
    public void TheProjectedTriangleTestFollowsTheAsm()
    {
        byte f = 0;
        var a = new Vector3(0, 0, 5);
        var b = new Vector3(1, 0, 5);
        var c = new Vector3(0, 1, 5);
        Assert.True(EnbCollisionMath.AxisPointInTriangle(a, b, c, new Vector3(0.25f, 0.25f, 0), 0, 1, ref f));
        Assert.Equal(0, f);
        Assert.True(EnbCollisionMath.AxisPointInTriangle(a, c, b, new Vector3(0.25f, 0.25f, 0), 0, 1, ref f)); // either winding
        Assert.Equal(0, f);
        Assert.True(EnbCollisionMath.AxisPointInTriangle(a, b, c, new Vector3(0.5f, 0f, 9), 0, 1, ref f));
        Assert.Equal(1, f);
        f = 0;
        Assert.False(EnbCollisionMath.AxisPointInTriangle(a, b, c, new Vector3(1f, 1f, 0), 0, 1, ref f));
        Assert.Equal(0, f);
    }

    [Fact]
    public void ADegenerateTriangleUsesEdgeOneOrEdgeThreeWithEdgeTwosLength()
    {
        byte f = 0;
        // e1 longer than e2: edge 1 with its own length.
        Assert.True(EnbCollisionMath.AxisPointInTriangle(new(0, 0, 0), new(2, 0, 0), new(3, 0, 0), new(1, 0, 0), 0, 1, ref f));
        Assert.Equal(1, f);
        // e1 not longer than e2: edge 3 (c -> a, length 4) tested against e2's length 1: 1.5 lies on it and is refused.
        f = 0;
        Assert.False(EnbCollisionMath.AxisPointInTriangle(new(0, 0, 0), new(1, 0, 0), new(2, 0, 0), new(1.5f, 0, 0), 0, 1, ref f));
        Assert.True(EnbCollisionMath.AxisPointInTriangle(new(0, 0, 0), new(1, 0, 0), new(2, 0, 0), new(1f, 0, 0), 0, 1, ref f));
        Assert.Equal(1, f);
        // A point triangle: only the point itself.
        f = 0;
        Assert.True(EnbCollisionMath.AxisPointInTriangle(new(1, 1, 0), new(1, 1, 0), new(1, 1, 0), new(1, 1, 7), 0, 1, ref f));
        Assert.Equal(1, f);
        Assert.False(EnbCollisionMath.AxisPointInTriangle(new(1, 1, 0), new(1, 1, 0), new(1, 1, 0), new(1, 2, 0), 0, 1, ref f));
    }

    [Fact]
    public void ThePlaneStepCountsOnlyFacesAheadOfTheRay()
    {
        var plane = new Vector4(1f, 0f, 0f, -1f); // x = 1, outward +x
        var v = Vector3.Zero;
        byte f = 0;
        Assert.Equal(1, EnbCollisionMath.AxisPlaneCrossing(plane, v, v, v, new Vector3(0f, 0f, 0f), 0, 1, 1, ref f)); // +x ray
        Assert.Equal(1, f);
        f = 0;
        Assert.Equal(0, EnbCollisionMath.AxisPlaneCrossing(plane, v, v, v, new Vector3(0f, 0f, 0f), 0, 0, 1, ref f)); // -x ray
        Assert.Equal(0, f);
        Assert.Equal(1, EnbCollisionMath.AxisPlaneCrossing(plane, v, v, v, new Vector3(1f, 0f, 0f), 0, 1, 0, ref f)); // on it
        Assert.Equal(2, f);
    }
}
