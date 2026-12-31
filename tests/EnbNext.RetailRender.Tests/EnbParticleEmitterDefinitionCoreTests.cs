using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>ParticleEmitterDefClass 00B10920: 00914310, 009146C0 / 009147E0 / 00914CF0 and the plain slots.</summary>
public sealed class EnbParticleEmitterDefinitionCoreTests
{
    [Fact]
    public void TheConstructorZeroesAllButTheShader()
    {
        var d = new EnbParticleEmitterDefinition();
        Assert.Equal(0x8441Bu, d.ShaderBits);
        for (int i = 0x18; i < 0x248; i++) Assert.Equal(0, d.Data[i]);
        Assert.Equal(0u, d.Color.NumKeyFrames);
        Assert.Null(d.CreationVolume);
        Assert.Equal("", d.TextureFilename);
    }

    [Fact]
    public void TheScalarSettersWriteTheirOffsets()
    {
        var d = new EnbParticleEmitterDefinition();
        d.SetRenderMode(2); d.SetFrameMode(3);
        d.SetLifetime(1.5f); d.SetEmissionRate(20f); d.SetMaxEmissions(7f);
        d.SetFadeTime(0.25f); d.SetGravity(-9f); d.SetElasticity(0.5f);
        d.SetVelocity(new Vector3(1, 2, 3)); d.SetAcceleration(new Vector3(4, 5, 6));
        d.SetBurstSize(4); d.SetOutwardVelocity(0.75f); d.SetVelocityInherit(0.125f);
        d.SetValue1E0(9); d.SetFlag1E4(0x80); d.SetValue0C(11);
        Assert.Equal(2u, d.GetU32(0x1C0)); Assert.Equal(3u, d.GetU32(0x1C4));
        Assert.Equal(1.5f, d.GetF32(0x124)); Assert.Equal(20f, d.GetF32(0x128)); Assert.Equal(7f, d.GetF32(0x12C));
        Assert.Equal(0.25f, d.GetF32(0x138)); Assert.Equal(-9f, d.GetF32(0x13C)); Assert.Equal(0.5f, d.GetF32(0x140));
        Assert.Equal(new Vector3(1, 2, 3), d.Velocity); Assert.Equal(6f, d.GetF32(0x158));
        Assert.Equal(4u, d.GetU32(0x164)); Assert.Equal(0.75f, d.GetF32(0x1A8)); Assert.Equal(0.125f, d.GetF32(0x1AC));
        Assert.Equal(9u, d.GetU32(0x1E0)); Assert.Equal(1, d.Data[0x1E4]); Assert.Equal(11u, d.GetU32(0xC));
        d.SetFlag1E4(0);
        Assert.False(d.Flag1E4);

        d.SetRotationKeyframes(new EnbParticleProperty<float>(), 0.375f);
        Assert.Equal(0.375f, d.GetOrientationRandom());
    }

    [Fact]
    public void TheLineSlotsSetBitsAndTheMappingByte()
    {
        var d = new EnbParticleEmitterDefinition();
        d.SetMergeIntersections(1); d.SetFreezeRandom(5); d.SetLineBit2(1); d.SetLineBit3(1);
        Assert.Equal(0xFu, d.LineFlags);
        d.SetFreezeRandom(0);
        d.SetLineMappingMode(0x102);
        Assert.Equal(0x0200000Du, d.LineFlags);
        d.SetLineSubdivisionLevel(3); d.SetLineNoiseAmplitude(0.5f); d.SetLineMergeAbortFactor(1.5f);
        d.SetLineTextureTileFactor(2f); d.SetLineUVOffsetRate(0.25f, -0.25f);
        Assert.Equal(3u, d.GetU32(0x20C)); Assert.Equal(0.5f, d.GetF32(0x210)); Assert.Equal(1.5f, d.GetF32(0x214));
        Assert.Equal(2f, d.GetF32(0x218)); Assert.Equal(0.25f, d.GetF32(0x21C)); Assert.Equal(-0.25f, d.GetF32(0x220));
    }

    [Fact]
    public void TheTextureNameLosesItsPath()
    {
        var d = new EnbParticleEmitterDefinition();
        d.SetTextureFilename(@"c:\art\fx\spark.tga");
        Assert.Equal("spark.tga", d.TextureFilename);
        // lstrcpyA leaves the bytes past the new NUL.
        Assert.Equal((byte)'s', d.Data[0x18 + 10]);
        d.SetTextureFilename("plain.tga");
        Assert.Equal("plain.tga", d.TextureFilename);
        // A 260-byte name runs on past char[260] into the next field, as retail's lstrcpyA.
        d.SetTextureFilename(new string('a', 260));
        Assert.Equal((byte)'a', d.Data[0x18 + 259]);
        Assert.Equal((byte)0, d.Data[0x18 + 260]);
    }

