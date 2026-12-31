using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>An ini file of the game is read without garbage. What is made is the document.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbIniReadTests
{
    // A file that gives so many bytes at once, and says how long it is, or something else.
    private sealed class Slow(byte[] bytes, int atOnce, int says) : IEnbFileClass, IEnbFileFactory
    {
        private int _at;
        public int Closed, Returned;
        public IEnbFileClass GetFile(string name) => this;
        public void ReturnFile(IEnbFileClass file) => Returned++;
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
        public bool IsAvailable(int forced) => true;
        public bool IsOpen => true;
        public int Open(int mode) { _at = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
            int n = Math.Min(Math.Min(buffer.Length, atOnce), bytes.Length - _at);
            bytes.AsSpan(_at, n).CopyTo(buffer);
            _at += n;
            return n;
        }
        public int Seek(int offset, int origin) => 0;
        public int Write(ReadOnlySpan<byte> buffer) => 0;
        public int Size() => says;
        public uint GetDateTime() => 0;
        public int Tell() => _at;
        public void Close() => Closed++;
        public string FileName() => "a.ini";
    }

    private static string Text(int sections)
    {
        var text = new StringBuilder();
        for (int i = 0; i < sections; i++) text.Append($"[BASE-{i}]\r\nFILE=ship{i}.w3d ; its model\r\nName=\u00e9{i}\r\nRadius={i}.5\r\n");
        return text.ToString();
    }

    [Theory]
    [InlineData(int.MaxValue, 0)]
    [InlineData(1000, 0)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(777, 1)]
    [InlineData(int.MaxValue, 2)]
    public void ItIsTheWholeFile(int atOnce, int says)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(Text(2000));
        var file = new Slow(bytes, atOnce, says switch { 0 => bytes.Length, 1 => 0, _ => bytes.Length / 3 });
        var ini = EnbRenderStateListStore.ReadIni(file, "a.ini")!;
        Assert.Equal((2000, 1, 1), (ini.SectionCount, file.Closed, file.Returned));
        for (int i = 0; i < 2000; i += 199)
            Assert.Equal(($"ship{i}.w3d", $"\u00e9{i}", i + 0.5f), (EnbRetailIni.GetString(ini, $"BASE-{i}", "FILE", "", 100), EnbRetailIni.GetString(ini, $"BASE-{i}", "Name", "", 100), EnbRetailIni.GetFloat(ini, $"BASE-{i}", "Radius", 0f)));
    }

    [Fact]
    public void OnlyTheDocumentIsMade()
    {
        string text = Text(5000);
        byte[] bytes = Encoding.Latin1.GetBytes(text);
        var file = new Slow(bytes, int.MaxValue, bytes.Length);
        long Made(Func<object?> what)
        {
            long had = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(what());
            return GC.GetAllocatedBytesForCurrentThread() - had;
        }

        // The parser keeps its tables for the next one, so the first of each is not asked.
        for (int i = 0; i < 2; i++) (_, _) = (EnbRetailIniDocument.ParseRetail(text), EnbRenderStateListStore.ReadIni(file, "a.ini"));
        long document = Made(() => EnbRetailIniDocument.ParseRetail(text)), read = Made(() => EnbRenderStateListStore.ReadIni(file, "a.ini"));
        Assert.Equal(document, read);
    }

    [Fact]
    public void AFileWithoutAnythingIsADocument()
    {
        var file = new Slow([], int.MaxValue, 0);
        Assert.Equal(0, EnbRenderStateListStore.ReadIni(file, "a.ini")!.SectionCount);
        Assert.Equal((1, 1), (file.Closed, file.Returned));
    }
}
