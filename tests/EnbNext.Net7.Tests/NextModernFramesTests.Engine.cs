using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The engine beside the action bar, beside the earlier client's: the buttons of a cockpit of the client, the speed, the word of the warp, and the round buttons.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    private sealed class Helm : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _sound = EnbRslSoundSystem.LoadAudioResource;
        private readonly Both _b;
        public readonly EnbCockpitWindow Cockpit;
        public readonly EnbOwnEngine Engine;
        public readonly List<string> Heard = [];

        // What the earlier client's cockpit would know.
        public int Thrust;
        public bool Warps, CanWarp, CanThrust = true, Distress;

        public Helm(Both b)
        {
            _b = b;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Heard.Add(EnbRslSoundSystem.Text(name));
                return null;
            };
            b.Client.Mouse ??= new EnbItemsTestWorld.Pointer();
            Cockpit = EnbCockpitWindow.Make(b.View);
            Cockpit.Open();
            b.Rig.Said.Clear(); // the view of a test is no main view
            Engine = new(b.Desk, () => b.Client, () => Cockpit);
            Assert.True(Engine.Open());
            b.Windows = [Engine];
            Set(&Ship(b.Player)->MaxSpeed, 2f);
            Set(&Ship(b.Player)->MinSpeed, -1f);
            Place(b.Player, default);
            Frame();
        }

        /// <summary>A frame of the client, then of its windows; what the server said is no news behind it.</summary>
        public void Frame(uint passed = 20)
        {
            Cockpit.Step();
            _b.Player.NormalizeAuxData();
            _b.Step(passed);
            Assert.Empty(_b.Rig.Said);
        }

        public string Sent()
        {
            Frame();
            string sent = string.Join(", ", _b.Client.Sent);
            _b.Client.Sent.Clear();
            return sent;
        }

        public void Says(int available, int state, bool on)
        {
            Set(&Ship(_b.Player)->WarpAvailable, available);
            Set(&Ship(_b.Player)->PrivateWarpState, state);
            (CanWarp, Warps) = (on, state is 1 or 2);
            Frame();
        }

        public void Dispose()
        {
            Engine.Close();
            Cockpit.SetView(null, false);
            Cockpit.Release();
            EnbRslSoundSystem.LoadAudioResource = _sound;
        }
    }

    private static string Cockpit(string key) => EnbGadget.LocalizedText("UI_CPIT\0"u8, Encoding.ASCII.GetBytes(key + "\0")).Replace("\\n", "\n");

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheEngineStandsBesideTheBar(double scale, int width, int height) => With(b =>
    {
        using var h = new Helm(b);
        var engine = h.Engine;
        void Shows(string ahead, string astern, string warp)
        {
            var art = engine.Elements.OfType<EnbOwnModel>().Select(m => m.Art).ToArray();
            Assert.Equal(new[] { ahead, astern, warp }.Select(n => b.Desk.Models["tsi01a", n]), art);
        }
        void On(int part, string tip)
        {
            b.PointAt(engine, part);
            b.Compare("on " + part, 0);
            Assert.Equal(tip, engine.Tip);
            Assert.Same(engine.Tip, engine.Tip);
        }
        h.Says(0, 0, false);
        b.Compare("nothing yet");
        // What the server says of the warp, in space, on land and with a ship that is out of order.
        foreach (var (available, state, on, key, more) in new (int, int, bool, string, string)[]
        {
            (2, 0, true, "WARP", ""), (1, 0, false, "NO_WARP", ""), (0, 0, false, "CANNOT_WARP", ""), (2, 1, true, "WARP_DONE", ""), (2, 2, true, "WARP_DONE", ""), (2, 3, false, "WARP_WAIT", ""), (2, 4, false, "WARP_LOCKED", ""),
            (2, 5, false, "WARP_ENGINE_NOT_INSTALLED", ""), (2, 6, false, "WARP_WAIT", "\nWarp failed - local gravity interference."), (2, 7, false, "WARP_WAIT", "\nWarp target lost."), (2, 8, false, "WARP_WAIT", "\nWarp target reached."),
            (2, 9, false, "WARP_WAIT", "\nWarp followers disrupted."), (2, 10, false, "WARP_LOW", ""), (2, 11, false, "WARP_WAIT", "\nWarp interrupted - out of energy."), (2, 0, true, "WARP", ""),
        })
        {
            h.Says(available, state, on);
            b.Point(new(1, 1));
            b.Compare($"warp {available} {state}");
            Shows("THROTTLE", "REVERSE", state is 1 or 2 ? "WARP_ON" : "WARP");
            On(EnbOwnEngine.Warp, Cockpit(key) + more);
        }
        On(EnbOwnEngine.Ahead, Cockpit("THROTTLE"));
        On(EnbOwnEngine.Astern, Cockpit("REVERSE"));
        b.Point(new(1, 1));
        foreach (var (velocity, speed) in new[] { (0f, 0), (.0074f, 7), (.3f, 300), (-.05f, -50), (1.2345f, 1234), (-12f, -12000), (0f, 0) })
        {
            Place(b.Player, default, new Vector3(velocity, 0, 0));
            h.Frame();
            b.Compare("speed " + speed);
        }

        // Each button does what that of the cockpit does, and what is held is let go wherever the mouse is.
        void Fly(int part, int way, string pressed)
        {
            b.PointAt(engine, part);
            b.Press(1);
            b.Step();
            Shows(way > 0 ? "THROTTLE_ON" : "THROTTLE", way < 0 ? "REVERSE_ON" : "REVERSE", "WARP");
            Assert.Null(EnbGadget.StickyLeft);
            h.Thrust = way;
            Assert.Equal(pressed, h.Sent());
            b.Compare("held " + part);
            Assert.Equal("", h.Sent());
            b.Point(new(1, 1));
            b.Compare("held beside " + part);
            Assert.Equal("", h.Sent());
            b.Press(1, true);
            h.Thrust = 0;
            Assert.Equal("moves 4, thrust 0", h.Sent());
            b.Compare("let go " + part);
            Shows("THROTTLE", "REVERSE", "WARP");
            h.Cockpit.OnAction(way > 0 ? EnbCockpitWindow.Forward : EnbCockpitWindow.Backward); // by its key
            b.Step();
            Shows(way > 0 ? "THROTTLE_ON" : "THROTTLE", way < 0 ? "REVERSE_ON" : "REVERSE", "WARP");
            h.Cockpit.OnAction(EnbCockpitWindow.Stop);
            h.Sent();
            Assert.Null(EnbGadget.StickyLeft);
        }
        b.Client.Sent.Clear();
        h.Heard.Clear();
        Fly(EnbOwnEngine.Ahead, 1, "moves 0, thrust 1");
        Fly(EnbOwnEngine.Astern, -1, "moves 1, thrust -1");
        Assert.Equal(Enumerable.Repeat("ButtonClick01.wav", 4), h.Heard);
        // The other buttons of the mouse do nothing.
        foreach (int part in new[] { EnbOwnEngine.Ahead, EnbOwnEngine.Astern, EnbOwnEngine.Warp })
            foreach (ushort button in new ushort[] { 2, 4 })
            {
                b.PointAt(engine, part);
                b.Press(button);
                Assert.Equal("", h.Sent());
                b.Press(button, true);
                Assert.Equal("", h.Sent());
            }
        // Held for a second at its highest speed it goes on by itself, until the next press.
        Place(b.Player, default, new Vector3(1f, 0, 0));
        b.PointAt(engine, EnbOwnEngine.Ahead);
        b.Press(1);
        h.Thrust = 1;
        Assert.Equal("moves 0, thrust 1", h.Sent());
        h.Heard.Clear();
        for (int i = 0; i < 9; i++) h.Frame(100);
        Assert.Equal(EnbCockpitWindow.Ahead, h.Cockpit.Way144);
        for (int i = 0; i < 5; i++) h.Frame(100);
        Assert.Equal((EnbCockpitWindow.AheadLocked, "talk_auto_thrust_engaged.wav"), (h.Cockpit.Way144, Assert.Single(h.Heard)));
        b.Press(1, true);
        Assert.Equal("", h.Sent());
        b.Point(new(1, 1));
        b.Compare("by itself");
        Shows("THROTTLE_ON", "REVERSE", "WARP");
        b.PointAt(engine, EnbOwnEngine.Ahead);
        b.Press(1);
        h.Thrust = 0;
        Assert.Equal("moves 4, thrust 0", h.Sent());
        b.Press(1, true);
        Assert.Equal("moves 4, thrust 0", h.Sent()); // (as the button of the cockpit does: it stands already)
        // It lets go when it is closed, and when the player comes to a station.
        foreach (bool closes in new[] { true, false })
        {
            b.PointAt(engine, EnbOwnEngine.Astern);
            b.Press(1);
            Assert.Equal("moves 1, thrust -1", h.Sent());
            if (closes) engine.Close();
            else
            {
                b.Client.Shown = Station();
                b.Step();
                Assert.Empty(engine.Elements);
            }
            Assert.Equal("moves 4, thrust 0", h.Sent());
            b.Press(1, true);
            Assert.Equal("", h.Sent());
            if (closes) Assert.True(engine.Open());
            b.Client.Shown = null;
            b.Point(new(1, 1));
        }
        // The warp goes with the press.
        void Warps(string sent)
        {
            b.PointAt(engine, EnbOwnEngine.Warp);
            b.Press(1);
            Assert.Equal(sent, h.Sent());
            b.Press(1, true);
            Assert.Equal("", h.Sent());
            b.Point(new(1, 1));
        }
        Warps("warp, upwards 0, sideways 0, thrust 0");
        h.Says(1, 0, false);
        Warps("");
        h.Says(2, 0, true);
        // The server holds the speed.
        Set(&Ship(b.Player)->LockSpeed, (byte)1);
        h.CanThrust = false; // (the warp goes on being there, as in retail; in the earlier client it was off too)
        h.Frame();
        foreach (int part in new[] { EnbOwnEngine.Ahead, EnbOwnEngine.Astern })
        {
            b.PointAt(engine, part);
            b.Compare("locked " + part, 0);
            b.Press(1);
            b.Press(1, true);
            Assert.Equal("", h.Sent());
        }
        Set(&Ship(b.Player)->LockSpeed, (byte)0);
        h.CanThrust = true;
        h.Frame();
        b.Point(new(1, 1));
        b.Compare("not locked");
        // Out of order: it calls for help.
        b.Client.IsOut = true;
        (h.Distress, h.CanWarp) = (true, true);
        h.Frame();
        b.Client.Sent.Clear();
        h.Frame();
        b.Compare("out of order");
        On(EnbOwnEngine.Warp, Cockpit("RESCUE"));
        Warps("details");
        b.Client.IsOut = false;
        h.Distress = false;
        for (int i = 0; i < 3; i++) h.Frame();
        h.Says(2, 0, true);
        b.Client.Sent.Clear();
        b.Compare("in order again");

        EachArrangement(b, what => b.Compare(what));
        b.Client.Shown = Station();
        b.Step();
        Assert.Empty(engine.Elements);
        Assert.Empty(engine.Hits);
        b.Client.Shown = null;
        b.Compare("outside");
        b.PointAt(engine, EnbOwnEngine.Warp);
        Quiet(b);
        LeavesNothing(b, engine);
    }, scale, width, height);

    private sealed class Flies : IEnbAutopilot
    {
        public readonly List<string> Did = [];
        public bool IsAllowed { get; set; }
        public bool IsOn { get; set; }
        public bool CanStart { get; set; }
        public bool Start()
        {
            Did.Add("start");
            return IsOn = CanStart;
        }
        public void Stop()
        {
            Did.Add("stop");
            IsOn = false;
        }
        bool IEnbOwnPilot.WarpPressed() => false;
        bool IEnbOwnPilot.StopPressed() => false;
        void IEnbOwnPilot.ServerSaid(int kind, ReadOnlySpan<byte> text) { }
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheAutopilotAndTheMeterHaveRoundButtons(double scale, int width, int height) => With(b =>
    {
        using var h = new Helm(b);
        var engine = h.Engine;
        var pilot = new Flies();
        bool has = false, shows = false;
        (engine.HasMeter, engine.ShowsMeter, engine.ToggleMeter) = (() => has, () => shows, () => shows = !shows);
        int bare = engine.Elements.Count();
        void Looks(int part, string letter, EnbRgb colour, bool down, bool lit)
        {
            b.Compare("(today's)", 0, engine.Elements.Count() - bare);
            var place = engine.Hits.Single(x => x.Part == part).Bounds;
            NextFixed.Is(place);
            var model = engine.Elements.OfType<EnbOwnModel>().Single(m => Both.Near(m.Bounds, place));
            Assert.Same(b.Desk.Models["tsi01a_short", "BANK_0"], model.Art);
            Assert.Equal((down ? EnbOwnModel.Dim : null, lit), (model.Colour, model.Lit));
            var text = engine.Elements.OfType<EnbInterfaceTextElement>().Single(t => place.Contains(t.Bounds.Center));
            var expected = new EnbModernTextSlot();
            var image = b.Desk.Font!.Render(expected, letter, (float)(12 * Math.Max(1, b.Desk.Size.Height / 760) * scale), colour)!;
            Assert.True(text.Texture!.Pixels.Span[..(image.Width * image.Height)].SequenceEqual(image.Pixels.Span[..(image.Width * image.Height)]), $"{letter} {colour}");
        }
        h.Says(2, 0, true);
        // Without them there is nothing.
        b.Compare("alone");
        b.Client.OwnPilot = pilot;
        b.Step();
        Assert.Equal(bare, engine.Elements.Count());
        EnbRgb white = new(1, 1, 1), grey = new(.5f, .5f, .5f), yellow = new(1, 1, .1f);
        // The pilot cannot start.
        pilot.IsAllowed = true;
        b.Step();
        Looks(EnbOwnEngine.Autopilot, "A", grey, false, false);
        b.PointAt(engine, EnbOwnEngine.Autopilot);
        Looks(EnbOwnEngine.Autopilot, "A", grey, false, true);
        Assert.Equal("Turn on autopilot.", engine.Tip);
        // It can: with the release over it.
        pilot.CanStart = true;
        b.Step();
        Looks(EnbOwnEngine.Autopilot, "A", white, false, true);
        b.Press(1);
        Looks(EnbOwnEngine.Autopilot, "A", white, true, false);
        b.Point(new(1, 1));
        b.Press(1, true);
        b.PointAt(engine, EnbOwnEngine.Autopilot);
        b.Press(2);
        b.Press(2, true);
        Assert.Empty(pilot.Did);
        b.Press(1);
        Assert.Empty(pilot.Did);
        b.Press(1, true);
        Assert.Equal(["start"], pilot.Did);
        Looks(EnbOwnEngine.Autopilot, "A", yellow, true, false);
        b.Point(new(1, 1));
        b.PointAt(engine, EnbOwnEngine.Autopilot);
        Assert.Equal("Turn off autopilot.", engine.Tip);
        // It lets go of the ship with the press, and that does not start it again.
        b.Press(1);
        Assert.Equal(["start", "stop"], pilot.Did);
        b.Press(1, true);
        Assert.Equal(["start", "stop"], pilot.Did);
        Looks(EnbOwnEngine.Autopilot, "A", white, false, false);
        // The meter.
        pilot.IsAllowed = false;
        has = true;
        b.Point(new(1, 1));
        Looks(EnbOwnEngine.Meter, "D", white, false, false);
        b.PointAt(engine, EnbOwnEngine.Meter);
        Assert.Equal("Show damage meter.", engine.Tip);
        b.Press(1);
        Assert.False(shows);
        b.Press(1, true);
        Assert.True(shows);
        b.Point(new(1, 1));
        b.PointAt(engine, EnbOwnEngine.Meter);
        b.Step();
        Looks(EnbOwnEngine.Meter, "D", yellow, true, false);
        Assert.Equal("Hide damage meter.", engine.Tip);
        b.Press(2);
        b.Press(2, true);
        Assert.True(shows);
        b.Press(1);
        b.Press(1, true);
        Assert.False(shows);
        // Both, wherever the bar stands.
        pilot.IsAllowed = true;
        b.Point(new(1, 1));
        EachArrangement(b, _ =>
        {
            b.Step();
            Looks(EnbOwnEngine.Autopilot, "A", white, false, false);
            Looks(EnbOwnEngine.Meter, "D", white, false, false);
        });
        Quiet(b);
        LeavesNothing(b, engine);
        Assert.Equal("", h.Sent());
        b.Client.OwnPilot = null;
        Assert.True(typeof(IEnbAutopilot).IsAssignableFrom(typeof(EnbNextAutopilot)));
    }, scale, width, height);
}
