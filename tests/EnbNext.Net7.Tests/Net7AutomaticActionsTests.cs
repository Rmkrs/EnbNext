using EnbNext.Presentation;
using EnbNext.App;
using System.Text.Json;
namespace EnbNext.Net7.Tests;

public sealed class Net7AutomaticActionsTests
{
    [Fact]
    public void DefaultsAndPersistenceKeepFourOptionsIndependent()
    {
        var legacy=JsonSerializer.Deserialize<EnbStartupPreferences>("{}")!;
        Assert.Equal(new EnbQualityOfLifeOptions(),legacy.QualityOfLife??new());
        Assert.Equal(60,legacy.BackgroundGameplayFps);Assert.False(legacy.BackgroundFpsCap);Assert.Equal(0,legacy.BackgroundFpsLimit);
        Assert.Equal(60,(legacy with {BackgroundFpsCap=true,BackgroundGameplayFps=0}).BackgroundFpsLimit);
        var enabled=legacy with {QualityOfLife=new(true,false,true,false)};
        Assert.Equal(enabled,JsonSerializer.Deserialize<EnbStartupPreferences>(JsonSerializer.Serialize(enabled)));
    }
}
