using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Focus mode of the player's several clients on the whole ported client: its window becomes a small picture and the large one, by the layout of another client and by a click, and the click is none in the game.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostFocusTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-focus-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // Counts what of the mouse comes through to those behind it.
    private sealed class Behind : IEnbHostFeature
    {
        public int Events;
        public bool Takes(in SDL_Event e)
        {
            if ((SDL_EventType)e.type is SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP or SDL_EventType.SDL_EVENT_MOUSE_WHEEL) Events++;
            return false;
        }
    }

    private static SDL_Event Mouse(SDL_EventType type)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        e.button.button = 1;
        return e;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASmallPictureBecomesTheLargeOneByAClick() => EnbHostLoopTests.Alone(server =>
    {
        var behind = new Behind();
        using var client = new Whole(_root, server, features: [behind]);
        EnbOwnThingsTests.Enters(client).SetMode(0); // in space, where the menu is drawn
        var (own, window) = (client.Own, client.Surface);
        Assert.False(own.Draws);
        Assert.Equal(24, own.Focus!.NameSize); // as startup.json has it from the start
        own.Focus.SetNameSize(30);
        Assert.Equal(30, client.Host.Window.Preferences.FocusNameSize);
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true } });
        client.Until(() => own.Box!.Bus is not null, "the way to the others");
        Assert.Same(own.Box!.Bus, own.Focus.Bus);
        var id = Guid.NewGuid();
        var other = new MultiboxPeer(own.Others, new(id, "Sunrise", Guid.Empty, 1, "Another", 0, null, false, false, [], "", null, false));
        try
        {
            client.Until(() => own.Focus.Bus!.Peers.Length == 1, "the other one");
            client.Host.Window.Capture();
            var kept = client.Host.Window.Preferences;
            var place = window.Position;
            // The other client turns it on: this one is small.
            other.PublishFocus(new(DateTime.UtcNow.Ticks, true, id, 0, 0, 2560, 1400, 24));
            _ = other.AnnounceAsync();
            client.Until(() => own.Focus.IsThumbnail, "the small picture");
            var small = EnbFocusModePlacement.Thumbnail(new(0, 0, 2560, 1400), 0, 1);
            Assert.Equal((false, (small.X, small.Y, small.Width, small.Height), true), (window.Framed, window.Placed, window.Thumbnail is > 0 and <= 1));
            Assert.True(own.Draws);
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            Assert.Empty(client.Told); // the name is drawn
            window.Events.Enqueue(Mouse(SDL_EventType.SDL_EVENT_MOUSE_WHEEL));
            Assert.True(client.Host.Turn());
            Assert.Equal(0, behind.Events);
            // A click on it: it is the large one, and none of that click is the game's.
            window.Events.Enqueue(Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN));
            client.Until(() => !own.Focus.IsThumbnail && window.Thumbnail is null, "the large one");
            var large = EnbFocusModePlacement.Main(new(0, 0, 2560, 1400), 1);
            Assert.Equal((0, 1, (large.X, large.Y, large.Width, large.Height)), (behind.Events, window.Raised, window.Placed));
            window.Events.Enqueue(Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN));
            Assert.True(client.Host.Turn());
            Assert.Equal(1, behind.Events); // now he plays
            client.Until(() => other.Peers is [{ Focus: { On: true } layout }] && layout.Main == own.Box!.Instance, "the other one hears it");
            // Off, for all; the window is as it was.
            Switch();
            client.Until(() => window.Framed, "its frame");
            Assert.Equal((false, place), (client.Host.Window.InFocusMode, window.Position));
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.ElapsedMilliseconds < 600;) Assert.True(client.Host.Turn());
            var now = client.Host.Window.Preferences;
            Assert.Equal((kept.DisplayWidth, kept.DisplayHeight, false, place.X, place.Y), (now.DisplayWidth, now.DisplayHeight, now.Maximized, now.X ?? place.X, now.Y ?? place.Y));
            // It is on when the session ends: the window goes back to the player.
            Switch();
            client.Until(() => !window.Framed, "on again");
            client.Host.End();
            Assert.True(window.Framed && !client.Host.Window.InFocusMode && own.Focus is null);
            Assert.Empty(client.Told);

            // By the menu of multibox, with the mouse.
            void Switch()
            {
                var menu = own.Things!.Multibox;
                menu.Toggle(static () => new(300, 700, 24, 24));
                client.Until(() => menu.Hits.Count > 0, "the menu");
                var at = menu.Hits.Single(static h => h.Part == EnbOwnMultiboxMenu.Switch && EnbOwnMultiboxMenu.Rows[h.Index].Key == "focus").Bounds.Center;
                (window.X, window.Y) = ((float)(at.X * own.Things.Desk.Scale), (float)(at.Y * own.Things.Desk.Scale));
                bool was = own.Focus!.IsOn;
                foreach (var type in new[] { SDL_EventType.SDL_EVENT_MOUSE_MOTION, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP })
                {
                    var e = Mouse(type);
                    if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (window.X, window.Y);
                    else (e.button.down, e.button.x, e.button.y, e.button.clicks) = (type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, window.X, window.Y, 1);
                    window.Events.Enqueue(e);
                    client.Until(() => window.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
                    for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
                }

                Assert.Equal(!was, own.Focus.IsOn);
                if (menu.IsOpen) menu.Toggle(static () => new(300, 700, 24, 24));
            }
        }
        finally { other.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30)); }
    });
}
