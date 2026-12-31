using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The seek effect base 006EF910 (vtable 00B003A0), class 4 StraightSeekEffect (006EAFA0 / 006F07F0,
/// vtable 00B003EC), the 00B00238 render-object part and the 006E7D70 link slots 006E8B60 / 006E8170 / 006E8DD0
/// with 0082ECB0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStraightSeekEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-70]\nEffectClass=StraightSeekEffect\nBaseAssetID=12\nDuration=2\nUnaryNextLinkToRObj=1\n";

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

    [Fact]
    public void ClassFourMakesTheStraightSeekEffect()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        try
        {
            var e = Assert.IsType<EnbStraightSeekEffect>(
                EnbEffectFactory.CreateEffectFromDefinition(70, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
            Assert.Equal(2000u, e.Duration);
            Assert.Equal(1f / 2000f, e.InverseDuration);
            // 006F07F0 clears 0x80 and sets 0x100; UnaryNextLinkToRObj 0x4000.
            Assert.Equal(0x100u | 0x4000u, e.Flags & 0xC180u);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void AZeroDurationAssertsAndBecomesOne()
    {
        var asserts = new List<int>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, line) => asserts.Add(line);
        try
        {
            var e = new EnbStraightSeekEffect(new Client(0), 1, 0, 0, 0, new EnbNullRenderObjClass("NULL"));
            Assert.Equal([0x28], asserts);
            Assert.Equal((1u, 1f), (e.Duration, e.InverseDuration));
        }
        finally
        {
            EnbClientGameObject.ReportAssertionFailure = null;
        }
    }

    [Fact]
    public void UpdatePlacesTheObjectAlongTheLineByTheElapsedFraction()
    {
        var client = new Client(1500);
        var e = new EnbStraightSeekEffect(client, 1, 1000, 1000, 0, new EnbNullRenderObjClass("NULL"));
        e.SetSourcePoint(new Vector3(0f, 0f, 0f));
        e.SetTargetPoint(new Vector3(0f, 10f, 0f));
        e.Update();
        var p = e.GetPosition();
        Assert.Equal(new Vector3(0f, 5f, 0f), p);
        // +X along (0, 1, 0): the X column is the direction, Y = (-1, 0, 0).
        ref readonly var t = ref e.RenderObject.Transform;
        Assert.Equal((0f, 1f, 0f), (t.M11, t.M21, t.M31), new Tol());
        Assert.Equal((-1f, 0f, 0f), (t.M12, t.M22, t.M32), new Tol());
    }

    private sealed class Tol : IEqualityComparer<(float, float, float)>
    {
        public bool Equals((float, float, float) a, (float, float, float) b) =>
            MathF.Abs(a.Item1 - b.Item1) < 1e-3f && MathF.Abs(a.Item2 - b.Item2) < 1e-3f && MathF.Abs(a.Item3 - b.Item3) < 1e-3f;
        public int GetHashCode((float, float, float) obj) => 0;
    }

    [Fact]
    public void TheNextUnaryLinkTakesTheRenderObjectTransformWithUnaryNextLinkToRObj()
    {
        var client = new Client(0);
        var e = new EnbStraightSeekEffect(client, 1, 0, 1000, 0, new EnbNullRenderObjClass("NULL"));
        var unary = new EnbRObjEffect(client, 2, 0, 0, 0, new EnbNullRenderObjClass("NULL"));
        e.NextSibling = unary;
        e.SetTargetPoint(new Vector3(0f, 10f, 0f));
        e.Flags |= 0x4000;
        e.RenderObject.SetTransform(EnbSeekMath.AlignXTo(0f, 1f, 0f, 3f, 4f, 5f));
        e.LinkTo(next: true);
        Assert.Equal((3f, 4f, 5f), (unary.SourceTransform.M14, unary.SourceTransform.M24, unary.SourceTransform.M34));
        // Without the flag 006E8DD0: no source -> 0082ECB0(target - source, the source point).
        e.Flags &= ~0x4000u;
        e.LinkTo(next: true);
        Assert.Equal((0f, 0f, 0f), (unary.SourceTransform.M14, unary.SourceTransform.M24, unary.SourceTransform.M34));
    }

    [Fact]
    public void ABinaryLinkGetsThePointsAndTheOffset()
    {
        var client = new Client(0);
        var e = new EnbStraightSeekEffect(client, 1, 0, 1000, 0, new EnbNullRenderObjClass("NULL"));
        var other = new EnbStraightSeekEffect(client, 2, 0, 1000, 0, new EnbNullRenderObjClass("NULL"));
        e.StartChild = other;
        e.SetSourcePoint(new Vector3(1f, 2f, 3f));
        e.SetTargetPoint(new Vector3(4f, 5f, 6f));
        e.OffsetY = 7f;
        e.LinkTo(next: false);
        Assert.Equal((1f, 2f, 3f), (other.SourceX, other.SourceY, other.SourceZ));
        Assert.Equal((4f, 5f, 6f), (other.TargetX, other.TargetY, other.TargetZ));
        Assert.Equal(7f, other.OffsetY);
    }
}
