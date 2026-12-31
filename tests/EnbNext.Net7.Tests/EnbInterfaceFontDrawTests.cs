using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The interface font's vtable 00AFE94C (006BBC90, 006BCC40, 006BCBB0, 006BBC20, 006BBC40, 006BCC70, 006BCED0,
/// 006BCF00, 006BBC60, 006BCCE0, 006BCD20, 006BCD60, 006BCDA0) and the text drawing 006BC950.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceFontDrawTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);

    public EnbInterfaceFontDrawTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static byte[] Tga(int width, int height, Func<int, int, bool> opaque)
    {
        var bytes = new byte[18 + width * height * 4];
        bytes[2] = 2;
        bytes[12] = (byte)width;
        bytes[14] = (byte)height;
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            if (opaque(x, y))
                new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }.CopyTo(bytes, 18 + (y * width + x) * 4);
        return bytes;
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    /// <summary>A strip font: '!' two columns, '"' one, '#' three ('H' none).</summary>
    private EnbInterfaceFont Strip(int spacing, float scale = 0.5f)
    {
        _files.AddBytes("strip.tga", Tga(64, 4, (x, y) => x is 1 or 2 or 5 or 8 or 9 or 10));
        return new EnbInterfaceFont("strip.tga", spacing, scale);
    }

    private List<string> CopiesAfter(int mark)
        => ((RecordingDX8Device)_dx8.Device).Calls.Skip(mark).Where(c => c.StartsWith("CopyRects", StringComparison.Ordinal)).ToList();

    [Fact]
    public void WidthsAddTheSpacingAndANegativeSpacingIsTakenOffOnce()
    {
        var font = Strip(2);
        Assert.Equal(4, font.CharWidth(0x21));
        Assert.Equal(4, font.CharWidth(0x121));
        Assert.Equal((2 + 2) + (1 + 2) + (3 + 2), font.TextWidth(Z("!\"#")));
        Assert.Equal(0, font.TextWidth(Z("")));
        var tight = Strip(-1);
        Assert.Equal((2 - 1) + (3 - 1) + 1, tight.TextWidth(Z("!#")));
        Assert.Equal(0, tight.WidthOfH());
    }

    [Fact]
    public void ANullTextReportsAndIsZeroWide()
    {
        var font = Strip(0);
        var reports = new List<(uint, uint, int)>();
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, file, line));
        try
        {
            Assert.Equal(0, font.TextWidth(null));
            font.DrawText(null, font.Surface!);
        }
        finally
        {
            EnbRetailReport.DiagnosticManager = saved;
        }
        Assert.Equal([(0x00B92254u, 0x00B92220u, 0x1E8), (0x00B92254u, 0x00B92220u, 0x1B7)], reports);
    }

    [Fact]
    public void HeightsLeadingAndSpacingSetters()
    {
        var font = Strip(2);
        Assert.Equal(4, font.Height());
        Assert.Equal(4, font.LineHeight());
        // m = -(4 / 2) = -2: below it the leading is m.
        Assert.Equal(-2, font.SetLeading(-5));
        Assert.Equal(-2, font.FieldD24);
        Assert.Equal(3, font.SetLeading(3));
        Assert.Equal(7, font.LineHeight());
        // Below the spacing the font was made with: unchanged.
        Assert.Equal(2, font.SetSpacing(1));
        Assert.Equal(2, font.Spacing);
        Assert.Equal(5, font.SetSpacing(5));
        Assert.Equal(5, font.Spacing);
        Assert.Equal((0, 0), font.GetStaticPair());
        Assert.True(EnbInterfaceFont.StaticPairRegistered);
    }

    [Fact]
    public void TheScreenScalersAreTheScaledPixelsTimesTheShareOfTheDisplay()
    {
        var font = Strip(1, 0.5f);
        int text = font.TextWidth(Z("!#"));
        Assert.Equal((float)text * 0.5f * (10f / 800f), font.ScreenTextWidth(Z("!#"), 10f));
        Assert.Equal((float)3 * 0.5f * (10f / 800f), font.ScreenCharWidth(0x21, 10f));
        Assert.Equal((float)4 * 0.5f * (3f / 600f), font.ScreenHeight(3f));
        font.SetLeading(2);
        Assert.Equal((float)6 * 0.5f * (3f / 600f), font.ScreenLineHeight(3f));
    }

    [Fact]
    public void TheTextIsCopiedGlyphByGlyphWithTheSpacingFilledBySpaceStrips()
    {
        var font = Strip(2);
        var destination = EnbSurfaceClass.Create(_dx8, 64, 4, 7);
        int mark = ((RecordingDX8Device)_dx8.Device).Calls.Count;
        font.DrawText(Z("! #"), destination);
        Assert.Equal([
            "CopyRects 1 0 3 4 0 0", "CopyRects 0 0 2 4 2 0",
            "CopyRects 0 0 0 4 4 0", "CopyRects 0 0 2 4 4 0",
            "CopyRects 8 0 11 4 6 0", "CopyRects 0 0 2 4 9 0"], CopiesAfter(mark));
    }

    [Fact]
    public void ASpacingAboveFourIsFilledInStripsOfFour()
    {
        var font = Strip(6);
        var destination = EnbSurfaceClass.Create(_dx8, 64, 4, 7);
        int mark = ((RecordingDX8Device)_dx8.Device).Calls.Count;
        font.DrawText(Z("!"), destination);
        Assert.Equal(["CopyRects 1 0 3 4 0 0", "CopyRects 0 0 4 4 2 0", "CopyRects 0 0 2 4 6 0"], CopiesAfter(mark));
    }

    [Fact]
    public void ASpaceAfterTheFirstByteWithANegativeSpacingIsCopiedFromBeforeIt()
    {
        // 32 x 32 grid: '!' (col 1, row 2) has (2, 4) and (3, 4); the space (col 0, row 2) is two columns wide.
        _files.AddBytes("grid.tga", Tga(32, 32, (x, y) => y == 4 && x is 2 or 3));
        var font = new EnbInterfaceFont("grid.tga", -1, 1f);
        var destination = EnbSurfaceClass.Create(_dx8, 32, 32, 7);
        int mark = ((RecordingDX8Device)_dx8.Device).Calls.Count;
        font.DrawText(Z("! "), destination);
        Assert.Equal(["CopyRects 2 4 4 5 0 0", "CopyRects 0 4 1 5 2 0"], CopiesAfter(mark));
    }

    [Fact]
    public void TheLastReleaseDestroysTheFontAndReleasesItsSurface()
    {
        var font = Strip(0);
        int live = EnbSurfaceClass.LiveOfThread;
        var surface = font.Surface;
        Assert.Equal(1, surface.RefCount);
        font.Release();
        Assert.True(font.Freed);
        Assert.True(font.Surface.IsNull);
        Assert.Equal(live - 1, EnbSurfaceClass.LiveOfThread);
    }

    /// <summary>006BBCC0 on a font that has no surface any more.</summary>
    [Fact]
    public void TheDestructorOfAFontWithoutASurfaceReleasesNothing()
    {
        var font = Strip(0);
        int live = EnbSurfaceClass.LiveOfThread;
        font.ScalarDeletingDestructor(0);
        font.ScalarDeletingDestructor(1);
        Assert.Equal((true, live - 1), (font.Freed, EnbSurfaceClass.LiveOfThread));
    }
}
