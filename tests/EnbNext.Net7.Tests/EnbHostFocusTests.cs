using EnbNext.Net7.Retail;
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

    /// <summary>A small picture shows no interface in space when the player wants that. A question and a hit on the hull bring it back: the one for as long as it waits, the other for a while. The large one has its interface at once; what he hid himself stays hidden.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void ASmallPictureHidesItsInterface() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        var own = client.Own;
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true } });
        client.Until(() => own.Box!.Bus is not null, "the way to the others");
        var id = Guid.NewGuid();
        var other = new MultiboxPeer(own.Others, new(id, "Sunrise", Guid.Empty, 1, "Another", 0, null, false, false, [], "", null, false));
        try
        {
            client.Until(() => own.Focus!.Bus!.Peers.Length == 1, "the other one");
            var hidden = own.Things!.Hidden;
            long now = 100_000;
            hidden.Clock = () => now;
            void Turns()
            {
                for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
            }

            void Small(bool hides)
            {
                other.PublishFocus(new(DateTime.UtcNow.Ticks, true, id, 0, 0, 2560, 1400, 24, hides));
                _ = other.AnnounceAsync();
                client.Until(() => own.Focus!.IsThumbnail && own.Focus.HidesInterface == hides, "the small picture");
                Turns();
            }

            void Large()
            {
                client.Surface.Events.Enqueue(Mouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN));
                client.Until(() => !own.Focus!.IsThumbnail, "the large one");
                Turns();
            }

            Small(false);
            Assert.False(hidden.IsHidden);
            Small(true);
            Assert.True(hidden.IsHidden);

            session.ShownQuestion!.Ask("YES_NO"u8, false, "Well?"u8, 0x140, true, false);
            Turns();
            Assert.False(hidden.IsHidden);
            now += 10 * EnbNextHiddenInterface.Stays;
            Turns();
            Assert.False(hidden.IsHidden);
            session.ShownQuestion.Close();
            Turns();
            Assert.False(hidden.IsHidden);
            now += EnbNextHiddenInterface.Stays;
            Turns();
            Assert.True(hidden.IsHidden);

            var ship = (EnbShipAuxData*)session.GetPlayerObject()!.AuxDataTree;
            Assert.True(ship != null);
            EnbItemsTestWorld.Set(&ship->HullPoints, 100f);
            Turns();
            Assert.True(hidden.IsHidden);
            EnbItemsTestWorld.Set(&ship->HullPoints, 90f);
            Turns();
            Assert.False(hidden.IsHidden);
            now += EnbNextHiddenInterface.Stays;
            Turns();
            Assert.True(hidden.IsHidden);

            // A private message to him, and none that he wrote or that went to a channel.
            var panel = (EnbChatPanel)session.ChatPanel!;
            void Hears(string name)
            {
                fixed (byte* text = System.Text.Encoding.ASCII.GetBytes(name + "\0")) panel.HeardFrom(text);
                Turns();
            }

            Hears("Megan");
            Assert.False(hidden.IsHidden);
            now += EnbNextHiddenInterface.Stays - 1;
            Turns();
            Assert.False(hidden.IsHidden);
            Hears("Megan"); // once more, and the time begins again
            now += EnbNextHiddenInterface.Stays - 1;
            Turns();
            Assert.False(hidden.IsHidden);
            now++;
            Turns();
            Assert.True(hidden.IsHidden);
            var looks = EnbClientAvatarData.CreateDefault(0, 0, 0);
            "Jenna\0"u8.CopyTo(looks.Bytes.AsSpan(0xD4));
            "Star\0"u8.CopyTo(looks.Bytes.AsSpan(0xE8));
            session.Avatars.Set(session.PlayerObjectId, new EnbClientAvatarObject(looks, 0, 1, null) { F221 = 1 });
            foreach (string name in new[] { "Jenna", "Jenna Star" })
            {
                Hears(name);
                Assert.True(hidden.IsHidden);
            }

            Hears("Jen");
            Assert.False(hidden.IsHidden);
            now += EnbNextHiddenInterface.Stays;
            Turns();
            Assert.True(hidden.IsHidden);

            fixed (byte* line = "[Group] Megan: hello\0"u8) ((EnbNext.Engine.Packets.IEnbPacketSClient)session).AddChatMessage(4, line, false);
            Turns();
            Assert.True(hidden.IsHidden);

            // The hold of a wreck and the mining window of the original look, and a question that only lights the button of the chat.
            var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
            void Shows(string what)
            {
                Turns();
                Assert.False(hidden.IsHidden, what);
                now += EnbNextHiddenInterface.Stays;
                Turns();
                Assert.True(hidden.IsHidden, what);
            }

            foreach (bool mined in new[] { false, true })
            {
                var thing = EnbClientGameObject.Create(session, (byte)(mined ? 0x26 : 0x19), mined ? 51u : 50u);
                session.AddGameObject(thing);
                cockpit.ScannerD4!.SetTarget(thing);
                Turns();
                Assert.True(hidden.IsHidden);
                if (mined) cockpit.ShowHarvest(true);
                else cockpit.AllowLoot(thing);
                Shows(mined ? "mined" : "the wreck");
                if (mined) cockpit.ShowHarvest(false);
                else cockpit.LootTarget();
                Turns();
                Assert.True(hidden.IsHidden);
            }

            foreach (uint number in new[] { 5u, 6u })
            {
                fixed (byte* text = "Well?\0"u8) session.OfferAction(text, number, 1);
                Shows("question " + number);
                Assert.True(panel.IsAsking264);
            }

            Large();
            Assert.False(hidden.IsHidden);

            // With the key it is hidden until he brings it back, as the large one too.
            hidden.Toggle();
            Small(true);
            Assert.True(hidden.IsHidden);
            Large();
            Assert.True(hidden.IsHidden);
            hidden.Toggle();
            Turns();
            Assert.False(hidden.IsHidden);
            Small(true);
            Assert.True(hidden.IsHidden);
            own.Focus!.Set(false);
            Turns();
            Assert.False(hidden.IsHidden);
            Assert.Empty(client.Told);
            client.Host.End();
        }
        finally
        {
            other.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
        }
    });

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
