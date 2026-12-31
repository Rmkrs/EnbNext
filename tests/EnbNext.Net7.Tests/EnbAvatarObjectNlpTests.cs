using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar object's NLP object 0078EB50 / 0078EC00, the personality manager 00790560 /
/// 00790D40 / 00790360, the personality 0078FCB0, the lexicon 0078E330 and +0x224 = 009D0000(00BDBB84, 0, FidgetDelay /
/// 2).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectNlpTests : IDisposable
{
    private readonly EnbPersonalityManager? _savedManager = EnbPersonalityManager.Current;
    private readonly EnbRetailReport.DiagnosticQueue? _savedReport = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectNlpTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbPersonalityManager.Current = _savedManager;
        EnbRetailReport.DiagnosticManager = _savedReport;
    }

    private sealed class NamedFiles : IEnbFileFactory
    {
        public readonly Dictionary<string, string> Texts = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return Texts.TryGetValue(name, out var text) ? new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text)) : null;
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private const string Personality01 =
        "[HEADER]\r\nLabel=Calm\r\nDesc=A calm one\r\nGender=T\r\nFidgetDelay=30\r\nSpeechDelay=5\r\n" +
        "[MOOD-0]\r\nMoodName=happy\r\nMoodNumber=2\r\n[MOOD-2]\r\nMoodName=sad\r\nMoodNumber=7\r\n" +
        "[BANIM-0]\r\nTag=wave\r\nAnimNumber=4\r\n[BANIM-1]\r\nTag=Agree\r\nAnimNumber=300\r\n" +
        "[BANIM-2]\r\nTag=bow\r\nAnimNumber=6\r\n[BANIM-3]\r\nTag=angry\r\nAnimNumber=9\r\n";

    private const string Lexicon03 =
        "[LEXICON-0]\r\nPhrase0=yes\r\nPhrase1=Hello\r\nContextBegin=B0\r\nContextAlways=W0\r\n" +
        "[LEXICON-1]\r\nPhrase0=bye\r\nPhrase1=hi\r\nPhrase2=Ahoy\r\nContextEnd=E1\r\n";

    private static NamedFiles Files()
    {
        var files = new NamedFiles();
        files.Texts["personalities\\Personality00.ini"] = "[HEADER]\r\nLabel=Zero\r\n";
        files.Texts["personalities\\Personality01.ini"] = Personality01;
        files.Texts["nlp\\lexicon03.ini"] = Lexicon03;
        return files;
    }

    [InstalledRetailFact]
    public void TheManagerTakesEachPersonalityFileUntilOneIsMissing()
    {
        var files = Files();
        var manager = new EnbPersonalityManager(files);
        Assert.Equal(["personalities\\Personality00.ini", "personalities\\Personality01.ini", "personalities\\Personality02.ini"], files.Asked);
        Assert.Equal(2, manager.Entries.Count);
        Assert.Equal(2, manager.Entries.Capacity);
        Assert.Equal("personalities\\personality01.ini", manager.Entries[1]!.Path);
        Assert.Equal("personality01\0"u8.ToArray(), manager.Entries[1]!.Bytes.AsSpan(0x100, 14).ToArray());
        Assert.Null(manager.Entries[1]!.Personality);
        Assert.Null(manager.GetPersonality(2));
        Assert.Null(manager.GetPersonality(-1));
    }

    [InstalledRetailFact]
    public void APersonalityIsLoadedOnceWithItsTagsSortedAndIndexed()
    {
        var files = Files();
        var manager = new EnbPersonalityManager(files);
        var p = manager.GetPersonality(1)!;
        Assert.Same(p, manager.GetPersonality(1));
        Assert.Equal("Calm\0"u8.ToArray(), p.Label);
        Assert.Equal("A calm one\0"u8.ToArray(), p.Desc);
        Assert.Equal(1, p.GetGender());
        Assert.Equal(30, p.GetFidgetDelay());
        Assert.Equal(5, p.SpeechDelay);
        Assert.Equal(0x3C, p.BlinkDelay);
        Assert.Equal(["happy\0", "\0", "sad\0", "\0"], p.Moods!.Select(m => Encoding.Latin1.GetString(m.Name!)));
        Assert.Equal([2, 0, 7, 0], p.Moods!.Select(m => m.Value));
        Assert.Equal(4, p.GetBanimCount());
        Assert.Equal(["Agree\0", "angry\0", "bow\0", "wave\0"], p.Banims!.Select(m => Encoding.Latin1.GetString(m.Name!)));
        Assert.Equal([0xFF, 9, 6, 4], p.Banims!.Select(m => m.Value));
        Assert.Equal([0, 2], p.Words.AsSpan(0x200 + 'a' * 2, 2).ToArray());
        Assert.Equal([2, 1], p.Words.AsSpan(0x200 + 'b' * 2, 2).ToArray());
        Assert.Equal([3, 1], p.Words.AsSpan(0x200 + 'w' * 2, 2).ToArray());
        Assert.Equal("personality01\0"u8.ToArray(), p.FileName);
        Assert.Contains("personalities\\personality01.ini", files.Asked);
    }

    [InstalledRetailFact]
    public void TheLexiconCountsSortsCopiesTheSectionContextsAndIndexes()
    {
        var files = Files();
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(files));
        var nlp = new EnbPlayerNlp();
        Assert.Equal(-1, nlp.F8);
        nlp.Init(1, 3);
        Assert.Equal(1, nlp.Initialized);
        Assert.Same(EnbPersonalityManager.Current!.GetPersonality(1), nlp.Personality);
        Assert.Contains("nlp\\lexicon03.ini", files.Asked);
        var lex = nlp.Lexicon!;
        Assert.Equal(1, lex.Loaded);
        Assert.Equal(5, lex.Count);
        Assert.Equal(["Ahoy", "bye", "Hello", "hi", "yes"], Enumerable.Range(0, 5).Select(i => lex.Text(i, 0)));
        Assert.Equal("E1", lex.Text(0, 0xC0));
        Assert.Equal("", lex.Text(0, 0x80));
        Assert.Equal("B0", lex.Text(2, 0x80));
        Assert.Equal("W0", lex.Text(4, 0x100));
        Assert.Equal([0, 1], lex.Index.AsSpan('a' * 2, 2).ToArray());
        Assert.Equal([2, 2], lex.Index.AsSpan('h' * 2, 2).ToArray());
        Assert.Equal([4, 1], lex.Index.AsSpan('y' * 2, 2).ToArray());
        nlp.Release();
        Assert.Equal(0, nlp.Initialized);
        Assert.Null(nlp.Lexicon);
        Assert.Equal(0, lex.Loaded);
        Assert.Equal(0, lex.Count);
        Assert.NotNull(nlp.Personality);
    }

    [Fact]
    public void TheLexiconPathKeepsAFileThatAlreadyNamesTheDirectory()
    {
        Assert.Equal("nlp\\lexicon01.ini", EnbNlpLexicon.LexiconPath("nlp\\", "lexicon01.ini"));
        Assert.Equal("x\\nlp\\a.ini", EnbNlpLexicon.LexiconPath("nlp\\", "x\\nlp\\a.ini"));
        Assert.Equal("nlp\\a.ini", EnbNlpLexicon.LexiconPath("nlp", "a.ini"));
    }

    [InstalledRetailFact]
    public void TheLetterGroupsAreSortedAndIndexedByFirstLetter()
    {
        EnbNlpLetterGroups.Build();
        var t = EnbNlpLetterGroups.Table;
        Assert.Equal(["air", "and", "ar", "ar", "ch"], t.Take(5).Select(e => Encoding.ASCII.GetString(e.Text)));
        Assert.Equal([0, 4], EnbNlpLetterGroups.Index.AsSpan(0, 2).ToArray());
        Assert.Equal(0x0B0D, t[1].Code);
        Assert.Equal(-1, EnbNlpLetterGroups.StrCmp("ar"u8, "as"u8));
        Assert.Equal(0, EnbNlpLetterGroups.StrCmp("ar"u8, "ar"u8));
    }

    [Fact]
    public void NextWordSkipsTheWordAndTheSpacesAfterIt()
    {
        var nlp = new EnbPlayerNlp();
        byte[] text = "hi  there, you\0"u8.ToArray();
        Assert.Equal(-1, nlp.NextWord(text, 0, 14));
        nlp.Initialized = 1;
        Assert.Equal(4, nlp.NextWord(text, 0, 14));
        Assert.Equal(9, nlp.NextWord(text, 4, 14));
        Assert.Equal(-1, nlp.NextWord(text, 14, 14));
        Assert.Equal(-1, nlp.NextWord(",\0"u8.ToArray(), 0, 1));
    }

    private static EnbClientAvatarObject Avatar(byte personality, byte lexicon)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x20] = personality;
        data.Bytes[0x21] = lexicon;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [InstalledRetailFact]
    public void TheAvatarBuildsItsNlpAndDrawsItsFirstFidgetDelay()
    {
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(Files()));
        var obj = Avatar(1, 3);
        uint state = EnbGameRandom.Bdbb84.Seed;
        obj.BuildNlp();
        int expected = EnbTestRandom.Next(ref state, 0, 15);
        Assert.Equal(expected, obj.F224);
        Assert.Equal(state, EnbGameRandom.Bdbb84.Seed);
        Assert.Equal(30, obj.Nlp!.Personality!.GetFidgetDelay());
        Assert.Equal(5, obj.Nlp.Lexicon!.Count);
        Assert.Empty(_lines);
    }

    [InstalledRetailFact]
    public void ASecondBuildReportsAndKeepsTheNlp()
    {
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(Files()));
        var obj = Avatar(1, 3);
        obj.BuildNlp();
        var nlp = obj.Nlp;
        obj.BuildNlp();
        Assert.Same(nlp, obj.Nlp);
        Assert.Equal([0x5F4], _lines);
    }

    [InstalledRetailFact]
    public void TheParamTwoBuildGoesOnToTheModelBuild()
    {
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(Files()));
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
            var data = new EnbClientAvatarData();
            data.Bytes[0xD] = 2;
            data.Bytes[0x20] = 1;
            data.Bytes[0x21] = 3;
            Assert.ThrowsAny<Exception>(() => new EnbClientAvatarObject(data, 1, 0, null));
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }
}
