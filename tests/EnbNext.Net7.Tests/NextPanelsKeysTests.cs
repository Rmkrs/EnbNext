using System.Numerics;
using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of items, of the trade and of the questions that take keys, from the events of the window as Windows sends them through the whole client as the program makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class NextPanelsKeysTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-panels-keys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class Hands(Whole client)
    {
        /// <summary>The client has taken all events, and has made two pictures since: it hears one event with each picture, and not every turn has one.</summary>
        public void Heard()
        {
            client.Until(() =>
            {
                EachPicture?.Invoke();
                return client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _);
            }, "the keys");
            int shown = client.Surface.Presented;
            client.Until(() =>
            {
                EachPicture?.Invoke();
                return client.Surface.Presented >= shown + 2;
            }, "two pictures");
        }

        /// <summary>Asked behind every picture.</summary>
        public Action? EachPicture;

        /// <summary>The mouse goes there, a part of the screen from 0 to 1.</summary>
        public void Move(Vector2 to)
        {
            (client.Surface.X, client.Surface.Y) = (to.X * client.Surface.PixelWidth, to.Y * client.Surface.PixelHeight);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        /// <summary>The left button, or the right one, where the mouse is.</summary>
        public void Button(bool down, bool right = false)
        {
            SDL_Event e = default;
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
            (e.button.button, e.button.x, e.button.y) = ((byte)(right ? 3 : 1), client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        /// <summary>Where that is on the screen, from 0 to 1.</summary>
        public static Vector2 PlaceOf(EnbOwnWindow window, int part, int index)
        {
            var (screen, at) = (window.Desk.Size, window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center);
            return new((float)(at.X / screen.Width), (float)(at.Y / screen.Height));
        }

        public void Click(EnbOwnWindow window, int part, int index)
        {
            Move(PlaceOf(window, part, index));
            Button(true);
            Button(false);
        }

        /// <summary>The right button where the mouse goes, with Shift held.</summary>
        public void ShiftRightClick(Vector2 at)
        {
            Move(at);
            client.Surface.Modifiers = SDL_Keymod.SDL_KMOD_LSHIFT;
            Button(true, true);
            Button(false, true);
            client.Surface.Modifiers = 0;
        }

        /// <summary>From the one place to the other with the left button held.</summary>
        public void Drag(Vector2 from, Vector2 to)
        {
            Move(from);
            Button(true);
            Move(from + new Vector2(.01f, .01f));
            Move((from + to) / 2);
            Move(to);
            Button(false);
        }

        private void Key(SDL_Scancode place, uint sign, bool down, SDL_Keymod held = 0)
        {
            SDL_Event e = default;
            e.key.mod = held;
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            (e.key.scancode, e.key.key, e.key.down) = (place, (SDL_Keycode)sign, down);
            client.Surface.Events.Enqueue(e);
        }

        public void Press(SDL_Scancode place, uint sign, char letter = '\0')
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
            Key(place, sign, false);
            Heard();
        }

        /// <summary>A letter with Alt held: Windows tells no letter for it.</summary>
        public void Alt(char letter)
        {
            var place = SDL_Scancode.SDL_SCANCODE_A + (char.ToLowerInvariant(letter) - 'a');
            const uint Left = 0x400000E2;
            Key(SDL_Scancode.SDL_SCANCODE_LALT, Left, true, SDL_Keymod.SDL_KMOD_LALT);
            Key(place, char.ToLowerInvariant(letter), true, SDL_Keymod.SDL_KMOD_LALT);
            Heard();
            Key(place, char.ToLowerInvariant(letter), false, SDL_Keymod.SDL_KMOD_LALT);
            Key(SDL_Scancode.SDL_SCANCODE_LALT, Left, false);
            Heard();
        }

        /// <summary>A letter with Shift held.</summary>
        public void Shift(char letter)
        {
            var place = SDL_Scancode.SDL_SCANCODE_A + (letter - 'a');
            const uint Left = 0x400000E1;
            Key(SDL_Scancode.SDL_SCANCODE_LSHIFT, Left, true, SDL_Keymod.SDL_KMOD_LSHIFT);
            Key(place, letter, true, SDL_Keymod.SDL_KMOD_LSHIFT);
            byte* text = stackalloc byte[2];
            text[0] = (byte)char.ToUpperInvariant(letter);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_TEXT_INPUT;
            e.text.text = text;
            client.Surface.Events.Enqueue(e);
            Heard();
            Key(place, letter, false, SDL_Keymod.SDL_KMOD_LSHIFT);
            Key(SDL_Scancode.SDL_SCANCODE_LSHIFT, Left, false);
            Heard();
        }

        public void Enter() => Press(SDL_Scancode.SDL_SCANCODE_RETURN, 13);
        public void Escape() => Press(SDL_Scancode.SDL_SCANCODE_ESCAPE, 27);
        public void Type(string text)
        {
            foreach (char c in text) Press(c == '0' ? SDL_Scancode.SDL_SCANCODE_0 : c is > '0' and <= '9' ? SDL_Scancode.SDL_SCANCODE_1 + (c - '1') : SDL_Scancode.SDL_SCANCODE_A + (c - 'a'), c, c);
        }
    }

    private static EnbSClient Enters(Whole client, bool station)
    {
        client.Login();
        var session = client.Enter();
        // The server of the tests tells of no sector: it is there, with his ship.
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        if (station) session.OpenStation(false, 0x1234);
        else session.SetMode(0);
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        return session;
    }

    /// <summary>The small menus, in both interfaces: Escape closes them and brings no menu of the options, the next Escape does; a click beside them closes them. The menu over another player is the room's; here it stands alone, and what it is told is what Cancel tells it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ASmallMenuGoesWithEscapeAndWithAClickBesideIt(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, false);
        var hands = new Hands(client);
        var chat = (EnbChatPanel)session.ChatPanel!;
        fixed (byte* name = "Dax\0"u8) chat.HeardFrom(name);
        var person = new EnbStationPlayerMenu(session);
        person.SetView(session.MainView1354, false);
        (string What, Action Open, Func<bool> Gone)[] menus =
        [
            ("answer", () => chat.OpenReplyMenu(true), () => !chat.Reply1E8!.Open7C),
            ("person", () => { person.Fill(); person.Open(); }, () =>
            {
                if (person.TakeChosen() != EnbStationPlayerMenu.Cancel) return false;
                person.Close();
                return true;
            }),
        ];
        foreach (var (what, open, gone) in menus)
        {
            hands.Move(new(.5f, .5f));
            open();
            hands.Heard();
            Assert.False(gone(), what);
            hands.Escape();
            Assert.True(gone(), what + ", Escape");
            Assert.Null(chat.Page104);
            foreach (bool right in new[] { false, true })
            {
                hands.Move(new(.5f, .5f));
                open();
                hands.Heard();
                hands.Move(new(.75f, .2f));
                hands.Button(true, right);
                Assert.True(gone(), what + ", beside it");
                hands.Button(false, right);
                Assert.Null(chat.Page104);
            }
        }

        // A question, or a window of the player's, closes them.
        foreach (var (what, open, _) in menus)
            foreach (bool asked in new[] { true, false })
            {
                hands.Move(new(.5f, .5f));
                open();
                hands.Heard();
                Assert.True(chat.Reply1E8!.Open7C || person.Open7C, what);
                if (asked) session.ShownQuestion!.Ask("YES_NO"u8, false, "Well?"u8, 0x140, true, false);
                else hands.Type("o");
                hands.Heard();
                Assert.False(chat.Reply1E8.Open7C || person.Open7C, what + (asked ? ", a question" : ", the hold"));
                if (asked) session.ShownQuestion!.Close();
                else hands.Type("o");
            }

        hands.Heard();
        hands.Escape();
        Assert.NotNull(chat.Page104);
        person.SetView(null, false);
        person.Release();
        client.Host.End();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsAskedAndTypedInTheseWindows(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var question = session.ShownQuestion!;
        var windows = Assert.IsType<EnbPlayerWindows>(session.Player1284);

        // The hold is behind it, and stays: Escape is for the question alone.
        int keys = 0;
        hands.Type("o");
        client.Until(() => modern.Hold.IsOpen, "the hold");
        foreach (var (name, key) in new[] { ("OK", 0xD), ("OK", 0x1B), ("YES_NO", 0xD), ("YES_NO", 0x1B), ("OK_CANCEL", 0xD), ("OK_CANCEL", 0x1B) })
        {
            // Its keys are those of dialogbox.ini; one that is none of them leaves it open.
            question.Ask(Encoding.ASCII.GetBytes(name), false, "Do it?"u8, 0x140, true, false);
            client.Until(() => modern.Question.IsOpen, "the question");
            hands.Heard();
            bool answers = question.AnswerOf(new EnbInputEvent { Key = (ushort)key }) != 0 || key == 0x1B && question.AnswerCountAC == 1;
            keys += answers ? 1 : 0;
            if (key == 0xD) hands.Enter();
            else hands.Escape();
            Assert.True((question.Open7C, modern.Question.IsOpen, modern.Hold.IsOpen) == (!answers, !answers, true), $"{name}, key {key:X}: {question.Open7C} {modern.Question.IsOpen} {modern.Hold.IsOpen}, answers {answers}");
            if (key == 0xD && !answers)
            {
                // It went on to the client, which begins a line of the chat with it; Escape leaves that first.
                hands.Escape();
                Assert.True(question.Open7C && modern.Question.IsOpen && modern.Hold.IsOpen, name);
            }

            question.Close();
        }

        // The others of dialogbox.ini are letters with Alt; the letter alone is no answer.
        foreach (string name in new[] { "OK", "YES_NO", "OK_CANCEL" })
        {
            question.Ask(Encoding.ASCII.GetBytes(name), false, "Do it?"u8, 0x140, true, false);
            var letters = Enumerable.Range('A', 26).Where(c => question.AnswerOf(new EnbInputEvent { Key = (ushort)c, Flags = 0x400 }) != 0).ToArray();
            question.Close();
            foreach (int c in letters)
            {
                question.Ask(Encoding.ASCII.GetBytes(name), false, "Do it?"u8, 0x140, true, false);
                client.Until(() => modern.Question.IsOpen, "the question");
                hands.Heard();
                if (c == 'O')
                {
                    // Alone it is the key of the hold, also while something is asked.
                    hands.Type("o");
                    Assert.True(question.Open7C && !modern.Hold.IsOpen);
                    hands.Type("o");
                    Assert.True(question.Open7C && modern.Hold.IsOpen);
                }

                hands.Alt((char)c);
                Assert.True((question.Open7C, modern.Question.IsOpen, modern.Hold.IsOpen) == (false, false, true), $"{name}, Alt+{(char)c}: {question.Open7C} {modern.Question.IsOpen} {modern.Hold.IsOpen}");
                question.Close();
                keys++;
            }
        }

        Assert.True(keys > 3, keys.ToString());

        // How many: the number is typed, Enter takes it, Escape takes none.
        var way = windows.Cargo9C!.TransactionC4!;
        foreach (bool taken in new[] { true, false })
        {
            Assert.True(way.Start((int)EnbInventoryKind.Cargo, 0, 99, false, (int)EnbInventoryKind.Cargo, 3));
            client.Until(() => modern.HowMany.IsOpen, "how many");
            hands.Type("47");
            Assert.Equal(47, way.Quantity08!.Count48);
            Assert.True(modern.HowMany.IsOpen && way.State00 == 1);
            if (taken) hands.Enter();
            else hands.Escape();
            Assert.Equal((0, false, true), (way.State00, modern.HowMany.IsOpen, modern.Hold.IsOpen));
            Assert.Equal(taken ? 47 : 0, way.Quantity08.Count48);
        }

        if (station)
        {
            // The search of the vault.
            Assert.True(windows.OnAction(9));
            client.Until(() => modern.Vault.IsOpen, "the vault");
            hands.Heard();
            hands.Click(modern.Vault, EnbOwnWindow.Line, 0);
            hands.Type("ogm2");
            Assert.Equal("ogm2", modern.Vault.SearchText);
            hands.Escape();
            Assert.Equal(("", true, true), (modern.Vault.SearchText, modern.Vault.IsOpen, modern.Hold.IsOpen));
            hands.Escape();
            Assert.False(modern.Vault.IsOpen && modern.Hold.IsOpen); // and now a window
        }

        // The credits of a trade.
        var trade = (station ? ((EnbStationView)session.ActiveView1350!).Trade1A4 : session.MainView1354!.Interface1E4 as EnbPlayerTradeWindow)!;
        trade.Open();
        client.Until(() => modern.Trade.IsOpen, "the trade");
        hands.Heard();
        hands.Click(modern.Trade, EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        Assert.True(trade.AmountB4!.Open7C);
        hands.Type("205");
        byte* text = stackalloc byte[0x40];
        trade.AmountB4.LineAC!.GetText(text, 0x40, null, null, null, false);
        Assert.EndsWith("205", Encoding.Latin1.GetString(EnbGadget.TextOf(text)));
        hands.Escape();
        Assert.True(!trade.AmountB4.Open7C && trade.Open7C && modern.Trade.IsOpen);
        trade.Close();
        client.Until(() => !modern.Trade.IsOpen, "the end of the trade");
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>An item of the hold is taken with the mouse and let go beside every window: over space, over something that flies there, over the own ship, and in a station (with the Modern UI nothing was asked). The hold of the client itself, by the same hand, says what is right. Of a pile it is asked how many first, then whether.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 5)]
    [InlineData(true, 5)]
    public void WhatIsLetGoBesideTheWindowsIsThrownAway(bool station, int pile) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var windows = Assert.IsType<EnbPlayerWindows>(session.Player1284);
        var ship = session.GetPlayerObject()!;
        const int Slot = 1, Yes = 1, No = 0;
        foreach (int slot in new[] { 0, Slot, 2 })
        {
            var item = (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(ship)->Cargo.Begin[slot];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, slot == Slot ? 70 : -1);
            EnbItemsTestWorld.Set(&item->StackCount, slot == Slot ? pile : 0);
        }

        ship.NormalizeAuxData();
        EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(70).Int(80, 2, 0xD).Byte(1).Append(new EnbPacketTestFrame().Int(0)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, -1, 2).Net(5, 100, 0).Int(0x80).Shared("Coolant").Shared("").Shared(""));
        var planet = new EnbTargetReticleTests.Placed(session, 0, 60, default, 300f);
        if (!station) session.AddGameObject(planet);
        else
        {
            EnbStationTestWorld.Tell(session);
            client.Until(() => (session.ActiveView1350 as EnbStationView)?.Shown60 is EnbStationRoom, "the hangar");
        }

        // Where something in the world is seen, from 0 to 1; and the other way, so far in front of the camera.
        EnbCameraClass Camera() => session.MainView1354!.Camera!;
        Vector2 Seen(Vector3 place)
        {
            var camera = Camera();
            var m = camera.Transform;
            var d = place - new Vector3(m.M14, m.M24, m.M34);
            float x = m.M11 * d.X + m.M21 * d.Y + m.M31 * d.Z, y = m.M12 * d.X + m.M22 * d.Y + m.M32 * d.Z, z = m.M13 * d.X + m.M23 * d.Y + m.M33 * d.Z;
            camera.GetProjectionBounds(out var min, out var max);
            Assert.True(z < 0);
            return new((x / -z - min.X) / (max.X - min.X), 1 - (y / -z - min.Y) / (max.Y - min.Y));
        }

        Vector3 Out(Vector2 at, float far)
        {
            var m = Camera().Transform;
            var from = new Vector3(m.M14, m.M24, m.M34);
            return from + (Camera().UnProject(new(at.X * 2 - 1, 1 - at.Y * 2)) - from) * far;
        }

        Vector2 empty = new(.3f, .4f), over = new(.55f, .3f);
        var found = new Dictionary<bool, List<string>>();
        foreach (bool modern in new[] { true, false })
        {
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = modern } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var own = client.Own.Things!.Modern;
            Assert.Equal(modern, own is not null);
            if (!windows.Cargo9C!.Open7C) hands.Type("o");
            client.Until(() => windows.Cargo9C.Open7C && (own is null || own.Hold.IsOpen), "the hold");
            hands.Heard();
            var question = session.ShownQuestion!;
            var way = windows.Cargo9C.TransactionC4!;
            // What the client asks with is not seen for one picture while Next's window asks.
            int asked = 0;
            hands.EachPicture = () =>
            {
                if (question.Open7C) Assert.Equal(modern, EnbOwnInterface.Replaces(((EnbInterfaceWindow)question).Key));
                if (way.State00 != 1) return;
                asked++;
                Assert.Equal(!modern, way.Quantity08!.Frame5C!.IsInScene());
            };
            Vector2 From()
            {
                if (own is not null) return Hands.PlaceOf(own.Hold, EnbOwnItemWindow.ItemSlot, Slot);
                windows.Cargo9C.GetGadget(Slot)!.GetBox(out var box);
                return new((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
            }

            var said = found[modern] = [];
            var radar = session.MainView1354!.Radar80 as EnbRadarSystem;
            foreach (string what in station ? ["the station"] : new[] { "space", "a planet", "his ship" })
            {
                foreach (string answer in pile == 1 ? ["yes", "no", "escape"] : new[] { "yes", "no", "escape", "3 with a click, yes", "none with the right button", "none with Escape" })
                {
                    planet.At = Out(over, 2000f);
                    var to = what switch { "a planet" => over, "his ship" => Seen(ship.GetPosition()), _ => empty };
                    Assert.True(to is { X: > .02f and < .98f, Y: > .02f and < .98f }, $"{what} at {to}");
                    while (server.Seen.TryTake(out _)) { }
                    hands.Drag(From(), to);
                    if (!station) Assert.True(radar!.UnderMouse?.ObjectId == (what == "a planet" ? 60u : null), $"{what} at {to}: {radar.UnderMouse?.ObjectId}");
                    if (own is not null) Assert.True(own.Hold.Desk.WindowAt(own.Hold.Desk.Pointer) is null or EnbOwnQuestion or EnbOwnHowMany, $"{what} at {to} is under a window");
                    if (pile > 1)
                    {
                        // How many: nothing is asked or sent before that is answered.
                        Assert.Equal((1, pile, false), (way.State00, way.Quantity08!.Most44, question.Open7C));
                        if (own is not null) Assert.True(own.HowMany.IsOpen);
                        hands.Type("3");
                        Assert.Equal((1, 3, false), (way.State00, way.Quantity08.Count48, question.Open7C));
                        if (answer == "none with Escape") hands.Escape();
                        else if (answer == "none with the right button" || answer.Contains("click", StringComparison.Ordinal))
                        {
                            bool right = answer.StartsWith("none", StringComparison.Ordinal);
                            hands.Button(true, right);
                            hands.Button(false, right);
                        }
                        else hands.Enter();
                        if (own is not null) Assert.False(own.HowMany.IsOpen);
                        Assert.Equal(!answer.StartsWith("none", StringComparison.Ordinal), question.Open7C);
                    }

                    bool asks = question.Open7C;
                    Assert.Equal((asks, asks ? 2 : 0), (asks && question.Name18C.SequenceEqual("UI_TRANSACTION_DUMP_ITEM"u8), way.State00));
                    if (asks)
                    {
                        if (own is not null) Assert.True(own.Question.IsOpen);
                        if (answer == "escape") hands.Escape();
                        else if (own is not null) hands.Click(own.Question, EnbOwnQuestion.Answer, answer.EndsWith("yes", StringComparison.Ordinal) ? Yes : No);
                        else
                        {
                            question.OnAction((answer.EndsWith("yes", StringComparison.Ordinal) ? Yes : No) + 1);
                            hands.Heard();
                        }
                    }

                    var sent = new List<string>();
                    while (server.Seen.TryTake(out var one, 200)) if (one.Opcode == 0x27) sent.Add(Convert.ToHexString(one.Body));
                    said.Add($"{what}, {answer}: asked {asks}, open {question.Open7C}, on its way {way.State00}, sent {string.Join(" ", sent)}");
                    way.Cancel();
                    hands.Heard();
                    // Escape is for the question alone with the Modern UI; the client's own hold goes with it.
                    Assert.True(windows.Cargo9C.Open7C || own is null && answer.EndsWith("scape", StringComparison.Ordinal), string.Join(" / ", said));
                    if (!windows.Cargo9C.Open7C) hands.Type("o");
                }
            }

            Assert.Equal(pile > 1, asked > 0);
        }

        hands.EachPicture = null;
        Assert.Equal(found[false], found[true]);
        foreach (string line in found[true])
        {
            Assert.Contains("asked " + !line.Contains(", none", StringComparison.Ordinal), line);
            Assert.Contains("open False, on its way 0", line);
            // The packet 0x27: the ship, from the hold and its slot, away with it, and how many.
            Assert.EndsWith(line.Contains("yes:", StringComparison.Ordinal) ? $"sent {ship.ObjectId:X8}00000001000000010000000BFFFFFFFF{(pile == 1 ? 1 : 3):X8}" : "sent ", line);
        }

        if (!station) planet.At = default;
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Shift and the right button, from the events of the window to the packet: out of the hold into the trade and back, in both interfaces. Back it names the slot, as a drag does.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AClickWithShiftMovesIntoTheTradeAndBack(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var windows = Assert.IsType<EnbPlayerWindows>(session.Player1284);
        var ship = session.GetPlayerObject()!;
        var inventory = EnbItemsTestWorld.InventoryOf(ship);
        static void Put(EnbItemAuxData* item, int id, int count)
        {
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
        }

        EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(70).Int(80, 2, 0xD).Byte(1).Append(new EnbPacketTestFrame().Int(0)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, -1, 2).Net(5, 100, 0).Int(0x80).Shared("Coolant").Shared("").Shared(""));
        for (int i = 0; i < 4; i++) Put((EnbItemAuxData*)inventory->Cargo.Begin[i], i < 2 ? 70 : -1, i < 2 ? 4 : 0);
        for (int i = 0; i < 6; i++) Put((EnbItemAuxData*)inventory->PlayerTrade.Begin[i], i == 1 ? 70 : -1, i == 1 ? 3 : 0);
        foreach (bool modern in new[] { true, false })
        {
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = modern } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var own = client.Own.Things!.Modern;
            var trade = session.ShownTrade!;
            trade.Open();
            client.Until(() => trade.Open7C && windows.Cargo9C!.Open7C && (own is null || own.Trade.IsOpen && own.Hold.IsOpen), "the trade");
            hands.Heard();
            string Sent(EnbInventoryWindow of, EnbOwnWindow? window, int slot)
            {
                Vector2 at;
                if (window is not null) at = Hands.PlaceOf(window, EnbOwnItemWindow.ItemSlot, slot);
                else
                {
                    of.GetGadget(slot)!.GetBox(out var box);
                    at = new((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
                }

                while (server.Seen.TryTake(out _)) { }
                hands.ShiftRightClick(at);
                var sent = new List<string>();
                while (server.Seen.TryTake(out var one, 200)) if (one.Opcode == 0x27) sent.Add(Convert.ToHexString(one.Body)[8..]);
                return string.Join(" ", sent);
            }

            string into = Sent(windows.Cargo9C!, own?.Hold, 1), back = Sent(trade.MineAC!, own?.Trade, 1);
            Assert.Equal((modern, "0000000100000001000000100000000000000004", "0000001000000001000000010000000200000003"), (modern, into, back));
            trade.Close();
            client.Until(() => own is null || !own.Trade.IsOpen, "the end of the trade");
        }

        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Each of these windows is opened as the player or the server does it: with the Modern UI Next's window stands there and the client's own is not seen (Next's vault had been made by its tests alone); without it the client's own is seen, and none of Next's is there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachOfThemStandsForTheClientsOwn(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, station);
        var hands = new Hands(client);
        var windows = Assert.IsType<EnbPlayerWindows>(session.Player1284);
        var cockpit = session.MainView1354!.Interface1D0 as EnbCockpitWindow;
        var view = session.ActiveView1350 as EnbStationView;
        var wreck = EnbClientGameObject.Create(session, 0x19, 50);
        session.AddGameObject(wreck);
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        foreach (bool modern in new[] { true, false, true })
        {
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = modern } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var own = client.Own.Things!.Modern;
            Assert.Equal(modern, own is not null);
            void Comes(string what, Action opens, Func<EnbInterfaceWindow?> theirs, Func<EnbOwnModern, EnbOwnWindow> ours, Action closes)
            {
                // Not seen for one picture before Next's own stands there.
                bool Stands()
                {
                    if (theirs() is not { Open7C: true } window) return false;
                    Assert.Equal((what, modern), (what, EnbOwnInterface.Replaces(window.Key)));
                    return true;
                }

                opens();
                client.Until(Stands, what);
                hands.Heard();
                Assert.Equal((what, modern, modern), (what, EnbOwnInterface.Replaces(theirs()!.Key), own is not null && ours(own).IsOpen));
                closes();
                client.Until(() => theirs() is not { Open7C: true } && (own is null || !ours(own).IsOpen), what + " goes");
                hands.Heard();
                seen.Add(what);
            }

            // The player's own key for it.
            Action Key(int id)
            {
                for (int k = 'A'; k <= 'Z'; k++)
                    foreach (int held in new[] { 0, 0x100 })
                    {
                        var e = new EnbInputEvent { Key = (ushort)k, Flags = (ushort)held };
                        if (windows.Keys4C.FindId(in e) != id) continue;
                        char letter = (char)(k + 0x20);
                        return held == 0 ? () => hands.Type(letter.ToString()) : () => hands.Shift(letter);
                    }

                throw new InvalidOperationException("no key for " + id);
            }

            void Packet(short opcode, EnbPacketTestFrame body) => EnbStationTestWorld.Packet(session, opcode, body);
            void Talks()
            {
                view?.OpenWindow(EnbStationView.Talk, 777);
                Packet(0x54, new EnbPacketTestFrame().Text("Welcome to my shop.").Text("").Byte(1).Int(3).Text("Thank you."));
            }

            void Ends() => Packet(0x56, new EnbPacketTestFrame().Int(-1));
            Comes("the hold", Key(8), () => windows.Cargo9C, static m => m.Hold, Key(8));
            Comes("the equipment", Key(7), () => windows.Equipment98, static m => m.Equipment, Key(7));
            if (station) Comes("the vault", Key(9), () => windows.VaultA0, static m => m.Vault, Key(9));
            Comes("the talk", Talks, () => session.CurrentTalk1298, static m => m.Chat.Talks.Talk, Ends);
            Comes("the vendor", () =>
            {
                Talks();
                Packet(0x56, new EnbPacketTestFrame().Int(5));
            }, () => (session.CurrentTalk1298 as EnbTalkWindow)?.Vendor15C, static m => m.Chat.Talks.Vendor, Ends);
            // The same by the button "Trade", which the server gives a talk with 3; he has nothing to sell.
            Comes("the vendor by his button", () =>
            {
                Talks();
                Packet(0x56, new EnbPacketTestFrame().Int(3));
                client.Until(() => session.CurrentTalk1298 is { Open7C: true } && (own is null || own.Chat.Talks.Talk.IsOpen), "the talk with a trade");
                hands.Heard();
                if (own is not null) hands.Click(own.Chat.Talks.Talk, EnbOwnDialogue.Press, EnbTalkWindow.TradeId);
                else ((EnbTalkWindow)session.CurrentTalk1298!).OnAction(EnbTalkWindow.TradeId);
            }, () => (session.CurrentTalk1298 as EnbTalkWindow)?.Vendor15C, static m => m.Chat.Talks.Vendor, Ends);
            var trade = view?.Trade1A4 ?? session.MainView1354!.Interface1E4 as EnbPlayerTradeWindow;
            Comes("the trade", trade!.Open, () => trade, static m => m.Trade, trade!.Close);
            if (station) continue;
            Comes("the rescue", () =>
            {
                var packet = EnbAvatarDialogTests.Question("Hestia", "", "What now?", ["Tow me", "Wait", "Nothing"], ["", "", ""]);
                Assert.True(packet->Vt->ProcessPacket(packet, session));
                EnbPacket.Delete(packet);
            }, () => session.RescueDialog, static m => m.Chat.Talks.Rescue, () => cockpit!.CloseRescue());
            // He looks at a wreck and asks for what is in it, and the server allows it; the same button closes it.
            Comes("the loot", () =>
            {
                cockpit!.ScannerD4!.SetTarget(wreck);
                cockpit.LootTarget();
                cockpit.AllowLoot(wreck);
            }, () => cockpit!.HulkC8, static m => m.Loot, () => cockpit!.LootTarget());
        }

        Assert.Equal(station ? 7 : 8, seen.Count);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });
}
