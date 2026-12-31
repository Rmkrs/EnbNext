using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The definition load of CreateEffectFromDefinition 006E9490.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEffectDefinitionLoadTests
{
    private sealed class MemoryFile(byte[] bytes) : IEnbFileClass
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
        public string FileName() => "effect.ini";
    }

    private sealed class Files(string text) : IEnbFileFactory
    {
        public string? Asked;
        public IEnbFileClass? GetFile(string name) { Asked = name; return new MemoryFile(Encoding.Latin1.GetBytes(text)); }
        public void ReturnFile(IEnbFileClass f) { }
    }

    private const string Ini =
        "[EFFECT-10]\nEffectClass=RObjEffect\nRObjScale=2.0\nRObjHSV=0.25,0.5,0.75\nStartDelay=0.5\nDuration=1.5\nCycleTime=0.25\n" +
        "[EFFECT-11]\nEffectClass=warpeffect\nStartDelay=-3\nDuration=INFINITE\n" +
        "[EFFECT-12]\nEffectClass=LineEffect\nDuration=2\nCycleTime=0.5\n" +
        "[EFFECT-13]\nEffectClass=RObjEffect\n" +
        "[EFFECT-20]\nEffectClass=RObjEffect\nStartDelay=0.1\nDurationLinkedEffectUseStartLink=1\nStartLinkID=21\nStartLinkDelay=0.2\n" +
        "[EFFECT-21]\nEffectClass=LineEffect\nStartDelay=0.3\nDurationLinkedEffectUseNextLink=yes\nNextLinkID=22\nDuration=2\n" +
        "[EFFECT-22]\nEffectClass=RObjEffect\nDuration=4\n" +
        "[EFFECT-30]\nNoClass=1\n";

    private static (bool Ok, EnbEffectDefinitionLoad D, float Speedup, List<(int, string)> Logs) Run(int id, uint duration, uint start,
        float speedup = 1f, int link = -1, bool force = false, float scale = 3f)
    {
        var logs = new List<(int, string)>();
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new Files(Ini);
        using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (line, text) => logs.Add((line, text)));
        try
        {
            Span<byte> section = stackalloc byte[0x100];
            float[] offset = [1f, 2f, 3f];
            bool ok = EnbEffectFactory.LoadDefinition(id, duration, start, scale, offset, ref speedup, link, force, section, out var d);
            return (ok, d, speedup, logs);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void TheDefinitionGivesClassScaleHsvStartDurationAndCycle()
    {
        var (ok, d, _, logs) = Run(10, 0, 1000);
        Assert.True(ok);
        Assert.Empty(logs);
        Assert.Equal(1, d.EffectClass);
        Assert.Equal(6f, d.Scale);
        Assert.Equal((1.25f, 2.5f, 3.75f), (d.Hsv0, d.Hsv1, d.Hsv2));
        Assert.Equal(1500u, d.Start);
        Assert.Equal(1500u, d.Duration);
        Assert.Equal(250u, d.Cycle);
        Assert.True(EnbEffectFactory.EffectDefinitionIni!.IsLoaded);
    }

    [Fact]
    public void AGivenDurationStaysUnlessForcedToInfinite()
    {
        Assert.Equal(777u, Run(10, 777, 0).D.Duration);
        Assert.Equal(777u, Run(11, 777, 0).D.Duration);
        var forced = Run(11, 777, 0, force: true);
        Assert.Equal(0xFFFFFFFFu, forced.D.Duration);
        Assert.Equal(2, forced.D.EffectClass);
        Assert.Equal(0u, forced.D.Start);
        Assert.Equal(0xFFFFFFFFu, Run(11, 0, 5).D.Duration);
    }

    [Fact]
    public void ClassThreeScalesByTheInverseSpeedup()
    {
        var (_, d, _, _) = Run(12, 0, 0, speedup: 4f);
        Assert.Equal(3, d.EffectClass);
        Assert.Equal(500u, d.Duration);
        Assert.Equal(125u, d.Cycle);
        var bad = Run(12, 0, 0, speedup: 0f);
        Assert.Equal(1f, bad.Speedup);
        Assert.Equal(2000u, bad.D.Duration);
    }

    [Fact]
    public void AMissingDurationLogsAndTakesOneSecond()
    {
        var (ok, d, _, logs) = Run(13, 0, 0);
        Assert.True(ok);
        Assert.Equal(1000u, d.Duration);
        Assert.Equal([(0x3F5, "00B9334C 13")], logs);
    }

    [Fact]
    public void TheLinkedWalkAddsDelaysAndTakesTheLastDuration()
    {
        // 20: delay 0.1 + StartLinkDelay 0.2 -> 21: delay 0.3, its Duration 2 (class 3: / speedup 2 = 1) -> 22: Duration 4.
        var (ok, d, _, _) = Run(10, 0, 100, speedup: 2f, link: 20);
        Assert.True(ok);
        Assert.Equal(4000u, d.Duration);
        float linked = 0.1f + 0f;
        linked = 0.2f + linked;
        linked = 0.3f + linked;
        linked = 2f * 0.5f + linked;
        Assert.Equal(100u + 500u + (uint)(long)(linked * 1000f), d.Start);
    }

    [Fact]
    public void AMissingSectionOrClassLogsAndFails()
    {
        var none = Run(99, 0, 0);
        Assert.False(none.Ok);
        Assert.Equal([(0x3C0, "00B930D4 99")], none.Logs);
        Assert.False(Run(30, 0, 0).Ok);
    }
}
