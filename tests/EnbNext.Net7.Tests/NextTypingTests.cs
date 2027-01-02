using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using SDL;
using Xunit.Abstractions;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What the player types in the Modern UI, from the window's events through the whole client as the program makes it (the tests of the windows themselves put their keys in behind the place where they were lost).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextTypingTests(ITestOutputHelper output) : IDisposable
{
    private const System.Reflection.BindingFlags Static = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-typing-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>The mouse and the keys of a player, as events of the window through the program; for the tests of every window that takes keys.</summary>
    internal sealed class Hands(Whole client)
    {
        public void Turns(int count)
        {
            for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
        }

        /// <summary>The client has taken all events, and has made two pictures since: it hears one event with each picture, and not every turn has one.</summary>
        public void Heard()
        {
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the keys");
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented >= shown + 2, "two pictures");
        }

        public void UntilHeard(Func<bool> done, string what) => client.Until(done, what);

        /// <summary>The left button in the middle of a place of one of Next's windows.</summary>
        public void Click(EnbOwnWindow window, EnbOwnWindow.Hit place)
        {
            Move(window.Desk, place.Bounds.Center);
            Button(true);
            Button(false);
        }

        /// <summary>The mouse goes to that place of the screen, in the units of Next's windows.</summary>
        public void Move(EnbOwnDesk desk, EnbUiPoint at)
        {
            (client.Surface.X, client.Surface.Y) = ((float)(at.X / desk.Size.Width * client.Surface.PixelWidth), (float)(at.Y / desk.Size.Height * client.Surface.PixelHeight));
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        /// <summary>The mouse goes to that part of the screen, each way from 0 to 1.</summary>
        public void Move(float x, float y)
        {
            (client.Surface.X, client.Surface.Y) = (x * client.Surface.PixelWidth, y * client.Surface.PixelHeight);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        /// <summary>A button of the client's own windows, where the client itself finds it under the mouse.</summary>
        public void Click(EnbGadget gadget, string what, float across = .5f)
        {
            MoveTo(gadget, what, across);
            Button(true);
            Button(false);
        }

        /// <summary>The middle of the places of the screen at which the client finds this button, or so far from the left to the right of them.</summary>
        public void MoveTo(EnbGadget gadget, string what, float across = .5f)
        {
            // A window that opens moves its buttons: until this one stands still.
            var last = (-1f, -1f);
            for (int i = 0; i < 100; i++)
            {
                Heard();
                var at = (from y in Enumerable.Range(1, 199) from x in Enumerable.Range(1, 199) select (X: x / 200f, Y: y / 200f)).Where(p => gadget.HitTest(p.X, p.Y)).ToArray();
                if (at.Length == 0) continue;
                var (left, right, top, bottom) = (at.Min(static p => p.X), at.Max(static p => p.X), at.Min(static p => p.Y), at.Max(static p => p.Y));
                var middle = at.MinBy(p => Math.Abs(p.X - left - (right - left) * across) + Math.Abs(p.Y - (top + bottom) / 2));
                if (middle == last) return;
                last = middle;
                Move(middle.X, middle.Y);
            }

            Assert.Fail(what + (last.Item1 < 0 ? " is nowhere on the screen" : " does not stand still"));
        }

        /// <summary>Pressed, and the mouse leaves it before the button is let go. A button of the client's windows holds the mouse until then, and it counts wherever that is (0066B910).</summary>
        public void PressAndLeave(EnbGadget gadget, string what)
        {
            MoveTo(gadget, what);
            Button(true);
            Move(.004f, .004f);
            Button(false);
        }

        /// <summary>A button of the mouse goes down or up where it is; 1 the left one, 3 the right one.</summary>
        public void Button(bool down, byte button = 1)
        {
            SDL_Event e = default;
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
            (e.button.button, e.button.x, e.button.y) = (button, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        private SDL_Keymod _with;

        /// <summary>What is pressed meanwhile is pressed with the left Alt.</summary>
        public void WithAlt(Action pressed)
        {
            client.Surface.Modifiers = _with = SDL_Keymod.SDL_KMOD_LALT;
            Key(SDL_Scancode.SDL_SCANCODE_LALT, 0x400000E2, true);
            Heard();
            pressed();
            client.Surface.Modifiers = _with = default;
            Key(SDL_Scancode.SDL_SCANCODE_LALT, 0x400000E2, false);
            Heard();
        }

        /// <summary>Ctrl+V, with this copied in another program.</summary>
        public void Paste(string text)
        {
            EnbClipboard.Host = new EnbHostFrontTests.Copied { Text = text };
            _with = SDL_Keymod.SDL_KMOD_LCTRL;
            Key(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, true);
            Press(SDL_Scancode.SDL_SCANCODE_V, 'v');
            _with = default;
            Key(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, false);
            Heard();
            EnbClipboard.Host = null;
        }

        /// <summary>A key that is held: it comes again so many times.</summary>
        public void Hold(SDL_Scancode place, uint sign, int again)
        {
            Key(place, sign, true);
            for (int i = 0; i < again; i++)
            {
                Heard();
                Key(place, sign, true, true);
            }

            Heard();
            Key(place, sign, false);
            Heard();
        }

        private void Key(SDL_Scancode place, uint sign, bool down, bool again = false)
        {
            SDL_Event e = default;
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            (e.key.scancode, e.key.key, e.key.down, e.key.mod, e.key.repeat) = (place, (SDL_Keycode)sign, down, _with, again);
            client.Surface.Events.Enqueue(e);
        }

        /// <summary>Shift, Ctrl or Alt goes down or up; what comes meanwhile is pressed and let go with it.</summary>
        public void With(SDL_Scancode place, uint sign, SDL_Keymod held, bool down)
        {
            client.Surface.Modifiers = _with = down ? held : default;
            Key(place, sign, down);
            Heard();
        }

        public void Down(SDL_Scancode place, uint sign, bool again = false)
        {
            Key(place, sign, true, again);
            Heard();
        }

        public void Up(SDL_Scancode place, uint sign)
        {
            Key(place, sign, false);
            Heard();
        }

        /// <summary>A key as Windows sends it: down, the letter it types, up.</summary>
        public void Press(SDL_Scancode place, uint sign, char letter = '\0', Action? held = null)
        {
            Key(place, sign, true);
            byte* text = stackalloc byte[2];
            if (letter != 0)
            {
                text[0] = (byte)letter;
                SDL_Event e = default;
                e.type = (uint)SDL_EventType.SDL_EVENT_TEXT_INPUT;
                e.text.text = text;
                client.Surface.Events.Enqueue(e);
            }

            Heard();
            held?.Invoke();
            Key(place, sign, false);
            Heard();
        }

        public static SDL_Scancode PlaceOf(char letter) => (SDL_Scancode)((int)SDL_Scancode.SDL_SCANCODE_A + letter - 'a');
        public void Enter() => Press(SDL_Scancode.SDL_SCANCODE_RETURN, 13);
        public void Escape() => Press(SDL_Scancode.SDL_SCANCODE_ESCAPE, 27);
        public void Slash() => Press(SDL_Scancode.SDL_SCANCODE_SLASH, '/', '/');
        public void Type(string text, Action? held = null)
        {
            foreach (char c in text)
                if (c == ' ') Press(SDL_Scancode.SDL_SCANCODE_SPACE, ' ', ' ', held);
                else Press(PlaceOf(c), c, c, held);
        }
    }

    /// <summary>He is in the game, in space or in a station, with a ship that can fly.</summary>
    internal static EnbSClient Enters(Whole client, bool station)
    {
        client.Login();
        var session = client.Enter();
        // The server of the tests tells of no sector: it is there, with his ship.
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        NextOwnWorld.Set(&((EnbShipAuxData*)session.GetPlayerObject()!.AuxDataTree)->MaxSpeed, 2f); // without it no key flies it
        if (station) session.OpenStation(false, 0x1234);
        else session.SetMode(0);
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        Assert.Equal(station, session.IsInAvatarPresentation);
        return session;
    }

    private static string TextOf(EnbInputGadget line)
    {
        byte* text = stackalloc byte[0x100];
        line.GetText(text, 0x100, null, null, null, false);
        return Encoding.Latin1.GetString(EnbGadget.TextOf(text));
    }

    /// <summary>A window that fails while its line is typed in is shut, though its page may come again: nobody types any more, and the keys of the ship come once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowThatFailsLeavesTheKeys() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        Enters(client, false);
        var hands = new Hands(client);
        var desk = client.Own.Things!.Desk;
        hands.Press(Hands.PlaceOf('o'), 'o', 'o');
        var window = Open().OfType<EnbOwnInventory>().Single();
        hands.Click(window, window.Hits.First(static h => h.Part == EnbOwnWindow.Line));
        Assert.Equal(1, EnbInputHandlers.KeyRepeatCount);
        // As it is drawn, once: no window hears a key behind it.
        int failed = 0;
        var usual = window.ToSell;
        window.ToSell = () =>
        {
            failed++;
            window.ToSell = usual;
            throw new InvalidOperationException("made up");
        };
        hands.Heard();
        Assert.Equal(1, failed);
        Assert.Null(desk.Typing);
        Assert.Equal(0, EnbInputHandlers.KeyRepeatCount);
    });

    // All of Next's windows that the player has opened, and the chat; not what always stands on the screen, and no tooltip.
    private static EnbOwnWindow[] Open()
        => [.. ((System.Collections.IEnumerable)typeof(EnbOwnInterface).GetField("s_open", Static)!.GetValue(null)!).Cast<object>().Select(static e => e.GetType().GetField("Window")!.GetValue(e)).OfType<EnbOwnWindow>().Where(static w => w is not (EnbOwnTooltip or EnbOwnHud))];

    private static string Windows() => string.Join(' ', Open().Select(static w => w.Name));

    /// <summary>Enter begins the line and sends it, once; "/" begins it with the slash; Escape leaves it and closes nothing else; what is typed is no key of the ship and opens no window. With other windows of Next's open and closed.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePlayerTypesInTheChat(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var line = ((EnbChatPanel)session.ChatPanel!).Input140!;
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        var still = cockpit.Way144;
        // Which letters do something when nobody types, so that it means something that they do nothing then.
        string flies = "", opens = "", begins = "";
        for (char c = 'a'; c <= 'z'; c++)
        {
            string before = Windows();
            bool moved = false;
            hands.Press(Hands.PlaceOf(c), c, c, () => moved = cockpit.Way144 != still);
            if (moved) flies += c;
            if (Windows() != before) opens += c;
            cockpit.OnAction(EnbCockpitWindow.Stop);
            Assert.Equal(still, cockpit.Way144);
            if (!line.Active3C) continue;
            begins += c; // an answer to who wrote last, and the like
            hands.Escape();
            Assert.False(line.Active3C, "Escape leaves what began with " + c);
        }

        output.WriteLine($"{(station ? "station" : "space")}: flies {flies}, opens {opens}, begins {begins}; {Windows()}");
        Assert.True((flies.Length > 0 || station) && opens.Length > 0, $"flies {flies}, opens {opens}");
        byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);
        int Sent(string text) => server.Seen.Count(d => d.Body.AsSpan().IndexOf(Bytes(text)) >= 0);
        foreach (string word in new[] { "alone", "beside" })
        {
            foreach (var window in Open()) if (window is not EnbOwnChatWindow) window.Close();
            hands.Heard();
            if (word == "beside")
            {
                hands.Press(Hands.PlaceOf('o'), 'o', 'o');
                hands.Press(Hands.PlaceOf('g'), 'g', 'g');
            }

            string there = Windows();
            output.WriteLine(word + ": " + there);
            Assert.Equal(word == "beside" ? "Chat Inventory Galaxy" : "Chat", there);
            hands.Enter();
            Assert.True(line.Active3C, "Enter begins it, " + word);
            Assert.Equal("", TextOf(line));
            string said = "what " + word + " abcdefghijklmnopqrstuvwxyz";
            var way = cockpit.Way144;
            hands.Type(said, () => Assert.Equal(way, cockpit.Way144));
            Assert.Equal((said, there), (TextOf(line), Windows()));
            hands.Enter();
            Assert.Equal((false, "", there), (line.Active3C, TextOf(line), Windows()));
            // In a station his person says it, and in this one there is none; what he tells one player goes to the server from there too.
            if (!station) hands.UntilHeard(() => Sent(said) > 0, "the server hears it");

            hands.Slash();
            Assert.Equal((true, "/"), (line.Active3C, TextOf(line)));
            string told = "chat tell somebody " + word + " xyz";
            hands.Type(told);
            Assert.Equal(("/" + told, there), (TextOf(line), Windows()));
            hands.Enter();
            Assert.Equal((false, "", there), (line.Active3C, TextOf(line), Windows()));
            hands.UntilHeard(() => Sent(word + " xyz") > 0, "the server hears what is told");
            hands.Turns(100);
            Assert.Equal((station ? 0 : 1, 1), (Sent(said), Sent(word + " xyz")));

            hands.Slash();
            hands.Type("fps");
            hands.Escape();
            Assert.Equal((false, "", there), (line.Active3C, TextOf(line), Windows()));
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>In a station the letters that walk are letters in the line of the chat and in a search, and walk again behind it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLettersThatWalkAreTyped(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, StationFreeMovement: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, true);
        var hands = new Hands(client);
        var person = OnTheDeck(client, session, hands).PlayerCC!.Person04!;
        int walks = 0;
        void Count() => walks += (person.F2F8 & 0xF) != 0 ? 1 : 0;
        void Walks()
        {
            walks = 0;
            foreach (char c in "wasd") hands.Press(Hands.PlaceOf(c), c, c, Count);
            Assert.Equal(4, walks);
            walks = 0;
        }

        Walks();
        var line = ((EnbChatPanel)session.ChatPanel!).Input140!;
        hands.Enter();
        Assert.True(line.Active3C);
        hands.Type("wasd swad", Count);
        Assert.Equal(("wasd swad", 0), (TextOf(line), walks));
        hands.Escape();
        Assert.False(line.Active3C);
        Walks();
        if (!modern) return;
        hands.Press(Hands.PlaceOf('o'), 'o', 'o');
        var window = Open().OfType<EnbOwnInventory>().Single();
        // He holds one while he clicks into the line, and lets it go there.
        hands.Press(Hands.PlaceOf('w'), 'w', 'w', () => hands.Click(window, window.Hits.First(static h => h.Part == EnbOwnWindow.Line)));
        Assert.NotNull(client.Own.Things!.Desk.Typing);
        hands.Turns(2);
        Assert.Equal(0, person.F2F8 & 0xF);
        hands.Type("wasd", Count);
        Assert.Equal(0, walks);
        hands.Escape();
        Assert.Null(client.Own.Things.Desk.Typing);
        Walks();
    });

    // The room he stands in, on the main deck.
    private static EnbStationRoom OnTheDeck(Whole client, EnbSClient session, Hands hands)
    {
        EnbSClientSequenceTests.Meet(session, (int)session.PlayerObjectId, "Jenna", "Vale");
        EnbStationRoomTests.TellAll(session, 0, [], [], []);
        hands.Turns(5);
        var view = (EnbStationView)session.CockpitView135C!;
        view.ChangeRoom(1);
        hands.Turns(5);
        var room = (EnbStationRoom)view.Shown60!;
        (room.Byte1FC, room.Byte1FD) = (false, false);
        client.Until(() => room.PlayerCC?.Person04 is { Way318.Count: 0 }, "he is in the room");
        return room;
    }

    // What the keys do now: the ship, or the person in the room.
    private static Func<string> Movement(EnbSClient session, EnbStationRoom? room)
    {
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        var still = cockpit.Way144;
        return () => room is null
            ? $"{(cockpit.Way144 == still ? "" : "flies ")}{(cockpit.Turn134 == 0 ? "" : "turns ")}{(cockpit.Tilt138 == 0 ? "" : "tilts")}"
            : $"{((room.PlayerCC!.Person04!.F2F8 & 0xF) == 0 ? "" : "walks ")}{(room.Key214 || room.Key215 || room.Key216 || room.Key217 || room.Key218 || room.Key219 ? "holds" : "")}";
    }

    private static readonly (SDL_Scancode Place, uint Sign)[] s_moving = [(SDL_Scancode.SDL_SCANCODE_A, 'a'), (SDL_Scancode.SDL_SCANCODE_Z, 'z'), (SDL_Scancode.SDL_SCANCODE_LEFT, 0x40000050), (SDL_Scancode.SDL_SCANCODE_RIGHT, 0x4000004F), (SDL_Scancode.SDL_SCANCODE_UP, 0x40000052), (SDL_Scancode.SDL_SCANCODE_DOWN, 0x40000051)];
    private static readonly (SDL_Scancode Place, uint Sign)[] s_letters = [(SDL_Scancode.SDL_SCANCODE_W, 'w'), (SDL_Scancode.SDL_SCANCODE_S, 's'), (SDL_Scancode.SDL_SCANCODE_D, 'd')];
    private static readonly (SDL_Scancode Place, uint Sign, SDL_Keymod Held)[] s_beside = [(SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, SDL_Keymod.SDL_KMOD_LSHIFT), (SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, SDL_Keymod.SDL_KMOD_LCTRL), (SDL_Scancode.SDL_SCANCODE_LALT, 0x400000E2, SDL_Keymod.SDL_KMOD_LALT)];

    /// <summary>A key that walks or flies is let go while Shift, Ctrl or Alt is held that came after it: he stands then, and the ship does. With that one first the key means something else, or nothing, and moves nothing and stops nothing, in whatever order the two are let go.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false, false), InlineData(false, true, false)]
    [InlineData(true, false, false), InlineData(true, true, false), InlineData(true, false, true), InlineData(true, true, true)]
    public void AKeyIsLetGoBesideAnother(bool station, bool modern, bool free) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, StationFreeMovement: free), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var moves = Movement(session, station ? OnTheDeck(client, session, hands) : null);
        List<string> wrong = [];
        foreach (var (place, sign) in free ? [.. s_moving, .. s_letters] : s_moving)
            foreach (var (beside, its, held) in s_beside)
            {
                string what = $"{place}, then {beside}: ";
                hands.Down(place, sign);
                Assert.NotEqual("", moves());
                hands.With(beside, its, held, true);
                Assert.NotEqual("", moves());
                hands.Up(place, sign);
                hands.Turns(2);
                if (moves() is { Length: > 0 } goes) wrong.Add(what + goes);
                hands.With(beside, its, held, false);
                hands.Press(place, sign);
                hands.Turns(2);
                Assert.Equal(what, what + moves());

                // The other way round.
                foreach (bool first in new[] { false, true })
                {
                    hands.With(beside, its, held, true);
                    hands.Down(place, sign);
                    Assert.Equal(what + "the other way", what + "the other way" + moves());
                    if (first) hands.With(beside, its, held, false);
                    hands.Up(place, sign);
                    if (!first) hands.With(beside, its, held, false);
                    hands.Turns(2);
                    Assert.Equal(what + "the other way", what + "the other way" + moves());
                }
            }

        Assert.Empty(wrong);
        if (!station)
        {
            // What flies by itself flies on.
            var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
            foreach (bool first in new[] { true, false })
            {
                cockpit.OnAction(EnbCockpitWindow.LockForward);
                Assert.NotEqual("", moves());
                var (beside, its, held) = s_beside[0];
                hands.With(beside, its, held, true);
                hands.Down(SDL_Scancode.SDL_SCANCODE_A, 'a');
                if (first) hands.With(beside, its, held, false);
                hands.Up(SDL_Scancode.SDL_SCANCODE_A, 'a');
                if (!first) hands.With(beside, its, held, false);
                hands.Turns(2);
                Assert.Equal("flies ", moves());
                cockpit.OnAction(EnbCockpitWindow.Stop);
            }
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>A key that walks or flies is held, and let go only when somebody types in a line: he stands then, and the ship does; the line of the chat, one of the client's windows and a search of Next's, for each key, also one that came again and again in the line. What is typed there moves nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false, false), InlineData(false, true, false)]
    [InlineData(true, false, false), InlineData(true, true, false), InlineData(true, false, true), InlineData(true, true, true)]
    public void AKeyIsLetGoInALine(bool station, bool modern, bool free) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, StationFreeMovement: free), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var panel = (EnbChatPanel)session.ChatPanel!;
        var Moves = Movement(session, station ? OnTheDeck(client, session, hands) : null);
        (SDL_Scancode Place, uint Sign)[] keys = free ? [.. s_moving, .. s_letters] : s_moving;
        EnbTextEditorGadget Log() => ((EnbCaptainsLogWindow)panel.PageF8!).TextBC!;
        (string Name, Action Begins, Action Ends)[] lines =
        [
            ("the chat", () => panel.Input140!.SetActive(true), () => panel.Input140!.SetActive(false)),
            ("the log", () =>
            {
                if (modern) hands.Click(Open().OfType<EnbOwnLog>().Single(), Open().OfType<EnbOwnLog>().Single().Hits.First(static h => h.Part == EnbOwnLog.Writing));
                else hands.Click(Log(), "the log");
                Assert.True(Log().IsActive);
            }, () =>
            {
                // A press beside it ends it.
                hands.Move(.01f, .6f);
                hands.Button(true);
                hands.Button(false);
                Assert.False(Log().IsActive);
            }),
            .. modern ? [("a search", () =>
            {
                var window = Open().OfType<EnbOwnInventory>().Single();
                hands.Click(window, window.Hits.First(static h => h.Part == EnbOwnWindow.Line));
            }, hands.Escape)] : Array.Empty<(string, Action, Action)>(),
        ];
        List<string> wrong = [];
        foreach (var (name, begins, ends) in lines)
        {
            if (name == "the log") panel.Choose("Captain's Log"u8);
            if (name == "a search") hands.Press(Hands.PlaceOf('o'), 'o', 'o');
            hands.Turns(5);
            if (name == "the log" && Log().IsActive) hands.Escape(); // he writes in it at once
            foreach (var (place, sign) in keys)
                foreach (bool again in new[] { false, true })
                {
                    string what = $"{name}, {place}{(again ? " again and again" : "")}: ";
                    Assert.Equal(what, what + Moves());
                    hands.Down(place, sign);
                    Assert.NotEqual(what, what + Moves());
                    begins();
                    hands.Heard();
                    if (again) hands.Down(place, sign, true);
                    hands.Up(place, sign);
                    hands.Turns(2);
                    if (Moves() is { Length: > 0 } moves) wrong.Add(what + moves);
                    // A letter there is a letter.
                    hands.Press(Hands.PlaceOf('a'), 'a', 'a', () => { if (wrong.Count == 0) Assert.Equal(what, what + Moves()); });
                    ends();
                    hands.Heard();
                    // From here on as if nothing had been.
                    hands.Press(place, sign);
                    hands.Turns(2);
                }
        }

        Assert.Empty(wrong);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Each line of Next's windows is clicked, typed in and pasted into: the letters come into it, the ship and the other windows hear nothing of them, and Escape leaves it. The lines are Next's own (the searches) or the client's behind the window (the names, the log).</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachLineOfNextsWindowsIsTypedIn(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var desk = client.Own.Things!.Desk;
        var panel = (EnbChatPanel)session.ChatPanel!;
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        List<string> typed = [];

        string? Text()
        {
            if (desk.Typing is { } own) return own.Text;
            if (EnbInputGadget.ActiveUI is { } theirs) return TextOf(theirs);
            if (panel.PageF8 is EnbCaptainsLogWindow { TextBC.IsActive: true } log)
            {
                log.TextBC.GetText(out var text);
                string whole = text.ToString();
                text.Destruct();
                return whole;
            }

            return null;
        }

        void Lines(string opener, Action opens)
        {
            foreach (var window in Open()) if (window is not EnbOwnChatWindow) window.Close();
            hands.Heard();
            opens();
            hands.Heard();
            foreach (var window in Open())
                foreach (var place in window.Hits.Where(h => h.Part == EnbOwnWindow.Line || window is EnbOwnFriends && h.Part == EnbOwnFriends.Field || window is EnbOwnGuild && h.Part == EnbOwnGuild.Field || window is EnbOwnChatDialog && h.Part == EnbOwnChatDialog.Field || window is EnbOwnLog && h.Part == EnbOwnLog.Writing).ToArray())
                {
                    string what = $"{opener}: {window.Name} {place.Part}/{place.Index}", there = Windows();
                    if (window is EnbOwnChatWindow) continue; // ThePlayerTypesInTheChat
                    hands.Click(window, place);
                    Assert.True(Text() is not null, what + " is not typed in");
                    string before = Text()!;
                    var way = cockpit.Way144;
                    hands.Type("mogus", () => Assert.Equal(way, cockpit.Way144));
                    Assert.Equal((what, before + "mogus", there), (what, Text()!.ToLowerInvariant(), Windows())); // a name begins with a capital there
                    hands.Paste("xy\r\n");
                    Assert.Equal((what, before + "mogusxy" + (window is EnbOwnLog ? "\n" : ""), there, way), (what, Text()!.ToLowerInvariant(), Windows(), cockpit.Way144));
                    hands.Hold(SDL_Scancode.SDL_SCANCODE_BACKSPACE, 8, 2);
                    Assert.Equal((what, before + (window is EnbOwnLog ? "mogus" : "mogu")), (what, Text()!.ToLowerInvariant()));
                    typed.Add(window.Name);
                    hands.Escape();
                    Assert.True(Text() is null, what + " is not left");
                    Assert.Equal((what, 0), (what, EnbInputHandlers.KeyRepeatCount)); // the keys of the ship come once
                    break; // the window is another one now
                }
        }

        Lines("the hold", () => hands.Press(Hands.PlaceOf('o'), 'o', 'o'));
        Lines("the galaxy", () => hands.Press(Hands.PlaceOf('g'), 'g', 'g'));
        if (!station) Lines("the sector", () => hands.Press(Hands.PlaceOf('m'), 'm', 'm'));
        Lines("what is near", () => client.Own.Things!.Modern!.Chat.Local.Toggle());
        Lines("the commands", () => panel.Choose("Commands"u8));
        Lines("the friends", () =>
        {
            panel.Choose("Friends List"u8);
            hands.Heard();
            ((EnbFriendsWindow)panel.PageF8!).OnAction(EnbFriendsWindow.Add);
        });
        Lines("who is ignored", () =>
        {
            panel.Choose("Ignore List"u8);
            hands.Heard();
            panel.PageF8!.OnAction(2);
        });
        Lines("the log", () => panel.Choose("Captain's Log"u8));
        if (station) Lines("the jobs", () => ((EnbStationView)session.ActiveView1350!).OpenWindow(EnbStationView.Jobs, 0));
        string all = string.Join(' ', typed.Order(StringComparer.Ordinal));
        output.WriteLine(all);
        Assert.Equal("ChatDialog Commands Friends Galaxy Inventory " + (station ? "LocalStation Log Terminal" : "Local Log Map"), all);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
