using System.Globalization;
using EnbNext.Assets;
using EnbNext.Net7;
using EnbNext.Presentation;
using EnbNext.Rendering;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Not in the original client: the clock and the stopwatch on the picture, in the whole client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextClockTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-clock-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private Whole Start(EnbHostNetworkTests.Server server, EnbQualityOfLifeOptions choices) => new(_root, server, choices: choices, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });

    private static void Choose(Hands hands, EnbOwnDesk desk, string label)
    {
        hands.Move(desk, Assert.Single(desk.Menu.Entries, e => e.Label == label).Bounds.Center);
        hands.Button(true);
        hands.Button(false);
    }

    private static void RightClick(Hands hands, EnbOwnDesk desk, EnbUiPoint at)
    {
        hands.Move(desk, at);
        hands.Button(true, 3);
        hands.Button(false, 3);
    }

    // From the middle of it in small steps to that place, which stays all the way.
    private static void Goes(Hands hands, EnbOwnDesk desk, EnbOwnPlate plate, int part)
    {
        EnbUiPoint from = new(plate.Bounds.Right - 4, plate.Bounds.Center.Y);
        hands.Move(desk, from);
        hands.Heard();
        var to = plate.Hits.Single(h => h.Part == part).Bounds.Center;
        for (int i = 1; i <= 12; i++)
        {
            hands.Move(desk, new(from.X + (to.X - from.X) * i / 12, from.Y + (to.Y - from.Y) * i / 12));
            hands.Turns(2);
            Assert.Equal(to, Assert.Single(plate.Hits, h => h.Part == part).Bounds.Center);
        }

        hands.Heard();
        Assert.Equal(part, plate.Hover.Part);
    }

    /// <summary>Off at first; then the time as the player's Windows writes it, and as he chooses on the right button; written anew only when what is shown is another time; dragged, and there again.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheClock(bool modern, bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: modern));
        NextTypingTests.Enters(client, station);
        var hands = new Hands(client);
        hands.Heard();
        var things = client.Own.Things!;
        var (desk, clock, own) = (things.Desk, things.Clock, client.Own.Options);
        Assert.False(clock.IsOpen || things.Stopwatch.IsOpen);
        var now = new DateTime(2003, 2, 1, 15, 4, 5);
        (clock.Now, clock.Culture) = (() => now, CultureInfo.GetCultureInfo("nl-NL"));
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { Clock = true } });
        hands.Heard();
        Assert.True(clock.IsOpen);
        Assert.Equal(("15:04", ""), (clock.Time.ToString(), clock.Date.ToString()));
        var screen = desk.Size;
        Assert.True(clock.Bounds.X > screen.Width / 2 && clock.Bounds.Right <= screen.Width && clock.Bounds.Bottom < screen.Height / 4, clock.Bounds.ToString());

        // Another second is the same text, another minute is not.
        int layouts = clock.Layouts;
        now = now.AddSeconds(50);
        hands.Turns(5);
        Assert.Equal(layouts, clock.Layouts);
        now = now.AddSeconds(10);
        hands.Heard();
        Assert.Equal((layouts + 1, "15:05"), (clock.Layouts, clock.Time.ToString()));

        // The right button: each tick is seen and kept at once, and the menu stays.
        RightClick(hands, desk, clock.Bounds.Center);
        Assert.Equal(["24-hour clock", "Show seconds", "Show date", "Background"], desk.Menu.Entries.Select(static e => e.Label));
        Choose(hands, desk, "Show seconds");
        Choose(hands, desk, "Show date");
        Assert.Equal(("15:05:05", "1-2-2003"), (clock.Time.ToString(), clock.Date.ToString().Replace("01-02", "1-2", StringComparison.Ordinal)));
        Choose(hands, desk, "24-hour clock");
        Assert.Equal("3:05:05 PM", clock.Time.ToString());
        Assert.True(own.Kept.Quality is { ClockHours: 12, ClockSeconds: true, ClockDate: true, Clock: true });
        now = now.AddSeconds(1);
        hands.Heard();
        Assert.Equal("3:05:06 PM", clock.Time.ToString());
        // How solid it is.
        var track = desk.Menu.TrackOf("Background")!.Value;
        hands.Move(desk, new(track.X, track.Center.Y));
        hands.Button(true);
        hands.Button(false);
        Assert.InRange(desk.Grounds.Of("Clock"), 0, .02);
        hands.Escape();
        Assert.False(desk.Menu.IsOpen);
        Assert.True(clock.IsOpen);

        // As another Windows has it.
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { ClockHours = 0 } });
        clock.Culture = CultureInfo.GetCultureInfo("en-US");
        now = now.AddHours(-12);
        hands.Heard();
        Assert.Equal(("3:05:06 AM", "2/1/2003"), (clock.Time.ToString(), clock.Date.ToString()));

        // Dragged; it does not move while its numbers run.
        var from = clock.Bounds;
        hands.Move(desk, from.Center);
        hands.Button(true);
        hands.Move(desk, new(from.Center.X - 200, from.Center.Y + 90));
        hands.Button(false);
        Assert.InRange(Math.Abs(clock.Bounds.X - (from.X - 200)) + Math.Abs(clock.Bounds.Y - (from.Y + 90)), 0, 3);
        var at = clock.Bounds;
        now = now.AddSeconds(5);
        hands.Heard();
        Assert.Equal(at, clock.Bounds);
        Assert.NotNull(desk.Places!.PlaceOf("Clock"));
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { Clock = false } });
        hands.Heard();
        Assert.False(clock.IsOpen);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>A choice on the clock while a page of the options is open: it is kept, and what the page shows without being kept still holds.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnOpenPageStaysAsItStands() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: true));
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (things, own) = (client.Own.Things!, client.Own.Options);
        own.Show(own.Now with { FixedTooltips = true });
        RightClick(hands, things.Desk, things.Clock.Bounds.Center);
        Choose(hands, things.Desk, "Show seconds");
        Assert.True(own.Kept.Quality is { ClockSeconds: true, FixedTooltips: false } && own.Now is { ClockSeconds: true, FixedTooltips: true });
        bool letters = things.Clock.Time.Contains('M');
        Choose(hands, things.Desk, "24-hour clock");
        Assert.Equal((letters ? 24 : 12, letters ? 24 : 12, !letters), (own.Kept.Quality.ClockHours, own.Now.ClockHours, things.Clock.Time.Contains('M')));
    });

    // With the handle, so far away from the middle of it; less than nothing: to the middle.
    private static void Sizes(Hands hands, EnbOwnDesk desk, EnbOwnPlate plate, double across, double down)
    {
        var bounds = plate.LiesAt;
        hands.Move(desk, bounds.Center);
        hands.Heard();
        EnbUiPoint Handle() => desk.Layout!.Apply(plate.AsAWhole, plate.Hits.Single(static h => h.Part == EnbOwnPlate.Sizing).Bounds).Center;
        bool IsLeft() => Handle().X < plate.LiesAt.Center.X;
        bool IsUp() => Handle().Y < plate.LiesAt.Center.Y;
        var (from, left, up) = (Handle(), IsLeft(), IsUp());
        // In pixels of the screen.
        EnbUiPoint Far() => new((left ? plate.LiesAt.Right : plate.LiesAt.X) * desk.Scale, (up ? plate.LiesAt.Bottom : plate.LiesAt.Y) * desk.Scale);
        var far = Far();
        hands.Move(desk, from);
        hands.Button(true);
        for (int i = 1; i <= 4; i++)
        {
            hands.Move(desk, new(from.X + (left ? -across : across) * i / 4, from.Y + (up ? -down : down) * i / 4));
            hands.Heard();
            Assert.Equal((left, up), (IsLeft(), IsUp()));
            Assert.True(Math.Abs(Far().X - far.X) < .6 && Math.Abs(Far().Y - far.Y) < .6, $"{i}: {Far()} and not {far}, {plate.Factor}");
        }

        hands.Button(false);
        hands.Heard();
        Assert.True(Math.Abs(Far().X - far.X) < .6 && Math.Abs(Far().Y - far.Y) < .6, $"let go: {Far()} and not {far}, {plate.Factor}");
    }

    /// <summary>The handle stands in the corner that has room to grow: at the first place and in each corner of the screen it can become as large as it may be, its far corner stays where it is, and the handle is in the same corner behind it. In the middle it is at the lower right.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1440)]
    [InlineData(true, 1440)]
    [InlineData(false, 1920)]
    [InlineData(true, 1920)]
    public void TheHandleIsWhereThereIsRoom(bool isWatch, int width) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: !isWatch, Stopwatch: isWatch, ClockSeconds: true, ClockDate: true));
        NextTypingTests.Enters(client, false);
        client.Surface.Size = width;
        var hands = new Hands(client);
        hands.Turns(4);
        hands.Heard();
        var desk = client.Own.Things!.Desk;
        EnbOwnPlate plate = isWatch ? client.Own.Things.Stopwatch : client.Own.Things.Clock;
        foreach (var (x, y, left, up) in new (double?, double, bool, bool)[] { (null, 0, true, false), (0, 0, false, false), (1, 0, true, false), (0, 1, false, true), (1, 1, true, true), (.4, .4, false, false) })
        {
            string where = $"{x} {y}";
            if (x is { } across)
            {
                desk.Places!.Resized(plate.Name, new(1, 1));
                desk.Places.Moved(plate.Name, new(across, y));
                plate.PlacesChanged();
                hands.Move(desk, new(desk.Size.Width / 2, desk.Size.Height - 3));
                hands.Turns(3);
            }

            var at = plate.Bounds;
            EnbUiPoint Far() => new(left ? plate.Bounds.Right : plate.Bounds.X, up ? plate.Bounds.Bottom : plate.Bounds.Y);
            var far = Far();
            foreach (double by in new[] { .5, 4, -.5, -4 })
            {
                Sizes(hands, desk, plate, at.Width * by, at.Height * by);
                Assert.True(Math.Abs(Far().X - far.X) <= 1 && Math.Abs(Far().Y - far.Y) <= 1, $"{where}, by {by}: {Far()} {far}");
                if (by == 4) Assert.True(plate.Factor == EnbOwnPlate.Largest, $"{where}: {plate.Factor}");
                if (by == -4) Assert.True(plate.Factor == EnbOwnPlate.Smallest, $"{where}: {plate.Factor}");
                var bounds = plate.Bounds;
                Assert.True(bounds.X >= 0 && bounds.Y >= 0 && bounds.Right <= desk.Size.Width + .01 && bounds.Bottom <= desk.Size.Height + .01, $"{where}, by {by}: {bounds}");
                // Away and back: it is where it was.
                hands.Move(desk, new(desk.Size.Width / 2, desk.Size.Height - 3));
                hands.Turns(3);
                hands.Move(desk, plate.Bounds.Center);
                hands.Turns(3);
                var (handle, gear) = (plate.Hits.Single(static h => h.Part == EnbOwnPlate.Sizing).Bounds, plate.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Bounds);
                Assert.True((handle.Center.X < bounds.Center.X, handle.Center.Y < bounds.Center.Y) == (left, up), $"{where}, by {by}: {handle} {bounds}");
                Assert.True(gear.Bottom <= handle.Y || gear.Y >= handle.Bottom, $"{where}, by {by}: {handle} {gear}");
                // At its first place it stays one that nobody has moved.
                Assert.Equal(x is null, desk.Places!.PlaceOf(plate.Name) is null);
                if (x is null) continue;
                var kept = desk.Places.PlaceOf(plate.Name)!.Value;
                Assert.True(Math.Abs(kept.X * desk.Size.Width - bounds.X) <= 1 && Math.Abs(kept.Y * desk.Size.Height - bounds.Y) <= 1, $"{where}, by {by}: kept {kept}");
            }
        }

        void Put(double x, double y)
        {
            desk.Places!.Resized(plate.Name, new(1, 1));
            desk.Places.Moved(plate.Name, new(x / desk.Size.Width, y / desk.Size.Height));
            plate.PlacesChanged();
            hands.Move(desk, new(desk.Size.Width / 2, desk.Size.Height - 3));
            hands.Turns(3);
        }

        // Where the largest just fits: it is beside the edge at the end, and the handle stays in the hand (Sizes looks at each step).
        Put(desk.Size.Width - plate.Bounds.Width * (EnbOwnPlate.Largest / plate.Factor) - 6, desk.Size.Height * .3);
        var (corner, whole) = (plate.Bounds.TopLeft, plate.Bounds);
        Sizes(hands, desk, plate, whole.Width * 4, whole.Height * 4);
        Assert.True(plate.Factor > 2.9 && Math.Abs(plate.Bounds.X - corner.X) <= 1 && Math.Abs(plate.Bounds.Y - corner.Y) <= 1, $"{plate.Factor} {plate.Bounds} {corner}");

        // Let go where the mouse has come to since the last picture: what is kept is how it is then.
        Put(desk.Size.Width - 1, desk.Size.Height - 1);
        whole = plate.Bounds;
        hands.Move(desk, whole.Center);
        hands.Heard();
        hands.Move(desk, plate.Hits.Single(static h => h.Part == EnbOwnPlate.Sizing).Bounds.Center);
        hands.Button(true);
        client.Surface.X -= (float)(whole.Width * desk.Scale);
        client.Surface.Y -= (float)(whole.Height * desk.Scale);
        hands.Button(false);
        hands.Turns(3);
        Assert.InRange(plate.Factor, 1.9, 2.1);
        var there = desk.Places!.PlaceOf(plate.Name)!.Value;
        Assert.True(Math.Abs(there.X * desk.Size.Width - plate.Bounds.X) <= 1 && Math.Abs(there.Y * desk.Size.Height - plate.Bounds.Y) <= 1 && Math.Abs(plate.Bounds.Right - whole.Right) <= 1, $"{there} {plate.Bounds} {whole}");

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The clock is made larger at its first place: the stopwatch under it makes room, step by step with it, and does not move when the clock is dragged away or switched off. One that the player has put somewhere stays there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheStopwatchMakesRoom(double interfaceScale) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: true, Stopwatch: true, ClockSeconds: true, ClockDate: true));
        NextTypingTests.Enters(client, false);
        (client.Surface.Size, client.Surface.High) = (1920, 1080);
        client.Host.Window.Change(p => p with { UiScale = interfaceScale });
        client.Surface.UiScale = interfaceScale;
        var hands = new Hands(client);
        hands.Turns(6);
        hands.Heard();
        var (things, own) = (client.Own.Things!, client.Own.Options);
        var (desk, clock, watch) = (things.Desk, things.Clock, things.Stopwatch);
        var (first, before) = (clock.Bounds, watch.Bounds);
        Assert.True(before.Y >= first.Bottom);
        double low = before.Y;
        foreach (double by in new[] { .3, .5, 3 })
        {
            Sizes(hands, desk, clock, first.Width * by, first.Height * by);
            Assert.True(watch.Bounds.Y >= clock.Bounds.Bottom && watch.Bounds.Y >= low && watch.Bounds.Y - clock.Bounds.Bottom <= Math.Max(before.Y - first.Bottom, 4 * desk.Zoom), $"{by}: {clock.Bounds} {watch.Bounds} {low}");
            low = watch.Bounds.Y;
        }

        Assert.Equal(EnbOwnPlate.Largest, clock.Factor);
        Assert.True(low > before.Y + first.Height);
        Assert.Equal((before.Right, before.Width), (watch.Bounds.Right, watch.Bounds.Width));
        // Smaller again it lets it back, and smaller than at first it takes no more from it.
        Sizes(hands, desk, clock, -first.Width * 3, -first.Height * 3);
        Assert.Equal(before, watch.Bounds);
        Sizes(hands, desk, clock, first.Width * 3, first.Height * 3);
        Assert.Equal(low, watch.Bounds.Y);
        Assert.Null(desk.Places!.PlaceOf("Clock"));
        foreach (bool on in new[] { false, true })
        {
            own.Keep(own.Kept with { Quality = own.Kept.Quality with { Clock = on } });
            hands.Heard();
            Assert.Equal((on, low), (clock.IsOpen, watch.Bounds.Y));
        }

        hands.Move(desk, new(clock.Bounds.X + 6, clock.Bounds.Center.Y));
        hands.Button(true);
        hands.Move(desk, new(desk.Size.Width * .2, desk.Size.Height * .3));
        hands.Button(false);
        Assert.True(clock.Bounds.Right < watch.Bounds.X);
        Assert.Equal(low, watch.Bounds.Y);
        Sizes(hands, desk, clock, -first.Width * 3, -first.Height * 3);
        Assert.Equal(low, watch.Bounds.Y);

        // The player has put the stopwatch there.
        desk.Places.Moved("Stopwatch", new(.5, .5));
        watch.PlacesChanged();
        hands.Heard();
        var put = watch.Bounds;
        Sizes(hands, desk, clock, first.Width * 2, first.Height * 2);
        Assert.Equal(put, watch.Bounds);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>One that the player has put somewhere in Edit mode, and scaled there, with each size of the interface: the far corner stands still while it is sized, at once and when it is let go, and it is there again when its place is read anew. Dragged it goes with the mouse, to each edge of the screen.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1, 1)]
    [InlineData(true, 1, 1.5)]
    [InlineData(false, 1.25, 1.5)]
    [InlineData(true, 1.25, 1)]
    [InlineData(false, 2, 1)]
    [InlineData(true, 2, 1.5)]
    [InlineData(true, 1, 3)]
    public void ItStandsStillWhereverEditModeHasPutIt(bool isWatch, double interfaceScale, double scale) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: !isWatch, Stopwatch: isWatch, ClockSeconds: true, ClockDate: true));
        var session = NextTypingTests.Enters(client, false);
        session.SetMode(0);
        var (hands, things) = (new Hands(client), client.Own.Things!);
        var (desk, layout) = (things.Desk, things.Desk.Layout!);
        EnbOwnPlate plate = isWatch ? things.Stopwatch : things.Clock;
        void Scaled(double by)
        {
            (client.Surface.Size, client.Surface.High) = (1920, 1080);
            client.Host.Window.Change(p => p with { UiScale = by });
            client.Surface.UiScale = by;
            hands.Turns(6);
        }

        foreach (var (x, y) in scale == 3 ? [(.5, .5)] : isWatch ? new (double, double)[] { (1, 0), (0, 1), (.9, .95) } : [(0, 0), (1, 1), (.5, .4)])
        {
            string where = $"{x} {y}";
            Scaled(1);
            desk.Places!.Resized(plate.Name, new(1, 1));
            desk.Places.Moved(plate.Name, new(.7, .2));
            plate.PlacesChanged();
            hands.Heard();
            Assert.True(things.Editor.Begin());
            hands.Heard();
            layout.Create("Own " + where, false);
            var (own, size) = (plate.Bounds, desk.Size);
            layout.Set(plate.AsAWhole, new((x * (size.Width - own.Width * scale) - own.X * scale) / size.Width, (y * (size.Height - own.Height * scale) - own.Y * scale) / size.Height, scale));
            hands.Heard();
            Assert.True(layout.Save(), layout.Error);
            Scaled(interfaceScale);
            Assert.Equal(interfaceScale, desk.Factor);
            void Inside()
            {
                var lies = plate.LiesAt;
                Assert.True(lies.X >= -.01 && lies.Y >= -.01 && lies.Right <= desk.Size.Width + .01 && lies.Bottom <= desk.Size.Height + .01, $"{where}: {lies} of {desk.Size}");
            }

            void Rest()
            {
                hands.Move(desk, new(desk.Size.Width * .5, desk.Size.Height * .7));
                hands.Heard();
            }

            void Same(EnbUiRect was, double pixels = .6) => Assert.True(Math.Abs(plate.LiesAt.X - was.X) * desk.Scale < pixels && Math.Abs(plate.LiesAt.Y - was.Y) * desk.Scale < pixels, $"{where}: {plate.LiesAt.X:0.00} {plate.LiesAt.Y:0.00} and not {was.X:0.00} {was.Y:0.00}, {pixels} pixels, {plate.LiesAt.Width:0.00} x {plate.LiesAt.Height:0.00} at {plate.Factor}");
            Rest();
            var at = plate.LiesAt;
            Inside();
            foreach (double by in new[] { .5, 4, -.5, -4, 1 })
            {
                Sizes(hands, desk, plate, at.Width * by, at.Height * by);
                Inside();
                // In the middle of the screen it has not the room for that, and ends at the edge.
                if (by == 4 && scale == 3) Assert.True(plate.Factor < 2.9 && (plate.LiesAt.Right > desk.Size.Width - 12 || plate.LiesAt.X < 12), $"{plate.Factor} {plate.LiesAt}");
                else if (by == 4) Assert.Equal(EnbOwnPlate.Largest, plate.Factor);
                if (by == -4) Assert.Equal(EnbOwnPlate.Smallest, plate.Factor);
                var lies = plate.LiesAt;
                Rest();
                plate.PlacesChanged();
                hands.Heard();
                Same(lies);
            }

            // By the ground, in steps, and far beyond each edge.
            foreach (var (to, across, down) in new[] { ("a way", .2, .3), ("lower right", 1, 1), ("upper left", 0, 0) })
            {
                var stood = plate.LiesAt;
                EnbUiPoint grip = new(stood.X + 4, stood.Center.Y), goal = to == "a way" ? new(desk.Size.Width * across, desk.Size.Height * down) : new(across * desk.Size.Width, down * desk.Size.Height);
                hands.Move(desk, grip);
                hands.Button(true);
                foreach (double part in new[] { .5, 1 })
                {
                    EnbUiPoint mouse = new(grip.X + (goal.X - grip.X) * part, grip.Y + (goal.Y - grip.Y) * part);
                    hands.Move(desk, mouse);
                    hands.Heard();
                    Same(stood with { X = Math.Clamp(stood.X + mouse.X - grip.X, 0, desk.Size.Width - stood.Width), Y = Math.Clamp(stood.Y + mouse.Y - grip.Y, 0, desk.Size.Height - stood.Height) }, 2); // the mouse is on whole pixels
                }

                hands.Button(false);
                var lies = plate.LiesAt;
                Rest();
                plate.PlacesChanged();
                hands.Heard();
                Same(lies);
                Sizes(hands, desk, plate, lies.Width * .3, lies.Height * .3);
                Inside();
            }

            // Dragged by the edge of the tab and let go where the mouse has come to since the last picture: the tab is there yet.
            hands.Move(desk, plate.LiesAt.Center);
            hands.Heard();
            var cross = layout.Apply(plate.AsAWhole, plate.Hits.Single(static h => h.Part == EnbOwnWindow.CloseButton).Bounds);
            hands.Move(desk, new(cross.Right + scale, cross.Center.Y));
            hands.Heard();
            Assert.Equal(EnbOwnWindow.Body, plate.Hover.Part);
            hands.Button(true);
            client.Surface.X += 60;
            client.Surface.Y += 50;
            hands.Button(false);
            Assert.Contains(plate.Hits, static h => h.Part == EnbOwnWindow.Gear);

            // Another client of the player's has made it larger.
            foreach (var (across, down) in new[] { (0, 0), (desk.Size.Width, desk.Size.Height) })
            {
                var stood = plate.LiesAt;
                hands.Move(desk, new(stood.X + 4, stood.Center.Y));
                hands.Button(true);
                hands.Move(desk, new(across, down));
                hands.Button(false);
                desk.Places.Resized(plate.Name, new(2.5, 2.5));
                plate.PlacesChanged();
                Rest();
                Assert.Equal(2.5, plate.Factor);
                Inside();
                desk.Places.Resized(plate.Name, new(1, 1));
                plate.PlacesChanged();
                Rest();
            }
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>With the mouse on it there are a gear, a cross and a handle, and nothing of it moves for them. The handle makes all of it larger and smaller between its limits and not beyond the screen, and that is kept; the gear opens what the right button does; the cross switches it off. Edit mode's scale comes on top.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ItsSizeIsThePlayers(bool modern, bool isWatch) => EnbHostLoopTests.Alone(server =>
    {
        string folder = Path.Combine(_root, "client");
        using (var client = new Whole(_root, server, choices: new(ModernUi: modern, Clock: !isWatch, Stopwatch: isWatch), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, folder: folder))
        {
            NextTypingTests.Enters(client, false);
            var hands = new Hands(client);
            hands.Heard();
            var things = client.Own.Things!;
            var desk = things.Desk;
            EnbOwnPlate plate = isWatch ? things.Stopwatch : things.Clock;
            EnbUiRect[] Letters() => [.. plate.Elements.OfType<EnbInterfaceTextElement>().Where(static e => e.TextStorage.Texture is { } own && ReferenceEquals(own, e.Texture)).Select(static e => e.Bounds)];
            bool Has(int part) => plate.Hits.Any(h => h.Part == part);
            EnbOwnWindow.Hit The(int part) => plate.Hits.Single(h => h.Part == part);
            things.Clock.Now = static () => new DateTime(2003, 2, 1, 15, 4, 5);
            hands.Move(desk, new(5, 5));
            hands.Heard();
            var (at, letters) = (plate.Bounds, Letters());
            Assert.False(Has(EnbOwnWindow.Gear) || Has(EnbOwnWindow.CloseButton) || Has(EnbOwnPlate.Sizing));
            Assert.NotEmpty(letters);
            hands.Move(desk, new(at.X + 6, at.Center.Y));
            hands.Heard();
            Assert.Equal(at, plate.Bounds);
            Assert.Equal(letters, Letters());
            foreach (int part in new[] { EnbOwnWindow.Gear, EnbOwnWindow.CloseButton, EnbOwnPlate.Sizing })
            {
                Goes(hands, desk, plate, part);
                Assert.Equal(at, plate.Bounds);
            }

            // The gear, which shuts again what it opened; then the right button.
            hands.Click(plate, The(EnbOwnWindow.Gear));
            string[] choices = [.. desk.Menu.Entries.Select(static e => e.Label)];
            Assert.Equal(isWatch ? 1 : 4, choices.Length);
            Assert.Contains("Background", choices);
            hands.Click(plate, The(EnbOwnWindow.Gear));
            hands.Turns(3);
            Assert.False(desk.Menu.IsOpen);
            Assert.True(Has(EnbOwnWindow.Gear) && Has(EnbOwnPlate.Sizing)); // the mouse is still there
            hands.Move(desk, new(5, 5));
            hands.Turns(3);
            Assert.False(Has(EnbOwnWindow.Gear) || Has(EnbOwnPlate.Sizing));
            RightClick(hands, desk, new(at.X + 6, at.Center.Y));
            Assert.Equal(choices, desk.Menu.Entries.Select(static e => e.Label));
            hands.Escape();

            // Away from the middle of it, by so much of its size: it becomes larger.
            void Drag(double across, double down) => Sizes(hands, desk, plate, across, down);

            // Between the cross and the edge of the tab: a click there takes nothing away, and it is dragged by it.
            hands.Move(desk, new(at.X + 6, at.Center.Y));
            hands.Heard();
            hands.Move(desk, The(EnbOwnWindow.CloseButton).Bounds is var cross ? new(cross.Right + 1, cross.Center.Y) : default);
            hands.Heard();
            Assert.Equal(EnbOwnWindow.Body, plate.Hover.Part);
            hands.Button(true);
            hands.Button(false);
            hands.Turns(3);
            Assert.True(Has(EnbOwnWindow.Gear) && plate.Hover.Part == EnbOwnWindow.Body);

            // Where nobody has put it, beside the right edge: the handle is at the left, and its upper right corner stays.
            Assert.Null(desk.Places!.PlaceOf(plate.Name));
            Drag(at.Width * -.2, at.Height * -.2);
            Assert.InRange(plate.Factor, .76, .84);
            void Stays() => Assert.True(Math.Abs(plate.Bounds.Right - at.Right) <= 1 && Math.Abs(plate.Bounds.Y - at.Y) <= 1, $"{plate.Bounds} {at}");
            Stays();
            Drag(at.Width * 3, at.Height * 3);
            Assert.Equal(EnbOwnPlate.Largest, plate.Factor);
            Stays();
            Drag(at.Width - plate.Bounds.Width, at.Height - plate.Bounds.Height);
            Stays();
            hands.Move(desk, new(at.X + 6, at.Center.Y));
            hands.Button(true);
            hands.Move(desk, new(desk.Size.Width * .3, desk.Size.Height * .3));
            hands.Button(false);
            at = plate.Bounds;
            double first = plate.Factor;
            Drag(at.Width, at.Height);
            Assert.InRange(plate.Factor / first, 1.94, 2.06);
            Assert.Equal((at.X, at.Y), (plate.Bounds.X, plate.Bounds.Y));
            Assert.InRange(plate.Bounds.Width / at.Width, 1.9, 2.1);
            Assert.InRange(Letters()[0].Height / letters[0].Height, 1.7, 2.3);
            Drag(3000, 3000);
            Assert.Equal((at.X, at.Y), (plate.Bounds.X, plate.Bounds.Y));
            Assert.True(plate.Factor <= EnbOwnPlate.Largest && plate.Bounds.Right <= desk.Size.Width && plate.Bounds.Bottom <= desk.Size.Height && plate.Factor > 2, $"{plate.Factor} {plate.Bounds} {desk.Size}");
            Drag(-3000, -3000);
            Assert.Equal(EnbOwnPlate.Smallest, plate.Factor);
            Drag(plate.Bounds.Width, plate.Bounds.Height);
            double kept = plate.Factor;
            Assert.InRange(kept, 1.35, 1.45);
            Assert.Equal(kept, desk.Places.SizeOf(plate.Name)!.Value.X);
            // With the right button it changes nothing.
            hands.Move(desk, The(EnbOwnPlate.Sizing).Bounds.Center);
            hands.Button(true, 3);
            hands.Move(desk, new(plate.Bounds.Right + 50, plate.Bounds.Bottom + 50));
            hands.Button(false, 3);
            Assert.Equal(kept, plate.Factor);
            client.Host.End();
        }

        using (var client = new Whole(_root, server, choices: new(ModernUi: modern, Clock: !isWatch, Stopwatch: isWatch), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, folder: folder))
        {
            NextTypingTests.Enters(client, false);
            var hands = new Hands(client);
            hands.Heard();
            var (things, own) = (client.Own.Things!, client.Own.Options);
            EnbOwnPlate plate = isWatch ? things.Stopwatch : things.Clock;
            Assert.InRange(plate.Factor, 1.35, 1.45);
            hands.Move(things.Desk, new(plate.Bounds.X + 6, plate.Bounds.Center.Y));
            hands.Heard();
            things.Stopwatch.Taken.Toggle();
            hands.Click(plate, plate.Hits.Single(static h => h.Part == EnbOwnWindow.CloseButton));
            hands.Turns(5);
            Assert.Equal((false, false, false), (plate.IsOpen, own.Kept.Quality.Clock, own.Kept.Quality.Stopwatch));
            Assert.True(things.Stopwatch.Taken.IsRunning);
            things.Stopwatch.Taken.Reset();
            Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
        }
    });

    /// <summary>At the top of the screen the gear and the cross stand under it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AtTheTopTheyStandUnderIt() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: true));
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var (desk, clock) = (client.Own.Things!.Desk, client.Own.Things.Clock);
        hands.Heard();
        EnbUiRect Gear()
        {
            hands.Heard();
            return clock.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Bounds;
        }

        hands.Move(desk, new(clock.Bounds.X + 6, clock.Bounds.Center.Y));
        Assert.True(Gear().Bottom <= clock.Bounds.Y + .01);
        hands.Button(true);
        hands.Move(desk, new(clock.Bounds.X + 6, 0));
        hands.Button(false);
        Assert.Equal(0, clock.Bounds.Y);
        Assert.True(Gear().Y >= clock.Bounds.Bottom - .01);
        foreach (int part in new[] { EnbOwnWindow.Gear, EnbOwnWindow.CloseButton, EnbOwnPlate.Sizing }) Goes(hands, desk, clock, part);
    });

    /// <summary>A window that opens over it while the mouse is there, and then the mouse goes: they go too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void UnderAWindowTheyDoNotStay() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: true, Clock: true));
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (desk, clock, hold) = (client.Own.Things!.Desk, client.Own.Things.Clock, client.Own.Things.Modern!.Hold);
        bool Has() => clock.Hits.Any(static h => h.Part == EnbOwnWindow.Gear);
        desk.Places!.Moved(hold.Name, new(.1, .1));
        desk.Places.Moved(clock.Name, new(.15, .2));
        hold.PlacesChanged();
        clock.PlacesChanged();
        hands.Heard();
        var at = clock.Bounds.Center;
        hands.Move(desk, at);
        hands.Heard();
        Assert.True(Has());
        var windows = (EnbPlayerWindows)session.Player1284!;
        if (!hold.IsOpen) Assert.True(windows.Open(EnbPlayerWindows.Cargo));
        hands.Turns(5);
        Assert.True(hold.IsOpen && desk.WindowAt(at) == hold, hold.Bounds.ToString());
        hands.Move(desk, new(desk.Size.Width - 5, desk.Size.Height - 5));
        hands.Turns(4);
        Assert.False(Has());
    });

    /// <summary>As large as it can be in the lower right corner it is wholly on the screen, and so it is in a window of another size. While the interface is hidden it is not drawn, and the mouse brings nothing of it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLargestStaysOnTheScreen(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: modern, Clock: true, ClockSeconds: true, ClockDate: true, Stopwatch: true));
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var things = client.Own.Things!;
        var (desk, clock, watch) = (things.Desk, things.Clock, things.Stopwatch);
        foreach (var plate in new EnbOwnPlate[] { clock, watch })
        {
            desk.Places!.Resized(plate.Name, new(7, 7));
            desk.Places.Moved(plate.Name, new(.98, .98));
            plate.PlacesChanged();
        }

        void Whole()
        {
            hands.Turns(4);
            foreach (var plate in new EnbOwnPlate[] { clock, watch })
            {
                Assert.Equal(EnbOwnPlate.Largest, plate.Factor);
                Assert.True(plate.Bounds is { X: >= 0, Y: >= 0 } && plate.Bounds.Right <= desk.Size.Width + .01 && plate.Bounds.Bottom <= desk.Size.Height + .01, $"{plate.Name} {plate.Bounds} {desk.Size}");
            }
        }

        Whole();
        int first = client.Surface.Size;
        foreach (int width in new[] { 640, 2048, 800, first })
        {
            client.Surface.Size = width;
            Whole();
            Assert.Equal(width / desk.Scale, desk.Size.Width, 1);
        }

        hands.Move(desk, new(5, 5));
        hands.Heard();
        things.Hidden.Toggle();
        hands.Turns(3);
        Assert.True(things.Hidden.IsHidden);
        int layouts = clock.Layouts;
        hands.Move(desk, clock.Bounds.Center);
        hands.Turns(3);
        Assert.Equal((layouts, 0), (clock.Layouts, clock.Hits.Count(static h => h.Part is EnbOwnWindow.Gear or EnbOwnWindow.CloseButton or EnbOwnPlate.Sizing)));
        var at = clock.Bounds;
        hands.Button(true);
        hands.Move(desk, new(at.X - 60, at.Y - 60));
        hands.Button(false);
        Assert.Equal(at, clock.Bounds);
        things.Hidden.Toggle();
        hands.Turns(3);
        Assert.False(things.Hidden.IsHidden);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Start, pause and begin anew, by the buttons and by the two keys, which do nothing while it is not shown; it goes on while a sector is loaded and through a logout.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheStopwatch(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, new(ModernUi: modern));
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var things = client.Own.Things!;
        var (desk, watch, own) = (things.Desk, things.Stopwatch, client.Own.Options);
        long time = 1000;
        watch.Taken.Clock = () => time;
        Assert.True(things.Play.Keys.Press(EnbNextControls.Stopwatch));
        Assert.False(watch.Taken.IsRunning);
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { Stopwatch = true } });
        hands.Heard();
        Assert.Equal((true, "0:00:00"), (watch.IsOpen, watch.Time.ToString()));
        string Shown(long milliseconds)
        {
            time += milliseconds;
            hands.Heard();
            return watch.Time.ToString();
        }

        void Press(int part) => hands.Click(watch, watch.Hits.Single(h => h.Part == part));
        Assert.Equal("0:00:00", Shown(5000));
        Press(EnbOwnStopwatch.Run);
        Assert.Equal("0:00:07", Shown(7900));
        int layouts = watch.Layouts;
        Shown(50);
        Assert.Equal(layouts, watch.Layouts);
        Press(EnbOwnStopwatch.Run);
        Assert.Equal("0:00:07", Shown(60_000));
        Assert.True(things.Play.Keys.Press(EnbNextControls.Stopwatch));
        Assert.Equal("1:01:08", Shown(3_660_050));
        session.IsLoading = true;
        hands.Turns(2);
        Assert.False(watch.IsOpen);
        time += 1000;
        session.IsLoading = false;
        Assert.Equal("1:01:10", Shown(1000));
        RightClick(hands, desk, watch.Hits.Single(static h => h.Part == EnbOwnStopwatch.Reset).Bounds.Center);
        Assert.Equal(["Background"], desk.Menu.Entries.Select(static e => e.Label));
        hands.Escape();
        Assert.Equal("1:01:10", watch.Time.ToString());

        // Back at the login, and in the game again.
        bool fails = true;
        client.Surface.OnPoll = () => { if (fails) throw new InvalidOperationException("each time"); };
        client.Until(() =>
        {
            if (client.Host.Kernel!.Front04 is not EnbLoginTask) return false;
            fails = false;
            return true;
        }, "the login");
        ((EnbLoginTask)client.Host.Kernel!.Front04!).Question34!.Close();
        time += 10_000;
        NextTypingTests.Enters(client, true);
        hands.Heard();
        watch = client.Own.Things!.Stopwatch;
        Assert.NotSame(things.Stopwatch, watch);
        Assert.Equal((true, true, "1:01:20"), (watch.IsOpen, watch.Taken.IsRunning, watch.Time.ToString()));
        Press(EnbOwnStopwatch.Reset);
        Assert.Equal((false, "0:00:00"), (watch.Taken.IsRunning, Shown(5000)));
        Press(EnbOwnStopwatch.Run);
        Assert.Equal("100:00:00", Shown(360_000_000));
        Assert.True(client.Own.Things.Play.Keys.Press(EnbNextControls.StopwatchReset));
        Assert.Equal("0:00:00", Shown(1000));
    });
}
