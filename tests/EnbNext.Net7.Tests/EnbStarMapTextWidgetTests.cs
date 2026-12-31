using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>SetTextWidgetText 006CDBC0 (both mode paths), its effect start 006CDAB0 and 006D8940, on elements built
/// by 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapTextWidgetTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();
    private static readonly float Scale255 = BitConverter.Int32BitsToSingle(0x3B80806E);

    public void Dispose() => _text.Dispose();

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    private static string S(EnbStringClass s) => Encoding.ASCII.GetString(s.Text);

    [Fact]
    public void ModeZeroCopiesBuildsAndMirrorsTheText()
    {
        var o = _text.Element("AB");
        o.Bits |= EnbRenderObjBits.BoundsValid;
        o.Position470 = new Vector3(5f, 6f, 7f);
        o.Position47C = new Vector3(1f, 2f, 3f);
        o.Field458 = 3f;
        o.Byte4C5 = 1;
        o.Byte404 = 1;
        o.Fields270[0] = 9;
        o.SetTextWidgetText(Z("HELLO"), 0);
        Assert.Equal("HELLO", S(o.String2F0));
        Assert.Equal("HELLO", S(o.Style.String08));
        int width = _text.Font.TextWidth(Z("HELLO"));
        Assert.Equal(width, o.Field2C4);
        Assert.Equal(width, o.Field424);
        Assert.Equal(_text.Font.Height(), o.Field2C8);
        Assert.Equal(_text.Font.Height(), o.Field42C);
        Assert.Equal(new Vector3(5f, 2f, 3f), o.Position47C);
        Assert.Equal(0f, o.Field458);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal(1, o.Byte404);
        Assert.Equal(9, o.Fields270[0]);
        Assert.Equal(0, o.Byte408);
        Assert.Equal((EnbRenderObjBits)0, o.Bits & EnbRenderObjBits.BoundsValid);
    }

    [Fact]
    public void ModeZeroWithTheSameTextSkipsTheBuild()
    {
        var o = _text.Element("AB");
        o.SetTextWidgetText(Z("HI"), 0);
        o.Byte4C5 = 1;
        o.Style.String08.AssignCString(Z("XY"));
        o.SetTextWidgetText(Z("HI"), 0);
        Assert.Equal(1, o.Byte4C5);
        Assert.Equal("HI", S(o.Style.String08));
    }

    [Fact]
    public void ANullTextBecomesASpace()
    {
        var o = _text.Element("AB");
        o.SetTextWidgetText(null, 0);
        Assert.Equal(" ", S(o.String2F0));
        Assert.Equal(1, o.Byte408);
        o.SetTextWidgetText(Z("Q"), 2);
        o.SetTextWidgetText(null, 2);
        Assert.Equal(" ", S(o.String2F0));
        Assert.Equal(1, o.Byte408);
    }

    [Fact]
    public void ModeOneResetsTheStateAndStartsTheFirstEffects()
    {
        var o = _text.Element("AB");
        o.Colour1E0 = new EnbTextColour { Red = 10, Green = 20, Blue = 30 };
        o.Colour1E4 = new EnbTextColour { Red = 40, Green = 50, Blue = 60 };
        o.Effects[0] = new EnbTextEffect { Type = 9, Initial = 2.5f };
        o.Effects[1] = new EnbTextEffect { Type = 6, Initial = 7f };
        o.Effects[8] = new EnbTextEffect { Type = 1 };
        o.Field444 = 3;
        o.Field2F8 = 4f;
        o.Field488 = 1f;
        o.Field26C = 5;
        o.Fields270[16] = 8;
        o.Fields254[5] = 2;
        o.Bytes303[7] = 1;
        o.Field440 = 1;
        o.Byte404 = 1;
        o.SetTextWidgetText(Z("NEW"), 1);
        Assert.Equal(0, o.Field444);
        Assert.Equal(2.5f, o.Field2F4);
        Assert.Equal(-1f, o.Field2F8);
        Assert.Equal(0f, o.Field488);
        Assert.Equal(new Vector4(10 * Scale255, 20 * Scale255, 30 * Scale255, 1f), o.Colour494);
        Assert.Equal(o.Colour494, o.Colour4A4);
        Assert.Equal(new Vector4(40 * Scale255, 50 * Scale255, 60 * Scale255, 1f), o.Colour4B4);
        Assert.Equal(0, o.Field26C);
        Assert.Equal(0, o.Fields270[16]);
        Assert.Equal(0, o.Fields254[5]);
        Assert.Equal(0, o.Bytes303[7]);
        Assert.Equal(0, o.Field440);
        Assert.Equal(0, o.Byte404);
        Assert.Equal("NEW", S(o.Style.String08));
        Assert.Equal(_text.Font.TextWidth(Z("NEW")), o.Field424);
    }

    [Fact]
    public void AnotherModeWithTheLaterEffectsOnlyMarksTheElement()
    {
        var o = _text.Element("AB");
        int width = o.Field2C4;
        o.Effects[10] = new EnbTextEffect { Type = 1 };
        o.Fields270[0] = 1;
        o.Fields270[3] = 1;
        o.Fields270[4] = 6;
        o.SetTextWidgetText(Z("LONGER"), 2);
        Assert.Equal("LONGER", S(o.String2F0));
        Assert.Equal(1, o.Byte405);
        Assert.Equal(2, o.Field440);
        Assert.Equal(width, o.Field2C4);
        Assert.Equal(0, o.Fields270[0]);
        Assert.Equal(0, o.Fields270[3]);
        Assert.Equal(6, o.Fields270[4]);
        Assert.Equal("AB", S(o.Style.String08));
    }

    [Fact]
    public void StartEffectFollowsTheJumpTable()
    {
        var o = _text.Element("AB");
        o.Style.F34 = 0.5f;
        o.Style.F38 = 0.25f;
        o.StartEffect(new EnbTextEffect { Type = 7 });
        Assert.Equal(320f, o.Position47C.X);
        Assert.Equal(120f, o.Position47C.Y);
        o.Fields270[5] = 3;
        o.StartEffect(new EnbTextEffect { Type = 4, Initial = 0.75f });
        Assert.Equal(0, o.Fields270[5]);
        Assert.Equal(0.75f, o.Colour494.W);
        o.StartEffect(new EnbTextEffect { Type = 3 });
        Assert.Equal(-1f, o.Field2F8);
        o.Field2F8 = 2f;
        o.StartEffect(new EnbTextEffect { Type = 8 });
        o.StartEffect(null);
        Assert.Equal(2f, o.Field2F8);
    }

    [Fact]
    public void SetTextScaleStoresTheScale()
    {
        var o = _text.Element("AB");
        o.Byte4C5 = 1;
        o.SetTextScale(0.3f);
        Assert.Equal(0.3f, o.Field2F4);
        Assert.Equal(0, o.Byte4C5);
    }
}
