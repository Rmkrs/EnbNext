using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, cases 6 and 10, the clip wipe. These build the element through
/// its constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffect6Tests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextEffect6Tests()
    {
        _font = _text.Font;
        EnbCrtRand.Shared = new EnbCrtRand { State = 7 };
    }

    public void Dispose()
    {
        EnbCrtRand.Shared = _savedRand;
        _text.Dispose();
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    private static EnbTextEffect Wipe(int type, int direction, float intensity, float speed)
        => new() { Type = type, Direction = direction, Intensity = intensity, Speed = speed };

    /// <summary>Type 10 with +0x270 = 1000 and speed 1: n = __ftol(1000 * 0.01f) = 10 (at least 1).</summary>
    private EnbInterfaceTextElementRenderObj Sized()
    {
        var o = _text.Element("HELLO");
        o.Fields270[0] = 1000;
        o.Field2C4 = 40;
        o.Field2C8 = 16;
        return o;
    }

    [Fact]
    public void NotAboveZeroIntensityShrinksOrGrowsTheClipFromTheFarSide()
    {
        var o = Sized();
        o.Field42C = 7;
        o.Field428 = 3;
        o.Byte404 = 1;
        o.Byte4C5 = 1;
        o.StepEffect(Wipe(10, 1, 0f, 1f));
        Assert.Equal(0, o.Field428);
        Assert.Equal(6, o.Field42C);
        Assert.Equal(0, o.Byte404);
        Assert.Equal(0, o.Byte4C5);

        o = Sized();
        o.Byte4C5 = 1;
        o.StepEffect(Wipe(10, 2, 0f, 1f));
        Assert.Equal(10, o.Field428);
        Assert.Equal(16, o.Field42C);
        Assert.Equal(0, o.Byte4C5);
        o.Fields270[0] = 5000;
        o.StepEffect(Wipe(10, 2, 0f, 1f));
        Assert.Equal(16, o.Field428);
        Assert.Equal(1, o.Byte404);

        o = Sized();
        o.Field420 = 5;
        o.Fields270[0] = 9000;
        o.StepEffect(Wipe(10, 3, -1f, 1f));
        Assert.Equal(0, o.Field420);
        Assert.Equal(1, o.Field424);
        Assert.Equal(1, o.Byte404);

        o = Sized();
        o.StepEffect(Wipe(10, 4, float.NaN, 1f));
        Assert.Equal(10, o.Field420);
        Assert.Equal(40, o.Field424);
        Assert.Equal(0, o.Byte404);

        o = Sized();
        o.Field420 = 77;
        o.Byte4C5 = 1;
        o.StepEffect(Wipe(10, 5, 0f, 1f));
        Assert.Equal(77, o.Field420);
        Assert.Equal(1, o.Byte4C5);
    }

    [Fact]
    public void AboveZeroIntensityWipesFromTheNearSide()
    {
        var o = Sized();
        o.Byte4C5 = 1;
        o.StepEffect(Wipe(10, 1, 1f, 1f));
        Assert.Equal(6, o.Field428);
        Assert.Equal(16, o.Field42C);
        Assert.Equal(0, o.Byte4C5);
        o.Fields270[0] = 9000;
        o.StepEffect(Wipe(10, 1, 1f, 1f));
        Assert.Equal(0, o.Field428);
        Assert.Equal(1, o.Byte404);

        o = Sized();
        o.Field428 = 4;
        o.StepEffect(Wipe(10, 2, 1f, 1f));
        Assert.Equal(0, o.Field428);
        Assert.Equal(10, o.Field42C);
        Assert.Equal(0, o.Byte404);

        o = Sized();
        o.Byte4C5 = 1;
        o.Field420 = 30;
        o.StepEffect(Wipe(10, 3, 1f, 1f));
        Assert.Equal(30, o.Field420);
        Assert.Equal(40, o.Field424);
        Assert.Equal(1, o.Byte4C5);

        o = Sized();
        o.Field420 = 3;
        o.Fields270[0] = 9000;
        o.StepEffect(Wipe(10, 4, 1f, 1f));
        Assert.Equal(0, o.Field420);
        Assert.Equal(40, o.Field424);
        Assert.Equal(1, o.Byte404);
    }

    [Fact]
    public void TypeTenTakesAtLeastOnePixel()
    {
        var o = Sized();
        o.Fields270[0] = 0;
        o.StepEffect(Wipe(10, 3, 1f, 1f));
        Assert.Equal(39, o.Field420);
    }

    [Fact]
    public void TypeSixMeasuresTheShownPartOfTheText()
    {
        // +0x270 = 400, speed 1: m = 2, shown 2, k = 3. Direction 4 keeps "HE"; any other keeps "LO".
        var o = _text.Element("HELLO");
        o.Fields270[0] = 400;
        o.Field2C4 = 1000;
        o.StepEffect(Wipe(6, 4, 1f, 1f));
        int he = _font.TextWidth(Z("HE"));
        Assert.Equal(he < 1 ? 1 : he, o.Field424);
        Assert.Equal(0, o.Field420);

        o = _text.Element("HELLO");
        o.Fields270[0] = 400;
        o.Field2C4 = 1000;
        o.StepEffect(Wipe(6, 3, 1f, 1f));
        int lo = _font.TextWidth(Z("LO"));
        Assert.Equal(1000 - (lo < 1 ? 1 : lo), o.Field420);
        Assert.Equal("HELLO", Encoding.ASCII.GetString(o.Style.String08.Text));
        Assert.Equal(0, o.Style.String08.CachedLength);
    }
}
