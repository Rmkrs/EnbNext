namespace EnbNext.RetailRender.Tests;

// PostLoad reads the statics ShaderSortLevels and AssetManagerCollapse, which these tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshModelPostLoadTests
{
    [Fact]
    public void Bit100ClearsTheShaderBitBelowThePassCount()
    {
        var model = new EnbMeshModelClass { Bits = (EnbMeshModelBits)0x100 };
        model.DefaultMaterial.PassCount = 1;
        model.DefaultMaterial.Shaders[0] = 0x80010;
        model.DefaultMaterial.Shaders[1] = 0x80010;
        model.DefaultMaterial.PolygonShaders[0] = [0x80000, 0x80020];
        model.AlternateMaterial = new EnbMaterialDescription { PassCount = 2 };
        model.AlternateMaterial.Shaders[1] = 0x80001;
        model.AlternateMaterial.PolygonShaders[1] = [0x80002];
        model.PostLoad();
        Assert.Equal(0x10u, model.DefaultMaterial.Shaders[0]);
        Assert.Equal(0x80010u, model.DefaultMaterial.Shaders[1]);
        Assert.Equal(new uint[] { 0, 0x20 }, model.DefaultMaterial.PolygonShaders[0].ToArray());
        Assert.Equal(1u, model.AlternateMaterial.Shaders[1]);
        Assert.Equal(new uint[] { 2 }, model.AlternateMaterial.PolygonShaders[1].ToArray());
    }

    private static byte SortLevelFor(bool enabled, byte start, params uint[] passShaders)
    {
        bool saved = EnbMeshModelClass.ShaderSortLevels;
        EnbMeshModelClass.ShaderSortLevels = enabled;
        try
        {
            var model = new EnbMeshModelClass { Bits = EnbMeshModelBits.Sort, SortLevel = start };
            model.CurrentMaterial.PassCount = passShaders.Length;
            for (int p = 0; p < passShaders.Length; p++) model.CurrentMaterial.Shaders[p] = passShaders[p];
            model.PostLoad();
            return model.SortLevel;
        }
        finally { EnbMeshModelClass.ShaderSortLevels = saved; }
    }

    [Fact]
    public void SortLevelsFromTheShaders()
    {
        Assert.Equal(0, SortLevelFor(true, 0, 0));
        Assert.Equal(10, SortLevelFor(true, 0, 0x4020));
        Assert.Equal(15, SortLevelFor(true, 0, 0x4060));
        Assert.Equal(20, SortLevelFor(true, 0, 0x20));
        Assert.Equal(20, SortLevelFor(true, 0, 0x40000));
        Assert.Equal(0, SortLevelFor(true, 0, 0x40000, 0));
        Assert.Equal(20, SortLevelFor(true, 0, 0x4020, 0x4060));
    }

    [Fact]
    public void DisabledOrAlreadySetLeavesTheSortLevel()
    {
        Assert.Equal(0, SortLevelFor(false, 0, 0x4020));
        Assert.Equal(7, SortLevelFor(true, 7, 0x4020));
    }

    private static EnbMeshModelClass TwoPass(uint s0, uint s1)
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(2, 3, 2);
        model.DefaultMaterial.Shaders[0] = s0;
        model.DefaultMaterial.Shaders[1] = s1;
        return model;
    }

    [Fact]
    public void TwoPassCollapseCaseA()
    {
        var model = TwoPass(0x4000 | 0x400 | 0x200, 0x10000 | 0x8000 | 0x40 | 0x100);
        var baseTexture = TestTextures.Make();
        var detail = TestTextures.Make();
        EnbRefPointerArray<EnbTextureClass> detailPerPolygon = [TestTextures.Make(), TestTextures.Make()];
        var pass0 = new EnbVertexMaterialClass();
        var pass1 = new EnbVertexMaterialClass();
        pass1.SetUVSource(0, 1);
        pass0.SetUVSource(0, 5);
        var mi = model.DefaultMaterial;
        mi.Textures.Store(0, baseTexture);
        mi.Textures.Store(2, detail);
        mi.PolygonTextures[2] = detailPerPolygon;
        mi.VertexMaterials.Store(0, pass0);
        mi.VertexMaterials.Store(1, pass1);
        model.CollapseTwoPassDetail();
        Assert.Equal(0x10000u | 0x4000 | 0x400 | 0x100, mi.Shaders[0]);
        Assert.Equal(0x10000u | 0x8000 | 0x20 | 0x200, mi.Shaders[1]);
        Assert.Same(detail, mi.Textures[0]);
        Assert.Same(detail, mi.Textures[2]);
        Assert.Equal(detailPerPolygon.ToArray(), mi.PolygonTextures[0].ToArray());
        Assert.True(detailPerPolygon != mi.PolygonTextures[0]);
        // No pass-1 per-vertex materials: retail discards pass 1's UV source and writes 0.
        Assert.Equal(0, pass0.UVSources[0]);
    }

    [Fact]
    public void TwoPassCollapseCaseASetsPerVertexUVSources()
    {
        var model = TwoPass(0x4000 | 0x400, 0x10000 | 0x8000 | 0x40);
        var source = new EnbVertexMaterialClass();
        source.SetUVSource(0, 1);
        EnbRefPointerArray<EnbVertexMaterialClass> pass0 = [new EnbVertexMaterialClass(), new EnbVertexMaterialClass(), new EnbVertexMaterialClass()];
        model.DefaultMaterial.PolygonVertexMaterials[1] = [source];
        model.DefaultMaterial.PolygonVertexMaterials[0] = pass0;
        model.CollapseTwoPassDetail();
        Assert.All(pass0.Items(), m => Assert.Equal(1, m!.UVSources[0]));
    }

    [Fact]
    public void TwoPassCollapseCaseBSwapsTheFogBits()
    {
        var model = TwoPass(0x4000 | 0x100, 0x4000 | 0x80 | 0x200);
        model.CollapseTwoPassDetail();
        Assert.Equal(0x4000u | 0x200, model.DefaultMaterial.Shaders[0]);
        Assert.Equal(0x4000u | 0x80 | 0x100, model.DefaultMaterial.Shaders[1]);
    }

    [Fact]
    public void OtherwiseEachShaderGetsItsFogBits()
    {
        var model = TwoPass(0x40, 0x4020);
        model.DefaultMaterial.PassCount = 1;
        model.CollapseTwoPassDetail();
        Assert.Equal(0x340u, model.DefaultMaterial.Shaders[0]);
        Assert.Equal(0x4020u, model.DefaultMaterial.Shaders[1]);
        var perPolygon = TwoPass(0, 0);
        perPolygon.DefaultMaterial.PolygonShaders[0] = [0x4020, 0x80A0, 0xC080, 0x4000];
        perPolygon.CollapseTwoPassDetail();
        Assert.Equal(new uint[] { 0x4220, 0x81A0, 0xC180, 0x4100 }, perPolygon.DefaultMaterial.PolygonShaders[0].ToArray());
    }

    [Fact]
    public void PriGradientFixRaisesGradientOne()
    {
        var model = TwoPass(0x400, 0x800);
        model.DefaultMaterial.PolygonShaders[1] = [0x400, 0x0];
        model.ApplyPriGradientFix();
        Assert.Equal(0x1400u, model.DefaultMaterial.Shaders[0]);
        Assert.Equal(0x800u, model.DefaultMaterial.Shaders[1]);
        Assert.Equal(new uint[] { 0x1400, 0 }, model.DefaultMaterial.PolygonShaders[1].ToArray());
    }

    [Fact]
    public void PerPolygonShadersDecideThePassZeroMask()
    {
        bool saved = EnbMeshModelClass.ShaderSortLevels;
        EnbMeshModelClass.ShaderSortLevels = true;
        try
        {
            var model = new EnbMeshModelClass { Bits = EnbMeshModelBits.Sort };
            model.CurrentMaterial.Shaders[0] = 0x4020;
            model.CurrentMaterial.PolygonShaders[0] = [0, 0];
            model.PostLoad();
            Assert.Equal(0, model.SortLevel);
        }
        finally { EnbMeshModelClass.ShaderSortLevels = saved; }
    }

    [Fact]
    public void DefaultPostLoadCollapsesCaseA()
    {
        Assert.True(EnbMeshModelClass.AssetManagerCollapse);
        var loaded = TwoPass(0x4000 | 0x400, 0x10000 | 0x8000 | 0x40);
        loaded.DefaultMaterial.VertexMaterials.Store(0, new EnbVertexMaterialClass());
        var direct = TwoPass(0x4000 | 0x400, 0x10000 | 0x8000 | 0x40);
        direct.DefaultMaterial.VertexMaterials.Store(0, new EnbVertexMaterialClass());
        loaded.PostLoad();
        direct.CollapseTwoPassDetail();
        Assert.Equal(direct.DefaultMaterial.Shaders, loaded.DefaultMaterial.Shaders);
        Assert.Equal(0x10000u | 0x4000 | 0x400 | 0x100, loaded.DefaultMaterial.Shaders[0]);
    }

    [Fact]
    public void CollapseOffKeepsTwoPasses()
    {
        var model = TwoPass(0x4000 | 0x400, 0x10000 | 0x8000 | 0x40);
        EnbMeshModelClass.AssetManagerCollapse = false;
        try { model.PostLoad(); }
        finally { EnbMeshModelClass.AssetManagerCollapse = true; }
        Assert.Equal(new uint[] { 0x4000 | 0x400, 0x10000 | 0x8000 | 0x40, 0, 0 }, model.DefaultMaterial.Shaders);
    }
}
