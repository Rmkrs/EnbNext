using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Class 9 PassEffect (006EB9B0, 006ED6C0 / 006EDBB0 / 006EDB70, vtable 00B00184), the wrapping matrix mapper
/// (009809E0, vtable 00B12ED0: 00980AB0, 00980C40, 00980E50, 00981030), the product 008DE8F0 and the INI pair reader
/// 009CBF60.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbPassEffectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbGameAssetManager _assets;

    public EnbPassEffectTests()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        _assets = new EnbGameAssetManager { Dx8 = dx8 };
        EnbW3DAssetManager.Instance = _assets;
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private static EnbIniClass Load(string text)
    {
        var ini = new EnbIniClass();
        ini.LoadFile(new EnbIniTestDocs.TextFiles(text), "effect.ini");
        return ini;
    }

    private static EnbPassEffect Create(EnbIniClass ini) =>
        EnbPassEffect.CreateFromDefinition(ini, "EFFECT-93\0"u8, 5, 10, 1000, 0, null, 2f, [0f, 0f, 0f]);

    [Fact]
    public void WithoutASwatchThePassIsTheMissingTexturePreset()
    {
        var preset = EnbVertexMaterialPresets.Presets[1]!;
        int presetRefs = preset.RefCount;
        var e = Create(Load("[EFFECT-93]\nEffectClass=PassEffect\nHideBaseMesh=1\n"));
        var pass = e.Pass!;
        Assert.Equal(1, pass.RefCount);
        Assert.Equal("missingtexture.tga", pass.Textures[0]!.Name);
        Assert.Null(pass.Textures[1]);
        var shader = new EnbMaterialPassClass();
        shader.SetShader(0x9441B);
        Assert.Equal(shader.Shader, pass.Shader);
        // No ResetMappers and no projection: the preset itself, its 00930F60 reference handed to the pass.
        Assert.Same(preset, pass.Material);
        Assert.Equal(presetRefs + 1, preset.RefCount);
        Assert.True(pass.Byte30);
        Assert.Equal(0x280u, e.Flags & 0x7FF80u);
        Assert.Equal((5u, 10u, 1000u), (e.Id, e.StartTime, e.Duration));
        Assert.Null(e.Projector0);
        Assert.Null(e.Projector1);
        Assert.Equal((Vector2.Zero, Vector2.Zero), (e.StageScale0, e.StageScale1));
        Assert.Equal((Matrix4x4.Identity, Matrix4x4.Identity), (e.Projection0, e.Projection1));
    }

    [Fact]
    public void AMeshSwatchGivesItsTexturesAndACopiedMaterialUnderTheProjectors()
    {
        var model = new EnbMeshModelClass { Name = "SWATCH01" };
        var t0 = _assets.GetTexture("a.tga", 0, 0, true)!;
        var t1 = _assets.GetTexture("b.tga", 0, 0, true)!;
        var source = new EnbVertexMaterialClass();
        var inner = new EnbNestedMatrixMapperClass(null, 0);
        source.Mappers[0] = inner;
        model.CurrentMaterial.Textures.Store(0, t0);
        model.CurrentMaterial.Textures.Store(1, t1);
        model.CurrentMaterial.Shaders[0] = 0x8441B;
        model.CurrentMaterial.VertexMaterials.Store(0, source);
        _assets.AddPrototype(new EnbMeshPrototype(new EnbMeshClass { Model = model }));
        var e = Create(Load("[EFFECT-93]\nEffectClass=PassEffect\nSwatch=SWATCH01\nResetMappers=1\nProjection0Axis=z\n"
            + "Projection0BoxScale=2,4\nProjection1Axis=Y\nProjection1CylinderScale=0\n"));
        var pass = e.Pass!;
        Assert.Same(t0, pass.Textures[0]);
        Assert.Same(t1, pass.Textures[1]);
        Assert.False(pass.Byte30);
        var material = pass.Material!;
        Assert.NotSame(source, material);
        // bits 10 (ResetMappers), 12 (axis 0 Z), 14 (box 0), 15 (axis 1 Y); 7 from the constructor.
        Assert.Equal(0x80u | 0x400u | 0x1000u | 0x4000u | 0x8000u, e.Flags & 0x7FF80u);
        Assert.Equal(new Vector2(0.5f, 0.25f), e.StageScale0);
        Assert.Equal(Vector2.Zero, e.StageScale1);
        var p0 = e.Projector0!;
        var p1 = e.Projector1!;
        Assert.Same(p0, material.Mappers[0]);
        Assert.Same(p1, material.Mappers[1]);
        Assert.Equal((2, 2, 0u, 1u), (p0.RefCount, p1.RefCount, p0.Stage, p1.Stage));
        Assert.Null(p1.Inner);
        Assert.NotNull(p0.Inner);
        Assert.True(material.Dirty);
    }

    [Fact]
    public void WorldScaleAndStageAboveOne()
    {
        var e = Create(Load("[EFFECT-93]\nEffectClass=PassEffect\nProjection0Axis=Q\nProjection0WorldScale=3\n"));
        // An unknown axis is the default 0: both axis bits cleared; WorldScale bit 13 and x = the float.
        Assert.Equal(0x80u | 0x2000u, e.Flags & 0x7FF80u);
        Assert.Equal(new Vector2(3f, 0f), e.StageScale0);
        Assert.NotSame(EnbVertexMaterialPresets.Presets[1], e.Pass!.Material);
        e.SetStageScale(new Vector2(9f, 9f), 2);
        Assert.Equal((new Vector2(3f, 0f), Vector2.Zero), (e.StageScale0, e.StageScale1));
    }

    [Fact]
    public void ThePairReaderKeepsTheCrcWordsItDidNotConvert()
    {
        var ini = Load("[S]\nA=1.5,2\nB=3\nC=   \n");
        Assert.Equal(new Vector2(1.5f, 2f), ini.GetVector2("S"u8, "A"u8, new Vector2(7f, 8f)));
        Assert.Equal(new Vector2(7f, 8f), ini.GetVector2("S"u8, "C"u8, new Vector2(7f, 8f)));
        Assert.Equal(new Vector2(7f, 8f), ini.GetVector2("S"u8, "D"u8, new Vector2(7f, 8f)));
        var b = ini.GetVector2("S"u8, "B"u8, new Vector2(7f, 8f));
        Assert.Equal(3f, b.X);
        // y was not converted: the stack word still holds the key's CRC (009D4840).
        Assert.Equal(EnbIniClass.Crc32("B"u8), BitConverter.SingleToUInt32Bits(b.Y));
    }

    [Fact]
    public void TheWrappingMapperMultipliesItsInnerMatrixIntoRowsZeroOneThreeThree()
    {
        var dx8 = _assets.Dx8!;
        var inner = new EnbNestedMatrixMapperClass(null, 0);
        inner.ViewSpaceProjection = new Matrix4x4(1e8f, 1f, -1e8f, 3f, 2f, 0f, 1f, 1f, 0f, 1f, 0f, 2f, 1f, 1f, 1f, 1f);
        var outer = new EnbNestedMatrixMapperClass(inner, 5);
        Assert.Equal((1u, 2, 0.5f), (outer.Stage, inner.RefCount, outer.GradientUCoord));
        outer.ViewSpaceProjection = new Matrix4x4(1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 9f, 9f, 9f, 1f, 1f, 1f, 1f);
        var m = outer.ComputeTextureMatrix(dx8);
        // Element (0, 0) in 008DE8F0's order: ((a00*b00 + a02*b20) + a01*b10) + a03*b30 with t row 2 = row 3 (1, 1, 1, 1):
        // (1e8 + -1e8) + 5 + 3 = 8 (another order would lose the small terms).
        Assert.Equal(8f, m.M11);
        Assert.Equal(EnbMatrix4.Multiply(inner.ViewSpaceProjection,
            new Matrix4x4(1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f)), m);
        // 00980AB0: the inner clone keeps its own 1 and gets the + 1.
        var copy = Assert.IsType<EnbNestedMatrixMapperClass>(outer.Clone());
        Assert.NotSame(inner, copy.Inner);
        Assert.Equal((2, 1u), (copy.Inner!.RefCount, copy.Stage));
        // 00980C40: the inner released and cleared.
        outer.DeleteThis();
        Assert.Null(outer.Inner);
        Assert.Equal(1, inner.RefCount);
    }
}
