using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

public sealed class EnbDamageMeterRateTextTests
{
    // The meter is drawn again only when a rate's text changes; the test that decides it must agree with Number.
    [Fact]
    public void SameNumberAgreesWithTheFormattedText()
    {
        var random = new Random(7);
        for (int i = 0; i < 20000; i++)
        {
            double maximum = Math.Pow(10, random.NextDouble() * 8), otherMaximum = maximum * (0.9 + random.NextDouble() * 0.2);
            double value = random.NextDouble() * maximum, other = value * (0.98 + random.NextDouble() * 0.04);
            bool same = EnbDamageNumbers.Number(value, maximum) == EnbDamageNumbers.Number(other, otherMaximum);
            Assert.Equal(same, EnbDamageNumbers.SameNumber(value, maximum, other, otherMaximum));
        }
        Assert.True(EnbDamageNumbers.SameNumber(123.2, 500, 123.4, 500));
        Assert.False(EnbDamageNumbers.SameNumber(123.2, 500, 123.6, 500));
        Assert.False(EnbDamageNumbers.SameNumber(999, 999, 999, 1000));
    }
}
