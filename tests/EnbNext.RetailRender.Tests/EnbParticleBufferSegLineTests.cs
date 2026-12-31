using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>ParticleBufferClass mode 2: the segment-line draw 0095DDE0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferSegLineTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbParticleBufferSegLineTests()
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

    private static EnbParticleBufferClass Make(int maxNum = 8)
    {
        var b = new EnbParticleBufferClass(null, maxNum, new EnbParticleProperty<Vector3> { Start = new Vector3(1f, 0.5f, 0.25f) },
            F(0.75f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, null, 0, false, 2, 2, EnbParticleLineProperties.Default);
        b.LineRenderer!.Shader = 0;
        b.LineRenderer.Width = 1f;
        for (int i = 0; i < maxNum; i++) b.Position0[i] = new Vector3(i, 0.5f * (i & 1), 5f);
        return b;
    }

    private int Draws() => _device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

    [Fact]
    public void TheWrappedRangeListsTheOldestFirstAndDrawsEachRun()
    {
        var b = Make();
        (b.Start, b.End, b.NonNewNum) = (5, 2, 5);
        byte[] ids = [2, 2, 0, 0, 0, 1, 1, 1];
        ids.CopyTo(b.GroupID.Span);
        var ri52_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri52_28!);
        Assert.Equal(new[] { 5f, 6f, 7f, 0f, 1f }, EnbParticleBufferClass.SegLinePoints.Entries.ToArray().Select(p => p.X).ToArray());
        Assert.Equal(new byte[] { 1, 1, 1, 2, 2 }, EnbParticleBufferClass.SegLineGroups.Entries.ToArray());
        // no colour buffer: the first colour key and the first alpha key.
        Assert.All(EnbParticleBufferClass.SegLineColours.Entries.ToArray(), c => Assert.Equal(new Vector4(1f, 0.5f, 0.25f, 0.75f), c));
        Assert.Equal(2, Draws());
    }

    [Fact]
    public void TheLodRankDropsSlotsAndASinglePointRunIsNotDrawn()
    {
        var b = Make();
        (b.Start, b.End) = (0, 4);
        b.LodLevel = 0xB;       // ranks of 0..3: 0xB, 3, 7, 0xE -> slots 0 and 3
        new byte[] { 4, 4, 4, 5 }.CopyTo(b.GroupID.Span);
        var ri67_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri67_28!);
        Assert.Equal(new[] { 0f, 3f }, EnbParticleBufferClass.SegLinePoints.Entries.ToArray().Select(p => p.X).ToArray());
        Assert.Equal(0, Draws());
    }

    [Fact]
    public void AnEmittingEmitterAddsItsTranslationAsTheTail()
    {
        var b = Make();
        (b.Start, b.End) = (0, 1);
        b.GroupID[0] = 3;
        b.Byte2B4 = 3;
        var e = new EnbParticleEmitterClass(1f, 1, null, Vector3.Zero, new EnbSolidBoxRandomizer(Vector3.Zero), 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
            F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, 0f, null, 0, 0, 0, false, 0, 0, null, false);
        e.Active = true;
        e.Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 9f, M24 = 8f, M34 = 7f };
        b.Emitter = e;
        var ri83_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri83_28!);
        Assert.Equal(new Vector3(9f, 8f, 7f), EnbParticleBufferClass.SegLinePoints[1]);
        Assert.Equal(new byte[] { 3, 3 }, EnbParticleBufferClass.SegLineGroups.Entries.ToArray());
        Assert.Equal(1, Draws());

        e.BufferFollowsTransform = true;
        var ri89_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri89_28!);
        Assert.Equal(Vector3.Zero, EnbParticleBufferClass.SegLinePoints[1]);

        b.Byte2B4 = 4;
        var ri93_28 = default(EnbRenderInfoClass);
        b.DrawSegmentLines(ref ri93_28!);
        Assert.Single(EnbParticleBufferClass.SegLinePoints.Entries.ToArray());
    }
}
