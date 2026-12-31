using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The station ambient player's stop 00435FA0 and 00437070.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStationAmbientStopTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly List<string> _calls = [];

    public EnbStationAmbientStopTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private sealed class Sound(string tag, List<string> calls) : IEnbRslSound
    {
        public void SetTransform(in EnbMatrix3D transform) => calls.Add(tag + ":3C");
        public void Slot6C(int value) => calls.Add(tag + ":6C");
        public void Slot70() => calls.Add(tag + ":70");
        public void SlotA0(int value) => calls.Add(tag + ":A0:" + value);
        public void SlotA4(int value) => calls.Add(tag + ":A4");
        public void SlotAC(int value) => calls.Add(tag + ":AC:" + value);
        public bool IsPlaying() => true;
        public void SlotE4(uint once) => calls.Add(tag + ":E4");
        public void Release() => calls.Add(tag + ":release");
        public void AddRef() => calls.Add(tag + ":addref");
    }

    private static EnbStationAmbientPlayer Make() => new(new EnbIniTestDocs.TextFiles(""));

    [Fact]
    public void WithNothingPlayingTheStopDoesNothing()
    {
        var p = Make();
        p.Stop(0);
        p.StopWithFadeOut();
        Assert.Equal(0, p.Sounds4.Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void FadeZeroStopsEachSoundWithA0AndReleasesIt()
    {
        var p = Make();
        p.Sounds4.PushBack(new Sound("a", _calls));
        p.Sounds4.PushBack(null);
        p.Sounds4.PushBack(new Sound("b", _calls));
        var positional = new EnbStationAmbientPositionalSound { Sound10 = new Sound("p", _calls) };
        p.Positional18![1].PushBack(positional);
        p.Positional18[1].PushBack(new EnbStationAmbientPositionalSound());
        p.Stop(0);
        Assert.Equal(["a:A0:1", "a:release", "b:A0:1", "b:release", "p:A0:1", "p:70", "p:release"], _calls);
        Assert.Equal(0, p.Sounds4.Count);
        Assert.Equal(4, p.Sounds4.Capacity);
        Assert.Null(positional.Sound10);
        Assert.Equal(2, p.Positional18[1].Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheFadeOutStopPassesPlus2CToAC()
    {
        var p = Make();
        p.Sounds4.PushBack(new Sound("a", _calls));
        p.Positional18![0].PushBack(new EnbStationAmbientPositionalSound { Sound10 = new Sound("p", _calls) });
        p.StopWithFadeOut();
        Assert.Equal(["a:AC:500", "a:release", "p:AC:500", "p:70", "p:release"], _calls);
    }

    [Fact]
    public void ANullPositionalEntryIsReportedAndSkipped()
    {
        var p = Make();
        p.Positional18![2].PushBack(null);
        p.Positional18[2].PushBack(new EnbStationAmbientPositionalSound { Sound10 = new Sound("p", _calls) });
        p.Stop(7);
        Assert.Equal([0x241], _lines);
        Assert.Equal(["p:AC:7", "p:70", "p:release"], _calls);
    }
}
