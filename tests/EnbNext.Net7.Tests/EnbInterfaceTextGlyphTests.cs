using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's glyph-quad build 006D64C0 part 2 and the shader choice 006D5F40, on elements made by the
/// constructor 006D47C0. Each case sets the inputs the build reads, then runs it with 0; the expected corners and UVs are worked
/// out from the asm's float order in the comments.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextGlyphTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleManager? _savedStyles = EnbTextStyleManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);
    private readonly EnbTextStyleManager _manager;
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextGlyphTests()
    {
        var device = (EnbNext.RetailRender.Tests.RecordingDX8Device)_dx8.Device;
        device.DeviceCaps = device.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        _dx8.Caps!.DeviceCaps = _dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        _manager = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 800, 600);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
        EnbTextStyleManager.Instance = _manager;
        EnbSharedTextSurface.Drop();
        _files.AddBytes("strip.tga", Tga(64, 4, (x, y) => x is 1 or 2 or 5 or 8 or 9 or 10));
        _font = new EnbInterfaceFont("strip.tga", 2, 1f);
        _manager.Fonts[0].Name.AssignCString(Z("space6"));
        _manager.Fonts[0].Scale = 0.5f;
        _manager.Fonts[0].Font = _font;
    }

    public void Dispose()
    {
        EnbSharedTextSurface.Drop();
        EnbTextStyleManager.Instance = _savedStyles;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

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

    /// <summary>An element made by 006D47C0, then the build's inputs: side 64, W 100, H 16 (two strips, 64 and 36
    /// wide), a 640 x 480 display (kx = ky = 1.0f), scale 1, no anchors (+0x2C 1, +0x30 3), the box +-320 / +-240 and
    /// the cut 0..100 x 0..16; colour 1 equal to its copy.</summary>
    private EnbInterfaceTextElementRenderObj Element()
    {
        var o = new EnbInterfaceTextElementRenderObj(Z("Nope"), null, Z("hi"));
        o.TextTexture.Size = 64;
        o.Field2C4 = 100;
        o.Field2C8 = 16;
        (o.DisplayWidth, o.DisplayHeight) = (640, 480);
        o.FontScale = 1f;
        (o.Field2F4, o.Field2F8, o.Field2FC) = (1f, -1f, 1f);
        (o.Field4DC, o.Field4E0) = (1f, 1f);
        (o.Field430, o.Field434, o.Field438, o.Field43C) = (-320, 320, 240, -240);
        (o.Field420, o.Field424, o.Field428, o.Field42C) = (0, 100, 0, 16);
        (o.Field418, o.Field41C, o.Field444) = (0, 0, 0);
        (o.Byte407, o.Byte4C5) = (0, 0);
        (o.Style.Dword2C, o.Style.Dword30) = (1, 3);
        o.Colour494 = new System.Numerics.Vector4(0.5f, 0.25f, 1f, 1f);
        o.Colour4A4 = o.Colour494;
        return o;
    }

    private static (float X, float Y, float U, float V) Corner(EnbInterfaceTextElementRenderObj o, int i)
    {
        o.GetVertexPosition(i, out float x, out float y, out _);
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(o.Model!.Material!, 0, false)!;
        return (x, y, uv[i].X, uv[i].Y);
    }

    [Fact]
    public void TwoStripsGiveTwoQuadsWithTheirTextureColumnsAndRows()
    {
        var o = Element();
        o.BuildGlyphs(0);
        // strips = __ftol(100 * (1 / 64) + 1.0f) = 2; n = 1 * 2 * 2.
        Assert.Equal((byte)1, o.Byte4C5);
        Assert.Equal(4, o.Field4C8);
        Assert.Equal(8, o.FieldE0);
        Assert.Equal(4, o.NumPolys);
        Assert.Equal((4, 8), (o.Model!.DynamicPolygonCount, o.Model.DynamicVertexCount));
        // Strip 0: px 0, qw 64, py 0, qh 16, e 0 -> ya 0, yb -16; u 0..1; V 0, vb = (16 / 16) * 0.25 + 0.
        Assert.Equal((0f, -16f, 0f, 0.25f), Corner(o, 0));
        Assert.Equal((64f, -16f, 1f, 0.25f), Corner(o, 1));
        Assert.Equal((0f, 0f, 0f, 0f), Corner(o, 2));
        Assert.Equal((64f, 0f, 1f, 0f), Corner(o, 3));
        // Strip 1: px 64, qw 36; u1 = 36 * (1 / 64); its rows start at v0 = (1 * 16) * (1 / 64).
        Assert.Equal((64f, -16f, 0f, 0.5f), Corner(o, 4));
        Assert.Equal((100f, -16f, 0.5625f, 0.5f), Corner(o, 5));
        Assert.Equal((64f, 0f, 0f, 0.25f), Corner(o, 6));
        Assert.Equal((100f, 0f, 0.5625f, 0.25f), Corner(o, 7));
        // Block 0 takes colour 1 with the alpha min(+0x4A0, +0x2FC).
        Assert.Equal(new System.Numerics.Vector4(0.5f, 0.25f, 1f, 1f), o.Colours[0]);
        Assert.Equal((byte)1, o.ColourFlags[0]);
    }

    [Fact]
    public void TheCutClipsTheStripsAndTheirTextureColumns()
    {
        var o = Element();
        (o.Field420, o.Field424) = (10, 80);
        o.BuildGlyphs(0);
        // Strip 0: c0 = 10 above x 0 -> L 10, w 54, u0 = (10 / 64) * 1.0f.
        Assert.Equal((10f, -16f, 0.15625f, 0.25f), Corner(o, 0));
        Assert.Equal((64f, -16f, 1f, 0.25f), Corner(o, 1));
        // Strip 1: w + x = 100 above c1 80 -> w 16, u1 = 16 * (1 / 64).
        Assert.Equal((64f, -16f, 0f, 0.5f), Corner(o, 4));
        Assert.Equal((80f, -16f, 0.25f, 0.5f), Corner(o, 5));
    }

    [Fact]
    public void AStripOutsideTheCutIsSkippedButStillAdvancesTheColumn()
    {
        var o = Element();
        o.Field424 = 50;
        o.BuildGlyphs(0);
        // Strip 1 starts at x 64, above c1 50: only strip 0's four corners, clipped to 50.
        Assert.Equal(4, o.FieldE0);
        Assert.Equal((50f, -16f, 0.78125f, 0.25f), Corner(o, 1));
    }

    [Fact]
    public void CurrentQuadsAreKeptUntilTheColourChanges()
    {
        var o = Element();
        o.BuildGlyphs(0);
        o.Field2F4 = 2f;
        o.BuildGlyphs(0);
        // +0x4C5 set and +0x4C8 equal to n: the epilogue, nothing rebuilt.
        Assert.Equal((64f, -16f, 1f, 0.25f), Corner(o, 1));
        o.Colour494.X = 0f;
        o.BuildGlyphs(0);
        // The colour differs from its copy: +0x4C5 cleared, rebuilt at scale 2, +0x494 stepped by 1.0f and kept at 0.5f.
        Assert.Equal(0.5f, o.Colour494.X);
        Assert.Equal((128f, -32f, 1f, 0.25f), Corner(o, 1));
        Assert.Equal(8, o.FieldE0);
    }

    [Fact]
    public void ASecondPassDrawsColourTwoOffsetFirst()
    {
        var o = Element();
        (o.Field444, o.Field418, o.Field41C) = (1, 5, 2);
        o.Colour4B4 = new System.Numerics.Vector4(0f, 0f, 0f, 1f);
        o.BuildGlyphs(0);
        // n = 2 * 2 * 2; pass 1 first: x0 = FILD 0 - (0 - FILD 5) = 5, y0 = 0 - FILD 2 -> py -2, ya -2, yb -18.
        Assert.Equal(8, o.Field4C8);
        Assert.Equal(16, o.FieldE0);
        Assert.Equal((5f, -18f, 0f, 0.25f), Corner(o, 0));
        Assert.Equal((0f, -16f, 0f, 0.25f), Corner(o, 8));
        // The shadow's corners have colour 2.
        var words = o.Model!.Material!.GetColourArray(0, false)!;
        Assert.Equal((0xFF000000u, false), ((uint)words[0], (uint)words[8] == 0xFF000000u));
        // Block 0 ends with pass 0's colour.
        Assert.Equal(new System.Numerics.Vector4(0.5f, 0.25f, 1f, 1f), o.Colours[0]);
    }

    [Theory]
    [InlineData(2, 4, 100f, 16f)] // at the lower and the right end
    [InlineData(0, 0, 50f, 8f)] // in the middle
    public void TheTextLiesByItsAnchor(int down, int across, float left, float above)
    {
        var o = Element();
        (o.Style.Dword2C, o.Style.Dword30) = (down, across);
        o.BuildGlyphs(0);
        Assert.Equal((-left, above - 16f, 0f, 0.25f), Corner(o, 0));
        Assert.Equal((64f - left, above, 1f, 0f), Corner(o, 3));
        Assert.Equal((100f - left, above - 16f, 0.5625f, 0.5f), Corner(o, 5));
    }

    [Fact]
    public void AnotherNumberOfQuadsIsBuiltAnew()
    {
        var o = Element();
        o.BuildGlyphs(0);
        Assert.Equal(8, o.FieldE0);
        // Current, but with a second pass: n 8 is not +0x4C8.
        o.Field444 = 1;
        o.BuildGlyphs(0);
        Assert.Equal((8, 16), (o.Field4C8, o.FieldE0));
    }

    [Fact]
    public void TheAlphaIsTheLesserOfBoth()
    {
        var o = Element();
        o.Colour494.W = o.Colour4A4.W = 0.75f;
        o.BuildGlyphs(0);
        Assert.Equal(0.75f, o.Colours[0].W);
        o.Field2FC = 0.5f;
        o.Byte4C5 = 0;
        o.BuildGlyphs(0);
        Assert.Equal(0.5f, o.Colours[0].W);
    }

    [Fact]
    public void TheBoxOfTheObjectCutsOnEachSide()
    {
        var o = Element();
        // x 20 to 90, and 4 to 12 below the upper edge.
        (o.Field430, o.Field434, o.Field438, o.Field43C) = (20, 90, -4, -12);
        o.BuildGlyphs(0);
        // Strip 0: c0 20 -> L 20, u0 = 20 / 64; r0 4 -> py -4, V = (4 / 16) * 0.25; h 8 -> dv = (8 / 16) * 0.25.
        Assert.Equal((20f, -12f, 0.3125f, 0.1875f), Corner(o, 0));
        Assert.Equal((64f, -4f, 1f, 0.0625f), Corner(o, 3));
        // Strip 1: c1 90 -> w 26; its rows start at 0.25.
        Assert.Equal((90f, -12f, 0.40625f, 0.4375f), Corner(o, 5));
    }

    [Fact]
    public void ACutWithoutAWidthLeavesOneColumn()
    {
        var o = Element();
        (o.Field420, o.Field424) = (30, 30);
        o.BuildGlyphs(0);
        // c1 = c0 + 1 = 31; the strip begins at 30 and takes c1 - x for its width (as in retail, not what is left of it).
        Assert.Equal(4, o.FieldE0);
        Assert.Equal((30f, -16f, 0.46875f, 0.25f), Corner(o, 0));
        Assert.Equal((61f, -16f, 0.484375f, 0.25f), Corner(o, 1));
    }

    [Fact]
    public void TheSizeFollowsTheScaleOfTheFontAndTheReferenceResolution()
    {
        var o = Element();
        o.FontScale = 2f;
        o.BuildGlyphs(0);
        Assert.Equal((128f, -32f, 1f, 0.25f), Corner(o, 1));
        Assert.Equal((200f, -32f, 0.5625f, 0.5f), Corner(o, 5));
        o = Element();
        o.SetReferenceResolution(2f, 4f);
        o.BuildGlyphs(0);
        Assert.Equal((32f, -4f, 1f, 0.25f), Corner(o, 1));
    }

    [Fact]
    public void AQuadHasALeastSize()
    {
        var o = Element();
        o.Field2F4 = 0.001f; // 0.064 wide and 0.016 high
        o.BuildGlyphs(0);
        Assert.Equal((0f, -0.1f, 0f, 0.25f), Corner(o, 0));
        Assert.Equal((0.1f, -0.1f, 1f, 0.25f), Corner(o, 1));
    }

    [Fact]
    public void ATextTurnsRoundItsMiddleLine()
    {
        var o = Element();
        o.Field2F8 = -0.5f; // a quarter of its height from each side
        o.BuildGlyphs(0);
        Assert.Equal((0f, -12f, 0f, 0.25f), Corner(o, 0));
        Assert.Equal((0f, -4f, 0f, 0f), Corner(o, 2));
        // Turned over: the same place, its rows the other way round.
        o.Field2F8 = 1f;
        o.Byte4C5 = 0;
        o.BuildGlyphs(0);
        Assert.Equal((0f, -16f, 0f, 0f), Corner(o, 0));
        Assert.Equal((0f, 0f, 0f, 0.25f), Corner(o, 2));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AStyleWithOneColourHasItTwiceAndItsPlaceIsAPartOfTheScreen() => EnbInstalledInterfaceRig.With(rig =>
    {
        var style = new EnbTextStyle();
        style.CopyFrom(EnbTextStyleManager.Instance!.FindStyle("TOOLTIP_FONT\0"u8)!);
        style.ColourNames[1].AssignCString("no such colour\0"u8);
        style.F38 = 0.25f;
        var o = new EnbInterfaceTextElementRenderObj(style, null, "a\0"u8);
        Assert.NotNull(o.Colour1E0);
        Assert.Same(o.Colour1E0, o.Colour1E4);
        Assert.Equal(120f, o.Position47C.Y);
        o.ReleaseRef();
    });

    [Fact]
    public void AnotherPlaceIsBuiltAnew()
    {
        var o = Element();
        var m = EnbMatrix3D.Identity;
        for (int i = 0; i < 3; i++)
        {
            if (i == 0) m.M14 = 1f;
            else if (i == 1) m.M24 = 1f;
            else m.M34 = 1f;
            o.Byte4C5 = 1;
            o.SetTransform(in m);
            Assert.Equal((i, 0), (i, (int)o.Byte4C5));
            o.Byte4C5 = 1;
            o.SetTransform(in m);
            Assert.Equal((i, 1), (i, (int)o.Byte4C5)); // the same place
        }
    }

    [Fact]
    public void TheCursorDoublesTheQuadsAndDrawsUnderEachStripWhenItsTextureHasASide()
    {
        var o = Element();
        o.Byte407 = 1;
        o.CursorTexture.Size = 0;
        o.BuildGlyphs(0);
        // k 2: n 8; a cursor texture without a side (FILD 0 not above 0.0f) adds no corners.
        Assert.Equal(8, o.Field4C8);
        Assert.Equal(8, o.FieldE0);
        o.Byte4C5 = 0;
        o.CursorTexture.Size = 8;
        o.BuildGlyphs(0);
        Assert.Equal(16, o.FieldE0);
        float cw = (float)_font.TextWidth(Z("_")) / 8f;
        float ch = (float)_font.Height() / 8f;
        float drop = 16f * BitConverter.Int32BitsToSingle(0x3DAAAAAB);
        // Strip 0's cursor follows its glyph quad: (px, yb - drop) uv (cw * 0.2f, ch), ..., (x2, ya - drop) uv (cw * 0.8f, 0).
        Assert.Equal((0f, -16f - drop, cw * BitConverter.Int32BitsToSingle(0x3E4CCCCD), ch), Corner(o, 4));
        Assert.Equal((64f, 0f - drop, cw * BitConverter.Int32BitsToSingle(0x3F4CCCCD), 0f), Corner(o, 7));
    }

    [Theory]
    [InlineData(0, 0x984B7u)]
    [InlineData(1, 0x98477u)]
    [InlineData(2, 0x98437u)]
    [InlineData(3, 0x98497u)]
    [InlineData(4, 0x90457u)]
    [InlineData(5, 0x94417u)]
    [InlineData(6, 0x94417u | 0x40000u)]
    [InlineData(7, 0x984B7u)]
    [InlineData(-1, 0x984B7u)]
    public void TheShaderFollowsTheStyleModeOfTheFont(int mode, uint expected)
    {
        var o = Element();
        o.FontIndex = 1;
        o.Style.Dword18 = mode;
        o.Style.Dword14 = 99;
        Assert.Equal(expected, o.SelectShader());
    }
}
