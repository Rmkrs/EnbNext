namespace EnbNext.RetailRender.Tests;

public sealed class EnbX87FloorTests
{
    [Fact]
    public void TheCrtFloorRoundsDown()
    {
        // 00A26D75 runs FRNDINT under the word at 00BCF788 (0x173F, rounding down).
        Assert.Equal(2.0, EnbX87.CrtFloor(2.5));
        Assert.Equal(3.0, EnbX87.CrtFloor(3.5));
        Assert.Equal(2.0, EnbX87.CrtFloor(2.999));
        Assert.Equal(-1.0, EnbX87.CrtFloor(-0.5));
        Assert.Equal(-3.0, EnbX87.CrtFloor(-2.5));
        Assert.Equal(double.PositiveInfinity, EnbX87.CrtFloor(double.PositiveInfinity));
        Assert.True(double.IsNaN(EnbX87.CrtFloor(double.NaN)));
    }
}
