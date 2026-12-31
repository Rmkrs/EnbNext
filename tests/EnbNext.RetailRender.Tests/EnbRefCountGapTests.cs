namespace EnbNext.RetailRender.Tests;

/// <summary>A render hook that records its calls (the delete is hook vt+0(1)).</summary>
internal sealed class EnbRecordingRenderHook(List<string> log) : IEnbRenderHook
{
    public bool PreRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) { log.Add("PreRender"); return true; }
    public void PostRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) => log.Add("PostRender");
    public void Delete() => log.Add("Delete");
}

/// <summary>Textures for material tests (TextureClass over a recording device, nothing loaded).</summary>
internal static class TestTextures
{
    public static EnbTextureClass Make(string name = "t.tga")
        => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, name, 0, 0, false);
}

[Collection("RetailRenderStatics")]
public sealed class EnbRefCountGapTests
{
    private static EnbTextureClass Texture(string name = "a.tga")
        => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, name, 0, 0, false);

    [Fact]
    public void TheWholePassSettersReferenceTheNewAndReleaseTheOld()
    {
        var d = new EnbMaterialDescription();
        var a = Texture("a.tga");
        var b = Texture("b.tga");
        var m = new EnbVertexMaterialClass();
        d.SetTexture(a, 1, 1);
        d.SetVertexMaterial(m, 2);
        Assert.Equal(2, a.RefCount);
        Assert.Equal(2, m.RefCount);
        d.SetTexture(b, 1, 1);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(2, b.RefCount);
        d.SetVertexMaterial(null, 2);
        Assert.Equal(1, m.RefCount);
        a.ReleaseRef();
        Assert.True(a.Freed);
    }

    [Fact]
    public void ResetReleasesEveryTextureMaterialAndBuffer()
    {
        var d = new EnbMaterialDescription();
        int blocks = EnbMaterialBlocks.LiveOfThread;
        d.Reset(2, 3, 1);
        var t = Texture();
        var m = new EnbVertexMaterialClass();
        d.SetTexture(t, 0, 0);
        d.SetPolygonTexture(1, t, 0, 1);
        d.SetVertexMaterial(m, 0);
        d.SetVertexVertexMaterial(2, m, 0);
        Assert.Equal(blocks + 2, EnbMaterialBlocks.LiveOfThread);
        Assert.Equal(3, t.RefCount);
        Assert.Equal(3, m.RefCount);
        d.Free();
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        Assert.Equal(1, t.RefCount);
        Assert.Equal(1, m.RefCount);
        Assert.True(d.PolygonTextures[1].IsNull);
        Assert.Null(d.VertexMaterials[0]);
    }

    [Fact]
    public void ThePerPolygonSetterReplacesWithAReference()
    {
        var d = new EnbMaterialDescription();
        d.Reset(2, 3, 1);
        var a = Texture("a.tga");
        var b = Texture("b.tga");
        d.SetPolygonTexture(0, a, 0, 0);
        d.SetPolygonTexture(0, b, 0, 0);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(2, b.RefCount);
        Assert.Equal(1, d.PolygonTextures[0]!.RefCount);
    }

    [Fact]
    public void TheAlternateReferencesWhatItSharesWithTheBase()
    {
        var b = new EnbMaterialDescription();
        b.Reset(2, 3, 1);
        var t = Texture();
        b.SetTexture(t, 0, 0);
        b.SetPolygonTexture(0, t, 0, 0);
        var o = new EnbMaterialDescription();
        var om = new EnbVertexMaterialClass();
        o.SetVertexMaterial(om, 1);
        var alt = new EnbMaterialDescription();
        alt.InitAlternate(b, o);
        Assert.True(b.PolygonTextures[0] == alt.PolygonTextures[0]);
        Assert.Equal(2, b.PolygonTextures[0]!.RefCount);
        Assert.Equal(4, t.RefCount);
        Assert.Equal(3, om.RefCount);
        b.Free();
        Assert.Equal(1, alt.PolygonTextures[0].RefCount);
        Assert.Equal(3, t.RefCount);
        alt.Free();
        o.Free();
        Assert.Equal(1, t.RefCount);
        Assert.Equal(1, om.RefCount);
    }

    [Fact]
    public void APolyTaskHoldsItsMeshUntilTheDrain()
    {
        var container = new EnbRigidContainer(0x112, false);
        var category = new CategoryView(container, null, null, 0, null, 0);
        var record = new RangeView(3, new EnbMeshModelClass(), category, 0, 0, false);
        var mesh = new EnbMeshClass();
        category.EnqueueTask(record, mesh);
        Assert.Equal(2, mesh.RefCount);
        for (var task = category.TaskHead; task is not null;)
        {
            var next = task.After();
            task.Mesh!.ReleaseRef();
            EnbPolyTaskPool.Return(task);
            task = next;
        }
        category.NoTasks();
        Assert.Equal(1, mesh.RefCount);
    }

    [Fact]
    public void TheLodOptimizerListReferencesItsObjects()
    {
        EnbPredictiveLodOptimizer.Clear();
        var mesh = new EnbMeshClass();
        EnbPredictiveLodOptimizer.Add(mesh);
        Assert.Equal(2, mesh.RefCount);
        EnbPredictiveLodOptimizer.Clear();
        Assert.Equal(1, mesh.RefCount);
        Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
    }

    [Fact]
    public void TheRenderObjectDestructorDeletesItsHookAndLeavesEveryList()
    {
        var log = new List<string>();
        var mesh = new EnbMeshClass { Hook = new EnbRecordingRenderHook(log) };
        var first = new EnbMultiListClass<EnbRenderObjClass>();
        var second = new EnbMultiListClass<EnbRenderObjClass>();
        var other = new EnbMeshClass();
        first.AddHead(mesh);
        first.AddTail(other);
        second.AddTail(mesh);
        mesh.ReleaseRef();
        Assert.True(mesh.Freed);
        Assert.Equal(["Delete"], log);
        Assert.Equal([other], first.Items());
        Assert.Empty(second.Items());
        Assert.False(EnbMultiListObject.IsListed(mesh));
        Assert.True(EnbMultiListObject.IsListed(other));
    }

    [Fact]
    public void TheMeshReleasesItsDecalManager()
    {
        var decal = new EnbMeshDecalTests.RecordingDecalMesh([]);
        var mesh = new EnbMeshClass { DecalMesh = decal };
        mesh.ReleaseRef();
        Assert.True(decal.Freed);
        Assert.Null(mesh.DecalMesh);
    }

    [Fact]
    public void TheWrapperCacheReferencesItsTextureAndMaterial()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var t = Texture();
        var m = new EnbVertexMaterialClass();
        wrapper.SetTexture(0, t);
        wrapper.SetMaterial(m);
        Assert.Equal(2, t.RefCount);
        Assert.Equal(2, m.RefCount);
        wrapper.SetTexture(0, null);
        wrapper.SetMaterial(null);
        Assert.Equal(1, t.RefCount);
        Assert.Equal(1, m.RefCount);
    }

    [Fact]
    public void TheTwoPassCollapseReferencesTheDetailTextures()
    {
        var model = new EnbMeshModelClass();
        var mi = model.DefaultMaterial;
        mi.Reset(model.PolygonCount, model.VertexCount, 2);
        mi.Shaders[0] = 0x4000 | 0x400;
        mi.Shaders[1] = 0x10000 | 0x8000 | 0x40;
        var detail = Texture();
        mi.SetTexture(detail, 1, 0);
        mi.SetVertexMaterial(new EnbVertexMaterialClass(), 0);
        model.CollapseTwoPassDetail();
        Assert.Same(detail, mi.Textures[0]);
        Assert.Equal(3, detail.RefCount);
    }
}
