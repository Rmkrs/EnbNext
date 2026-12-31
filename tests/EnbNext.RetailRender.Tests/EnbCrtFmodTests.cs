namespace EnbNext.RetailRender.Tests;

/// <summary>__CIfmod 00A26E5A: the exact FPREM remainder with the sign of x, as 00933C50, 00938F20, 00939300 and
/// the dazzle blink use it.</summary>
public sealed class EnbCrtFmodTests
{
    [Fact]
    public void TheRemainderIsExactWithTheSignOfX()
    {
        const double TwoPi = 6.2831854820251465;
        Assert.Equal(7f - TwoPi, EnbX87.CrtFmod(7f, TwoPi));
        Assert.Equal(-(7f - TwoPi), EnbX87.CrtFmod(-7f, TwoPi));
        Assert.Equal(0.25, EnbX87.CrtFmod(3.25f, 1.0));
        Assert.Equal(-0.75, EnbX87.CrtFmod(-0.75f, 1.0));
        Assert.True(double.IsNaN(EnbX87.CrtFmod(double.PositiveInfinity, 1.0)));
    }
}
