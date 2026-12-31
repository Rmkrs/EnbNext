using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text style manager DAT_00BE67B8's containers (006BE5C0) and lookups 006C2F20 / 006C2E10 /
/// 006C2D00 / 006C2BF0, the font entry 006BE7C0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextStyleManagerTests
{
    private static byte[] C(string s) => Encoding.ASCII.GetBytes(s + "\0");

    private sealed class Font : EnbInterfaceFont
    {
        public int Deleted;
        protected override void DeleteThis() => Deleted++;
    }

    [Fact]
    public void TheManagerStartsWithEmptyMapsAndEightDefaultFonts()
    {
        var m = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 640, 480);
        Assert.Equal(0xC1, m.Styles.BucketCount);
        Assert.Equal(0, m.Colours.Count);
        Assert.Equal(8, m.Fonts.Length);
        foreach (var f in m.Fonts)
        {
            Assert.Null(f.Font);
            Assert.Equal(1f, f.Scale);
            Assert.Equal(0, f.Name.Text.Length);
            Assert.Equal(1, f.Name.Capacity);
        }
    }

    [Fact]
    public void StylesAndColoursAreFoundByTheirExactName()
    {
        var m = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 640, 480);
        var style = new EnbTextStyle();
        m.Styles.GetOrAdd("Title", () => style);
        var white = new EnbTextColour { Red = 255, Green = 255, Blue = 255 };
        m.Colours.GetOrAdd("WHITE", () => white);
        var other = new EnbTextEffect();
        m.Effects.GetOrAdd("icon", () => other);
        Assert.Same(style, m.FindStyle(C("Title")));
        Assert.Null(m.FindStyle(C("title")));
        Assert.Null(m.FindStyle(C("Titl")));
        Assert.Same(white, m.FindColour(C("WHITE")));
        Assert.Null(m.FindColour(C("BLACK")));
        Assert.Same(other, m.FindEffect(C("icon")));
        // The name ends at its first 0.
        Assert.Same(style, m.FindStyle(Encoding.ASCII.GetBytes("Title\0junk\0")));
    }

    [Fact]
    public void AFontIsFoundOnlyWhenItsEntryHasAFontElseTheFirstEntryAtScaleOne()
    {
        var m = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 640, 480);
        var f = new Font();
        m.Fonts[3].Name.AssignCString(C("space6"));
        m.Fonts[3].Scale = 0.5f;
        var name = new EnbStringClass();
        name.AssignCString(C("space6"));
        var e = m.FindFont(name, out float scale);
        Assert.Same(m.Fonts[0], e);
        Assert.Equal(1f, scale);
        m.Fonts[3].Font = f;
        e = m.FindFont(name, out scale);
        Assert.Same(m.Fonts[3], e);
        Assert.Equal(0.5f, scale);
        f.AddRef();
        f.Release();
        f.Release();
        Assert.Equal(1, f.Deleted);
    }

    [Fact]
    public void StrCmpComparesUnsignedBytes()
    {
        Assert.Equal(0, EnbTextStyleManager.StrCmp(C("ab"), C("ab")));
        Assert.Equal(-1, EnbTextStyleManager.StrCmp(C("ab"), C("ac")));
        Assert.Equal(1, EnbTextStyleManager.StrCmp(new byte[] { 0x80, 0 }, C("a")));
        Assert.Equal(-1, EnbTextStyleManager.StrCmp(C("a"), C("ab")));
    }
}
