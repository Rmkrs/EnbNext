using System.Globalization;
using System.Reflection;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The MainView debug overlay producers, 00750260 (the audio sample page) and 00510440 (the PROFILE_DATA
/// page), with the StringClass helpers 009CF640 / 00510BE0 and _vsnprintf's conversions they use. The WW3D sync time is
/// the asset manager's wrapper, so the class runs with the other shared-globals tests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewOverlayTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbMainViewOverlayTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    private readonly EnbProfileRegistryScope _registry = new();

    public void Dispose()
    {
        _registry.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbMainViewDebugOverlay.AudioManager = null;
        EnbProfileManager.FrameCounter = 0;
        EnbProfileManager.ResetTime = 0;
        EnbProfileManager.TickPeriod = 0;
        EnbMainView.ProfileTime = 0;
    }

    private sealed class TextObject : IEnbDebugTextObject
    {
        public readonly List<(string Text, uint Colour)> Lines = [];
        public void AddText(ReadOnlySpan<byte> text, uint colour) => Lines.Add((Encoding.Latin1.GetString(text), colour));
        public void RenderText() { }
        public void Vt4() { }
    }

    private sealed class SClient(int page, TextObject text) : IEnbMainViewSClient
    {
        public byte LandFlag => 0;
        public EnbMainView? MainView1354 => null;
        public uint Id112C => 0;
        public IEnbPresentedView? ActiveView1350 => null;
        public IEnbCockpitView? CockpitView135C => null;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => page;
        public IEnbMainViewDebugOverlay DebugOverlay => null!;
        public IEnbDebugTextObject? Text13C4 => text;
    }

    public class ClientProxy : DispatchProxy
    {
        public IEnbMainViewSClient? SClient;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => method!.Name == nameof(IEnbMainViewClient.GetSClient) ? SClient
                : method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }

    private sealed class Sample(string name) : IEnbDebugAudioSample
    {
        private readonly byte[] _name = Encoding.Latin1.GetBytes(name + "\0");
        public ReadOnlySpan<byte> Name => _name;
    }

    private sealed class Audio(int count2D, int count3D) : IEnbDebugAudioSamples
    {
        public int Sample2DCount => count2D;
        public int Sample3DCount => count3D;
        public IEnbDebugAudioSample? Get2DSample(int index) => index == 2 ? new Sample("Laser") : null;
        public IEnbDebugAudioSample? Get3DSample(int index) => index == 14 ? new Sample("AVeryLongSampleNameOfMoreThan31Bytes") : null;
    }

    private static string Run(byte[] format, Action<Writer> args, int size = 0x200)
    {
        var buffer = new byte[size];
        var w = new Writer(format, buffer);
        args(w);
        w.Result = w.Finish();
        int n = Array.IndexOf(buffer, (byte)0);
        return Encoding.Latin1.GetString(buffer, 0, n < 0 ? size : n);
    }

    /// <summary>Calls the ref struct in order (a class wrapper per argument call).</summary>
    private sealed class Writer(byte[] format, byte[] buffer)
    {
        private readonly List<object> _args = [];
        public int Result;
        public Writer I(int v) { _args.Add(v); return this; }
        public Writer S(string v) { _args.Add(v); return this; }
        public Writer F(float v) { _args.Add(v); return this; }
        public int Finish()
        {
            var p = new EnbCrtSnprintf(buffer, format);
            foreach (var a in _args)
            {
                if (a is int i) p.Int(i);
                else if (a is float f) p.Float(f);
                else p.Str(Encoding.Latin1.GetBytes((string)a + "\0"));
            }
            return p.End();
        }
    }

    [Fact]
    public void TheSnprintfConversionsPadAsTheCrtDoes()
    {
        Assert.Equal("3  abc" + new string(' ', 22), Run("%-2d %-25s"u8.ToArray(), w => w.I(3).S("abc")));
        Assert.Equal(" 1.50  " + "    " + "7   " + " (" + "  42" + ")\n", Run(" %-6.2f    %-4d (%4d)\n"u8.ToArray(), w => w.F(1.5f).I(7).I(42)));
    }

    [Fact]
    public void TheSnprintfConversionsWriteFloatsIntsAndLimits()
    {
        Assert.Equal(" 1.50      7    (  42)\n", Run(" %-6.2f    %-4d (%4d)\n"u8.ToArray(), w => w.F(1.5f).I(7).I(42)));
        Assert.Equal("-2.50 |", Run("%-6.2f|"u8.ToArray(), w => w.F(-2.5f)));
        Assert.Equal("-2147483648 100%", Run("%d 100%%"u8.ToArray(), w => w.I(int.MinValue)));
        var buffer = new byte[4];
        var p = new EnbCrtSnprintf(buffer, "abcdef"u8);
        Assert.Equal(-1, p.End());
        Assert.Equal("abcd"u8.ToArray(), buffer);
    }

    [Fact]
    public void FormatAndAppendGrowTheStringAsRetail()
    {
        var s = new EnbStringClass();
        var stack = new byte[0x200];
        "ab"u8.CopyTo(stack);
        s.SetFormatted(stack);
        Assert.Equal("ab"u8.ToArray(), s.Text.ToArray());
        Assert.Equal(3, s.Capacity);
        Assert.Equal(2, s.CachedLength);
        var t = new EnbStringClass();
        t.AssignCString("cde\0"u8);
        t.SetLength(0);
        s.Append(t);
        Assert.Equal("abcde"u8.ToArray(), s.Text.ToArray());
        Assert.Equal(5, s.CachedLength);
        Assert.Equal(3, t.CachedLength);
        Assert.Equal(6, s.Capacity);
        s.Append(new EnbStringClass());
        Assert.Equal(5, s.CachedLength);
    }

    private static EnbMainView View(int page, TextObject text)
    {
        var client = DispatchProxy.Create<IEnbMainViewClient, ClientProxy>();
        ((ClientProxy)(object)client).SClient = new SClient(page, text);
        return new EnbMainView { Client = client };
    }

    private static string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture).PadRight(6);

    [Fact]
    public void ThePageShowsTheLastTextAndRebuildsEveryQuarterSecond()
    {
        var text = new TextObject();
        var view = View(3, text);
        var parent = new EnbProfileNode("Root\0"u8.ToArray(), null) { TotalTime = 4f };
        var a = new EnbProfileNode("Render\0"u8.ToArray(), null) { TotalCalls = 10, TotalTime = 2f };
        var b = new EnbProfileNode("Sim\0"u8.ToArray(), null) { TotalTime = 1f };
        parent.Child = a;
        a.Sibling = b;
        view.ProfileIterator1E8 = new EnbProfileIterator(parent, null);
        EnbProfileManager.FrameCounter = 5;
        EnbProfileManager.ResetTime = 0;
        EnbProfileManager.TickPeriod = 0.008;
        EnbProfileManager.ReadTimeStamp = () => 1000;
        EnbMainView.ProfileTime = 0;
        _dx8.TextureClock = 1000;
        try
        {
            view.RenderProfileData();
            Assert.Single(text.Lines);
            Assert.Equal(0xFF00FF00u, text.Lines[0].Colour);
            _dx8.TextureClock = 1100;
            view.RenderProfileData();
            string expected = new string('\n', 15) + "PROFILE DATA for Root\n\n"
                + "   Name                      %parent  %total  ms/f   ms/call   calls/f\n\n"
                + "0  " + "Render".PadRight(25) + " " + F(50f) + "   " + F(25f) + "  " + F(400f) + " " + F(200f) + "    " + "2   " + " (" + "  10" + ")\n"
                + "1  " + "Sim".PadRight(25) + " " + F(25f) + "   " + F(12.5f) + "  " + F(200f) + "   --       -- \n"
                + "   " + "MISSING TIME".PadRight(25) + " " + F(25f) + "   " + F(12.5f) + "  " + F(200f) + "\n";
            Assert.Equal(expected, text.Lines[1].Text);
            Assert.Equal(1000u, EnbMainView.ProfileTime);
            _dx8.TextureClock = 1250;
            view.RenderProfileData();
            Assert.Equal(1250u, EnbMainView.ProfileTime);
            var other = View(2, text);
            other.RenderProfileData();
            Assert.Equal(3, text.Lines.Count);
        }
        finally
        {
            EnbProfileManager.ReadTimeStamp = System.Diagnostics.Stopwatch.GetTimestamp;
        }
    }

    [Fact]
    public void TheSamplePageListsTheSixteenSamplesOfEachKind()
    {
        var text = new TextObject();
        var sclient = new SClient(2, text);
        EnbMainViewDebugOverlay.AudioManager = new Audio(16, 16);
        EnbMainViewDebugOverlay.SampleNames3D[14 * 0x20 + 0x1F] = (byte)'!';
        EnbMainViewDebugOverlay.RenderSampleOverlay(sclient, true);
        var (page, colour) = Assert.Single(text.Lines);
        Assert.Equal(0xFFFFFFFFu, colour);
        Assert.StartsWith(new string('\n', 12) + new string('-', 54) + "\n2D Sample 0: *NONE\n2D Sample 1: *NONE\n2D Sample 2: Laser\n", page);
        Assert.Contains("\n" + new string('-', 56) + "\n3D Sample 0: *NONE\n", page);
        // strncpy leaves slot 14 unterminated: %s runs on into slot 15 (the tables are one block, as in retail).
        Assert.EndsWith("3D Sample 14: AVeryLongSampleNameOfMoreThan31!NONE\n3D Sample 15: *NONE\n" + new string('-', 56) + "\n", page);
        Assert.Equal("Laser\0\0"u8.ToArray(), EnbMainViewDebugOverlay.SampleNames2D.AsSpan(0x40, 7).ToArray());

        EnbMainViewDebugOverlay.AudioManager = new Audio(16, 8);
        EnbMainViewDebugOverlay.RenderSampleOverlay(sclient, false);
        EnbMainViewDebugOverlay.AudioManager = new Audio(8, 8);
        EnbMainViewDebugOverlay.RenderSampleOverlay(sclient, false);
        EnbMainViewDebugOverlay.RenderSampleOverlay(new SClient(1, text), false);
        Assert.Single(text.Lines);
    }
}
