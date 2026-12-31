namespace EnbNext.RetailRender.Tests;

/// <summary>Retail's inline release (0045CC10 at 0) on textures, mappers, vertex materials, material passes and
/// material info, and the reference counts along the mesh load (00951D50, 009BD480, 009BD7C0).</summary>
public sealed class EnbRefCountReleaseTests
{
    private static EnbTextureClass Tex(string name = "t.tga") => EnbMaterialInfoClassTests.Tex(name);

    [Fact]
    public void ReleaseDeletesOnlyAtZero()
    {
        var vm = new EnbVertexMaterialClass();
        vm.AddRef();
        vm.ReleaseRef();
        Assert.Equal(1, vm.RefCount);
        Assert.False(vm.Freed);
        vm.ReleaseRef();
        Assert.Equal(0, vm.RefCount);
        Assert.True(vm.Freed);
    }

    [Fact]
    public void ATextureDestructorLetsItsTasksGoAndDropsTheSurface()
    {
        var texture = Tex();
        texture.Surface = new RecordingDX8Device.Texture();
        var task = new EnbTextureLoadTask();
        task.Setup(texture, 2, false);
        Assert.Equal(2, texture.RefCount);
        Assert.Same(task, texture.BackgroundTask);
        texture.ReleaseRef();
        Assert.False(texture.Freed);
        texture.ReleaseRef();
        Assert.True(texture.Freed);
        Assert.Null(texture.Surface);
        Assert.Null(texture.BackgroundTask);
        Assert.Null(task.Texture);
        Assert.Equal(-1, texture.RefCount);
    }

    [Fact]
    public void ATaskTakesAndReleasesItsTextureReference()
    {
        var texture = Tex();
        var task = new EnbTextureLoadTask();
        task.Setup(texture, 1, false);
        Assert.Equal(2, texture.RefCount);
        Assert.Same(task, texture.LockedSurfaceTask);
        task.Release();
        Assert.Equal(1, texture.RefCount);
        Assert.Null(texture.LockedSurfaceTask);
        Assert.Null(task.Texture);
    }

    [Fact]
    public void AVertexMaterialDestructorReleasesItsMappers()
    {
        var vm = new EnbVertexMaterialClass();
        var kept = new EnbEnvironmentMapperClass(0);
        var owned = new EnbEnvironmentMapperClass(1);
        kept.AddRef();
        vm.Mappers[0] = kept;
        vm.Mappers[3] = owned;
        vm.ReleaseRef();
        Assert.True(vm.Freed);
        for (int i = 0; i < 8; i++) Assert.Null(vm.Mappers[i]);
        Assert.Throws<NullReferenceException>(() => { _ = vm.Material; });      // its block is gone with it
        Assert.Equal(1, kept.RefCount);
        Assert.False(kept.Freed);
        Assert.True(owned.Freed);
    }

    [Fact]
    public void AMaterialPassDestructorReleasesTexturesThenMaterial()
    {
        var pass = new EnbMaterialPassClass();
        var texture = Tex();
        var vm = new EnbVertexMaterialClass();
        pass.SetTexture(texture, 2);
        pass.SetMaterial(vm);
        texture.ReleaseRef();
        vm.ReleaseRef();
        Assert.Equal((1, 1), (texture.RefCount, vm.RefCount));
        pass.ReleaseRef();
        Assert.True(pass.Freed);
        Assert.True(texture.Freed);
        Assert.True(vm.Freed);
        Assert.Null(pass.Textures[2]);
        Assert.Null(pass.Material);
    }

    [Fact]
    public void SettingAPassTextureReleasesTheOldOne()
    {
        var pass = new EnbMaterialPassClass();
        var a = Tex("a.tga");
        var b = Tex("b.tga");
        pass.SetTexture(a, 0);
        a.ReleaseRef();
        pass.SetTexture(b, 0);
        Assert.True(a.Freed);
        Assert.Equal(2, b.RefCount);
    }

    [Fact]
    public void MaterialInfoReleasesItsEntriesWhenItGoes()
    {
        int blocks = EnbMaterialBlocks.LiveOfThread;
        var info = new EnbMaterialInfoClass();
        var texture = Tex();
        var vm = new EnbVertexMaterialClass();
        info.AddTexture(texture);
        vm.AddRef();
        info.VertexMaterials.Add(vm);
        texture.ReleaseRef();
        vm.ReleaseRef();
        info.ReleaseRef();
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        Assert.True(texture.Freed);
        Assert.True(vm.Freed);
    }

    [Fact]
    public void AfterTheLoadTheMaterialInfoHoldsTheOnlyReferences()
    {
        var model = new EnbMeshModelClass();
        model.DefaultMaterial.Reset(1, 3, 1);
        var context = new EnbMeshLoadContext();
        var texture = Tex();
        var vm = new EnbVertexMaterialClass();
        context.Textures.Add(texture);
        context.VertexMaterials.Add(vm);
        model.InstallMaterials(ref context);
        Assert.Equal((2, 2), (texture.RefCount, vm.RefCount));
        context.Destroy();
        Assert.Equal((1, 1), (texture.RefCount, vm.RefCount));
        Assert.False(texture.Freed || vm.Freed);
        model.ResetGeometry(1, 3, 1);
        Assert.True(texture.Freed);
        Assert.True(vm.Freed);
    }

    [Fact]
    public void AMaterialRecordReferencesNewEntriesOnly()
    {
        var context = new EnbMeshLoadContext();
        var texture = Tex("a.tga");
        var same = Tex("A.TGA");
        var vm = new EnbVertexMaterialClass();
        context.AddMaterialRecord(0x8441B, vm, texture);
        context.AddMaterialRecord(0x8441B, vm, same);
        Assert.Equal(2, vm.RefCount);
        Assert.Equal(2, texture.RefCount);
        Assert.Equal(1, same.RefCount);
        Assert.Single(context.Textures.Items());
        Assert.Single(context.VertexMaterials.Items());
    }

    [Fact]
    public void TheEffectPassMapperIsReferencedAndTheOldReleased()
    {
        var pass = new EnbMaterialPassClass();
        pass.SetMaterial(new EnbVertexMaterialClass());
        var state = (EnbRenderStateEffectPass)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbRenderStateEffectPass));
        state.Pass = pass;
        var first = new EnbEnvironmentMapperClass(0);
        state.SetMapper(first);
        first.ReleaseRef();
        Assert.Equal(1, first.RefCount);
        var second = new EnbEnvironmentMapperClass(0);
        state.SetMapper(second);
        Assert.True(first.Freed);
        Assert.Equal(2, second.RefCount);
        Assert.Same(second, pass.Material!.Mappers[0]);
    }
}
