using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>004F2960's default light radius: FDIV to 24 bits, FPATAN in extended, one rounding at the float
/// store.</summary>
public sealed class EnbOrbitalLightRadiusTests
{
    [Fact]
    public void TheArctangentIsRoundedOnceAtTheStore()
    {
        Assert.Equal((float)Math.Atan(1.0), EnbOrbitalObject.DefaultLightRadius(3f, 3f));
        float q = 1f / 3f;
        Assert.Equal((float)Math.Atan(q), EnbOrbitalObject.DefaultLightRadius(1f, 3f));
        Assert.Equal(0f, EnbOrbitalObject.DefaultLightRadius(0f, 100f));
    }
}
