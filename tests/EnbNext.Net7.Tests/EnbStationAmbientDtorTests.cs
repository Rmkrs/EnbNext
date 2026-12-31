using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The station ambient player destructor 00436AF0 with 00434360 / 004342E0 and the entry destructors
/// 004346C0 / 00436120 / 00436200.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStationAmbientDtorTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly List<string> _calls = [];

    public EnbStationAmbientDtorTests()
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

    private sealed class Counted : EnbRefCountClass
    {
        public int Destructed;
        protected override void Destruct() => Destructed++;
    }

    private static EnbStationAmbientPlayer Make() => new(new EnbIniTestDocs.TextFiles(""));

    [Fact]
    public void TheDestructorStopsEmptiesEveryChannelAndResetsTheCounts()
    {
        var p = Make();
        p.AddLooping(0, "loop");
        p.AddRandom(1, "bell", 1, 2, 0f, 1f, 0);
        var random = p.Random14![1][0]!;
        p.Sounds4.PushBack(new Sound("s", _calls));
        var renderObj = new Counted();
        var positional = new EnbStationAmbientPositionalSound { Name4 = "pos", Sound10 = new Sound("p", _calls), RenderObj14 = renderObj };
        p.Positional18![2].PushBack(positional);
        var obj = new Counted();
        var positionalRandom = new EnbStationAmbientPositionalRandom { Object0 = obj, NameC = "pr" };
        p.PositionalRandom1C![0].PushBack(positionalRandom);
        p.Destroy();
        // 00435FA0(this, 0) stops both (the +0x18 sound released and cleared there), so 00436120 finds no sound.
        Assert.Equal(["s:A0:1", "s:release", "p:A0:1", "p:70", "p:release"], _calls);
        Assert.Null(positional.Sound10);
        Assert.Null(positional.RenderObj14);
        Assert.Null(positional.Name4);
        Assert.Equal(1, renderObj.Destructed);
        Assert.Null(positionalRandom.Object0);
        Assert.Null(positionalRandom.NameC);
        Assert.Equal(1, obj.Destructed);
        Assert.Null(random.Name);
        Assert.Null(p.Looping10);
        Assert.Null(p.Random14);
        Assert.Null(p.Positional18);
        Assert.Null(p.PositionalRandom1C);
        Assert.Equal((0, -1), (p.ChannelCount20, p.Channel24));
        Assert.Equal((0, 0), (p.Sounds4.Count, p.Sounds4.Capacity));
        Assert.Empty(_lines);
    }

    [Fact]
    public void APositionalSoundStillHeldAtTheDestructorIsStoppedByItsOwnDestructor()
    {
        var entry = new EnbStationAmbientPositionalSound { Sound10 = new Sound("p", _calls) };
        entry.Destruct();
        Assert.Equal(["p:A0:1", "p:70", "p:release"], _calls);
        Assert.Null(entry.Sound10);
    }

    [Fact]
    public void ADestroyedPlayerDestroysAgainWithoutTouchingTheBlocks()
    {
        var p = Make();
        p.Destroy();
        p.Destroy();
        Assert.Null(p.Looping10);
        Assert.Empty(_lines);
    }
}
