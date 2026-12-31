using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.RetailRender.Tests.DrawTrace;

namespace EnbNext.RetailRender.Tests;

// Cast_Ray (vt+0xD0) and Scale (vt+0x164): MeshClass 00940530 / 0093EDD0, the model cast 0092AE10 (AABTree 009B38F0 /
// 009B3DC0, brute force 0092BD40 with the planes 0092C090), the triangle test 008C91E0 / 008E1730, the box test
// 008E2450, the LineSeg transform 008DE2E0 and the model scale 0092D460.
[Collection("RetailRenderStatics")]
public sealed class EnbRenderObjCastRayTests
{
    private static bool Cast(EnbRenderObjClass obj, EnbRayCollisionTest test) => obj.CastRay(ref test);

    // The fixture's one triangle (1, 0, 0), (0, 1, 0), (0, 0, 1): the plane x + y + z = 1.
    private static EnbMeshClass[] Fixture(int count)
    {
        var factory = new TestFileFactory();
        factory.Files["shiproot.w3d"] = new ByteFile(NewPathStaticMeshesTests.FixtureFile());
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.Load3DAssets("shiproot.w3d");
        return Enumerable.Range(0, count).Select(_ =>
        {
            var mesh = (EnbMeshClass)manager.CreateRenderObj("SHIPROOT.SHIPMESH")!;
            mesh.SetCollisionType(0xFF);
            return mesh;
        }).ToArray();
    }

