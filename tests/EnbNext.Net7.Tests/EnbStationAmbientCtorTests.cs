using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The station ambient player constructor 00436A60 with 00433D00 / 00433D90 and the bridgesounds.ini
/// load 00436BF0 / 00436DC0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStationAmbientCtorTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbStationAmbientCtorTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private sealed class Files(string? text) : IEnbFileFactory
    {
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return text is null ? null : new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text));
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    [Fact]
    public void WithoutAFileTheDefaultsAndThreeEmptyChannelsStand()
    {
        var files = new Files(null);
        var p = new EnbStationAmbientPlayer(files);
        Assert.Equal(["bridgesounds.ini"], files.Asked);
        Assert.Equal(((byte)3, 3, -1, (byte)0), (p.ChannelCount0, p.ChannelCount20, p.Channel24, p.Byte28));
        Assert.Equal((500, 10f, 20f, 0.5f, 0.5f, 0), (p.FadeOut, p.DefaultMinDelay, p.DefaultMaxDelay, p.DefaultMinPan, p.DefaultMaxPan, p.Field40));
        Assert.Equal(3, p.Looping10!.Length);
        Assert.Equal(3, p.Random14!.Length);
        Assert.Equal(3, p.Positional18!.Length);
        Assert.Equal(3, p.PositionalRandom1C!.Length);
        Assert.All(p.Looping10, v => Assert.Equal(0, v.Count));
        Assert.All(p.Random14, v => Assert.Equal(0, v.Count));
        Assert.Equal(0, p.Sounds4.Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheGeneralSectionAndTheRaceSectionsFillTheChannels()
    {
        var p = new EnbStationAmbientPlayer(new Files(
            "[General]\r\nFadeOut=2.7\r\nDefaultMinDelay=3\r\nDefaultMaxPan=0.9\r\n" +
            "[Terran]\r\nLoopingAmbient1=loop_a\r\nLoopingAmbient16=loop_p\r\nLoopingAmbient17=never\r\n" +
            "NonLoopingAmbient2=bell\r\nMinDelay2=4.9\r\nMinPan2=0.8\r\n" +
            "[Progen]\r\nNonLoopingAmbient1=horn\r\nMaxPan1=0.1\r\n"));
        // Seconds: retail multiplies by 1000 (raw 00436C81, 00436F09, 00436F3C).
        Assert.Equal((2700, 3f, 20f, 0.5f, 0.9f), (p.FadeOut, p.DefaultMinDelay, p.DefaultMaxDelay, p.DefaultMinPan, p.DefaultMaxPan));
        Assert.Equal(["loop_a", "loop_p"], p.Looping10![0].AsSpan().ToArray());
        Assert.Equal(0, p.Looping10[1].Count);
        var bell = p.Random14![0][0]!;
        // MaxDelay2 / MaxPan2 absent: +0x34 (20 s) and +0x3C (0.9); the pans in order.
        Assert.Equal(("bell", 4900, 20000, 0.8f, 0.9f, (byte)0), (bell.Name, bell.MinDelay10, bell.MaxDelay14, bell.MinPan1C, bell.MaxPan20, bell.Flag0));
        var horn = p.Random14[2][0]!;
        // MinPan1 0.5 (+0x38) above MaxPan1 0.1: swapped by 00434C60.
        Assert.Equal(("horn", 3000, 20000, 0.1f, 0.5f), (horn.Name, horn.MinDelay10, horn.MaxDelay14, horn.MinPan1C, horn.MaxPan20));
        Assert.Equal(0, p.Random14[1].Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void WithoutAGeneralSectionTheDefaultsStay()
    {
        var p = new EnbStationAmbientPlayer(new Files("[Jenquai]\r\nLoopingAmbient3=hum\r\n"));
        Assert.Equal((500, 10f, 20f), (p.FadeOut, p.DefaultMinDelay, p.DefaultMaxDelay));
        Assert.Equal(["hum"], p.Looping10![1].AsSpan().ToArray());
    }

    [InstalledRetailFact]
    public void TheInstalledBridgesoundsIniLoads()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
        var p = new EnbStationAmbientPlayer(files);
        Assert.Empty(_lines);
        int names = 0;
        for (int c = 0; c < 3; c++) names += p.Looping10![c].Count + p.Random14![c].Count;
        Assert.True(names > 0);
        // the real file: 1.5 s, and a sound every 1 to 10 s
        Assert.Equal(1500, p.FadeOut);
        for (int c = 0; c < 3; c++) Assert.Equal((1000, 10000, 0f, 1f), (p.Random14![c][0]!.MinDelay10, p.Random14[c][0]!.MaxDelay14, p.Random14[c][0]!.MinPan1C, p.Random14[c][0]!.MaxPan20));
    }
}
