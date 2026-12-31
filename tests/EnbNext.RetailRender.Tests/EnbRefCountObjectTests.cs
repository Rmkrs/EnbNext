namespace EnbNext.RetailRender.Tests;

/// <summary>Render objects and assets delete at 0 with their destructors (0093E990, 00958510, 009870B0, 009C5490,
/// 0098BDF0, 00460CB0) and the mesh copy 0093EA50 references the shared model.</summary>
public sealed class EnbRefCountObjectTests
{
    [Fact]
    public void ACopiedMeshSharesAReferencedModel()
    {
        var mesh = new EnbMeshClass { Model = new EnbMeshModelClass() };
        var model = mesh.Model!;
        var copy = new EnbMeshClass(mesh);
        Assert.Same(model, copy.Model);
        Assert.Equal(2, model.RefCount);
        mesh.ReleaseRef();
        Assert.True(mesh.Freed);
        Assert.Null(mesh.Model);
        Assert.False(model.Freed);
        copy.ReleaseRef();
        Assert.True(model.Freed);
    }

    [Fact]
    public void AModelReleasesItsMaterialInfoWhenItGoes()
    {
        int blocks = EnbMaterialBlocks.LiveOfThread;
        var model = new EnbMeshModelClass();
        var info = model.MaterialInfo;
        var texture = EnbMaterialInfoClassTests.Tex();
        info.AddTexture(texture);
        texture.ReleaseRef();
        model.ReleaseRef();
        Assert.True(model.Freed);
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        Assert.True(texture.Freed);
    }

    [Fact]
    public void AMorphAnimationReleasesItsPoseAnimations()
    {
        var pose = new EnbHRawAnimClass();
        pose.AddRef();
        var morph = new EnbHMorphAnimClass { ChannelCount = 1, PoseAnims = [pose] };
        morph.ReleaseRef();
        Assert.True(morph.Freed);
        Assert.Equal(1, pose.RefCount);
        Assert.Null(morph.PoseAnims);
    }

    [Fact]
    public void APivotMapIsReferenceCounted()
    {
        var map = new EnbNamedPivotMap().Map;
        Assert.Equal(1, map.RefCount);
        map.AddRef();
        map.ReleaseRef();
        Assert.Equal(1, map.RefCount);
        map.ReleaseRef();
    }

    [Fact]
    public void TheHashTableKeepsAnimationsAndMissingNames()
    {
        var table = new EnbHAnimHashTable(8);
        table.Add(new EnbMissingAnimName("a.b"));
        Assert.NotNull(table.Find("A.B"));
        Assert.Null(table.Find("c"));
    }
}
