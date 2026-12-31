namespace EnbNext.RetailRender.Tests;

/// <summary>The CRT math ports (acos 00A26B20, pow 00A27C90) and the 24-bit Chop255.</summary>
public sealed class EnbCrtMathTests
{
    [Fact]
    public void AcosTakesTheCrtEdges()
    {
        Assert.Equal(0.0, EnbX87.CrtAcos(1f));
        Assert.Equal(Math.PI, EnbX87.CrtAcos(-1f));
        Assert.True(double.IsNaN(EnbX87.CrtAcos(1.5f)));
        Assert.Equal(Math.PI / 2, EnbX87.CrtAcos(0f));
    }

    [Fact]
    public void TheSlerpTableIsTheCrtAcosOfItsArguments()
    {
        Assert.Equal((float)EnbX87.CrtAcos(-1f), EnbQuaternionSlerp.Acos[0]);
        Assert.Equal((float)EnbX87.CrtAcos(0f), EnbQuaternionSlerp.Acos[512]);
        Assert.Equal((float)EnbX87.CrtAcos(0.5f), EnbQuaternionSlerp.Acos[768]);
    }

    [Fact]
    public void PowIsExactWhereTheX87IsExact()
    {
        Assert.Equal(0.5f, EnbX87.CrtPow(0.25f, 0.5f));
        Assert.Equal(1024f, EnbX87.CrtPow(2f, 10f));
        Assert.Equal(-27f, EnbX87.CrtPow(-3f, 3f));
    }

    [Fact]
    public void Chop255MultipliesAtTwentyFourBitsTowardZero()
    {
        // FLDCW 0xC00 comes before the FMULs (0099C6A3 then 0099C6B9; 00955AE6 then 00955B02): the product
        // 256.99999988 is cut to 256.99998, not rounded to 257.
        Assert.Equal(256, EnbHslAdjust.Chop255(BitConverter.Int32BitsToSingle(0x3F810101)));
        Assert.Equal(256.99998f, EnbX87.MulChop(BitConverter.Int32BitsToSingle(0x3F810101), 255f));
        Assert.Equal(-256.99998f, EnbX87.MulChop(-BitConverter.Int32BitsToSingle(0x3F810101), 255f));
        Assert.Equal(255, EnbHslAdjust.Chop255(1f));
        Assert.Equal(127, EnbHslAdjust.Chop255(0.5f));
        Assert.Equal(0, EnbHslAdjust.Chop255(0f));
    }
}
