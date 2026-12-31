using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's bound scene objects 0050D520 (00953890 / 00414C4A, 00941A60 / 00919070 / 00919080): the bound scene around the
/// sclient's +0x128C target, the user-interface view through UpdateSceneCameraBinding 00414C4A, scene +0x24 and the debug overlay seam. The
/// WW3D globals it sets are also set by the static-mesh host tests and the other MainView tests, so it is in the shared-globals collection
/// with them, which runs alone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewBoundObjectsTests : IDisposable
{
    private readonly RecordingDX8Device _device = new();
    private readonly EnbStaticSortList _defaultList = new();
    private readonly List<string> _log = [];

    public EnbMainViewBoundObjectsTests()
    {
        var dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.DefaultStaticSortList = _defaultList;
        EnbWW3D.StaticSortList = _defaultList;
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 640;
        dx8.ResolutionHeight = 480;
    }

    public void Dispose()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.DefaultStaticSortList = null;
        EnbWW3D.SortingRenderer = null;
        EnbWW3D.CurrentCamera = null;
    }

    /// <summary>A scene that notes what the camera and the static-sort slot hold when WW3DRenderScene reaches it.</summary>
    private sealed class ProbeScene(List<string> log, string name) : EnbSimpleSceneClass
    {
        public EnbMatrix3D Transform;
        public (float, float) Clip;
        public (float, float) Depth;
        public EnbStaticSortListClass? SortList;
        public int Renders;

        public override void PreRender()
        {
            var camera = EnbWW3D.CurrentCamera!;
            Transform = camera.Transform;
            camera.GetClipPlanes(out float znear, out float zfar);
            Clip = (znear, zfar);
            Depth = (camera.DepthMin, camera.DepthMax);
            SortList = EnbWW3D.StaticSortList;
            Renders++;
            log.Add(name);
        }
    }

    private sealed class Target(object? model, EnbMatrix3D transform) : IEnbMainViewBoundTarget
    {
        public object? Model14 => model;
        public EnbMatrix3D Transform28 => transform;
    }

    private sealed class Overlay(List<string> log) : IEnbMainViewDebugOverlay
    {
        public EnbMainView? Profiled;
        public void ProfilerSampleOverlay(bool flag) => log.Add($"sample {flag}");
        public void ProfileData(EnbMainView view) { Profiled = view; log.Add("profile"); }
        public void AddText(string text, uint colour) => log.Add($"text {text} {colour:X8}");
        public void RenderText() => log.Add("render text");
        public void Vt4() => log.Add("vt4");
    }

    private sealed class SClient(IEnbMainViewBoundTarget? target, int page, IEnbMainViewDebugOverlay overlay) : IEnbMainViewSClient
    {
        public EnbMainView? MainView1354 => null;
        public IEnbPresentedView? ActiveView1350 => null;
        public IEnbCockpitView? CockpitView135C => null;
        public uint Id112C => 0;
        public byte LandFlag => 0;
        public IEnbMainViewBoundTarget? Target128C => target;
        public int DebugPage14EC => page;
        public IEnbMainViewDebugOverlay DebugOverlay => overlay;
    }

    private sealed class Client(IEnbMainViewSClient sclient, bool byte1155) : IEnbMainViewFrameClient
    {
        public bool Byte1198 => false;
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public IEnbMainViewSClient? GetSClient() => sclient;
        public int Mode => 0;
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
        public bool Byte10FA => false;
        public bool Byte1155 => byte1155;
        public int Value115C => 300;
    }

    private sealed class UiList(EnbStaticSortList? sortList) : IEnbMainViewUiList
    {
        public readonly List<UiObject> Objects = [];
        public EnbStaticSortListClass? SortList => sortList;
        public void RenderObjects(IEnbMainViewUiView view, EnbCameraClass? camera)
        {
            foreach (var obj in Objects) obj.Render(view, camera);
        }
    }

    private sealed class UiView(ProbeScene scene, UiList list) : IEnbMainViewUiView
    {
        public EnbSimpleSceneClass Scene => scene;
        public bool Byte98 { get; set; } = true;
        public bool Byte99 { get; set; }
        public IEnbMainViewUiList List9C => list;
    }

    private sealed class UiObject(List<string> log, string name)
    {
        public void Render(IEnbMainViewUiView view, EnbCameraClass? camera)
            => log.Add($"{name} refs {view.Scene.RefCount} 98 {view.Byte98} 99 {view.Byte99} sort {EnbWW3D.StaticSortList is not null}");
    }

    private static readonly EnbMatrix3D CameraMatrix = new()
    {
        M11 = 0.8f, M12 = -0.6f, M13 = 0.1f, M14 = 10f,
        M21 = 0.6f, M22 = 0.8f, M23 = -0.3f, M24 = 20f,
        M31 = 0.05f, M32 = 0.2f, M33 = 0.9f, M34 = 30f,
    };

    private static readonly EnbMatrix3D TargetMatrix = new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, M14 = -5f, M24 = 7f, M34 = 1.5f,
    };

    private (EnbMainView View, ProbeScene Bound, ProbeScene UiScene, ProbeScene Scene24, UiList List, UiView Ui, Overlay Overlay)
        Make(IEnbMainViewBoundTarget? target, bool byte1155 = false, int page = 0)
    {
        var overlay = new Overlay(_log);
        var camera = new EnbCameraClass { DepthMin = 0.25f, DepthMax = 0.5f };
        camera.SetClipPlanes(3f, 300f);
        camera.SetTransform(CameraMatrix);
        var bound = new ProbeScene(_log, "bound");
        var uiScene = new ProbeScene(_log, "ui");
        var scene24 = new ProbeScene(_log, "scene24");
        var list = new UiList(new EnbStaticSortList());
        var ui = new UiView(uiScene, list);
        var view = new EnbMainView
        {
            Camera = camera,
            Client = new Client(new SClient(target, page, overlay), byte1155),
            GameScene = new EnbGameScene(true),
            Scene120 = bound,
            View1C = ui,
            Camera20 = new EnbCameraClass(),
            Scene24 = scene24,
            Camera28 = new EnbCameraClass(),
            AppliedSpacePoly = 12000,
            AppliedLandPoly = 9000,
            AppliedLandDetail = 3,
        };
        for (int i = 0; i < 4; i++)
        {
            view.Lights144[i] = new EnbLightClass(1)
            {
                Intensity = 0.5f + i,
                Diffuse = new Vector3(0.1f * i, 0.2f, 0.3f),
                Specular = new Vector3(0.7f, 0.1f * i, 0.4f),
                Direction = new Vector3(0.3f + i, -0.7f, 0.2f * i - 0.5f),
            };
            view.Lights154[i] = new EnbLightClass(0);
        }
        view.GameScene.SetAmbient(new Vector3(0.2f, 0.3f, 0.4f));
        list.Objects.Add(new UiObject(_log, "a"));
        list.Objects.Add(new UiObject(_log, "b"));
        return (view, bound, uiScene, scene24, list, ui, overlay);
    }

    [Fact]
    public void WithoutATargetOnlyTheViewAndScene24Render()
    {
        var (view, bound, uiScene, scene24, list, ui, _) = Make(null);
        view.RenderBoundSceneObjects();
        Assert.Equal(["ui", "a refs 2 98 True 99 True sort True", "b refs 2 98 True 99 True sort True", "scene24", "vt4"], _log);
        Assert.Equal(0, bound.Renders);
        // 00919070 put the view's list in DAT_00BFAE6C for its render; 00919080 put DAT_00BFAE68 back.
        Assert.Same(list.SortList, uiScene.SortList);
        Assert.Same(_defaultList, scene24.SortList);
        Assert.Same(_defaultList, EnbWW3D.StaticSortList);
        Assert.Equal((true, false), (ui.Byte98, ui.Byte99));
        Assert.Equal(1, uiScene.RefCount);
    }

    [Fact]
    public void ATargetWithoutAModelIsSkipped()
    {
        var (view, bound, _, _, _, _, _) = Make(new Target(null, TargetMatrix));
        view.RenderBoundSceneObjects();
        Assert.Equal(0, bound.Renders);
        Assert.Equal(new Vector3(0f, 0f, 1f), view.Lights154[0]!.Direction);
    }

    [Fact]
    public void ANullViewListLeavesTheSortListAsItWas()
    {
        var (view, _, uiScene, _, _, _, _) = Make(null);
        var list = new UiList(null);
        view.View1C = new UiView(uiScene, list);
        view.RenderBoundSceneObjects();
        Assert.Same(_defaultList, uiScene.SortList);
    }

    [Fact]
    public void TheBoundSceneRendersFromTheTargetAndThePairsTurnWithTheCamera()
    {
        var (view, bound, _, _, _, _, _) = Make(new Target(new object(), TargetMatrix));
        var camera = view.Camera!;
        view.RenderBoundSceneObjects();
        Assert.Equal("bound", _log[0]);
        Assert.Equal(1, bound.Renders);
        Assert.Equal(TargetMatrix, bound.Transform);
        Assert.Equal((1f, 150f), bound.Clip);
        Assert.Equal((0f, 0.95f), (bound.Depth.Item1, bound.Depth.Item2));
        Assert.Equal(new Vector3(0.2f, 0.3f, 0.4f), bound.Ambient);
        // Restored.
        Assert.Equal(CameraMatrix, camera.Transform);
        Assert.Equal((3f, 300f), (camera.ZNear, camera.ZFar));
        Assert.Equal((0.25f, 0.5f), (camera.DepthMin, camera.DepthMax));
        var m = CameraMatrix;
        for (int i = 0; i < 4; i++)
        {
            var first = view.Lights144[i]!;
            var second = view.Lights154[i]!;
            Assert.Equal(1, second.Type);
            Assert.Equal(first.Intensity, second.Intensity);
            Assert.Equal(first.Diffuse, second.Diffuse);
            Assert.Equal(first.Specular, second.Specular);
            Assert.True(second.IsForceVisible());
            float x = first.Direction.X, y = first.Direction.Y, z = first.Direction.Z;
            var expected = new Vector3(
                (m.M13 * z + m.M12 * y) + m.M11 * x,
                (m.M23 * z + m.M22 * y) + m.M21 * x,
                (y * m.M32 + m.M33 * z) + m.M31 * x);
            Assert.Equal(expected, second.Direction);
            // The first light is untouched.
            Assert.Equal(new Vector3(0.3f + i, -0.7f, 0.2f * i - 0.5f), first.Direction);
        }
    }

    [Fact]
    public void TheOverlayDrawsThePbLineOnPageOne()
    {
        var (view, _, _, _, _, _, overlay) = Make(null, byte1155: true, page: 1);
        view.RenderBoundSceneObjects();
        Assert.Equal(["sample False", "profile", "text PB=12000 SB=300 LB=9000 LOD=3\n FFFF0000", "render text", "vt4"], _log[^5..]);
        Assert.Same(view, overlay.Profiled);
    }

    [Fact]
    public void TheOverlayOnAnotherPageHasNoPbLine()
    {
        var (view, _, _, _, _, _, _) = Make(null, byte1155: true, page: 3);
        view.RenderBoundSceneObjects();
        Assert.Equal(["scene24", "sample False", "profile", "render text", "vt4"], _log[^5..]);
    }

    [Fact]
    public void TheWw3dSlotSwapsOnlyForANonNullList()
    {
        var other = new EnbStaticSortList();
        EnbWW3D.SetStaticSortList(null);
        Assert.Same(_defaultList, EnbWW3D.StaticSortList);
        EnbWW3D.SetStaticSortList(other);
        Assert.Same(other, EnbWW3D.StaticSortList);
        EnbWW3D.ResetStaticSortList();
        Assert.Same(_defaultList, EnbWW3D.StaticSortList);
    }
}
