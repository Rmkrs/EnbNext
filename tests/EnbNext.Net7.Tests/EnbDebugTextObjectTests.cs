using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The sclient debug text pair +0x13C8 / +0x13C4 (00741180 from 0074184D, 00741BB0 at 007422F3), the
/// Font3DInstanceClass constructor 009829C0 / Build_Cached_Tables 00982AD0, Enable_Alpha 0096FC90 and the destructors
/// 00982A30 / 00982380.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbDebugTextObjectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbRectClass _savedScreen = EnbRender2DRenderer.ScreenResolution;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);

    public EnbDebugTextObjectTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
        EnbRender2DRenderer.ScreenResolution = new EnbRectClass(0f, 0f, 800f, 600f);
        // 508 x 4 strip: every glyph three filled columns and one empty (codes 0..0x7E 3 pixels wide).
        const int width = 0x7F * 4;
        var bytes = new byte[18 + width * 4 * 4];
        bytes[2] = 2;
        bytes[12] = width & 0xFF;
        bytes[13] = width >> 8;
        bytes[14] = 4;
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < width; x++)
        {
            if (x % 4 == 3) continue;
            int at = 18 + (y * width + x) * 4;
            bytes[at] = bytes[at + 1] = bytes[at + 2] = bytes[at + 3] = 0xFF;
        }
        _files.AddBytes("font_med10.tga", bytes);
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbRender2DRenderer.ScreenResolution = _savedScreen;
    }

    [Fact]
    public void TheFontInstanceScalesTheDataWidthsWithTheHalfHAsTheSpace()
    {
        var font = new EnbFont3DInstanceClass("font_med10.tga");
        Assert.Equal(3, font.FontData!.CharWidths['H']);
        Assert.Equal(1f, font.Scale);
        Assert.Equal(1f, font.SpaceSpacing);
        Assert.Equal(1f, font.InterCharSpacing);
        Assert.Equal(0f, font.MonoSpacing);
        Assert.Equal(3f, font.ScaledWidthTable['A']);
        Assert.Equal(4f, font.ScaledSpacingTable['A']);
        Assert.Equal(1f, font.ScaledWidthTable[0x20]);
        Assert.Equal(2f, font.ScaledSpacingTable[0x20]);
        Assert.Equal(0f, font.ScaledWidthTable[0x80]);
        Assert.Equal(1f, font.ScaledSpacingTable[0x80]);
        Assert.Equal(4f, font.ScaledHeight);
        font.MonoSpacing = 7f;
        font.Scale = 0.5f;
        font.BuildCachedTables();
        Assert.Equal(3.5f, font.ScaledSpacingTable['A']);
        Assert.Equal(1.5f, font.ScaledWidthTable['A']);
        Assert.Equal(2f, font.ScaledHeight);
        // An unordered mono spacing compares equal (TEST AH 0x40): the width plus the inter-character spacing.
        font.MonoSpacing = float.NaN;
        font.BuildCachedTables();
        Assert.Equal(2f, font.ScaledSpacingTable['A']);
    }

    [Fact]
    public void MakeBuildsTheFontAndTheTextObjectAndReleaseFreesBoth()
    {
        var pair = new EnbSClientDebugText();
        Assert.Null(pair.Font13C8);
        Assert.Null(pair.Text13C4);
        pair.Make();
        var font = pair.Font13C8!;
        var text = pair.Text13C4!;
        Assert.Same(font, text.Font);
        Assert.Equal(2, font.RefCount);
        var data = font.FontData!;
        Assert.Equal(2, data.RefCount);
        var probe = new EnbRender2DTextRenderer(null);
        uint s0 = probe.Shader;
        Assert.Equal((((s0 & ~0x40u) | 0xA0u) & ~0x4000u) | 0x8000u, text.Shader);
        probe.SetCoordinateRange(EnbRender2DRenderer.ScreenResolution);
        Assert.Equal(probe.ScaleX, text.ScaleX);
        Assert.Equal(probe.ScaleY, text.ScaleY);
        Assert.Equal(probe.OffsetX, text.OffsetX);
        Assert.Equal(probe.OffsetY, text.OffsetY);

        IEnbDebugTextObject seam = pair;
        seam.AddText("AB"u8, 0xFFFFFFFF);
        Assert.Equal(8, text.Vertices.ActiveCount);
        seam.Vt4();
        Assert.Equal(0, text.Vertices.ActiveCount);

        pair.Release();
        Assert.Null(pair.Font13C8);
        Assert.Null(pair.Text13C4);
        Assert.True(font.Freed);
        Assert.Null(font.FontData);
        Assert.Equal(1, data.RefCount);
        EnbW3DAssetManager.Instance!.ReleaseUnusedFont3DDatas();
        Assert.True(data.Freed);
        Assert.Null(data.Texture);
        Assert.Null(data.Name);
    }

    [Fact]
    public void EnableAlphaOffClearsTheBlendBits()
    {
        var text = new EnbRender2DTextRenderer(null) { Shader = 0xFFFFFFFFu };
        text.EnableAlpha(false);
        Assert.Equal((0xFFFFFFFFu & ~0x8000u) & 0xFFFFFF1Fu, text.Shader);
        text.Shader = 0;
        text.EnableAlpha(true);
        Assert.Equal(0x80A0u, text.Shader);
    }
}
