using EnbNext.App;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>"Camera turn speed" in the whole client, from the player's choice to the camera.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextCameraSpeedTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-camera-speed-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheChoiceHoldsAtOnce(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, CameraTurnSpeed: 250), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        Assert.Equal(2.5f, session.CameraTurnSpeed);
        client.Own.Options.Keep(client.Own.Options.Kept with { Quality = client.Own.Options.Kept.Quality with { CameraTurnSpeed = 15 } });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.Equal(.15f, session.CameraTurnSpeed);
        client.Host.End();
    });
}
