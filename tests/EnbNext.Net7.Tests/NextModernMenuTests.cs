using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;
using Rect = EnbNext.Presentation.EnbUiRect;

namespace EnbNext.Net7.Tests;

/// <summary>The menu at the mouse, the tooltips and the cards of the Modern UI on the ported client, beside the earlier client's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextModernMenuTests : IDisposable
{
    private readonly IEnbModernTextRenderer? _font = EnbModernText.Renderer;
    private readonly EnbMouseHandler? _mouseBefore = EnbInputHandlers.Mouse;
    private readonly EnbKeyboardHandler? _keysBefore = EnbInputHandlers.Keyboard;
    private static readonly SdlModernTextRenderer s_font = new();
    private readonly Mouse _mouse = new();
    private readonly Keys _keys = new();
    private readonly List<string> _sounds = [];
    private Exception? _fault;
    private uint _now = 1000;

    public NextModernMenuTests()
    {
        EnbModernText.Renderer = s_font;
        EnbOwnInterface.Failed = (_, fault) => _fault = fault;
    }

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        EnbOwnInterface.Failed = null;
        EnbModernText.Renderer = _font;
        EnbInputHandlers.Mouse = _mouseBefore;
        EnbInputHandlers.Keyboard = _keysBefore;
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public float X, Y;
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Keys : EnbKeyboardHandler
    {
        public bool Alt;
        public override void Destroy() { }
        public override bool Query(int key, int withModifiers) => key == 0x12 && Alt;
        public override bool SetRepeat(bool on) => false;
    }

    private sealed class Under(EnbOwnDesk desk) : EnbOwnWindow(desk)
    {
        public readonly List<string> Did = [];
        public readonly Dictionary<int, EnbTooltipCard> Cards = [];
        public string TipOfTwo = "two";
        public override string Name => "Under";
        protected override void Build()
        {
            Place(Body, 0, new(100, 100, 400, 400));
            Place(1, 0, new(110, 110, 80, 80), "A tooltip");
            Place(1, 1, new(210, 110, 80, 80), TipOfTwo);
            Place(1, 2, new(310, 110, 80, 80));
            Place(1, 3, new(310, 210, 80, 80), "");
        }

        protected override void Click(int part, int index, bool right) => Did.Add($"click {part}/{index}");
        protected override EnbTooltipCard? CardOf(int part, int index) => part == 1 && Cards.TryGetValue(index, out var card) ? card : null;
    }

    private void With(Action<EnbOwnDesk, Under> work, double scale = 1) => EnbInstalledInterfaceRig.With(rig =>
    {
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.Keyboard = _keys;
        using var desk = new EnbOwnDesk(rig.Assets.Dx8!) { Scale = scale, Sound = _sounds.Add, Clock = () => _now };
        var under = new Under(desk);
        under.Open();
        work(desk, under);
    });

    private void Point(EnbOwnDesk desk, double x, double y) => (_mouse.X, _mouse.Y) = ((float)(x / desk.Size.Width), (float)(y / desk.Size.Height));

    private void Frame()
    {
        EnbOwnInterface.Draw(null!);
        Assert.Null(_fault);
    }

    private bool Put(ushort key, ushort flags = 0) => EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = _mouse.X, Y = _mouse.Y });

    private static void Same(IReadOnlyList<EnbInterfaceTextElement> there, IReadOnlyList<EnbInterfaceTextElement> here, string what)
    {
        Assert.True(there.Count == here.Count, $"{what}: today {there.Count}, here {here.Count}");
        for (int i = 0; i < here.Count; i++)
        {
            Assert.Equal((there[i].Bounds, there[i].Clip, there[i].Opacity, there[i].Brightness, there[i].Fill), (here[i].Bounds, here[i].Clip, here[i].Opacity, here[i].Brightness, here[i].Fill));
            Assert.True(there[i].Texture.Pixels.Span.SequenceEqual(here[i].Texture.Pixels.Span), $"{what}, element {i}: another picture");
        }
    }

    /// <summary>The loading map stands: what lies at the mouse or is about the sector closes; the others are there again, and a press before it does nothing any more.</summary>
    [InstalledRetailFact]
    public void WhatIsAboutTheSectorEndsWithIt() => With((desk, under) =>
    {
        Point(desk, 150, 150);
        Frame();
        Assert.Equal((1, 0), under.Hover);
        EnbOwnWindow[] ends = [desk.Menu, desk.Details, desk.Abilities, desk.Dragged, desk.DraggedShortcut, new EnbOwnCircleChoice(desk)];
        Assert.True(Put(1));
        Assert.Same(under, desk.Holder);
        foreach (var one in ends) Assert.True(one.Open());
        var waiting = new EnbInitializationView();
        EnbOwnInterface.Draw(waiting);
        Assert.Null(_fault);
        foreach (var one in ends) Assert.False(one.IsOpen, one.Name);
        Assert.True(under.IsOpen);
        Assert.Equal((null, default, default), (desk.Holder, under.Held, under.Hover));
        // One that opens while the client loads is for the next sector.
        Assert.True(ends[1].Open());
        EnbOwnInterface.Draw(waiting);
        Assert.True(ends[1].IsOpen);
        ends[1].Close();
        Assert.True(Put(1, 0x1000));
        Frame();
        Assert.Empty(under.Did);
        Assert.Equal((1, 0), under.Hover);
        EnbOwnInterface.Draw(waiting);
        Assert.Equal(default, under.Hover);
    });

    // ---- the menu

    private static List<EnbModernMenuItem> Entries(List<string> ran, bool ticked) =>
    [
        new("First", () => ran.Add("first")),
        EnbModernMenuItem.Heading("A part of it"),
        new("Off", () => ran.Add("off"), Enabled: false),
        new("Ticked", () => ran.Add("ticked")) { Checked = ticked },
        new("More", Children: [new("Inner one", () => ran.Add("inner")), new("Deeper", Children: [new("Deepest and longest of them all", () => ran.Add("deepest"))])]),
    ];

    [InstalledRetailTheory]
    [InlineData(1, false)]
    [InlineData(1.25, true)]
    public void TheMenuShowsAndDoesWhatTodaysDoes(double scale, bool upward) => With((desk, _) =>
    {
        List<string> ran = [];
        bool ticked = false;
        List<EnbModernMenuItem> Here() => [new("Tick", () => ticked = !ticked) { Checked = ticked }, .. Entries(ran, ticked)];
        var random = new Random(5);
        int seen = 0, levels = 0;
        for (int round = 0; round < 160; round++)
        {
            var at = new EnbUiPoint(random.NextDouble() * desk.Size.Width, random.NextDouble() * desk.Size.Height);
            Point(desk, at.X, at.Y);
            _sounds.Clear();
            desk.Menu.Show("owner", round % 2 == 0 ? "Heading" : null, Here(), at, upward, null, Here);
            for (int move = 0; move < 12; move++)
            {
                Frame();
                if (!desk.Menu.IsOpen) break;
                NextFixed.Window($"round {round}, move {move}", desk.Menu);
                seen++;
                var entries = desk.Menu.Entries.ToList();
                levels = Math.Max(levels, entries.Count);
                // Onto one of the entries, and sometimes a press on it.
                var to = random.Next(5) == 0 ? new EnbUiPoint(3, 3) : entries[random.Next(entries.Count)].Bounds.Center;
                Point(desk, to.X, to.Y);
                var point = desk.Pointer;
                Frame();
                if (random.Next(3) != 0 || !desk.Menu.Entries.Any(e => e.Bounds.Contains(point))) continue;
                Assert.True(Put(1));
                Assert.True(Put(1, 0x1000));
                NextFixed.Is(ran.Count, ticked);
            }
            if (desk.Menu.IsOpen) desk.Menu.Close();
            NextFixed.Is((object)_sounds);
        }
        NextFixed.Is((object)ran);
        Assert.True(seen > 150 && levels == 9 && ran.Distinct().Count() == 4, $"{seen} {levels} {string.Join(' ', ran.Distinct())}");
    }, scale);

    [InstalledRetailFact]
    public void APressBesideTheMenuShutsItAndGoesOn() => With((desk, under) =>
    {
        var ran = new List<string>();
        var button = new Rect(110, 110, 80, 80);
        Point(desk, 150, 150);
        Frame();
        desk.Menu.Show("help", "Help", Entries(ran, false), new(600, 300), false, button);
        Assert.Equal(("help", true), (desk.Menu.Owner, desk.Menu.IsOpen));
        Assert.Equal(["SR_scifielectronic40.wav"], _sounds);
        Frame();
        // On what lies there: shut, and that one gets its click.
        Point(desk, 350, 150);
        Assert.True(Put(1));
        Assert.False(desk.Menu.IsOpen);
        Assert.Null(desk.Menu.Owner);
        Put(1, 0x1000);
        Assert.Equal(["click 1/2"], under.Did);
        Assert.Equal("SR_scifielectronic42.wav", _sounds[^1]);
        // On the button that opened it: shut, and no more.
        desk.Menu.Show("help", "Help", Entries(ran, false), new(600, 300), false, button);
        Frame();
        Point(desk, 150, 150);
        Assert.True(Put(1));
        Assert.True(Put(1, 0x1000));
        Assert.Equal((false, 1), (desk.Menu.IsOpen, under.Did.Count));
        // On the client's side: shut, and the press is the client's.
        desk.Menu.Show("help", "Help", Entries(ran, false), new(600, 300));
        Frame();
        Point(desk, 900, 700);
        Assert.False(Put(1));
        Assert.False(desk.Menu.IsOpen);
        Assert.False(Put(1, 0x1000));
        // Over it the wheel and the other buttons do nothing, and are nobody else's.
        desk.Menu.Show("help", "Help", Entries(ran, false), new(120, 120));
        Point(desk, 130, 150);
        Frame();
        Assert.True(EnbOwnInterface.HasMouse);
        Assert.True(Put(0x101) && Put(2) && Put(2, 0x1000) && desk.Menu.IsOpen);
        Assert.Empty(ran);
        // Escape shuts it, and the window under it stays.
        _sounds.Clear();
        Assert.False(Put('B'));
        Assert.True(Put(0x1B));
        Assert.Equal((false, true), (desk.Menu.IsOpen, under.IsOpen));
        Assert.Equal(["SR_scifielectronic42.wav"], _sounds);
        Assert.True(Put(0x1B, 0x1000));
        // Another program in front.
        desk.Menu.Show("help", "Help", Entries(ran, false), new(120, 120));
        desk.LeftTheFront();
        Assert.False(desk.Menu.IsOpen);
        desk.LeftTheFront();
        // Without entries there is no menu.
        desk.Menu.Show("help", "Help", [], new(120, 120));
        Assert.False(desk.Menu.IsOpen);
    });

    [InstalledRetailFact]
    public void AnEntryMayOpenAnotherMenuAndTheMenuStaysOnTop() => With((desk, under) =>
    {
        desk.Menu.Show("one", null, [new("Next", () => desk.Menu.Show("two", null, [new("Last", under.Close)], new(700, 300)))], new(600, 300));
        Frame();
        under.Open(); // a window that comes to the front stays under the menu
        Frame();
        Assert.True(Put(0x1B));
        Put(0x1B, 0x1000);
        Assert.Equal((false, true), (desk.Menu.IsOpen, under.IsOpen)); // so Escape is the menu's
        // Opened under the mouse, that entry has its light at once, although the mouse has not moved since the last menu.
        EnbModernMenuItem[] three = [new("One", () => { }), new("Two", () => { }), new("Three", () => { })];
        Point(desk, 5, 5);
        desk.Menu.Show("light", null, three, new(600, 300));
        Frame();
        double row = desk.Menu.Entries.ElementAt(1).Bounds.Y - desk.Menu.Entries.First().Bounds.Y;
        var on = desk.Menu.Entries.First().Bounds.Center;
        desk.Menu.Close();
        for (int up = 0; up < 3; up++)
        {
            var at = new EnbUiPoint(600, 300 - up * row);
            Point(desk, on.X, on.Y);
            desk.Menu.Show("light", null, three, at);
            Frame();
            var lit = desk.Menu.Shown.Select(e => e.Bounds).ToList();
            var here = desk.Menu.Entries.ElementAt(up).Bounds;
            Assert.True(here.Contains(on));
            Assert.Contains(lit, b => b.Contains(on) && b.Height < row * 1.5 && b.Width > here.Width * .8);
            desk.Menu.Close();
        }

        desk.Menu.Show("one", null, [new("Next", () => desk.Menu.Show("two", null, [new("Last", under.Close)], new(700, 300)))], new(600, 300));
        Frame();
        var entry = desk.Menu.Entries.Single().Bounds.Center;
        Point(desk, entry.X, entry.Y);
        Put(1);
        Put(1, 0x1000);
        Assert.Equal(("two", true), (desk.Menu.Owner, desk.Menu.IsOpen));
        Frame();
        // Over the window: the menu lies in front of it.
        desk.Menu.Show("three", null, [new("Shuts it", under.Close)], new(150, 150));
        under.Open();
        Frame();
        entry = desk.Menu.Entries.Single().Bounds.Center;
        Point(desk, entry.X, entry.Y);
        Frame();
        Assert.Equal((0, 0), under.Hover);
        Put(1);
        Assert.Equal((false, false), (desk.Menu.IsOpen, under.IsOpen));
        Assert.Empty(under.Did);
    });

    // ---- the tooltips

    private static EnbTooltipCard Card(int n) => new("An item with a name that takes two lines, number " + n)
    {
        TitleColor = new(1, .5f, 0), Subtitle = "Device, level 5", Footer = "Click to look at it",
        Icon = EnbModernIcons.Cross(32, new(1, 0, 0)), IconFrame = n % 2 == 0 ? EnbModernIcons.Button(40, 40, false) : null,
        Sections = [new("Attributes") { Rows = [new("Range", "1.5K"), new("A label that is far too long for its half of the row it stands in", "12")] }, new("") { Text = string.Join(' ', Enumerable.Repeat("description", 30)) }],
        Compare = n % 3 == 0 ? [new("Worn") { Sections = [new("Attributes") { Rows = [new("Range", "1.2K")] }] }] : [],
    };

    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void ATooltipIsTodays(double scale) => With((desk, under) =>
    {
        var random = new Random(9);
        string[] texts = ["Close", "A title\nand under it a text that is so long that it does not fit on one line, whatever the size of the letters may be", "one\\ntwo", "\n\nempty first", string.Join('\n', Enumerable.Range(0, 30)), "Left-click.\nRight-click."];
        int cards = 0;
        Delay(0);
        for (int round = 0; round < 60; round++)
        {
            under.Cards.Clear();
            if (round % 2 == 0) under.Cards[1] = Card(round);
            under.TipOfTwo = texts[random.Next(texts.Length)];
            under.Dirty();
            Point(desk, 700 / scale, 30);
            Frame();
            Point(desk, 210 + random.NextDouble() * 70, 110 + random.NextDouble() * 70);
            Frame();
            Frame();
            Assert.Equal((1, 1), under.Hover);
            var shown = desk.Tooltip.Shown!.Value;
            bool card = under.Cards.ContainsKey(1);
            AtThePointer(shown.Bounds, card, desk);
            Assert.Equal(new Rect(0, 0, shown.Bounds.Width, shown.Bounds.Height), shown.Panel.Bounds);
            NextFixed.Shown($"round {round}", [shown.Panel.Texture, .. shown.Lines.Select(static l => (object?)(l.Bounds, l.Clip, l.Opacity, l.Brightness, l.Fill, l.Texture))]);
            if (card) cards++;
        }
        Assert.Equal(30, cards);
        // In the middle, at each edge and in each corner, a text and a card.
        var small = new EnbModernTooltip();
        Assert.True(small.Lay(new EnbTooltipCard("Small") { Subtitle = "one more" }, "", desk.Size, desk.Scale, s_font));
        foreach (double across in new[] { 0, .4, 1 })
            foreach (double down in new[] { 0, .02, .5, 1 })
                foreach (bool withCard in new[] { false, true })
                {
                    Point(desk, across * (desk.Size.Width - 1), down * (desk.Size.Height - 1));
                    var at = small.PlaceFor(desk.Pointer, null, withCard, desk.Size, desk.Scale);
                    AtThePointer(new(at.X, at.Y, small.Width, small.Height), withCard, desk);
                }

        Point(desk, 240, 140);
        // In a fixed place: in each quarter of the screen, and partly beyond its edges.
        foreach (var area in new Rect[] { new(20, 30, 200, 100), new(desk.Size.Width - 240, 30, 200, 100), new(20, desk.Size.Height - 130, 200, 100), new(desk.Size.Width - 240, desk.Size.Height - 130, 200, 100), new(-90, -40, 100, 60), new(desk.Size.Width - 10, desk.Size.Height - 10, 100, 60) })
        {
            desk.TooltipArea = area;
            Frame();
            var now = desk.Tooltip.Shown!.Value.Bounds;
            NextFixed.Is(now, area, desk.Size, now);
        }

        desk.TooltipArea = EnbTooltipPlace.DefaultArea(desk.Size);
        Frame();
        NextFixed.Is(desk.TooltipArea.Value, desk.Tooltip.Shown!.Value.Bounds);
    }, scale);

    // Its lower edge two pixels below the tip and its left one where retail has it; without room above it is pushed back on the screen as in retail, and a card goes below the pointer.
    private static void AtThePointer(EnbUiRect tooltip, bool card, EnbOwnDesk desk)
    {
        var (tip, screen, scale) = (desk.Pointer, desk.Size, desk.Scale);
        double sx = screen.Width / 640, sy = screen.Height / 480, top = tip.Y + 2 / scale - tooltip.Height, low = screen.Height - 5 * sy - tooltip.Height;
        double x = Math.Max(5 * sx, Math.Min(tip.X - 3 * sx, screen.Width - 5 * sx - tooltip.Width));
        double y = top >= 5 * sy ? Math.Min(top, low) : card ? tip.Y + 24 * Math.Max(.75, screen.Height / 1080) : 5 * sy;
        Assert.True(Math.Abs(tooltip.X - x) * scale <= .51 && Math.Abs(tooltip.Y - y) * scale <= .51, $"{tooltip}, not at {x} {y}, for {tip} on {screen}");
        Assert.True(tooltip.X >= 0 && tooltip.Y >= 0 && tooltip.Right <= screen.Width && tooltip.Bottom <= screen.Height, $"{tooltip} on {screen}");
    }

    private static unsafe void Delay(float option) => EnbClientStart.Options!.FindFloat("Interface_Tooltip_Delay"u8)->Value = option;

    /// <summary>The wait is the one of the client's own tooltips: 12 ms for each step of the option, and none with its slider at the left end. A mouse that only comes by brings none, whatever the option is.</summary>
    [InstalledRetailTheory]
    [InlineData(0, 0)]
    [InlineData(1, 12)]
    [InlineData(50, 600)]
    [InlineData(99, 1188)]
    public void TheWaitIsThatOfTheOption(float option, uint wait) => With((desk, under) =>
    {
        bool There() => desk.Tooltip.Shown is not null;
        Delay(option);
        foreach (double x in new[] { 150d, 250d }) // from one to the next the same again
        {
            for (int i = 0; i < 5; i++)
            {
                Point(desk, x - 20 + i, 150);
                Frame();
                Assert.False(There());
            }

            Frame(); // it stands still
            Assert.Equal(wait == 0, There());
            if (wait == 0) continue;
            _now += wait - 1;
            Frame();
            Assert.False(There());
            _now++;
            Frame();
            Assert.True(There());
        }

        // Another option holds with the next place.
        Delay(0);
        Point(desk, 150, 150);
        Frame();
        Frame();
        Assert.True(There());
    });

    [InstalledRetailFact]
    public void ATooltipComesAfterAWhileAndAtOnceWithAlt() => With((desk, under) =>
    {
        void On(double x, double y)
        {
            Point(desk, x, y);
            Frame(); // the window sees the mouse
            Frame(); // and the tooltip lies over it
        }

        bool There() => desk.Tooltip.Shown is not null;
        Delay(50);
        On(150, 150);
        Assert.False(There());
        _now += 599;
        Frame();
        Assert.False(There());
        On(151, 151); // the same place: the time goes on
        _now += 1;
        Frame();
        Assert.True(There());
        Assert.False(desk.Tooltip.Contains(new(151, 151)));
        On(250, 150); // another one begins anew
        Assert.False(There());
        _now += 600;
        Frame();
        Assert.True(There());
        // Not on a place without a word, not on an empty one, not beside the window.
        foreach (var (x, y) in new[] { (350d, 150d), (350d, 250d), (900d, 700d) })
        {
            On(x, y);
            _now += 5000;
            Frame();
            Assert.False(There());
        }
        // Alt shows it at once, and it stays when Alt is let go of.
        On(150, 150);
        Assert.False(There());
        _keys.Alt = true;
        Frame();
        Assert.True(There());
        _keys.Alt = false;
        Frame();
        Assert.True(There());
        On(250, 150);
        Assert.False(There());
        // Gone with a press, back when the mouse has moved and waited.
        _now += 600;
        Frame();
        Assert.True(There());
        Put(1);
        Frame();
        Assert.False(There());
        Put(1, 0x1000);
        _now += 5000;
        Frame();
        Assert.False(There());
        On(251, 150);
        _now += 600;
        Frame();
        Assert.True(There());
        // Not while a menu is open, and not when its window has gone.
        desk.Menu.Show("a", null, [new("b", () => { })], new(700, 300));
        Frame();
        Assert.False(There());
        desk.Menu.Close();
        On(150, 150);
        _now += 600;
        Frame();
        Assert.True(There());
        EnbOwnInterface.Close(under); // as a fault does it, without a word to the desk
        Frame();
        Assert.False(There());
        // Escape is not for the tooltip.
        Assert.False(Put(0x1B));
        // A window that is opened again is said something about, although nobody opened the tooltip.
        under.Open();
        On(150, 150);
        _now += 600;
        Frame();
        Assert.True(There());
    });

    [InstalledRetailFact]
    public void QuietFramesWithAMenuOrATooltipMakeNothing() => With((desk, under) =>
    {
        under.Cards[1] = Card(3);
        Delay(0);
        foreach (double x in new[] { 150d, 250d })
        {
            Point(desk, x, 150);
            for (int i = 0; i < 5; i++) Frame();
            Assert.NotNull(desk.Tooltip.Shown);
            EnbAllocations.None(300, () => EnbOwnInterface.Draw(null!));
            Assert.NotNull(desk.Tooltip.Shown);
        }
        desk.Menu.Show("a", "Menu", Entries([], true), new(600, 300));
        for (int i = 0; i < 5; i++) Frame();
        EnbAllocations.None(300, () => EnbOwnInterface.Draw(null!));
        Assert.True(desk.Menu.IsOpen && desk.Menu.Shown.Count > 10);
    });
}
