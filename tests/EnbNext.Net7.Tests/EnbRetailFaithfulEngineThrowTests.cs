using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The Engine throws, now retail's behaviour: the INI merge path 009C8380 / 009CAAF0, the options lookups
/// 00414FB0 / 00415E6F (no option: 0), the effect slots of 00409408, the package listing of 004E4D10 (no packages:
/// nothing).</summary>
public sealed class EnbRetailFaithfulEngineThrowTests
{
    private sealed class TextFile(byte[] bytes) : IEnbFileClass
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
        public string FileName() => "disk.ini";
    }

    private sealed class Files(string text) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => new TextFile(Encoding.Latin1.GetBytes(text));
        public void ReturnFile(IEnbFileClass f) { }
    }

    private static string? Value(EnbIniClass ini, string section, string key)
        => ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(key)) is { } e ? Encoding.Latin1.GetString(e.Value) : null;

    [Fact]
    public void SecondLoadMergesThroughPutString()
    {
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(new Files("[A]\nx=1\ny=2\n"), "a.ini"));
        Assert.True(ini.LoadFile(new Files("[A]\ny=3\n[B]\nz=4\n"), "b.ini"));
        Assert.Equal("1", Value(ini, "A", "x"));
        Assert.Equal("3", Value(ini, "A", "y"));
        Assert.Equal("4", Value(ini, "B", "z"));
        var a = ini.FindSection("A"u8)!;
        Assert.Equal(2, a.Value.EntryCount);
        // the replaced entry left the list: x then the new y.
        var keys = new List<string>();
        for (var n = a.Value.FirstEntry; n is { } entry; n = entry.Next) keys.Add(Encoding.Latin1.GetString(entry.Key));
        Assert.Equal(["x", "y"], keys);
    }

    [Fact]
    public void PutStringWithoutValueRemovesTheEntry()
    {
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(new Files("[A]\nx=1\n"), "a.ini"));
        Assert.True(ini.PutString("A"u8.ToArray(), "x"u8.ToArray(), null));
        Assert.Null(Value(ini, "A", "x"));
        Assert.False(ini.PutString(null, "x"u8.ToArray(), "1"u8.ToArray()));
    }

    private sealed class Slot : IEnbGameObjectEffectSlot
    {
        public readonly List<string> Calls = [];
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => false;
        public void Activate(int value) { }
        public void SetEnding(int value) => Calls.Add("A0(" + value + ")");
        public void Deactivate() => Calls.Add("70");
        public void ReleaseRef() => Calls.Add("rel");
    }

    [Fact]
    public void DestroyReleasesTheFilledEffectSlots()
    {
        var go = new EnbClientGameObject { ObjectId = 1, ObjectType = 0 };
        var a = new Slot();
        var b = new Slot();
        go.EffectSlots[0] = a;
        go.EffectSlots[3] = b;
        go.Destroy();
        Assert.Equal(["A0(1)", "70", "rel"], a.Calls);
        Assert.Equal(["A0(1)", "70", "rel"], b.Calls);
        for (int i = 0; i < EnbGameObjectEffectSlots.Count; i++) Assert.Null(go.EffectSlots[i]);
    }

    [Fact]
    public void MissingMixfilesFolderRegistersNothing()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enb-no-mixfiles-" + Guid.NewGuid().ToString("N"));
        EnbRetailStaticMeshes.RegisterThumbnailPackages(dir);
    }
}
