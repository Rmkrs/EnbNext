using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Effect class 3 LineEffect (006EAC50), its 0x114 object 006E5040 (vtable 00AFFF4C) and the 006E7D70
/// object-base slots it reaches (006E7ED0, 006E8800, 006E8890, 006E80D0, 006E81B0, 006E8F80).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLineEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-60]\nEffectClass=LineEffect\nBaseAssetID=13\nDuration=INFINITE\nInvertGrow=1\nStartOffset=0.5\nEndOffset=0.25\n" +
        "GrowTime=2\nGrowAccelFactor=0.5\nTilingMinLength=4\n" +
        "[EFFECT-61]\nEffectClass=LineEffect\nBaseAssetID=12\nDuration=1\n";

    private sealed class Client(uint time) : IEnbGameObjectClient
    {
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Time10BC { get; set; } = time;
        public float ZMin10D4 => 0; public float ZMax10D8 => 0; public float XMin10DC => 0;
        public float YMin10E0 => 0; public float XMax10E4 => 0; public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => null;
        public uint Id112C => 5;
    }

    private static EnbEffectBase? Create(int id, float scale, float speedup, List<(int, string)> logs)
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse(
            "[BASE-12]\nNULLOBJECT=1\n[BASE-13]\nWidth=2\nUVRate=1,2\nSubDivs=3\nUVTile=2\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (line, text) => logs.Add((line, text)));
        try
        {
            return EnbEffectFactory.CreateEffectFromDefinition(id, 7, 0, 1000, null, scale, [0f, 0f, 0f], speedup, -1, false);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    private static EnbLineEffectObject Line(Client client, uint start, uint duration, int grow, int shrink, float tiling)
    {
        var line = new EnbSegmentedLineClass();
        line.SetSubdivisionLevels(3);
        var e = new EnbLineEffectObject(client, 1, start, duration, 0, line, 0f, 0f, grow, shrink, 0f, 0f, tiling);
        e.SetSourcePoint(new Vector3(0f, 0f, 0f));
        e.SetTargetPoint(new Vector3(10f, 0f, 0f));
        return e;
    }

    [Fact]
    public void ClassThreeMakesTheLineObjectFromItsDefinition()
    {
        var logs = new List<(int, string)>();
        var e = Assert.IsType<EnbLineEffectObject>(Create(60, 2f, 2f, logs));
        Assert.Empty(logs);
        Assert.Equal(1f, e.StartOffset);
        Assert.Equal(0.5f, e.EndOffset);
        Assert.Equal(2000u, e.GrowTime);
        Assert.Equal(0xFFFFFFFFu, e.ShrinkTime);
        float i = 1f / 2000f;
        Assert.Equal(i * i * 0.5f, e.GrowA);
        Assert.Equal((1f - 0.5f) * i, e.GrowB);
        Assert.Equal((4f, 0.25f), (e.TilingMinLength, e.InverseTilingMinLength));
        Assert.Equal((2f, 3), (e.TileFactor, e.SubdivisionLevel));
        Assert.Equal(0x4000u | 0x180u, e.Flags & 0xC180u);
        var line = Assert.IsType<EnbSegmentedLineClass>(e.Line);
        Assert.Equal([Vector3.Zero, Vector3.Zero], line.PointLocations.Entries.ToArray());
        // UVRate (1, 2) * 0.001, read back * 1000, times the speedup 2, stored * 0.001 again.
        float rx = 2f * (1f * 0.001f * 1000f), ry = 2f * (2f * 0.001f * 1000f);
        Assert.Equal(new Vector2(rx * 0.001f, ry * 0.001f), line.LineRenderer.UVOffsetDeltaPerMS);
    }

    [Fact]
    public void ANonLineBaseAssetLogsAndFails()
    {
        var logs = new List<(int, string)>();
        Assert.Null(Create(61, 1f, 1f, logs));
        Assert.Equal((0x546, "00B934AC 0"), logs[0]);
    }

    [Fact]
    public void GrowMovesTheEndOrWithInvertGrowTheStart()
    {
        var client = new Client(1500);
        var e = Line(client, 1000, 0xFFFFFFFF, 1000, 0, 0f);
        Vector3 s = new(0f, 0f, 0f), t = new(10f, 0f, 0f);
        e.ApplyGrowShrink(ref s, ref t);
        Assert.Equal((Vector3.Zero, new Vector3(5f, 0f, 0f)), (s, t));
        e.Flags |= 0x4000;
        s = Vector3.Zero; t = new(10f, 0f, 0f);
        e.ApplyGrowShrink(ref s, ref t);
        Assert.Equal((new Vector3(5f, 0f, 0f), new Vector3(10f, 0f, 0f)), (s, t));
    }

    [Fact]
    public void ShrinkMovesTheStartInItsLastShrinkTime()
    {
        var client = new Client(1000 + 1750);
        var e = Line(client, 1000, 2000, 0, 500, 0f);
        Vector3 s = new(0f, 0f, 0f), t = new(10f, 0f, 0f);
        e.ApplyGrowShrink(ref s, ref t);
        Assert.Equal((new Vector3(5f, 0f, 0f), new Vector3(10f, 0f, 0f)), (s, t));
        client.Time10BC = 1000 + 1400;
        s = Vector3.Zero; t = new(10f, 0f, 0f);
        e.ApplyGrowShrink(ref s, ref t);
        Assert.Equal((Vector3.Zero, new Vector3(10f, 0f, 0f)), (s, t));
    }

    [Fact]
    public void UpdateWritesThePointsTheTilingAndTheSubdivisions()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            var e = Line(new Client(0), 0, 0xFFFFFFFF, 0, 0, 40f);
            e.Update();
            // No camera: 006E6030 reports 0x106 and leaves the points.
            Assert.Equal([0x106], fails);
            Assert.Equal([Vector3.Zero, new Vector3(10f, 0f, 0f)], e.Line!.PointLocations.Entries.ToArray());
            // l = 10 below 40: l * 0.025 = 0.25; tile 0.25 * 1.0; 0.25 below 0.5 once: 3 -> 2.
            Assert.Equal(0.25f, e.Line.LineRenderer.TextureTileFactor);
            Assert.Equal(2u, e.Line.SubdivisionLevel);
        }
        finally
        {
            EnbClientGameObject.ReportFailIfTriggered = null;
        }
    }

    [Fact]
    public void TheCameraClipMovesTheFlaggedEndToTheScreenEdge()
    {
        // 006E6030 worked by hand at 24 bits: identity camera (view and transform), znear 1, view plane max (1, 0.75), width
        // 0.5 + noise 0.25; s = (0.2, 0.1, 5), e = (0.3, -0.2, -10): vs.z = 6, ve.z = -9 (product not above 0), hx / hy
        // widened by w / |00447C40 * dz|, q = 15, t = (1 / q) * 6, X / Y inside the unit square, m = 1 / |X|; bit 16: k = |q
        // / ve.z|, the start moves by (u, v, 0); bit 17: k = |q / vs.z|, the end moves.
        var camera = new EnbCameraClass();
        camera.SetClipPlanes(1f, 1000f);
        camera.ViewPlaneMin = new Vector2(-1f, -0.75f);
        camera.ViewPlaneMax = new Vector2(1f, 0.75f);
        var e = Line(new Client(0), 0, 0xFFFFFFFF, 0, 0, 0f);
        e.SetCamera(camera);
        e.Line!.SetWidth(0.5f);
        e.Line.LineRenderer.NoiseAmplitude = 0.25f;
        e.Flags |= 0x10000;
        Vector3 s = new(0.2f, 0.1f, 5f), t = new(0.3f, -0.2f, -10f);
        e.ClipToCamera(ref s, ref t);
        Assert.Equal(new Vector3(BitConverter.UInt32BitsToSingle(0x402DDE52), BitConverter.UInt32BitsToSingle(0xBDE0B751), 5f), s);
        Assert.Equal(new Vector3(0.3f, -0.2f, -10f), t);
        e.Flags = (e.Flags & ~0x10000u) | 0x20000;
        s = new(0.2f, 0.1f, 5f);
        e.ClipToCamera(ref s, ref t);
        Assert.Equal(new Vector3(0.2f, 0.1f, 5f), s);
        Assert.Equal(new Vector3(BitConverter.UInt32BitsToSingle(0x408266BE), BitConverter.UInt32BitsToSingle(0xBF03BBF9), -10f), t);
        // Both ends in front of the near plane (product above 0): nothing.
        s = new(0.2f, 0.1f, -5f); t = new(0.3f, -0.2f, -10f);
        e.ClipToCamera(ref s, ref t);
        Assert.Equal((new Vector3(0.2f, 0.1f, -5f), new Vector3(0.3f, -0.2f, -10f)), (s, t));
    }

    [Fact]
    public void TheClosestPointIsClampedToTheLine()
    {
        var e = Line(new Client(0), 0, 0, 0, 0, 0f);
        // In 006E5720 / 008DE5C0's order: l = 100, k = 00447C40(l), Dx = 10 * k, t = 3 * Dx (each a float), x = t * Dx + 0.
        float k = EnbCollisionMath.InvSqrt(100f);
        float dirX = 10f * k;
        float t = 3f * dirX;
        float expectedX = t * dirX + 0f;
        var p = e.FindClosestPoint(new Vector3(3f, 5f, 0f));
        Assert.Equal(expectedX, p.X);
        Assert.Equal((0f, 0f), (p.Y, p.Z));
        Assert.Equal(Vector3.Zero, e.FindClosestPoint(new Vector3(-1f, 5f, 0f)));
        Assert.Equal(new Vector3(10f, 0f, 0f), e.FindClosestPoint(new Vector3(20f, 0f, 0f)));
    }

    [Fact]
    public void TheTargetRemovalMarksOnlyWithBitTen()
    {
        var client = new Client(3000);
        var e = Line(client, 1000, 0, 0, 0, 0f);
        e.ObjectRemoved(e.TargetListener);
        Assert.Equal(0u, e.Flags & 4u);
        e.Flags |= 0x400;
        e.ObjectRemoved(e.SourceListener);
        Assert.Equal(0u, e.Flags & 4u);
        e.ObjectRemoved(e.TargetListener);
        Assert.Equal((4u, 2000u), (e.Flags & 4u, e.Duration));
    }

    [Fact]
    public void AnUnfoundSourceLogsAndSetsThePlayerBits()
    {
        var logs = new List<(int, string)>();
        using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (line, text) => logs.Add((line, text)));
        var e = Line(new Client(0), 0, 0, 0, 0, 0f);
        e.SetSourceObjectId(5);
        Assert.Equal([(0x27C, "00B92FCC 0")], logs);
        Assert.Equal(0x10000u | 2u, e.Flags & 0x30003u);
        e.SetTargetObjectId(9);
        Assert.Equal((0x297, "00B93054 0"), logs[1]);
        Assert.Equal(2u, e.Flags & 0x30003u);
    }
}
