using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>ParticleEmitterClass (0xF, vtable 00B12CD8) with its ParticleBufferClass (0x10, vtable 00B11E64) at +0xF8,
/// end to end through the segment-line mode.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbParticleEmitterTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
    }

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleEmitterClass Make(int renderMode) =>
        new(4f, 0, new EnbSolidSphereRandomizer(2f), Vector3.Zero, new EnbSolidSphereRandomizer(1f), 0f, 0f,
            new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero,
            2f, 0f, null, 0, 0, 0, false, renderMode, 0, renderMode == 2 ? EnbParticleLineProperties.Default : null, false);

    [Fact]
    public void TheEmitterOwnsAModeTwoBufferThatPointsBack()
    {
        var e = Make(2);
        var b = e.Buffer!;
        Assert.Equal(0xF, e.GetClassId());
        Assert.Equal(0x10, b.GetClassId());
        Assert.Same(e, b.Emitter);
        Assert.NotNull(b.LineRenderer);
        Assert.Null(b.PointGroup);
        Assert.Null(b.LineGroup);
    }

    [Fact]
    public void TheModeTwoBufferDrawsItsParticlesAndTheEmitterTail()
    {
        var e = Make(2);
        var b = e.Buffer!;
        b.LineRenderer!.Shader = 0;
        b.LineRenderer.Width = 1f;
        e.Active = true;
        e.Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 3f, M34 = 5f };
        (b.Start, b.End) = (0, 2);
        b.Position0[0] = new Vector3(0f, 0f, 5f);
        b.Position0[1] = new Vector3(1f, 0.5f, 5f);
        var ri63_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri63_28!);
        Assert.Equal(3, EnbParticleBufferClass.SegLinePoints.Count);
        Assert.Equal(new Vector3(3f, 0f, 5f), EnbParticleBufferClass.SegLinePoints[2]);
        Assert.Single(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
    }
}
