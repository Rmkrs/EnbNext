using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The tutorial manager 00BE66C8's find side: 006AE490 / 006AE7D0, the step start 006ACF50, the next line
/// 006AD350 and the setter 006ACF30.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbTutorialManagerFindTests : IDisposable
{
    private readonly EnbTutorialManager? _saved = EnbTutorialManager.Current;
    private readonly EnbRetailReport.DiagnosticQueue? _savedReport = EnbRetailReport.DiagnosticManager;
    private readonly List<(int Line, uint Format)> _reports = [];

    public EnbTutorialManagerFindTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, format, _) => _reports.Add((line, format));

    public void Dispose()
    {
        EnbTutorialManager.Current = _saved;
        EnbRetailReport.DiagnosticManager = _savedReport;
    }

    private sealed class NoFiles : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    /// <summary>A manager over no tutorialdef.ini (its 0x5E report dropped), filled by each test.</summary>
    private EnbTutorialManager Make()
    {
        var m = new EnbTutorialManager(new NoFiles());
        _reports.Clear();
        return m;
    }

    private static EnbTutorialStep Step(string name, params EnbTutorialLine?[] lines)
    {
        var step = new EnbTutorialStep { Name = System.Text.Encoding.Latin1.GetBytes(name + "\0") };
        foreach (var line in lines) step.Lines.PushBack(line);
        return step;
    }

    [Fact]
    public void TheSetterStoresTheGlobal()
    {
        var m = Make();
        EnbTutorialManager.SetCurrent(m);
        Assert.Same(m, EnbTutorialManager.Current);
        Assert.Equal(0xC1, m.Steps!.BucketCount);
    }

    [Fact]
    public void AStepStartsAtItsFirstLineAndEndsWithItsNameKept()
    {
        var m = Make();
        var a = new EnbTutorialLine { Speech = "a.wav\0"u8.ToArray(), Text = "Hello\0"u8.ToArray(), SkipBlend = 1 };
        var b = new EnbTutorialLine { Speech = "b.wav\0"u8.ToArray(), Text = "Bye\0"u8.ToArray() };
        var step = Step("intro", a, b);
        m.Steps!.Set("intro", step);
        m.Steps!.Set("other", Step("other"));
        m.LineIndex = 7;
        m.StartStep("intro\0"u8);
        Assert.Same(step, m.Step);
        Assert.Equal(0, m.LineIndex);
        Assert.Same(a, m.NextLine());
        Assert.Same(b, m.NextLine());
        Assert.Equal(2, m.LineIndex);
        Assert.Null(m.NextLine());
        Assert.Null(m.Step);
        Assert.Equal(0, m.LineIndex);
        Assert.Equal("intro\0"u8.ToArray(), m.LastStepName);
        Assert.Null(m.NextLine());
        Assert.Empty(_reports);
    }

    [Fact]
    public void ANullLineEndsTheStep()
    {
        var m = Make();
        m.Steps!.Set("s", Step("s", null, new EnbTutorialLine()));
        m.StartStep("s\0"u8);
        Assert.Null(m.NextLine());
        Assert.Null(m.Step);
        Assert.Equal("s\0"u8.ToArray(), m.LastStepName);
    }

    [Fact]
    public void AMissingStepIsLoggedAndClearsTheCurrentOne()
    {
        var m = Make();
        m.Steps!.Set("intro", Step("intro"));
        m.StartStep("intro\0"u8);
        m.LineIndex = 3;
        m.StartStep("Intro\0"u8);
        Assert.Null(m.Step);
        Assert.Equal(0, m.LineIndex);
        Assert.Equal([(0xBE, 0x00B91B48u)], _reports);
        Assert.NotNull(m.Find("intro"u8, out bool found));
        Assert.True(found);
        Assert.Null(m.Find("intr"u8, out found));
        Assert.False(found);
    }
}
