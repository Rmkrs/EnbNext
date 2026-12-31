using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshModelInstallMaterialsTests
{
    private static EnbMeshModelClass Model()
    {
        var model = new EnbMeshModelClass();
        model.DefaultMaterial.Reset(1, 3, 1);
        return model;
    }

    [Fact]
    public void AnEmptyContextBakesTheDefaultAndCopiesTheVectors()
    {
        var model = Model();
        var context = new EnbMeshLoadContext();
        EnbTextureClass t1 = EnbMaterialInfoClassTests.Tex("a.tga"), t2 = EnbMaterialInfoClassTests.Tex("b.tga");
        foreach (var t in new[] { t1, t2 }) context.Textures.Add(t);
        EnbVertexMaterialClass v1 = new(), v2 = new(), v3 = new();
        foreach (var v in new[] { v1, v2, v3 }) context.VertexMaterials.Add(v);
        model.InstallMaterials(ref context);
        Assert.True(model.AlternateMaterial.IsNull);
        Assert.True(model.DefaultMaterial == model.CurrentMaterial);
        Assert.True(model.DefaultMaterial.VertexMaterials[0]!.Lighting);
        Assert.Equal([t1, t2], model.MaterialInfo.Textures.ToArray());
        Assert.Equal([v1, v2, v3], model.MaterialInfo.VertexMaterials.ToArray());
        Assert.Equal((2, 2), (t1.RefCount, t2.RefCount));
        Assert.Equal((2, 2, 2), (v1.RefCount, v2.RefCount, v3.RefCount));
    }

    [Fact]
    public void Bits2000TurnsLightingOff()
    {
        var model = Model();
        model.Bits |= (EnbMeshModelBits)0x2000;
        var context = new EnbMeshLoadContext();
        model.InstallMaterials(ref context);
        Assert.False(model.DefaultMaterial.VertexMaterials[0]!.Lighting);
    }

    [Fact]
    public void AContextVertexMaterialMakesABakedAlternate()
    {
        var model = Model();
        var context = new EnbMeshLoadContext();
        var vm = new EnbVertexMaterialClass();
        context.Material.VertexMaterials.Store(0, vm);
        model.InstallMaterials(ref context);
        Assert.False(model.AlternateMaterial.IsNull);
        Assert.True(model.DefaultMaterial == model.CurrentMaterial);
        Assert.Same(vm, model.AlternateMaterial!.VertexMaterials[0]);
        Assert.True(vm.Lighting);
        Assert.Equal(3, model.AlternateMaterial.VertexCount);
    }
}