    private static EnbRayCollisionTest Down(float x, float y, bool contact = true) => new()
    {
        Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = contact },
        CollisionType = 0xFF,
        Ray = new EnbLineSegClass
        {
            P0 = new Vector3(x, y, 5f),
            P1 = new Vector3(x, y, -5f),
            Delta = new Vector3(0f, 0f, -10f),
            Direction = new Vector3(0f, 0f, -1f),
            Length = 10f,
        },
    };

    // 0092C090's plane normal for the fixture: (1, 1, 1) times 00447C40(3).
    private static float Unit => (float)(EnbCollisionMath.InvSqrt(3f) * 1f);

    // 008C91E0's t for a ray straight down from (x, y, 5) in its x87 order, with the plane of size s (x + y + z = s).
    private static float ExpectedT(float x, float y, float s)
    {
        float n = Unit;
        float d = 0f * n + 0f * n;
        d = d + n * s;
        float den = n * -10f + n * 0f;
        den = den + n * 0f;
        float num = n * 5f + n * y;
        num = num + n * x;
        return -(num - d) / den;
    }

    [Fact]
    public void ABruteForceCastHitsWithTheAsmFractionNormalAndContact()
    {
        var mesh = Fixture(1)[0];
        Assert.Null(mesh.Model!.AABTree);
        var test = Down(0.25f, 0.25f);
        Assert.True(mesh.CastRay(ref test));
        float t = ExpectedT(0.25f, 0.25f, 1f);
        Assert.Equal(BitConverter.SingleToUInt32Bits(t), BitConverter.SingleToUInt32Bits(test.Result.Fraction));
        Assert.Equal(0.45f, test.Result.Fraction, 6);
        Assert.Equal(new Vector3(Unit), test.Result.Normal);
        Assert.Equal(new Vector3(0.25f, 0.25f, t * -10f + 5f), test.Result.ContactPoint);
        Assert.Same(mesh, test.CollidedRenderObj);
        Assert.Equal(mesh.Model.PolygonSurfaceTypes![0], test.Result.SurfaceType);
    }

    [Fact]
    public void TheTreeCastMatchesTheBruteForceAndMissesOutside()
    {
        var mesh = Fixture(1)[0];
        var brute = Down(0.2f, 0.3f);
        Assert.True(mesh.CastRay(ref brute));
        mesh.Model!.BuildAABTree();
        var tree = Down(0.2f, 0.3f);
        Assert.True(mesh.CastRay(ref tree));
        Assert.Equal(brute.Result, tree.Result);
        var miss = Down(0.8f, 0.8f);
        Assert.False(mesh.CastRay(ref miss));
        Assert.Equal(1f, miss.Result.Fraction);
        Assert.Null(miss.CollidedRenderObj);
    }

    [Fact]
    public void TheRayGoesIntoModelSpaceAndTheContactComesBack()
    {
        var mesh = Fixture(1)[0];
        var m = EnbMatrix3D.Identity;
        m.M14 = 10f; m.M24 = -3f;
        mesh.SetTransform(m);
        var test = Down(10.25f, -2.75f);
        Assert.True(mesh.CastRay(ref test));
        float t = ExpectedT(0.25f, 0.25f, 1f);
        Assert.Equal(t, test.Result.Fraction);
        Assert.Equal(new Vector3(10.25f, -2.75f, t * -10f + 5f), test.Result.ContactPoint);
    }

    [Fact]
    public void ACastIsRefusedByTypeAnimationHiddenOrStartBad()
    {
        var mesh = Fixture(1)[0];
        var test = Down(0.25f, 0.25f);
        test.CollisionType = 0;
        Assert.False(mesh.CastRay(ref test));
        test = Down(0.25f, 0.25f);
        test.Result.StartBad = true;
        Assert.False(mesh.CastRay(ref test));
        mesh.SetAnimationHidden(true);
        Assert.False(Cast(mesh, Down(0.25f, 0.25f)));
    }

    [Fact]
    public void ScaleCopiesASharedModelAndScalesItsGeometry()
    {
        var meshes = Fixture(2);
        Assert.Same(meshes[0].Model, meshes[1].Model);
        var shared = meshes[1].Model!;
        meshes[0].Scale(2f);
        Assert.NotSame(shared, meshes[0].Model);
        Assert.Equal(new Vector3(1f, 0f, 0f), shared.Positions![0]);
        var model = meshes[0].Model!;
        Assert.Equal(new Vector3(2f, 0f, 0f), model.Positions![0]);
        Assert.Equal(2f * shared.SphereRadius, model.SphereRadius);
        Assert.Equal(2f * shared.BoxMax, model.BoxMax);
        var test = Down(0.5f, 0.5f);
        Assert.True(meshes[0].CastRay(ref test));
        Assert.Equal(ExpectedT(0.5f, 0.5f, 2f), test.Result.Fraction);
        Assert.Equal(0.4f, test.Result.Fraction, 6);
        // Scale 1.0 does nothing.
        meshes[1].Scale(1f);
        Assert.Same(shared, meshes[1].Model);
    }

    [Fact]
    public void AUniformScaleScalesTheTreeAndANonUniformOneRebuildsIt()
    {
        var model = Fixture(1)[0].Model!;
        model.BuildAABTree();
        var tree = model.AABTree!;
        var max = tree.Nodes[0].Max;
        model.Scale(new Vector3(3f));
        Assert.NotSame(tree, model.AABTree);
        Assert.Equal(3f * max, model.AABTree!.Nodes[0].Max);
        Assert.Same(model, model.AABTree.Model);
        model.Scale(new Vector3(1f, 2f, 1f));
        Assert.Equal(new Vector3(3f, 6f, 3f), model.AABTree!.Nodes[0].Max);
        Assert.True((model.Bits & EnbMeshModelBits.RecomputeNormals) != 0);
    }

    [Fact]
    public void TheBoxTestSortsInsideCrossingAndApart()
    {
        var ray = Down(0f, 0f).Ray;
        Assert.Equal(2, EnbCollisionMath.OverlapBoxLine(Vector3.Zero, new Vector3(10f), ray));
        Assert.Equal(8, EnbCollisionMath.OverlapBoxLine(Vector3.Zero, new Vector3(1f), ray));
        Assert.Equal(8, EnbCollisionMath.OverlapBoxLine(new Vector3(0f, 0f, 4f), new Vector3(2f), ray));
        Assert.Equal(1, EnbCollisionMath.OverlapBoxLine(new Vector3(5f, 0f, 0f), new Vector3(1f), ray));
        Assert.Equal(1, EnbCollisionMath.OverlapBoxLine(new Vector3(0f, 0f, 20f), new Vector3(1f), ray));
    }

    private static IEnumerable<EnbMeshClass> Meshes(EnbRenderObjClass obj)
    {
        if (obj is EnbMeshClass mesh) { yield return mesh; yield break; }
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
            foreach (var sub in Meshes(obj.GetSubObject(i)!)) yield return sub;
    }

    private static byte[] ReadAll(IEnbFileClass file)
    {
        file.Open(1);
        var bytes = new byte[file.Size()];
        file.Read(bytes);
        file.Close();
        return bytes;
    }

    [InstalledRetailFact]
    public void AnInstalledShadowCasterIsCreatedScaledAndCastAgainst()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            string text = System.Text.Encoding.Latin1.GetString(ReadAll(retail.GetFile("LAND1493.INI")!));
            string section = Regex.Match(text, @"\[SHADOW\d+\][^\[]*", RegexOptions.IgnoreCase).Value;
            string asset = Regex.Match(section, @"Asset\s*=\s*([^\r\n;]+)", RegexOptions.IgnoreCase).Groups[1].Value.Trim();
            Assert.Equal("GST05", asset, ignoreCase: true);
            var scaleText = Regex.Match(section, @"Scale\s*=\s*([^\r\n;]+)", RegexOptions.IgnoreCase).Groups[1].Value.Trim();
            float scale = scaleText.Length == 0 ? 1f : float.Parse(scaleText, CultureInfo.InvariantCulture);
            var manager = new EnbW3DAssetManager { FileFactory = retail, AutoLoad = true, Dx8 = dx8 };
            // The HLOD makes its members through the global asset manager (DAT_00BFAEE0).
            var saved = EnbW3DAssetManager.Instance;
            EnbW3DAssetManager.Instance = manager;
            EnbRenderObjClass obj;
            try { obj = manager.CreateRenderObj(asset)!; }
            finally { EnbW3DAssetManager.Instance = saved; }
            Assert.NotNull(obj);
            var meshes = Meshes(obj).ToArray();
            Assert.NotEmpty(meshes);
            var mesh = meshes.OrderByDescending(m => m.Model!.SphereRadius).First();
            float radius = mesh.Model!.SphereRadius;
            obj.Scale(scale == 1f ? 2f : scale);
            float applied = scale == 1f ? 2f : scale;
            Assert.Equal(applied * radius, mesh.Model!.SphereRadius);
            obj.SetTransform(EnbMatrix3D.Identity);
            obj.ValidateTransform();
            mesh.ValidateTransform();
            var c = mesh.Model.SphereCenter;
            var m = mesh.Transform;
            var world = new Vector3(m.M11 * c.X + m.M12 * c.Y + m.M13 * c.Z + m.M14,
                m.M21 * c.X + m.M22 * c.Y + m.M23 * c.Z + m.M24, m.M31 * c.X + m.M32 * c.Y + m.M33 * c.Z + m.M34);
            float h = mesh.Model.SphereRadius * 4f;
            var test = new EnbRayCollisionTest
            {
                Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true },
                CollisionType = 0xFF,
                Ray = new EnbLineSegClass
                {
                    P0 = world + new Vector3(0f, 0f, h), P1 = world,
                    Delta = new Vector3(0f, 0f, -h), Direction = new Vector3(0f, 0f, -1f), Length = h,
                },
            };
            Assert.True(obj.CastRay(ref test));
            Assert.InRange(test.Result.Fraction, 0f, 1f);
            Assert.IsType<EnbMeshClass>(test.CollidedRenderObj);
            Assert.InRange(test.Result.ContactPoint.Z, world.Z, world.Z + h);
            return true;
        });
}
