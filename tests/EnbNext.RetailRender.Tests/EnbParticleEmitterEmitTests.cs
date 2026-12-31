using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterEmitTests : IDisposable
{
    private static readonly float Milli = BitConverter.UInt32BitsToSingle(0x3A83126F);
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbParticleEmitterEmitTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    // Rate 10 per second (100 ms), maximum age 1 s: a 20-particle buffer.
    private static EnbParticleEmitterClass Make(bool follows, int maxParticles = 0, float inherit = 0f,
        float outward = 0f, EnbVector3Randomizer? pos = null) =>
        new(10f, 1, pos, new Vector3(1000f, 0f, 0f), new EnbSolidBoxRandomizer(Vector3.Zero), outward, inherit,
            new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), F(1f), F(0f), 0f, F(0f), F(0f),
            Vector3.Zero, 1f, 0f, null, 0, maxParticles, 0, false, 0, 0, null, follows);

    private static Vector3 Read(byte[] e, int at) =>
        new(BitConverter.ToSingle(e, at), BitConverter.ToSingle(e, at + 4), BitConverter.ToSingle(e, at + 8));

    [Fact]
    public void GcdAndTheQueueSlots()
    {
        Assert.Equal(4u, EnbParticleEmitterClass.Gcd(12, 8));
        Assert.Equal(7u, EnbParticleEmitterClass.Gcd(7, 0));
        var b = Make(false).Buffer!;
        Assert.Equal(20, b.MaxNum);
        b.NewParticleQueueEnd = 19;
        b.NewParticleQueueCount = 20;
        b.NewParticleQueueStart = 19;
        Assert.Equal(19 * 0x20, b.NewParticleSlot());
        Assert.Equal(0, b.NewParticleQueueEnd);
        Assert.Equal(20, b.NewParticleQueueCount);
        Assert.Equal(0, b.NewParticleQueueStart);
        b.NewParticleQueueCount = 3;
        Assert.Equal(0, b.NewParticleSlot());
        Assert.Equal(4, b.NewParticleQueueCount);
        Assert.Equal(1, b.NewParticleQueueEnd);
    }

    [Fact]
    public void SlerpSetupAndTheRotation()
    {
        var id = Quaternion.Identity;
        var s = EnbParticleEmitterClass.SetupSlerp(id, id);
        Assert.True(s.Linear);
        Assert.False(s.Flip);
        var neg = new Quaternion(0f, 0f, 0f, -1f);
        var f = EnbParticleEmitterClass.SetupSlerp(id, neg);
        Assert.True(f.Linear);
        Assert.True(f.Flip);
        Assert.Equal(id, EnbParticleEmitterClass.Slerp(id, neg, 0.25f, f));
        float h = MathF.Sqrt(0.5f);
        var z90 = new Quaternion(0f, 0f, h, h);
        var w = EnbParticleEmitterClass.SetupSlerp(id, z90);
        Assert.False(w.Linear);
        Assert.Equal((float)EnbX87.CrtAcos(h), w.Theta);
        Assert.Equal((float)Math.Sin(w.Theta), w.SinTheta);
        // 008D2580 divides by theta (setup +4), not by sin(theta).
        var q = EnbParticleEmitterClass.Slerp(id, z90, 0f, w);
        Assert.Equal((float)Math.Sin(w.Theta) * (1f / w.Theta), q.W);
        var r = EnbParticleEmitterClass.Rotate(new Vector3(1f, 0f, 0f), z90);
        Assert.Equal(0f, r.X, 5);
        Assert.Equal(1f, r.Y, 5);
        Assert.Equal(new Vector3(2f, 3f, 4f), EnbParticleEmitterClass.Rotate(new Vector3(2f, 3f, 4f), id));
    }

    [Fact]
    public void StaticEmissionQueuesStampedParticlesUntilTheLimit()
    {
        var e = Make(true, maxParticles: 1);
        e.Restart();
        _dx8.PreviousTextureClock = 850;
        e.Emit();
        Assert.Equal(50, e.EmitRemain);
        Assert.True(e.Complete);
        Assert.Equal(0, e.ParticlesLeft);
        var b = e.Buffer!;
        Assert.Equal(1, b.NewParticleQueueCount);
        var q = b.NewParticleQueue.ToArray();
        Assert.Equal(Vector3.Zero, Read(q, 0));
        Assert.Equal(new Vector3(1000f * Milli, 0f, 0f), Read(q, 0xC));
        Assert.Equal(950u, BitConverter.ToUInt32(q, 0x18));
        Assert.Equal(1, q[0x1C]);
        e.Emit();
        Assert.Equal(1, b.NewParticleQueueCount);
    }

    [Fact]
    public void StaticEmissionPushesOutwardAndTakesTheOneTimeBurst()
    {
        var e = Make(true, outward: 2000f, pos: new EnbSolidBoxRandomizer(Vector3.Zero));
        e.Restart();
        e.OneTimeBurst = true;
        e.OneTimeBurstSize = 3;
        _dx8.PreviousTextureClock = 750;
        e.Emit();
        var b = e.Buffer!;
        Assert.Equal(4, b.NewParticleQueueCount);
        Assert.False(e.OneTimeBurst);
        Assert.Equal(50, e.EmitRemain);
        var q = b.NewParticleQueue.ToArray();
        float o = 2000f * Milli;
        Assert.Equal(new Vector3(1000f * Milli + (0f + o), 0f, 0f), Read(q, 0xC));
        Assert.Equal(850u, BitConverter.ToUInt32(q, 0x18));
        Assert.Equal(950u, BitConverter.ToUInt32(q, 3 * 0x20 + 0x18));
    }

    [Fact]
    public void MovingEmissionInterpolatesAndInheritsTheVelocity()
    {
        var e = Make(false, inherit: 1f);
        e.Restart();
        e.SetPosition(new Vector3(10f, 0f, 0f));
        _dx8.PreviousTextureClock = 800;
        e.Emit();
        var b = e.Buffer!;
        Assert.Equal(1, b.NewParticleQueueCount);
        Assert.Equal(100, e.EmitRemain);
        float f = EnbX87.DivByU32(1f, 200);
        float t = EnbX87.MulU32(100, f) + (1f - EnbX87.MulU32(200, f));
        var q = b.NewParticleQueue.ToArray();
        Assert.Equal(new Vector3(10f * t + 0f, 0f, 0f), Read(q, 0));
        float g = (10f - 0f) * (f * 1f);
        Assert.Equal(new Vector3(g, 0f, 0f), EnbParticleEmitterClass.InheritedVelocity);
        var id = Quaternion.Identity;
        var r = EnbParticleEmitterClass.Slerp(id, id, t, EnbParticleEmitterClass.SetupSlerp(id, id));
        var rv = EnbParticleEmitterClass.Rotate(new Vector3(1000f * Milli, 0f, 0f), r);
        Assert.Equal(new Vector3(rv.X + g, rv.Y + 0f, rv.Z + 0f), Read(q, 0xC));
        Assert.Equal(900u, BitConverter.ToUInt32(q, 0x18));
        Assert.Equal(new Vector3(10f, 0f, 0f), e.PrevOrig);
        Assert.Equal(Quaternion.Identity, e.PrevQ);
    }

    [Fact]
    public void LongGapsAreCappedAndIdleEmittersOnlyTrack()
    {
        var e = Make(true);
        e.Restart();
        _dx8.TextureClock = 21000;
        _dx8.PreviousTextureClock = 1000;
        e.Emit();
        Assert.Equal(0, e.EmitRemain);
        Assert.Equal(0, e.Buffer!.NewParticleQueueCount);

        var idle = Make(false);
        idle.SetPosition(new Vector3(1f, 2f, 3f));
        idle.Buffer!.OnFrameUpdate();
        Assert.Equal(new Vector3(1f, 2f, 3f), idle.PrevOrig);
        Assert.Equal(0, idle.Buffer.NewParticleQueueCount);
    }
}
