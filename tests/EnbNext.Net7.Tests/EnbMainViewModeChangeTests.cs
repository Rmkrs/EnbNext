using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's mode change 00514010 and the renderer part of the client's 007511A0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewModeChangeTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;
    private readonly List<string> _log = [];
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbMainViewModeChangeTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbWW3D.MeshRenderer = _savedRenderer;
    }

    private sealed class Client(List<string> log, int mode) : IEnbMainViewClient
    {
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => mode;
        public void RebuildAvatarCache() => log.Add("avatars");
        public void FlushAudioCache() => log.Add("audio");
        public void ReportAssertionFailure(uint message, uint file, int line) => log.Add($"assert {message:X8} {file:X8} {line:X}");
    }

    private sealed class Ui(List<string> log, string name, bool byte7C) : IEnbMainViewInterface
    {
        public void Vt60() { }
        public void Vt64() { }
        public int Count3C { get; set; }
        public void Vt88(EnbRenderObjClass? obj) { }
        public bool Byte7C => byte7C;
        public void Vt58() => log.Add(name + ".58");
        public void Vt5C() => log.Add(name + ".5C");
    }

    private sealed class Probe(string? name) : EnbRenderObjClass
    {
        public override int GetNumPolys() => 0;
        public override EnbRenderObjClass Clone() => new Probe(name);
        public override int GetClassId() => 0;
        public override string? GetName() => name;
    }

    private sealed class Prototype(List<string> log) : EnbPrototypeClass
    {
        public override string? GetName() => "proto";
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => new Probe(null);
        public override void Destroy() => log.Add("prototype");
    }

    private EnbMainView View(int clientMode, bool byte7C) => new()
    {
        GameScene = new EnbGameScene(false),
        Client = new Client(_log, clientMode),
        Interface138 = new Ui(_log, "138", byte7C),
        Interface1D0 = new Ui(_log, "1D0", false),
        Camera = new EnbCameraClass(),
    };

    [Fact]
    public void SpaceToPlanet_RebuildsTheSceneAroundTheInterfaceAndSwapsTheInterfaces()
    {
        var view = View(1, byte7C: true);
        var probe = new Probe("plt");
        view.GameScene!.AddRenderObject(probe);
        int held = probe.RefCount;
        EnbW3DAssetManager.Instance!.AddPrototype(new Prototype(_log));
        view.HandleClientModeChanged(0, 1);
        Assert.True(probe.RefCount < held, $"the scene released the object ({held} -> {probe.RefCount})");
        Assert.Equal(["138.5C", "138.58", "avatars", "prototype", "audio", "1D0.5C", "138.5C", "1D0.58", "138.5C"], _log);
        Assert.Contains("ResourceManagerDiscardBytes 0", _device.Calls);
    }

    [Fact]
    public void TheRendererCallsRunInRetailOrder()
    {
        var view = View(5, byte7C: false);
        int calls = _dx8.CallCount;
        view.HandleClientModeChanged(5, 5);
        Assert.Equal(calls + 1, _dx8.CallCount);
        Assert.Equal(["avatars", "audio"], _log);
        Assert.True(EnbWW3D.MeshRenderer!.RegisteredModels.IsEmpty);
        Assert.True(EnbWW3D.MeshRenderer.SkinContainers.IsEmpty);
    }

    [Fact]
    public void PlanetToSpace_ResetsTheCameraDepthAndReportsAWrongClientMode()
    {
        var view = View(1, byte7C: false);
        view.Camera!.DepthMin = 0.25f;
        view.Camera.DepthMax = 0.5f;
        view.HandleClientModeChanged(1, 0);
        Assert.Equal((0f, 1f), (view.Camera.DepthMin, view.Camera.DepthMax));
        Assert.Equal(["avatars", "audio", "assert 00B76708 00B762D0 86F", "1D0.5C", "1D0.58", "138.58"], _log);
    }

    [Fact]
    public void AnOtherMode_SkipsTheSceneRebuildAndTheInterfaces()
    {
        var view = View(2, byte7C: true);
        var probe = new Probe("plt");
        view.GameScene!.AddRenderObject(probe);
        int held = probe.RefCount;
        view.HandleClientModeChanged(2, 3);
        Assert.Equal(held, probe.RefCount);
        Assert.Equal(["avatars", "audio", "assert 00B76708 00B762D0 86F"], _log);
    }
}
