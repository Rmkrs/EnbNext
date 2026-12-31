namespace EnbNext.RetailRender.Tests;

/// <summary>Buffers, the static sort list, SimpleSceneClass and cullables delete at 0 (0045CC10 / 0097CF70) with their
/// destructors 0094F3E0 / 0094F240, 009513C0 / 00951510, 0097CF70, 00965A90 and 00401AA5.</summary>
public sealed class EnbRefCountBufferTests
{
    [Fact]
    public void ASortingVertexBufferFreesItsVerticesAtZero()
    {
        var vb = EnbVertexBufferClass.CreateSorting(4);
        vb.AddRef();
        vb.ReleaseRef();
        Assert.NotNull(vb.SystemVertices);
        vb.ReleaseRef();
        Assert.True(vb.Freed);
        Assert.Null(vb.SystemVertices);
    }

    [Fact]
    public void ASortingIndexBufferFreesItsIndicesAtZero()
    {
        var ib = EnbIndexBufferClass.CreateSorting(6);
        ib.ReleaseRef();
        Assert.True(ib.Freed);
        Assert.Null(ib.SystemIndices);
    }

    [Fact]
    public void TheStaticSortListReleasesEveryBucketWhenItGoes()
    {
        var list = new EnbStaticSortList();
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        list.Add(a, 1);
        list.Add(b, 32);
        a.ReleaseRef();
        Assert.Equal((1, 2), (a.RefCount, b.RefCount));
        list.ScalarDeletingDestructor(1);
        Assert.True(list.Freed);
        Assert.True(a.Freed);
        Assert.Equal(1, b.RefCount);
        Assert.All(list.Buckets, bucket => Assert.Null(bucket.PopFirst()));
    }

    [Fact]
    public void ASceneReleasesItsListsWhenItGoes()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        var light = new EnbLightClass(0);
        scene.AddRenderObject(obj);
        scene.Register(light, 1);
        obj.ReleaseRef();
        light.ReleaseRef();
        Assert.Equal((1, 1), (obj.RefCount, light.RefCount));
        scene.ReleaseRef();
        Assert.True(scene.Freed);
        Assert.True(obj.Freed);
        Assert.True(light.Freed);
    }

    [Fact]
    public void RemovingTheLastHolderDeletesTheObject()
    {
        var scene = new EnbSimpleSceneClass();
        var obj = new TestRenderObjClass();
        scene.AddRenderObject(obj);
        obj.ReleaseRef();
        scene.RemoveRenderObject(obj);
        Assert.True(obj.Freed);
        Assert.False(scene.Freed);
    }

    [Fact]
    public void ACullableIsRefCounted()
    {
        var cullable = new EnbRenderObjCullable(new TestRenderObjClass());
        Assert.Equal(1, cullable.RefCount);
        cullable.ReleaseRef();
        Assert.True(cullable.Freed);
    }
}
