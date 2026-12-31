using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Ini text files for the text style manager's loaders (IniDocumentLoadFile's file factory). Its Manager helper
/// sets the asset manager global, so it is in the shared collection.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
internal sealed class EnbTextStyleLoadFiles : IEnbFileFactory
{
    private sealed class IniTextFile(string name, byte[] bytes) : IEnbFileClass
    {
        private int _at;
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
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

    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every name asked for, in order.</summary>
    public readonly List<string> Asked = [];

    public EnbTextStyleLoadFiles Add(string name, string text) => AddBytes(name, Encoding.Latin1.GetBytes(text));

    public EnbTextStyleLoadFiles AddBytes(string name, byte[] bytes)
    {
        _files[name] = bytes;
        return this;
    }

    public IEnbFileClass? GetFile(string name)
    {
        Asked.Add(name);
        return _files.TryGetValue(name, out var bytes) ? new IniTextFile(name, bytes) : null;
    }

    public void ReturnFile(IEnbFileClass file) { }

    /// <summary>A DX8 wrapper on the recording device with the given display size (GetDisplayModeInfo), its missing
    /// texture a 4 x 4 A8R8G8B8 one.</summary>
    public static EnbDX8Wrapper Display(int width, int height)
    {
        var dx8 = EnbMainViewOptionsApplyTests.Dx8();
        dx8.ResolutionWidth = width;
        dx8.ResolutionHeight = height;
        dx8.BitDepth = 16; // TestCaps names no texture format: at 32 bits 009689A0 ends at R5G6B5, which has no alpha
        dx8.MissingTexture = new RecordingDX8Device.Texture(4, 4, 1, 21);
        return dx8;
    }

    /// <summary>The manager 006BE5C0 made with the asset manager global holding a wrapper of this display size and these
    /// files (PTR_00BC77DC); the global restored after.</summary>
    public static EnbTextStyleManager Manager(IEnbFileFactory files, int width, int height)
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = Display(width, height), FileFactory = files };
        try
        {
            return new EnbTextStyleManager(files);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }

    /// <summary>A fontsys.ini with one set that fits any display and no font files.</summary>
    public static EnbTextStyleLoadFiles Minimal() => new EnbTextStyleLoadFiles().Add("fontsys.ini", "[INIT-0]\r\nResWidth=0\r\nResHeight=0\r\n");
}

