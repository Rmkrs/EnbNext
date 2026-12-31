using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's constructors 006D47C0 / 006D4C70 and the glyph build and its state reset 006D5170; the inline
/// style copy.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceTextElementCtorTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleManager? _savedStyles = EnbTextStyleManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);
    private readonly EnbTextStyleManager _manager;
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextElementCtorTests()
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

    private static EnbTextStyle Sample()
    {
        var s = new EnbTextStyle();
        s.Name.AssignCString(Z("Title"));
        s.String08.AssignCString(Z("hello"));
        s.String10.AssignCString(Z("bone"));
        s.Dword18 = 7;
        s.ColourNames[1].AssignCString(Z("RED"));
        s.F34 = 0.25f;
        s.F50 = 1.5f;
        s.F60 = 3f;
        s.Byte65 = 1;
        s.Pair74.Name.AssignCString(Z("pair"));
        s.Pair74.A = 2f;
        s.NamesDC[3].AssignCString(Z("glow"));
        return s;
    }

    [Fact]
    public void TheStyleCopyTakesEveryMemberIntoItsOwnStrings()
    {
        var source = Sample();
        var copy = new EnbTextStyle();
        copy.CopyFrom(source);
        Assert.Equal("Title"u8.ToArray(), copy.Name.Text.ToArray());
        Assert.Equal("hello"u8.ToArray(), copy.String08.Text.ToArray());
        Assert.Equal("bone"u8.ToArray(), copy.String10.Text.ToArray());
        Assert.Equal(7, copy.Dword18);
        Assert.Equal("RED"u8.ToArray(), copy.ColourNames[1].Text.ToArray());
        Assert.Equal("WHITE"u8.ToArray(), copy.ColourNames[0].Text.ToArray());
        Assert.Equal((0.25f, 1.5f, 3f), (copy.F34, copy.F50, copy.F60));
        Assert.Equal(1, copy.Byte65);
        Assert.Equal("pair"u8.ToArray(), copy.Pair74.Name.Text.ToArray());
        Assert.Equal((2f, -1f), (copy.Pair74.A, copy.Pair74.B));
        Assert.Equal("glow"u8.ToArray(), copy.NamesDC[3].Text.ToArray());
        Assert.True(source.String08.Ptr != copy.String08.Ptr);
    }

    [Fact]
    public void AFoundStyleWithTheCursorTakesTheFontTwiceAndBuildsTheCursorBeforeTheGlyphBuild()
    {
        var style = Sample();
        _manager.Styles.GetOrAdd("Title", () => style);
        int holders = EnbFontTextTexture.HoldersMade;
        var o = new EnbInterfaceTextElementRenderObj(Z("Title"), null, Z("hi"));
        // The glyph build ran: its quads are current (+0x4C5) for k 2 (the cursor) times the strips times 2.
        Assert.Equal(1, o.Byte4C5);
        int side = o.TextTexture.Size;
        int strips = o.Field2C4 / side + ((o.Field2C4 & (side - 1)) != 0 ? 1 : 0);
        Assert.Equal(2 * strips * 2, o.Field4C8);
        // The two holders (+0x2D0 / +0x2E0), the element's reference (+0x24C), the cursor holder's and the text
        // holder's (006D6390).
        Assert.Equal(holders + 2, EnbFontTextTexture.HoldersMade);
        Assert.Equal(4, _font.RefCount);
        Assert.False(EnbFontTextTexture.SharedSurface.IsNull);
        // The manager's style is not written.
        Assert.Equal("hello"u8.ToArray(), style.String08.Text.ToArray());
    }

    [Fact]
    public void AMissingStyleKeepsTheDefaultOneWithoutTheCursor()
    {
        var o = new EnbInterfaceTextElementRenderObj(Z("Nope"), null, null);
        Assert.Equal(1, o.Byte4C5);
        Assert.Equal(0, o.Field4C8 % 2);
        // The element's reference and the text holder's; no cursor.
        Assert.Equal(3, _font.RefCount);
    }

    [Fact]
    public void TheByValueConstructorCopiesTheGivenStyle()
    {
        var style = Sample();
        style.Byte65 = 0;
        var o = new EnbInterfaceTextElementRenderObj(style, null, Z("x"));
        Assert.Equal(1, o.Byte4C5);
        Assert.Equal(3, _font.RefCount);
    }
}
