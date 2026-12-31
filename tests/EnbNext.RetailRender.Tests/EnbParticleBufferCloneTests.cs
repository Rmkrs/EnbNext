using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

// LiveCount (DAT_00C07470) is static: serialised with the other buffer-making classes of this collection.
[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferCloneTests
{
    private static EnbParticleProperty<float> F(float start, float rand = 0f, float[]? times = null, float[]? values = null) =>
        new() { Start = start, Rand = rand, NumKeyFrames = (uint)(times?.Length ?? 0), KeyTimes = times, Values = values };

    [Fact]
    public void CloneCopiesTheKeyTablesIntoNewArrays()
    {
        var color = new EnbParticleProperty<Vector3>
        {
            Start = Vector3.One, NumKeyFrames = 1, KeyTimes = [0.5f], Values = [new Vector3(0f, 1f, 0f)],
        };
        var b = new EnbParticleBufferClass(null, 10, color, F(0.5f), F(2f, 0.5f, [0.25f], [4f]), F(1f, 0f, [0.5f], [3f]), 0f,
            F(0f), F(0f), Vector3.Zero, 1f, null, 0x1234, false, 1, 3, null);
        b.SetLodBias(2f);
        int live = EnbParticleBufferClass.LiveCount;
        var c = (EnbParticleBufferClass)b.Clone();
        Assert.Equal(live + 1, EnbParticleBufferClass.LiveCount);
        Assert.Equal(0x10, c.GetClassId());
        Assert.Equal(b.ColorKeyFrameTimes.ToArray(), c.ColorKeyFrameTimes.ToArray());
        Assert.False(System.Runtime.CompilerServices.Unsafe.AreSame(ref b.ColorKeyFrameValues[0], ref c.ColorKeyFrameValues[0]));
        Assert.Equal(b.ColorKeyFrameDeltas.ToArray(), c.ColorKeyFrameDeltas.ToArray());
        Assert.False(c.Color.IsNull);
        Assert.False(System.Runtime.CompilerServices.Unsafe.AreSame(ref b.Color[0], ref c.Color[0]));
        Assert.True(c.Alpha.IsNull);
        Assert.Equal(new[] { 0.5f }, c.AlphaKeyFrameValues.ToArray());
        Assert.Equal(b.SizeKeyFrameValues.ToArray(), c.SizeKeyFrameValues.ToArray());
        Assert.Equal(b.RandomSizeEntries.ToArray(), c.RandomSizeEntries.ToArray());
        Assert.False(System.Runtime.CompilerServices.Unsafe.AreSame(ref b.RandomSizeEntries[0], ref c.RandomSizeEntries[0]));
        Assert.Equal(b.MaxSize, c.MaxSize);
        Assert.Equal(b.OrientationKeyFrameValues.ToArray(), c.OrientationKeyFrameValues.ToArray());
        Assert.Equal(b.PointGroup!.Shader, c.PointGroup!.Shader);
        Assert.Equal(1, c.PointGroup.PointMode);
        Assert.Equal((byte)3, c.PointGroup.FrameLog2Width);
        Assert.Equal(2f, c.LodBias);
        Assert.Equal(10u, c.LodCount);
        Assert.Equal(-1f, c.Value[10]);
        Assert.Equal(EnbX87.MulU32(1, EnbX87.MulU32(10, 0.125f)), c.Cost[1]);
    }

    [Fact]
    public void CloneOfASegmentLineCopiesItsRenderer()
    {
        var props = new EnbParticleLineProperties { Flags = 2, NoiseAmplitude = 0.5f, MergeAbortFactor = 1.5f, TextureTileFactor = 4f };
        var b = new EnbParticleBufferClass(null, 40, new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), F(3f), F(0f), 0f,
            F(0f), F(0f), Vector3.Zero, 1f, null, 0, true, 2, 0, props);
        var c = (EnbParticleBufferClass)b.Clone();
        Assert.NotSame(b.LineRenderer, c.LineRenderer);
        Assert.Equal(3f, c.LineRenderer!.Width);
        Assert.Equal(4f, c.LineRenderer.TextureTileFactor);
        Assert.Equal(b.LineRenderer!.Bits, c.LineRenderer.Bits);
        Assert.False(c.Position1.IsNull);
        Assert.Equal(0x11u, c.LodCount);
    }
}
