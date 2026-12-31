using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's scene passes: SharedScenePass 0050D060, SharedWorldPass 0050CE00, 0050D310 and 0050D430, from
/// their decompile and the camera's 00945930 / 00945950. The depth range a pass sets shows in the viewport 00945440
/// sends (MinZ / MaxZ); its clip planes in the projection the camera rebuilt.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewPassTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();

    public EnbMainViewPassTests()
    {
        var dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 640;
        dx8.ResolutionHeight = 480;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
        EnbWW3D.CurrentCamera = null;
    }

    private sealed class Client(int mode, bool byte10FA) : IEnbMainViewFrameClient
    {
        public bool Byte1198 => false;
        public bool Byte1155 => false;
        public int Value115C => 0;
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => mode;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) { }
        public bool Byte10 => false;
        public uint Time10BC => 0;
        public long Time10C0 => 0;
        public float Time1390 => 0f;
        public float FogStart10EC => 0f;
        public float FogEnd10F0 => 0f;
        public bool Byte10F8 => false;
        public bool Byte10F9 => false;
        public float Fog10FC => 0f;
        public float Fog1100 => 0f;
        public bool Byte10FA => byte10FA;
    }

    private static EnbMainView View(int mode, bool byte10FA = false)
    {
        var camera = new EnbCameraClass { DepthMin = 0.25f, DepthMax = 0.5f };
        camera.SetClipPlanes(3f, 300f);
        return new EnbMainView
        {
            Camera = camera,
            Client = new Client(mode, byte10FA),
            Scene110 = new EnbSimpleSceneClass(),
            Scene11C = new EnbSimpleSceneClass(),
            GameScene = new EnbGameScene(true),
            DazzleLayer = new EnbDazzleLayer(),
        };
    }

    /// <summary>The projection a camera with these clip planes builds.</summary>
    private static Matrix4x4 Projection(float znear, float zfar)
    {
        var camera = new EnbCameraClass();
        camera.SetClipPlanes(znear, zfar);
        camera.UpdateProjection();
        return camera.Projection;
    }

    private void AssertPass(EnbMainView view, float minZ, float maxZ, float znear, float zfar)
    {
        var viewport = Assert.Single(_device.Viewports);
        Assert.Equal((minZ, maxZ), (viewport.MinZ, viewport.MaxZ));
        var camera = view.Camera!;
        Assert.Equal(Projection(znear, zfar), camera.Projection);
        // Restored: the clip planes (projection invalid again) and the depth range.
        Assert.Equal((3f, 300f), (camera.ZNear, camera.ZFar));
        Assert.False(camera.ProjectionValid);
        Assert.Equal((0.25f, 0.5f), (camera.DepthMin, camera.DepthMax));
    }

    [Theory]
    [InlineData(0, false, 1f, 1f)]
    [InlineData(1, true, 1f, 1f)]
    [InlineData(1, false, 0.95f, 0.96f)]
    [InlineData(5, false, 0.95f, 0.975f)]
    [InlineData(3, false, 0.25f, 0.5f)]
    public void SharedScenePass_TakesTheModesDepthRangeAndTheSkyClip(int mode, bool byte10FA, float minZ, float maxZ)
    {
        var view = View(mode, byte10FA);
        view.RenderSharedScenePass();
        AssertPass(view, minZ, maxZ, 20f, 100000f);
        Assert.Same(view.Camera, EnbWW3D.CurrentCamera);
    }

    [Theory]
    [InlineData(0, 0.95f, 1f)]
    [InlineData(1, 0.96f, 1f)]
    [InlineData(5, 0.975f, 1f)]
    [InlineData(2, 0.25f, 0.5f)]
    public void SharedWorldPass_TakesTheModesDepthRangeAndTheGivenClip(int mode, float minZ, float maxZ)
    {
        var view = View(mode);
        view.RenderSharedWorldPass(7f, 7000f);
        AssertPass(view, minZ, maxZ, 7f, 7000f);
    }

    [Fact]
    public void GameScenePass_RendersTheGameSceneInTheNearRange()
    {
        var view = View(0);
        view.RenderGameScenePass(2f, 900f);
        AssertPass(view, 0f, 0.95f, 2f, 900f);
    }

    [Fact]
    public void DazzlePass_DrawsTheLayerAtTheFarEnd()
    {
        var view = View(0);
        view.RenderDazzlePass(5f, 500f);
        // 0096EB60 applies the camera (00945440) with the pass's range and clip planes.
        AssertPass(view, 1f, 1f, 5f, 500f);
    }
}
