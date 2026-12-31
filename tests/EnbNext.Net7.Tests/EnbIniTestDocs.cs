using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Retail INI documents (EnbIniClass) loaded from test text through IniDocumentLoadFile 009C82E0 and a factory
/// over that text (standing for PTR_00BC77DC and its FileClass).</summary>
public static class EnbIniTestDocs
{
    public sealed class TextFile(string name, byte[] bytes) : IEnbFileClass
    {
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
        private int _at;
        public bool IsAvailable(int forced) => true;
        public bool IsOpen { get; private set; }
        public int Open(int mode) { IsOpen = true; _at = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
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
        public void Close() => IsOpen = false;
        public string FileName() => name;
    }

    public sealed class TextFiles(string text) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => new TextFile(name, Encoding.Latin1.GetBytes(text));
        public void ReturnFile(IEnbFileClass file) { }
    }

    public static EnbIniClass Load(string text)
    {
        var ini = new EnbIniClass();
        ini.LoadFile(new TextFiles(text), "test.ini");
        return ini;
    }
}
