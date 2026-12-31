using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The fonts the player chooses (fontdatabase.cpp 006C38F0..006C5C60) and what was left of a text's own functions (fontsys.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChosenFontTests : IDisposable
{
    private const int Same = EnbTextStyleManager.AsItWas;

    private sealed class Options : IEnbFontOptions, IDisposable
    {
        private readonly Dictionary<string, nint> _entries = [];
        public int Saves;

        public string this[string name]
        {
            get => ((EnbHeapString*)_entries[name])->ToString();
            set
            {
                if (!_entries.TryGetValue(name, out nint at))
                {
                    _entries[name] = at = (nint)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbHeapString));
                    ((EnbHeapString*)at)->Construct();
                }
                ((EnbHeapString*)at)->AssignManaged(value);
            }
        }

        public EnbHeapString* FindOption(ReadOnlySpan<byte> name) => _entries.TryGetValue(Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]), out nint at) ? (EnbHeapString*)at : null;
        public void Save() => Saves++;

        public void Dispose()
        {
            foreach (nint at in _entries.Values)
            {
                ((EnbHeapString*)at)->Destruct();
                EnbRetailHeap.FreeMemory((void*)at);
            }
            _entries.Clear();
        }
    }

    private const string FontSys =
        "[ALL_FONTS]\r\n0=strip.tga\r\n1=other.tga\r\n" +
        "[INIT-0]\r\nResWidth=640\r\nResHeight=480\r\nFontID0=chat\r\nFont0=strip.tga\r\nScale0=1\r\nSpacing0=1\r\n" +
        "[INIT-1]\r\nResWidth=800\r\nResHeight=600\r\nFontID0=chat\r\nFont0=strip.tga\r\nScale0=1\r\nSpacing0=2\r\nFontID1=title\r\nFont1=other.tga\r\nScale1=0.5\r\nSpacing1=1\r\nFontID2=bare\r\n" +
        "[INIT-2]\r\nResWidth=1024\r\nResHeight=768\r\nFontID0=chat\r\nFont0=other.tga\r\n";

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFontOptions? _optionsBefore = EnbTextStyleManager.Options;
    private readonly List<int> _lines = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Options _options = new();
    private readonly EnbTextStyleManager _fonts;

    public EnbChosenFontTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbTextStyleManager.Options = _options;
        _fonts = NewFonts();
    }

    private EnbTextStyleManager NewFonts()
    {
        byte[] strip = EnbInterfaceTextTestSetup.Tga(64, 4, (x, _) => x is 1 or 2 or 5 or 8 or 9 or 10), other = EnbInterfaceTextTestSetup.Tga(128, 8, (x, _) => x is 1 or 2 or 3 or 7);
        _setup.Files.AddBytes("other.tga", other);
        return EnbTextStyleLoadFiles.Manager(new EnbTextStyleLoadFiles().Add("fontsys.ini", FontSys).AddBytes("strip.tga", strip).AddBytes("other.tga", other), 800, 600);
    }

    public void Dispose()
    {
        _fonts.Destroy();
        _options.Dispose();
        _setup.Dispose();
        EnbTextStyleManager.Options = _optionsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    private EnbFontResolutionSet Set => _fonts.Resolutions[1]!;
    private static string Text(in EnbStringClass s) => Encoding.Latin1.GetString(s.Text);

    [Fact]
    public void AFontIsMadeAnewWhenSomethingOfItChanges()
    {
        var entry = _fonts.Fonts[0];
        var font = entry.Font!;
        Assert.Equal((1, 2, 1f), (font.RefCount, font.Spacing, font.Scale));
        // Nothing changes: the same one, with the spacing of the set again.
        font.Spacing = 9;
        _fonts.ChangeFont("chat\0"u8, 0, 1f, 2, Same, false);
        _fonts.ChangeFont("chat\0"u8, 2, float.NaN, Same, Same, false);
        _fonts.ChangeFont("chat\0"u8, uint.MaxValue, Same, Same, Same, false);
        Assert.Same(font, entry.Font);
        Assert.Equal((2, 1f), (font.Spacing, Set.Scales[0]));

        _fonts.ChangeFont("chat\0"u8, 1, Same, Same, Same, false);
        Assert.True(font.Freed);
        Assert.Equal(("other.tga", "other.tga", "strip.tga"), (Text(Set.FontFiles[0]), Text(Set.FontFiles[1]), Text(Set.SavedFontFiles[0])));
        font = entry.Font!;
        Assert.Equal((1, false, 2, 1f, 8), (font.RefCount, font.Freed, font.Spacing, font.Scale, font.Height()));

        _fonts.ChangeFont("chat\0"u8, Same, 2f, Same, Same, false);
        Assert.Equal((true, 2f, 2f, 2f), (font.Freed, entry.Font!.Scale, entry.Scale, Set.Scales[0]));
        font = entry.Font;
        _fonts.ChangeFont("chat\0"u8, Same, Same, 5, Same, false);
        Assert.Equal((true, 5, 5, 5), (font.Freed, entry.Font!.Spacing, entry.Font.BaseSpacing, Set.Spacings[0]));
        // A smaller one too, as the font is a new one.
        _fonts.ChangeFont("chat\0"u8, Same, Same, -1, Same, false);
        Assert.Equal((-1, -1), (entry.Font!.Spacing, Set.Spacings[0]));

        // A leading goes to the font there is, and is kept as the font takes it: at least minus half its height.
        font = entry.Font;
        _fonts.ChangeFont("chat\0"u8, Same, Same, Same, 3, false);
        Assert.Same(font, entry.Font);
        Assert.Equal((3, 3), (font.FieldD24, Set.Field98[0]));
        _fonts.ChangeFont("chat\0"u8, Same, Same, Same, -100, false);
        Assert.Equal((-4, -4), (font.FieldD24, Set.Field98[0]));
        // A new font has it too.
        _fonts.ChangeFont("chat\0"u8, Same, Same, Same, Same, true);
        Assert.Equal((true, -4), (font.Freed, entry.Font!.FieldD24));
        Assert.Empty(_lines);
        Assert.Equal((0.5f, 1), (_fonts.Fonts[1].Font!.Scale, _fonts.Fonts[1].Font!.RefCount));
        Assert.Equal(1, _fonts.Resolutions[0]!.Spacings[0]);
    }

    /// <summary>Another size of the window: what the player has chosen for that one.</summary>
    [Fact]
    public void AnotherSizeHasWhatHeChoseForIt()
    {
        (_setup.Dx8.ResolutionWidth, _setup.Dx8.ResolutionHeight) = (640, 480);
        _fonts.TakeSize();
        _options["chat"] = "800x600:other.tga:1.5,7,0";
        (_setup.Dx8.ResolutionWidth, _setup.Dx8.ResolutionHeight) = (800, 600);
        Assert.True(_fonts.TakeSize());
        Assert.Equal((1, 1.5f, 7), (_fonts.GetFontFile("chat\0"u8), _fonts.Fonts[0].Font!.Scale, _fonts.GetFontSpacing("chat\0"u8)));
        Assert.Equal(1.5f, _fonts.Fonts[0].Scale);
        Assert.False(_fonts.TakeSize());
        (_setup.Dx8.ResolutionWidth, _setup.Dx8.ResolutionHeight) = (640, 480);
        Assert.True(_fonts.TakeSize());
        Assert.Equal((0, 1f, 1), (_fonts.GetFontFile("chat\0"u8), _fonts.Fonts[0].Font!.Scale, _fonts.GetFontSpacing("chat\0"u8)));
    }

    [Fact]
    public void WhatIsNotThereIsReported()
    {
        var font = _fonts.Fonts[0].Font;
        _fonts.ChangeFont("nope\0"u8, 1, 2f, 3, 4, true);
        _fonts.ChangeFont("bare\0"u8, 1, 2f, 3, 4, true);
        _fonts.RestoreFont("nope\0"u8);
        _fonts.RestoreFont("bare\0"u8);
        Assert.Equal([0x39E, 0x3A0, 0x3DD, 0x3DF], _lines);
        _lines.Clear();
        Assert.Equal((-1, -1f, -1, -1), (_fonts.GetFontFile("nope\0"u8), _fonts.GetFontScale("nope\0"u8), _fonts.GetFontSpacing("nope\0"u8), _fonts.GetFontLeading("nope\0"u8)));
        Assert.Equal([0x402, 0x417, 0x425, 0x432], _lines);
        _lines.Clear();
        Assert.Equal(("strip.tga", "other.tga", null, null), (_fonts.GetFontName(0), _fonts.GetFontName(1), _fonts.GetFontName(2), _fonts.GetFontName(uint.MaxValue)));
        Assert.Equal([0x40B, 0x40B], _lines);
        _lines.Clear();
        // A display smaller than every set.
        _setup.Dx8.ResolutionWidth = 320;
        _fonts.ChangeFont("chat\0"u8, 1, 2f, 3, 4, true);
        _fonts.RestoreFont("chat\0"u8);
        Assert.Equal((-1, -1f, -1, -1), (_fonts.GetFontFile("chat\0"u8), _fonts.GetFontScale("chat\0"u8), _fonts.GetFontSpacing("chat\0"u8), _fonts.GetFontLeading("chat\0"u8)));
        _fonts.ReadFontOptions();
        _fonts.WriteFontOptions();
        Assert.Equal([0x39B, 0x3DA, 0x3FF, 0x414, 0x422, 0x42F, 0x448, 0x461], _lines);
        Assert.Equal((0, font), (_options.Saves, _fonts.Fonts[0].Font));
        // One that is as large as a set takes it.
        _setup.Dx8.ResolutionWidth = 640;
        _setup.Dx8.ResolutionHeight = 480;
        Assert.Equal(1, _fonts.GetFontSpacing("chat\0"u8));
        // Wide enough for the next one, but a line too low.
        _setup.Dx8.ResolutionWidth = 800;
        _setup.Dx8.ResolutionHeight = 599;
        Assert.Equal(1, _fonts.GetFontSpacing("chat\0"u8));
        _setup.Dx8.ResolutionHeight = 600;
        Assert.Equal(2, _fonts.GetFontSpacing("chat\0"u8));
    }

    [Theory]
    [InlineData(0.95f, "0.9")]
    [InlineData(0.65f, "0.6")]
    [InlineData(1.05f, "1.0")]
    [InlineData(1.15f, "1.1")]
    [InlineData(1.25f, "1.3")]
    [InlineData(0.7f, "0.7")]
    [InlineData(-0.25f, "-0.3")]
    public void AScaleIsWrittenAsPrintfWritesIt(float scale, string text)
    {
        _options["chat"] = "";
        _fonts.ChangeFont("chat\0"u8, Same, scale, Same, Same, false);
        _fonts.WriteFontOptions();
        Assert.Equal($@"800x600:strip.tga:{text},2,0\n", _options["chat"]);
    }

    [Fact]
    public void AFontIsAsTheFileHasItAgain()
    {
        _fonts.ChangeFont("chat\0"u8, 1, 3f, 7, 2, false);
        Assert.Equal((1, 3f, 7, 2), (_fonts.GetFontFile("chat\0"u8), _fonts.GetFontScale("chat\0"u8), _fonts.GetFontSpacing("chat\0"u8), _fonts.GetFontLeading("chat\0"u8)));
        var font = _fonts.Fonts[0].Font!;
        _fonts.RestoreFont("chat\0"u8);
        Assert.Equal((0, 1f, 2, 0), (_fonts.GetFontFile("chat\0"u8), _fonts.GetFontScale("chat\0"u8), _fonts.GetFontSpacing("chat\0"u8), _fonts.GetFontLeading("chat\0"u8)));
        var now = _fonts.Fonts[0].Font!;
        Assert.Equal((true, 1f, 1f, 2, 0, 4), (font.Freed, _fonts.Fonts[0].Scale, now.Scale, now.Spacing, now.FieldD24, now.Height()));
        // A file that is not among the names.
        Set.FontFiles[0].AssignCString("strip.tg\0"u8);
        Assert.Equal(-1, _fonts.GetFontFile("chat\0"u8));
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheOptionsKeepALineForEachDisplay()
    {
        _options["chat"] = "";
        _options["title"] = @"800x600:strip.tga:0.3,1,0\n640x480:other.tga:1.5,3,-2\n800x600:other.tga:9.0,9,9\n1024x768:strip.tga:1.0,2,3\n";
        _fonts.ChangeFont("chat\0"u8, 1, 1.25f, 4, 1, false);
        _fonts.ChangeFont("title\0"u8, Same, 2f, Same, Same, false);
        _fonts.WriteFontOptions();
        Assert.Equal(1, _options.Saves);
        Assert.Equal(@"800x600:other.tga:1.3,4,1\n", _options["chat"]);
        Assert.Equal(@"800x600:other.tga:2.0,1,0\n640x480:other.tga:1.5,3,-2\n1024x768:strip.tga:1.0,2,3\n", _options["title"]);

        // Read again by another one, the first line of the display.
        _options["title"] = @"640x480:other.tga:1.5,3,-2\n800x600:strip.tga:0.3,6,2\n800x600:other.tga:9.0,9,9";
        var others = NewFonts();
        var before = others.Fonts[0].Font!;
        others.ReadFontOptions();
        Assert.Equal((1, 1.3f, 4, 1), (others.GetFontFile("chat\0"u8), others.GetFontScale("chat\0"u8), others.GetFontSpacing("chat\0"u8), others.GetFontLeading("chat\0"u8)));
        Assert.Equal((0, 0.3f, 6, 2), (others.GetFontFile("title\0"u8), others.GetFontScale("title\0"u8), others.GetFontSpacing("title\0"u8), others.GetFontLeading("title\0"u8)));
        Assert.Equal((true, 1.3f, 1.3f, 8, 1, 4), (before.Freed, others.Fonts[0].Scale, others.Fonts[0].Font!.Scale, others.Fonts[0].Font!.Height(), others.Fonts[0].Font!.FieldD24, others.Fonts[1].Font!.Height()));
        others.Destroy();
        Assert.Empty(_lines);
    }

    [Fact]
    public void AFontWithoutAnOptionIsPassedOver()
    {
        _options["title"] = "";
        _fonts.WriteFontOptions();
        Assert.Equal((1, @"800x600:other.tga:0.5,1,0\n"), (_options.Saves, _options["title"]));
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData(@"640x480:other.tga:1.5,3,-2\n", 0)]
    [InlineData("800x600:other.tga", 0x515)]
    [InlineData("800x600:third.tga:1.0,2,3", 0x519)]
    [InlineData("800x600:OTHER.tga:1.0,2,3", 0x519)]
    [InlineData("800x600:other.tga:1.0,2", 0x51C)]
    [InlineData("800x600:other.tga:", 0x51C)]
    public void AnOptionThatMeansNothingLeavesTheFont(string option, int line)
    {
        _options["chat"] = option;
        var font = _fonts.Fonts[0].Font;
        _fonts.ReadFontOptions();
        Assert.Same(font, _fonts.Fonts[0].Font);
        Assert.Equal(("strip.tga", 1f, 2), (Text(Set.FontFiles[0]), Set.Scales[0], Set.Spacings[0]));
        Assert.Equal(line == 0 ? [] : [line], _lines);
    }

    [Theory]
    [InlineData("1.0,2,3", true, 1f, 2, 3)]
    [InlineData(" -.5e1, +7, -8 and more", true, -5f, 7, -8)]
    [InlineData("2.,4294967297,0", true, 2f, 1, 0)]
    [InlineData("\t1,\n2,\v\f\r3", true, 1f, 2, 3)]
    [InlineData("\b1,2,3", false, 0f, 0, 0)]
    [InlineData("1,\u000e2,3", false, 1f, 0, 0)]
    [InlineData("3e,1,2", false, 3f, 0, 0)]
    [InlineData("1 ,2,3", false, 1f, 0, 0)]
    [InlineData(".,2,3", false, 0f, 0, 0)]
    [InlineData("1,x,3", false, 1f, 0, 0)]
    [InlineData("1,2;3", false, 1f, 2, 0)]
    [InlineData("1,2,-", false, 1f, 2, 0)]
    public void TheNumbersAreReadAsSscanfReadsThem(string text, bool all, float scale, int spacing, int leading)
    {
        Assert.Equal(all, EnbTextStyleManager.ScanNumbers(Encoding.Latin1.GetBytes(text), out float a, out int b, out int c));
        Assert.Equal((scale, spacing, leading), (a, b, c));
    }

    [Fact]
    public void NothingIsLeftOfThem()
    {
        _options["chat"] = @"800x600:other.tga:1.5,3,-2\n640x480:strip.tga:1.0,2,3";
        (int, int, uint) before = default;
        for (int i = 0; i < 20; i++)
        {
            var fonts = NewFonts();
            fonts.ReadFontOptions();
            fonts.ChangeFont("title\0"u8, 0, 2f, 1, 1, false);
            fonts.WriteFontOptions();
            fonts.RestoreFont("chat\0"u8);
            var (a, b) = (fonts.Fonts[0].Font!, fonts.Fonts[1].Font!);
            fonts.LoadStyles(new EnbTextStyleLoadFiles().Add("page.ini", "[STR-0]\r\nStringID=LINE\r\n"), "page.ini");
            var style = fonts.FindStyle("LINE\0"u8)!;
            Assert.False(style.Destroyed);
            fonts.Destroy();
            Assert.Equal((true, 0), (style.Destroyed, fonts.Styles.Count));
            Assert.Equal((true, true, null, 0, 0), (a.Freed, b.Freed, fonts.Fonts[0].Font, fonts.Resolutions.Count, fonts.FontNames.Count));
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
            if (i == 2) before = now;
            else if (i > 2) Assert.Equal(before, now);
        }
    }

    // ---- a text's own ----

    [Fact]
    public void ATextIsUnderlinedAndBlinks()
    {
        var text = _setup.Element("ab");
        try
        {
            Assert.Equal("ab"u8.ToArray(), text.Text.Text.ToArray());
            text.Byte4C5 = 1;
            Assert.True(text.CursorTexture.Text == null);
            text.SetUnderlined(true);
            Assert.Equal((1, 0, "_\0"), (text.Byte407, text.Byte4C5, Encoding.Latin1.GetString(text.CursorTexture.HeldText)));
            text.Byte4C5 = 1;
            text.SetUnderlined(false);
            Assert.Equal((0, 0), (text.Byte407, text.Byte4C5));
            text.Colour494.W = 0.25f;
            text.SetBlinking(true);
            Assert.Equal((1, 0.25f), (text.Byte4E6, text.Colour494.W));
            text.SetBlinking(false);
            Assert.Equal((0, 1f), (text.Byte4E6, text.Colour494.W));
            text.SetReferenceResolution(2f, 0.99f);
            Assert.Equal((2f, 1f), (text.Field4DC, text.Field4E0));
            text.SetReferenceResolution(float.NaN, 3f);
            text.SetReferenceResolution(0f, float.NaN);
            Assert.Equal((2f, 3f), (text.Field4DC, text.Field4E0));
            text.SetReferenceResolution(1f, 1f);
            Assert.Equal((1f, 1f), (text.Field4DC, text.Field4E0));
        }
        finally
        {
            text.ReleaseRef();
        }
    }
}
