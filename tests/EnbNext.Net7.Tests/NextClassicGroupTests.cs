using EnbNext.App;
using EnbNext.Presentation;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The shortcuts of the player's other characters beside their rows in the original window of the group, beside the earlier client's, and in the whole client as the program makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextClassicGroupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-classic-group-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1, 640, 480)]
    [InlineData(1.25, 1600, 900)]
    public void TheCirclesStandBesideTheRowsAsToday(double scale, int width, int height) => NextModernFramesTests.TheClassicCirclesAreAsToday(scale, width, height);

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => NextModernFramesTests.TheClassicCirclesMakeNothingInAQuietFrame();

    private sealed class Rings : IEnbNextCircles
    {
        public readonly List<string> Asked = [];
        public int Count => 3;
        public EnbRemoteShortcutMember[] Members { get; } = [new(21, "a/1", "Ann", true, [new(4, "Thing", "About it", null, 1, 1, 1, true, false, false)], [4, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1])];
        public void Bind(string key, int circle, int place) => Asked.Add($"bind {key} {circle} {place}");
        public void Ask(uint avatar, int place) => Asked.Add($"ask {avatar} {place}");
    }

    /// <summary>They are there with the original interface, over the circles the host gives, and go with the Modern UI; pressed by events of Windows.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InTheWholeClient() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false));
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        var circles = client.Own.Things!.Circles;
        Assert.IsType<NextCircles>(circles.Circles!());
        var rings = new Rings();
        circles.Circles = () => rings;
        void Heard()
        {
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the events");
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented >= shown + 2, "two pictures");
        }

        void Mouse(SDL_EventType type, EnbUiPoint at, byte button = 1)
        {
            var screen = client.Own.Things!.Desk.Size;
            (client.Surface.X, client.Surface.Y) = ((float)(at.X / screen.Width * client.Surface.PixelWidth), (float)(at.Y / screen.Height * client.Surface.PixelHeight));
            SDL_Event e = default;
            e.type = (uint)type;
            if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            else (e.button.button, e.button.x, e.button.y) = (button, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        Heard();
        Assert.Empty(circles.Hits);
        EnbGroupWindowTests.SetGroup(session, true, -1, "", ("Dax", 20, -1), ("Ann", 21, -1));
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        EnbGroupWindowTests.EndPacket(session);
        client.Until(() => circles.Hits.Count == 3, "the circles");
        var at = circles.Hits.Single(static h => h.Index == 12).Bounds.Center;
        var beside = new EnbUiPoint(at.X, at.Y + 150);
        const SDL_EventType Moves = SDL_EventType.SDL_EVENT_MOUSE_MOTION, Down = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, Up = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
        // Pressed on it and let go beside it: nothing; a click asks once.
        Mouse(Moves, at);
        Mouse(Down, at);
        Mouse(Moves, beside);
        Mouse(Up, beside);
        Assert.Empty(rings.Asked);
        Mouse(Moves, at);
        Mouse(Down, at);
        Mouse(Up, at);
        Assert.Equal(["ask 21 4"], rings.Asked);
        Mouse(Down, at, 3);
        Mouse(Up, at, 3);
        Assert.True(circles.Choice.IsOpen);

        void Takes(bool modern)
        {
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = modern } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        }

        Takes(true);
        Assert.False(circles.IsOpen || circles.Choice.IsOpen);
        Takes(false);
        client.Until(() => circles.Hits.Count == 3, "the circles again");
        client.Host.End();
        Assert.False(circles.IsOpen);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });
}
