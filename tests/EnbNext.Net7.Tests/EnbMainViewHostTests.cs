using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's mode frames (00945970 / 00945990): space 0050E090, gas giant 0050DB20 and planet 0050E6E0. The
/// scenes log each visibility check (vt+0x64) and each render; the game scene and the dazzle layer are not probed. The
/// WW3D globals are shared with the other MainView tests, so these run in the bound-objects collection,
/// alone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewHostTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly List<string> _log = [];

    public EnbMainViewHostTests()
    {
        var dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        var list = new EnbStaticSortList();
        EnbWW3D.DefaultStaticSortList = list;
        EnbWW3D.StaticSortList = list;
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 640;
        dx8.ResolutionHeight = 480;
        EnbWW3D.FrameCount = 0;
        EnbDynamicVBAccess.GpuBuffer = null;
        EnbDynamicVBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbDynamicVBAccess.GpuBuffer = null;
        EnbDynamicVBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.DefaultStaticSortList = null;
        EnbWW3D.SortingRenderer = null;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.InRender = false;
        EnbWW3D.FrameCount = 0;
        EnbDazzleLayer.Active = null;
    }

    private sealed class Probe(List<string> log, string name) : EnbSimpleSceneClass
    {
        public (float, float) VisibilityClip;
        /// <summary>Whose range it looks at when it is drawn.</summary>
        public EnbCameraClass? Eye;
        public (float, float) Range;

        public override void CheckVisibility(EnbCameraClass camera)
        {
            camera.GetClipPlanes(out float znear, out float zfar);
            VisibilityClip = (znear, zfar);
            log.Add("vis " + name);
            base.CheckVisibility(camera);
        }

        public override void PreRender()
        {
            log.Add("draw " + name);
            if (Eye != null) Range = (Eye.DepthMin, Eye.DepthMax);
        }
    }

    private sealed class Overlay : IEnbMainViewDebugOverlay
    {
        public void ProfilerSampleOverlay(bool flag) { }
        public void ProfileData(EnbMainView view) { }
        public void AddText(string text, uint colour) { }
        public void RenderText() { }
        public void Vt4() { }
    }

    private sealed class SClient : IEnbMainViewSClient
    {
        public EnbMainView? MainView1354 => null;
        public IEnbPresentedView? ActiveView1350 => null;
        public IEnbCockpitView? CockpitView135C => null;
        public uint Id112C => 0;
        public byte LandFlag => 0;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => 0;
        public IEnbMainViewDebugOverlay DebugOverlay { get; } = new Overlay();
    }

    private sealed class Client(List<string> log, bool byte10FA, bool byte1198 = false) : IEnbMainViewFrameClient
    {
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        private readonly SClient _sclient = new();
        public IEnbMainViewSClient? GetSClient() => _sclient;
        public int Mode => 0;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) => log.Add($"assert {line:X}");
        public bool Byte10 => false;
        public uint Time10BC { get { log.Add("update"); return 0; } }
        public long Time10C0 => 0;
        public float Time1390 => 0f;
        public float FogStart10EC => 0f;
        public float FogEnd10F0 => 0f;
        public bool Byte10F8 => false;
        public bool Byte10F9 => false;
        public float Fog10FC => 0f;
        public float Fog1100 => 0f;
        public bool Byte10FA => byte10FA;
        public bool Byte1155 => false;
        public int Value115C => 0;
        public bool Byte1198 => byte1198;
    }

    private sealed class OClient : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => false;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class OView : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => null;
        public int GetSectorNumber() => 1;
    }

    private sealed class UiList : IEnbMainViewUiList
    {
        public EnbStaticSortListClass? SortList => null;
        public void RenderObjects(IEnbMainViewUiView view, EnbCameraClass? camera) { }
    }

    private sealed class UiView(Probe scene) : IEnbMainViewUiView
    {
        public EnbSimpleSceneClass Scene => scene;
        public bool Byte98 { get; set; }
        public bool Byte99 { get; set; }
        public IEnbMainViewUiList List9C { get; } = new UiList();
    }

    private Probe _world = null!;

    /// <summary>A MainView over this fixture's probed scenes (EnbLiveFrameHookTests uses it).</summary>
    internal EnbMainView MakeView(bool byte10FA, bool byte1198 = false) => View(byte10FA, byte1198: byte1198);

    private EnbMainView View(bool byte10FA, bool byte130 = true, bool byte1198 = false)
    {
        var camera = new EnbCameraClass { DepthMin = 0.25f, DepthMax = 0.5f };
        camera.SetClipPlanes(3f, 300f);
        camera.SetPosition(new Vector3(1f, 2f, 3f));
        _world = new Probe(_log, "11C");
        var view = new EnbMainView
        {
            Camera = camera,
            Client = new Client(_log, byte10FA, byte1198),
            Scene110 = new Probe(_log, "110"),
            Scene114 = new Probe(_log, "114") { Eye = camera },
            Scene11C = _world,
            GameScene = new EnbGameScene(false),
            DazzleLayer = new EnbDazzleLayer(),
            View1C = new UiView(new Probe(_log, "ui")),
            Camera20 = new EnbCameraClass(),
            Scene24 = new Probe(_log, "24"),
            Camera28 = new EnbCameraClass(),
            OrbitalManager = new EnbOrbitalManager(new OClient(), new OView(), EnbRetailIniDocument.Parse(""))
            {
                MinDistance = 100f,
                MaxDistance = 5000f,
            },
            Byte168 = true,
            Byte130 = byte130,
            AppliedSpacePoly = 12000,
            AppliedLandPoly = 9000,
        };
        for (int i = 0; i < 4; i++) view.Lights144[i] = new EnbLightClass(1);
        view.Light164 = new EnbLightClass(1);
        return view;
    }

    private static readonly string[] Prelude = ["vis 110", "vis 114", "vis ui", "vis 24", "vis 11C"];

    private static string[] Expect(params string[] draws) => ["update", .. Prelude, .. draws, "draw ui", "draw 24"];

    /// <summary>znear' from the default camera's view plane (-t, -t / a)..(t, t / a): tan(hfov / 2) = t, so the
    /// distance over sqrt(1 + t^2 + (t / a)^2), in double.</summary>
    private static float WorldNear(EnbCameraClass camera, float distance)
    {
        double h = (camera.ViewPlaneMax.X - camera.ViewPlaneMin.X) / 2.0, v = (camera.ViewPlaneMax.Y - camera.ViewPlaneMin.Y) / 2.0;
        return (float)(distance / Math.Sqrt(1.0 + h * h + v * v));
    }

    private void AssertEnded(EnbMainView view)
    {
        Assert.False(EnbWW3D.InRender);
        Assert.Equal(1, EnbWW3D.FrameCount);
        Assert.Same(view.DazzleLayer, EnbDazzleLayer.Active);
        // Every pass put the camera's clip planes and range back.
        Assert.Equal((3f, 300f, 0.25f, 0.5f), (view.Camera!.ZNear, view.Camera.ZFar, view.Camera.DepthMin, view.Camera.DepthMax));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void SpaceFrame_PassOrderFollowsTheBackdropByte(bool byte10FA, bool byte130)
    {
        var view = View(byte10FA, byte130);
        Assert.Equal(0, view.RenderSpaceFrame(2f, 900f));
        string[] draws = byte10FA
            ? (byte130 ? ["draw 114", "draw 11C", "draw 110"] : ["draw 11C", "draw 110"])
            : (byte130 ? ["draw 110", "draw 114", "draw 11C"] : ["draw 110", "draw 11C"]);
        Assert.Equal(Expect(draws), _log);
        if (byte130) Assert.Equal((1f, 1f), ((Probe)view.Scene114!).Range);      // 00AECEE8
        AssertEnded(view);
        // The clear: the target only with +0x10FA, z always (a viewport and a Clear either way).
        Assert.Contains(_device.Calls, c => c.StartsWith("Clear", StringComparison.Ordinal));
    }

    [Fact]
    public void Render_ModeZeroIsTheSpaceFrameWithTheCameraClipPlanes()
    {
        var direct = View(false);
        direct.RenderSpaceFrame(3f, 300f);
        var expected = _log.ToArray();
        _log.Clear();
        EnbWW3D.FrameCount = 0;
        var view = View(false);
        Assert.Equal(0, view.Render(true));
        Assert.Equal(expected, _log);
        AssertEnded(view);
    }

    private sealed class Own(Action<EnbUiView> draw) : IEnbOwnWindow
    {
        public void Draw(EnbUiView view) => draw(view);
        public bool Take(in EnbInputEvent e) => false;
        public bool HasMouse => false;
        public bool Replaces(nuint window) => false;
    }

    /// <summary>The host of the main view.</summary>
    [Fact]
    public void NextsOwnWindowsAreDrawnBetweenTheInterfaceAndTheMouse()
    {
        var view = View(false);
        EnbOwnInterface.Open(new Own(v => _log.Add(v == view && EnbWW3D.InRender ? "own" : "?")));
        try { view.RenderInitializing(); }
        finally { EnbOwnInterface.CloseAll(); }
        Assert.Equal(["draw ui", "vis ui", "own", "draw 24", "vis 24"], _log);
    }

    [Fact]
    public void Render_InitializingDrawsOnlyTheBoundSceneObjects()
    {
        var view = View(false, byte1198: true);
        Assert.Equal(0, view.Render(false));
        // No Update and no prelude: only 0050D520's two WW3DRenderScene calls (each PreRender, then the visibility check).
        Assert.Equal(["draw ui", "vis ui", "draw 24", "vis 24"], _log);
        Assert.False(EnbWW3D.InRender);
        Assert.Equal(1, EnbWW3D.FrameCount);
    }

    [Fact]
    public void Prelude_ChecksTheWorldSceneAtTheOrbitalRange()
    {
        var view = View(false);
        view.RenderSpaceFrame(2f, 900f);
        var (znear, zfar) = _world.VisibilityClip;
        Assert.Equal(5000f, zfar);
        Assert.Equal(WorldNear(view.Camera!, 100f), znear, 4);
    }

    [Fact]
    public void FieldOfView_IsTwiceTheArctangentOfHalfTheSpan()
    {
        var camera = new EnbCameraClass();
        camera.ViewPlaneMin = new Vector2(-1f, -0.5f);
        camera.ViewPlaneMax = new Vector2(1f, 0.5f);
        Assert.Equal((float)(Math.PI / 2), camera.GetHorizontalFieldOfView());
        Assert.Equal((float)(2 * Math.Atan(0.5)), camera.GetVerticalFieldOfView());
    }

    [Fact]
    public void GasGiantFrame_DrawsTheWorldBeforeTheSky()
    {
        var view = View(true);
        Assert.Equal(0, view.RenderGasGiantFrame(2f, 900f));
        Assert.Equal(Expect("draw 11C", "draw 110"), _log);
        AssertEnded(view);
    }

    [Fact]
    public void PlanetFrame_WithoutALandSkipsTheUpdateAndTintsTheSky()
    {
        var view = View(false);
        Assert.Equal(0, view.RenderPlanetFrame(2f, 900f));
        Assert.Equal(Expect("draw 114", "draw 11C", "draw 110")[1..], _log);
        // 00510D40 drew the quad: its dynamic buffers were taken.
        Assert.NotNull(EnbDynamicVBAccess.GpuBuffer);
        AssertEnded(view);
    }

    [Fact]
    public void PlanetFrame_ABrightFogDropsScene114()
    {
        var view = View(false);
        view.FogColor16C = new Vector3(0.5f, 0.25f, 0.1f); // 0.25 + 0.0625 + 0.01 = 0.3225, not below 0.3
        view.RenderPlanetFrame(2f, 900f);
        Assert.Equal(Expect("draw 11C", "draw 110")[1..], _log);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlanetFrame_UnderTheSeaOnlyTheWorldIsDrawn(bool byte10FA)
    {
        var view = View(byte10FA);
        view.Land = new EnbLandClass { HasSea = true, SeaLevel = 10f };
        view.RenderPlanetFrame(2f, 900f);
        Assert.Equal(Expect(byte10FA ? [] : ["draw 11C"]), _log);
        Assert.Null(EnbDynamicVBAccess.GpuBuffer);
    }

    [Fact]
    public void PlanetFrame_AboveTheSeaWithTheBackdropDrawsTheSkyFirst()
    {
        var view = View(true);
        view.Land = new EnbLandClass { HasSea = true, SeaLevel = 3f }; // not above the camera z 3.0
        view.RenderPlanetFrame(2f, 900f);
        Assert.Equal(Expect("draw 110", "draw 114", "draw 11C"), _log);
    }
}