    [Fact]
    public void TheShaderBitsUnpackIntoTheStruct()
    {
        var d = new EnbParticleEmitterDefinition();
        uint bits = 5 | 1u << 3 | 6u << 5 | 3u << 10 | 1u << 13 | 2u << 14 | 1u << 16 | 1u << 18 | 0xAu << 20 | 4u << 24;
        d.SetShader(bits);
        Assert.Equal(new byte[] { 5, 1, 0, 6, 0, 3, 1, 2, 1, 0, 0, 0, 1, 0xA, 4, 0 }, d.Data[0x1B0..0x1C0]);
        d.SetShader(0);
        Assert.Equal(new byte[16], d.Data[0x1B0..0x1C0]);
    }

    [Fact]
    public void TheRandomizerSettersReplaceAndWriteTheEntries()
    {
        var d = new EnbParticleEmitterDefinition();
        var sphere = new EnbSolidSphereRandomizer(2f);
        d.SetCreationVolume(sphere);
        Assert.Same(sphere, d.CreationVolume);
        Assert.Equal(1, d.GetI32(0x168));
        Assert.Equal(2f, d.GetF32(0x16C));
        var box = new EnbSolidBoxRandomizer(new Vector3(1, 2, 3));
        d.SetVelocityRandomizer(box);
        Assert.Equal(0, d.GetI32(0x188));
        Assert.Equal(new[] { 1f, 2f, 3f }, new[] { d.GetF32(0x18C), d.GetF32(0x190), d.GetF32(0x194) });
        Assert.IsType<EnbSolidBoxRandomizer>(d.RandomizerFromEntry(0x188));

        d.SetCreationVolume(null);
        Assert.Null(d.CreationVolume);
        Assert.Equal(1, d.GetI32(0x168)); // a null randomizer leaves the entry
        d.ScalarDeletingDestructor(1);
        Assert.Null(d.VelocityRandomizer);
    }

    [Fact]
    public void TheKeySettersCopyAndTheGettersReadInPlace()
    {
        var d = new EnbParticleEmitterDefinition();
        var keys = new EnbParticleProperty<Vector3>
        {
            Start = Vector3.One, Rand = new Vector3(0.5f), NumKeyFrames = 2,
            KeyTimes = new[] { 0.5f, 1f, 9f }, Values = new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ },
        };
        d.SetColorKeyframes(keys);
        keys.KeyTimes[0] = 7f;
        Assert.Equal(new[] { 0.5f, 1f }, d.Color.KeyTimes);
        var back = d.GetColorKeyframes();
        Assert.Equal(2u, back.NumKeyFrames);
        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitY }, back.Values);
        // The getter is the definition's own storage, and setting it back keeps it.
        Assert.Same(d.Color, back);
        d.SetColorKeyframes(back);
        Assert.Equal(new[] { 0.5f, 1f }, d.Color.KeyTimes);
        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitY }, d.Color.Values);

        d.SetSizeKeyframes(new EnbParticleProperty<float> { Start = 3f, NumKeyFrames = 1, KeyTimes = new[] { 1f }, Values = new[] { 4f } });
        d.SetOpacityKeyframes(new EnbParticleProperty<float> { Start = 1f });
        Assert.Null(d.GetOpacityKeyframes().KeyTimes);
        Assert.Equal(4f, d.GetSizeKeyframes().Values![0]);

        d.FreeKeys();
        Assert.Equal(0u, d.Color.NumKeyFrames);
        Assert.Null(d.Size.Values);
        Assert.Equal(3f, d.Size.Start);
        Assert.Equal(Vector3.One, d.GetColorKeyframes().Start);
    }

    [Fact]
    public void TheStringsAreCopiedAndNullFaults()
    {
        var d = new EnbParticleEmitterDefinition();
        d.SetName("fx_trail");
        d.SetUserString("user");
        Assert.Equal("fx_trail", d.Name);
        Assert.Equal("user", d.UserString);
        Assert.Throws<NullReferenceException>(() => d.SetName(null!));
        d.ScalarDeletingDestructor(1);
        Assert.Null(d.Name);
    }
}
