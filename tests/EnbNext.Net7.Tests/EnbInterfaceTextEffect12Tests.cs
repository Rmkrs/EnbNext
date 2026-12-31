using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, cases 0x12..0x14. These build the element through its
/// constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffect12Tests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbTextStyleManager _manager;
    private readonly EnbInterfaceFont _font, _wide;

    private static readonly float Scale255 = BitConverter.Int32BitsToSingle(0x3B80806E);
    private static readonly float Thousandth = BitConverter.Int32BitsToSingle(0x3A83126F);

    public EnbInterfaceTextEffect12Tests()
    {
        _manager = _text.Manager;
        _font = _text.Font;
        _wide = new EnbInterfaceFont("strip.tga", 5, 1f);
        EnbCrtRand.Shared = new EnbCrtRand { State = 7 };
    }

    public void Dispose()
    {
        EnbCrtRand.Shared = _savedRand;
        _text.Dispose();
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    /// <summary>The element built by 006D47C0 with the text, the timer +0x270 / +0x274 and the colour +0x494 these tests
    /// start from.</summary>
    private EnbInterfaceTextElementRenderObj Timed(string text)
    {
        var o = _text.Element(text);
        o.Fields270[0] = 1100;
        o.Fields270[1] = 1000;
        o.Colour494 = new Vector4(0.2f, 0.3f, 0.4f, 1f);
        return o;
    }

    private static readonly float TwoPiPerMs = BitConverter.Int32BitsToSingle(0x3BCDE277);

    private static float Wave(int d, int m, double s) => ((float)(d * s) + (float)m) * Scale255;

    [Fact]
    public void ColourWaveSwingsAroundTheMiddleOfTheTwoColours()
    {
        var o = Timed("HI");
        o.Colour1E0 = new EnbTextColour { Red = 0, Green = 100, Blue = 50 };
        o.Colour1E4 = new EnbTextColour { Red = 255, Green = 0, Blue = 51 };
        o.Colour4A4.W = 9f;
        o.Fields270[4] = 250;
        o.Byte4C5 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x12, Speed = 1f });
        double s = Math.Sin(250f * 1f * TwoPiPerMs);
        Assert.Equal(Wave(127, 127, s), o.Colour4A4.X);
        Assert.Equal(Wave(-50, 50, s), o.Colour4A4.Y);
        Assert.Equal(Wave(0, 50, s), o.Colour4A4.Z);
        Assert.Equal(9f, o.Colour4A4.W);
        Assert.Equal(2, o.Fields254[1]);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal(0, o.Byte404);
        o.Fields270[8] = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x12, Speed = 1f });
        Assert.Equal(0, o.Fields270[4]);
        Assert.Equal(127 * Scale255, o.Colour4A4.X);
    }

    [Fact]
    public void FontToggleSwitchesOnTheFirstStepOnly()
    {
        var o = Timed("AB");
        _font.AddRef();
        _wide.AddRef();
        _manager.Fonts[0].Font = _font;
        _manager.Fonts[1].Name.AssignCString(Z("wide"));
        _manager.Fonts[1].Font = _wide;
        o.Style.FontNames[1].AssignCString(Z("wide"));
        o.StepEffect(new EnbTextEffect { Type = 0x13 });
        Assert.Equal(1, o.FontIndex);
        Assert.Same(_wide, o.Font);
        Assert.Equal(1, o.Fields270[10]);
        Assert.Equal(1, o.Byte404);
        o.StepEffect(new EnbTextEffect { Type = 0x13 });
        Assert.Equal(1, o.FontIndex);
        Assert.Equal(2, o.Fields270[10]);
        o.Fields270[8] = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x13 });
        Assert.Equal(0, o.FontIndex);
        Assert.Same(_font, o.Font);
        Assert.Equal(3, o.Fields270[10]);
    }

    [Fact]
    public void SpacingRampsUpToTheIntensityAndRebuildsTheText()
    {
        var o = Timed("HELLO");
        o.Fields270[11] = 4;
        o.Byte406 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x14, Initial = 0f, Intensity = 4f, Speed = 10f });
        Assert.Equal(2, o.Field448);
        Assert.Equal(2, _font.Spacing);
        int width = _font.TextWidth(Z("HELLO..."));
        Assert.Equal(width, o.Field2C4);
        Assert.Equal(width, o.Field424);
        Assert.Equal(_font.Height(), o.Field42C);
        Assert.Equal(104, o.Fields270[11]);
        Assert.Equal(0, o.Byte404);
        Assert.Equal(2, o.Fields254[5]);
        o.StepEffect(new EnbTextEffect { Type = 0x14, Initial = 0f, Intensity = 4f, Speed = 10f });
        Assert.Equal(4, o.Field448);
        Assert.Equal(1, o.Byte404);
    }

    [Fact]
    public void SpacingRampsDownToTheIntensity()
    {
        var o = Timed("HELLO");
        o.Fields270[11] = 4;
        o.StepEffect(new EnbTextEffect { Type = 0x14, Initial = 10f, Intensity = 3f, Speed = 10f });
        Assert.Equal(8, o.Field448);
        Assert.Equal(8, _font.Spacing);
        Assert.Equal(_font.TextWidth(Z("HELLO")), o.Field424);
        o.StepEffect(new EnbTextEffect { Type = 0x14, Initial = 10f, Intensity = 3f, Speed = 10f });
        Assert.Equal(3, o.Field448);
        Assert.Equal(1, o.Byte404);
    }
}
