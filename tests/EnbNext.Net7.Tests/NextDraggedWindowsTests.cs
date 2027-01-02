using System.Reflection;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Net7;
using EnbNext.Presentation;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of the Modern UI that Edit mode moves and scales, dragged and sized by the player with each UI Scale.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextDraggedWindowsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-dragged-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // The panel of the characters is there while the player has a saved group.
    private static void WithAGroup(EnbHostLoopTests.Client client)
    {
        SavedLoginGroup group = new(Guid.NewGuid(), "Traders", client.Host.Server, [new(Guid.NewGuid(), Guid.NewGuid(), "Somebody"), new(Guid.NewGuid(), Guid.NewGuid(), "Another")]);
        File.WriteAllText(Path.Combine(client.Folder, "groups.json"), JsonSerializer.Serialize(new[] { group }));
        var characters = (IEnbOwnCharacters)typeof(EnbHostOwnThings).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client.Own)!;
        characters.LookForGroups();
        characters.Choose(1);
    }

    /// <summary>"My characters", put somewhere in Edit mode: folded and unfolded by its menu, its title stays where it is.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void TheTitleOfTheCharactersStays(double interfaceScale) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new EnbHostLoopTests.Client(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        NextTypingTests.Enters(client, false).SetMode(0);
        var (hands, things, options) = (new Hands(client), client.Own.Things!, client.Own.Options);
        var (desk, layout, panel) = (things.Desk, things.Desk.Layout!, things.Characters);
        options.Keep(options.Kept with { Multibox = new(true, ShowCharacterPanel: true) });
        WithAGroup(client);
        client.Until(() => panel.IsOpen, "the panel");
        (client.Surface.Size, client.Surface.High) = (1920, 1080);
        client.Host.Window.Change(p => p with { UiScale = interfaceScale });
        client.Surface.UiScale = interfaceScale;
        hands.Turns(6);
        foreach (var (x, y, scale) in new (double, double, double)[] { (.4, .3, 1), (.2, -.05, 1.25), (.5, .1, .8) })
        {
            Assert.True(things.Editor.Begin());
            hands.Heard();
            layout.Create($"Own {x}", false);
            layout.Set(EnbUiGroup.Multibox, new(x, y, scale));
            hands.Heard();
            Assert.True(layout.Save(), layout.Error);
            hands.Heard();
            EnbUiRect Title() => layout.Apply(EnbUiGroup.Multibox, panel.Hits.Single(static h => h.Part == EnbOwnWindow.Body).Bounds);
            var (title, high) = (Title(), panel.Bounds.Height);
            foreach (bool folded in new[] { true, false })
            {
                hands.Move(desk, new(title.X + title.Width * .3, title.Center.Y));
                hands.Button(true, 3);
                hands.Button(false, 3);
                hands.Move(desk, desk.Menu.Entries.Single(e => e.Label == (folded ? "Collapse" : "Expand")).Bounds.Center);
                hands.Button(true);
                hands.Button(false);
                hands.Heard();
                Assert.Equal((folded, folded), (panel.IsFolded, panel.Bounds.Height < high));
                Assert.True(Math.Abs(Title().X - title.X) * desk.Scale < .6 && Math.Abs(Title().Y - title.Y) * desk.Scale < .6, $"{x} {y} x {scale}, {folded}: {Title()} and not {title}");
            }
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Wherever Edit mode has put a window, and however large: dragged by its ground, the point under the mouse stays under it, to each edge of the screen; by its handle, the upper left corner stands still and the other one goes with the mouse; and it is there again when its place is read anew.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void WhatIsUnderTheMouseStaysUnderIt(double interfaceScale) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new EnbHostLoopTests.Client(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        NextTypingTests.Enters(client, false).SetMode(0);
        var (hands, things, options) = (new Hands(client), client.Own.Things!, client.Own.Options);
        var (desk, layout, screen, modern) = (things.Desk, things.Desk.Layout!, things.Modern!.Screen!, things.Modern!);

        options.Keep(options.Kept with { Multibox = new(true, ShowCharacterPanel: true, ShowDamageMeter: true, EnableDamageMeter: true) });
        WithAGroup(client);
        client.Until(() => things.Characters.IsOpen && desk.WindowOf("Meter") is not null, "the two panels");

        void Scaled(double by)
        {
            (client.Surface.Size, client.Surface.High) = (1920, 1080);
            client.Host.Window.Change(p => p with { UiScale = by });
            client.Surface.UiScale = by;
            hands.Turns(6);
            hands.Heard();
        }

        (EnbOwnWindow Window, EnbUiGroup Part, Action? Turns)[] all =
        [
            (modern.Chat.Person.Skills, EnbUiGroup.ModernSkills, () => screen.Press(EnbOwnButton.Skills)),
            (modern.Hold, EnbUiGroup.ModernInventory, () => screen.Press(EnbOwnButton.Inventory)),
            (modern.Equipment, EnbUiGroup.ModernEquipment, () => screen.Press(EnbOwnButton.Equipment)),
            (modern.Chat.Person.Missions, EnbUiGroup.ModernMissions, () => screen.Press(EnbOwnButton.Missions)),
            (modern.Chat.Person.Factions, EnbUiGroup.ModernFactions, () => screen.Press(EnbOwnButton.Factions)),
            (modern.Chat.Commands, EnbUiGroup.ModernCommands, modern.Chat.Commands.Toggle),
            (modern.Chat.Local, EnbUiGroup.ModernLocal, () => screen.Press(EnbOwnButton.Local)),
            (modern.Items, EnbUiGroup.ModernItems, () => screen.Press(EnbOwnButton.Items)),
            (modern.Music, EnbUiGroup.ModernMusic, () => screen.Press(EnbOwnButton.Music)),
            (desk.WindowOf("Log")!, EnbUiGroup.ModernLog, () => screen.Press(EnbOwnButton.Log)),
            (things.Characters, EnbUiGroup.Multibox, null),
            (desk.WindowOf("Meter")!, EnbUiGroup.DamageMeter, null),
        ];
        var wrong = new List<string>();
        int profiles = 0;
        foreach (var (its, part, turns) in all)
        {
            Scaled(1);
            hands.Move(desk, new(desk.Size.Width * .5, desk.Size.Height - 2));
            turns?.Invoke();
            var window = its ?? Log();
            EnbOwnWindow Log()
            {
                client.Until(() => desk.WindowOf("Log") is not null, "the log");
                return desk.WindowOf("Log")!;
            }

            client.Until(() => window.IsOpen, window.Name);
            hands.Heard();
            // With the largest of all even the smallest size of the catalogue has not the room.
            foreach (var (x, y, scale) in new (double, double, double)[] { (.9, .1, 1), (.3, .8, 1.25), (.6, .4, .7), (.5, .5, 1.5) })
            {
                string where = $"{window.Name} at {x} {y} x {scale}";
                Scaled(1);
                desk.Places!.Moved(window.Name, new(.2, .15));
                window.PlacesChanged();
                hands.Heard();
                Assert.True(things.Editor.Begin());
                hands.Heard();
                layout.Create("Own " + ++profiles, false);
                var (own, size) = (window.Bounds, desk.Size);
                layout.Set(part, new((x * (size.Width - own.Width * scale) - own.X * scale) / size.Width, (y * (size.Height - own.Height * scale) - own.Y * scale) / size.Height, scale));
                hands.Heard();
                Assert.True(layout.Save(), layout.Error);
                Scaled(interfaceScale);
                client.Until(() => window.IsOpen, where);
                hands.Heard();
                Assert.Equal(interfaceScale, desk.Factor);
                EnbUiRect Lies() => layout.Placement(part).Apply(window.Bounds, desk.Size);
                void Near(EnbUiRect expected, string what, double pixels)
                {
                    var now = Lies();
                    if (Math.Abs(now.X - expected.X) * desk.Scale > pixels || Math.Abs(now.Y - expected.Y) * desk.Scale > pixels) wrong.Add($"{where}, {what}: {now.X * desk.Scale:0.0} {now.Y * desk.Scale:0.0} and not {expected.X * desk.Scale:0.0} {expected.Y * desk.Scale:0.0}");
                }

                void Again()
                {
                    var was = Lies();
                    hands.Move(desk, new(desk.Size.Width * .5, desk.Size.Height - 2));
                    window.PlacesChanged();
                    hands.Heard();
                    Near(was, "read again", 1.5);
                    if (Math.Abs(Lies().Width - was.Width) * desk.Scale > 1 || Math.Abs(Lies().Height - was.Height) * desk.Scale > 1) wrong.Add($"{where}, read again: {Lies()} and not {was}");
                }

                // A place of its ground with nothing else on it or close to it: the mouse is on whole pixels.
                bool IsGround(EnbUiPoint at) => desk.WindowAt(at) == window && window.HitAt(at).Part == EnbOwnWindow.Body;
                EnbUiPoint Ground()
                {
                    var lies = Lies();
                    for (int row = 1; row < 60; row++)
                        for (int column = 1; column < 40; column++)
                        {
                            EnbUiPoint at = new(lies.X + lies.Width * column / 40, lies.Y + lies.Height * row / 60);
                            if (at.X > 1 && at.Y > 1 && at.X < desk.Size.Width - 1 && at.Y < desk.Size.Height - 1 && IsGround(at) && IsGround(new(at.X + 1, at.Y)) && IsGround(new(at.X - 1, at.Y)) && IsGround(new(at.X, at.Y + 1)) && IsGround(new(at.X, at.Y - 1))) return at;
                        }

                    Assert.Fail($"{where} has no ground: {lies} of {desk.Size}, {desk.WindowAt(lies.Center)?.Name}, {string.Join(" ", window.Hits)}");
                    return default;
                }

                foreach (var (what, across, down) in new[] { ("a way", .45, .5), ("lower right", .98, .98), ("upper left", .02, .02), ("the middle", .5, .4), ("with room behind it", .05, .05) })
                {
                    var (stood, grip) = (Lies(), Ground());
                    hands.Move(desk, grip);
                    hands.Button(true);
                    foreach (double of in new[] { .3, 1 })
                    {
                        EnbUiPoint mouse = new(grip.X + (across * desk.Size.Width - grip.X) * of, grip.Y + (down * desk.Size.Height - grip.Y) * of);
                        hands.Move(desk, mouse);
                        // To the edge of the screen; at 100% beyond it too, where the layout puts the places it can have by itself.
                        var (first, last) = (stood with { X = 0, Y = 0 }, stood with { X = Math.Max(0, desk.Size.Width - stood.Width), Y = Math.Max(0, desk.Size.Height - stood.Height) });
                        if (interfaceScale == 1)
                        {
                            var (low, high) = (layout.Placement(part).Apply(new EnbUiPoint(0, 0), desk.Size), layout.Placement(part).Apply(new EnbUiPoint(desk.Size.Width - window.Bounds.Width, desk.Size.Height - window.Bounds.Height), desk.Size));
                            (first, last) = (first with { X = Math.Min(0, low.X), Y = Math.Min(0, low.Y) }, last with { X = Math.Max(last.X, high.X), Y = Math.Max(last.Y, high.Y) });
                        }

                        Near(stood with { X = Math.Clamp(stood.X + mouse.X - grip.X, first.X, last.X), Y = Math.Clamp(stood.Y + mouse.Y - grip.Y, first.Y, last.Y) }, what, 2);
                    }

                    hands.Button(false);
                    Again();
                }
                int handle = window is EnbOwnLocal ? EnbOwnLocal.Sizing : EnbOwnWindow.Grip;
                if (!window.Hits.Any(h => h.Part == handle)) continue;
                Assert.Equal(scale, layout.Placement(part).Scale, 9); // one without the room for that is laid out smaller
                desk.Places.Resized(window.Name, window is EnbOwnLocal ? new(360, 14) : new(760, 470));
                window.PlacesChanged();
                hands.Heard();
                // What has the room in its own letters is not laid out smaller.
                if (interfaceScale * scale < 3) Assert.Equal(Math.Round(14 * desk.Unit * desk.Scale), window.Hits.Last(h => h.Part == handle).Bounds.Width * desk.Scale, 6);
                foreach (var (across, down) in new[] { (40, 60), (-30, -40), (3000, 3000), (-3000, -3000), (40, 60) })
                {
                    var stood = Lies();
                    var grip = layout.Apply(part, window.Hits.Last(h => h.Part == handle).Bounds).Center;
                    hands.Move(desk, grip);
                    hands.Button(true);
                    foreach (double of in new[] { .5, 1 })
                    {
                        EnbUiPoint mouse = new(Math.Clamp(grip.X + across * of / desk.Scale, 1, desk.Size.Width - 1), Math.Clamp(grip.Y + down * of / desk.Scale, 1, desk.Size.Height - 1));
                        hands.Move(desk, mouse);
                        Near(stood, $"sized {across} {down}", 1.5);
                        var now = Lies();
                        if (now.Right > desk.Size.Width + 1 || now.Bottom > desk.Size.Height + 1) wrong.Add($"{where}, sized {across} {down}: beyond the screen, {now} of {desk.Size}");
                        // Local is as high as whole rows; the catalogue of the items has hardly a pixel between its smallest size and the screen when it is the largest.
                        double high = window is EnbOwnLocal ? 24 * interfaceScale * Math.Max(1, scale) : 3;
                        if (Math.Abs(across) < 1000 && (window is EnbOwnLocal || interfaceScale * scale <= 2) && (Math.Abs(now.Right - stood.Right - mouse.X + grip.X) * desk.Scale > 3 || Math.Abs(now.Bottom - Math.Min(desk.Size.Height, stood.Bottom + mouse.Y - grip.Y)) * desk.Scale > high)) wrong.Add($"{where}, sized {across} {down}: by {(now.Right - stood.Right) * desk.Scale:0.0} {(now.Bottom - stood.Bottom) * desk.Scale:0.0}, the mouse by {(mouse.X - grip.X) * desk.Scale:0.0} {(mouse.Y - grip.Y) * desk.Scale:0.0}");
                    }

                    // Let go where the mouse has come to since the last picture.
                    if (across == 3000)
                    {
                        client.Surface.X -= 90;
                        client.Surface.Y -= 80;
                    }

                    hands.Button(false);
                    Near(stood, $"let go of after {across} {down}", 1.5);
                    Again();
                }
            }

            if (turns is null) continue;
            Scaled(1);
            turns();
            client.Until(() => !window.IsOpen, window.Name + " goes");
        }

        Assert.True(wrong.Count == 0, wrong.Count + "\n" + string.Join("\n", wrong));
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
