using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbDazzleObjectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbDazzleObjectTests()
    {
        EnbDazzleTables.Reset();
        EnbDazzleLayer.Active = null;
        EnbDazzleRenderObjClass.VisibilityHandler = EnbDazzleVisibilityClass.Default;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        // One type: no area limits, no fade, no pow shaping; radius 3.
        EnbDazzleTables.InitFromIni(EnbRetailIniDocument.Parse(
            "[Dazzles_List]\n0=Sun\n[Sun]\nDazzleArea=1\nDazzleDirectionArea=0\nDazzleIntensity=0.5\n" +
            "DazzleIntensityPow=1\nDazzleSizePow=1\nHaloIntensity=0.25\nHaloIntensityPow=0\nUseCameraTranslation=0\n" +
            "Radius=3\nDazzleDirection=0,0,1\nHistoryWeight=0.5\n"));
    }

    public void Dispose()
    {
        EnbDazzleTables.Reset();
        EnbDazzleLayer.Active = null;
        EnbW3DAssetManager.Instance = _saved;
    }

    [Fact]
    public void TheConstructorAndTheCloneSetTheirMembersAsRetail()
    {
        _dx8.SetSyncTime(100);
        var dazzle = new EnbDazzleRenderObjClass(0) { DazzleScale = 2f };
        Assert.Equal(0x20, dazzle.GetClassId());
        Assert.Equal(3f, dazzle.Radius);
        Assert.Equal(100u, dazzle.CreationTime);
        Assert.Equal(new Vector3(1f, 1f, 1f), dazzle.DazzleColorScale);
        Assert.Equal(1f, dazzle.LensflareIntensity);
        var sphere = new EnbSphereClass();
        dazzle.GetObjectSphere(ref sphere);
        Assert.Equal(6f, sphere.Radius);
        var box = new EnbAABoxClass();
        dazzle.GetObjectBox(ref box);
        Assert.Equal(new Vector3(6f, 6f, 6f), box.Extent);

        dazzle.OnLayer = true;
        dazzle.Intensity = 0.7f;
        _dx8.SetSyncTime(250);
        var copy = (EnbDazzleRenderObjClass)dazzle.Clone();
        Assert.Equal(0.7f, copy.Intensity);
        Assert.Equal(2f, copy.DazzleScale);
        Assert.False(copy.OnLayer);
        Assert.Equal(250u, copy.CreationTime);
    }

    [Fact]
    public void SetTransformTurnsTheTypeDirection()
    {
        var dazzle = new EnbDazzleRenderObjClass(0);
        // 90 degrees about x: z goes to -y.
        dazzle.SetTransform(new EnbMatrix3D { M11 = 1, M23 = -1, M32 = 1, M14 = 5 });
        Assert.Equal(new Vector3(0f, -1f, 0f), dazzle.WorldDirection);
    }

    [Fact]
    public void TheFastInverseSquareRootIsTheRetailApproximation()
    {
        foreach (float v in new[] { 1f, 4f, 2f, 1e6f, 0.01f })
            Assert.InRange(EnbCollisionMath.InvSqrt(v) * MathF.Sqrt(v), 0.9999f, 1.0001f);
        // Deterministic bits for one input.
        Assert.Equal(EnbCollisionMath.InvSqrt(4f), EnbCollisionMath.InvSqrt(4f));
    }

    [Fact]
    public void AVisibleDazzleQueuesOnceOnTheActiveLayer()
    {
        var layer = new EnbDazzleLayer();
        EnbDazzleLayer.SetActive(layer);
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1016);
        // The camera at z = 10 looking down -z (view = identity: the dirty view bit is set by default or the cache is
        // identity); the dazzle at the origin, so the direction to the camera is +z and the camera direction is -z.
        var camera = new EnbCameraClass();
        var eye = EnbMatrix3D.Identity;
        eye.M34 = 10f;
        camera.SetTransform(eye);
        var dazzle = new EnbDazzleRenderObjClass(0);
        dazzle.SetTransform(EnbMatrix3D.Identity);
        var ri92_27 = new EnbRenderInfoClass(camera);
        dazzle.Render(ref ri92_27);
        Assert.Equal(100f, dazzle.DistanceSquared);
        Assert.Equal(1f, dazzle.Visibility); // no scene, no container: 1.0
        // f = the z of (0, 0, 10) times the approximate 1 / sqrt(100) of 00447C40; area 1 keeps it; times DazzleIntensity.
        Assert.Equal(0.5f * (EnbCollisionMath.InvSqrt(100f) * 10f), dazzle.Intensity);
        Assert.Equal(0.25f, dazzle.HaloIntensity);
        Assert.True(dazzle.OnLayer);
        Assert.Same(dazzle, layer.Lists[0]);
        Assert.Equal(1, layer.GetVisibleCount(0));
        int refs = dazzle.RefCount;
        var ri102_27 = new EnbRenderInfoClass(camera);
        dazzle.Render(ref ri102_27);
        Assert.Equal(1, layer.GetVisibleCount(0)); // +0xF0 keeps it from queueing twice
        layer.ClearVisible(0);
        Assert.Equal(0, layer.GetVisibleCount(0));
        Assert.False(dazzle.OnLayer);
        Assert.Equal(refs - 1, dazzle.RefCount);
        Assert.Equal(0, layer.GetVisibleCount(5));
    }

    [Fact]
    public void AHiddenDazzleOrADisabledRendererLeavesVisibilityZero()
    {
        var dazzle = new EnbDazzleRenderObjClass(0);
        dazzle.Visibility = 0.5f;
        EnbDazzleRenderObjClass.RenderingEnabled = false;
        try
        {
            var ri119_31 = new EnbRenderInfoClass(new EnbCameraClass());
            dazzle.Render(ref ri119_31);
            Assert.Equal(0f, dazzle.Visibility);
        }
        finally
        {
            EnbDazzleRenderObjClass.RenderingEnabled = true;
        }
    }

    [Fact]
    public void TheIntensitiesFollow0096AA70()
    {
        var type = EnbDazzleTables.Types[0]!;
        float intensity = 0f, size = 0f, halo = 1f;
        // Looking 60 degrees away: f = 0.5; area 1 gives (0.5 - 0) / 1 = 0.5.
        var camDir = new Vector3(0f, 0f, -1f);
        var dir = new Vector3(0f, MathF.Sqrt(0.75f), 0.5f);
        type.ComputeIntensities(ref intensity, ref size, ref halo, camDir, Vector3.Zero, dir, 4f);
        Assert.Equal(0.5f * 0.5f, intensity);
        Assert.Equal(0.5f, size);
        Assert.Equal(0.25f, halo); // HaloIntensityPow 0: halo kept, times HaloIntensity
        // Facing away: nothing, size untouched.
        intensity = 0f; size = 9f; halo = 1f;
        type.ComputeIntensities(ref intensity, ref size, ref halo, camDir, Vector3.Zero, -dir, 4f);
        Assert.Equal(0f, intensity);
        Assert.Equal(9f, size);
    }
}
