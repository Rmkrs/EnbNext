using EnbNext.Host.Sdl;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>"UI Scale": what the player chooses comes on top of the size that Next's own has by itself on his screen, and nothing becomes larger than the screen by it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextUiScaleTests : IDisposable
{
    private static readonly SdlModernTextRenderer s_font = new();
    private readonly IEnbModernTextRenderer? _font = EnbModernText.Renderer;
    private readonly EnbMouseHandler? _mouseBefore = EnbInputHandlers.Mouse;
    private Exception? _fault;

    public NextUiScaleTests()
    {
        EnbModernText.Renderer = s_font;
        EnbInputHandlers.Mouse = new Mouse();
        EnbOwnInterface.Failed = (_, fault) => _fault = fault;
    }

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        EnbOwnInterface.Failed = null;
        EnbModernText.Renderer = _font;
        EnbInputHandlers.Mouse = _mouseBefore;
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (0, 0);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Own(EnbOwnDesk desk, double wide, double high) : EnbOwnWindow(desk)
    {
        public double Seen, More;
        public int Builds;
        public override string Name => "Own";
        protected override void Build()
        {
            (Seen, Builds) = (Unit, Builds + 1);
            PlaceAt((wide + More) * Unit, high * Unit, 0, 0);
            Place(Body, 0, Bounds);
        }
    }

    private static void With(Action<EnbOwnDesk> work) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var desk = new EnbOwnDesk(rig.Assets.Dx8!);
        work(desk);
    });

    private void Choose(EnbOwnDesk desk, double scale)
    {
        (desk.Scale, desk.Factor) = (scale, scale);
        EnbOwnInterface.Draw(null!);
        Assert.Null(_fault);
    }

    [InstalledRetailTheory]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void ThePercentageTimesWhatItIsByItself(double scale) => With(desk =>
    {
        var window = new Own(desk, 300, 200);
        window.Open();
        Choose(desk, 1);
        double unit = desk.Unit, zoom = desk.Zoom, wide = window.Bounds.Width;
        Choose(desk, scale);
        Assert.Equal(scale * unit, desk.Unit * scale, 9);
        // The parts that always stand there need a room of 820 x 608.
        double most = Math.Min(desk.Size.Width * scale / 820, desk.Size.Height * scale / 608);
        Assert.Equal(Math.Max(zoom, Math.Min(scale * zoom, most)), desk.Zoom * scale, 9);
        Assert.Equal(scale * wide, window.Bounds.Width * scale, 9);
        // The system's own scale is no choice: it only is the least.
        desk.Factor = 1;
        Assert.Equal(Math.Max(.75, desk.Size.Height / 1080), desk.Unit);
        Assert.Equal(Math.Max(1, desk.Size.Height / 760), desk.Zoom);
    });

    [InstalledRetailFact]
    public void AWindowWithoutRoomIsAsLargeAsHas() => With(desk =>
    {
        Choose(desk, 1);
        // By itself it has two thirds of the width of the screen.
        double units = desk.Size.Width / desk.Unit;
        var window = new Own(desk, units * 2 / 3, 100);
        window.Open();
        Choose(desk, 1.25);
        Assert.Equal(desk.Unit, window.Seen);
        Choose(desk, 2);
        Assert.InRange(window.Bounds.Width, desk.Size.Width * .98, desk.Size.Width);
        Assert.True(window.Seen < desk.Unit);
        Choose(desk, 1.25);
        Assert.Equal(desk.Unit, window.Seen);
        // One that had no room before is as it was.
        window.Close();
        var vast = new Own(desk, units * 1.5, 100);
        vast.Open();
        Choose(desk, 1);
        double was = vast.Bounds.Width;
        Choose(desk, 2);
        Assert.Equal(was, vast.Bounds.Width * 2, 6);
    });

    /// <summary>How small it has to be is looked for only when its size is another one: each other size makes all of its texts anew. With less in it it is as large as chosen again.</summary>
    [InstalledRetailFact]
    public void AWindowWithoutRoomIsLaidOutOnce() => With(desk =>
    {
        Choose(desk, 1);
        double units = desk.Size.Width / desk.Unit;
        var window = new Own(desk, units * .3, 100) { More = units * .4 };
        window.Open();
        Choose(desk, 2);
        var (seen, bounds, builds) = (window.Seen, window.Bounds, window.Builds);
        Assert.True(seen < desk.Unit);
        for (int i = 0; i < 3; i++) window.LayOut();
        Assert.Equal((seen, bounds, builds + 3), (window.Seen, window.Bounds, window.Builds));
        window.More = 0;
        window.LayOut();
        Assert.Equal((desk.Unit, units * .3 * desk.Unit), (window.Seen, window.Bounds.Width));
        window.More = units * .4;
        window.LayOut();
        Assert.Equal((seen, bounds), (window.Seen, window.Bounds));
    });

    /// <summary>On each screen and with each choice none of the parts that always stand there lies over another at its first place, with a whole group, buffs, a skill of the target, the meter of six and the panel with six of the player's characters; and what the player has put somewhere himself stays on the screen, and comes back to where he put it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("")]
    [InlineData("ActionBar/Rows=3+3 Utility/Vertical")]
    [InlineData("ActionBar/Rows=3+3")]
    [InlineData("ActionBar/Rows=1")]
    [InlineData("ActionBar/Rows=6+6")]
    [InlineData("ModernGroup/NameBeside")]
    public void NothingLiesOverAnother(string options) => InEditMode((client, things) =>
    {
        var (desk, surface) = (things.Desk, client.Surface);
        foreach (string option in options.Split(' ', StringSplitOptions.RemoveEmptyEntries)) desk.Layout!.SetOption(option, true);
        var alts = new Alts();
        things.Modern!.Screen!.Group.Circles = () => alts;
        using var panel = new EnbOwnMyCharacters(desk, new Six(), static () => true);
        panel.Step();
        var wrong = new List<string>();
        // The last ones are the small pictures of focus mode: 480 units high, and as wide as the screen's own shape.
        foreach (var (wide, high, small) in new[] { (1920, 1080, 0), (2560, 1440, 0), (3840, 2160, 0), (3440, 1440, 0), (1600, 1200, 0), (1280, 720, 0), (512, 288, .6), (384, 216, .45), (688, 288, .6) })
            foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
            {
                if (small > 0 && scale > 1) break; // the choice is not for them
                alts.Count = small > 0 ? 3 : EnbOwnGroup.Most;
                On(client, wide, high, scale, small);
                var parts = Parts(things);
                string where = $"{wide} x {high} at {scale * 100:0}%: ";
                Assert.True(parts.Count >= 10 && parts.ContainsKey(nameof(EnbUiGroup.Multibox)), where + string.Join(", ", parts.Keys));
                foreach (var (name, its) in parts)
                {
                    if (its.Find(r => r.X < -1 || r.Y < -1 || r.Right > desk.Size.Width + 1 || r.Bottom > desk.Size.Height + 1) is { Width: > 0 } far) wrong.Add(where + name + " is beyond the screen: " + Shown(far));
                    // In the small ones a whole group has no room beside the rest: the frame of the player, the chat and the meter stand free there, and a whole meter has none beside the chat over twelve slots in a row, nor beside a group with the names at its side.
                    double near = small > 0 ? 3 : 1;
                    foreach (var (other, theirs) in parts)
                        if (string.CompareOrdinal(name, other) < 0 && (small == 0 || !(options.Contains("Rows=1") && name == "Chat" && other == "DamageMeter" || options.Contains("NameBeside") && name == "DamageMeter" && other == "ModernGroup") && name != "Circles" && other != "Circles" && (IsFree(name) || IsFree(other))) && its.Exists(r => theirs.Exists(at => r.X < at.Right - near && at.X < r.Right - near && r.Y < at.Bottom - near && at.Y < r.Bottom - near))) wrong.Add(where + name + " " + Shown(All(its)) + " and " + other + " " + Shown(All(theirs)));
                }

                if ((scale > 1 || small > 0) && parts["Chat"][0].Height < (small > 0 ? 80 : 100) * desk.Zoom) wrong.Add(where + "the chat has no lines: " + Shown(parts["Chat"][0]));
                static bool IsFree(string part) => part is "Chat" or "PlayerFrame" or "DamageMeter";
                string Shown(EnbUiRect r) => $"{r.X / desk.Zoom:0},{r.Y / desk.Zoom:0} {r.Width / desk.Zoom:0}x{r.Height / desk.Zoom:0}";
            }

        panel.Close();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    });

    // As many characters as a group has.
    private sealed class Six : IEnbOwnCharacters
    {
        public bool IsShown => true;
        public string Title => "My group";
        public IReadOnlyList<EnbOwnCharacterRow> Rows { get; } = [.. Enumerable.Range(1, 6).Select(static i => new EnbOwnCharacterRow("Character " + i, "Online"))];
        public int Version => 1;
        public IReadOnlyList<string> Groups => [];
        public int Chosen => 0;
        public void Start(int row) { }
        public void Invite(int row) { }
        public void Quit(int row) { }
        public void Choose(int group) { }
        public void LookForGroups() { }
        public void Claim() { }
    }

    private sealed class Alts : IEnbNextCircles
    {
        public int Count { get; set; } = EnbOwnGroup.Most;
        public EnbRemoteShortcutMember[] Members => [];
        public void Bind(string key, int circle, int place) { }
        public void Ask(uint avatar, int place) { }
    }

    private static EnbUiRect All(List<EnbUiRect> its) => its.Aggregate(static (a, b) => a.Union(b));

    private static void Turns(Whole client, int count = 6)
    {
        for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
    }

    private static void On(Whole client, int wide, int high, double scale, double small = 0)
    {
        (client.Surface.Size, client.Surface.High) = (wide, high);
        client.Host.Window.Change(p => p with { UiScale = scale });
        client.Surface.UiScale = small > 0 ? small : scale;
        Turns(client);
    }

    /// <summary>What the player has put somewhere himself stays there and on the screen when it becomes larger, goes with his mouse then as it does without a scale, and is where it was when he takes the scale back. That holds too for a part that had made way for another one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThePlayerHasPutSomewhereStays() => InEditMode((client, things) =>
    {
        var (desk, layout) = (things.Desk, things.Desk.Layout!);
        layout.Create("Own", false);
        EnbUiRect At(EnbUiGroup part)
        {
            var its = new List<EnbUiRect>();
            desk.LookAtParts((of, bounds) => { if (of == part) its.Add(layout.Apply(part, bounds)); });
            var all = All(its);
            return new(all.X * desk.Scale, all.Y * desk.Scale, all.Width * desk.Scale, all.Height * desk.Scale);
        }

        void Same(EnbUiRect expected, EnbUiRect now)
            => Assert.True(Math.Abs(expected.X - now.X) < 1.5 && Math.Abs(expected.Y - now.Y) < 1.5 && Math.Abs(expected.Width - now.Width) < 1.5 && Math.Abs(expected.Height - now.Height) < 1.5, $"{now}, and not {expected}");

        On(client, 1920, 1080, 1);
        layout.Set(EnbUiGroup.PlayerFrame, new(-.15, -.68, 1));
        layout.Set(EnbUiGroup.ModernGroup, new(-.8, .3, 1));
        layout.Set(EnbUiGroup.TargetFrame, new(-.3, -.9, 1.5));
        Turns(client);
        EnbUiGroup[] put = [EnbUiGroup.PlayerFrame, EnbUiGroup.ModernGroup, EnbUiGroup.TargetFrame];
        var first = put.Select(At).ToArray();
        foreach (double scale in new[] { 1.25, 1.5, 2 })
        {
            On(client, 1920, 1080, scale);
            for (int i = 0; i < put.Length; i++)
            {
                var now = At(put[i]);
                Assert.True(now.X >= -1 && now.Y >= -1 && now.Right <= 1921 && now.Bottom <= 1081, $"{put[i]} at {scale}: {now}");
                Assert.True(now.Width > first[i].Width * 1.2, $"{put[i]} at {scale}: {now}, was {first[i]}");
                // As near to the edges as before.
                Assert.True(Math.Abs(first[i].X / (1920 - first[i].Width) - now.X / (1920 - now.Width)) < .02 && Math.Abs(first[i].Y / (1080 - first[i].Height) - now.Y / (1080 - now.Height)) < .02, $"{put[i]} at {scale}: {now}, was {first[i]}");
            }
        }

        // Moved while it is larger.
        var large = At(EnbUiGroup.PlayerFrame);
        layout.Set(EnbUiGroup.PlayerFrame, layout.Placement(EnbUiGroup.PlayerFrame) with { X = layout.Placement(EnbUiGroup.PlayerFrame).X + .1 });
        Turns(client);
        Same(large with { X = large.X + 192 }, At(EnbUiGroup.PlayerFrame));
        On(client, 1920, 1080, 1);
        Assert.True(At(EnbUiGroup.PlayerFrame).X > first[0].X + 50);
        for (int i = 1; i < put.Length; i++) Same(first[i], At(put[i]));

        // The group stands beside the upright buttons, and is taken from there.
        layout.Set(EnbUiGroup.ModernGroup, EnbUiPlacement.Identity);
        layout.SetOption(EnbModernMeasures.MicroVerticalOption, true);
        Turns(client);
        var beside = At(EnbUiGroup.ModernGroup);
        Assert.True(beside.Right <= At(EnbUiGroup.Utility).X);
        layout.Set(EnbUiGroup.ModernGroup, layout.Placement(EnbUiGroup.ModernGroup) with { X = -.1 });
        Turns(client);
        Same(beside with { X = beside.X - 192 }, At(EnbUiGroup.ModernGroup));
    });

    /// <summary>What the player has put somewhere stands still while he plays: it has the same place with all its buffs and rows, as Edit mode shows it, and with none. Nor does the stopwatch move for what he does with the clock.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void NothingMovesInPlay(double scale) => InEditMode((client, things) =>
    {
        var (desk, layout) = (things.Desk, things.Desk.Layout!);
        On(client, 1920, 1080, scale);
        layout.Create("Own", false);
        layout.Set(EnbUiGroup.PlayerFrame, new(-.1, -.3, 1));
        layout.Set(EnbUiGroup.DamageMeter, new(.2, .1, 1));
        Turns(client);
        EnbUiPoint Bar() => layout.Apply(EnbUiGroup.PlayerFrame, things.Modern!.Screen!.Player.Hits.Single(static h => h.Part == EnbOwnUnit.Energy).Bounds).TopLeft;
        var window = Assert.IsType<EnbOwnDamageMeter>(desk.WindowOf("Meter"));
        EnbUiPoint Meter() => layout.Apply(EnbUiGroup.DamageMeter, window.Bounds).TopLeft;
        var (bar, meter, high) = (Bar(), Meter(), window.Bounds.Height);
        Assert.True(layout.Save(), layout.Error);
        Turns(client);
        Assert.True(window.Bounds.Height < high);
        Assert.Equal(bar, Bar());
        Assert.Equal(meter, Meter());

        // The clock goes from over the stopwatch, and is switched off.
        var watch = things.Stopwatch.Bounds;
        desk.Places!.Moved("Clock", new(.3, .3));
        things.Clock.PlacesChanged();
        Turns(client);
        Assert.True(things.Clock.Bounds.X < desk.Size.Width / 2);
        Assert.Equal(watch, things.Stopwatch.Bounds);
        client.Own.Options.Keep(client.Own.Options.Kept with { Quality = client.Own.Options.Kept.Quality with { Clock = false } });
        Turns(client);
        Assert.False(things.Clock.IsOpen);
        Assert.Equal(watch, things.Stopwatch.Bounds);
    });

    /// <summary>The panel of the player's characters, put somewhere in Edit mode, makes way for nobody: it stays when that is saved, and when the meter goes and comes.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void APlacedPanelMakesWayForNobody(double scale) => InEditMode((client, things) =>
    {
        var (desk, layout) = (things.Desk, things.Desk.Layout!);
        On(client, 2560, 1440, scale);
        using var panel = new EnbOwnMyCharacters(desk, new Six(), static () => true);
        panel.Step();
        Turns(client);
        // By itself it makes way here, upwards or to the side.
        Assert.True(panel.Bounds.Y < Math.Round(desk.Size.Height * .26) - 1 || panel.Bounds.X > desk.Size.Width / 8);
        layout.Create("Own", false);
        layout.Set(EnbUiGroup.Multibox, new(.3, .1, 1.1));
        Turns(client);
        EnbUiPoint At() => layout.Apply(EnbUiGroup.Multibox, panel.Bounds).TopLeft;
        var at = At();
        Assert.True(layout.Save(), layout.Error);
        void Stays(string what)
        {
            Turns(client);
            Assert.True(Math.Abs(at.X - At().X) < 1 && Math.Abs(at.Y - At().Y) < 1, $"{what}: {At()}, and not {at}");
        }

        Stays("saved");
        foreach (bool on in new[] { false, true })
        {
            client.Own.Options.Keep(client.Own.Options.Kept with { Multibox = client.Own.Options.Kept.Multibox with { ShowDamageMeter = on } });
            Stays("the meter " + on);
            Assert.Equal(on, desk.MeterRoom > 0);
        }

        panel.Close();
    });

    private static void InEditMode(Action<Whole, EnbOwnThings> work) => EnbHostLoopTests.Alone(server =>
    {
        string root = Path.Combine(Path.GetTempPath(), "enb-scale-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var client = new Whole(root, server, choices: new(ModernUi: true, Clock: true, ClockDate: true, ClockSeconds: true, Stopwatch: true, BarPercentages: true));
            var session = EnbOwnThingsTests.Enters(client);
            session.SetMode(0);
            var (own, things) = (client.Own, client.Own.Things!);
            own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true, EnableDamageMeter = true, ShowDamageMeter = true } });
            Turns(client);
            Assert.True(things.Editor.Begin());
            Turns(client);
            work(client, things);
            if (things.Editor.IsOpen) things.Editor.Editor.Cancel();
            Turns(client);
            client.Host.End();
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    });

    // Each of its pieces: between the halves of the bar the engine stands higher than the slots.
    private static Dictionary<string, List<EnbUiRect>> Parts(EnbOwnThings things)
    {
        var parts = new Dictionary<string, List<EnbUiRect>>();
        EnbUiGroup[] those = [EnbUiGroup.PlayerFrame, EnbUiGroup.TargetFrame, EnbUiGroup.ActionBar, EnbUiGroup.TargetButtons, EnbUiGroup.CombatXp, EnbUiGroup.ExploreXp, EnbUiGroup.TradeXp, EnbUiGroup.ModernGroup, EnbUiGroup.Utility, EnbUiGroup.Clock, EnbUiGroup.Stopwatch, EnbUiGroup.DamageMeter, EnbUiGroup.Engine, EnbUiGroup.Multibox];
        things.Desk.LookAtParts((part, bounds) =>
        {
            if (Array.IndexOf(those, part) < 0) return;
            if (!parts.TryGetValue(part.ToString(), out var its)) parts[part.ToString()] = its = [];
            its.Add(things.Desk.Layout!.Apply(part, bounds));
        });
        parts["Chat"] = [things.Modern!.Chat.Windows[0].Bounds];
        // Twelve round buttons for each of the player's own characters.
        var group = things.Modern.Screen!.Group;
        var rows = group.Hits.Where(static h => h.Part == EnbOwnGroup.Member).Select(h => things.Desk.Layout!.Apply(EnbUiGroup.ModernGroup, h.Bounds)).ToList();
        parts["Circles"] = [.. rows.SelectMany(row => Enumerable.Range(0, EnbOwnGroup.Most).Select(c => group.CircleBeside(row, EnbOwnGroup.Most, c)))];
        return parts;
    }

    [InstalledRetailFact]
    public void AMenuAndATooltipHaveRoomToo() => With(desk =>
    {
        EnbModernMenuItem[] many = [.. Enumerable.Range(0, 24).Select(static i => new EnbModernMenuItem("Entry " + i, static () => { }))];
        Choose(desk, 1);
        desk.Menu.Show("a test", null, many[..3], new(10, 10));
        EnbOwnInterface.Draw(null!);
        double row = desk.Menu.Entries.First().Bounds.Height;
        Choose(desk, 2);
        Assert.Equal(row * 2, desk.Menu.Entries.First().Bounds.Height * 2, 1.0);
        desk.Menu.Show("a test", null, many, new(10, 10));
        EnbOwnInterface.Draw(null!);
        Assert.True(desk.Menu.Entries.Last().Bounds.Bottom <= desk.Size.Height);

        string words = string.Join(" ", Enumerable.Repeat("words", 400));
        var tooltip = new EnbModernTooltip { Factor = 2 };
        var card = new EnbTooltipCard("A card") { Sections = [new("") { Text = words }, new("") { Text = words }] };
        Assert.True(tooltip.Lay(card, "", desk.Size, desk.Scale, s_font));
        Assert.True(tooltip.Width <= desk.Size.Width && tooltip.Height <= desk.Size.Height, $"{tooltip.Width} x {tooltip.Height} on {desk.Size}");
        Assert.True(tooltip.Lay(null, "A text", desk.Size, desk.Scale, s_font));
        double large = tooltip.Height * desk.Scale;
        Choose(desk, 1);
        tooltip.Factor = 1;
        Assert.True(tooltip.Lay(null, "A text", desk.Size, desk.Scale, s_font));
        Assert.Equal(large, tooltip.Height * 2, 4.0);
    });
}
