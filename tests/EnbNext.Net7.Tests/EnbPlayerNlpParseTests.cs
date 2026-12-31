using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The player NLP object's text parse vt+4 0078F690 / ProcessTextForMoodAndGestures 0078F050, the lexicon lookup
/// 0078E980, the segment talk animation 0078EEF0, the personality slots vt+0xC..+0x28 and the chat edit stream 004C4430
/// (vtable 00AEBAA8) it writes.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPlayerNlpParseTests : IDisposable
{
    private readonly EnbPersonalityManager? _savedManager = EnbPersonalityManager.Current;
    private readonly EnbRetailReport.DiagnosticQueue? _savedReport = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbPlayerNlpParseTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbPersonalityManager.Current = _savedManager;
        EnbRetailReport.DiagnosticManager = _savedReport;
    }

    private sealed class NamedFiles : IEnbFileFactory
    {
        public readonly Dictionary<string, string> Texts = new(StringComparer.OrdinalIgnoreCase);
        public IEnbFileClass? GetFile(string name)
            => Texts.TryGetValue(name, out var text) ? new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text)) : null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    private static string Personality01()
    {
        var s = new StringBuilder("[HEADER]\r\nLabel=Calm\r\nDesc=Quiet\r\nSpeechDelay=5\r\n[MOOD-0]\r\nMoodName=happy\r\nMoodNumber=2\r\n" +
            "[MOOD-1]\r\nMoodName=sad\r\nMoodNumber=7\r\n[BANIM-0]\r\nTag=wave\r\nAnimNumber=4\r\n");
        for (int i = 1; i <= 5; i++)
        {
            s.Append($"[BANIM-{i}]\r\nTag=talk{i}\r\nAnimNumber={10 + i}\r\n");
            s.Append($"[BANIM-{i + 5}]\r\nTag=idle_talk{i}\r\nAnimNumber={10 + i}\r\n");
        }
        return s.ToString();
    }

    private const string Lexicon03 =
        "[LEXICON-0]\r\nPhrase0=hello\r\nContextBegin=wave\r\nContextMiddle=wave\r\nContextEnd=none\r\nContextAlone=wave\r\n";

    private static EnbPlayerNlp Nlp()
    {
        var files = new NamedFiles();
        files.Texts["personalities\\Personality00.ini"] = "[HEADER]\r\nLabel=Zero\r\n";
        files.Texts["personalities\\Personality01.ini"] = Personality01();
        files.Texts["nlp\\lexicon03.ini"] = Lexicon03;
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(files));
        var nlp = new EnbPlayerNlp();
        nlp.Init(1, 3);
        return nlp;
    }

    private static byte[] Bytes(EnbChatEditStream stream) => new ReadOnlySpan<byte>(stream.Buffer, stream.Size).ToArray();

    private static byte[] Entry(int type, int value, string? text)
    {
        if (text is null) return [(byte)type, (byte)value, 0, 0];
        var data = Encoding.Latin1.GetBytes(text + "\0");
        return [(byte)type, (byte)value, (byte)data.Length, 0, .. data];
    }

    private static byte[] Parse(EnbPlayerNlp nlp, string text, ref int mood)
    {
        var stream = new EnbChatEditStream();
        byte[] bytes = Encoding.Latin1.GetBytes(text + "\0");
        nlp.ParseText(bytes, 0x7FFF, ref mood, stream);
        var result = Bytes(stream);
        stream.Clear();
        return result;
    }

    private static int Talk(EnbPlayerNlp nlp, string text, int start, int length)
        => nlp.SegmentTalkAnim(Encoding.Latin1.GetBytes(text + "\0"), start, length);

    [Fact]
    public void TheStreamAddsEntriesWithTheirHeadAndZeroTerminatedData()
    {
        var stream = new EnbChatEditStream();
        Assert.True(stream.Buffer == null);
        Assert.False(stream.HasText());
        var only = new EnbChatEditStream();
        only.Add(2, 9, null, 0);
        only.End();
        Assert.False(only.HasText());
        only.Clear();
        stream.Add(2, 9, null, 0);
        fixed (byte* t = "hey"u8) stream.Add(1, 0x81, t, 3);
        stream.End();
        Assert.Equal([2, 9, 0, 0, 1, 0x81, 4, 0, (byte)'h', (byte)'e', (byte)'y', 0, 8, 0, 0, 0], Bytes(stream));
        Assert.Equal(16, stream.Length());
        Assert.True(stream.HasText());
        byte* outText = stackalloc byte[16];
        outText[0] = (byte)'>';
        outText[1] = 0;
        stream.AppendTexts(outText);
        Assert.Equal(">hey\0"u8.ToArray(), new ReadOnlySpan<byte>(outText, 5).ToArray());

        var copy = new EnbChatEditStream();
        copy.AppendFrom(stream, true);
        Assert.Equal(Bytes(stream)[..12], Bytes(copy));
        copy.CopyFrom(stream.Buffer, false);
        Assert.Equal(Bytes(stream), Bytes(copy));
        copy.Clear();
        Assert.True(copy.Buffer == null);
        Assert.Equal(0, copy.Size);
        stream.Clear();
    }

    [Fact]
    public void ATypeAboveTheHighWaterIsReportedAndStillAdded()
    {
        var stream = new EnbChatEditStream();
        stream.Add(10, 1, null, 0);
        Assert.Equal([0x5E], _lines);
        Assert.Equal([10, 1, 0, 0], Bytes(stream));
        stream.Clear();
    }

    [Fact]
    public void AnUninitialisedObjectPassesTheWholeTextCutToItsLength()
    {
        var nlp = new EnbPlayerNlp();
        int mood = -5;
        Assert.Equal(Entry(1, 0, "hi there"), Parse(nlp, "hi there", ref mood));
        var stream = new EnbChatEditStream();
        nlp.ParseText("hi there\0"u8.ToArray(), 2, ref mood, stream);
        Assert.Equal(Entry(1, 0, "hi"), Bytes(stream));
        stream.Clear();
        Assert.Equal(-5, mood);
    }

    [InstalledRetailFact]
    public void ThePersonalityAnswersItsMoodsAndFields()
    {
        var p = Nlp().Personality!;
        Assert.Equal(2, p.FindMood("HAPPY\0"u8));
        Assert.Equal(7, p.FindMood("sad\0"u8));
        Assert.Equal(-1, p.FindMood("glad\0"u8));
        Assert.Equal(4, p.GetMoodCount());
        Assert.Equal("Calm\0"u8.ToArray(), p.GetLabel());
        Assert.Equal("Quiet\0"u8.ToArray(), p.GetDesc());
        Assert.Equal("personality01\0"u8.ToArray(), p.GetFileName());
    }

    [InstalledRetailFact]
    public void TheLexiconFindsWholePhrasesOnly()
    {
        var lex = Nlp().Lexicon!;
        Assert.Equal(0, lex.Find("Hello there\0"u8.ToArray(), 0));
        Assert.Equal(0, lex.Find("xhelloX\0"u8.ToArray(), 1));
        Assert.Equal(-1, lex.Find("helloo\0"u8.ToArray(), 0));
        Assert.Equal(-1, lex.Find("help\0"u8.ToArray(), 0));
        Assert.Equal(-1, lex.Find("\0"u8.ToArray(), 0));
    }

    [InstalledRetailFact]
    public void ASegmentGetsTheTalkAnimationOfItsMouthShapes()
    {
        var nlp = Nlp();
        Span<int> sounds = stackalloc int[0x100];
        int n = EnbNlpTextSounds.Parse("hi\0"u8, sounds, 0xFF);
        int pick = 5;
        for (int i = 0; i < 5; i++)
            if ((n + 3) * 5 < (sbyte)EnbPlayerNlp.TalkThresholds[i]) { pick = i + 1; break; }
        Assert.Equal(10 + pick, Talk(nlp, "hi", 0, 2));
        Assert.Equal(10 + pick, Talk(nlp, "xhix", 1, 2));
        nlp.Personality = null;
        Assert.Equal(0, Talk(nlp, "hi", 0, 2));
    }

    [InstalledRetailFact]
    public void APhraseAtTheStartGestureThenThePunctuatedRest()
    {
        var nlp = Nlp();
        int mood = 0;
        byte[] expected = [.. Entry(1, 4, "hello"), .. Entry(1, Talk(nlp, "hello there.", 5, 6), " there.")];
        Assert.Equal(expected, Parse(nlp, "hello there.", ref mood));
    }

    [InstalledRetailFact]
    public void ASlashTagGesturesAndTheRestIsTalk()
    {
        var nlp = Nlp();
        int mood = 0;
        byte[] expected = [.. Entry(2, 4, null), .. Entry(1, Talk(nlp, "/wave hi", 6, 2), "hi")];
        Assert.Equal(expected, Parse(nlp, "/wave hi", ref mood));
    }

    [InstalledRetailFact]
    public void ASlashMoodSetsTheMoodAfterTheTextBeforeIt()
    {
        var nlp = Nlp();
        int mood = 0;
        byte[] expected = [.. Entry(1, Talk(nlp, "ok /happy", 0, 3), "ok "), .. Entry(0, 2, null)];
        Assert.Equal(expected, Parse(nlp, "ok /happy", ref mood));
        Assert.Equal(2, mood);
    }

    [InstalledRetailFact]
    public void AnUnknownSlashWordAndANoneContextStayText()
    {
        var nlp = Nlp();
        int mood = 3;
        Assert.Equal(Entry(1, Talk(nlp, "/xyz a", 0, 6), "/xyz a"), Parse(nlp, "/xyz a", ref mood));
        Assert.Equal(Entry(1, Talk(nlp, "x hello", 0, 7), "x hello"), Parse(nlp, "x hello", ref mood));
        Assert.Equal(3, mood);
    }

    [InstalledRetailFact]
    public void APunctuationMarkAloneIsItsOwnEntry()
    {
        var nlp = Nlp();
        int mood = 0;
        Assert.Equal([.. Entry(1, 0, "!"), .. Entry(1, 0, "?")], Parse(nlp, "!?", ref mood));
    }
}
