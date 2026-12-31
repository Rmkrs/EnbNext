using EnbNext.Engine;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The first formulas of the manufacturing terminal are asked for with all tech levels, in both interfaces; in the whole client as the program makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextClassicLevelsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-levels-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTerminalAsksForAllLevelsOnceEachTimeItIsOpen(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new EnbQualityOfLifeOptions(ModernUi: modern));
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.OpenStation(false, 0x1234);
        void Turns() { for (int i = 0; i < 10; i++) Assert.True(client.Host.Turn()); }
        Turns();
        var station = (EnbStationView)session.ActiveView1350!;
        for (int time = 0; time < 2; time++)
        {
            station.OpenWindow(EnbStationView.Manufacturing, 0x1234);
            client.Until(() => station.Manufacturing18C is { Open7C: true }, "the terminal");
            Turns();
            var window = station.Manufacturing18C!;
            Assert.True(window.AsksForAllLevels);

            // The server is told with the first formulas; from then on the player's choice stays.
            window.AsksForAllLevels = false;
            Turns();
            Assert.False(window.AsksForAllLevels);
            window.Close();
            Turns();
            Assert.False(window.Open7C);
        }
    });
}
