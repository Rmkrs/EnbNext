using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, cases 0xE..0x11, the font change 006CE4E0 and case 5's index past
/// +0x303's 0xFF bytes. These build the element through its constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffectETests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbTextStyleManager _manager;
    private readonly EnbInterfaceFont _font, _wide;

    private static readonly float Scale255 = BitConverter.Int32BitsToSingle(0x3B80806E);
    private static readonly float Thousandth = BitConverter.Int32BitsToSingle(0x3A83126F);

    public EnbInterfaceTextEffectETests()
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

    [Fact]
    public void JitterTakesTwoRandsScaledByTheIntensity()
    {
        var o = Timed("HI");
        o.Byte4C5 = 1;
        var check = new EnbCrtRand { State = 7 };
        int r1 = check.Next(), r2 = check.Next();
        o.StepEffect(new EnbTextEffect { Type = 0xE, Intensity = 6f });
        float a = (float)r1 * 6f * (1f / 32768f);
        float b = (float)r2 * 6f * (1f / 32768f);
        Assert.Equal(6f * 0.5f - a, o.Field488);
        Assert.Equal(6f * 0.5f - b, o.Field48C);
        Assert.Equal(2, o.Fields254[0]);
        Assert.Equal(1, o.Byte404);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal(check.Next(), EnbCrtRand.Shared.Next());
    }

    [Fact]
    public void ColourBackStepsTowardTheSecondColour()
    {
        var o = Timed("HI");
        o.Colour1E4 = new EnbTextColour { Red = 255, Green = 0, Blue = 128 };
        o.Colour4A4 = new Vector4(0.5f, 0.5f, 0.5f, 7f);
        o.StepEffect(new EnbTextEffect { Type = 0xF, Speed = 0.5f });
        float step = 100f * 0.5f * BitConverter.Int32BitsToSingle(0x3C23D70A);
        Assert.Equal(0.5f + step > 255 * Scale255 ? 255 * Scale255 : 0.5f + step, o.Colour4A4.X);
        Assert.Equal(0f, o.Colour4A4.Y);
        Assert.Equal(128 * Scale255, o.Colour4A4.Z);
        Assert.Equal(7f, o.Colour4A4.W);
        Assert.Equal(2, o.Fields254[1]);
        Assert.Equal(1, o.Byte404);
    }

    [Fact]
    public void RestoreMovesTheScalesBackAndThePosition()
    {
        var o = Timed("HI");
        o.Field2F4 = 0.5f;
        o.Colour494.W = 3f;
        o.Field2F8 = 0f;
        o.Field460 = 1;
        o.Position470 = new Vector3(5f, 6f, 0f);
        o.Position47C = new Vector3(1f, 2f, 0f);
        o.Field458 = 3f;
        o.Byte4C5 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x10, Speed = 1f });
        float step = 100f * 1f * Thousandth;
        Assert.Equal(0.5f + step, o.Field2F4);
        Assert.Equal(3f - step, o.Colour494.W);
        Assert.Equal(0f - step, o.Field2F8);
        Assert.Equal(new Vector3(5f, 6f, 0f), o.Position47C);
        Assert.Equal(0f, o.Field458);
        Assert.Equal(0, o.Byte4C5);
        Assert.Same(_font, o.Font);
    }

    [Fact]
    public void RestoreOfTypeElevenLeavesTheRunAlone()
    {
        var o = Timed("HI");
        o.Field460 = 1;
        o.Position470 = new Vector3(5f, 6f, 0f);
        o.Position47C = new Vector3(1f, 2f, 0f);
        o.Field458 = 3f;
        o.Byte4C5 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x11, Speed = 1f });
        Assert.Equal(new Vector3(1f, 6f, 0f), o.Position47C);
        Assert.Equal(3f, o.Field458);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal(1f, o.Field2F4);
        Assert.Equal(-1f, o.Field2F8);
    }

    [Fact]
    public void RestoreSkipsWhatItsCountersHoldAndTheFlaggedRun()
    {
        var o = Timed("HI");
        o.Field2F4 = 0.5f;
        o.Fields254[4] = 1;
        o.Colour494.W = 1f;
        o.Field2F8 = -1f;
        o.Field460 = 1;
        o.Fields270[8] = 1;
        o.FontIndex = 1;
        o.Position470 = new Vector3(5f, 6f, 0f);
        o.Position47C = new Vector3(1f, 2f, 0f);
        o.Byte4C5 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x10, Speed = 1f });
        Assert.Equal(0.5f, o.Field2F4);
        Assert.Equal(new Vector3(1f, 2f, 0f), o.Position47C);
        Assert.Equal(1, o.FontIndex);
        Assert.Equal(1, o.Byte4C5);
    }

    [Fact]
    public void RestoreTailChangesBackToTheFirstFont()
    {
        var o = Timed("HELLO");
        _manager.Fonts[0].Font = _wide;
        o.FontIndex = 1;
        o.Byte406 = 1;
        o.StepEffect(new EnbTextEffect { Type = 0x11, Speed = 1f });
        Assert.Equal(0, o.FontIndex);
        Assert.Same(_wide, o.Font);
        int width = _wide.TextWidth(Z("HELLO..."));
        Assert.Equal(width, o.Field2C4);
        Assert.Equal(width, o.Field424);
        Assert.Equal(_wide.Height(), o.Field2C8);
        Assert.Equal(_wide.Height(), o.Field42C);
        Assert.Equal(0, o.Byte4C5);
    }

    [Fact]
    public void ChangeFontClampsTheIndexAndTakesTheNamedFontsScale()
    {
        var o = Timed("AB");
        _font.AddRef();
        _wide.AddRef();
        _manager.Fonts[0].Font = _font;
        _manager.Fonts[1].Name.AssignCString(Z("wide"));
        _manager.Fonts[1].Font = _wide;
        _manager.Fonts[1].Scale = 2f;
        o.Style.FontNames[1].AssignCString(Z("wide"));
        o.ChangeFont(5);
        Assert.Equal(1, o.FontIndex);
        Assert.Same(_wide, o.Font);
        Assert.Equal(2f, o.FontScale);
        Assert.Equal(_wide.TextWidth(Z("AB")), o.Field424);
        o.ChangeFont(-3);
        Assert.Equal(0, o.FontIndex);
        Assert.Same(_font, o.Font);
        Assert.Equal(_font.TextWidth(Z("AB")), o.Field424);
    }

    [Fact]
    public void RevealIndexPastTheBytesReachesTheFollowingMembers()
    {
        var o = Timed("HI");
        o.Byte402 = 7;
        Assert.Equal(7, o.Byte303(0xFF));
        o.Byte303(0x101) = 1;
        Assert.Equal(1, o.Byte404);
        o.Field424 = 0x01020304;
        Assert.Equal(4, o.Byte303(0x424 - 0x303));
        Assert.Equal(1, o.Byte303(0x427 - 0x303));
        o.Byte303(0x415 - 0x303) = 2;
        Assert.Equal(0x200, o.Field414);
        o.Byte303(0x4A3 - 0x303) = 0x40;
        o.Byte303(0x4A2 - 0x303) = 0;
        Assert.Equal(2f, o.Colour494.W);
        o.Byte303(0x4E8 - 0x303) = 9;
        Assert.Equal(0, o.Byte303(0x4E8 - 0x303));
        o.Byte303(0x403 - 0x303) = 5;
        Assert.Equal(5, o.Byte303(0x403 - 0x303));
    }

    [Fact]
    public void RevealOfALongTextReadsByte402ForCharacter255()
    {
        var o = Timed(new string('A', 255) + "B");
        o.Byte402 = 1;
        o.Field414 = 256;
        var local = new EnbStringClass();
        var none = new EnbStringClass();
        o.BuildRevealText(new EnbTextEffect { Type = 5, Intensity = 1f }, ref local, ref none, 256, 256);
        Assert.Equal(new string(' ', 255) + "B", Encoding.ASCII.GetString(local.Text));
    }
}
