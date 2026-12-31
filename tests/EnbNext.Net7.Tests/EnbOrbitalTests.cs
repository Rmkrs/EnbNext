using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>OrbitalObject::Update 004F2CB0, OrbitalManager::Update 004F45A0, 004F5090 and the line / sphere cast
/// 008C9370.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOrbitalTests
{
    // The splines of a client that finds no file of them: what a packet (0x38) brings is all it has.
    private sealed unsafe class Db : IDisposable
    {
        private readonly IEnbFileFactory? _files = EnbClientGameObject.Files;
        private readonly EnbPacketTestClient _client;

        public Db()
        {
            EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
            _client = new EnbPacketTestClient();
        }

        public void Take(byte[] spline)
        {
            fixed (byte* data = spline) _client.Splines->ApplyPacket(data, spline.Length);
        }

        public void Look(string name, ref EnbSplineCurve? r, ref EnbSplineCurve? g, ref EnbSplineCurve? b) => Assert.True(EnbSplineCurve.LookupRgb(_client.Splines, name, ref r, ref g, ref b));

        public void Dispose()
        {
            _client.Dispose();
            EnbClientGameObject.Files = _files;
        }
    }

    private sealed class Client : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => false;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class View(IEnbSceneClass? scene) : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => scene;
        public int GetSectorNumber() => 1060;
    }

    private static void Rgb(Db db, string name, Vector3 value)
    {
        foreach (var (channel, v) in new[] { ('R', value.X), ('G', value.Y), ('B', value.Z) })
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((ushort)1);
            writer.Write(EnbCRC.CString(name + "_" + channel));
            writer.Write((byte)3); writer.Write((byte)0); writer.Write(1u); writer.Write(v); writer.Write(.5f);
            db.Take(stream.ToArray());
        }
    }

    private static EnbRenderObjClass Camera(Vector3 p)
    {
        var camera = new EnbNullRenderObjClass("CAMERA");
        camera.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = p.X, M24 = p.Y, M34 = p.Z });
        return camera;
    }

    private static EnbOrbitalObject Orbital(string name, float distance, float rx, float rz, float start, float orbits)
        => new() { RenderObject = new EnbNullRenderObjClass(name), Distance = distance, Rx = rx, Rz = rz, StartAngle = start, OrbitsPerHour = orbits };

    private static void Emitter(EnbOrbitalObject o, Db db, string light, string sky)
    {
        o.EmitsLight = true;
        db.Look(light, ref o.LightIntensityR, ref o.LightIntensityG, ref o.LightIntensityB);
        db.Look(sky, ref o.SkyIntensityR, ref o.SkyIntensityG, ref o.SkyIntensityB);
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 0f, 0f)]
    [InlineData(0.25f, 0.5f, 0.1f, 0.3f, 1.75f)]
    [InlineData(-0.4f, 1.2f, 0.9f, 2.5f, 13f)]
    public void UpdateRotatesByRzRxAndMinusTheAngleAndPlacesAtTheDistance(float rx, float rz, float start, float orbits, float hours)
    {
        var orbital = Orbital("SUN01", 1000f, rx, rz, start, orbits);
        var camera = Camera(new(10, 20, 30));
        orbital.Update(camera, hours);
        // The angle as the port rounds it (float steps), so the check is of the rotation, not of the angle's rounding.
        float af = hours * orbits; af = af + af; af = af + start; af = af * MathF.PI;
        double a = af, x = rx * Math.PI, z = rz * Math.PI;
        // R = Rz * Rx * B(-A) with B rotating columns 0 and 2; the direction is -column 2.
        double cz = Math.Cos(z), sz = Math.Sin(z), cx = Math.Cos(x), sx = Math.Sin(x), c = Math.Cos(-a), s = Math.Sin(-a);
        double[,] r1 = { { cz, -sz * cx, sz * sx }, { sz, cz * cx, -cz * sx }, { 0, sx, cx } };
        var col0 = new double[3]; var col2 = new double[3];
        for (int i = 0; i < 3; i++) { col0[i] = c * r1[i, 0] - s * r1[i, 2]; col2[i] = s * r1[i, 0] + c * r1[i, 2]; }
        Assert.Equal(-col2[0], orbital.DirectionX, 5);
        Assert.Equal(-col2[1], orbital.DirectionY, 5);
        Assert.Equal(-col2[2], orbital.DirectionZ, 5);
        var m = orbital.RenderObject!.Transform;
        Assert.Equal(1000f * orbital.DirectionX + 10f, m.M14);
        Assert.Equal(1000f * orbital.DirectionY + 20f, m.M24);
        Assert.Equal(30f + 1000f * orbital.DirectionZ, m.M34);
        Assert.Equal(-orbital.DirectionX, m.M11);
        Assert.Equal(-orbital.DirectionZ, m.M31);
        Assert.Equal(col0[0], m.M13, 5);
        Assert.Equal(col0[1], m.M23, 5);
        Assert.Equal(col0[2], m.M33, 5);
        // Column 1 = column 0 x -direction.
        Assert.Equal(m.M23 * m.M31 - m.M33 * m.M21, m.M12);
        Assert.Equal(0f, orbital.Elevation);
    }

    [Fact]
    public void AnEmitterSamplesItsCurvesAtTheElevationAndClampsTheHorizonFactorOnlyAbove()
    {
        using var db = new Db();
        Rgb(db, "L", new(0.5f, 0.25f, 2f));
        Rgb(db, "S", new(1f, 2f, 3f));
        // RX = 1 turns the direction to +Z: elevation pi/2 - acos(1) = pi/2.
        var sun = Orbital("SUN01", 1000f, 1f, 0f, 0f, 0f);
        Emitter(sun, db, "L", "S");
        sun.LightRadius = 0.05f;
        sun.Update(Camera(Vector3.Zero), 0f);
        float elevation = sun.Elevation;
        Assert.Equal((float)(Math.PI / 2 - Math.Acos(sun.DirectionZ)), elevation, 6);
        Assert.Equal(elevation * BitConverter.UInt32BitsToSingle(0x3EA2F983) + 0.5f, sun.SplineTime);
        Assert.Equal(new Vector3(0.5f, 0.25f, 2f), new Vector3(sun.LightR, sun.LightG, sun.LightB));
        Assert.Equal(new Vector3(1f, 2f, 3f), new Vector3(sun.SkyR, sun.SkyG, sun.SkyB));
        Assert.Equal(1f, sun.HorizonFactor);
        // Below the horizon: (e + r) / (r + r) unclamped, here negative.
        var low = Orbital("SUN01", 1000f, 0f, 0f, 0f, 0f);
        Emitter(low, db, "L", "S");
        low.LightRadius = 0.05f;
        low.Update(Camera(Vector3.Zero), 0f);
        Assert.Equal((low.Elevation + 0.05f) / (0.05f + 0.05f), low.HorizonFactor);
        Assert.True(low.HorizonFactor < 0f);
    }

    [Fact]
    public void CastLineSphereReturnsTheEntryFractionAndNormal()
    {
        var ray = new EnbLineSegClass { P0 = new(0, 0, 0), P1 = new(10, 0, 0), Delta = new(10, 0, 0), Direction = new(1, 0, 0), Length = 10 };
        var sphere = new EnbSphereClass { Center = new(5, 0, 0), Radius = 1 };
        var result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
        Assert.True(EnbCollisionMath.CastLineSphere(ray, sphere, ref result));
        Assert.Equal(0.4f, result.Fraction);
        Assert.Equal(new Vector3(-1, 0, 0), result.Normal);
        Assert.Equal(new Vector3(4, 0, 0), result.ContactPoint);
        // Not nearer than the fraction already held: no hit.
        Assert.False(EnbCollisionMath.CastLineSphere(ray, sphere, ref result));
        // Starting inside: the exit (s + t) / length.
        var inside = new EnbCastResultStruct { Fraction = 1f };
        var fromCentre = ray with { P0 = new(5, 0, 0) };
        Assert.True(EnbCollisionMath.CastLineSphere(fromCentre, sphere, ref inside));
        Assert.Equal(0.1f, inside.Fraction);
        // Missed.
        var miss = new EnbCastResultStruct { Fraction = 1f };
        Assert.False(EnbCollisionMath.CastLineSphere(ray, sphere with { Center = new(5, 3, 0) }, ref miss));
        Assert.Equal(1f, miss.Fraction);
    }

    private static EnbOrbitalManager Manager(Db db)
    {
        var manager = new EnbOrbitalManager(new Client(), new View(new EnbSimpleSceneClass()), EnbRetailIniDocument.Parse(""));
        db.Look("SkyC", ref manager.SkyColorR, ref manager.SkyColorG, ref manager.SkyColorB);
        db.Look("LightC", ref manager.LightColorR, ref manager.LightColorG, ref manager.LightColorB);
        return manager;
    }

    [Fact]
    public void ManagerUpdatePicksTheDominantEmitterSumsAndClamps()
    {
        using var db = new Db();
        Rgb(db, "SkyC", new(0.5f, 1f, 4f));
        Rgb(db, "LightC", new(1f, 0.5f, 0.25f));
        Rgb(db, "A", new(2f, 0f, 0f));
        Rgb(db, "B", new(0f, 1f, 0f));
        Rgb(db, "S", new(0.25f, 0.25f, 0.25f));
        var manager = Manager(db);
        var a = Orbital("SUN01", 1000f, 0.25f, 0f, 0f, 0f); Emitter(a, db, "A", "S"); a.PhasePerHour = 1f;
        var b = Orbital("SUN02", 1000f, 0.3f, 0.5f, 0f, 0f); Emitter(b, db, "B", "S"); b.PhasePerHour = 1f;
        var rock = Orbital("ROCK", 500f, 0f, 0f, 0f, 0f);
        manager.Orbitals.AddRange([a, b, rock]);
        manager.Update(Camera(Vector3.Zero), 0f, false);
        Assert.True(manager.Flag4C);
        // Null objects have no extent: nothing is blocked.
        Assert.Equal(1f, a.Unoccluded);
        Assert.Equal(1f, a.HorizonFactor);
        // A's strength 4 beats B's 1: A is dominant, its light colour LIGHTCOLOR x intensity clamped.
        Assert.Equal(new Vector3(1f, 0f, 0f), new Vector3(manager.DominantLightR, manager.DominantLightG, manager.DominantLightB));
        Assert.Equal(new Vector3(a.DirectionX, a.DirectionY, a.DirectionZ),
            new Vector3(manager.DominantDirectionX, manager.DominantDirectionY, manager.DominantDirectionZ));
        Assert.Equal(a.Elevation, manager.DominantElevation);
        Assert.Equal(a.LightRadius, manager.DominantLightRadius);
        // Sky: (0.5, 1, 4) x 0.25 from both emitters: (0.25, 0.5, 2 -> 1).
        Assert.Equal(new Vector3(0.25f, 0.5f, 1f), new Vector3(manager.SkySumR, manager.SkySumG, manager.SkySumB));
        // Light: A (2, 0, 0) + B (0, 0.5, 0), clamped.
        Assert.Equal(new Vector3(1f, 0.5f, 0f), new Vector3(manager.LightSumR, manager.LightSumG, manager.LightSumB));
        Assert.Equal(1f, manager.GetUnoccluded(a.RenderObject));
        Assert.Equal(1f, manager.GetUnoccluded(new EnbNullRenderObjClass("OTHER")));
        b.Unoccluded = 0.25f;
        Assert.Equal(0.25f, manager.GetUnoccluded(b.RenderObject));
    }

    [Fact]
    public void ABlockedSampleCountsAgainstTheEmitter()
    {
        using var db = new Db();
        Rgb(db, "SkyC", new(1f)); Rgb(db, "LightC", new(1f)); Rgb(db, "A", new(1f)); Rgb(db, "S", new(1f));
        var manager = Manager(db);
        var sunObject = new EnbSphereObject(new EnbSphereClass { Center = new(0, 0, -1000), Radius = 10 });
        var sun = new EnbOrbitalObject { RenderObject = sunObject, Distance = 1000f, PhasePerHour = 1f };
        Emitter(sun, db, "A", "S");
        var moon = new EnbOrbitalObject { RenderObject = new EnbSphereObject(new EnbSphereClass { Center = new(0, 0, -500), Radius = 100 }), Distance = 500f, PhasePerHour = 1f };
        manager.Orbitals.AddRange([sun, moon]);
        manager.Update(Camera(Vector3.Zero), 0f, false);
        Assert.Equal(0f, sun.Unoccluded);
        moon.RenderObject = new EnbSphereObject(new EnbSphereClass { Center = new(0, 400, -500), Radius = 100 });
        manager.Update(Camera(Vector3.Zero), 0f, false);
        Assert.Equal(1f, sun.Unoccluded);
        // With the horizon flag a negative horizon factor leaves the sun fully occluded without sampling.
        manager.Update(Camera(Vector3.Zero), 0f, true);
        Assert.Equal(sun.HorizonFactor >= 0f ? 1f : 0f, sun.Unoccluded);
    }

    [Fact]
    public void APlanetGoesThroughThePlanetSteps()
    {
        using var db = new Db();
        Rgb(db, "SkyC", new(1f)); Rgb(db, "LightC", new(1f)); Rgb(db, "A", new(1f)); Rgb(db, "S", new(1f));
        var manager = Manager(db);
        var sun = Orbital("SUN01", 1000f, 0.25f, 0f, 0f, 0f); Emitter(sun, db, "A", "S");
        var planet = Orbital("PLT03B", 800f, 0f, 0f, 0f, 0f);
        manager.Orbitals.AddRange([sun, planet]);
        // A null object named PLT03B: 0075B8F0 / 0075B7B0 reach 0075BB50, which walks its (no) sub-objects.
        manager.Update(Camera(Vector3.Zero), 0f, false);
        planet.PhasePerHour = 2f;
        manager.Update(Camera(Vector3.Zero), 0f, false);
        Assert.True(manager.Flag4C);
    }

    /// <summary>A render object whose transform does not move its fixed bounding sphere.</summary>
    private sealed class EnbSphereObject(EnbSphereClass sphere) : EnbRenderObjClass
    {
        private readonly EnbSphereClass _sphere = sphere;
        public override ref readonly EnbSphereClass GetBoundingSphere() => ref _sphere;
        public override EnbRenderObjClass Clone() => new EnbSphereObject(_sphere);
        public override int GetClassId() => 0;
    }
}
