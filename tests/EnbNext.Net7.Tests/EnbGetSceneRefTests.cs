using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>RenderObjClass vt+0x3C 00941BF0 adds a reference to the scene it returns (INC [EAX+4]); its callers release it
/// where retail does: GameObject::Set_Render_Obj 006F33F0 at 006F3604, the dazzle visibility 0096EC80 at
/// 0096ECCD.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGetSceneRefTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class VisibilityScene : EnbRefCountClass, IEnbSceneClass
    {
        public int Queries;
        public int RefCountAtQuery;
        public void AddRenderObject(EnbRenderObjClass obj) { }
        public void RemoveRenderObject(EnbRenderObjClass obj) { }
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, Vector3 point)
        {
            Queries++;
            RefCountAtQuery = RefCount;
            return 0.25f;
        }
    }

    [Fact]
    public void GetSceneAddsAReference()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new EnbNullRenderObjClass("A");
        Assert.Null(obj.GetScene());
        obj.SetSceneField(scene);
        Assert.Same(scene, obj.GetScene());
        Assert.Equal(2, scene.RefCount);
        Assert.Same(scene, obj.GetScene());
        Assert.Equal(3, scene.RefCount);
    }

    [Fact]
    public void SetRenderObjReleasesTheOldScenesReference()
    {
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbClientGameObject.ReportFailIfTriggered = null;
        var scene = new EnbSimpleSceneClass();
        var obj = new EnbClientGameObject();
        var first = new EnbNullRenderObjClass("A");
        obj.SetRenderObj(first, 1, 1f);
        first.AddToScene(scene);
        Assert.Equal(1, scene.RefCount);
        obj.SetRenderObj(new EnbNullRenderObjClass("B"), 1, 1f);
        Assert.Equal(1, scene.RefCount);
        Assert.False(scene.Freed);

        Assert.Same(scene, obj.RenderObject!.Scene);
        obj.SetRenderObj(null, -1, 1f);
        Assert.Equal(1, scene.RefCount);
        Assert.False(scene.Freed);
    }

    [Fact]
    public void SetRenderObjFreesASceneItHeldTheLastReferenceTo()
    {
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbClientGameObject.ReportFailIfTriggered = null;
        var scene = new EnbSimpleSceneClass();
        var obj = new EnbClientGameObject();
        var first = new EnbNullRenderObjClass("A");
        obj.SetRenderObj(first, 1, 1f);
        first.AddToScene(scene);
        scene.RefCount = 0;
        obj.SetRenderObj(null, -1, 1f);
        Assert.Equal(0, scene.RefCount);
        Assert.True(scene.Freed);
    }

    [Fact]
    public void DazzleVisibilityReleasesTheSceneItUsed()
    {
        var scene = new VisibilityScene();
        var dazzle = new EnbDazzleRenderObjClass(0);
        dazzle.SetSceneField(scene);
        var ri86_80 = new EnbRenderInfoClass(new EnbCameraClass());
        float v = EnbDazzleVisibilityClass.Default.ComputeDazzleVisibility(ref ri86_80, dazzle, Vector3.Zero);
        Assert.Equal(0.25f, v);
        Assert.Equal(2, scene.RefCountAtQuery);
        Assert.Equal(1, scene.RefCount);
    }

    [Fact]
    public void DazzleVisibilityReleasesAContainersScene()
    {
        var scene = new VisibilityScene();
        var container = new EnbNullRenderObjClass("C");
        container.SetSceneField(scene);
        var dazzle = new EnbDazzleRenderObjClass(0);
        dazzle.SetContainer(container);
        var ri100_80 = new EnbRenderInfoClass(new EnbCameraClass());
        float v = EnbDazzleVisibilityClass.Default.ComputeDazzleVisibility(ref ri100_80, dazzle, Vector3.Zero);
        Assert.Equal(0.25f, v);
        Assert.Equal(1, scene.Queries);
        Assert.Equal(1, scene.RefCount);
        var ri104_87 = new EnbRenderInfoClass(new EnbCameraClass());
        Assert.Equal(1f, EnbDazzleVisibilityClass.Default.ComputeDazzleVisibility(ref ri104_87, new EnbDazzleRenderObjClass(0), Vector3.Zero));
    }
}
