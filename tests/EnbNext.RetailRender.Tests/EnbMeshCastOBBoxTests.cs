using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender.Tests.DrawTrace;

namespace EnbNext.RetailRender.Tests;

// MeshClass Cast_OBBox 00940830, its model-space copy 0092E2F0 and the model cast 0092AE70, the AABTree walk 009B3C10
// with its leaf 009B4350 and the brute force 0092BF60, each triangle through 008CCBE0 with the triangle move (0, 0,
// 0); and an HLOD (0098E7C0) with the mesh as its member.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshCastOBBoxTests
{
    // The fixture's one triangle (1, 0, 0), (0, 1, 0), (0, 0, 1): the plane x + y + z = 1.
    private static EnbMeshClass Fixture()
    {
        var factory = new TestFileFactory();
        factory.Files["shiproot.w3d"] = new ByteFile(NewPathStaticMeshesTests.FixtureFile());
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.Load3DAssets("shiproot.w3d");
        var mesh = (EnbMeshClass)manager.CreateRenderObj("SHIPROOT.SHIPMESH")!;
        mesh.SetCollisionType(0xFF);
        return mesh;
    }

    // A cube of half size 0.1 centred at (0.2 + dx, 0.2, -2) moving (0, 0, 4); its corner (+0.1, +0.1, +0.1) meets the
    // plane when 0.3 + 0.3 + (z + 0.1) = 1, z = 0.3: fraction 2.3 / 4 = 0.575, at (0.3 + dx, 0.3, 0.4).
    private static EnbOBBoxCollisionTest Sweep(float dx = 0f)
    {
        var centre = new Vector3(0.2f + dx, 0.2f, -2f);
        var extent = new Vector3(0.1f, 0.1f, 0.1f);
        var move = new Vector3(0f, 0f, 4f);
        return new EnbOBBoxCollisionTest
        {
            Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true },
            CollisionType = 0xFF,
            Box = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f, Center = centre, Extent = extent },
            Move = move,
            SweepMin = centre - extent,
            SweepMax = centre + move + extent,
        };
    }

    private static void AssertHit(EnbOBBoxCollisionTest test, float dx)
    {
        Assert.False(test.Result.StartBad);
        Assert.Equal(0.575f, test.Result.Fraction, 4);
        float u = 1f / MathF.Sqrt(3f);
        Assert.Equal(-u, test.Result.Normal.X, 4);
        Assert.Equal(-u, test.Result.Normal.Y, 4);
        Assert.Equal(-u, test.Result.Normal.Z, 4);
        Assert.Equal(0.3f + dx, test.Result.ContactPoint.X, 4);
        Assert.Equal(0.3f, test.Result.ContactPoint.Y, 4);
        Assert.Equal(0.4f, test.Result.ContactPoint.Z, 4);
    }

    private static EnbAABTreeClass Tree(EnbMeshModelClass model)
    {
        if (model.AABTree is null) model.BuildAABTree();
        return model.AABTree!;
    }

    [Fact]
    public void TheBruteForceFindsTheFaceHit()
    {
        var mesh = Fixture();
        var model = mesh.Model!;
        model.AABTree = null;
        var test = Sweep();
        Assert.True(mesh.CastOBBox(ref test));
        Assert.Same(mesh, test.CollidedRenderObj);
        Assert.Equal(model.PolygonSurfaceTypes![0], test.Result.SurfaceType);
        AssertHit(test, 0f);
    }

    [Fact]
    public void TheAABTreeWalkFindsTheSameHit()
    {
        var mesh = Fixture();
        Tree(mesh.Model!);
        var test = Sweep();
        Assert.True(mesh.CastOBBox(ref test));
        Assert.Same(mesh, test.CollidedRenderObj);
        AssertHit(test, 0f);
    }

    [Fact]
    public void TheAABTreeWalkCullsBySweepBoxButTheBruteForceDoesNot()
    {
        // 009B3C10 reads only SweepMin / SweepMax: a sweep box that stops below the triangle culls the root node.
        var mesh = Fixture();
        var model = mesh.Model!;
        var tree = Tree(model);
        var culled = Sweep();
        culled.SweepMax = new Vector3(culled.SweepMax.X, culled.SweepMax.Y, -1f);
        Assert.False(mesh.CastOBBox(ref culled));
        Assert.Equal(1f, culled.Result.Fraction);
        Assert.Null(culled.CollidedRenderObj);
        model.AABTree = null;
        var brute = Sweep();
        brute.SweepMax = culled.SweepMax;
        Assert.True(mesh.CastOBBox(ref brute));
        model.AABTree = tree;
    }

    [Fact]
    public void ATypeMismatchOrAStartBadResultIsFalse()
    {
        var mesh = Fixture();
        var other = Sweep();
        other.CollisionType = 0;
        Assert.False(mesh.CastOBBox(ref other));
        var bad = Sweep();
        bad.Result.StartBad = true;
        Assert.False(mesh.CastOBBox(ref bad));
        Assert.Equal(1f, bad.Result.Fraction);
    }

    [Fact]
    public void AMovedMeshCastsInModelSpaceAndAnswersInWorldSpace()
    {
        // The transform (10, 0, 0): 0092E2F0 brings the box to (0.2, 0.2, -2) and the sweep box with it; the contact
        // goes back through the transform.
        var mesh = Fixture();
        var m = EnbMatrix3D.Identity;
        m.M14 = 10f;
        mesh.SetTransform(m);
        var test = Sweep(10f);
        Assert.True(mesh.CastOBBox(ref test));
        AssertHit(test, 10f);
    }

    [Fact]
    public void AnHlodWithTheMeshAsItsMemberSweepsThroughIt()
    {
        var mesh = Fixture();
        var hlod = new EnbHLodClass("H", [mesh], 1);
        var m = EnbMatrix3D.Identity;
        m.M14 = 10f;
        hlod.SetTransform(m);
        var test = Sweep(10f);
        Assert.True(hlod.CastOBBox(ref test));
        Assert.Same(mesh, test.CollidedRenderObj);
        AssertHit(test, 10f);
        var miss = Sweep();
        Assert.False(hlod.CastOBBox(ref miss));
        Assert.Null(miss.CollidedRenderObj);
    }
}
