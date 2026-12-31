using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

/// <summary>ProxyRObj (vtable 00AE9D88): 0047FA70, 0047FF70, 0047FCD0, 0047FDE0, Render 004800A0, 00480A40 and the
/// forwarding slots.</summary>
public sealed class EnbProxyRenderObjTests
{
    private sealed class Model(string name) : EnbRenderObjClass
    {
        public readonly List<EnbMatrix3D> Renders = [];
        public readonly List<Model> Subs = [];
        public int Validations;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(name);
        public override string? GetName() => name;
        public override void ValidateTransform()
        {
            Validations++;
            base.ValidateTransform();
        }
        public override void Render(ref EnbRenderInfoClass rinfo) => Renders.Add(Transform);
        public override int GetNumSubObjects() => Subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            Subs[index].AddRef();
            return Subs[index];
        }
        public override float GetCost() => 7f;
        public override int GetLodCount() => 3;
    }

    private static EnbMatrix3D At(float x, float y, float z)
    {
        var m = EnbMatrix3D.Identity;
        m.M14 = x;
        m.M24 = y;
        m.M34 = z;
        return m;
    }

    [Fact]
    public void WithoutAWrappedObjectItAnswersTheDefaults()
    {
        var proxy = new EnbProxyRenderObj(false);
        Assert.Equal(0x10002, proxy.GetClassId());
        Assert.Equal("Proxy", proxy.GetName());
        Assert.Equal(1, proxy.RefCount);
        Assert.Equal(EnbMatrix3D.Identity, proxy.WrappedTransform);
        var sphere = new EnbSphereClass { Center = new Vector3(5f), Radius = 9f };
        proxy.GetObjectSphere(ref sphere);
        Assert.Equal(Vector3.Zero, sphere.Center);
        Assert.Equal(1.0f, sphere.Radius);
        Assert.Equal(1e-6f, proxy.GetCost());
        Assert.Equal(float.MaxValue, proxy.GetValue());
        Assert.Equal(-1.0f, proxy.GetPostIncrementValue());
        Assert.Equal(1, proxy.GetLodCount());
        Assert.Equal(0, proxy.GetNumSubObjects());
        Assert.Null(proxy.GetSubObject(0));
        Assert.False(proxy.IsTranslucent());
        proxy.SetStaticSortLevel(0x1FF);
        Assert.Equal(-1, proxy.GetStaticSortLevel());
    }

    [Fact]
    public void SetWrappedHoldsOneReference()
    {
        var proxy = new EnbProxyRenderObj(false);
        var a = new Model("a");
        var b = new Model("b");
        Assert.True(proxy.SetWrapped(a));
        Assert.Equal(2, a.RefCount);
        Assert.False(proxy.SetWrapped(a));
        Assert.Equal(2, a.RefCount);
        Assert.True(proxy.SetWrapped(b));
        Assert.Equal(1, a.RefCount);
        Assert.Equal(2, b.RefCount);
        Assert.Equal("Proxy of b", proxy.GetName());
        Assert.Equal(7f, proxy.GetCost());
        Assert.Equal(3, proxy.GetLodCount());
        Assert.True(proxy.SetWrapped(null));
        Assert.Null(proxy.Wrapped);
        Assert.Equal(1, b.RefCount);
    }

    [Fact]
    public void RenderPlacesTheWrappedObjectAtTheProxy()
    {
        var proxy = new EnbProxyRenderObj(false);
        var model = new Model("m");
        model.SetTransform(At(1f, 2f, 3f));
        proxy.SetWrapped(model);
        proxy.SetTransform(At(4f, 5f, 6f));
        var rinfo = default(EnbRenderInfoClass);
        proxy.Render(ref rinfo);
        Assert.Equal(At(1f, 2f, 3f), proxy.WrappedTransform);
        Assert.Equal([At(4f, 5f, 6f)], model.Renders);
        Assert.Equal(At(4f, 5f, 6f), model.Transform);
        Assert.True(model.Validations >= 1);
    }

    [Fact]
    public void AHiddenProxyOrNoWrappedObjectRendersNothing()
    {
        var rinfo = default(EnbRenderInfoClass);
        new EnbProxyRenderObj(true).Render(ref rinfo);
        var proxy = new EnbProxyRenderObj(false);
        var model = new Model("m");
        proxy.SetWrapped(model);
        proxy.SetHidden(true);
        proxy.Render(ref rinfo);
        Assert.Empty(model.Renders);
    }

    [Fact]
    public void TheSubObjectWalkRendersNoMeshItselfAndReleasesEachSubObject()
    {
        var proxy = new EnbProxyRenderObj(true);
        var model = new Model("m");
        var child = new Model("c");
        var grandchild = new Model("g");
        child.Subs.Add(grandchild);
        model.Subs.Add(child);
        proxy.SetWrapped(model);
        var rinfo = default(EnbRenderInfoClass);
        proxy.Render(ref rinfo);
        Assert.Single(model.Renders);
        Assert.Empty(child.Renders);
        Assert.Empty(grandchild.Renders);
        Assert.Equal(1, child.RefCount);
        Assert.Equal(1, grandchild.RefCount);
    }

    [Fact]
    public void CloneCopiesTheFieldsAndReferencesTheWrappedObject()
    {
        var proxy = new EnbProxyRenderObj(true);
        var model = new Model("m");
        proxy.SetWrapped(model);
        proxy.SetStaticSortLevel(3);
        var copy = (EnbProxyRenderObj)proxy.Clone();
        Assert.Same(model, copy.Wrapped);
        Assert.Equal(3, model.RefCount);
        Assert.True(copy.RenderSubObjects);
        Assert.Equal(3, copy.GetStaticSortLevel());
        Assert.Equal(1, copy.RefCount);
    }

    [Fact]
    public void TheLastReleaseReleasesTheWrappedObject()
    {
        var proxy = new EnbProxyRenderObj(false);
        var model = new Model("m");
        proxy.SetWrapped(model);
        proxy.ReleaseRef();
        Assert.True(proxy.Freed);
        Assert.Null(proxy.Wrapped);
        Assert.Equal(1, model.RefCount);
    }
}
