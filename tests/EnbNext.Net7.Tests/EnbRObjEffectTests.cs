using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The source-object effect base 006E7540, RObjEffect (006EA830 / 006EEEA0, vtable 00B001C0) and WarpEffect
/// (006EAA40 / 006F25A0, vtable 00B005F0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRObjEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-50]\nEffectClass=RObjEffect\nBaseAssetID=12\nDuration=INFINITE\nScaleToRadius=1\nFaceCamera=1\nTrackSource=1\n" +
        "[EFFECT-51]\nEffectClass=WarpEffect\nBaseAssetID=12\nDuration=1\nInFrontOfObject=1\nResetMappers=1\n";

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

    private static EnbEffectBase? Create(int id, List<int> fails)
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            return EnbEffectFactory.CreateEffectFromDefinition(id, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
    }

    [Fact]
    public void ClassOneMakesTheRObjEffectWithItsFlagsAndTheSourceTail()
    {
        var e = Assert.IsType<EnbRObjEffect>(Create(50, []));
        Assert.IsType<EnbNullRenderObjClass>(e.RenderObject);
        // 0x80 from 006EEEA0 (and TrackSource); ScaleToRadius 0x200, FaceCamera 0x800; vt+0x10 branch: INFINITE -> 0x100.
        Assert.Equal(0x80u | 0x100u | 0x200u | 0x800u, e.Flags & 0xFFFFu);
        Assert.Same(e, e.SourceListener.Owner);
        Assert.Equal(EnbMatrix3D.Identity.M11, e.SourceTransform.M11);
    }

    [Fact]
    public void ClassTwoMakesTheWarpEffect()
    {
        var w = Assert.IsType<EnbWarpEffect>(Create(51, []));
        Assert.Equal(0f, w.Fade);
        Assert.Equal(0x80u | 0x400u | 0x1000u, w.Flags & 0xFFFFu);
    }

    [Fact]
    public void TheWarpFadesOutWithoutASourceAndMarksItselfForRemoval()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            var client = new Client(5000);
            var w = new EnbWarpEffect(client, 1, 1000, 0, 0, new EnbNullRenderObjClass("NULL"));
            w.Update();
            // 006EF250 without a camera: the "!Camera" report, then 006F2690 goes on: 0 - 0.05 clamps to 0, below 0.1.
            Assert.Equal([0x5E], fails);
            Assert.Equal(0f, w.Fade);
            Assert.Equal(4u, w.Flags & 4u);
            Assert.Equal(4000u, w.Duration);
        }
        finally
        {
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
    }

    [Fact]
    public void TheSourceRemovalClearsTheSourceAndMarksOnlyWithBitEight()
    {
        var client = new Client(3000);
        var e = new EnbRObjEffect(client, 1, 1000, 0, 0, new EnbNullRenderObjClass("NULL"));
        e.SourceRemoved(e.SourceListener);
        Assert.Equal(0u, e.Flags & 4u);
        e.Flags |= 0x100;
        e.SourceRemoved(new EnbRObjEffect(client, 2, 0, 0, 0, new EnbNullRenderObjClass("NULL")).SourceListener);
        Assert.Equal(0u, e.Flags & 4u);
        e.SourceRemoved(e.SourceListener);
        Assert.Equal(4u, e.Flags & 4u);
        Assert.Equal(2000u, e.Duration);
    }

    [Fact]
    public void AnUnfoundSourceIdLogsAndDeactivates()
    {
        var logs = new List<(int, string)>();
        using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (line, text) => logs.Add((line, text)));
        var e = new EnbRObjEffect(new Client(0), 1, 0, 0, 0, new EnbNullRenderObjClass("NULL"));
        e.Flags |= 1;
        e.SetSourceObjectId(77);
        Assert.Null(e.Source);
        Assert.Equal([(0x1E6, "00B92FCC 0")], logs);
        Assert.Equal(2u, e.Flags & 3u);
    }

    [Fact]
    public void TheStdVectorAssignCopiesWithExactStorage()
    {
        var a = new EnbStdVector<string>();
        a.PushBack("x"); a.PushBack("y"); a.PushBack("z");
        var b = new EnbStdVector<string>();
        b.Assign(a);
        Assert.Equal((3, 3), (b.Count, b.Capacity));
        var c = new EnbStdVector<string>();
        c.PushBack("q");
        b.Assign(c);
        Assert.Equal((1, 3, "q"), (b.Count, b.Capacity, b[0]));
    }
}
