using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's glyph build 006D64C0, its update block. The constructors stop at the glyph build, so
/// these run on an object whose members are made as the constructors make them, with a real font.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextGlyphUpdateTests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbTextSoundList? _savedSounds = EnbTextSoundList.Instance;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private EnbDX8Wrapper _dx8 => _text.Dx8;
    private readonly EnbTextStyleManager _manager;
    private readonly EnbInterfaceFont _font, _wide;

    private static readonly float Scale255 = BitConverter.Int32BitsToSingle(0x3B80806E);
    private static readonly float Thousandth = BitConverter.Int32BitsToSingle(0x3A83126F);

    public EnbInterfaceTextGlyphUpdateTests()
    {
        _manager = _text.Manager;
        _font = _text.Font;
        _wide = new EnbInterfaceFont("strip.tga", 5, 1f);
        EnbCrtRand.Shared = new EnbCrtRand { State = 7 };
        EnbTextSoundList.Instance = new EnbTextSoundList();
        _dx8.PreviousTextureClock = 1000;
        _dx8.TextureClock = 1016;
    }

    public void Dispose()
    {
        EnbCrtRand.Shared = _savedRand;
        EnbTextSoundList.Instance = _savedSounds;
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

    private static readonly float Thousandth2 = BitConverter.Int32BitsToSingle(0x3A83126F);

    private EnbInterfaceTextElementRenderObj Running(string text)
    {
        var o = Timed(text);
        o.Fields270[7] = 1;
        o.Byte302 = 1;
        o.DisplayWidth = 800;
        o.DisplayHeight = 600;
        o.FontScale = 1f;
        o.Field2C8 = 12;
        return o;
    }

    [Fact]
    public void TheUpdateMovesTheTextToItsPlacementAndCountsDown()
    {
        var o = Running("HI");
        o.Field444 = 3;
        o.Field464 = 10f;
        o.Field468 = 20f;
        o.Field46C = 30f;
        o.Position47C = new Vector3(1f, 2f, 3f);
        o.Field488 = 0.5f;
        o.Field48C = 0.25f;
        o.Field490 = 0.125f;
        o.Fields270[9] = 10;
        o.Fields270[13] = 50;
        o.Fields270[16] = 5;
        Assert.False(o.UpdateGlyphState());
        Assert.Equal(0, o.Field444);
        Assert.Equal(1116, o.Fields270[0]);
        Assert.Equal(11.5f, o.Transform.M14);
        Assert.Equal(22.25f, o.Transform.M24);
        Assert.Equal(33.125f, o.Transform.M34);
        Assert.Equal(1, o.Fields270[9]);
        Assert.Equal(34, o.Fields270[13]);
        Assert.Equal(0, o.Fields270[16]);
        o.Fields270[9] = 10;
        o.Byte404 = 1;
        o.UpdateGlyphState();
        Assert.Equal(0, o.Fields270[9]);
    }

    [Fact]
    public void ADelayStillRunningEndsTheUpdate()
    {
        var o = Running("HI");
        o.Field26C = 5000;
        o.Field444 = 3;
        o.Byte4E5 = 1;
        o.Fields270[13] = 50;
        Assert.True(o.UpdateGlyphState());
        Assert.Equal(0, o.Field444);
        Assert.Equal(1, o.Byte4E5);
        Assert.Equal(50, o.Fields270[13]);
    }

    [Fact]
    public void TheAlphaCycleWrapsPastOne()
    {
        var o = Running("HI");
        o.Byte4E6 = 1;
        o.Colour494.W = 0.99f;
        o.UpdateGlyphState();
        float p = 16f * Thousandth2;
        float v = (p + p) + 0.99f;
        Assert.Equal(v - 1f, o.Colour494.W);
        o.Colour494.W = 0.5f;
        o.UpdateGlyphState();
        Assert.Equal((p + p) + 0.5f, o.Colour494.W);
    }

    [Fact]
    public void TheEffectsOfTheCurrentStateAndTheCountersRun()
    {
        var o = Running("HI");
        // The opening state +0x440 = 0 (the reset picks 1 here: the default style names no opening effect).
        o.Field440 = 0;
        o.Effects[1] = new EnbTextEffect { Type = 0xC, OffsetX = 7f, OffsetY = 8f };
        o.Effects[22] = new EnbTextEffect { Type = 0xC, OffsetX = 3f, OffsetY = 4f };
        o.Effects[5] = new EnbTextEffect { Type = 0xC, OffsetX = 9f, OffsetY = 9f };
        o.UpdateGlyphState();
        Assert.Equal(7, o.Field418);
        Assert.Equal(8, o.Field41C);
        o.Fields270[15] = 100;
        o.UpdateGlyphState();
        Assert.Equal(3, o.Field418);
        Assert.Equal(4, o.Field41C);
    }

    [Fact]
    public void TheTextIsCutWithDotsWhenItRunsPastTheBox()
    {
        var o = Running("HELLO");
        o.Field460 = 2;
        o.Field45C = 5;
        o.Field43C = -5;
        o.UpdateGlyphState();
        Assert.Equal(1, o.Byte406);
        int dotted = _font.TextWidth(Z("HELLO..."));
        Assert.Equal(dotted, o.Field2C4);
        Assert.Equal(dotted, o.Field424);
        Assert.Equal(_font.Height(), o.Field42C);
        o.Field43C = -100;
        o.UpdateGlyphState();
        Assert.Equal(0, o.Byte406);
        Assert.Equal(_font.TextWidth(Z("HELLO")), o.Field424);
        o.Field2C4 = 1;
        o.UpdateGlyphState();
        Assert.Equal(1, o.Field2C4);
        o.Field45C = 2;
        o.Field43C = -5;
        o.UpdateGlyphState();
        Assert.Equal(0, o.Byte406);
    }
}
