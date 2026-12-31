using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender.Tests.DrawTrace;

namespace EnbNext.RetailRender.Tests;

// MeshClass Cast_Ray 00940530 (raw 00940530..009407CF) and the model cast 0092AE10 (AABTree 009B38F0, brute force
// 0092BD40 with the plane scratch 0092D780 into DAT_00C006E0, triangle test 008C91E0 / 008E1730): the camera-facing
// (model Bits 0x200) and 0x800 branches, which rebuild M from the translation alone through 008C29B0, and casts on an
// installed mesh with hand-computed hits and misses.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshCastRayTests
{
    private static bool Cast(EnbRenderObjClass obj, EnbRayCollisionTest test) => obj.CastRay(ref test);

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

    private static EnbRayCollisionTest Ray(Vector3 p0, Vector3 p1)
    {
        var delta = p1 - p0;
        float length = delta.Length();
        return new EnbRayCollisionTest
        {
            Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true },
            CollisionType = 0xFF,
            Ray = new EnbLineSegClass { P0 = p0, P1 = p1, Delta = delta, Direction = delta / length, Length = length },
        };
    }

    // A transform that 00940530 must not use on the 0x200 / 0x800 branches: a quarter turn about z at (10, 0, 0) (rows
    // (0, 1, 0, 10), (-1, 0, 0, 0), (0, 0, 1, 0)), under which both test rays miss the triangle.
    private static EnbMatrix3D Turned()
    {
        var m = EnbMatrix3D.Identity;
        m.M11 = 0f; m.M12 = 1f; m.M21 = -1f; m.M22 = 0f;
        m.M14 = 10f;
        return m;
    }

    private static float Unit => (float)(EnbCollisionMath.InvSqrt(3f) * 1f);

    [Fact]
    public void TheCameraFacingBranchBuildsMFromTheTranslationTowardsTheRayDirection()
    {
        // 008C29B0((10, 0, 0), (10, 0, 0) - (0, 0, -1)): d = (0, 0, 1), c = 0, s = 1, cy = 1, sy = 0, so M's rows are
        // (0, 0, -1, 10), (0, 1, 0, 0), (1, 0, 0, 0). The world ray down at (9.75, 0.25) is the model ray from
        // (5, 0.25, 0.25) along -x: it meets x + y + z = 1 at x = 0.5, fraction 0.45.
        var mesh = Fixture();
        mesh.SetTransform(Turned());
        var plain = Ray(new Vector3(9.75f, 0.25f, 5f), new Vector3(9.75f, 0.25f, -5f));
        Assert.False(mesh.CastRay(ref plain));
        mesh.Model!.Bits |= EnbMeshModelBits.CameraFacing;
        var test = Ray(new Vector3(9.75f, 0.25f, 5f), new Vector3(9.75f, 0.25f, -5f));
        Assert.True(mesh.CastRay(ref test));
        Assert.Same(mesh, test.CollidedRenderObj);
        Assert.Equal(0.45f, test.Result.Fraction, 6);
        float u = Unit;
        // ((m[r,2]*n.z + m[r,1]*n.y) + m[r,0]*n.x) with the rows above.
        Assert.Equal(new Vector3(-u, u, u), test.Result.Normal);
        Assert.Equal(9.75f, test.Result.ContactPoint.X, 5);
        Assert.Equal(0.25f, test.Result.ContactPoint.Y, 5);
        Assert.Equal(0.5f, test.Result.ContactPoint.Z, 5);
    }

    [Fact]
    public void The0x800BranchBuildsMFromTheTranslationTowardsTheRayStart()
    {
        // 008C29B0((10, 0, 0), P0 = (10, 0, 5)): the same M as the camera-facing case. The ray (10, 0, 5) -> (9.5, 0.5,
        // -5) is the model ray (5, 0, 0) + t (-10, 0.5, 0.5): 5 - 9t = 1, t = 4/9, the model point (5/9, 2/9, 2/9). With
        // the plain transform the same ray reaches the plane at (-0.2, 0.2, 1) in model space: outside.
        var mesh = Fixture();
        mesh.SetTransform(Turned());
        var p0 = new Vector3(10f, 0f, 5f);
        var p1 = new Vector3(9.5f, 0.5f, -5f);
        Assert.False(Cast(mesh, Ray(p0, p1)));
        mesh.Model!.Bits |= (EnbMeshModelBits)0x800;
        var test = Ray(p0, p1);
        Assert.True(mesh.CastRay(ref test));
        Assert.Equal(4f / 9f, test.Result.Fraction, 5);
        Assert.Equal(10f - 0.5f * 4f / 9f, test.Result.ContactPoint.X, 4);
        Assert.Equal(0.5f * 4f / 9f, test.Result.ContactPoint.Y, 4);
        Assert.Equal(5f / 9f, test.Result.ContactPoint.Z, 4);
    }

    [Fact]
    public void CameraFacingTakesPrecedenceOver0x800()
    {
        // 009405EE tests 0x200 first; with both bits the target is translation - direction, not P0.
        var mesh = Fixture();
        mesh.SetTransform(Turned());
        mesh.Model!.Bits |= EnbMeshModelBits.CameraFacing | (EnbMeshModelBits)0x800;
        var test = Ray(new Vector3(9.75f, 0.25f, 5f), new Vector3(9.75f, 0.25f, -5f));
        Assert.True(mesh.CastRay(ref test));
        Assert.Equal(0.45f, test.Result.Fraction, 6);
    }

    [Fact]
    public void WithoutAContactRequestTheContactPointIsLeft()
    {
        var mesh = Fixture();
        var test = Ray(new Vector3(0.25f, 0.25f, 5f), new Vector3(0.25f, 0.25f, -5f));
        test.Result.ComputeContactPoint = false;
        test.Result.ContactPoint = new Vector3(7f, 8f, 9f);
        Assert.True(mesh.CastRay(ref test));
        Assert.Equal(new Vector3(7f, 8f, 9f), test.Result.ContactPoint);
    }

    private static IEnumerable<EnbMeshClass> Meshes(EnbRenderObjClass obj)
    {
        if (obj is EnbMeshClass mesh) { yield return mesh; yield break; }
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
            foreach (var sub in Meshes(obj.GetSubObject(i)!)) yield return sub;
    }

    private static Vector3 Apply(in EnbMatrix3D m, Vector3 p) => new(
        m.M11 * p.X + m.M12 * p.Y + m.M13 * p.Z + m.M14,
        m.M21 * p.X + m.M22 * p.Y + m.M23 * p.Z + m.M24,
        m.M31 * p.X + m.M32 * p.Y + m.M33 * p.Z + m.M34);

    private static Vector3 Rotate(in EnbMatrix3D m, Vector3 p) => new(
        m.M11 * p.X + m.M12 * p.Y + m.M13 * p.Z,
        m.M21 * p.X + m.M22 * p.Y + m.M23 * p.Z,
        m.M31 * p.X + m.M32 * p.Y + m.M33 * p.Z);

    [InstalledRetailFact]
    public void AnInstalledMeshIsHitAtItsLargestTriangleAndMissedBesideIt()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            var manager = new EnbW3DAssetManager { FileFactory = retail, AutoLoad = true, Dx8 = dx8 };
            var saved = EnbW3DAssetManager.Instance;
            EnbW3DAssetManager.Instance = manager;
            EnbRenderObjClass obj;
            try { obj = manager.CreateRenderObj("GST05")!; }
            finally { EnbW3DAssetManager.Instance = saved; }
            Assert.NotNull(obj);
            obj.SetTransform(EnbMatrix3D.Identity);
            obj.ValidateTransform();
            var mesh = Meshes(obj).OrderByDescending(m => m.Model!.SphereRadius).First();
            mesh.SetCollisionType(0xFF);
            mesh.ValidateTransform();
            var model = mesh.Model!;
            var pos = model.Positions!;
            var tris = model.PolygonIndices!;
            // The largest triangle, by hand: its centroid and unit normal in model space.
            int best = 0;
            float bestArea = -1f;
            for (int i = 0; i < model.PolygonCount; i++)
            {
                var a = pos[tris[i * 3]]; var b = pos[tris[i * 3 + 1]]; var c = pos[tris[i * 3 + 2]];
                float area = Vector3.Cross(b - a, c - a).Length();
                if (area > bestArea) { bestArea = area; best = i; }
            }
            var v0 = pos[tris[best * 3]]; var v1 = pos[tris[best * 3 + 1]]; var v2 = pos[tris[best * 3 + 2]];
            var centroid = (v0 + v1 + v2) / 3f;
            var normal = Vector3.Normalize(Vector3.Cross(v1 - v0, v2 - v0));
            var m = mesh.Transform;
            var worldCentroid = Apply(m, centroid);
            var worldNormal = Rotate(m, normal);
            float h = model.SphereRadius * 0.001f;
            // A short ray through the centroid along the normal: the plane is half way, fraction 0.5.
            var brute = Ray(worldCentroid + worldNormal * h, worldCentroid - worldNormal * h);
            // The loaded model has its AABTree (+0x70); without it 0092AE10 takes the brute force 0092BD40.
            var loadedTree = model.AABTree;
            Assert.NotNull(loadedTree);
            model.AABTree = null;
            Assert.True(mesh.CastRay(ref brute));
            Assert.Same(mesh, brute.CollidedRenderObj);
            Assert.Equal(0.5f, brute.Result.Fraction, 2);
            Assert.Equal(model.PolygonSurfaceTypes![best], brute.Result.SurfaceType);
            Assert.True(Vector3.Distance(worldCentroid, brute.Result.ContactPoint) <= h * 0.05f);
            // The AABTree walk 009B38F0 finds the same hit.
            model.AABTree = loadedTree;
            var tree = Ray(worldCentroid + worldNormal * h, worldCentroid - worldNormal * h);
            Assert.True(mesh.CastRay(ref tree));
            Assert.Equal(brute.Result.Fraction, tree.Result.Fraction);
            Assert.Equal(brute.Result.SurfaceType, tree.Result.SurfaceType);
            // Beside the bounding sphere nothing is hit and the result is left.
            var centre = Apply(m, model.SphereCenter);
            var side = new Vector3(model.SphereRadius * 3f, 0f, 0f);
            var miss = Ray(centre + side + new Vector3(0f, 0f, model.SphereRadius * 2f), centre + side - new Vector3(0f, 0f, model.SphereRadius * 2f));
            Assert.False(mesh.CastRay(ref miss));
            Assert.Equal(1f, miss.Result.Fraction);
            Assert.Null(miss.CollidedRenderObj);
            return true;
        });
}
