using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbTexProjectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbTexProjectTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    [Fact]
    public void Constructor_0093CEE0_SetsFieldsPassAndMultiplicativeMaterial()
    {
        var tp = new EnbTexProjectClass();
        Assert.Equal(0x70u, tp.Flags);
        Assert.Equal(1f, tp.Intensity);
        Assert.Equal(1f, tp.DesiredIntensity);
        Assert.Equal(90f, tp.HFov);
        Assert.Equal(90f, tp.VFov);
        Assert.Equal((-10f, 10f, -10f, 10f), (tp.XMin, tp.XMax, tp.YMin, tp.YMax));
        Assert.Equal((1f, 1000f), (tp.ZNear, tp.ZFar));
        Assert.Equal(Vector3.One, tp.WorldBox.Extent);
        var pass = tp.MaterialPass!;
        Assert.Same(tp.ProjectionBox, pass.Projector);
        var material = pass.Material!;
        Assert.Same(tp.Mapper, material.Mappers[0]);
        Assert.Equal(2, tp.Mapper!.RefCount);
        Assert.Equal(1, material.RefCount);
        Assert.Null(material.Mappers[1]);
        Assert.Null(pass.Textures[1]);
        Assert.True(material.Lighting);
        Assert.Equal(1f, material.GetOpacity());
        Assert.Equal(Vector3.Zero, material.GetEmissive());
        Assert.Equal(0u, tp.Flags & 2);
        Assert.Equal(EnbMeshModelClass.FogShader(EnbTexProjectClass.MultiplicativeShader), pass.Shader);
    }

    [Fact]
    public void Setters_0093D1B0_0093D230_0093D120()
    {
        var tp = new EnbTexProjectClass();
        tp.SetIntensity(0.5f, false);
        Assert.Equal((0.5f, 1f), (tp.Intensity, tp.DesiredIntensity));
        tp.SetIntensity(0.25f, true);
        Assert.Equal((0.25f, 0.25f), (tp.Intensity, tp.DesiredIntensity));
        tp.SetPerspective(false);
        Assert.Equal(0x60u, tp.Flags);
        tp.SetPerspective(true);
        tp.SetTextureSize(0x80);
        Assert.Equal(0x08000070u, tp.Flags);
    }

    [Fact]
    public void Additive_0093D4D0_UsesTheStageOneMapperOfTypeThree()
    {
        var tp = new EnbTexProjectClass();
        tp.ConfigureAdditive();
        Assert.Equal(2u, tp.Flags & 2);
        var material = tp.MaterialPass!.Material!;
        Assert.Same(tp.GradientMapper, material.Mappers[1]);
        Assert.Equal(3, tp.GradientMapper!.Type);
        Assert.Equal(1u, tp.GradientMapper.Stage);
        Assert.Equal(Vector3.One, material.GetEmissive());
        Assert.Equal(0x200000u, EnbTexProjectClass.AdditiveShader & 0xF00000);
        tp.SetGradient(false);
        Assert.Equal(0u, tp.Flags & 0x80);
        Assert.Same(tp.GradientMapper, material.Mappers[1]);
    }

    [Fact]
    public void Multiplicative_WithoutGradient_ClearsStageOneMapper()
    {
        var tp = new EnbTexProjectClass();
        tp.ConfigureAdditive();
        var mapper = tp.GradientMapper!;
        tp.ConfigureMultiplicative();
        Assert.Null(tp.MaterialPass!.Material!.Mappers[1]);
        Assert.Equal(1, mapper.RefCount);
    }

    [Fact]
    public void Destructor_0093D060_ReleasesWhatItHolds()
    {
        var tp = new EnbTexProjectClass();
        var pass = tp.MaterialPass!;
        tp.ReleaseRef();
        Assert.True(pass.Freed);
        Assert.Null(tp.MaterialPass);
        Assert.Null(tp.Mapper);
        Assert.True(tp.Freed);
    }

    [Fact]
    public void ProjectionTarget_0045DC80_LinksTheCullableAndCountsProjectorsOnce()
    {
        var obj = new EnbRslRenderObjClass(0);
        var cullable = new EnbRenderObjCullable(obj);
        var target = new EnbProjectionTarget(obj, cullable, null);
        Assert.Same(target, cullable.ProjectionTarget);
        Assert.Equal(2, cullable.RefCount);
        Assert.Same(obj, target.PeekRenderObject());
        var tp = new EnbTexProjectClass();
        target.AddProjector(tp);
        target.AddProjector(tp);
        Assert.Equal(2, tp.RefCount);
        target.ReleaseRef();
        Assert.Equal(1, tp.RefCount);
        Assert.Equal(1, cullable.RefCount);
    }

    [Fact]
    public void ShadowSource_0045D9E0_WithoutDefinitionMakesNoTexProject()
    {
        var obj = new EnbRslRenderObjClass(0) { SceneFlags = 0x80 };
        var source = new EnbShadowSource(obj, null, new EnbTextureProjectorManager());
        Assert.Null(source.TexProject);
        Assert.True(source.SceneFlag80);
        Assert.Same(obj, source.Owner);
    }

    [Fact]
    public void RenderTarget_00926790_NullWithoutSupportForTheFormat()
    {
        Assert.Null(EnbShadowSource.CreateRenderTarget(_dx8, 64, 64, 8));
    }
}
