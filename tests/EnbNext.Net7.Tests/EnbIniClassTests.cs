using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The retail INI document (009C7C60, 009C82E0 / 009C8380, the index lookups and getters).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbIniClassTests
{
    private sealed class MemoryFile(string name, byte[] bytes, bool available = true) : IEnbFileClass
    {
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
        private int _at;
        public int Opens, Closes, Reads;
        public bool IsAvailable(int forced) => available;
        public bool IsOpen { get; private set; }
        public int Open(int mode) { IsOpen = true; Opens++; _at = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
            Reads++;
            int n = Math.Min(buffer.Length, bytes.Length - _at);
            bytes.AsSpan(_at, n).CopyTo(buffer);
            _at += n;
            return n;
        }
        public int Seek(int offset, int origin) => _at = origin switch { 0 => offset, 2 => bytes.Length + offset, _ => _at + offset };
        public int Write(ReadOnlySpan<byte> buffer) => 0;
        public int Size() => bytes.Length;
        public uint GetDateTime() => 0;
        public int Tell() => _at;
        public void Close() { IsOpen = false; Closes++; }
        public string FileName() => name;
    }

    private sealed class Files(MemoryFile? file) : IEnbFileFactory
    {
        public int Returned;
        public IEnbFileClass? GetFile(string name) => file;
        public void ReturnFile(IEnbFileClass f) => Returned++;
    }

    private static (EnbIniClass Ini, MemoryFile File, Files Factory, bool Result) Load(string text, bool available = true)
    {
        var file = new MemoryFile("disk.ini", Encoding.Latin1.GetBytes(text), available);
        var files = new Files(file);
        var ini = new EnbIniClass();
        bool result = ini.LoadFile(files, "effect.ini");
        return (ini, file, files, result);
    }

    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    private static string S(ReadOnlySpan<byte> b) => Encoding.Latin1.GetString(b);

    private static List<string> SectionNames(EnbIniClass ini)
    {
        var names = new List<string>();
        for (var n = ini.FirstSection; n is { } section; n = section.Next) names.Add(S(section.Name));
        return names;
    }

    [Fact]
    public void ANewDocumentIsEmptyAndNamedUnknown()
    {
        var ini = new EnbIniClass();
        Assert.False(ini.IsLoaded);
        Assert.Equal("<unknown>", S(ini.Name));
        Assert.Null(ini.FirstSection);
        Assert.Equal(0, ini.SectionIndex.Count);
    }

    [Fact]
    public void Crc32IsTheTableCrcOfTheCString()
    {
        Assert.Equal(0xCBF43926u, EnbIniClass.Crc32("123456789"u8));
        Assert.Equal(EnbIniClass.Crc32("abc"u8), EnbIniClass.Crc32("abc\0def"u8));
        Assert.NotEqual(EnbIniClass.Crc32("abc"u8), EnbIniClass.Crc32("ABC"u8));
    }

    [Fact]
    public void TrimKeepsTrailingWhiteSpaceWhenTheLeadingRunCoversTheMovedText()
    {
        byte[] a = B("  a b \0xx");
        EnbIniClass.Trim(a);
        Assert.Equal("a b", S(a[..EnbIniClass.StrLen(a)]));
        // "    ab  ": four leading, the moved "ab  " ends with its 0 at index 4, the old first-text position.
        byte[] b = B("    ab  \0");
        EnbIniClass.Trim(b);
        Assert.Equal("ab  ", S(b[..EnbIniClass.StrLen(b)]));
    }

    [Fact]
    public void LoadParsesSectionsEntriesCommentsAndSkipsEmptyValues()
    {
        var (ini, file, files, result) = Load(
            "junk before\r\n[EFFECT-1]\r\nEffectClass = RObjEffect ; comment\r\n;whole comment\r\n=novalue\r\nEmpty =\r\n" +
            "  RObjScale=2.5\r\n[ EMPTY ]\r\nnothing here\r\n[EFFECT-2]\nDuration=INFINITE\n");
        Assert.True(result);
        Assert.True(ini.IsLoaded);
        Assert.Equal("effect.ini", S(ini.Name));
        Assert.Equal(1, file.Opens);
        Assert.Equal(1, file.Closes);
        Assert.Equal(1, files.Returned);
        Assert.Equal(new[] { "EFFECT-1", "EFFECT-2" }, SectionNames(ini));
        Assert.Equal(2, ini.SectionIndex.Count);
        var s1 = ini.FindSection("EFFECT-1"u8)!;
        Assert.Equal(2, s1.Value.EntryCount);
        Assert.Equal("RObjEffect", S(ini.FindEntry("EFFECT-1"u8, "EffectClass"u8)!.Value.Value));
        Assert.Null(ini.FindEntry("EFFECT-1"u8, "Empty"u8));
        Assert.Null(ini.FindSection("EMPTY"u8));
        Assert.Null(ini.FindSection("effect-1"u8));
        Assert.Equal("INFINITE", S(ini.FindEntry("EFFECT-2"u8, "Duration"u8)!.Value.Value));
    }

    [Fact]
    public void ADuplicateKeyIsReportedAndDropped()
    {
        string? shown = null;
        var heard = EnbTestReports.Hear(EnbTestReports.None, (_, t) => shown = t);
        try
        {
            var (ini, _, _, result) = Load("[A]\nk=1\nj=2\nk=3\n");
            Assert.True(result);
            Assert.Equal("1", S(ini.FindEntry("A"u8, "k"u8)!.Value.Value));
            Assert.Equal(2, ini.FindSection("A"u8)!.Value.EntryCount);
            Assert.Equal("00BC61CC INIClass::Load - Duplicate Entry \"k\" in section \"A\" (disk.ini)\n", shown);
        }
        finally { heard.Dispose(); }
    }

    [Fact]
    public void AFileWithoutAHeaderOrEndingOnItsHeaderGivesFalse()
    {
        Assert.False(Load("a=1\nb=2\n").Result);
        Assert.False(Load("[A]").Result);
        var unavailable = Load("[A]\nk=1\n", available: false);
        Assert.False(unavailable.Result);
        Assert.Equal(0, unavailable.File.Opens);
        // 009E56D0 sets opened-here before Is_Available, so 009E5730 closes the file it never opened.
        Assert.Equal(1, unavailable.File.Closes);
    }

    [Fact]
    public void TheLastLineWithoutANewlineIsStillAnEntry()
    {
        var (ini, _, _, result) = Load("[A]\nk=1");
        Assert.True(result);
        Assert.Equal("1", S(ini.FindEntry("A"u8, "k"u8)!.Value.Value));
    }

    [Fact]
    public void LookupsSortLazilyAndKeepTheArchive()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 25; i++) sb.Append("[S").Append(i).Append("]\nv=").Append(i).Append('\n');
        var (ini, _, _, _) = Load(sb.ToString());
        Assert.Equal(25, ini.SectionIndex.Count);
        Assert.Equal(40, ini.SectionIndex.Size);
        Assert.False(ini.SectionIndex.IsSorted);
        Assert.Equal(7, ini.GetInt("S7"u8, "v"u8, -1));
        Assert.True(ini.SectionIndex.IsSorted);
        for (int i = 1; i < 25; i++) Assert.True(ini.SectionIndex.Table[i - 1].Key < ini.SectionIndex.Table[i].Key);
        Assert.True(ini.SectionIndex.ArchiveIs((int)EnbIniClass.Crc32("S7"u8)));
        Assert.Equal(-1, ini.GetInt("S99"u8, "v"u8, -1));
    }

    [Fact]
    public void GettersReadValuesAsRetailDoes()
    {
        var (ini, _, _, _) = Load(
            "[G]\nf=2.5\npct=50%\nbad=x\nhex=$1F\nhexh=20h\nneg=-12abc\nyes=yes\nno=False\nodd=maybe\n" +
            "name=  spaced value  \ncls=splinerandomseekeffect\n");
        Assert.Equal(2.5f, ini.GetFloat("G"u8, "f"u8, 1f));
        Assert.Equal(0.5f, ini.GetFloat("G"u8, "pct"u8, 1f));
        Assert.Equal(3f, ini.GetFloat("G"u8, "bad"u8, 3f));
        Assert.Equal(3f, ini.GetFloat("G"u8, "none"u8, 3f));
        Assert.Equal(0x1F, ini.GetInt("G"u8, "hex"u8, 0));
        Assert.Equal(0x20, ini.GetInt("G"u8, "hexh"u8, 0));
        Assert.Equal(-12, ini.GetInt("G"u8, "neg"u8, 0));
        Assert.True(ini.GetBool("G"u8, "yes"u8, false));
        Assert.False(ini.GetBool("G"u8, "no"u8, true));
        Assert.True(ini.GetBool("G"u8, "odd"u8, true));
        Span<byte> buf = stackalloc byte[8];
        Assert.Equal(6, ini.GetString("G"u8, "name"u8, ""u8, buf));
        Assert.Equal("spaced", S(buf[..6].ToArray()));
        Assert.Equal(2, ini.GetString("G"u8, "missing"u8, " de "u8, buf));
        byte[][] names = [B("RObjLookAtEffect"), B("SplineRandomSeekEffect")];
        Assert.Equal(1, ini.GetEnum("G"u8, "cls"u8, -1, names));
        Assert.Equal(-1, ini.GetEnum("G"u8, "name"u8, -1, names));
    }
}
