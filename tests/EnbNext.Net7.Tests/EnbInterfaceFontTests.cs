using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The interface font object, part 1: the constructor 006BBAC0, its load 006BC3A0 and glyph bounds 006BC120,
/// the surface from a file 0094D610 / 00925F80 / 00948F70 / 009AF110, the column test 0094E2A0 and the alpha bounds
/// 0094DFC0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceFontTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);

    public EnbInterfaceFontTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    /// <summary>An uncompressed 32-bit top-down TGA (descriptor 0x28) whose pixels are opaque white where
    /// <paramref name="opaque"/> says, else transparent black.</summary>
    private static byte[] Tga(int width, int height, Func<int, int, bool> opaque)
    {
        var bytes = new byte[18 + width * height * 4];
        bytes[2] = 2;
        bytes[12] = (byte)width;
        bytes[13] = (byte)(width >> 8);
        bytes[14] = (byte)height;
        bytes[15] = (byte)(height >> 8);
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (!opaque(x, y)) continue;
            int at = 18 + (y * width + x) * 4;
            bytes[at] = bytes[at + 1] = bytes[at + 2] = bytes[at + 3] = 0xFF;
        }
        return bytes;
    }

    private static float F(int n, int d) => (float)n / d;

    [Fact]
    public void AStripFontCountsTheFilledColumnsFromCode0x21()
    {
        _files.AddBytes("strip.tga", Tga(64, 4, (x, y) => (x is 1 or 2 or 5) && y == 3));
        var font = new EnbInterfaceFont("strip.tga", 3, 0.5f);
        Assert.Equal(800f, font.DisplayWidth);
        Assert.Equal(600f, font.DisplayHeight);
        Assert.Equal(0.5f, font.Scale);
        Assert.Equal(3, font.Spacing);
        Assert.Equal(3, font.BaseSpacing);
        Assert.Equal(1f, font.HeightUV);
        Assert.Equal(4, font.PixelHeight);
        Assert.Equal(1, font.RefCount);
        Assert.Equal(7, font.Surface!.Format);
        Assert.Equal(1, font.Surface.RefCount);
        for (int c = 0; c < 0x21; c++)
        {
            Assert.Equal(0f, font.U[c]);
            Assert.Equal(0f, font.Width[c]);
            Assert.Equal(0, font.PixelWidth[c]);
        }
        Assert.Equal(F(1, 64), font.U[0x21]);
        Assert.Equal(F(2, 64), font.Width[0x21]);
        Assert.Equal(2, font.PixelWidth[0x21]);
        Assert.Equal(F(5, 64), font.U[0x22]);
        Assert.Equal(F(1, 64), font.Width[0x22]);
        Assert.Equal(1, font.PixelWidth[0x22]);
        // Past the last filled column every code starts at the width with no columns.
        Assert.Equal(1f, font.U[0x23]);
        Assert.Equal(0f, font.Width[0xFF]);
        Assert.Equal(0, font.PixelWidth[0xFF]);
        Assert.All(font.V, v => Assert.Equal(0f, v));
    }

    [Fact]
    public void AGridFontIsMeasuredByItsGlyphsAlpha()
    {
        // 32 x 32: 2 x 2 cells. 'A' (col 1, row 4) has (3, 9); 'B' (col 2, row 4) has (4, 9) and (5, 9).
        _files.AddBytes("grid.tga", Tga(32, 32, (x, y) => y == 9 && x is 3 or 4 or 5));
        var font = new EnbInterfaceFont("grid.tga", -2, 1f);
        Assert.Equal(-2, font.Spacing);
        // top = 1 (both glyphs start one row into their cells), bottom 1: one pixel high.
        Assert.Equal(1, font.PixelHeight);
        Assert.Equal(F(1, 32), font.HeightUV);
        float shift = F(1, 32);
        Assert.Equal(shift + (float)4 * 2f / 32f, font.V[0x41]);
        Assert.Equal(shift + 0f, font.V[0]);
        // 'A' sets the advance: right - left = 1, with the spacing -2 not above 0 -> 1 - (-2) = 3.
        Assert.Equal(F(3, 32), font.U[0x41]);
        Assert.Equal(F(1, 32), font.Width[0x41]);
        Assert.Equal(1, font.PixelWidth[0x41]);
        Assert.Equal(F(4, 32), font.U[0x42]);
        Assert.Equal(F(2, 32), font.Width[0x42]);
        Assert.Equal(2, font.PixelWidth[0x42]);
        // Empty glyphs before 'A': x0 + 1 less the negative spacing; after it: x0 + the advance.
        Assert.Equal(0f, font.U[0]);
        Assert.Equal(F(3, 32), font.Width[0]);
        Assert.Equal(3, font.PixelWidth[0]);
        Assert.Equal(F(6, 32), font.U[0x43]);
        Assert.Equal(F(3, 32), font.Width[0x43]);
        Assert.Equal(3, font.PixelWidth[0x43]);
    }

    [Fact]
    public void TheGridStepIsASixteenthOfTheSurface()
    {
        // Nothing opaque: 006BC120 still runs over the grid the load made.
        _dx8.MissingTexture = new RecordingDX8Device.Texture(32, 32, 1, 21);
        var font = new EnbInterfaceFont("none.tga", 0, 1f);
        // The missing file: ".tga" asked as ".dds", then the missing surface (a copy of the missing texture's level 0).
        Assert.Equal(["none.tga", "none.dds"], _files.Asked);
        var device = (RecordingDX8Device)_dx8.Device;
        Assert.Contains((32, 32, 21u), device.ImageSurfaceRequests);
        Assert.Contains("CopyRects 0 0 32 32 0 0", device.Calls);
        // Every cell empty: its bounds stay crossed (min = the cell's far corner), so no glyph sets an advance and each
        // is x0 + 1 wide; top = 2 (the cell height) and bottom 0 make the byte height 0 - 2 + 1 = 0xFF.
        Assert.Equal(F(1, 32), font.Width[0]);
        Assert.Equal(1, font.PixelWidth[0]);
        Assert.Equal(F(30, 32), font.U[0x0F]);
        Assert.Equal(0xFF, font.PixelHeight);
        Assert.Equal(255f / 32f, font.HeightUV);
        Assert.Equal(F(2, 32) + (float)1 * 2f / 32f, font.V[0x11]);
        Assert.Equal(7, font.Surface!.Format);
    }

    [Fact]
    public void AZeroDisplaySizeReportsAndUsesOne()
    {
        _dx8.ResolutionWidth = 0;
        _dx8.ResolutionHeight = 0;
        var reports = new List<(uint, uint, int)>();
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, file, line));
        try
        {
            _files.AddBytes("s.tga", Tga(64, 4, (x, y) => false));
            var font = new EnbInterfaceFont("s.tga", 0, 1f);
            Assert.Equal(1f, font.DisplayWidth);
            Assert.Equal(1f, font.DisplayHeight);
        }
        finally
        {
            EnbRetailReport.DiagnosticManager = saved;
        }
        Assert.Equal([(0x00B92218u, 0x00B92220u, 0x233), (0x00B92210u, 0x00B92220u, 0x234)], reports);
    }

    [Fact]
    public void ColumnAndBoundsReadTheAlphaNibbleOfA4R4G4B4()
    {
        var dx8 = EnbTextStyleLoadFiles.Display(640, 480);
        var surface = EnbSurfaceClass.Create(dx8, 4, 4, 7);
        var bytes = (RecordingDX8Device.ByteSurface)surface.D3DSurface!;
        // A4R4G4B4: the alpha is the high nibble of each pixel's second byte.
        bytes.Bytes[2 * bytes.Pitch + 1 * 2 + 1] = 0x10;
        bytes.Bytes[3 * bytes.Pitch + 2 * 2 + 1] = 0x0F; // colour only: no alpha
        Assert.True(surface.ColumnIsEmpty(0));
        Assert.False(surface.ColumnIsEmpty(1));
        Assert.True(surface.ColumnIsEmpty(2));
        int minX = 0, minY = 0, maxX = 4, maxY = 4;
        surface.AlphaBounds(ref minX, ref minY, ref maxX, ref maxY);
        Assert.Equal((1, 2, 1, 2), (minX, minY, maxX, maxY));
        // Nothing in the rect: min becomes the rect's max corner and max its min corner.
        minX = 2; minY = 0; maxX = 4; maxY = 2;
        surface.AlphaBounds(ref minX, ref minY, ref maxX, ref maxY);
        Assert.Equal((4, 2, 2, 0), (minX, minY, maxX, maxY));
    }

    [Fact]
    public void TheManagerMakesAFontForEachFontFile()
    {
        var files = new EnbTextStyleLoadFiles()
            .Add("fontsys.ini", "[INIT-0]\r\nResWidth=0\r\nResHeight=0\r\nFont2=f.tga\r\nScale2=2\r\nSpacing2=1\r\n")
            .AddBytes("f.tga", Tga(64, 4, (x, y) => x == 40));
        var m = EnbTextStyleLoadFiles.Manager(files, 640, 480);
        var font = m.Fonts[2].Font!;
        Assert.Equal(1, font.RefCount);
        Assert.Equal(2f, font.Scale);
        Assert.Equal(1, font.Spacing);
        Assert.Equal(640f, font.DisplayWidth);
        Assert.Equal(F(40, 64), font.U[0x21]);
        Assert.Null(m.Fonts[0].Font);
    }
}
