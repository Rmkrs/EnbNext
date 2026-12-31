using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

// LiveCount (DAT_00C07470) is static: serialised with the other buffer-making classes of this collection.
[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferTests
{
    private static EnbParticleProperty<float> F(float start, float rand = 0f, float[]? times = null, float[]? values = null) =>
        new() { Start = start, Rand = rand, NumKeyFrames = (uint)(times?.Length ?? 0), KeyTimes = times, Values = values };

    private static EnbParticleProperty<Vector3> C(Vector3 start, Vector3 rand = default, float[]? times = null,
        Vector3[]? values = null) =>
        new() { Start = start, Rand = rand, NumKeyFrames = (uint)(times?.Length ?? 0), KeyTimes = times, Values = values };

    private static EnbParticleBufferClass Make(int mode = 0, int maxNum = 32, EnbParticleProperty<Vector3>? color = null,
        EnbParticleProperty<float>? opacity = null, EnbParticleProperty<float>? size = null,
        EnbParticleProperty<float>? rotation = null, EnbParticleProperty<float>? frame = null, float maxAge = 1f,
        EnbParticleLineProperties? line = null, bool pingPong = false) =>
        new(null, maxNum, color ?? C(Vector3.One), opacity ?? F(1f), size ?? F(1f), rotation ?? F(0f), 0f,
            frame ?? F(0f), F(0f), new Vector3(0f, 0f, -2f), maxAge, null, 0, pingPong, mode, 2, line);

    [Fact]
    public void ConstructorSetsTheFieldsAndThePointGroup()
    {
        int live = EnbParticleBufferClass.LiveCount;
        var b = Make(mode: 1, pingPong: true);
        Assert.Equal(0x10, b.GetClassId());
        Assert.Equal(1000u, b.MaxAge);
        Assert.Equal(32, b.MaxNum);
        Assert.True(b.HasAccel);
        Assert.Equal(32 * 0x20, b.NewParticleQueue.Length);
        Assert.NotNull(b.PointGroup);
        Assert.Equal(1, b.PointGroup!.Field30 & 1);
        Assert.Equal(1, b.PointGroup.PointMode);
        Assert.Equal((byte)2, b.PointGroup.FrameLog2Width);
        Assert.Equal(EnbMeshModelClass.FogShader(0), b.PointGroup.Shader);
        Assert.False(b.Position1.IsNull);
        Assert.Equal(32, b.APT.Length);
        Assert.Equal(live + 1, EnbParticleBufferClass.LiveCount);
        b.ReleaseRef();
        Assert.True(b.PointGroup is null || b.PointGroup.Freed);
        Assert.Throws<NullReferenceException>(() => { _ = b.Position0; });      // its block is gone with it
        Assert.Equal(live, EnbParticleBufferClass.LiveCount);
    }

    [Fact]
    public void LineGroupModesSetBit800AndTheTailBuffer()
    {
        var b = Make(mode: 4, frame: F(0f, 0.5f));
        Assert.NotNull(b.LineGroup);
        Assert.Equal(1, b.LineGroup!.Mode);
        Assert.Equal(1, b.LineGroup.Flags & 1);
        Assert.Equal(0x800u, (uint)b.Bits & 0x800u);
        Assert.Equal(32, b.TailPosition.Length);
        Assert.False(b.UCoord.IsNull);
        Assert.True(b.Frame.IsNull);
        b.ReleaseRef();
        Assert.True(b.LineGroup is null || b.LineGroup.Freed);
    }

    [Fact]
    public void SegmentLineModeReadsTheLineProperties()
    {
        // 009BE950 reads the null +0x208 properties: the plain read of the absent value faults (no custom exception).
        Assert.Throws<InvalidOperationException>(() => Make(mode: 2));
        var props = new EnbParticleLineProperties
        {
            Flags = 0x01000005, SubdivisionLevel = 3, NoiseAmplitude = 0.25f, MergeAbortFactor = 2f,
            TextureTileFactor = 300f, UPerSec = 1000f, VPerSec = 2000f,
        };
        var b = Make(mode: 2, size: F(3f), line: props);
        var r = b.LineRenderer!;
        Assert.Equal(3f, r.Width);
        Assert.Equal(0x01000005u, r.Bits & 0xFF00000Fu);
        Assert.Equal(3u, r.Word1C);
        Assert.Equal(256f, r.TextureTileFactor);
        Assert.Equal(new Vector2(1000f * BitConverter.UInt32BitsToSingle(0x3A83126F), 2000f * BitConverter.UInt32BitsToSingle(0x3A83126F)), r.UVOffsetDeltaPerMS);
        b.Scale(2f);
        Assert.Equal(6f, r.Width);
        Assert.Equal(0.5f, r.NoiseAmplitude);
    }

    [Fact]
    public void ColourKeysAndDeltas()
    {
        var b = Make(color: C(new Vector3(1f, 0f, 0f), default, [0.5f, 2f], [new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f)]));
        Assert.Equal(2u, b.NumColorKeyFrames);
        Assert.Equal(new uint[] { 0, 500 }, b.ColorKeyFrameTimes.ToArray());
        Assert.Equal(new Vector3(0f, 1f, 0f), b.ColorKeyFrameValues[1]);
        float inv500 = 1f / 500f;
        Assert.Equal(new Vector3(-inv500, inv500, 0f), b.ColorKeyFrameDeltas[0]);
        float inv1500 = 1f / 1500f;
        Assert.Equal(new Vector3(0f, -inv1500, inv1500), b.ColorKeyFrameDeltas[1]);
        Assert.False(b.Color.IsNull);
        Assert.Equal(0u, b.NumRandomColorEntriesMinus1);
        Assert.Equal(Vector3.Zero, b.RandomColorEntries[0]);

        var p = b.GetColorKeyFrames();
        Assert.Equal(2u, p.NumKeyFrames);
        Assert.Equal(new Vector3(1f, 0f, 0f), p.Start);
        Assert.Equal((float)(500 * (double)0.001f), p.KeyTimes![0]);
        Assert.Equal((float)(1000 * (double)0.001f), p.KeyTimes[1]);
        Assert.Equal(new Vector3(0f, 1f, 0f), p.Values![0]);
        float dy = (float)(500 * (double)-inv1500), dz = (float)(500 * (double)inv1500);
        Assert.Equal(new Vector3(0f, 1f + dy, dz), p.Values[1]);
    }

    [Fact]
    public void ColourWithoutKeysOrRandomKeepsOneValue()
    {
        var b = Make(color: C(new Vector3(0.5f, 0.25f, 1f)));
        Assert.Equal(0u, b.NumColorKeyFrames);
        Assert.True(b.Color.IsNull);
        Assert.True(b.ColorKeyFrameDeltas.IsNull);
        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), b.ColorKeyFrameValues[0]);
        var p = b.GetColorKeyFrames();
        Assert.Equal(0u, p.NumKeyFrames);
        Assert.Null(p.Values);
        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), p.Start);
    }

    [Fact]
    public void ColourRandomTableHasAPowerOfTwoEntries()
    {
        var b = Make(maxNum: 10, color: C(Vector3.One, new Vector3(0.5f, 0.25f, 0.125f)));
        Assert.Equal(1u, b.NumColorKeyFrames);
        Assert.Equal(15u, b.NumRandomColorEntriesMinus1);
        foreach (var e in b.RandomColorEntries)
        {
            Assert.InRange(e.X, -0.5f, 0.5f);
            Assert.InRange(e.Y, -0.25f, 0.25f);
            Assert.InRange(e.Z, -0.125f, 0.125f);
        }
    }

    [Fact]
    public void OpacityWithoutKeysKeepsTheStart()
    {
        var b = Make(opacity: F(0.5f));
        Assert.Equal(0u, b.NumAlphaKeyFrames);
        Assert.True(b.Alpha.IsNull);
        Assert.Equal(0.5f, b.AlphaKeyFrameValues[0]);
    }

    [Fact]
    public void SizeKeysAndMaximum()
    {
        var b = Make(maxNum: 40, size: F(2f, 0.5f, [0.25f], [4f]));
        Assert.Equal(new uint[] { 0, 250 }, b.SizeKeyFrameTimes.ToArray());
        Assert.Equal(new[] { 2f, 4f }, b.SizeKeyFrameValues.ToArray());
        Assert.Equal(2f / 250f, b.SizeKeyFrameDeltas[0]);
        Assert.Equal(0f, b.SizeKeyFrameDeltas[1]);
        Assert.Equal(4.5f, b.MaxSize);
        Assert.Equal(31u, b.NumRandomSizeEntriesMinus1);
        b.Scale(2f);
        Assert.Equal(new[] { 4f, 8f }, b.SizeKeyFrameValues.ToArray());
        Assert.Equal(9f, b.MaxSize);
        Assert.Equal(1f, b.SizeRandom);
        Assert.Equal(new Vector3(0f, 0f, -4f), b.Accel);
    }

    [Fact]
    public void SizeKeyPastTheAgeExtendsTheMaximum()
    {
        var b = Make(size: F(1f, 0f, [2f], [3f]));
        Assert.Equal(1u, b.NumSizeKeyFrames);
        float d = (3f - 1f) / (2f * 1000f - 0f);
        Assert.Equal(d, b.SizeKeyFrameDeltas[0]);
        Assert.Equal((float)(1000 * (double)d) + 1f, b.MaxSize);
    }

    [Fact]
    public void RotationHalfDeltasAndOrientations()
    {
        var b = Make(rotation: F(1f, 0f, [0.5f], [3f]));
        float ms = BitConverter.UInt32BitsToSingle(0x3A83126F);
        float v0 = 1f * ms, v1 = 3f * ms;
        Assert.Equal(new[] { v0, v1 }, b.RotationKeyFrameValues.ToArray());
        float h0 = (v1 - v0) / 500f * 0.5f;
        Assert.Equal(h0, b.HalfRotationKeyFrameDeltas[0]);
        Assert.Equal(0f, b.HalfRotationKeyFrameDeltas[1]);
        float a = (float)(500 * (double)h0) + v0;
        Assert.Equal((float)(500 * (double)a), b.OrientationKeyFrameValues[1]);
        Assert.False(b.Orientation.IsNull);
        Assert.Equal(0u, b.NumRandomRotationEntriesMinus1);
    }

    [Fact]
    public void RotationAtRestFreesItsTables()
    {
        var b = Make();
        Assert.Equal(0u, b.NumRotationKeyFrames);
        Assert.True(b.RotationKeyFrameValues.IsNull);
        Assert.True(b.Orientation.IsNull);
    }

    [Theory]
    [InlineData(0u, 1u)]
    [InlineData(1u, 1u)]
    [InlineData(2u, 2u)]
    [InlineData(3u, 4u)]
    [InlineData(16u, 16u)]
    [InlineData(17u, 32u)]
    public void NextPowerOfTwo(uint n, uint expected) => Assert.Equal(expected, EnbParticleBufferClass.NextPowerOfTwo(n));

    [Fact]
    public void LodCostsAndValues()
    {
        var b = Make(mode: 0, maxNum: 32);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x358637BD), b.Cost[0]);
        Assert.Equal(2f, b.Cost[1]);
        Assert.Equal(32f, b.Cost[16]);
        Assert.Equal(float.MaxValue, b.Value[0]);
        Assert.Equal((1f - 0.5f / 4f) * 1f * 1f / 2f, b.Value[1]);
        Assert.Equal(-1f, b.Value[17]);
        Assert.Equal(0, b.LodLevel);
        b.SetLodBias(-1f);
        Assert.Equal(0f, b.LodBias);
        var line = Make(mode: 2, maxNum: 4, line: EnbParticleLineProperties.Default);
        Assert.Equal(7f * 0.0625f, line.Cost[1]);
    }

    [Fact]
    public void X87Helpers()
    {
        Assert.Equal(1f / 3f, EnbX87.DivByU32(1f, 3));
        Assert.Equal(-0.5f, EnbX87.DivByI32(1f, -2));
        Assert.Equal(16777215f, EnbX87.SubI32(16777216f, 1));
        Assert.Equal(16777220f, EnbX87.SubI32(16777216f, -3));
    }
}
