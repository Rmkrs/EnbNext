using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, case 0xD, the cycle end. These build the element through its
/// constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffectDTests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextEffectDTests()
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

    private static EnbTextEffect Cycle(float time) => new() { Type = 0xD, Time = time };

    private EnbInterfaceTextElementRenderObj Running()
    {
        var o = _text.Element("HELLO");
        o.Fields270[0] = 1500;
        o.Fields270[1] = 1400;
        o.Fields270[12] = 50;
        o.Field45C = 3;
        o.Field460 = 1;
        o.Style.F54 = 1f;
        o.Style.F5C = -1f;
        o.Field2C4 = 40;
        o.Field2C8 = 12;
        return o;
    }

    [Fact]
    public void NotDueDoesNothing()
    {
        var o = Running();
        o.StepEffect(Cycle(2f));
        Assert.Equal(50, o.Fields270[12]);
        o.StepEffect(Cycle(-1f));
        Assert.Equal(50, o.Fields270[12]);
    }

    [Fact]
    public void DueBeforeTheHoldEndsOnlyCountsTheHold()
    {
        var o = Running();
        o.StepEffect(Cycle(1f));
        Assert.Equal(150, o.Fields270[12]);
        Assert.Equal(1500, o.Fields270[0]);
    }

    [Fact]
    public void DueAfterTheHoldStartsTheNextRound()
    {
        var o = Running();
        o.Fields270[12] = 1950;
        o.Fields270[3] = 9;
        o.Field440 = 1;
        o.Field414 = 4;
        o.Bytes303[3] = 1;
        o.Fields254[2] = 5;
        o.Byte404 = 1;
        o.Field428 = 7;
        o.StepEffect(Cycle(1f));
        Assert.Equal(0, o.Fields270[12]);
        Assert.Equal(0, o.Fields270[3]);
        Assert.Equal(-1f, o.Field2F8);
        Assert.Equal(500, o.Fields270[0]);
        Assert.Equal(400, o.Fields270[1]);
        Assert.Equal(2, o.Field440);
        Assert.Equal(0, o.Field414);
        Assert.Equal(0, o.Bytes303[3]);
        Assert.Equal(0, o.Fields254[2]);
        Assert.Equal(0, o.Byte404);
        Assert.Equal(0, o.Field428);
        Assert.Equal(40, o.Field424);
        Assert.Equal(12, o.Field42C);

        // The style's +0x5C not below 0 resets at once.
        o = Running();
        o.Style.F5C = 0f;
        o.StepEffect(Cycle(1f));
        Assert.Equal(0, o.Fields270[12]);
        // The reset's +0x440 = 1 (the style names no opening effect) steps on to 2.
        Assert.Equal(2, o.Field440);
    }

    [Fact]
    public void AWrapEndsTheThirdRoundByTheEndMode()
    {
        var o = Running();
        o.Style.F5C = 0f;
        o.Byte404 = 1;
        o.Field440 = 2;
        o.Field450 = 0;
        o.StepEffect(Cycle(-1f));
        Assert.Equal(0, o.Field440);
        Assert.Equal(0, o.Fields270[0]);
        Assert.Equal(0, o.Fields270[1]);

        o = Running();
        o.Style.F5C = 0f;
        o.Byte404 = 1;
        o.Byte300 = 1;
        o.Field440 = 2;
        o.Field450 = 1;
        o.StepEffect(Cycle(-1f));
        Assert.Equal(0, o.Byte300);
        Assert.Equal(2, o.Field440);

        o = Running();
        o.Style.F5C = 0f;
        o.Byte404 = 1;
        o.Field440 = 1;
        o.StepEffect(Cycle(-1f));
        Assert.Equal(2, o.Field440);
    }

    [Fact]
    public void AWrapWithTheRestoreTakesTheSavedTextBack()
    {
        var o = Running();
        o.Style.F5C = 0f;
        o.Byte404 = 1;
        o.Byte405 = 1;
        o.Byte406 = 1;
        o.String2F0.AssignCString(Z("WORLD"));
        o.StepEffect(Cycle(-1f));
        Assert.Equal("WORLD", Encoding.ASCII.GetString(o.Style.String08.Text));
        Assert.Equal(5, o.Style.String08.GetLength());
        Assert.Equal(_font.TextWidth(Z("WORLD...")), o.Field2C4);
        Assert.Equal(o.Field2C4, o.Field424);
        Assert.Equal(_font.Height(), o.Field2C8);
        Assert.Equal(o.Field2C8, o.Field42C);
    }
}
