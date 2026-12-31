using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 6 SplineRandomSeekEffect (006EB330 / 006F0FD0, vtable 00B00484: 006F1320, 006F1390; 006F1590) and
/// its Catmull-Rom spline (008D3AD0, vtable 00B004D0: 008D60F0, 008D6270, 008D6400, 008D6530, 008D57E0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSplineSeekEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-90]\nEffectClass=SplineRandomSeekEffect\nBaseAssetID=12\nDuration=2\nChangeTime=0.5\nDistance=2\nOneChange=1\n";

    private sealed class Client(uint time) : IEnbGameObjectClient
    {
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; set; } = time;
        public float ZMin10D4 => 0; public float ZMax10D8 => 0; public float XMin10DC => 0;
        public float YMin10E0 => 0; public float XMax10E4 => 0; public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => null;
    }

    private static Vector3 Knot(int index, float fraction, float distance)
    {
        // 006F1590: a = FILD 009D0250(00BE6CC8) * 00B0037C (one rounding); (f, FSIN(a) * r, FCOS(a) * r), each product
        // rounded once from the unrounded sine / cosine.
        float a = EnbX87.MulI32(EnbRandom3Class.Word(0, index), BitConverter.UInt32BitsToSingle(0x30C90FDB));
        return new Vector3(fraction, EnbX87.MulToFloat(Math.Sin(a), distance), EnbX87.MulToFloat(Math.Cos(a), distance));
    }

    [Fact]
    public void ClassSixBuildsTheRandomKnots()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        EnbSplineRandomSeekEffect.KnotRandom.Seed = 0;
        EnbSplineRandomSeekEffect.KnotRandom.Index = 0;
        try
        {
            var e = Assert.IsType<EnbSplineRandomSeekEffect>(
                EnbEffectFactory.CreateEffectFromDefinition(90, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
            Assert.Equal((2000u, 500u, 2f), (e.Duration, e.ChangeTime, e.Distance));
            // OneChange is set after 006F0FD0 built the knots: 2000 / 500 + 1 = 5 keys, step 1 / 4.
            Assert.Equal(0x100u | 0x10000u, e.Flags & 0x1C180u);
            ref var keys = ref e.Spline.Keys;
            Assert.Equal(5, keys.ActiveCount);
            Assert.Equal(5, e.Spline.Tangents.ActiveCount);
            Assert.Equal((Vector3.Zero, 0f), (keys[0].Point, keys[0].Time));
            Assert.Equal((Knot(0, 0.25f, 2f), 500f), (keys[1].Point, keys[1].Time));
            Assert.Equal((Knot(1, 0.5f, 2f), 1000f), (keys[2].Point, keys[2].Time));
            Assert.Equal((Knot(2, 0.75f, 2f), 1500f), (keys[3].Point, keys[3].Time));
            Assert.Equal((new Vector3(1f, 0f, 0f), 2000f), (keys[4].Point, keys[4].Time));
            Assert.Equal(3, EnbSplineRandomSeekEffect.KnotRandom.Index);
            // SetDuration 006F1320 clears and rebuilds; now OneChange gives 3 keys.
            e.SetDuration(4000);
            Assert.Equal(3, keys.ActiveCount);
            Assert.Equal((Knot(3, 0.5f, 2f), 2000f), (keys[1].Point, keys[1].Time));
            Assert.Equal(4000f, keys[2].Time);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void AShortDurationScalesTheDistanceAndTheChecksClamp()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        EnbSplineRandomSeekEffect.KnotRandom.Seed = 0;
        EnbSplineRandomSeekEffect.KnotRandom.Index = 0;
        try
        {
            var e = new EnbSplineRandomSeekEffect(new Client(0), 1, 0, 600, 0, new EnbNullRenderObjClass("NULL"), 50, -1f);
            Assert.Equal([200, 0xCC], fails);
            Assert.Equal((100u, 0f), (e.ChangeTime, e.Distance));
            // 600 is not below 2 * 100: 600 / 100 + 1 = 7 keys.
            Assert.Equal(7, e.Spline.Keys.ActiveCount);
            e = new EnbSplineRandomSeekEffect(new Client(0), 1, 0, 600, 0, new EnbNullRenderObjClass("NULL"), 500, 3f);
            // 600 below 1000: 3 keys, r = (600 / FILD 1000) * 3.
            Assert.Equal(3, e.Spline.Keys.ActiveCount);
            float r = EnbX87.DivByU32(600f, 1000) * 3f;
            // The first effect drew 5 words (indices 0..4).
            Assert.Equal((Knot(5, 0.5f, r), 300f), (e.Spline.Keys[1].Point, e.Spline.Keys[1].Time));
        }
        finally
        {
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
    }

    [Fact]
    public void UnorderedValuesTakeRetailsBranches()
    {
        // 006F0FD0: FLD +0xE8, FCOMP 0.0, TEST AH,0x1 -> an unordered distance (C0 set) is reported and zeroed.
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            var e = new EnbSplineRandomSeekEffect(new Client(0), 1, 0, 600, 0, new EnbNullRenderObjClass("NULL"), 100, float.NaN);
            Assert.Equal([0xCC], fails);
            Assert.Equal(0f, e.Distance);
        }
        finally
        {
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
        // 008D3E40: FLD key.time, FCOMP time, TEST AH,0x1 / JZ: the walk goes on while the key is below the time or
        // unordered, so a NaN time goes after every key and a key time NaN is passed over.
        var s = new EnbCatmullRomSpline3DClass();
        Assert.Equal(0, s.AddKey(new Vector3(1f, 0f, 0f), 1f));
        Assert.Equal(1, s.AddKey(new Vector3(2f, 0f, 0f), 2f));
        Assert.Equal(2, s.AddKey(new Vector3(3f, 0f, 0f), float.NaN));
        Assert.Equal(3, s.AddKey(new Vector3(4f, 0f, 0f), 5f));
        Assert.Equal(0, s.AddKey(new Vector3(0f, 0f, 0f), 0f));
    }

    [Fact]
    public void TheSplineEvaluatesCatmullRomByHand()
    {
        // Keys (0,0,0)@0, (0.5,1,0)@1, (1,0,0)@2. 008D57E0: out0 = (p1 - p0) * 0.25 = (0.125, 0.25, 0), in2 = (p2 - p1) *
        // 0.25 = (0.125, -0.25, 0), both * (2 * 1) / 2; in1 = out1 = (p2 - p0) * 0.5 = (0.5, 0, 0), * 2 / 2.
        var s = new EnbCatmullRomSpline3DClass();
        Assert.Equal(0, s.AddKey(new Vector3(0f, 0f, 0f), 0f));
        Assert.Equal(1, s.AddKey(new Vector3(1f, 0f, 0f), 2f));
        Assert.Equal(1, s.AddKey(new Vector3(0.5f, 1f, 0f), 1f));
        // t = 0.5 in [0, 1]: h0 = 0.5, h1 = 0.5, h2 = 0.125, h3 = -0.125.
        s.Evaluate(0.5f, out var p);
        Assert.Equal(new Vector3(0.203125f, 0.53125f, 0f), p);
        Assert.Equal(new Vector3(0.125f, 0.25f, 0f), s.Tangents[0].OutTangent);
        Assert.Equal(new Vector3(0.5f, 0f, 0f), s.Tangents[1].InTangent);
        Assert.Equal(new Vector3(0.125f, -0.25f, 0f), s.Tangents[2].InTangent);
        // d0 = -1.5, d1 = 1.5, d2 = -0.25, d3 = -0.25.
        s.EvaluateDerivative(0.5f, out var v);
        Assert.Equal(new Vector3(0.59375f, 1.4375f, 0f), v);
        s.Evaluate(-1f, out p);
        Assert.Equal(Vector3.Zero, p);
        s.Evaluate(3f, out p);
        Assert.Equal(new Vector3(1f, 0f, 0f), p);
        // Clamped to 2: interval 1 with t = 1 gives in2.
        s.EvaluateDerivative(3f, out v);
        Assert.Equal(new Vector3(0.125f, -0.25f, 0f), v);
        s.ClearKeys();
        Assert.Equal((0, 0, true), (s.Keys.ActiveCount, s.Tangents.ActiveCount, s.TangentsDirty));
    }

    [Fact]
    public void UpdatePlacesTheObjectOnTheSpline()
    {
        EnbSplineRandomSeekEffect.KnotRandom.Seed = 0;
        EnbSplineRandomSeekEffect.KnotRandom.Index = 0;
        var e = new EnbSplineRandomSeekEffect(new Client(1500), 1, 1000, 1000, 0, new EnbNullRenderObjClass("NULL"), 500, 0f);
        e.SetTargetPoint(new Vector3(10f, 0f, 0f));
        e.Update();
        // Distance 0: every knot on the X axis; P = spline(500), L = 10; 0082ECB0 of (10, 0, 0) leaves only M11 =
        // 10 * 00447C40(100) on the X row, so p = (M11 * (P.x * 10), 0, 0).
        e.Spline.Evaluate(500f, out var sp);
        float ux = 10f * EnbCollisionMath.InvSqrt(100f);
        var p = e.GetPosition();
        Assert.Equal(new Vector3(ux * (sp.X * 10f), 0f, 0f), p);
    }
}
