using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 7 LinearRandomSeekEffect (006EB590 / 006F1760, vtable 00B00560: 006F1A60, 006F1AD0; 006F1C40) and
/// its linear curve (008D3AD0, vtable 00B005AC: 008D4210, 008D3E40, 008D3F80).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLinearSeekEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-91]\nEffectClass=LinearRandomSeekEffect\nBaseAssetID=12\nDuration=2\nChangeTime=0.5\nTimeToChange=0.2\nDistance=2\nUnaryNextLinkToRObj=1\n";

    private static readonly float Scale = BitConverter.UInt32BitsToSingle(0x30C90FDB);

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

    private static void ResetRandom()
    {
        EnbLinearRandomSeekEffect.KnotRandom.Seed = 0;
        EnbLinearRandomSeekEffect.KnotRandom.Index = 0;
    }

    private static void AssertKey(EnbLinearCurve3DClass curve, int i, Vector3 point, float time)
        => Assert.Equal((point, time), (curve.Keys[i].Point, curve.Keys[i].Time));

    [Fact]
    public void ClassSevenHoldsAndMovesBetweenRandomKnots()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        ResetRandom();
        try
        {
            var e = Assert.IsType<EnbLinearRandomSeekEffect>(
                EnbEffectFactory.CreateEffectFromDefinition(91, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
            Assert.Equal((2000u, 500u, 200u, 2f), (e.Duration, e.ChangeTime, e.TimeToChange, e.Distance));
            Assert.Equal(0x100u | 0x4000u, e.Flags & 0x1C180u);
            // 006F1C40 by hand: n = 2000 / 500 + 1 = 5; q = (2000 - FILD 5 * FILD 200) / (5 - 1) = 250, not below 0.05:
            // i = 1 / 2000, k = i * FILD 200, s = i * 250; keys 0@0, then per word (f, y, z)@f * 2000 and (f + s, y,
            // z)@(f + s) * 2000 with f starting at k and stepping by s + k; (1, 0, 0)@2000.
            float i = 1f / 2000f;
            float k = (float)((double)i * 200.0);
            float s = i * 250f;
            Assert.Equal((0.1f, 0.125f), (k, s));
            var curve = e.Curve;
            Assert.Equal(8, curve.Keys.ActiveCount);
            AssertKey(curve, 0, Vector3.Zero, 0f);
            float f = k;
            for (int w = 0; w < 3; w++)
            {
                float a = EnbX87.MulI32(EnbRandom3Class.Word(0, w), Scale);
                float y = (float)Math.Sin(a) * 2f;
                float z = EnbX87.MulToFloat(Math.Cos(a), 2f);
                AssertKey(curve, 1 + 2 * w, new Vector3(f, y, z), f * 2000f);
                float g = f + s;
                AssertKey(curve, 2 + 2 * w, new Vector3(g, y, z), g * 2000f);
                f = g + k;
            }
            AssertKey(curve, 7, new Vector3(1f, 0f, 0f), 2000f);
            Assert.Equal(3, EnbLinearRandomSeekEffect.KnotRandom.Index);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void TheChecksClampAndANegativeGapSpacesTheKnotsEvenly()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        ResetRandom();
        try
        {
            var e = new EnbLinearRandomSeekEffect(new Client(0), 1, 0, 600, 0, new EnbNullRenderObjClass("NULL"), 50, 50, float.NaN);
            Assert.Equal([0x134, 0x138, 0x13C], fails);
            Assert.Equal((100u, 100u, 0f), (e.ChangeTime, e.TimeToChange, e.Distance));
            // n = 600 / 100 + 1 = 7; q = (600 - 700) / 6 is below 0.05: step = 1 / 6, five knots at f * 600.
            float step = 1f / 6f;
            var curve = e.Curve;
            Assert.Equal(7, curve.Keys.ActiveCount);
            float f = step;
            for (int w = 0; w < 5; w++)
            {
                float a = EnbX87.MulI32(EnbRandom3Class.Word(0, w), Scale);
                AssertKey(curve, 1 + w, new Vector3(f, EnbX87.MulToFloat(Math.Sin(a), 0f), EnbX87.MulToFloat(Math.Cos(a), 0f)), f * 600f);
                f = f + step;
            }
            AssertKey(curve, 6, new Vector3(1f, 0f, 0f), 600f);
            // SetDuration 006F1A60 clears and rebuilds: 1000 / 100 + 1 = 11 keys, q = (1000 - 1100) / 10 still below.
            e.SetDuration(1000);
            Assert.Equal(11, curve.Keys.ActiveCount);
            Assert.Equal(5 + 9, EnbLinearRandomSeekEffect.KnotRandom.Index);
        }
        finally
        {
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
    }

    [Fact]
    public void AShortDurationScalesTheDistance()
    {
        ResetRandom();
        var e = new EnbLinearRandomSeekEffect(new Client(0), 1, 0, 600, 0, new EnbNullRenderObjClass("NULL"), 500, 100, 3f);
        // 600 below 2 * 500: n = 3, r = (600 / FILD 1000) * 3; q = (600 - 300) / 2 = 150: k = (1 / 600) * 100, s = (1 /
        // 600) * 150; keys 0@0, (k, y, z)@k * 600, (k + s, y, z)@(k + s) * 600, (1, 0, 0)@600.
        float r = EnbX87.DivByU32(600f, 1000) * 3f;
        float i = 1f / 600f;
        float k = EnbX87.MulU32(100, i);
        float s = i * 150f;
        float a = EnbX87.MulI32(EnbRandom3Class.Word(0, 0), Scale);
        float y = (float)Math.Sin(a) * r;
        float z = EnbX87.MulToFloat(Math.Cos(a), r);
        Assert.Equal(4, e.Curve.Keys.ActiveCount);
        AssertKey(e.Curve, 1, new Vector3(k, y, z), k * 600f);
        AssertKey(e.Curve, 2, new Vector3(k + s, y, z), (k + s) * 600f);
        AssertKey(e.Curve, 3, new Vector3(1f, 0f, 0f), 600f);
    }

    [Fact]
    public void TheLinearCurveInterpolatesByHand()
    {
        var c = new EnbLinearCurve3DClass();
        Assert.Equal(0, c.AddKey(new Vector3(0f, 0f, 0f), 0f));
        Assert.Equal(1, c.AddKey(new Vector3(4f, 0f, 8f), 4f));
        Assert.Equal(1, c.AddKey(new Vector3(2f, 4f, 0f), 2f));
        // 008D4210: u = (1 - 0) / (2 - 0) = 0.5 -> (2, 4, 0) * 0.5; u = (3 - 2) / (4 - 2) = 0.5 -> (2, -4, 8) * 0.5 + (2, 4, 0).
        c.Evaluate(1f, out var p);
        Assert.Equal(new Vector3(1f, 2f, 0f), p);
        c.Evaluate(3f, out p);
        Assert.Equal(new Vector3(3f, 2f, 4f), p);
        c.Evaluate(2f, out p);
        Assert.Equal(new Vector3(2f, 4f, 0f), p);
        c.Evaluate(-1f, out p);
        Assert.Equal(Vector3.Zero, p);
        c.Evaluate(float.NaN, out p);
        Assert.Equal(Vector3.Zero, p);
        c.Evaluate(4f, out p);
        Assert.Equal(new Vector3(4f, 0f, 8f), p);
        c.ClearKeys();
        Assert.Equal(0, c.Keys.ActiveCount);
    }

    [Fact]
    public void UpdatePlacesTheObjectOnTheCurve()
    {
        ResetRandom();
        var e = new EnbLinearRandomSeekEffect(new Client(1500), 1, 1000, 1000, 0, new EnbNullRenderObjClass("NULL"), 500, 100, 0f);
        e.SetTargetPoint(new Vector3(10f, 0f, 0f));
        e.Update();
        // Distance 0: every knot on the X axis; P = curve(500), L = 10; 0082ECB0 of (10, 0, 0) leaves only M11 =
        // 10 * 00447C40(100) on the X row, so the translation is (M11 * (10 * P.x), 0, 0).
        e.Curve.Evaluate(500f, out var cp);
        float ux = 10f * EnbCollisionMath.InvSqrt(100f);
        Assert.Equal(new Vector3(ux * (10f * cp.X), 0f, 0f), e.GetPosition());
    }
}
