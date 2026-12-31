using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frames of the types 0x1C (0070E850, 0070E750) and 0x18 (0070E4E0, 0070E150).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMissileObjectFrameTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly Action<uint, uint, int>? _savedReport = EnbClientGameObject.ReportAssertionFailure;
    private readonly List<int> _lines = [];
    private readonly World _client;
    private readonly IDisposable _jets = EnbTestJets.Make();

    public EnbMissileObjectFrameTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-7]\nMount0=0\nMount1=2\nMount2=1\n");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new() { FrameTime = 1000 };
    }

    public void Dispose()
    {
        _client.Destroy();
        _jets.Dispose();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.ReportAssertionFailure = _savedReport;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private sealed class World : EnbClientBase;

    /// <summary>Three bones, each at rest somewhere, with what they are turned by behind it, as a captured pivot has it.</summary>
    private sealed class Body : EnbRenderObjClass
    {
        public readonly EnbMatrix3D[] Rest = [EnbMatrix3D.Identity, EnbMatrix3D.Identity, EnbMatrix3D.Identity];
        public readonly EnbMatrix3D[] Turn = [EnbMatrix3D.Identity, EnbMatrix3D.Identity, EnbMatrix3D.Identity];
        public int Turned;
        public bool? World;
        public override int GetClassId() => 0x17;
        public override EnbRenderObjClass Clone() => new Body();
        public override EnbMatrix3D GetBoneTransform(int index) => EnbMatrix3D.MultiplyTransform(Transform, EnbMatrix3D.MultiplyTransform(Rest[index], Turn[index]));
        public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation)
        {
            Turn[index] = transform;
            World = worldTranslation;
            Turned++;
        }
    }

    private EnbClientGameObject Add(uint id, byte type, Vector3 place, EnbRenderObjClass? robj = null)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        obj.LoadMountTable(7);
        if (robj != null)
        {
            obj.SetRenderObj(robj, 7, 1f);
            robj.ReleaseRef();
        }
        Place(obj, place);
        _client.AddGameObject(obj);
        // An object without AuxData: 00B95210, at most once for each, and nothing else.
        Assert.True(_lines.Count == 0 || _lines is [0x27], string.Join(' ', _lines));
        _lines.Clear();
        return obj;
    }

    private static void Place(EnbClientGameObject obj, Vector3 place)
    {
        var data = new EnbConstantPositionalData { Position = place, Orientation = Quaternion.Identity };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbFixedPositionState.New(&data);
    }

    private static EnbMatrix3D Placed(Quaternion turn, Vector3 at)
    {
        var m = EnbMatrix3D.FromQuaternion(Quaternion.Normalize(turn));
        (m.M14, m.M24, m.M34) = (at.X, at.Y, at.Z);
        return m;
    }

    private static Vector3 Axis(in EnbMatrix3D m, int k) => k == 0 ? new(m.M11, m.M21, m.M31) : k == 1 ? new(m.M12, m.M22, m.M32) : new(m.M13, m.M23, m.M33);
    private static Vector3 At(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    [Fact]
    public void ItsBoneComesRoundToTheTarget()
    {
        var random = new Random(20261222);
        float Any(float range) => (random.NextSingle() - 0.5f) * 2f * range;
        var target = Add(2, 0, default);
        int turned = 0, kept = 0, slow = 0;
        for (uint i = 0; i < 1500; i++)
        {
            var body = new Body();
            var ship = Add(1000 + i, 0, default, body);
            var turret = (EnbClientGameObjectType1C)Add(5000 + i, 0x1C, default);
            Assert.True(ship.MoveOnto(turret, 1));
            Assert.Equal(2, turret.HolderSlot);
            turret.AimAt(2);
            void Move()
            {
                body.Rest[2] = Placed(new(Any(1), Any(1), Any(1), Any(1)), new(Any(20), Any(20), Any(20)));
                body.Transform = Placed(new(Any(1), Any(1), Any(1), Any(1)), new(Any(500), Any(500), Any(500)));
                Place(target, new(Any(900), Any(900), Any(900)));
            }
            Vector3 Way() => Vector3.Normalize(target.GetPosition() - At(EnbMatrix3D.MultiplyTransform(body.Transform, body.Rest[2])));
            Move();
            var way = Way();
            float front = Vector3.Dot(way, Axis(EnbMatrix3D.MultiplyTransform(body.Transform, body.Rest[2]), 0));
            turret.Process();
            // Only to the half in front of the bone at rest.
            if (MathF.Abs(front) > 0.001f) Assert.Equal(front > 0f ? 1 : 0, body.Turned);
            if (body.Turned == 0)
            {
                kept++;
                Assert.Equal(EnbMatrix3D.Identity, turret.Turned);
                continue;
            }
            // The first time it is there at once.
            turned++;
            var bone = body.GetBoneTransform(2);
            Assert.True(Vector3.Distance(way, Axis(bone, 0)) < 0.002f, $"{i}: {way} {Axis(bone, 0)}");
            float flat = new Vector2(turret.Turned.M11, turret.Turned.M21).Length();
            Assert.Equal((flat, flat, 0f), (Axis(turret.Turned, 1).Length(), turret.Turned.M33 / flat, turret.Turned.M32), new Near());
            Assert.True(MathF.Abs(Vector3.Dot(Axis(bone, 1), Axis(bone, 0))) < 0.002f && MathF.Abs(Vector3.Dot(Axis(bone, 2), Axis(bone, 0))) < 0.002f);
            Assert.True(Vector3.Dot(Vector3.Cross(Axis(turret.Turned, 0), Axis(turret.Turned, 1)), Axis(turret.Turned, 2)) > 0f);
            Assert.Equal((turret.Turned, false, target.GetPosition()), (body.Turn[2], body.World, turret.AimedAt));
            Assert.Equal((EnbMatrix3D.Identity, EnbMatrix3D.Identity), (body.Turn[0], body.Turn[1]));
            // Then the target goes on a little: nearer with every frame, the steeper the slower.
            Place(target, target.GetPosition() + new Vector3(Any(40), Any(40), Any(40)));
            way = Way();
            float off = Vector3.Distance(way, Axis(body.GetBoneTransform(2), 0));
            bool isSteep = flat < 0.5f || turret.Turned.M11 < 0.2f;
            for (int frame = 0; frame < 100; frame++)
            {
                turret.Process();
                float next = Vector3.Distance(way, Axis(body.GetBoneTransform(2), 0));
                Assert.True(next <= off + 0.0005f, $"{i} {frame}: {off} {next}");
                if (frame == 0 && next > 0.01f) slow++;
                off = next;
            }
            Assert.True(isSteep || off < 0.001f, $"{i}: {off}");
        }
        Assert.True(turned > 500 && kept > 500 && slow > 10, $"{turned} {kept} {slow}");
        Assert.Empty(_lines);
    }

    private sealed class Near : IEqualityComparer<(float, float, float)>
    {
        public bool Equals((float, float, float) a, (float, float, float) b)
            => MathF.Abs(a.Item1 - b.Item1) < 0.0005f && MathF.Abs(a.Item2 - b.Item2) < 0.0005f && a.Item3 == b.Item3;
        public int GetHashCode((float, float, float) a) => 0;
    }

    [Fact]
    public void TheTurnIsRetailsToTheLastBit()
    {
        var body = new Body();
        body.Rest[0] = Placed(new(0.1f, 0.2f, 0.3f, 0.9f), new(1.1f, -2.3f, 0.7f));
        var ship = Add(1, 0, default, body);
        var turret = (EnbClientGameObjectType1C)Add(3, 0x1C, default);
        var target = Add(2, 0, default);
        ship.MoveOnto(turret, 0);
        turret.AimAt(2);
        var r = body.Rest[0];
        var last = EnbMatrix3D.Identity;
        for (int i = 0; i < 40; i++)
        {
            Vector3 place = new(31.7f + i * 1.37f, 25.3f - i * 0.71f, -12.9f + i * 0.93f);
            Place(target, place);
            turret.Process();
            // By hand from the raw, 0070EA8E on, with the turn of the frame before taken off.
            last = Aim(EnbMatrix3D.MultiplyTransform(EnbMatrix3D.MultiplyTransform(r, last), last.OrthonormalInverse()), place);
            Assert.Equal((i + 1, true), (body.Turned, Bits(last).SequenceEqual(Bits(turret.Turned))));
        }

        static EnbMatrix3D Aim(EnbMatrix3D m, Vector3 place)
        {
            float a = place.X - m.M14, b = place.Y - m.M24, c = place.Z - m.M34;
            float x = m.M31 * c, y = m.M12 * a, z = m.M13 * a;
            x += m.M11 * a; x += m.M21 * b;
            y += m.M32 * c; y += m.M22 * b;
            z += m.M33 * c; z += m.M23 * b;
            float s = x * x; s += z * z; s += y * y;
            float k = EnbCollisionMath.InvSqrt(s);
            x *= k; y *= k; z *= k;
            return new EnbMatrix3D { M11 = x, M12 = -y, M13 = -(x * z), M21 = y, M22 = x, M23 = z * -y, M31 = z, M33 = x * x - -y * y };
        }
        static uint[] Bits(EnbMatrix3D t) => [.. new[] { t.M11, t.M12, t.M13, t.M21, t.M22, t.M23, t.M31, t.M32, t.M33 }.Select(BitConverter.SingleToUInt32Bits)];
    }

    [Fact]
    public void WithoutATargetOrAHolderNothingTurns()
    {
        var body = new Body();
        var ship = Add(1, 0, default, body);
        var target = Add(2, 0, new(100, 0, 0));
        var turret = (EnbClientGameObjectType1C)Add(3, 0x1C, new(5, 6, 7), new Body());
        Assert.Equal((uint.MaxValue, uint.MaxValue, -1, EnbMatrix3D.Identity, Vector3.UnitX), (turret.AimId, turret.HolderId, turret.HolderSlot, turret.Turned, turret.AimedAt));
        // It does not move by itself either.
        turret.Process();
        Assert.Equal(EnbMatrix3D.Identity, turret.RenderObject!.Transform);
        turret.AimAt(2);
        turret.Process();
        Assert.Empty(_lines);
        ship.MoveOnto(turret, 1);
        turret.AimAt(uint.MaxValue);
        turret.Process();
        turret.AimAt(77);
        turret.Process();
        Assert.Equal((0, 0), (body.Turned, _lines.Count));
        turret.AimAt(2);
        turret.Process();
        Assert.Equal((1, new Vector3(100, 0, 0)), (body.Turned, turret.AimedAt));
        // Exactly in the bone, or nowhere: it stays as it is, and can turn again after it.
        var kept = turret.Turned;
        foreach (var place in new Vector3[] { default, new(0, 0, 50), new(0, 0, -50), new(float.NaN, 0, 0), new(3e19f, 0, 0) })
        {
            Place(target, place);
            turret.Process();
            Assert.Equal((1, kept), (body.Turned, turret.Turned));
        }
        Place(target, new(100, 100, 0));
        turret.Process();
        Assert.Equal(2, body.Turned);
        // Off its holder it forgets the target. A new one without a holder is reported once.
        ship.Unmount(turret, -1, -1);
        Assert.Equal((uint.MaxValue, 0u), (turret.AimId, turret.HolderId));
        _lines.Clear();
        turret.Process();
        Assert.Empty(_lines);
        turret.AimAt(2);
        for (int i = 0; i < 3; i++) turret.Process();
        Assert.Equal([0], _lines);
        turret.AimAt(2);
        turret.Process();
        Assert.Equal((2, 2), (_lines.Count, body.Turned));
    }

    [Fact]
    public void AnObjectOfType18MovesAsEveryOther()
    {
        var body = new Body();
        var obj = Add(4, 0x18, new(10, 20, 30), body);
        obj.Process();
        Assert.Equal(new Vector3(10, 20, 30), At(body.Transform));
    }

    [Fact]
    public void AHundredOfThemTakeNothingFromTheHeap()
    {
        var turrets = new EnbClientGameObjectType1C[100];
        var target = Add(2, 0, new(100, 0, 0));
        for (uint i = 0; i < 100; i++)
        {
            var ship = Add(100 + i, 0, default, new Body());
            turrets[i] = (EnbClientGameObjectType1C)Add(300 + i, 0x1C, default);
            ship.MoveOnto(turrets[i], (int)(i % 3));
            turrets[i].AimAt(2);
        }
        long before = 0;
        for (int frame = 0; frame < 100; frame++)
        {
            if (frame == 30) before = GC.GetAllocatedBytesForCurrentThread();
            foreach (var turret in turrets) turret.Process();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(new Vector3(100, 0, 0), turrets[99].AimedAt);
        Assert.Equal(100f, target.GetPosition().X);
    }
}
