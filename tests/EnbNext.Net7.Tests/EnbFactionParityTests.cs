using EnbNext.Presentation;
namespace EnbNext.Net7.Tests;
public sealed class EnbFactionParityTests
{
    [Theory]
    [InlineData(0,.05f,.05f)]
    [InlineData(250,.075f,.025f)]
    [InlineData(-250,.025f,.075f)]
    [InlineData(500,.1f,0)]
    [InlineData(-500,0,.1f)]
    [InlineData(999,.1499f,0)]
    [InlineData(-999,0,.1499f)]
    [InlineData(1000,.15f,0)]
    [InlineData(1001,.1001f,0)]
    [InlineData(-1000,0,.15f)]
    [InlineData(-1001,0,.1001f)]
    [InlineData(12000,1,0)]
    [InlineData(-12000,0,1)]
    public void NativeNeutralWindowAndGaugeClamp(float reaction,float love,float hate)
    {
        var actual=EnbPlayerFactions.Gauges(reaction);
        Assert.Equal(love,actual.Love,5);Assert.Equal(hate,actual.Hate,5);
    }
}
