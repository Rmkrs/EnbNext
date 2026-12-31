using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>0097EDE0 (the emitter definition built from an emitter), the buffer's key getters 00962CE0 / 00962E20 /
/// 00962F60 / 009630D0 / 00963210, the shader and line getters 00963690 / 00963390..009634B0, and 0075F750's emitter
/// branch.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterToDefinitionTests
{
    private static readonly float Milli = BitConverter.UInt32BitsToSingle(0x3A83126F);

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleProperty<Vector3> C(Vector3 start, float time, Vector3 key) =>
        new() { Start = start, NumKeyFrames = 1, KeyTimes = [time], Values = [key] };

    private static EnbParticleEmitterClass Make(int renderMode = 0, EnbParticleLineProperties? line = null) =>
        new(4f, 3, new EnbSolidSphereRandomizer(2f), new Vector3(1000f, 2000f, 3000f),
            new EnbSolidSphereRandomizer(1000f), 500f, 0.25f, C(Vector3.One, 0.5f, new Vector3(1f, 0f, 0f)), F(0.75f),
            F(2f), F(0f), 0f, F(0f), F(0f), new Vector3(0f, 0f, -2f), 2f, 0.5f, null, 0, 7, 0, false, renderMode, 0,
            line, true);

    [Fact]
    public void TheDefinitionTakesTheEmitterAndBufferFields()
    {
        var e = Make();
        var b = e.Buffer!;
        var d = e.ToDefinition();
        Assert.Equal("ParticleEmitter", d.Name);
        Assert.Equal(0u, d.RenderMode);
        Assert.Equal(0u, d.FrameMode);
        Assert.Equal(EnbX87.MulU32(2000, Milli), d.Lifetime);
        Assert.Equal(BitConverter.SingleToUInt32Bits(EnbX87.MulU32(500, Milli)), d.Value1E0);
        Assert.Equal(4f, d.EmissionRate);
        Assert.Equal(7f, d.MaxEmissions);
        Assert.True(b.NumColorKeyFrames > 1);
        Assert.Equal(EnbX87.MulU32(b.ColorKeyFrameTimes[1], Milli), d.FadeTime);
        Assert.Equal(0f, d.Gravity);
        Assert.Equal(0f, d.Elasticity);
        Assert.Equal(new Vector3(1000f * Milli * 1000f, 2000f * Milli * 1000f, 3000f * Milli * 1000f), d.Velocity);
        Assert.Equal(new Vector3(b.Accel.X * 1e6f, b.Accel.Y * 1e6f, b.Accel.Z * 1e6f), d.Acceleration);
        Assert.Equal(3u, d.BurstSize);
        Assert.Equal(500f * Milli * 1000f, d.OutwardVelocity);
        Assert.Equal(0.25f, d.VelocityInherit);
        Assert.True(d.Flag1E4);
        var shader = new byte[0x10];
        EnbParticleEmitterDefinition.ShaderToStruct(b.GetShader(), shader);
        Assert.Equal(shader, d.Data.AsSpan(0x1B0, 0x10).ToArray());
        Assert.NotSame(e.PosRand, d.CreationVolume);
        Assert.Equal(2f, ((EnbSolidSphereRandomizer)d.CreationVolume!).Radius);
        Assert.Equal(1000f * Milli * 1000f, ((EnbSolidSphereRandomizer)d.VelocityRandomizer!).Radius);
        Assert.Equal(1000f * Milli, ((EnbSolidSphereRandomizer)e.VelRand!).Radius);
        var colour = b.GetColorKeyFrames();
        Assert.Equal(Vector3.One, d.Color.Start);
        Assert.Equal(colour.NumKeyFrames, d.Color.NumKeyFrames);
        Assert.Equal(colour.KeyTimes, d.Color.KeyTimes);
        Assert.Equal(colour.Values, d.Color.Values);
        Assert.Equal(0.75f, d.Opacity.Start);
        Assert.Equal(2f, d.Size.Start);
        // A point renderer: no segment line, so the line getters give 0 and the tile factor 1.0f.
        Assert.Equal(0u, d.LineFlags);
        Assert.Equal(0u, d.LineSubdivisionLevel);
        Assert.Equal(0f, d.LineNoiseAmplitude);
        Assert.Equal(0f, d.LineMergeAbortFactor);
        Assert.Equal(1f, d.LineTextureTileFactor);
        Assert.Equal((0f, 0f), (d.LineUPerSec, d.LineVPerSec));
    }

    [Fact]
    public void ASegmentLineEmitterGivesItsLineProperties()
    {
        var line = new EnbParticleLineProperties
        {
            Flags = 0x02000005, SubdivisionLevel = 3, NoiseAmplitude = 0.5f, MergeAbortFactor = 2f,
            TextureTileFactor = 4f, UPerSec = 1.5f, VPerSec = 2.5f,
        };
        var e = Make(renderMode: 2, line: line);
        var r = e.Buffer!.LineRenderer!;
        var d = e.ToDefinition();
        Assert.Equal(2u, d.RenderMode);
        Assert.Equal(((r.Bits >> 24) << 24) | (r.Bits & 0xF), d.LineFlags);
        Assert.Equal(r.Word1C, d.LineSubdivisionLevel);
        Assert.Equal(r.NoiseAmplitude, d.LineNoiseAmplitude);
        Assert.Equal(r.MergeAbortFactor, d.LineMergeAbortFactor);
        Assert.Equal(r.TextureTileFactor, d.LineTextureTileFactor);
        Assert.Equal(r.UVOffsetDeltaPerMS.X * 1000f, d.LineUPerSec);
        Assert.Equal(r.UVOffsetDeltaPerMS.Y * 1000f, d.LineVPerSec);
        Assert.Equal(r.Shader, e.Buffer.GetShader());
    }

    [Fact]
    public void TheRotationGetterScalesByAThousandAndAddsTheExtraKey()
    {
        var b = Make().Buffer!;
        b.MaxAge = 3000;
        b.NumRotationKeyFrames = 2;
        b.RotationKeyFrameTimes = [0, 1000];
        b.RotationKeyFrameValues = [0.001f, 0.002f];
        b.HalfRotationKeyFrameDeltas = [0f, 0.0005f];
        b.RotationRandom = 0.004f;
        var p = b.GetRotationKeyFrames();
        Assert.Equal(0.001f * 1000f, p.Start);
        Assert.Equal(0.004f * 1000f, p.Rand);
        Assert.Equal(2u, p.NumKeyFrames);
        Assert.Equal(new[] { EnbX87.MulU32(1000, Milli), EnbX87.MulU32(3000, Milli) }, p.KeyTimes);
        Assert.Equal(0.002f * 1000f, p.Values![0]);
        Assert.Equal((EnbX87.MulU32(2000, 0.001f) + 0.002f) * 1000f, p.Values[1]);
        b.RotationKeyFrameValues.Free();
        b.HalfRotationKeyFrameDeltas.Free();
        b.NumRotationKeyFrames = 1;
        var q = b.GetRotationKeyFrames();
        Assert.Equal(0f, q.Start);
        Assert.Equal(0u, q.NumKeyFrames);
        Assert.Null(q.Values);
    }

    [Fact]
    public void TheScalarGettersAddTheExtraKeyOnlyForAnOrderedNonZeroDelta()
    {
        var b = Make().Buffer!;
        b.MaxAge = 2000;
        b.NumAlphaKeyFrames = 2;
        b.AlphaKeyFrameTimes = [0, 500];
        b.AlphaKeyFrameValues = [1f, 0.5f];
        b.AlphaKeyFrameDeltas = [0f, -0.0001f];
        b.OpacityRandom = 0.125f;
        var p = b.GetOpacityKeyFrames();
        Assert.Equal((1f, 0.125f, 2u), (p.Start, p.Rand, p.NumKeyFrames));
        Assert.Equal(new[] { EnbX87.MulU32(500, Milli), EnbX87.MulU32(2000, Milli) }, p.KeyTimes);
        Assert.Equal(new[] { 0.5f, EnbX87.MulU32(1500, -0.0001f) + 0.5f }, p.Values);
        b.AlphaKeyFrameDeltas = [0f, float.NaN];
        Assert.Equal(1u, b.GetOpacityKeyFrames().NumKeyFrames);
        b.AlphaKeyFrameDeltas = [0f, -0f];
        Assert.Equal(1u, b.GetOpacityKeyFrames().NumKeyFrames);
        b.ColorKeyFrameDeltas[b.NumColorKeyFrames - 1] = new Vector3(0f, float.NaN, 0f);
        Assert.Equal(b.NumColorKeyFrames - 1, b.GetColorKeyFrames().NumKeyFrames);
    }

    [Fact]
    public void SetEmitterColorsSetsEveryColourKeyButTheLastWhichIsZeroed()
    {
        var e = Make();
        var before = e.Buffer!.GetColorKeyFrames();
        Assert.True(before.NumKeyFrames >= 1);
        var c = new Vector3(0.25f, 0.5f, 0.75f);
        EnbGameScene.SetEmitterColors(e, c);
        var after = e.Buffer.GetColorKeyFrames();
        Assert.Equal(before.Start, after.Start);
        var expected = new Vector3[before.NumKeyFrames];
        for (int i = 0; i < expected.Length - 1; i++) expected[i] = c;
        Assert.Equal(expected, after.Values![..expected.Length]);
    }
}
