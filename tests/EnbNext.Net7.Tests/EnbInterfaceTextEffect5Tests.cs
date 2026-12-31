using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, case 5, the text reveal. These build the element through its
/// constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffect5Tests : IDisposable
{
    private readonly EnbCrtRand _savedRand = EnbCrtRand.Shared;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextEffect5Tests()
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

    /// <summary>The reveal's random char from an independent generator at the same state.</summary>
    private static char NextChar(EnbCrtRand rand)
    {
        int r = rand.Next() / 0x1BA;
        int c = r + 0x30;
        if (c >= 0x3A && c <= 0x40) c = r + 0x37;
        else if (c > 0x5A && c < 0x61) c = r + 0x36;
        return (char)c;
    }

    private static string Text(EnbStringClass s) => Encoding.ASCII.GetString(s.Text);

    private static EnbTextEffect Reveal(int direction, float initial, float intensity)
        => new() { Type = 5, Direction = direction, Initial = initial, Intensity = intensity, Speed = 1f };

    [Fact]
    public void DirectionFourKeepsTheShownBytesAndFillsTheRestWithRandomChars()
    {
        var o = _text.Element("HELLO");
        var mirror = new EnbCrtRand { State = 7 };
        var local = new EnbStringClass();
        var copy = new EnbStringClass();
        o.BuildRevealText(Reveal(4, 0f, 1f), ref local, ref copy, 5, 2);
        string expected = "HE" + NextChar(mirror) + NextChar(mirror) + NextChar(mirror);
        Assert.Equal(expected, Text(local));
        Assert.Equal(5, local.GetLength());
        Assert.False(copy.HasBuffer);
        Assert.Equal("HELLO", Text(o.Style.String08));
    }

    [Fact]
    public void DirectionThreePutsTheRandomCharsFirstAndTheTextsTailAfter()
    {
        var o = _text.Element("HELLO");
        var mirror = new EnbCrtRand { State = 7 };
        var local = new EnbStringClass();
        var copy = new EnbStringClass();
        o.BuildRevealText(Reveal(3, 0f, 1f), ref local, ref copy, 5, 2);
        string expected = "" + NextChar(mirror) + NextChar(mirror) + NextChar(mirror) + "LO";
        Assert.Equal(expected, Text(local));
        Assert.Equal(5, local.GetLength());
        Assert.False(copy.HasBuffer);
    }

    [Fact]
    public void OtherDirectionsMarkRandomBytesAndShowTheMarkedText()
    {
        var o = _text.Element("HELLO");
        var mirror = new EnbCrtRand { State = 7 };
        var marks = new byte[5];
        for (int count = 0; count < 2; count++)
        {
            int d = 0x8000 / (5 - count);
            int r = mirror.Next() / d;
            for (int i = 0, j = 0; i < 5; i++)
            {
                if (marks[i] != 0) continue;
                if (j == r) { marks[i] = 1; break; }
                j++;
            }
        }
        var local = new EnbStringClass();
        var none = new EnbStringClass();
        o.BuildRevealText(Reveal(0, 0f, 1f), ref local, ref none, 5, 2);
        Assert.Equal(2, o.Field414);
        var expected = new StringBuilder();
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(marks[i], o.Bytes303[i]);
            expected.Append(marks[i] != 0 ? "HELLO"[i] : ' ');
        }
        Assert.Equal(expected.ToString(), Text(local));

        // Intensity below 1.0 swaps the two: the clear bytes show the text, the marked ones a random char when +8 is
        // above 0.
        var local2 = new EnbStringClass();
        o.BuildRevealText(Reveal(0, 1f, 0.5f), ref local2, ref none, 5, 2);
        expected.Clear();
        for (int i = 0; i < 5; i++) expected.Append(marks[i] != 0 ? NextChar(mirror) : "HELLO"[i]);
        Assert.Equal(expected.ToString(), Text(local2));
    }

    [Fact]
    public void TheEllipsisIsAppendedWhenSet()
    {
        var o = _text.Element("HELLO");
        o.Byte406 = 1;
        var local = new EnbStringClass();
        o.Bytes303.Slice(0, 5).Fill(1);
        o.Field414 = 5;
        var none = new EnbStringClass();
        o.BuildRevealText(Reveal(0, 0f, 1f), ref local, ref none, 5, 5);
        Assert.Equal("HELLO...", Text(local));
        Assert.Equal(8, local.GetLength());
    }

    [Fact]
    public void TheStepBuildsTheTextureAndFlagsTheEndOfTheReveal()
    {
        var o = _text.Element("HELLO");
        o.Fields270[0] = 400;
        o.Field420 = 9;
        o.Byte4C5 = 1;
        o.Byte404 = 1;
        o.StepEffect(Reveal(4, 0f, 1f));
        var mirror = new EnbCrtRand { State = 7 };
        string expected = "HE" + NextChar(mirror) + NextChar(mirror) + NextChar(mirror);
        Assert.Equal(_font.TextWidth(Z(expected)), o.Field2C4);
        Assert.Equal(o.Field2C4, o.Field424);
        Assert.Equal(0, o.Field420);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal(0, o.Byte404);
        Assert.Equal(1, o.Byte4C4);

        o.Fields270[0] = 1200;
        o.StepEffect(Reveal(4, 0f, 1f));
        Assert.Equal(_font.TextWidth(Z("HELLO")), o.Field2C4);
        Assert.Equal(1, o.Byte404);
    }
}
