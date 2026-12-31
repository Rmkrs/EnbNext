namespace EnbNext.RetailRender.Tests;

public sealed class EnbAssetStatisticsTests
{
    [Fact]
    public void RequestsCountOnlyWhenEnabledUnderTheLoweredName()
    {
        var statistics = new EnbAssetStatistics();
        statistics.CountRequested("Ship");
        Assert.Empty(EnbHashTemplateTests.Names(in statistics.RequestedNames));
        statistics.CountRequests = true;
        statistics.CountRequested("Ship");
        statistics.CountRequested("SHIP");
        Assert.Equal(2, Assert.Single(EnbHashTemplateTests.Names(in statistics.RequestedNames), p => p.Key == "ship").Value);
    }

    [Fact]
    public void MissingAlwaysCounts()
    {
        var statistics = new EnbAssetStatistics();
        statistics.CountMissing("X");
        Assert.Equal(1, EnbHashTemplateTests.Names(in statistics.MissingNames)["x"]);
    }

    [Fact]
    public void OnlyAsciiCapitalsAreLowered() => Assert.Equal("\u00C4b", EnbAssetStatistics.Lower("\u00C4B"));

    [Fact]
    public void CreateRenderObjCountsMissingAndRequestedNames()
    {
        var manager = new EnbW3DAssetManager { FileFactory = new TestFileFactory() };
        Assert.Null(manager.CreateRenderObj("Gone"));
        Assert.Equal(1, EnbHashTemplateTests.Names(in manager.Statistics.MissingNames)["gone"]);
        Assert.Empty(EnbHashTemplateTests.Names(in manager.Statistics.RequestedNames));

        var auto = new EnbW3DAssetManager { FileFactory = new TestFileFactory(), AutoLoad = true };
        auto.Statistics.CountRequests = true;
        Assert.Null(auto.CreateRenderObj("Gone"));
        Assert.Equal(1, EnbHashTemplateTests.Names(in auto.Statistics.MissingNames)["gone"]);
        Assert.Equal(1, EnbHashTemplateTests.Names(in auto.Statistics.RequestedNames)["gone"]);
    }

    [Fact]
    public void AFoundNameCountsNothing()
    {
        var manager = new EnbW3DAssetManager();
        manager.Statistics.CountRequests = true;
        manager.AddPrototype(new TestPrototypeClass("BOX01"));
        Assert.NotNull(manager.CreateRenderObj("box01"));
        Assert.Empty(EnbHashTemplateTests.Names(in manager.Statistics.MissingNames));
        Assert.Empty(EnbHashTemplateTests.Names(in manager.Statistics.RequestedNames));
    }
}