/// <summary>The text style manager's loaders run by its constructor 006BE5C0: fontsys.ini (006BF910 / 006BF330),
/// fontcode.ini / fontart.ini (006BFD00 with 006C25A0 / 006C2460 / 009CBC00), the clears (006C6150 / 006BEFD0 /
/// 006BF1F0) and the font choice 006C2080.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextStyleLoadTests
{
    private static byte[] C(string s) => Encoding.ASCII.GetBytes(s + "\0");

    private const string FontSys =
        "[ALL_FONTS]\r\n0=Verdana\r\n1=Arial\r\n3=Skipped\r\n" +
        "[BASE]\r\nFontID0=space6\r\nScale0=0.5\r\nSpacing0=2\r\nResWidth=640\r\nResHeight=480\r\n" +
        "[INIT-0]\r\nTemplate0=BASE\r\nResWidth=800\r\nResHeight=600\r\nFontID1=title\r\n" +
        "[INIT-2]\r\nResWidth=1024\r\nResHeight=768\r\nFontID0=big\r\nScale0=2\r\n";

    [Fact]
    public void FontSysReadsTheFontNamesAndTheInitSetsWithTheirTemplates()
    {
        var m = EnbTextStyleLoadFiles.Manager(new EnbTextStyleLoadFiles().Add("fontsys.ini", FontSys), 900, 700);
        Assert.Equal(2, m.FontNames.Count);
        Assert.Equal("Verdana", m.FontNames[0]);
        Assert.Equal("Arial", m.FontNames[1]);
        // INIT-1 is missing: the walk goes on until ten in a row are.
        Assert.Equal(2, m.Resolutions.Count);
        var a = m.Resolutions[0]!;
        Assert.Equal(800, a.Width);
        Assert.Equal(600, a.Height);
        Assert.Equal("800x600:", a.Name);
        Assert.Equal("space6"u8.ToArray(), a.FontIds[0].Text.ToArray());
        Assert.Equal(0.5f, a.Scales[0]);
        Assert.Equal(2, a.Spacings[0]);
        Assert.Equal("title"u8.ToArray(), a.FontIds[1].Text.ToArray());
        Assert.Equal(1f, a.Scales[1]);
        Assert.Equal(0.5f, a.SavedScales[0]);
        Assert.Equal(2, a.SavedSpacings[0]);
        var b = m.Resolutions[1]!;
        Assert.Equal("1024x768:", b.Name);
        Assert.Equal(2f, b.Scales[0]);
        // 900 x 700: INIT-0 fits, INIT-2 does not.
        Assert.Equal("space6"u8.ToArray(), m.Fonts[0].Name.Text.ToArray());
        Assert.Equal(0.5f, m.Fonts[0].Scale);
        Assert.Equal("title"u8.ToArray(), m.Fonts[1].Name.Text.ToArray());
        Assert.Null(m.Fonts[0].Font);
    }

    [Fact]
    public void TheLastSetThatFitsTheDisplayIsChosen()
    {
        var m = EnbTextStyleLoadFiles.Manager(new EnbTextStyleLoadFiles().Add("fontsys.ini", FontSys), 1024, 768);
        Assert.Equal("big"u8.ToArray(), m.Fonts[0].Name.Text.ToArray());
        Assert.Equal(2f, m.Fonts[0].Scale);
        Assert.Equal(0, m.Fonts[1].Name.Text.Length);
    }

    [Fact]
    public void NoSetFittingTheDisplayFaultsAsRetailDoes()
    {
        Assert.Throws<NullReferenceException>(() =>
            EnbTextStyleLoadFiles.Manager(new EnbTextStyleLoadFiles().Add("fontsys.ini", FontSys), 640, 480));
    }

    [Fact]
    public void ColoursAndEffectsAreReadFromFontCodeThenFontArt()
    {
        var files = EnbTextStyleLoadFiles.Minimal()
            .Add("fontcode.ini",
                "[COLOR-0]\r\nColorID=WHITE\r\nRGB=255,255,255\r\n" +
                "[COLOR-1]\r\nColorID=PART\r\nRGB= 10\r\n" +
                "[EFFECT-0]\r\nEffectID=Pulse1\r\nEffectType=pulse\r\nDirection=Bottom\r\nIntensity=0.5\r\nSpeed=2\r\nTime=3\r\nInitial=0.25\r\nOffset=1.5,-2\r\n" +
                "[EFFECT-1]\r\nEffectID=Plain\r\nEffectType=STRETCH\r\n")
            .Add("fontart.ini", "[COLOR-0]\r\nColorID=WHITE\r\nRGB=1,2,3\r\n[COLOR-4]\r\nColorID=GREY\r\nRGB=128,128,128\r\n");
        var m = EnbTextStyleLoadFiles.Manager(files, 640, 480);
        var white = m.FindColour(C("WHITE"))!;
        Assert.Equal((255, 255, 255), (white.Red, white.Green, white.Blue));
        Assert.Equal("WHITE"u8.ToArray(), white.Name.Text.ToArray());
        // One number: y keeps the key's CRC word, z the default's address word.
        var part = m.FindColour(C("PART"))!;
        Assert.Equal(10, part.Red);
        Assert.Equal(unchecked((int)EnbIniClass.Crc32("RGB"u8)), part.Green);
        Assert.Equal(0, part.Blue);
        Assert.Equal(128, m.FindColour(C("GREY"))!.Green);
        Assert.Equal(3, m.Colours.Count);
        var pulse = m.FindEffect(C("Pulse1"))!;
        Assert.Equal(1, pulse.Type);
        Assert.Equal(2, pulse.Direction);
        Assert.Equal(0.5f, pulse.Intensity);
        Assert.Equal(2f, pulse.Speed);
        Assert.Equal(3f, pulse.Time);
        Assert.Equal(0.25f, pulse.Initial);
        Assert.Equal(1.5f, pulse.OffsetX);
        Assert.Equal(-2f, pulse.OffsetY);
        var plain = m.FindEffect(C("Plain"))!;
        Assert.Equal(20, plain.Type);
        Assert.Equal(0, plain.Direction);
        // The load reads Intensity / Speed with the default 0.0 over the made 1.0f.
        Assert.Equal(0f, plain.Intensity);
        Assert.Equal(0f, plain.Speed);
    }

    [Fact]
    public void EffectTypesAndDirectionsCompareWithoutCase()
    {
        var s = new EnbStringClass();
        s.AssignCString(C("Scroll_Revert"));
        Assert.Equal(17, EnbTextStyleManager.EffectType(ref s));
        s.AssignCString(C("randletter"));
        Assert.Equal(5, EnbTextStyleManager.EffectType(ref s));
        s.AssignCString(C("PULSES"));
        Assert.Equal(0, EnbTextStyleManager.EffectType(ref s));
        s.AssignCString(C("top"));
        Assert.Equal(1, EnbTextStyleManager.EffectDirection(ref s));
        s.AssignCString(C("RANDOM"));
        Assert.Equal(5, EnbTextStyleManager.EffectDirection(ref s));
    }

    [Fact]
    public void TheClearsEmptyTheMapsAndFreeTheNames()
    {
        var m = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal().Add("fontart.ini", "[COLOR-0]\r\nColorID=A\r\nRGB=1,2,3\r\n"), 0, 0);
        var a = m.FindColour(C("A"))!;
        var style = new EnbTextStyle();
        m.Styles.GetOrAdd("S", () => style);
        m.ClearColoursAndEffects();
        m.ClearStyles();
        Assert.Equal(0, m.Colours.Count);
        Assert.Equal(0, m.Styles.Count);
        Assert.False(a.Name.HasBuffer);
        var set = m.Resolutions[0]!;
        set.Destroy();
        Assert.False(set.FontIds[0].HasBuffer);
        Assert.False(set.SavedFontFiles[7].HasBuffer);
        m.ClearResolutions();
        Assert.Equal(0, m.Resolutions.Count);
    }
}
