using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>CreateEffectFromDefinition 006E9490's class switch and tail.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEffectCreateTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-40]\nEffectClass=RObjLookAtEffect\nBaseAssetID=12\nRObjHSV=0.5\nDuration=2\nStartDelay=0.25\n" +
        "PassDurationToStartLink=1\nStartLinkID=41\nNextLinkID=42\nStartLinkDelay=0.125\nSFX=  boom.wav \nSFX2D=Y\n" +
        "TrackTarget=1\nGoAwayWhenTargetDoes=1\nUnaryNextLinkToTarget=T\n" +
        "[EFFECT-41]\nEffectClass=RObjLookAtEffect\nBaseAssetID=12\nDuration=INFINITE\nTrackSource=0\nSFX=x\nTriggerSFXRadius=5\n" +
        "[EFFECT-42]\nEffectClass=ParticleJetEffect\nDuration=1\n" +
        "[EFFECT-43]\nEffectClass=NoSuchEffect\nDuration=1\n";

    private static EnbEffectBase? Create(int id, uint duration, List<(int, string)> logs, List<int> asserts,
        float speedup = 1f, bool force = false)
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (line, text) => logs.Add((line, text)));
        EnbClientGameObject.ReportAssertionFailure = (a, b, line) => asserts.Add(line);
        try
        {
            return EnbEffectFactory.CreateEffectFromDefinition(id, 900, duration, 1000, null, 2f, [1f, 2f, 3f], speedup, -1, force);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
            EnbClientGameObject.ReportAssertionFailure = null;
        }
    }

    [Fact]
    public void ClassZeroCreatesTheRenderObjectEffectAndTheTailSetsItsFields()
    {
        var logs = new List<(int, string)>();
        var e = Assert.IsType<EnbRenderObjectEffect>(Create(40, 0, logs, []));
        Assert.Empty(logs);
        Assert.Equal(900u, e.Id);
        Assert.Equal(1250u, e.StartTime);
        Assert.Equal(2000u, e.Duration);
        Assert.Equal((2f, 1f, 2f, 3f, 1f), (e.Float68, e.Float6C, e.Float70, e.Float74, e.Float78));
        Assert.Equal((41, 42, 125u), (e.Int54, e.Int58, e.Word64));
        Assert.Equal("boom.wav", Encoding.Latin1.GetString(e.Sfx.Span));
        // 0x180 from 006EFC70; 0x20 pass; SFX radius -1: bit 8 clear, 0x10 SFX2D; vt+0x14: TrackTarget 0x100,
        // GoAwayWhenTargetDoes 0x400, UnaryNextLinkToTarget 0x1000.
        Assert.Equal(0x80u | 0x100u | 0x20u | 0x10u | 0x400u | 0x1000u, e.Flags & 0xFFFFu);
        Assert.Equal(0u, e.Flags & 0x8u);
    }

    [Fact]
    public void AnInfiniteDurationSetsBothGoAwayBitsAndTheRadiusNeedsTheClient()
    {
        // 006E9490 reads the client's +0x10BC with no null test: without a client the read is retail's crash.
        Assert.Throws<NullReferenceException>(() => Create(41, 0, [], []));
    }

    [Fact]
    public void AParticleJetOverANonEmitterAndAnUnknownClassFail()
    {
        // EFFECT-42: BaseAssetID -1 is the null object (Class_ID not 0xF): 006EC950 logs 0x6AC (the %d, the section's
        // address in retail, is 0 here) and gives none, so the switch's tail fails it as well.
        var jetLogs = new List<(int, string)>();
        var jetAsserts = new List<int>();
        Assert.Null(Create(42, 0, jetLogs, jetAsserts));
        Assert.Equal([0x4B9], jetAsserts);
        Assert.Equal([(0x6AC, "00B93848 0"), (0x4BA, "00B931F0 42")], jetLogs);
        var logs = new List<(int, string)>();
        var asserts = new List<int>();
        Assert.Null(Create(43, 0, logs, asserts));
        Assert.Equal([0x4B9], asserts);
        Assert.Equal([(0x4BA, "00B931F0 43")], logs);
    }
}
