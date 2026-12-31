using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

/// <summary>RefreshRenderObjectMaterialsRecursive 00939750.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRefreshMaterialsTests
{
    private sealed class Probe(bool timeVariant) : EnbTextureMapperClass(0)
    {
        public int Resets;
        public override EnbTextureMapperClass Clone() => new Probe(timeVariant);
        public override bool IsTimeVariant() => timeVariant;
        public override void Reset(uint now) => Resets++;
        public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => Matrix4x4.Identity;
    }

    private static (EnbMeshClass Mesh, EnbMeshModelClass Model, EnbVertexMaterialClass A, EnbVertexMaterialClass B) Mesh(Probe? a3, Probe? b0)
    {
        var model = new EnbMeshModelClass();
        var a = new EnbVertexMaterialClass();
        var b = new EnbVertexMaterialClass();
        a.Mappers[3] = a3;
        b.Mappers[0] = b0;
        model.MaterialInfo.VertexMaterials.Add(a);
        model.MaterialInfo.VertexMaterials.Add(b);
        return (new EnbMeshClass { Model = model }, model, a, b);
    }

    [Fact]
    public void ATimeVariantMapperResetsEverySetMapperAndReleasesTheInfo()
    {
        var still = new Probe(false);
        var moving = new Probe(true);
        var (mesh, model, a, b) = Mesh(still, moving);
        int infoRefs = model.MaterialInfo.RefCount;
        a.Dirty = false;
        b.Dirty = false;
        EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(mesh, false);
        Assert.Equal(1, still.Resets);
        Assert.Equal(1, moving.Resets);
        Assert.Equal(infoRefs, model.MaterialInfo.RefCount);
        Assert.False(a.Dirty);
        Assert.Same(model, mesh.Model);
    }

    [Fact]
    public void MakeLocalMarksEachVertexMaterialFirst()
    {
        var moving = new Probe(true);
        var (mesh, model, a, b) = Mesh(moving, null);
        uint next = EnbRenderObjectInstanceLocal.NextMaterialInstanceId;
        a.Dirty = false;
        b.Dirty = false;
        EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(mesh, true);
        Assert.True(a.Dirty);
        Assert.True(b.Dirty);
        Assert.Equal(next, a.Reserved64);
        Assert.Equal(next + 1, b.Reserved64);
        Assert.Equal(1, moving.Resets);
        Assert.Same(model, mesh.Model);
    }

    [Fact]
    public void NoTimeVariantMapperReleasesTheInfoAndResetsNothing()
    {
        var still = new Probe(false);
        var (mesh, model, _, _) = Mesh(still, null);
        int infoRefs = model.MaterialInfo.RefCount;
        EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(mesh, true);
        Assert.Equal(0, still.Resets);
        Assert.Equal(infoRefs, model.MaterialInfo.RefCount);
    }
}
