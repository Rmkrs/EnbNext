using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 12 ParticleJetEffect (006EC950 / 006ECC50, vtable 00B00138: vt+8 006ECFF0, vt+0x18 006ED130,
/// vt+0x1C 006ED4F0, vt+0x20 006ED650) and the emitter's 0097E2B0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbParticleJetEffectTests
{
    private static readonly float Milli = BitConverter.UInt32BitsToSingle(0x3A83126F);

    private sealed class Scene : IEnbSceneClass
    {
        public readonly List<string> Log = [];
        public void AddRef() { }
        public void ReleaseRef() { }
        public void AddRenderObject(EnbRenderObjClass obj) => Log.Add("add");
        public void RemoveRenderObject(EnbRenderObjClass obj) => Log.Add("remove");
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        /// <summary>vt+0x44: a test scene that sees every point.</summary>
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point) => 1f;
    }

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    /// <summary>An emitter with a 2 s particle age (buffer +0xB4 2000) and the base velocity v per second.</summary>
    internal static EnbParticleEmitterClass Emitter(Vector3 v) =>
        new(4f, 0, new EnbSolidSphereRandomizer(1f), v, new EnbSolidSphereRandomizer(0f), 0f, 0f,
            new EnbParticleProperty<Vector3> { Start = Vector3.One, NumKeyFrames = 1, KeyTimes = [0.5f], Values = [Vector3.Zero] },
            new EnbParticleProperty<float> { Start = 1f, NumKeyFrames = 1, KeyTimes = [1f], Values = [0f] },
            F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 2f, 0f, null, 0, 0, 0, false, 0, 0, null, false);

    private static List<int> Fails()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        return fails;
    }

    [Fact]
    public void TheConstructorTakesTheAgeTheLifetimeAndTheForwardVelocity()
    {
        var emitter = Emitter(new Vector3(3000f, 0f, 0f));
        int refs = emitter.RefCount;
        var e = new EnbParticleJetEffect(null, 5, 10, 1000, 0, emitter, -1f);
        float age = EnbX87.MulU32(2000, Milli);
        Assert.Equal(age, e.MaxAge);
        Assert.Equal(age * BitConverter.UInt32BitsToSingle(0x3EAAAAAA), e.MinLifetime);
        Assert.Equal(3000f * Milli * 1000f, e.ForwardVelocity);
        Assert.Equal(0x180u, e.Flags & 0x180u);
        Assert.Equal(refs + 1, emitter.RefCount);
        Assert.Equal(EnbMatrix3D.Identity, emitter.Transform);
        // A lifetime not below 0 stays.
        Assert.Equal(0.5f, new EnbParticleJetEffect(null, 5, 10, 1000, 0, emitter, 0.5f).MinLifetime);
    }

    [Fact]
    public void ASlowEmitterAndNoEmitterReport()
    {
        var fails = Fails();
        try
        {
            var e = new EnbParticleJetEffect(null, 5, 10, 1000, 0, Emitter(Vector3.Zero), 1f);
            Assert.Equal(BitConverter.UInt32BitsToSingle(0x3C23D70A), e.ForwardVelocity);
            var none = new EnbParticleJetEffect(null, 5, 10, 1000, 0, null, 1f);
            Assert.Equal((0f, 1f, 0u), (none.MaxAge, none.ForwardVelocity, none.Flags & 0x180u));
            none.Activate();
            none.Update();
            none.Deactivate();
            Assert.Equal([0x25, 0x12, 0x48, 0x8C, 0xA1], fails);
        }
        finally { EnbClientGameObject.ReportFailIfTriggered = null; }
    }

    [Fact]
    public void TheUpdateStretchesTheEmitterFromTheSourceToTheTarget()
    {
        var emitter = Emitter(new Vector3(1000f, 2000f, 4000f));
        var e = new EnbParticleJetEffect(null, 5, 10, 1000, 0, emitter, 1f);
        e.SetSourcePoint(new Vector3(1f, 2f, 3f));
        e.SetTargetPoint(new Vector3(1f, 2f, 13f));
        float vy = emitter.BaseVel.Y * 1000f, vz = emitter.BaseVel.Z * 1000f;
        e.Update();
        Assert.Equal(EnbMatrix3D.BuildTransformBetweenPoints(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 13f), 0f), emitter.Transform);
        float s = MathF.Sqrt(10f * 10f + 0f * 0f + 0f * 0f);
        Assert.Equal(new Vector3(s / EnbX87.MulU32(2000, Milli) * Milli, vy * Milli, vz * Milli), emitter.BaseVel);

        e.Flags |= 0x4000;
        e.Update();
        Assert.Equal(EnbMatrix3D.BuildTransformBetweenPoints(new Vector3(1f, 2f, 13f), new Vector3(1f, 2f, 3f), 0f), emitter.Transform);
    }

    [Fact]
    public void ActivationKeepsAnEmitterWhoseAgeFitsAndRebuildsOneThatDoesNot()
    {
        var scene = new Scene();
        var emitter = Emitter(new Vector3(1000f, 0f, 0f));
        var e = new EnbParticleJetEffect(null, 5, 10, 1000, 0, emitter, 0.5f);
        e.SetScene(scene);
        float fv = e.ForwardVelocity;
        // t = 2 * fv / fv = 2: within 0.8 .. 1.2 of the 2 s age, so the emitter stays.
        e.SetSourcePoint(Vector3.Zero);
        e.SetTargetPoint(new Vector3(2f * fv, 0f, 0f));
        e.Activate();
        Assert.Same(emitter, e.Emitter);
        Assert.Equal(fv * Milli, emitter.BaseVel.X);
        Assert.Equal(["add"], scene.Log);

        // A target this close gives t below MinLifetime 0.5: the definition is rebuilt with a 0.5 s age and its key
        // times scaled by 0.5 / 2.
        var e2 = new EnbParticleJetEffect(null, 5, 10, 1000, 0, Emitter(new Vector3(1000f, 0f, 0f)), 0.5f);
        e2.SetScene(scene);
        e2.SetSourcePoint(Vector3.Zero);
        e2.SetTargetPoint(new Vector3(0.01f, 0f, 0f));
        var old = e2.Emitter!;
        var expected = old.ToDefinition();
        e2.Activate();
        Assert.NotSame(old, e2.Emitter);
        Assert.Equal(500u, e2.Emitter!.Buffer!.MaxAge);
        var colour = e2.Emitter.ToDefinition().GetColorKeyframes();
        float ratio = 0.5f / EnbX87.MulU32(2000, Milli);
        Assert.Equal(ratio * expected.GetColorKeyframes().KeyTimes![0], colour.KeyTimes![0]);
    }

    [Fact]
    public void TheClosestPointIsOnTheSourceTargetSegment()
    {
        var e = new EnbParticleJetEffect(null, 5, 10, 1000, 0, Emitter(new Vector3(1000f, 0f, 0f)), 1f);
        e.SetSourcePoint(Vector3.Zero);
        e.SetTargetPoint(new Vector3(0f, 0f, 10f));
        // 008DE5C0 in the asm order: D = 10 * 00447C40(100), t = ((4 - 0) * D + 0 * 0) + 3 * 0, z = t * D + 0.
        float k = EnbCollisionMath.InvSqrt(100f);
        float dz = 10f * k;
        float t = 4f * dz + 0f * 0f + 3f * 0f;
        Assert.Equal(new Vector3(t * 0f + 0f, 0f + t * 0f, 0f + t * dz), e.FindClosestPoint(new Vector3(3f, 0f, 4f)));
        Assert.Equal(Vector3.Zero, e.FindClosestPoint(new Vector3(0f, 0f, -4f)));
        Assert.Equal(new Vector3(0f, 0f, 10f), e.FindClosestPoint(new Vector3(0f, 1f, 40f)));
    }
}
