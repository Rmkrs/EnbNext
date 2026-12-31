using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using SDL;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The window loses the front while the ship flies. Next lets go of the keys that are held; what goes on by itself goes on, as in retail, where neither handler of WM_ACTIVATEAPP (00445420, 00430F50) touches the cockpit. The whole client,
/// with the events of the window.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHostFrontTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-front-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static ushort KeyOf(EnbSClient client, string name)
    {
        foreach (ref var mapping in EnbControlKeysManager.Find(client)!.Keys)
            if (Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) == name)
            {
                var key = mapping.First is { Key: not 0, Flags: 0 } ? mapping.First : mapping.Second;
                Assert.True(key.Key != 0 && key.Flags == 0, name);
                return key.Key;
            }

        throw new InvalidOperationException(name);
    }

    private sealed class Flight
    {
        public required Whole Client;
        public required Server Server;
        public required EnbSClient Session;
        public required EnbCockpitWindow Cockpit;
        private readonly List<int> _moves = [];
        private readonly List<ushort> _keys = [];

        // Each key has a place of its own; a letter has no number by its place, but the arrows have.
        private SDL_Scancode PlaceOf(ushort key)
        {
            if (key is >= 0x25 and <= 0x28) return (key - 0x25) switch { 0 => SDL_Scancode.SDL_SCANCODE_LEFT, 1 => SDL_Scancode.SDL_SCANCODE_UP, 2 => SDL_Scancode.SDL_SCANCODE_RIGHT, _ => SDL_Scancode.SDL_SCANCODE_DOWN };
            if (!_keys.Contains(key)) _keys.Add(key);
            return SDL_Scancode.SDL_SCANCODE_A + _keys.IndexOf(key);
        }

        /// <summary>A client in space with a ship that can fly.</summary>
        public static Flight Begin(Whole client, Server server)
        {
            var session = client.Enter();
            session.IsLoading = false;
            session.ResetLoadedMap();
            session.SetMode(0);
            uint id = (uint)session.PlayerObjectId;
            if (session.GetPlayerObject() is not { } ship)
            {
                ship = EnbClientGameObject.Create(session, 1, id);
                session.AddGameObject(ship);
            }

            EnbPositionState.Delete(ship.PositionState);
            EnbAdvancedPositionalData data = default;
            ship.PositionState = EnbLocalPlayerPositionState.New(session.FrameTime, &data);
            var tree = (EnbShipAuxData*)ship.AuxDataTree;
            foreach (var (value, amount) in new[] { ((nint)(&tree->MaxTurnRate), 2f), ((nint)(&tree->MaxTiltRate), 4f), ((nint)(&tree->MaxSpeed), 50f), ((nint)(&tree->MinSpeed), -20f), ((nint)(&tree->Acceleration), 30f) })
            {
                var one = (EnbAuxDataValue<float>*)value;
                one->Value = amount;
                one->Property.Vt->FinalizeIncomingUpdate(&one->Property, &one->Property);
            }

            var flight = new Flight { Client = client, Server = server, Session = session, Cockpit = Assert.IsAssignableFrom<EnbCockpitWindow>(session.MainView1354!.Interface1D0) };
            flight.Turns();
            return flight;
        }

        public void Turns(int count = 12)
        {
            for (int i = 0; i < count; i++) Assert.True(Client.Host.Turn());
        }

        public void Key(string name, bool down)
        {
            ushort key = KeyOf(Session, name);
            var e = default(SDL_Event);
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            e.key.scancode = PlaceOf(key);
            e.key.raw = key;
            e.key.down = down;
            Client.Surface.Events.Enqueue(e);
            Turns();
        }

        public void Front(bool on)
        {
            Client.Surface.IsFront = on;
            Client.Surface.Events.Enqueue(new SDL_Event { type = (uint)(on ? SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED : SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST) });
            Turns();
        }

        /// <summary>What the cockpit shows, how fast the ship shall go, whether it turns, and what the server has heard since the last time (0x14).</summary>
        public (int Way, float Speed, bool Turns, string Moves) Now(int moves)
        {
            Client.Until(() =>
            {
                while (Server.Seen.TryTake(out var one)) if (one.Opcode == 0x14) _moves.Add(one.Body[4]);
                return _moves.Count >= moves;
            }, "what the server hears");
            Turns(5);
            while (Server.Seen.TryTake(out var one)) if (one.Opcode == 0x14) _moves.Add(one.Body[4]);
            string heard = string.Join(" ", _moves);
            _moves.Clear();
            var key = (EnbShipKey*)((EnbKeyframedSpatialState*)((EnbLocalPlayerPositionState*)Session.GetPlayerObject()!.PositionState)->Newest)->Current;
            return (Cockpit.Way144, key->SpeedTarget, Cockpit.Turn134 != 0, heard);
        }
    }

    private void With(Action<Flight> body) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        client.Surface.Native = static raw => raw;
        body(Flight.Begin(client, server));
        Assert.Empty(client.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Move Forward Toggle", 3)]
    [InlineData("Move Forward Lock", 3)]
    [InlineData("Move Backward Lock", 4)]
    public void WhatFliesByItselfFliesOn(string name, int way) => With(s =>
    {
        if (way == 4) Assert.True(s.Cockpit.OnAction(EnbCockpitWindow.LockBackward)); // no key has it from the start
        else
        {
            s.Key(name, true);
            s.Key(name, false);
        }

        s.Turns();
        var flies = s.Now(1);
        Assert.Equal((way, false, way - 1 == 2 ? "2" : "3"), (flies.Way, flies.Turns, flies.Moves));
        Assert.NotEqual(0f, flies.Speed);
        s.Front(false);
        s.Turns(20);
        Assert.Equal((flies.Way, flies.Speed, false, ""), s.Now(0));
        s.Front(true);
        Assert.Equal((flies.Way, flies.Speed, false, ""), s.Now(0));
        // The next press stops it, and the server hears that.
        s.Key("Stop", true);
        s.Key("Stop", false);
        Assert.Equal((0, 0f, false, "4"), s.Now(1));
    });

    /// <summary>The key itself stops it too: the ship and the cockpit are of one mind about it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameKeyStopsIt() => With(s =>
    {
        s.Key("Move Forward Toggle", true);     // held when the front goes: its release is nothing
        Assert.Equal((3, "2"), (s.Now(1) is var now ? now.Way : 0, now.Moves));
        s.Front(false);
        s.Front(true);
        Assert.Equal((3, ""), (s.Now(0) is var on ? on.Way : 0, on.Moves));
        s.Key("Move Forward Toggle", true);
        Assert.Equal((0, 0f, false, "4"), s.Now(1));
    });

    /// <summary>What is held is let go, and the server hears it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Move Forward", 1)]
    [InlineData("Move Backward", 2)]
    public void WhatIsHeldIsLetGo(string name, int way) => With(s =>
    {
        s.Key(name, true);
        s.Key("Turn Left", true);
        var flies = s.Now(1);
        Assert.Equal((way, true), (flies.Way, flies.Turns));
        Assert.NotEqual(0f, flies.Speed);
        s.Front(false);
        Assert.Equal((0, 0f, false, "4"), s.Now(1));
        s.Front(true);
        s.Key(name, false); // its real release, which came to the other window
        Assert.Equal((0, 0f, false, ""), s.Now(0));
    });

    internal sealed class Copied : IEnbClipboard
    {
        public string Text = "";

        public bool Read(EnbPasted to)
        {
            fixed (byte* text = Encoding.UTF8.GetBytes(Text + "\0")) return EnbNext.Host.Sdl.SdlClipboard.Give(text, to);
        }
    }

    /// <summary>Pasting in the chat, in both interfaces. Where the cursor is, once for each press, a line end as a space, no more than the line takes; nothing is sent before Enter, and a key of the game on Ctrl+V is none while he types.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HePastesIntoTheChat(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern));
        client.Surface.Native = static raw => raw;
        var s = Flight.Begin(client, server);
        var copied = new Copied();
        EnbClipboard.Host = copied;
        var keys = EnbControlKeysManager.Find(s.Session)!;
        foreach (ref var mapping in keys.Keys)
            if (Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) == "Move Forward Toggle")
                fixed (EnbKeyMapping* one = &mapping) keys.SetKey(one, 0, new() { Key = 0x56, Flags = 0x200 }, true);
        keys.Save(EnbClientGameObject.Files!, EnbNext.Engine.EnbIniClass.WritingFiles!); // into the test's folder

        void Key(SDL_Scancode place, char letter, SDL_Keymod held, bool down = true, bool again = false)
        {
            var e = default(SDL_Event);
            e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
            (e.key.scancode, e.key.key, e.key.mod, e.key.down, e.key.repeat) = (place, (SDL_Keycode)letter, held, down, again);
            client.Surface.Events.Enqueue(e);
            s.Turns(3);
        }

        void Paste(string text, bool insert = false)
        {
            copied.Text = text;
            var (with, held, place, letter) = insert ? (SDL_Scancode.SDL_SCANCODE_LSHIFT, SDL_Keymod.SDL_KMOD_LSHIFT, SDL_Scancode.SDL_SCANCODE_INSERT, '\0') : (SDL_Scancode.SDL_SCANCODE_LCTRL, SDL_Keymod.SDL_KMOD_LCTRL, SDL_Scancode.SDL_SCANCODE_V, 'v');
            Key(with, '\0', held);
            Key(place, letter, held);
            Key(place, letter, held, again: true);
            Key(place, letter, held, down: false);
            Key(with, '\0', 0, down: false);
        }

        var line = ((EnbChatPanel)s.Session.ChatPanel!).Input140!;
        string Typed() => Encoding.Latin1.GetString(line.Text30->Text00, line.GetLength());
        line.SetActive(true);
        Paste("ad");
        Assert.Equal("ad", Typed());
        line.Text30->MoveCursor(-1);
        Paste("\n/b\r\n\r\n\u201Cc\u201D\r\n", insert: true);
        Assert.Equal(("a/b \"c\"d", true, 0), (Typed(), line.Active3C, line.Line48(0)));
        Assert.Equal(0, s.Cockpit.Way144);
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, '\r', 0);
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, '\r', 0, down: false);
        Assert.Equal((false, "a/b \"c\"d"), (line.Active3C, Encoding.Latin1.GetString(EnbGadget.TextOf((byte*)line.Line48(0)))));
        line.SetActive(true);
        Paste("/quit\n");
        Assert.Equal(("/quit", true, 0), (Typed(), line.Active3C, line.Line48(1))); // a text until he presses Enter
        Paste(new string('x', 400));
        Assert.Equal("/quit" + new string('x', 250), Typed());
        line.Text30->Clear();
        line.SetActive(false);
        Assert.Equal(0, s.Cockpit.Way144);
        Paste("nobody types"); // now it is the key of the game
        Assert.Equal((3, ""), (s.Cockpit.Way144, Typed()));
        Assert.Empty(client.Told);
    });

    private sealed class Pilot : IEnbOwnPilot
    {
        public int Pressed;
        public bool WarpPressed() { Pressed++; return false; }
        public bool StopPressed() { Pressed++; return false; }
        public void ServerSaid(int kind, ReadOnlySpan<byte> text) { }
    }

    /// <summary>Somebody else steers: Next's autopilot, which stops as soon as the player stops the ship or its warp himself, and the server, while the ship follows another one ("IsAutoFollowing"). The loss of the front is neither, also with a key held.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WhoSteersInsteadOfHimGoesOn(bool follows, bool held) => With(s =>
    {
        s.Key("Move Forward Toggle", true);
        s.Key("Move Forward Toggle", false);
        s.Now(1);
        var pilot = new Pilot();
        s.Session.OwnPilot = pilot;
        var ship = (EnbShipAuxData*)s.Session.GetPlayerObject()!.AuxDataTree;
        if (follows)
        {
            ship->IsAutoFollowing.Value = 1;
            ship->IsAutoFollowing.Property.Vt->FinalizeIncomingUpdate(&ship->IsAutoFollowing.Property, &ship->IsAutoFollowing.Property);
            s.Turns();
        }

        var flies = s.Now(0);
        Assert.NotEqual(0f, flies.Speed);
        if (held) s.Key("Turn Left", true);
        s.Now(0);
        s.Front(false);
        s.Turns(20);
        s.Front(true);
        var now = s.Now(0);
        Assert.Equal((flies.Way, flies.Speed, false), (now.Way, now.Speed, now.Turns));
        Assert.DoesNotContain("4", now.Moves); // no stop
        Assert.Equal((0, follows ? 1 : 0), (pilot.Pressed, ship->IsAutoFollowing.Value));
        // He himself is heard.
        s.Key("Stop", true);
        Assert.True(follows || pilot.Pressed == 1);
    });

    /// <summary>Nothing goes on while the next sector loads, and nobody is told anything.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhileASectorLoads() => With(s =>
    {
        s.Key("Move Forward Toggle", true);
        s.Key("Move Forward Toggle", false);
        s.Now(1);
        s.Session.IsLoading = true;
        s.Front(false);
        s.Front(true);
        Assert.Equal((3, ""), (s.Now(0) is var now ? now.Way : 0, now.Moves));
        s.Session.IsLoading = false;
    });
}
