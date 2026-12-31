using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, its dispatch and the types 1..4. The other types have tests of their own.
/// These build the element through its constructor 006D47C0
/// (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffectTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();

    public void Dispose() => _text.Dispose();

    private static EnbTextEffect Effect(int type, float initial, float intensity, float speed)
        => new() { Type = type, Initial = initial, Intensity = intensity, Speed = speed };

    [Fact]
    public void NoEffectAndUnknownTypesDoNothing()
    {
        var o = _text.Element();
        o.StepEffect(null);
        o.StepEffect(Effect(0, 1f, 1f, 1f));
        o.StepEffect(Effect(0x15, 1f, 1f, 1f));
        Assert.Equal(0, o.Byte404);
        Assert.All(o.Fields254.ToArray(), v => Assert.Equal(0, v));
    }

    [Fact]
    public void TypeOneSwingsTheScaleBySine()
    {
        var o = _text.Element();
        o.Fields270[4] = 250;
        o.Byte4C5 = 1;
        o.StepEffect(Effect(1, 0f, 2f, 1f));
        float a = 250f * 1f;
        a *= BitConverter.Int32BitsToSingle(0x3BCDE277);
        Assert.Equal((float)(Math.Sin(a) * 2f) + 1f, o.Field2F4);
        Assert.Equal(3f, o.Field2F4, 3);
        Assert.Equal(2, o.Fields254[4]);
        Assert.Equal(1, o.Byte404);
        Assert.Equal(0, o.Byte4C5);
        o.Fields270[8] = 1;
        o.StepEffect(Effect(1, 0f, 2f, 1f));
        Assert.Equal(0, o.Fields270[4]);
        Assert.Equal(1f, o.Field2F4);
    }

    [Fact]
    public void TypeTwoBlinksTheAlphaInATriangle()
    {
        var o = _text.Element();
        o.Fields270[4] = 100;
        o.StepEffect(Effect(2, 0f, 0f, 1f));
        Assert.Equal(100f / 250f, o.Colour494.W);
        o.Fields270[4] = 900;
        o.StepEffect(Effect(2, 0f, 0f, 1f));
        Assert.Equal((500f - 400f) / 250f, o.Colour494.W);
        Assert.Equal(2, o.Fields254[3]);
        Assert.Equal(1, o.Byte404);
        Assert.Throws<DivideByZeroException>(() => o.StepEffect(Effect(2, 0f, 0f, 1000f)));
    }

    [Fact]
    public void TypeThreeRotatesByCosineOrStopsAtAQuarterTurn()
    {
        var o = _text.Element();
        o.Fields270[0] = 130;
        o.Fields270[1] = 100;
        o.Fields270[8] = 1;
        o.Fields270[3] = 77;
        o.StepEffect(Effect(3, 1f, 1f, 1f));
        Assert.Equal(-1f, o.Field2F8);
        Assert.Equal(30, o.Fields270[3]);
        Assert.Equal(2, o.Fields254[2]);
        Assert.Equal(1, o.Byte404);
        o.Fields270[8] = 0;
        o.Byte404 = 0;
        o.Fields270[3] = 1000;
        o.StepEffect(Effect(3, 0f, 1f, 1f));
        Assert.Equal(-(float)Math.Sin(BitConverter.Int32BitsToSingle(0x3FC90FDA)), o.Field2F8);
        Assert.Equal(1, o.Byte404);
        o.Byte404 = 0;
        o.Fields270[3] = 100;
        o.StepEffect(Effect(3, 2f, 1f, 1f));
        float a = 100f * BitConverter.Int32BitsToSingle(0x3BCDE277);
        Assert.Equal(-(float)Math.Cos(a), o.Field2F8);
        Assert.Equal(0, o.Byte404);
    }

    [Fact]
    public void TypeFourRampsTheAlphaTowardItsTarget()
    {
        var o = _text.Element();
        o.Fields270[0] = 200;
        o.Fields270[1] = 100;
        o.Colour494.W = 0f;
        o.StepEffect(Effect(4, -1f, 1f, 10f));
        Assert.Equal(0.5f, o.Colour494.W, 5);
        Assert.Equal(0, o.Byte404);
        Assert.Equal(0, o.Fields270[5]);
        o.StepEffect(Effect(4, -1f, 1f, 10f));
        o.StepEffect(Effect(4, -1f, 1f, 10f));
        Assert.Equal(1f, o.Colour494.W);
        Assert.Equal(1, o.Byte404);
        Assert.Equal(2, o.Fields254[3]);
        o.Byte404 = 0;
        o.Fields270[5] = 100;
        o.StepEffect(Effect(4, 0f, 1f, 10f));
        Assert.Equal(10f * BitConverter.Int32BitsToSingle(0x3A03126F) * 100f, o.Colour494.W);
        Assert.Equal(200, o.Fields270[5]);
        o.Fields270[5] = 1000;
        o.StepEffect(Effect(4, 2f, 1f, 10f));
        Assert.Equal(1f, o.Colour494.W);
        Assert.Equal(1, o.Byte404);
    }

    [Fact]
    public void TypesAboveTheTableDoNothing()
    {
        var o = _text.Element();
        o.Byte4C5 = 1;
        o.StepEffect(Effect(0x15, 0f, 0f, 1f));
        o.StepEffect(Effect(0, 0f, 0f, 1f));
        Assert.Equal(1, o.Byte4C5);
        Assert.Equal(0, o.Byte404);
    }
}
