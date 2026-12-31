using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbLitSceneTests
{
    private const EnbRenderObjBits Shown = EnbRenderObjBits.Visible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;

    private sealed class Probe : EnbRenderObjClass
    {
        public readonly List<EnbLightEnvironmentClass> Seen = [];
        public Probe() { Bits = Shown; }
        public override void Render(ref EnbRenderInfoClass rinfo) => Seen.Add(rinfo.LightEnvironment);
        public override EnbRenderObjClass Clone() => new Probe();
        public override int GetClassId() => -1;
    }

    private static (EnbLitScene Scene, EnbDX8Wrapper Dx8, EnbRenderInfoClass Info) Setup()
    {
        var scene = new EnbLitScene { VisibilityChecked = true };
        return (scene, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, new EnbRenderInfoClass(new EnbCameraClass()));
    }

    [Fact]
    public void TheConstructorBuildsTheDefaultLightEnvironmentAndAnEmptyMap()
    {
        var scene = new EnbLitScene();
        Assert.Equal(0x10001, scene.GetClassId());
        Assert.Equal(0.5f, scene.FillIntensity);
        Assert.Equal(Vector3.Zero, scene.ObjectAmbient);
        Assert.Equal(193, scene.Environments.BucketCount);
        Assert.Equal(0, scene.Environments.Count);
        Assert.Equal(1000000f, scene.DefaultLight!.AttenuationStart);
        Assert.Equal(1000000f, scene.DefaultLight.AttenuationEnd);
        Assert.Equal(new Vector3(1f, 1f, 1f), scene.DefaultLight.Ambient);
        Assert.Equal(Vector3.Zero, scene.DefaultLight.Diffuse);
        Assert.Equal(Vector3.Zero, scene.DefaultEnvironment!.ObjectPosition);
    }

    [Fact]
    public void TheHashPrimesAreRetailsLowerBound()
    {
        var primes = EnbStlHashPrimes.Installed;
        Assert.Equal(193u, primes.LitSceneBucketCount(100));
        Assert.Equal(53u, primes.LitSceneBucketCount(0));
        Assert.Equal(389u, primes.NextPrime(194));
        Assert.Equal(97u, primes.NextPrime(97));
        Assert.Equal(0xFFFFFFFBu, primes.NextPrime(0xFFFFFFFF));
    }

    [Fact]
    public void AnObjectWithoutAnEnvironmentRendersWithTheDefaultOne()
    {
        var (scene, dx8, info) = Setup();
        var probe = new Probe();
        scene.AddRenderObject(probe);
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(scene.DefaultEnvironment, Assert.Single(probe.Seen));
        Assert.Equal(scene.DefaultEnvironment, info.LightEnvironment);
    }

    [Fact]
    public void AnObjectWithAnEnvironmentHasItResetAtItsPositionAndFilledFromTheSceneLights()
    {
        var (scene, dx8, info) = Setup();
        var probe = new Probe();
        var m = EnbMatrix3D.Identity;
        m.M14 = 3f;
        m.M24 = -4f;
        m.M34 = 5f;
        probe.SetTransform(m);
        scene.AddRenderObject(probe);
        scene.CreateEnvironment(probe);
        scene.SetObjectAmbient(new Vector3(0.25f, 0.5f, 0.75f));
        scene.SetFillIntensity(0f);
        var light = new EnbLightClass(1) { Diffuse = new Vector3(1f, 0.5f, 0.25f) };
        scene.Register(light, 1);
        scene.CustomizedRender(ref info, dx8);
        var environment = Assert.Single(probe.Seen);
        Assert.False(environment.IsNull);
        Assert.NotEqual(scene.DefaultEnvironment, environment);
        Assert.Equal(scene.Environments.FindValue(probe), environment);
        Assert.Equal(new Vector3(3f, -4f, 5f), environment.ObjectPosition);
        Assert.Equal(0f, environment.FillIntensity);
        Assert.Equal(1, environment.Count);
        var expected = new EnbLightEnvironmentClass();
        expected.Reset(new Vector3(3f, -4f, 5f), new Vector3(0.25f, 0.5f, 0.75f));
        expected.AddLight(light);
        Assert.Equal(expected.Ambient, environment.Ambient);
        Assert.Equal(expected.Entries[0].Diffuse, environment.Entries[0].Diffuse);
    }

    [Fact]
    public void TheLitSceneLeavesTheDeviceLightSlotsAlone()
    {
        var (scene, dx8, info) = Setup();
        scene.Register(new EnbLightClass(0), 1);
        dx8.Dirty = 0;
        scene.CustomizedRender(ref info, dx8);
        Assert.False(dx8.LightEnabled(0));
        Assert.Equal((EnbDX8DirtyMask)0, dx8.Dirty & (EnbDX8DirtyMask)0x3C);
    }

    [Fact]
    public void CreateSetsTheFillIntensityAndCreatingAgainReplacesTheValue()
    {
        var scene = new EnbLitScene();
        var probe = new Probe();
        scene.CreateEnvironment(probe);
        var first = scene.Environments.FindValue(probe);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x3F28F5C3u), first.FillIntensity);
        scene.CreateEnvironment(probe);
        Assert.Equal(1, scene.Environments.Count);
        Assert.NotEqual(first, scene.Environments.FindValue(probe)); // the new one is made before the old one goes
    }

    [Fact]
    public void TheMapGrowsToTheNextPrimeAndKeepsEveryEntry()
    {
        var scene = new EnbLitScene();
        var probes = new Probe[194];
        for (int i = 0; i < probes.Length; i++)
        {
            probes[i] = new Probe();
            scene.CreateEnvironment(probes[i]);
        }
        Assert.Equal(389, scene.Environments.BucketCount);
        Assert.Equal(194, scene.Environments.Count);
        foreach (var probe in probes) Assert.False(scene.Environments.FindValue(probe).IsNull);
    }

    [Fact]
    public void RemoveErasesTheObjectsEnvironmentAndAnAddLinksOnce()
    {
        var scene = new EnbLitScene();
        var probe = new Probe();
        int refs = probe.RefCount;
        scene.AddRenderObject(probe);
        scene.AddRenderObject(probe);
        Assert.Equal(refs + 1, probe.RefCount);
        scene.CreateEnvironment(probe);
        scene.RemoveRenderObject(probe);
        Assert.Equal(0, scene.Environments.Count);
        Assert.Null(scene.Environments.Find(probe));
        scene.EraseEnvironment(probe);
        Assert.Equal(0, scene.Environments.Count);
    }
}
