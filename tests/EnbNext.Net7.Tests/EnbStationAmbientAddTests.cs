using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The station ambient player's channel adds 00434710 / 00434C60.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStationAmbientAddTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbStationAmbientAddTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    // The real constructor 00436A60 over an empty bridgesounds.ini: three empty channels.
    private static EnbStationAmbientPlayer Make() => new(new EnbIniTestDocs.TextFiles(""));

    [Fact]
    public void LoopingNamesAppendPerChannelWithTheVectorGrowth()
    {
        var p = Make();
        p.AddLooping(1, "a");
        p.AddLooping(1, "b");
        p.AddLooping(1, "c");
        p.AddLooping(2, "z");
        Assert.Equal(["a", "b", "c"], p.Looping10![1].AsSpan().ToArray());
        Assert.Equal(4, p.Looping10[1].Capacity);
        Assert.Equal(["z"], p.Looping10[2].AsSpan().ToArray());
        Assert.Equal(0, p.Looping10[0].Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AChannelOutOfRangeReportsAndAddsNothing()
    {
        var p = Make();
        p.AddLooping(3, "x");
        p.AddLooping(-1, "x");
        p.AddRandom(3, "x", 1, 2, 0f, 1f, 0);
        p.AddRandom(-1, "x", 1, 2, 0f, 1f, 0);
        Assert.Equal([0xCB, 0xCC, 0x10A, 0x10B], _lines);
        Assert.All(p.Looping10!, v => Assert.Equal(0, v.Count));
        Assert.All(p.Random14!, v => Assert.Equal(0, v.Count));
    }

    [Fact]
    public void ARandomSoundKeepsItsDelaysAndOrdersItsPans()
    {
        var p = Make();
        p.AddRandom(0, "bell", 10, 20, 0.9f, 0.1f, 0);
        p.AddRandom(0, "horn", 5, 6, 0.2f, 0.4f, 1);
        var a = p.Random14![0][0]!;
        Assert.Equal(("bell", 10, 20, 0.1f, 0.9f, (byte)0, (byte)0, 0), (a.Name, a.MinDelay10, a.MaxDelay14, a.MinPan1C, a.MaxPan20, a.Flag0, a.Byte24, a.Field18));
        var b = p.Random14[0][1]!;
        Assert.Equal((0.2f, 0.4f, (byte)1, (byte)1), (b.MinPan1C, b.MaxPan20, b.Flag0, b.Byte24));
        Assert.Equal((2, 2), (p.Random14[0].Count, p.Random14[0].Capacity));
    }
}
