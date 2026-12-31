using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Stage = EnbNext.Net7.Tests.NextReconnectTests.Stage;

namespace EnbNext.Net7.Tests;

/// <summary>A new sector that says nothing more. The map does not stay up for good: after a minute the player is at the login and reads why. The clock is the test's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostStuckTests : IDisposable
{
    private readonly EnbLoginTaskTests _globals = new();

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        _globals.Dispose();
    }

    private static void With(Action<Stage> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        using var stage = new Stage();
        body(stage);
    });

    private static void Seconds(Stage s, int count, int each = 1000)
    {
        for (int i = 0; i < count; i++)
        {
            Interlocked.Add(ref s.Clock, each);
            s.Turn();
        }
    }

    // In the sector, and on the way to the next: the client loads and shows its map.
    private static EnbGameTask Loads(Stage s)
    {
        var game = s.Enter();
        s.Turn();
        game.Client78!.IsLoading = true;
        game.Client78.LoadingView!.BeginWithoutNames();
        while (s.Server.Seen.TryTake(out _)) { }
        s.Turn();
        return game;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void AfterAMinuteOfSilenceTheLoginComes(bool forwards) => With(s =>
    {
        var game = Loads(s);
        var session = s.World.Network.Session!;
        session.Proxy.Control.Forwards = forwards; // false: the handoff is under way
        Seconds(s, 59);
        Assert.Same(game, s.Game);
        Assert.True(game.Client78!.LoadingView is { Byte68: true });
        Seconds(s, 1);
        s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeLogin }, "the login");
        Assert.Equal("The connection to the server was lost. Please try logging in again.", s.Asked.Replace("  ", " "));
        Assert.Null(game.Client78);
        Assert.False(s.Kernel.Ends0C);
        // The server hears it, and once.
        Assert.Equal(0x01020304, BitConverter.ToInt32(s.Server.Next(0x1008).Body));
        s.Until(() => session.Threads == 0 && session.Proxy.IsFreed, "the old connection has ended");
        Assert.DoesNotContain(s.Server.Seen, static d => d.Opcode == 0x1008);
        Assert.Contains("STUCK LOADING", Assert.Single(s.Log));
        // He logs in again, and the minute begins anew.
        s.Login!.Question34!.Close();
        s.Login.SetMode(EnbLoginTask.ModeLogsIn);
        s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeCharacters }, "the characters");
        s.Login.Slot1080 = 3;
        s.Login.Enter();
        var again = s.InTheSector();
        again.Client78!.IsLoading = true;
        Seconds(s, 58);
        Assert.Same(again, s.Game);
        Assert.Empty(s.Told);
    });

    /// <summary>A slow server, or a busy PC, is no silent one: each frame begins the minute anew, a turn that takes long counts for a second, and who does not load does not wait.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsSlowIsNotSilent() => With(s =>
    {
        var game = Loads(s);
        Seconds(s, 55);
        long frames = s.World.Network.Frames;
        Server.Send(s.Server.Place, s.Server.Client!, 0x01020304, 0x2010, [16, 0, 0x34, 0, 1, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0]);
        s.Until(() => s.World.Network.Frames > frames, "the frame");
        Seconds(s, 58);
        Assert.Same(game, s.Game);
        game.Client78!.IsLoading = false;
        s.Turn();
        game.Client78.IsLoading = true;
        Seconds(s, 40, 600_000);
        Assert.Same(game, s.Game);
        game.Client78.IsLoading = false;
        Seconds(s, 200);
        Assert.Same(game, s.Game);
        Assert.Empty(s.Log);
    });
}
