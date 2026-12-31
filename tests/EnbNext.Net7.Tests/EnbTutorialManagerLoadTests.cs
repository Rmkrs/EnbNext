using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The tutorial manager's constructor / loader 006AC600, the tutorial.dat probe 006AD4B0 / 006B6880 and the
/// destructor 006ACD10.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbTutorialManagerLoadTests : IDisposable
{
    private readonly EnbTutorialManager? _saved = EnbTutorialManager.Current;
    private readonly EnbRetailReport.DiagnosticQueue? _savedReport = EnbRetailReport.DiagnosticManager;
    private readonly List<(int Line, uint Format, EnbReportArgument Argument)> _reports = [];

    public EnbTutorialManagerLoadTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((line, format, argument));

    public void Dispose()
    {
        EnbTutorialManager.Current = _saved;
        EnbRetailReport.DiagnosticManager = _savedReport;
    }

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

    private static string Str(byte[]? c) => c is null ? "<null>" : Encoding.Latin1.GetString(c, 0, Array.IndexOf(c, (byte)0) is var n and >= 0 ? n : c.Length);

    private static List<string> ListNames(EnbTutorialManager m)
    {
        var names = new List<string>();
        for (var node = m.ListHead!.Next!; node != m.ListHead; node = node.Next!) names.Add(Str(node.Value));
        return names;
    }

    /// <summary>Runs the action with the process's current directory set to a new empty temporary folder (holding
    /// tutorial.dat when asked), then restores it; nothing is written into the game install.</summary>
    private static T InTemporaryDirectory<T>(bool withTutorialDat, Func<T> action)
    {
        string saved = Environment.CurrentDirectory;
        string dir = Path.Combine(Path.GetTempPath(), "enb-tutorial-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            if (withTutorialDat) File.WriteAllBytes(Path.Combine(dir, "tutorial.dat"), []);
            Environment.CurrentDirectory = dir;
            return action();
        }
        finally
        {
            Environment.CurrentDirectory = saved;
            if (withTutorialDat) File.Delete(Path.Combine(dir, "tutorial.dat"));
            Directory.Delete(dir);
        }
    }

    private const string Definitions =
        "[TUTORIAL-0]\r\nStep=intro\r\nSpeech0=a.wav\r\nText0=Hello\r\nSpeech1=b.wav\r\nText1=Bye\r\nSpeech2=c.wav\r\n" +
        "SkipBlend=1\r\nSpeech4=never\r\n" +
        "[TUTORIAL-1]\r\nStep=quiet\r\nSpeech1=skipped\r\n" +
        "[TUTORIAL-2]\r\nStep=intro\r\nSpeech0=dup.wav\r\n" +
        "[TUTORIAL-4]\r\nStep=unread\r\nSpeech0=x\r\n";

    [Fact]
    public void WithoutTheIniTheTableAndTheListStandEmptyAndTheMissingFileIsReported()
    {
        var files = new Files(null);
        var m = InTemporaryDirectory(true, () => new EnbTutorialManager(files));
        Assert.Equal(["tutorialdef.ini"], files.Asked);
        Assert.Equal([(0x5E, 0x00B91B0Cu)], _reports.Select(r => (r.Line, r.Format)));
        Assert.Equal(0xC1, m.Steps!.BucketCount);
        Assert.Equal(0, m.Steps.Count);
        Assert.Same(m.ListHead, m.ListHead!.Next);
        Assert.Same(m.ListHead, m.ListHead.Prev);
        // 006AD4B0 runs only after a loaded document: tutorial.dat is not probed.
        Assert.Equal((0, (byte)0, 0, 0), (m.ListSize, m.ListAllocator, m.LineIndex, m.Steps.Count));
        Assert.Null(m.Step);
        Assert.Null(m.LastStepName);
    }

    [Fact]
    public void TheSectionsBuildTheStepsInOrderUntilTheFirstMissingOne()
    {
        var m = InTemporaryDirectory(false, () => new EnbTutorialManager(new Files(Definitions)));
        Assert.Equal(2, m.Steps!.Count);
        var intro = m.Steps.Find("intro")!;
        Assert.Equal("intro", Str(intro.Name));
        // Speech0..Speech2 (Speech3 missing ends the loop); SkipBlend is the section's one key for every line.
        Assert.Equal(3, intro.Lines.Count);
        // 006AE020's growth: size + max(size, 1): 1, 2, 4.
        Assert.Equal(4, intro.Lines.Capacity);
        Assert.Equal(["a.wav", "b.wav", "c.wav"], intro.Lines.AsSpan().ToArray().Select(l => Str(l!.Speech)));
        Assert.Equal(["Hello", "Bye", ""], intro.Lines.AsSpan().ToArray().Select(l => Str(l!.Text)));
        Assert.All(intro.Lines.AsSpan().ToArray(), l => Assert.Equal((byte)1, l!.SkipBlend));
        var quiet = m.Steps.Find("quiet")!;
        Assert.Equal(0, quiet.Lines.Count);
        Assert.Equal(0, quiet.Lines.Capacity);
        Assert.Null(m.Steps.Find("unread"));
        // TUTORIAL-2 repeats intro: destroyed and reported, the first one kept.
        Assert.Equal([(0x72, 0x00B91A6Cu)], _reports.Select(r => (r.Line, r.Format)));
        Assert.Equal(0, m.ListSize);
    }

    [Fact]
    public void TutorialDatInTheCurrentDirectoryQueuesTheFixedStepsInRetailOrder()
    {
        var m = InTemporaryDirectory(true, () => new EnbTutorialManager(new Files(Definitions)));
        Assert.Equal(
            ["Welcome", "WelcomeReg", "ClassSelectionIntro", "ClassSelectionIntro", "AvatarCreationIntro",
                "AvatarCreationHead", "AvatarCreationBody", "ShipCreationGeometry", "ShipCreationColor",
                "ShipCreationDecal", "ShipCreationName", "ChooseShard"],
            ListNames(m));
        Assert.Equal(12, m.ListSize);
        Assert.Same(m.ListHead, m.ListHead!.Prev!.Next);
        // 006AD4B0(this, 1): true, nothing pushed; without the file: false.
        Assert.True(InTemporaryDirectory(true, () => m.ProbeTutorialDat(true)));
        Assert.Equal(12, m.ListSize);
        Assert.False(InTemporaryDirectory(false, () => m.ProbeTutorialDat(false)));
        Assert.Equal(12, m.ListSize);
    }

    [Fact]
    public void TheDestructorFreesTheStepsTheListAndTheTableButKeepsTheGlobal()
    {
        var m = InTemporaryDirectory(true, () => new EnbTutorialManager(new Files(Definitions)));
        EnbTutorialManager.SetCurrent(m);
        var intro = m.Steps!.Find("intro")!;
        var first = intro.Lines[0]!;
        m.StartStep("intro\0"u8);
        m.NextLine();
        m.LastStepName = "old\0"u8.ToArray();
        m.Destroy();
        Assert.Null(intro.Name);
        Assert.Equal((0, 0), (intro.Lines.Count, intro.Lines.Capacity));
        Assert.Null(first.Speech);
        Assert.Null(first.Text);
        Assert.Null(m.Steps);
        Assert.Null(m.ListHead);
        Assert.Equal(0, m.ListSize);
        Assert.Null(m.LastStepName);
        // 006ACD10 leaves +0x24 / +0x28 and DAT_00BE66C8 as they are.
        Assert.Same(intro, m.Step);
        Assert.Equal(1, m.LineIndex);
        Assert.Same(m, EnbTutorialManager.Current);
    }

    [Fact]
    public void AMissingStepIsReportedWithItsNameForTheFormatsPercentS()
    {
        var m = InTemporaryDirectory(false, () => new EnbTutorialManager(new Files(Definitions)));
        m.StartStep("Nope\0junk"u8);
        var report = Assert.Single(_reports, r => r.Line == 0xBE);
        Assert.Equal(0x00B91B48u, report.Format);
        Assert.Equal("Nope"u8.ToArray(), report.Argument.Text);
    }
}
