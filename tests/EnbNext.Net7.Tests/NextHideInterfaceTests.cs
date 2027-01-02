using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using SDL;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>"Hide user interface" and the tooltips in a fixed position, in the whole client as the program makes it, with both interfaces; the mouse and the keys come as from Windows.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextHideInterfaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-hidden-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal sealed class Play(Whole client, EnbSClient session, Server server)
    {
        public Server Server => server;
        public readonly EnbSClient Session = session;
        public EnbOwnThings Things => client.Own.Things!;
        public EnbNextHiddenInterface Hidden => Things.Hidden;
        public EnbPlayerWindows Windows => (EnbPlayerWindows)Session.Player1284!;
        public EnbInterfaceTooltip Tooltip => Session.MainView1354!.Tooltip30!;

        public void Turns(int count)
        {
            for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
        }

        public void Until(Func<bool> done, string what) => client.Until(done, what);

        private void Heard()
        {
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the events");
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented >= shown + 2, "two pictures");
        }

        // A place of the interface's 640 x 480, 0 in the middle.
        public void Point(Vector2 at)
        {
            (client.Surface.X, client.Surface.Y) = ((at.X + 320f) / 640f * client.Surface.PixelWidth, (240f - at.Y) / 480f * client.Surface.PixelHeight);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        public void Wheel(Vector2 at)
        {
            (client.Surface.X, client.Surface.Y) = ((at.X + 320f) / 640f * client.Surface.PixelWidth, (240f - at.Y) / 480f * client.Surface.PixelHeight);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            (e.wheel.y, e.wheel.integer_y, e.wheel.mouse_x, e.wheel.mouse_y) = (1f, 1, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        public void Press(SDL_EventType type, bool right = false)
        {
            SDL_Event e = default;
            e.type = (uint)type;
            (e.button.button, e.button.x, e.button.y) = ((byte)(right ? 3 : 1), client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        public void Key(SDL_Scancode place, uint sign, bool down, SDL_Keymod held = 0, bool repeat = false)
        {
            client.Surface.Modifiers = down ? held : 0;
            SDL_Event e = default;
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            (e.key.scancode, e.key.key, e.key.down, e.key.mod, e.key.repeat) = (place, (SDL_Keycode)sign, down, held, repeat);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        // The key as the player has it from the start.
        public void AltZ()
        {
            foreach (var (place, key, down) in new[] { (SDL_Scancode.SDL_SCANCODE_LALT, SDL_Keycode.SDLK_LALT, true), (SDL_Scancode.SDL_SCANCODE_Z, SDL_Keycode.SDLK_Z, true), (SDL_Scancode.SDL_SCANCODE_Z, SDL_Keycode.SDLK_Z, false), (SDL_Scancode.SDL_SCANCODE_LALT, SDL_Keycode.SDLK_LALT, false) })
            {
                SDL_Event e = default;
                e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
                (e.key.scancode, e.key.key, e.key.down, e.key.mod) = (place, key, down, down ? SDL_Keymod.SDL_KMOD_LALT : SDL_Keymod.SDL_KMOD_NONE);
                client.Surface.Events.Enqueue(e);
                Heard();
            }
        }

        public void Escape()
        {
            foreach (var type in new[] { SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_EventType.SDL_EVENT_KEY_UP })
            {
                SDL_Event e = default;
                e.type = (uint)type;
                (e.key.scancode, e.key.key, e.key.down) = (SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE, type == SDL_EventType.SDL_EVENT_KEY_DOWN);
                client.Surface.Events.Enqueue(e);
                Heard();
            }
        }

        // The most of some pictures: not each has everything.
        public int Polygons()
        {
            int most = 0;
            for (int i = 0; i < 5; i++)
            {
                Turns(1);
                most = Math.Max(most, EnbW3DAssetManager.Instance!.Dx8!.DrawnPolygons);
            }

            return most;
        }

        // The middle of a gadget of the client that is enabled, says something, and has the mouse there.
        public Vector2 PlaceWithTooltip()
        {
            var gadgets = Session.MainView1354!.Gadgets2C!;
            for (float y = -235f; y < 240f; y += 10f)
                for (float x = -315f; x < 320f; x += 10f)
                {
                    var at = new Vector2(x, y);
                    foreach (var gadget in All(gadgets))
                        if (gadget.IsEnabled() && gadget.GetTooltip() != null && gadget.HitTest((x + 320f) / 640f, (240f - y) / 480f)) return at;
                }

            throw new InvalidOperationException("no gadget with a tooltip");
        }

        private static List<EnbGadget> All(EnbGadgetListManager manager)
        {
            var all = new List<EnbGadget>();
            for (var at = new EnbGadgetIterator(manager); at.Current() is { } gadget; at.Next()) all.Add(gadget);
            return all;
        }
    }

    // He stands on the main deck of a station, with somebody of the station and another player in it.
    private void InAStation(bool modern, Action<Play, EnbStationView, EnbStationRoom> body) => In(new(ModernUi: modern), play =>
    {
        var session = play.Session;
        EnbSClientSequenceTests.Meet(session, (int)session.PlayerObjectId, "Jenna", "Vale");
        EnbSClientSequenceTests.Meet(session, 77, "Loric", "Vale");
        EnbStationTestWorld.Dock(session);
        EnbStationRoomTests.TellAll(session, 0, [], [(1, 0, 3)], [new(1, 2, 3, 0, "Trader", "Ann", ""), new(1, 0, 8, 0, "Barkeeper", "Moe", "")]);
        play.Turns(5);
        var view = (EnbStationView)session.CockpitView135C!;
        view.ChangeRoom(1);
        play.Turns(5);
        var room = (EnbStationRoom)view.Shown60!;
        (room.Byte1FC, room.Byte1FD) = (false, false);
        play.Until(() => room.PlayerCC?.Person04 is { Way318.Count: 0 }, "he is in the room");
        EnbStationTestWorld.Packet(session, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, 1f, 2f, 0f).Int(0, 1));
        play.Turns(5);
        Assert.True(room.RoomAC == 1 && session.IsInAvatarPresentation && room.FindOther(77) is not null);
        body(play, view, room);
    });

    internal void In(EnbQualityOfLifeOptions? choices, Action<Play> body) => EnbHostLoopTests.Alone(server =>
    {
        EnbControlKeysManager.Forget(); // as at the start of the program: another test may have read control_keys.ini without Next's
        using var client = new Whole(_root, server, choices: choices);
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.SetMode(0);
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        body(new Play(client, session, server));
        Assert.True(client.Host.Turn());
        client.Host.End();
        Assert.True(!EnbOwnInterface.IsHidden && EnbOwnInterface.Escape is null && EnbInterfaceTooltip.OwnPlace is null);
    });

    /// <summary>Nothing of the interface is drawn, and none of it has the mouse; Escape brings it back, and does nothing else.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlySpaceIsSeen(bool modern) => In(new(ModernUi: modern), play =>
    {
        var button = play.PlaceWithTooltip();
        play.Point(button);
        int shown = play.Polygons();
        Assert.NotNull(EnbGadget.FrontGadget);

        play.Hidden.Toggle();
        Assert.True(play.Hidden.IsHidden);
        play.Point(button);
        int hidden = play.Polygons();
        Assert.True(hidden < shown / 2, $"{hidden} of {shown}");
        Assert.IsType<EnbSpaceGadget>(EnbGadget.FrontGadget);
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);
        Assert.IsType<EnbSpaceGadget>(EnbGadget.StickyLeft);
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
        Assert.True(play.Hidden.IsHidden && EnbGadget.StickyLeft is null);

        play.Escape();
        Assert.False(play.Hidden.IsHidden);
        play.Point(button);
        Assert.NotNull(EnbGadget.FrontGadget);
        Assert.True(play.Polygons() > hidden * 2);
        Assert.True(play.Session.ChatPanel is EnbChatPanel { PageF8: null, Page104: null }); // the menu of the options, which is Escape's else

        play.AltZ();
        Assert.True(play.Hidden.IsHidden);
        play.AltZ();
        Assert.False(play.Hidden.IsHidden);
        if (Directory.Exists(_root)) play.Hidden.Toggle(); // hidden when the session ends
    });

    /// <summary>The windows without a key of retail's open and close with the one the player gives them, in space and in a station, in both interfaces; who types in the chat opens none.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void TheWindowsHaveKeys(bool modern, bool station)
    {
        if (station) InAStation(modern, (play, _, _) => Keys(play));
        else In(new(ModernUi: modern), Keys);

        void Keys(Play play)
        {
            var (things, session) = (play.Things, play.Session);
            var own = session.OwnOptions!;
            own.Keep(own.Kept with { Multibox = own.Kept.Multibox with { Enabled = true, EnableDamageMeter = true, ShowDamageMeter = false, ShowCharacterPanel = false } });
            play.Turns(3);
            var chat = (EnbChatPanel)session.ChatPanel!;
            var all = new List<(string Action, Func<bool> IsOpen)>
            {
                (EnbNextControls.Friends, () => chat.PageF8 is EnbFriendsWindow { Open7C: true }), (EnbNextControls.Guild, () => chat.PageF8 is EnbGuildWindow { Open7C: true }),
                (EnbNextControls.GroupFinder, () => chat.PageF8 is EnbGroupFinderWindow { Open7C: true }),
                (EnbNextControls.Commands, () => things.Modern?.Chat.Commands.IsOpen ?? chat.PageF8 is EnbCommandsWindow { Open7C: true }),
                (EnbNextControls.DamageMeter, () => things.Play.Damage.IsShown), (EnbNextControls.Multibox, () => things.Multibox.IsOpen), (EnbNextControls.MyCharacters, () => own.Kept.Multibox.ShowCharacterPanel),
            };
            if (things.Modern is { } its) all.AddRange([(EnbNextControls.Wiki, () => its.Wiki is { IsOpen: true, IsSmall: false }), (EnbNextControls.Database, () => its.Database is { IsOpen: true, IsSmall: false }), (EnbNextControls.Options, () => things.Options.IsOpen)]);
            var keys = EnbControlKeysManager.Find(session)!;
            for (int i = 0; i < all.Count; i++)
                foreach (ref var mapping in keys.Keys) if (mapping.Definition->Name.ToString() == all[i].Action) mapping.First = EnbControlKeysManager.ChordOf("@^" + Letter(i));
            keys.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            static char Letter(int i) => "FGHJKLNPRT"[i];

            void Press(int i)
            {
                var (place, sign, both) = ((SDL_Scancode)((int)SDL_Scancode.SDL_SCANCODE_A + Letter(i) - 'A'), (uint)(Letter(i) + 32), SDL_Keymod.SDL_KMOD_LALT | SDL_Keymod.SDL_KMOD_LCTRL);
                play.Key(place, sign, true, both);
                play.Key(place, sign, false, both);
                play.Turns(3);
            }

            for (int i = 0; i < all.Count; i++)
                foreach (bool open in new[] { true, false })
                {
                    Press(i);
                    Assert.Equal((all[i].Action, open), (all[i].Action, all[i].IsOpen()));
                    if (chat.PageF8 is not EnbGuildWindow { LongC0: { Open7C: true } name }) continue;
                    Press(i); // without a guild it asks for the name of a new one, and who writes there has no key for the page
                    Assert.True(all[i].IsOpen());
                    name.Close();
                }

            if (things.Modern is { } small) Assert.True(small.Wiki is { IsOpen: true, IsSmall: true } && small.Database is { IsOpen: true, IsSmall: true }); // their pages stay

            // What the player has not switched on has a key that does nothing.
            own.Keep(own.Kept with { Multibox = own.Kept.Multibox with { Enabled = false, EnableDamageMeter = false } });
            play.Turns(3);
            for (int i = 4; i < 7; i++)
            {
                Press(i);
                Assert.Equal((all[i].Action, false), (all[i].Action, all[i].IsOpen()));
            }

            // A letter alone: with the line of the chat open it is written there.
            foreach (ref var mapping in keys.Keys) if (mapping.Definition->Name.ToString() == EnbNextControls.Friends) mapping.First = EnbControlKeysManager.ChordOf("J");
            keys.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            void J()
            {
                foreach (bool down in new[] { true, false }) play.Key(SDL_Scancode.SDL_SCANCODE_J, 'j', down);
                play.Turns(3);
            }

            foreach (bool down in new[] { true, false }) play.Key(SDL_Scancode.SDL_SCANCODE_RETURN, 13, down);
            Assert.True(chat.Window138!.IsTyping);
            J();
            Assert.False(all[0].IsOpen());
            play.Escape();
            Assert.False(chat.Window138!.IsTyping);
            J();
            Assert.True(all[0].IsOpen());
            J();
            Assert.False(all[0].IsOpen());
        }
    }

    /// <summary>The client's keys for the chat in the Modern UI, in space and in a station: they scroll the window that was used last by lines and pages, and hide and show all of them but for the typed line; in the original interface they are its own chat's.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, false), InlineData(true, true), InlineData(false, false)]
    public void TheKeysOfTheChat(bool modern, bool station)
    {
        if (station) InAStation(modern, (play, _, _) => Keys(play));
        else In(new(ModernUi: modern), Keys);

        void Keys(Play play)
        {
            var window = ((EnbChatPanel)play.Session.ChatPanel!).Window138!;
            string[] actions = ["Chat Page Up", "Chat Page Down", "Scroll Chat Up", "Scroll Chat Down", "Toggle Chat Window"];
            var keys = EnbControlKeysManager.Find(play.Session)!;
            for (int i = 0; i < actions.Length; i++)
                foreach (ref var mapping in keys.Keys) if (mapping.Definition->Name.ToString() == actions[i]) mapping.First = EnbControlKeysManager.ChordOf("@^" + "FGHJK"[i]);
            keys.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            void Press(int i)
            {
                var (place, both) = ((SDL_Scancode)((int)SDL_Scancode.SDL_SCANCODE_A + "FGHJK"[i] - 'A'), SDL_Keymod.SDL_KMOD_LALT | SDL_Keymod.SDL_KMOD_LCTRL);
                foreach (bool down in new[] { true, false }) play.Key(place, (uint)("FGHJK"[i] + 32), down, both);
                play.Turns(2);
            }

            if (play.Things.Modern is not { Chat: var chat })
            {
                Press(4);
                Assert.True(window.HiddenE4);
                Press(4);
                Assert.False(window.HiddenE4);
                return;
            }

            for (int i = 0; i < 200; i++) chat.Store.Add(2, "Line " + i, default, false, default, false);
            play.Turns(3);
            var first = chat.Windows[0];
            int At() => first.Active!.Filter.Scroll;
            Assert.Equal(0, At());
            Press(2);
            Press(2);
            Assert.Equal(2, At());
            Press(3);
            Assert.Equal(1, At());
            Press(0);
            Assert.True(first.Seen > 3 && At() == 1 + first.Seen);
            Press(1);
            Press(1);
            Assert.Equal(0, At());

            // Another window, once the player has used it.
            chat.NewTab(0);
            (chat.DraggedTab, chat.DragPoint) = (chat.Tabs[^1], new(first.Bounds.Right + 50, first.Bounds.Y - 150));
            chat.Drop(first);
            play.Turns(3);
            var second = chat.Windows[1];
            chat.Select(second, second.Active!);
            play.Turns(2);
            Press(2);
            Assert.Equal((0, 1), (At(), second.Active!.Filter.Scroll));

            Assert.All(chat.Windows, static w => Assert.NotEmpty(w.Hits));
            Press(4);
            Assert.All(chat.Windows, static w => Assert.Empty(w.Hits));
            foreach (bool down in new[] { true, false }) play.Key(SDL_Scancode.SDL_SCANCODE_RETURN, 13, down);
            play.Turns(2);
            Assert.Contains(first.Hits, static h => h.Part == EnbOwnChatWindow.Input); // what he types is seen
            play.Escape();
            Press(4);
            Assert.All(chat.Windows, static w => Assert.NotEmpty(w.Hits));
            Assert.False(window.HiddenE4);
        }
    }

    private sealed class Deeds : IEnbOwnDeeds
    {
        public readonly List<uint> Targets = [];
        public void Targeted(uint target) => Targets.Add(target);
        public void FiredAll() { }
        public bool Holds(uint target, uint verb) => false;
        public void Launched() { }
    }

    /// <summary>With the interface hidden the mouse flies the ship and moves the camera as with the interface shown, also where a button of it lies; a click takes no target.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMouseFliesAsAlways(bool modern) => In(new(ModernUi: modern), play =>
    {
        const SDL_EventType Down = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, Up = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
        var view = play.Session.MainView1354!;
        var space = ((EnbCockpitWindow)view.Interface1D0!).SpaceAC!;
        var camera = ((IEnbInterfaceClient)play.Session).Camera12A8;
        string Moves()
        {
            play.Turns(5);
            Thread.Sleep(100);
            string all = "";
            while (play.Server.Seen.TryTake(out var one)) if (one.Opcode == 0x14) all += one.Body[4] + " ";
            return all;
        }

        var button = play.PlaceWithTooltip();
        play.Hidden.Toggle();
        play.Point(button);
        Moves();
        play.Press(Down, true);
        Assert.True(space.Steers4A && EnbGadget.StickyRight == space);
        play.Point(new(5f, 5f));
        Assert.True(space.Thrusts49);
        play.Press(Down);
        Assert.True(space.Steers4A && space.Thrusts49); // both
        play.Press(Up);
        // The interface comes and goes while the button is held: it flies on until that is let go.
        play.Hidden.Toggle();
        play.Turns(3);
        Assert.True(space.Steers4A && space.Thrusts49);
        play.Hidden.Toggle();
        play.Turns(3);
        Assert.True(space.Steers4A && space.Thrusts49);
        Assert.Equal("0 ", Moves());
        play.Press(Up, true);
        Assert.False(space.Steers4A || space.Thrusts49 || EnbGadget.StickyRight is not null);
        Assert.Equal("4 ", Moves());

        // Ctrl turns the camera, Shift goes nearer or farther.
        foreach (var (place, sign, held) in new[] { (SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0u, SDL_Keymod.SDL_KMOD_LCTRL), (SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1u, SDL_Keymod.SDL_KMOD_LSHIFT) })
        {
            play.Point(new(0f, 0f));
            var before = (camera.Heading08, camera.Tilt10, camera.Distance0C);
            play.Key(place, sign, true, held);
            play.Point(new(40f, 60f));
            play.Point(new(80f, 90f));
            play.Point(new(90f, 100f));
            Assert.IsType<EnbCentreGadget>(EnbGadget.StickyLeft);
            var now = (camera.Heading08, camera.Tilt10, camera.Distance0C);
            Assert.Equal(sign == 0x400000E0u, before.Heading08 != now.Heading08 && before.Tilt10 != now.Tilt10);
            Assert.Equal(sign == 0x400000E1u, before.Distance0C != now.Distance0C);
            play.Wheel(new(70f, 70f));
            Assert.NotEqual(now.Distance0C, camera.Distance0C);
            play.Key(place, sign, false);
            play.Turns(3);
            play.Point(new(0f, 0f));
            Assert.Null(EnbGadget.StickyLeft);
        }

        // An object in the middle of the picture.
        play.Hidden.Toggle();
        play.Turns(20);
        var eye = view.GetCamera()!;
        eye.ValidateTransform();
        var look = eye.Transform;
        var seen = EnbClientGameObject.Create(play.Session, 11, 80);
        NextOwnWorld.Place(seen, new Vector3(look.M14 - look.M13 * 1500f, look.M24 - look.M23 * 1500f, look.M34 - look.M33 * 1500f));
        NextOwnWorld.Name(seen, "Sector Gate to Jupiter");
        play.Session.AddGameObject(seen);
        NextOwnWorld.Navigate(seen);
        var model = EnbW3DAssetManager.Instance!.CreateRenderObj("vb_loot")!;
        seen.SetRenderObj(model, 0, 1f);
        model.ReleaseRef();
        play.Turns(10);
        var radar = (EnbRadarSystem)view.Radar80!;
        var deeds = new Deeds();
        play.Session.OwnDeeds = deeds;
        play.Point(new(0f, 0f));
        Assert.Equal(seen, radar.UnderMouse);
        play.Hidden.Toggle();
        play.Point(new(0f, 0f));
        Assert.Null(radar.UnderMouse);
        play.Press(Down);
        play.Press(Up);
        Assert.Empty(deeds.Targets);
        play.Hidden.Toggle();
        play.Point(new(0f, 0f));
        play.Press(Down);
        play.Press(Up);
        Assert.Equal([80u], deeds.Targets);
    });

    private sealed class Window : IEnbOwnWindow
    {
        public int Drawn;
        public readonly List<int> Heard = [];
        public void Draw(EnbUiView view) => Drawn++;
        public bool Take(in EnbInputEvent e)
        {
            Heard.Add(e.Key);
            return false;
        }

        public bool HasMouse => false;
        public bool Replaces(nuint window) => false;
    }

    /// <summary>A window of Next's is not drawn and hears no button, but the keys. An object under the mouse has no sign there to be clicked on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingOfNextsIsThere() => In(null, play =>
    {
        var gate = EnbClientGameObject.Create(play.Session, 11, 80);
        NextOwnWorld.Place(gate, new Vector3(20000f, 1000f, 0f));
        NextOwnWorld.Name(gate, "Sector Gate to Jupiter");
        play.Session.AddGameObject(gate);
        NextOwnWorld.Navigate(gate);
        play.Turns(10);
        var radar = (EnbRadarSystem)play.Session.MainView1354!.Radar80!;
        var sign = (IEnbHoverMarker)EnbGutterData.FindOrCreate(gate, false)!;
        // Where the sign is; it goes with the camera, which may still move.
        var from = new Vector2(sign.ScreenX, sign.ScreenY);
        for (int i = 0; i < 40 && radar.UnderMouse != gate; i++) play.Point(new(sign.ScreenX, sign.ScreenY));
        for (float y = -230f; y < 235f && radar.UnderMouse != gate; y += 12f)
            for (float x = -310f; x < 315f && radar.UnderMouse != gate; x += 12f) play.Point(new(x, y));
        Assert.True(gate == radar.UnderMouse, $"{from}, now {sign.ScreenX} {sign.ScreenY}, target {play.Session.MainView1354.Radar80 is EnbRadarSystem { Target: not null }}, in a scene {EnbGutterData.FindOrCreate(gate, false)!.IconScene() is not null}, shown {radar.Count48}");

        var window = new Window();
        EnbOwnInterface.Open(window);
        play.Turns(3);
        Assert.True(window.Drawn >= 3);
        play.Hidden.Toggle();
        int drawn = window.Drawn;
        window.Heard.Clear();
        play.Turns(3);
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);
        Assert.True(window.Drawn == drawn && !window.Heard.Contains(1));
        Assert.Null(radar.UnderMouse);
        int effects = play.Session.Effects.Count;
        Hit();
        Assert.Equal(effects, play.Session.Effects.Count); // no number of the damage
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
        play.Hidden.Toggle();
        play.Turns(3);
        Assert.True(window.Drawn > drawn);
        effects = play.Session.Effects.Count;
        Hit();
        Assert.True(play.Session.Effects.Count > effects);
        Assert.Equal(gate, radar.UnderMouse);
        EnbOwnInterface.Close(window);

        void Hit() => EnbSClientChatLineTests.Packet(play.Session, 0x64, new EnbPacketTestFrame().Float(57f, 0f).Int(0, 0, (int)play.Session.PlayerObjectId, 80));
    });

    /// <summary>In a station too: the room and who stands in it is all that is seen, no name over anybody either. The mouse and the keys walk as always, nobody and nothing can be clicked on, and the key brings all of it back.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyTheRoomIsSeenInAStation(bool modern) => InAStation(modern, (play, view, room) =>
    {
        int parts = 0;
        int shown = play.Polygons();
        // A place that something of the interface has.
        Vector2? taken = null;
        for (float y = -220f; y < 230f && taken is null; y += 55f)
            for (float x = -300f; x < 310f && taken is null; x += 75f)
            {
                play.Point(new(x, y));
                if (EnbGadget.FrontGadget != room.FloorB8) taken = new(x, y);
            }

        Assert.NotNull(taken);
        play.AltZ();
        Assert.True(play.Hidden.IsHidden);
        var window = new Window();
        EnbOwnInterface.Open(window);
        play.Turns(3);
        Assert.Equal(0, window.Drawn);
        int hidden = play.Polygons();
        Assert.True(hidden < shown, $"{hidden} of {shown}");

        // Wherever the mouse is, the floor has it: no person, no door, no terminal and no window.
        for (float y = -220f; y < 230f; y += 55f)
            for (float x = -300f; x < 310f; x += 75f)
            {
                play.Point(new(x, y));
                Assert.Same(room.FloorB8, EnbGadget.FrontGadget);
                foreach (var gadget in room.People13C.Select(static p => p?.Gadget14).Concat(room.TerminalsF8).Concat(room.Doors118).Append(room.FindOther(77)!.Gadget14))
                    if (gadget is not null) { parts++; Assert.Equal(0u, gadget.Flags2C & 4); }
            }

        Assert.True(parts > 100);
        // A click does nothing; the right button and the keys walk.
        play.Point(new(5f, 5f));
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
        Assert.True(play.Hidden.IsHidden && room.SpeakerC4 < 0 && room.ChosenC0 < 0 && !view.HasPanel && room.Signs1F8 is not { Open7C: true });
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, true);
        Assert.True(room.Key21A);
        play.Press(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, true);
        Assert.False(room.Key21A);
        var person = room.PlayerCC!.Person04!;
        Assert.Equal(0, person.F2F8 & 0xF);
        play.Key(SDL_Scancode.SDL_SCANCODE_A, 'a', true);
        Assert.True(room.Key214 && (person.F2F8 & 0xF) == 1); // he goes ahead
        play.Key(SDL_Scancode.SDL_SCANCODE_A, 'a', false);
        Assert.True(!room.Key214 && play.Hidden.IsHidden);
        play.Turns(1);
        Assert.Equal(0, person.F2F8 & 0xF);

        play.AltZ();
        Assert.False(play.Hidden.IsHidden);
        play.Turns(3);
        Assert.True(window.Drawn >= 3);
        EnbOwnInterface.Close(window);
        play.Point(taken.Value);
        Assert.NotSame(room.FloorB8, EnbGadget.FrontGadget);
        play.AltZ();
        play.Escape();
        Assert.False(play.Hidden.IsHidden);
    });

    /// <summary>What begins in a station and is for the player brings it back, in both interfaces: a question, a trade, a talk and a terminal; what was open already does not. So do the way into a station and the way out.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatWaitsForThePlayerBringsItBack(bool modern) => InAStation(modern, (play, view, room) =>
    {
        void Hides()
        {
            play.Hidden.Toggle();
            play.Turns(3);
            Assert.True(play.Hidden.IsHidden);
        }

        void Comes(string what)
        {
            play.Turns(3);
            Assert.False(play.Hidden.IsHidden, what);
        }

        Hides();
        var question = (IEnbViewQuestion)view.Object34!;
        question.Ask("GROUP_INVITE\0"u8, "Somebody invites you.\0"u8, 0x140);
        Comes("a question");
        Hides(); // it is open, and stays
        question.Close();
        play.Turns(3);
        Assert.True(play.Hidden.IsHidden);

        view.Trade1A4!.Open();
        Comes("a trade");
        Hides();
        view.Trade1A4.Close();
        play.Turns(3);
        Assert.True(play.Hidden.IsHidden);

        view.OpenWindow(EnbStationView.Jobs, 0);
        Comes("a terminal");
        Hides();
        view.CloseWindow();
        play.Turns(3);
        Assert.True(play.Hidden.IsHidden);

        view.OpenWindow(EnbStationView.Talk, 502);
        view.Talk190!.Open();
        Comes("a talk");
        view.CloseWindow();
        play.Turns(3);

        // Out of the station, and into it.
        Hides();
        play.Session.CloseStation(false, play.Session.StationId1324, 0); // as the server answers
        Assert.False(play.Session.IsInAvatarPresentation);
        Comes("the way out");
        play.Turns(5);
        Hides();
        EnbStationTestWorld.Dock(play.Session);
        Comes("the way in");
    });

    /// <summary>A question and a trade bring it back in space as well.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuestionInSpaceBringsItBack(bool modern) => In(new(ModernUi: modern), play =>
    {
        play.Hidden.Toggle();
        play.Turns(3);
        Assert.True(play.Hidden.IsHidden);
        IEnbViewQuestion question = play.Session.ShownQuestion!;
        question.Ask("GROUP_INVITE\0"u8, "Somebody invites you.\0"u8, 0x140);
        play.Turns(3);
        Assert.False(play.Hidden.IsHidden);
        question.Close();
        play.Turns(3);
        play.Hidden.Toggle();
        play.Turns(3);
        Assert.True(play.Hidden.IsHidden);
        play.Session.ShownTrade!.Open();
        play.Turns(3);
        Assert.False(play.Hidden.IsHidden);
        play.Session.ShownTrade!.Close();
    });

    /// <summary>A window that opens brings it back, one that is open already does not; nor is it hidden while a sector is loaded.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowThatOpensBringsItBack() => In(null, play =>
    {
        play.Hidden.Toggle();
        play.Turns(5);
        Assert.True(play.Hidden.IsHidden);
        Assert.True(play.Windows.Open(EnbPlayerWindows.Map));
        play.Turns(2);
        Assert.False(play.Hidden.IsHidden);

        play.Hidden.Toggle();
        play.Turns(5);
        Assert.True(play.Hidden.IsHidden); // the map is open, and stays
        Assert.True(play.Windows.IsOpen(EnbPlayerWindows.Map));
        play.Windows.Close(EnbPlayerWindows.Map, true);
        play.Until(() => !play.Windows.IsAnyOpen, "the map closes");
        play.Turns(2);
        Assert.True(play.Hidden.IsHidden);

        ((EnbChatPanel)play.Session.ChatPanel!).SetNextOptionsPage(2);
        play.Turns(3);
        Assert.False(play.Hidden.IsHidden);

        play.Session.IsLoading = true;
        play.Hidden.Toggle();
        Assert.False(play.Hidden.IsHidden);
        play.Session.IsLoading = false;
    });

    /// <summary>The key of each window brings it back, in both interfaces, when nothing is open and when the map is.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheKeyOfEachWindowBringsItBack(bool modern) => In(new(ModernUi: modern), play =>
    {
        const int equipment = 7, cargo = 8, character = 0xA, missions = 0xB, map = 0xC, galaxy = 0xD;
        var desk = play.Things.Desk;
        bool Open() => play.Windows.IsAnyOpen || desk.HasPage(false) || desk.HasPage(true);
        foreach (var (first, key) in new[] { (0, equipment), (0, cargo), (0, character), (0, missions), (0, map), (0, galaxy), (map, equipment), (map, cargo), (map, character), (map, missions) })
        {
            string what = $"{first} {key}";
            Assert.False(Open(), what);
            if (first != 0)
            {
                Assert.True(play.Windows.OnAction(first));
                play.Until(() => play.Windows.Waiting is null && Open(), what + ": the map");
                play.Turns(3);
            }

            play.Hidden.Toggle();
            play.Turns(5);
            Assert.True(play.Hidden.IsHidden, what);
            Assert.True(play.Windows.OnAction(key));
            play.Turns(2);
            Assert.False(play.Hidden.IsHidden, what);
            play.Until(() => play.Windows.Waiting is null, what + ": the bridge");
            play.Turns(2);
            Assert.True(Open(), what);
            for (int i = 0; i < 4 && Open(); i++)
            {
                // As the player closes them: the same key again, then that of what is left.
                play.Windows.OnAction(i == 0 ? key : play.Windows.IsOpen(EnbPlayerWindows.Map) || desk.HasPage(true) ? map : cargo);
                play.Until(() => play.Windows.Waiting is null, what + ": closed");
                play.Turns(3);
            }
        }
    });

    /// <summary>With the option the client's own tooltips stand in their area, right over the lower part, and without it at the mouse.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTooltipsStandInOnePlace(bool inOnePlace) => In(new(FixedTooltips: inOnePlace), play =>
    {
        var button = play.PlaceWithTooltip();
        play.Point(button);
        play.Until(() => play.Tooltip.IsShown, "the tooltip");
        play.Turns(2);
        play.Tooltip.Window14.GetBox30(out var box);
        var screen = play.Things.Desk.Size;
        Assert.Equal(inOnePlace, play.Things.Desk.TooltipArea is not null);
        if (inOnePlace)
        {
            float right = (float)((screen.Width - 16) / screen.Width * 640 - 320), lower = (float)(240 - .7 * 480);
            Assert.True(Math.Abs(box.Center.X + box.Extent.X - right) < 1.5f && Math.Abs(box.Center.Y - box.Extent.Y - lower) < 1.5f, $"{box.Center} {box.Extent}, {right} {lower}");
        }
        else Assert.True(Math.Abs(box.Center.X - box.Extent.X - button.X) < 6f && Math.Abs(box.Center.Y - box.Extent.Y - button.Y) < 6f, $"{box.Center} {box.Extent}, {button}");
    });

    /// <summary>It makes nothing while it is hidden.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => In(null, play =>
    {
        play.Hidden.Toggle();
        play.Turns(5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) play.Hidden.Step(false);
        for (int i = 0; i < 100; i++) play.Hidden.Step(true);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(play.Hidden.IsHidden);
    });
}
