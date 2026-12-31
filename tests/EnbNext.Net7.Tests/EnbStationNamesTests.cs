using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The names of the rooms and terminals stand by themselves.</summary>
public sealed class EnbStationNamesTests
{
    [Fact]
    public void TheNames()
    {
        Assert.Equal(["Hangar", "Main Deck", "Bazaar", "Lounge", ""], Enumerable.Range(0, 5).Select(i => EnbStationNames.Room((uint)i)));
        Assert.Equal(["Refining", "Analyze", "Manufacturing", "Jobs", "Intergalactic Net", "Customize Ship", "Customize Avatar", "Training", null], Enumerable.Range(0, 9).Select(i => EnbStationNames.Terminal((uint)i)));
    }
}
