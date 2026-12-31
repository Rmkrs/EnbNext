using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The effect base constructors 006E6710 / 006E7D70, the 0xE4 render-object effect 006EFC70 with its vt+0x18
/// 006EFBB0 / vt+0x20 006EFC00, the setters 006E74B0 / 006E6ED0 completing SClientRegisterEffect 00727780, and effect
/// type zero 006EA5E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEffectObjectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbReadFiles _read = new();
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;

    public EnbEffectObjectTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager();

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        _read.Dispose();
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
    }

    private sealed class Robj : EnbRenderObjClass
    {
        public int Transforms;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Robj();
        public override void SetTransform(in EnbMatrix3D m)
        {
            Transforms++;
            base.SetTransform(m);
        }
    }

    private sealed class Scene : IEnbSceneClass
    {
        public int Refs = 1;
        public readonly List<string> Log = [];
        public void AddRef() => Refs++;
        public void ReleaseRef() => Refs--;
        public void AddRenderObject(EnbRenderObjClass obj) => Log.Add("add");
        public void RemoveRenderObject(EnbRenderObjClass obj) => Log.Add("remove");
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        /// <summary>vt+0x44: a test scene that sees every point.</summary>
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point) => 1f;
    }

    private sealed class Camera : EnbRefCountClass
    {
    }

    [Fact]
    public void TheConstructorsSetTheNodeTheDefaultsAndTheRoundedDuration()
    {
        var robj = new Robj();
        var e = new EnbRenderObjectEffect(null, 7, 40, 250, 100, robj);
        Assert.Equal(7u, e.Id);
        Assert.Equal(40u, e.StartTime);
        Assert.Equal(300u, e.Duration);
        Assert.Equal(100u, e.CycleTime);
        Assert.Equal(0xFFFFFFFFu, e.Key);
        Assert.Equal(4u, e.HashFlags);
        Assert.Same(e, e.Record);
        Assert.Same(e, e.Self);
        Assert.Null(e.Next);
        Assert.Null(e.Prev);
        Assert.Equal(-1, e.Int54);
        Assert.Equal(-1, e.Int58);
        Assert.Equal(1f, e.Float68);
        Assert.Equal(1f, e.Float78);
        Assert.Equal(0x180u, e.Flags);
        Assert.Equal(0, e.BoneNameChain.Count);
        Assert.Same(robj, e.RenderObject);
        Assert.Equal(2, robj.RefCount);
        Assert.Equal(1, robj.Transforms);
        Assert.Equal(EnbMatrix3D.Identity, robj.Transform);
        Assert.Equal(200u, new EnbRenderObjectEffect(null, 1, 0, 200, 100, new Robj()).Duration);
        Assert.Equal(100u, new EnbRenderObjectEffect(null, 1, 0, 0, 100, new Robj()).Duration);
        Assert.Equal(0xFFFFFFFFu, new EnbRenderObjectEffect(null, 1, 0, 0xFFFFFFFFu, 100, new Robj()).Duration);
        Assert.Equal(250u, new EnbRenderObjectEffect(null, 1, 0, 250, 0, new Robj()).Duration);
    }

    [Fact]
    public void RegisterLinksThenHoldsTheSceneAndTheCamera()
    {
        var hash = new EnbSClientEffectHash();
        var e = new EnbRenderObjectEffect(null, 9, 0, 0, 0, new Robj());
        var scene = new Scene();
        var camera = new Camera();
        hash.Register(e, scene, camera);
        Assert.Same(e, hash.Find(9));
        Assert.Same(scene, e.Scene);
        Assert.Same(camera, e.Camera);
        Assert.Equal(2, scene.Refs);
        Assert.Equal(2, camera.RefCount);
        Assert.Empty(scene.Log);
        e.SetScene(scene);
        Assert.Equal(2, scene.Refs);
        e.SetCamera(camera);
        Assert.Equal(2, camera.RefCount);
        e.SetScene(null);
        e.SetCamera(null);
        Assert.Equal(1, scene.Refs);
        Assert.Equal(1, camera.RefCount);
    }

    /// <summary>006EFA70 asks its render object for the scene, which counts it.</summary>
    [Fact]
    public void AnEffectThatEndsWithItsObjectInASceneLeavesTheSceneItsCount()
    {
        var robj = new Robj();
        var e = new EnbRenderObjectEffect(null, 3, 0, 0, 0, robj);
        var scene = new Scene();
        robj.AddToScene(scene);
        int refs = scene.Refs;
        e.Destruct();
        Assert.Equal(refs, scene.Refs);
    }

    [Fact]
    public void ASceneChangeInStateOneLeavesTheOldSceneAndEntersTheNew()
    {
        var robj = new Robj();
        var e = new EnbRenderObjectEffect(null, 3, 0, 0, 0, robj);
        var a = new Scene();
        var b = new Scene();
        e.SetScene(a);
        e.Flags = (e.Flags & ~3u) | 1 | 0x8000;
        robj.AddToScene(a);
        a.Log.Clear();
        e.SetScene(b);
        Assert.Equal(["remove"], a.Log);
        Assert.Equal(["add"], b.Log);
        Assert.Same(b, robj.Scene);
        Assert.Equal(1, a.Refs);
        Assert.Equal(2, b.Refs);
    }

    [Fact]
    public void ActivateWithoutASceneThrowsAsRetailFaults()
    {
        var e = new EnbRenderObjectEffect(null, 3, 0, 0, 0, new Robj());
        var a = new Scene();
        e.SetScene(a);
        e.Flags = (e.Flags & ~3u) | 1;
        Assert.Throws<NullReferenceException>(() => e.SetScene(null));
        Assert.Equal(1, a.Refs);
    }

    [Fact]
    public void EffectTypeZeroReadsItsFlagsAndReleasesTheCreationReference()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        var ini = EnbIniTestDocs.Load("[EFFECT-5]\nBaseAssetID=12\nScaleToRadius=1\nSourceBased=0\nTargetCenterToPoint=Y\nUnaryNextLinkToRObj=T\n");
        var e = EnbRenderObjectEffect.CreateFromDefinition(ini, "EFFECT-5"u8, 5, 10, 0, 0, null, 1f, [0f, 0f, 0f]);
        Assert.NotNull(e);
        Assert.Equal(0x180u | 0x10000u | 0x40000u | 0x4000u, e!.Flags);
        Assert.Equal(1, e.RenderObject.RefCount);
        Assert.Equal(5u, e.Id);
        Assert.Equal(10u, e.StartTime);
    }
}
