using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>GameObject::Set_Render_Obj 006F33F0, vt+0x34 006F3BA0, vt+0x38 006F39F0 and the render hook
/// 00B007A4.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbClientGameObjectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class Controller : IEnbGameObjectAttachmentController
    {
        public void Update() { }
        public readonly List<(int, EnbRenderObjClass?, int)> Calls = [];
        public void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject) => Calls.Add((baseId, renderObject, renderObject?.RefCount ?? 0));
        public void DestroyChildren() { }
        public void Release() { }
        public EnbMatrix3D GetChainTransform(EnbBoneChainView chain) => EnbMatrix3D.Identity;
    }

    private sealed class Slot : IEnbGameObjectEffectSlot
    {
        public readonly List<(EnbRenderObjClass?, int)> Calls = [];
        public void Attach(EnbRenderObjClass? renderObject, int index) => Calls.Add((renderObject, index));
        public bool IsActive() => false;
        public void Activate(int value) { }
        public void SetEnding(int value) { }
        public void Deactivate() { }
        public void ReleaseRef() { }
    }

    private static void UseIni(string text)
    {
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse(text);
        EnbClientGameObject.ReportFailIfTriggered = null;
    }

    [Fact]
    public void SetRenderObjMovesTheSceneAndSetsTheRadius()
    {
        UseIni("[BASE-12]\nRadius=10\nRadiusAdjust=2\n");
        var scene = new EnbSimpleSceneClass();
        var obj = new EnbClientGameObject();
        var slot = new Slot();
        obj.EffectSlots[1] = slot;
        var first = new EnbNullRenderObjClass("A");
        obj.SetRenderObj(first, 12, 0.5f);
        Assert.Equal(2, first.RefCount);
        Assert.IsType<EnbGameObjectRenderHook>(first.Hook);
        Assert.Equal(6f, obj.Radius);
        Assert.Equal(2f, obj.RadiusAdjust);
        first.AddToScene(scene);
        var second = new EnbNullRenderObjClass("B");
        obj.SetRenderObj(second, 12, 1f);
        Assert.Equal(1, first.RefCount);
        Assert.Same(scene, second.GetScene());
        Assert.Same(second, obj.RenderObject);
        Assert.Equal(12f, obj.Radius);
        Assert.Equal([(first, -1), (null, -1), (second, -1)], slot.Calls);
    }

    [Fact]
    public void NullRenderObjectZeroesTheRadiusAndTellsTheController()
    {
        UseIni("");
        var controller = new Controller();
        var obj = new EnbClientGameObject { AttachmentController = controller, Radius = 5f };
        var r = new EnbNullRenderObjClass("A");
        obj.SetRenderObj(r, 3, 1f);
        obj.SetRenderObj(null, -1, 2f);
        Assert.Equal(0f, obj.Radius);
        Assert.Equal(2f, obj.Scale);
        Assert.Equal(-1, obj.BaseId);
        Assert.Equal([(3, (EnbRenderObjClass?)r, 2), (-1, null, 0)], controller.Calls);
    }

    [Fact]
    public void NonPositiveScaleAndNegativeRadiusAreReported()
    {
        UseIni("[BASE-7]\nRadius=-4\n");
        var reports = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (_, _, line) => reports.Add(line);
        var obj = new EnbClientGameObject();
        obj.SetRenderObj(new EnbNullRenderObjClass("A"), 7, 0f);
        Assert.Equal([0x14B, 0x150], reports);
        Assert.Equal(1f, obj.Scale);
        Assert.Equal(0f, obj.Radius);
        EnbClientGameObject.ReportFailIfTriggered = null;
    }

    [Fact]
    public void TheHookRendersWithAnEmptyList()
    {
        var hook = new EnbGameObjectRenderHook();
        var r = new EnbNullRenderObjClass("A");
        var ri96_39 = default(EnbRenderInfoClass);
        Assert.True(hook.PreRender(r, ref ri96_39!));
        var ri97_28 = default(EnbRenderInfoClass);
        hook.PostRender(r, ref ri97_28!);
    }
}
