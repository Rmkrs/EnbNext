using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterCoreTests
{
    private static readonly float Milli = BitConverter.UInt32BitsToSingle(0x3A83126F);

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleProperty<Vector3> C(Vector3 start) => new() { Start = start };

    internal static EnbParticleEmitterClass Make(float rate = 4f, int burst = 0, float maxAge = 2f, float start = 0.5f,
        int maxParticles = 0, int maxBuffer = 0, bool follows = false, EnbVector3Randomizer? pos = null) =>
        new(rate, burst, pos ?? new EnbSolidSphereRandomizer(2f), new Vector3(1000f, 2000f, 3000f),
            new EnbSolidSphereRandomizer(1000f), 500f, 0.25f, C(Vector3.One), F(1f), F(1f), F(0f), 0f, F(0f), F(0f),
            new Vector3(0f, 0f, -2f), maxAge, start, null, 0, maxParticles, maxBuffer, false, 0, 0, null, follows);

    [Fact]
    public void ConstructorStoresTheFieldsAndBuildsTheBuffer()
    {
        var e = Make();
        Assert.Equal(0xF, e.GetClassId());
        Assert.Equal(250, e.EmitRate);
        Assert.Equal(1, e.BurstSize);
        Assert.Equal(1, e.OneTimeBurstSize);
        Assert.Equal(new Vector3(1000f * Milli, 2000f * Milli, 3000f * Milli), e.BaseVel);
        Assert.Equal(500f * Milli, e.OutwardVel);
        Assert.Equal(0.25f, e.VelInheritFactor);
        Assert.Equal(Milli * 1000f, ((EnbSolidSphereRandomizer)e.VelRand!).Radius);
        Assert.Equal(2f, ((EnbSolidSphereRandomizer)e.PosRand!).Radius);
        Assert.Equal(500, e.InitialRemain);
        Assert.Equal(500, e.EmitRemain);
        Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), e.PrevQ);
        Assert.False(e.Active);
        Assert.True(e.FirstTime);
        Assert.True(e.BufferSceneNeeded);
        Assert.True(e.RemoveOnComplete);
        Assert.Equal("ParticleEmitter", e.GetName());
        Assert.Null(e.UserString);
        var b = e.Buffer!;
        Assert.Same(e, b.Emitter);
        Assert.Equal(12, b.MaxNum);
        Assert.Equal(new Vector3(0f, 0f, (1f / 1000000f) * -2f), b.Accel);
        Assert.Equal(2000u, b.MaxAge);
    }

    [Fact]
    public void TheCountIsClampedAndTheRatesDefault()
    {
        Assert.Equal(5, Make(maxParticles: 5).Buffer!.MaxNum);
        Assert.Equal(5, Make(maxParticles: 5).ParticlesLeft);
        Assert.Equal(3, Make(maxParticles: 5, maxBuffer: 3).Buffer!.MaxNum);
        Assert.Equal(2, Make(maxBuffer: 1).Buffer!.MaxNum);
        var zero = Make(rate: 0f);
        Assert.Equal(1000, zero.EmitRate);
        Assert.Equal(2, zero.Buffer!.MaxNum);
        var noAge = Make(maxAge: -1f, burst: 3);
        Assert.Equal(1000u, noAge.Buffer!.MaxAge);
        Assert.Equal(24, noAge.Buffer.MaxNum);
        Assert.Equal(1000u, Make(maxAge: float.NaN).Buffer!.MaxAge);
        Assert.Equal(0, Make(start: -1f).InitialRemain);
    }

    [Fact]
    public void CloneCopiesAndRestartsTheState()
    {
        var e = Make();
        e.GroupId = 7;
        e.Complete = true;
        e.SetName("Jet");
        var c = (EnbParticleEmitterClass)e.Clone();
        Assert.NotSame(e.PosRand, c.PosRand);
        Assert.NotSame(e.VelRand, c.VelRand);
        Assert.NotSame(e.Buffer, c.Buffer);
        Assert.Same(c, c.Buffer!.Emitter);
        Assert.Same(e, e.Buffer!.Emitter);
        Assert.True(c.Active);
        Assert.True(c.FirstTime);
        Assert.True(c.BufferSceneNeeded);
        Assert.False(c.Complete);
        Assert.Equal(0, c.GroupId);
        Assert.Equal("Jet", c.GetName());
        Assert.Equal(e.BaseVel, c.BaseVel);
        Assert.Equal(e.Buffer.MaxNum, c.Buffer.MaxNum);
    }

    [Fact]
    public void DestructorReleasesTheBufferAndTheRandomizers()
    {
        var e = Make();
        var b = e.Buffer!;
        var pos = e.PosRand!;
        var vel = e.VelRand!;
        b.AddRef();
        e.ReleaseRef();
        Assert.True(b.IsEmitterDead);
        Assert.Null(b.Emitter);
        Assert.True(pos.Freed);
        Assert.True(vel.Freed);
        Assert.Null(e.PosRand);
        Assert.False(b.Freed);
        b.ReleaseRef();
        Assert.True(b.Freed);
    }

    [Fact]
    public void RestartAndVisibilityStartTheEmitter()
    {
        var e = Make(maxParticles: 9);
        e.SetPosition(new Vector3(1f, 2f, 3f));
        e.Complete = true;
        e.ParticlesLeft = 0;
        e.Restart();
        Assert.True(e.Active);
        Assert.False(e.Complete);
        Assert.Equal(9, e.ParticlesLeft);
        Assert.Equal(1, e.GroupId);
        Assert.Equal(1, e.Buffer!.Byte2B4);
        Assert.Equal(new Vector3(1f, 2f, 3f), e.PrevOrig);

        var s = new RecordingSceneClass();
        var v = Make();
        v.SetSceneField(s);
        Assert.Equal(["Register 0"], s.Calls);
        Assert.True(v.InScene);
        Assert.False(v.Active);
        v.SetHidden(false);
        Assert.True(v.Active);
        Assert.Equal(1, v.GroupId);
        v.SetHidden(true);
        Assert.False(v.Active);
        v.SetHidden(false);
        Assert.True(v.Active);
        v.Invisible = true;
        v.SetForceVisible(true);
        Assert.False(v.Active);
        Assert.Equal(0x800u, (uint)v.Bits & 0x800u);
        v.SetVisible(true);
        Assert.Equal(0x100u, (uint)v.Bits & 0x100u);
        v.ClearSceneField(s);
        Assert.Equal("Unregister 0", s.Calls[^1]);
        Assert.False(v.InScene);
        Assert.Null(v.Scene);
    }

    [Fact]
    public void FrameUpdateAddsTheBufferOnceAndRemovesWhenComplete()
    {
        var s = new RecordingSceneClass();
        var e = Make();
        e.SetPosition(new Vector3(4f, 5f, 6f));
        e.SetSceneField(s);
        e.OnFrameUpdate();
        Assert.True(e.FirstTime);
        e.Active = true;
        e.OnFrameUpdate();
        Assert.False(e.FirstTime);
        Assert.False(e.BufferSceneNeeded);
        Assert.Same(s, e.Buffer!.Scene);
        Assert.Contains("Add", s.Calls);
        Assert.Equal(new Vector3(4f, 5f, 6f), e.PrevOrig);
        Assert.DoesNotContain("Register 2", s.Calls);
        e.Complete = true;
        e.OnFrameUpdate();
        Assert.Equal("Register 2", s.Calls[^1]);
        e.RemoveOnComplete = false;
        int n = s.Calls.Count;
        e.OnFrameUpdate();
        Assert.Equal(n, s.Calls.Count);
    }

    [Fact]
    public void OrientationFollowsTheRetailExtraction()
    {
        Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), EnbParticleEmitterClass.ExtractOrientation(EnbMatrix3D.Identity));
        var z = EnbMatrix3D.Identity;
        z.M11 = 0f; z.M12 = -1f; z.M21 = 1f; z.M22 = 0f;
        float r = MathF.Sqrt(1f + 1f);
        float f = 0.5f / r;
        Assert.Equal(new Quaternion(0f, 0f, 2f * f, r * 0.5f), EnbParticleEmitterClass.ExtractOrientation(z));
        var x = EnbMatrix3D.Identity;
        x.M22 = -1f; x.M33 = -1f;
        Assert.Equal(new Quaternion(1f, 0f, 0f, 0f), EnbParticleEmitterClass.ExtractOrientation(x));
        var zero = default(EnbMatrix3D);
        var q = EnbParticleEmitterClass.ExtractOrientation(zero);
        Assert.Equal(new Quaternion(0.5f, 0f, 0f, 0f), q);
    }

    [Fact]
    public void BoundsAreThePointAndTheTranslationCopiesQuietNaNs()
    {
        var e = Make();
        e.SetPosition(new Vector3(7f, 8f, 9f));
        e.UpdateCachedBoundingVolumes();
        Assert.Equal(new Vector3(7f, 8f, 9f), e.Sphere.Center);
        Assert.Equal(0f, e.Sphere.Radius);
        Assert.Equal(new Vector3(7f, 8f, 9f), e.Box.Center);
        Assert.Equal(Vector3.Zero, e.Box.Extent);
        Assert.Equal(0x2000u, (uint)e.Bits & 0x2000u);
        var sphere = new EnbSphereClass { Center = Vector3.One, Radius = 3f };
        e.GetObjectSphere(ref sphere);
        Assert.Equal(0f, sphere.Radius);
        Assert.Equal(Vector3.Zero, sphere.Center);
        var box = new EnbAABoxClass { Center = Vector3.One, Extent = Vector3.One };
        e.GetObjectBox(ref box);
        Assert.Equal(Vector3.Zero, box.Extent);

        e.Transform.M14 = BitConverter.UInt32BitsToSingle(0x7F800001);
        e.UpdateCachedBoundingVolumes();
        Assert.Equal(0x7FC00001u, BitConverter.SingleToUInt32Bits(e.Sphere.Center.X));
        e.Restart();
        Assert.Equal(0x7FC00001u, BitConverter.SingleToUInt32Bits(e.PrevOrig.X));
    }

    [Fact]
    public void ScaleTransformAndSmallSlots()
    {
        var e = Make(follows: true);
        e.Scale(2f);
        Assert.Equal(new Vector3(2f * (1000f * Milli), 2f * (2000f * Milli), 2f * (3000f * Milli)), e.BaseVel);
        Assert.Equal(2f * (500f * Milli), e.OutwardVel);
        Assert.Equal(2f * 2f, ((EnbSolidSphereRandomizer)e.PosRand!).Radius);
        var m = EnbMatrix3D.Identity;
        m.M14 = 3f;
        e.SetTransform(m);
        Assert.Equal(3f, e.Buffer!.Transform.M14);
        e.SetPosition(new Vector3(1f, 1f, 1f));
        Assert.Equal(1f, e.Buffer.Transform.M34);
        var g = Make();
        g.SetPosition(new Vector3(1f, 1f, 1f));
        Assert.Equal(0f, g.Buffer!.Transform.M34);
        e.SetLodBias(-1f);
        Assert.Equal(0f, e.Buffer.LodBias);
        Assert.Equal(0, e.GetUserType());
        Assert.Null(e.GetUserString());
        Assert.False(e.IsComplete());
    }
}
