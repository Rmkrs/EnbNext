using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using SDL;
using Xunit.Abstractions;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Edit mode on the ported client, in both interfaces, through the whole program.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextLayoutEditorTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-editor-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, true);

    /// <summary>The client in space with a player, and the mouse and the keys as Windows sends them.</summary>
    private sealed class Rig(Whole client, EnbSClient session)
    {
        public Whole Client => client;
        public EnbSClient Session => session;
        public EnbOwnThings Things => client.Own.Things!;
        public EnbOwnLayoutEditor Window => Things.Editor;
        public EnbUiLayoutEditor Edit => Window.Editor;
        public EnbUiLayoutProfiles Layout => Things.Desk.Layout!;

        public void Turns(int count = 3)
        {
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse and the keys");
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented >= shown + count, "the pictures behind it");
        }

        public void Send(SDL_EventType type, EnbUiPoint at)
        {
            SDL_Event e = default;
            e.type = (uint)type;
            var (x, y) = ((float)(at.X * Things.Desk.Scale), (float)(at.Y * Things.Desk.Scale));
            (client.Surface.X, client.Surface.Y) = (x, y);
            if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (x, y);
            else (e.button.button, e.button.down, e.button.x, e.button.y, e.button.clicks) = (1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, x, y, 1);
            client.Surface.Events.Enqueue(e);
            Turns();
        }

        public void Click(EnbUiRect place)
        {
            Assert.True(place.Width > 0, "there is no such place");
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, place.Center);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, place.Center);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, place.Center);
        }

        public void Drag(EnbUiPoint from, EnbUiPoint to)
        {
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, from);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, from);
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, to);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, to);
        }

        public void Wheel(EnbUiPoint at, float by)
        {
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, at);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            (e.wheel.y, e.wheel.integer_y) = (by, (int)by);
            client.Surface.Events.Enqueue(e);
            Turns();
        }

        /// <summary>A key as Windows sends it: down, once more when it is held, the letter it types, up.</summary>
        public void Key(SDL_Scancode code, SDL_Keycode key, char letter = '\0', bool held = false)
        {
            byte* text = stackalloc byte[2] { (byte)letter, 0 };
            foreach (var type in new[] { SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_EventType.SDL_EVENT_TEXT_INPUT, SDL_EventType.SDL_EVENT_KEY_UP })
            {
                SDL_Event e = default;
                e.type = (uint)type;
                if (type == SDL_EventType.SDL_EVENT_TEXT_INPUT)
                {
                    if (letter == 0) continue;
                    e.text.text = text;
                }
                else (e.key.scancode, e.key.key, e.key.down) = (code, key, type == SDL_EventType.SDL_EVENT_KEY_DOWN);
                client.Surface.Events.Enqueue(e);
                if (type != SDL_EventType.SDL_EVENT_KEY_DOWN || letter == 0) Turns();
                if (!held || type != SDL_EventType.SDL_EVENT_KEY_DOWN) continue;
                e.key.repeat = true;
                client.Surface.Events.Enqueue(e);
                Turns();
            }
        }

        /// <summary>Escape, straight to the window.</summary>
        public void Key0()
        {
            var e = new EnbInputEvent { Key = 0x1B };
            Assert.True(Window.Key(in e));
            client.Own.Behind(client.Host.Kernel!);
        }

        public void Type(string text)
        {
            foreach (char letter in text) Key(SDL_Scancode.SDL_SCANCODE_A + (letter - 'a'), (SDL_Keycode)letter, letter);
        }

        /// <summary>A station's view is shown, or that of space again.</summary>
        public void Dock(bool on)
        {
            _view ??= session.ActiveView1350;
            if (on) session.ActiveView1350 = session.CockpitView135C = new EnbPacketTestClient.Cockpit();
            else (session.ActiveView1350, session.CockpitView135C) = (_view, null);
            client.Own.Behind(client.Host.Kernel!);
        }

        private IEnbPresentedView? _view;
    }

    private void With(bool modern, Action<Rig> body, Action<Whole>? before = null) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before, choices: new(ModernUi: modern));
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.SetMode(0);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        body(new(client, session));
    });

    private static string FileOf(Rig rig) => Path.Combine(rig.Client.Folder, "ui-layouts.json");

    /// <summary>A new profile, by the mouse and the keys: Manage, New, the name, Apply, Done.</summary>
    private static void MakeProfile(Rig rig, string name)
    {
        int held = EnbInputHandlers.KeyRepeatCount; // a page of the log that is written on behind it repeats its keys too
        rig.Click(rig.Edit.Action(10));
        Assert.True(rig.Edit.Managing);
        rig.Click(rig.Edit.Action(1));
        Assert.Equal((1, "New profile"), (rig.Edit.Naming, rig.Edit.Name));
        rig.Key(SDL_Scancode.SDL_SCANCODE_BACKSPACE, SDL_Keycode.SDLK_BACKSPACE, held: true);
        Assert.Equal("New profi", rig.Edit.Name);
        rig.Edit.ClearName();
        rig.Type(name);
        Assert.Equal(name, rig.Edit.Name);
        rig.Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN);
        Assert.Equal((0, name, held), (rig.Edit.Naming, rig.Layout.Selected?.Name, EnbInputHandlers.KeyRepeatCount));
        rig.Click(rig.Edit.Action(12));
        Assert.False(rig.Edit.Managing || rig.Layout.Locked);
    }

    private static EnbUiRect Row(Rig rig, EnbUiGroup part) => rig.Edit.ElementRow(Array.IndexOf(rig.Edit.Elements.ToArray(), part));
    private static EnbUiRect There(Rig rig, EnbUiGroup part) => rig.Layout.Apply(part, rig.Edit.Groups.Single(g => g.Key == part).Value);

    /// <summary>The skills are chosen, made larger with the wheel, moved, and that is kept, also when the client starts again. In space it has nothing to do with a station.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSkillsAreMadeLargerAndStaySo()
    {
        string text = "";
        Guid mine = default;
        EnbUiPlacement at = default;
        With(true, rig =>
        {
            Assert.True(rig.Window.Begin() && !rig.Window.Begin());
            rig.Turns();
            Assert.True(rig.Layout.Editing && rig.Layout.Locked);
            Assert.DoesNotContain(rig.Edit.Groups, g => g.Key == EnbUiGroup.ModernSkills); // it is not open
            var skills = rig.Things.Modern!.Chat.Person.Skills;
            Assert.False(skills.IsOpen);
            rig.Click(Row(rig, EnbUiGroup.ModernSkills));
            Assert.True(skills.IsOpen && !skills.IsWanted); // shown for Edit mode alone
            var was = There(rig, EnbUiGroup.ModernSkills);
            rig.Wheel(was.Center, 1);
            Assert.Equal(EnbUiPlacement.Identity, rig.Layout.Placement(EnbUiGroup.ModernSkills)); // Default stays as it is
            MakeProfile(rig, "mine");
            EnbUiPoint free = new(was.Right - 20, was.Bottom - 20);
            Assert.Equal(-1, rig.Edit.ToolAt(free));
            for (int i = 0; i < 4; i++) rig.Wheel(free, 1);
            rig.Wheel(free, -1);
            Assert.Equal(1.15, rig.Layout.Placement(EnbUiGroup.ModernSkills).Scale, 6);
            var larger = There(rig, EnbUiGroup.ModernSkills);
            Assert.True(Math.Abs(larger.Width / was.Width - 1.15) < .001 && Math.Abs(larger.Center.X - was.Center.X) < 1);
            rig.Drag(free, new(free.X + 60, free.Y - 40));
            var moved = There(rig, EnbUiGroup.ModernSkills);
            Assert.True(Math.Abs(moved.X - larger.X - 60) < 1 && Math.Abs(moved.Y - larger.Y + 40) < 1, $"{larger} {moved}");
            Assert.False(File.Exists(FileOf(rig)));
            rig.Click(rig.Edit.Action(4));
            Assert.False(rig.Window.IsOpen || rig.Layout.Editing);
            (mine, at) = (rig.Layout.Document.Selected, rig.Layout.Placement(EnbUiGroup.ModernSkills));
            text = File.ReadAllText(FileOf(rig));
            Assert.Equal(mine, EnbCharacterInterfaceSettings.Load(rig.Client.Host.Account, rig.Client.Host.Character, Path.Combine(rig.Client.Folder, "characters")).LayoutProfile);
            rig.Dock(true);
            Assert.Equal(EnbUiPlacement.Identity, rig.Layout.Placement(EnbUiGroup.ModernSkills));
            rig.Dock(false);
        });
        With(true, rig =>
        {
            Assert.Equal((mine, at), (rig.Layout.Document.Selected, rig.Layout.Placement(EnbUiGroup.ModernSkills)));
        }, client =>
        {
            File.WriteAllText(Path.Combine(client.Folder, "ui-layouts.json"), text);
            EnbCharacterInterfaceSettings.Load(0, 13547390629083873280, Path.Combine(client.Folder, "characters")).Save(false, false, mine); // the first of EnbLoginTaskTests.List
        });
    }

    /// <summary>The place of the tooltips, when they have a fixed one, is a part like the others: Next's own and the client's stand where it was put, and where it always is without the profile.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFixedTooltipsGoWithTheirPart(bool modern) => With(modern, rig =>
    {
        var desk = rig.Things.Desk;
        Assert.Null(desk.TooltipArea);
        var options = rig.Client.Own.Options;
        options.Keep(options.Kept with { Quality = options.Kept.Quality with { FixedTooltips = true } });
        rig.Turns();
        var always = EnbTooltipPlace.DefaultArea(desk.Size);
        Assert.Equal(always, desk.TooltipArea);
        rig.Window.Begin();
        rig.Turns();
        MakeProfile(rig, "mine");
        EnbUiPlacement at = new(-.3, -.2, 1.5);
        rig.Layout.Set(EnbUiGroup.Tooltip, at);
        rig.Click(rig.Edit.Action(4));
        Assert.False(rig.Window.IsOpen);
        Assert.Equal(at.Apply(always, desk.Size), desk.TooltipArea);
        rig.Window.Begin();
        rig.Turns();
        rig.Layout.Select(Guid.Empty);
        rig.Click(rig.Edit.Action(4));
        Assert.Equal(always, desk.TooltipArea);
        options.Keep(options.Kept with { Quality = options.Kept.Quality with { FixedTooltips = false } });
        rig.Turns();
        Assert.Null(desk.TooltipArea);
    });

    private static EnbOwnWindow OpenOne(Rig rig, string part)
    {
        var group = Enum.Parse<EnbUiGroup>(part);
        var person = rig.Things.Modern!.Chat.Person;
        var panel = (EnbChatPanel)rig.Session.ChatPanel!;
        switch (part)
        {
            case "ModernSkills": person.Toggle(person.Skills); break;
            case "ModernMissions": person.Toggle(person.Missions); break;
            case "ModernFactions": person.Toggle(person.Factions); break;
            case "ModernCommands": panel.Choose("Commands"u8); break;
            case "ModernLog": panel.Choose("Captain's Log"u8); break;
            case "ModernLocal": rig.Things.Modern.Chat.Local.Toggle(); break;
            case "ModernItems": rig.Things.Modern.Items.Toggle(); break;
            default: ((EnbPlayerWindows)rig.Session.Player1284!).Open(part == "ModernEquipment" ? EnbPlayerWindows.Equipment : EnbPlayerWindows.Cargo); break;
        }

        var all = (System.Collections.IEnumerable)typeof(EnbOwnInterface).GetField("s_open", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!;
        EnbOwnWindow? Find() => all.Cast<object>().Select(static e => e.GetType().GetField("Window")!.GetValue(e)).OfType<EnbOwnWindow>().FirstOrDefault(w => w.AsAWhole == group);
        rig.Client.Until(() =>
        {
            all = (System.Collections.IEnumerable)typeof(EnbOwnInterface).GetField("s_open", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!;
            return Find() is { Bounds.Width: > 0 };
        }, part);
        rig.Turns();
        return Find()!;
    }

    /// <summary>The window itself, open, is chosen in Edit mode, made larger with the wheel and saved: it stands there larger with all that is in it and has the mouse where it is seen, behind Edit mode and after a new start.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("ModernSkills")]
    [InlineData("ModernInventory")]
    [InlineData("ModernEquipment")]
    [InlineData("ModernMissions")]
    [InlineData("ModernFactions")]
    [InlineData("ModernCommands")]
    [InlineData("ModernLocal")]
    [InlineData("ModernItems")]
    [InlineData("ModernLog")]
    public void TheOpenWindowIsMadeLargerAndStaysSo(string name)
    {
        var part = Enum.Parse<EnbUiGroup>(name);
        string text = "";
        Guid mine = default;
        // Where a window is seen: its corners have the mouse just inside and not outside.
        void Seen(Rig rig, EnbOwnWindow window, double scale)
        {
            var seen = rig.Layout.Apply(part, window.Bounds);
            Assert.Equal(window.Bounds.Width * scale, seen.Width, 6);
            Assert.All(window.Hits, hit => Assert.Equal(part, hit.Group));
            foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            {
                EnbUiPoint corner = new(x == 0 ? seen.X : seen.Right, y == 0 ? seen.Y : seen.Bottom), inside = new(corner.X + (x == 0 ? 6 : -6), corner.Y + (y == 0 ? 6 : -6)), beside = new(corner.X - (x == 0 ? 6 : -6), corner.Y - (y == 0 ? 6 : -6));
                Assert.True(window.Contains(inside), $"{name} at {scale}: {inside} of {seen}");
                Assert.False(window.Contains(beside), $"{name} at {scale}: {beside} of {seen}");
            }

            rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, new(seen.Right - 6, seen.Bottom - 6));
            Assert.True(((IEnbOwnWindow)window).HasMouse);
        }

        With(true, rig =>
        {
            var window = OpenOne(rig, name);
            Seen(rig, window, 1);
            var bounds = window.Bounds;
            Assert.True(rig.Window.Begin());
            rig.Turns();
            if (!rig.Edit.Groups.Any(g => g.Key == part)) rig.Click(Row(rig, part));
            var there = rig.Edit.Groups.Single(g => g.Key == part).Value; // the window that is open, and no frame in its place
            foreach (double off in new[] { there.X - bounds.X, there.Y - bounds.Y, there.Right - bounds.Right, there.Bottom - bounds.Bottom }) Assert.Equal(0, off, 6);
            MakeProfile(rig, "mine");
            // Its middle, or where no other part lies over it.
            var at = new EnbUiPoint[] { bounds.Center, new(bounds.Center.X, bounds.Y + 12), new(bounds.X + 24, bounds.Bottom - 12) }.First(p => rig.Edit.Groups.Count(g => g.Value.Contains(p)) == 1);
            for (int i = 0; i < 3; i++) rig.Wheel(at, 1);
            Assert.True(Math.Abs(rig.Layout.Placement(part).Scale - 1.15) < 1e-6, rig.Layout.Placement(part).Scale + "; there: " + string.Join(" ", rig.Edit.Groups.Where(g => g.Value.Contains(at)).Select(g => g.Key + " " + g.Value.X + "," + g.Value.Y + " " + g.Value.Width + "x" + g.Value.Height)));
            rig.Click(rig.Edit.Action(4));
            Assert.False(rig.Window.IsOpen);
            Seen(rig, window, 1.15);
            (mine, text) = (rig.Layout.Document.Selected, File.ReadAllText(FileOf(rig)));
        });
        With(true, rig => Seen(rig, OpenOne(rig, name), 1.15), client =>
        {
            File.WriteAllText(Path.Combine(client.Folder, "ui-layouts.json"), text);
            EnbCharacterInterfaceSettings.Load(0, 13547390629083873280, Path.Combine(client.Folder, "characters")).Save(false, false, mine); // the first of EnbLoginTaskTests.List
        });
    }

    /// <summary>The parts that no list of the editor has, each with the reason.</summary>
    private static readonly (EnbUiGroup Part, string Why)[] s_without = [(EnbUiGroup.None, "no part"), (EnbUiGroup.ModernChat, "the windows of the chat have a place and a size of their own")];

    /// <summary>In both interfaces, in space and in a station: each part can be chosen, is on the screen as a frame when it is not open, is made larger and smaller, moved, and put back; each name fits its button; no two buttons lie over each other. A part that no list has is red.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachPartIsReached(bool modern) => With(modern, rig =>
    {
        rig.Client.Own.Options.Keep(rig.Client.Own.Options.Kept with { Quality = rig.Client.Own.Options.Kept.Quality with { FixedTooltips = true } });
        rig.Turns();
        Assert.False(rig.Edit.Lists(EnbUiGroup.Clock) || rig.Edit.Lists(EnbUiGroup.Stopwatch));
        rig.Client.Own.Options.Keep(rig.Client.Own.Options.Kept with { Quality = rig.Client.Own.Options.Kept.Quality with { Clock = true, Stopwatch = true } });
        rig.Turns();
        // The counter of frames is a part while it stands on the picture.
        if (modern)
        {
            Assert.False(rig.Edit.Lists(EnbUiGroup.FrameRate));
            rig.Client.Surface.State = EnbNext.App.EnbWindowState.FullScreen;
            Assert.True(rig.Session.OwnCommands!.Run("/fps"u8));
            rig.Client.Until(() => rig.Things.FrameRate.IsOpen, "the counter of frames");
            Assert.True(rig.Edit.Lists(EnbUiGroup.FrameRate));
        }

        HashSet<EnbUiGroup> reached = [];
        int beneath = 0;
        foreach (bool docked in new[] { false, true })
        {
            rig.Dock(docked);
            Assert.True(rig.Window.Begin());
            rig.Edit.Begin();
            rig.Layout.Create("Mine", false);
            var parts = rig.Edit.Elements.ToArray();
            for (int i = 0; i < parts.Length; i++) for (int j = 0; j < i; j++) Assert.True(rig.Edit.ElementRow(i).Intersect(rig.Edit.ElementRow(j)) is not { Width: > 1, Height: > 1 }, $"{parts[i]} over {parts[j]}");
            Assert.True(rig.Edit.ElementRow(parts.Length - 1).Bottom < rig.Edit.PanelsWindow.Bottom);
            foreach (var part in parts)
            {
                foreach (var other in parts) if (rig.Layout.Visible(other) != (other == part)) rig.Layout.Toggle(other);
                rig.Client.Own.Behind(rig.Client.Host.Kernel!);
                var its = Assert.Single(rig.Edit.Groups);
                Assert.Equal(part, its.Key);
                EnbUiRect screen = new(0, 0, rig.Layout.Size.Width, rig.Layout.Size.Height);
                Assert.True(its.Value is { Width: >= 10, Height: >= 10 } && screen.Contains(new(its.Value.X, its.Value.Y)) && its.Value.Right <= screen.Right + 1 && its.Value.Bottom <= screen.Bottom + 1, $"{part} {its.Value}");
                void Press(EnbUiRect at)
                {
                    // The tools lie over some of them; here it is the bar of the part.
                    if (rig.Edit.PanelsOpen) rig.Edit.Press(rig.Edit.Action(19).Center);
                    rig.Edit.Release(at.Center);
                    Assert.True(rig.Edit.ToolAt(at.Center) != 1);
                    if (rig.Edit.ToolAt(at.Center) == 0) return;
                    rig.Edit.Press(at.Center);
                    rig.Edit.Release(at.Center);
                }

                var bar = rig.Edit.ScaleBar(part);
                Assert.True(bar.X >= 0 && bar.Y >= 0 && bar.Right <= screen.Right && bar.Bottom <= screen.Bottom, part + " " + bar);
                bool free = rig.Edit.ToolAt(bar.Center) is -1 or 1;
                Press(rig.Edit.ScaleAction(part, false));
                if (free) Assert.Equal((part, .9), (part, rig.Layout.Placement(part).Scale));
                Press(rig.Edit.ResetAction(part));
                if (free) Assert.Equal((part, EnbUiPlacement.Identity), (part, rig.Layout.Placement(part)));
                // One whose head lies under the editor's own bar has its percentage below that.
                var (tools, high) = (rig.Edit.Toolbar, rig.Edit.ScaleBar(part).Height);
                if (its.Value.Height > tools.Height + high)
                {
                    rig.Layout.Set(part, new((tools.Center.X - its.Value.Center.X) / screen.Width, (tools.Y + 10 - its.Value.Y) / screen.Height, 1));
                    var under = rig.Edit.ScaleBar(part);
                    Assert.True(under.Y >= tools.Bottom && under.Bottom <= rig.Layout.Apply(part, its.Value).Bottom, $"{part} {under} {tools}");
                    beneath++;
                }

                // One that lies beyond the screen (a file made on a larger one) is still in reach, and one step brings it back.
                rig.Layout.Set(part, new(5, 5, 1));
                bar = rig.Edit.ScaleBar(part);
                Assert.True(bar.X >= 0 && bar.Y >= 0 && bar.Right <= screen.Right && bar.Bottom <= screen.Bottom, part + " " + bar);
                Press(rig.Edit.ScaleAction(part, false));
                var back = rig.Layout.Apply(part, its.Value);
                Assert.True(back.X >= -1 && back.Y >= -1 && back.Right <= screen.Right + 1 && back.Bottom <= screen.Bottom + 1, $"{part} {back}");
                reached.Add(part);
            }

            rig.Edit.Cancel();
            rig.Client.Own.Behind(rig.Client.Host.Kernel!);
            Assert.False(rig.Window.IsOpen);
        }

        rig.Dock(false);
        if (modern)
        {
            Assert.True(rig.Session.OwnCommands!.Run("/fps"u8));
            rig.Turns();
            Assert.False(rig.Edit.Lists(EnbUiGroup.FrameRate));
        }

        output.WriteLine(string.Join(" ", reached));
        if (modern) Assert.Superset(EnbUiLayoutEditor.Windows.ToHashSet(), reached);
        Assert.True(beneath > 0);
        s_reached.UnionWith(reached);
        if (s_reached.Contains(EnbUiGroup.Cockpit) && s_reached.Contains(EnbUiGroup.ActionBar)) Assert.Equal(s_without.Select(static w => w.Part), Enum.GetValues<EnbUiGroup>().Except(s_reached));
    });

    private static readonly HashSet<EnbUiGroup> s_reached = [];

    /// <summary>What is not there now shows made-up content: a whole group, a target with its bars and a skill, buffs, the meter, the windows. The client's own windows stay closed for it, and all of it goes with Edit mode.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsNotThereShowsASample(bool modern) => With(modern, rig =>
    {
        var things = rig.Things;
        var windows = (EnbPlayerWindows)rig.Session.Player1284!;
        int Models() => rig.Window.Elements.OfType<EnbOwnModel>().Count();
        Assert.True(rig.Window.Begin());
        rig.Turns();
        var damage = things.Play.Damage.Show(things.Desk);
        if (modern)
        {
            var screen = things.Modern!.Screen;
            int Count(EnbOwnWindow window, int part) => window.Hits.Count(h => h.Part == part);
            Assert.Equal((5, 1, 1, 1), (Count(screen.Group, EnbOwnGroup.Member), Count(screen.Target, EnbOwnUnit.Hull), Count(screen.Target, EnbOwnUnit.Skill), Count(screen.Target, EnbOwnUnit.Interrupt)));
            Assert.Equal(15, Count(screen.Player, EnbOwnUnit.Buff));
            EnbOwnWindow[] all = [things.Modern.Hold, things.Modern.Equipment, things.Modern.Chat.Person.Skills, things.Modern.Chat.Person.Missions, things.Modern.Chat.Person.Factions, things.Modern.Chat.Commands, things.Modern.Chat.Local, things.Modern.Items, things.Modern.Music, things.Modern.Chat.Social.Log];
            EnbUiGroup[] parts = [EnbUiGroup.ModernInventory, EnbUiGroup.ModernEquipment, EnbUiGroup.ModernSkills, EnbUiGroup.ModernMissions, EnbUiGroup.ModernFactions, EnbUiGroup.ModernCommands, EnbUiGroup.ModernLocal, EnbUiGroup.ModernItems, EnbUiGroup.ModernMusic, EnbUiGroup.ModernLog];
            foreach (var part in parts) rig.Layout.Toggle(part);
            rig.Turns();
            Assert.All(all, static w => Assert.True(w.IsOpen, w.Name));
            Assert.False(windows.Cargo9C!.Open7C || windows.Equipment98!.Open7C || things.Modern.Chat.Person.Skills.IsWanted || things.Modern.Chat.Local.Wanted || things.Modern.Chat.Social.Log.Page is not null);
            foreach (int i in new[] { 0, 6, 7, 8, 9 }) rig.Layout.Toggle(parts[i]);
            rig.Turns();
            foreach (int i in new[] { 0, 6, 7, 8, 9 }) Assert.False(all[i].IsOpen, all[i].Name);
            foreach (int i in new[] { 6, 7, 8, 9 }) rig.Layout.Toggle(parts[i]);
            rig.Turns();
            Assert.All(all[6..], static w => Assert.True(w.IsOpen, w.Name));
            rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
            Assert.False(rig.Window.IsOpen);
            Assert.All(all, static w => Assert.False(w.IsOpen, w.Name));
            Assert.Equal((0, 0, 0), (screen.Group.Elements.Count(), screen.Target.Elements.Count(), Count(screen.Player, EnbOwnUnit.Buff)));
            return;
        }

        Assert.True(things.Characters.IsOpen && damage.IsOpen);
        Assert.Equal((6, 7), (things.Characters.Hits.Count(static h => h.Part == EnbOwnMyCharacters.Row), damage.Hits.Count(static h => h.Part == EnbOwnDamageMeter.Row)));
        foreach (var part in new[] { EnbUiGroup.Cargo, EnbUiGroup.Equipment, EnbUiGroup.Character, EnbUiGroup.Friends, EnbUiGroup.Guild, EnbUiGroup.GroupFinder, EnbUiGroup.Loot, EnbUiGroup.Map })
        {
            int before = Models();
            rig.Layout.Toggle(part);
            rig.Turns();
            Assert.True(Models() > before, part.ToString());
            rig.Layout.Toggle(part);
            rig.Turns();
            Assert.Equal(before, Models());
        }

        Assert.False(windows.Cargo9C!.Open7C || windows.Equipment98!.Open7C || windows.CharacterA4!.Open7C || windows.StarMapA8!.Open7C);
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.False(rig.Window.IsOpen || things.Characters.IsOpen || damage.IsOpen);
    });

    /// <summary>The player's own frame without the portrait: the option reaches it, and Edit mode finds, moves and scales it as it is seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFrameWithoutThePortraitIsMovedAsItIsSeen() => With(true, rig =>
    {
        var player = rig.Things.Modern!.Screen.Player;
        var options = rig.Client.Own.Options;
        double with = player.Bounds.Width;
        options.Keep(options.Kept with { Quality = options.Kept.Quality with { OwnPortrait = false } });
        rig.Turns();
        Assert.False(player.ShowsPortrait);
        var bounds = player.Bounds;
        Assert.InRange(bounds.Width, 1, with - 50);
        Assert.True(rig.Window.Begin());
        rig.Turns();
        Assert.Equal(bounds.X, rig.Edit.Groups.Single(static g => g.Key == EnbUiGroup.PlayerFrame).Value.X, 3);
        MakeProfile(rig, "mine");
        EnbUiPlacement at = new(.1, -.2, 1.5);
        rig.Layout.Set(EnbUiGroup.PlayerFrame, at);
        rig.Click(rig.Edit.Action(4));
        var seen = at.Apply(bounds, rig.Layout.Size);
        Assert.True(player.Contains(new(seen.X + 4, seen.Center.Y)));
        Assert.False(player.Contains(new(seen.X - 4, seen.Center.Y)));
    });

    /// <summary>Local that the player has open stays open when Edit mode hides it there and when Edit mode ends.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void LocalStaysAsThePlayerWantsIt() => With(true, rig =>
    {
        var local = (EnbOwnLocal)OpenOne(rig, "ModernLocal");
        Assert.True(rig.Window.Begin());
        rig.Turns();
        Assert.True(local.IsOpen && rig.Layout.Visible(EnbUiGroup.ModernLocal));
        rig.Layout.Toggle(EnbUiGroup.ModernLocal);
        rig.Turns();
        Assert.True(local is { IsOpen: true, Wanted: true });
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.True(!rig.Window.IsOpen && local is { IsOpen: true, Wanted: true });
        local.Close();
        rig.Turns();
        Assert.False(local.IsOpen || local.Wanted);
    });

    /// <summary>Chosen in the list of the action bar: the engine stands between its halves, is no part of its own and goes with the bar; the other choices take it back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheEngineIsPutInTheMiddle() => With(true, rig =>
    {
        var screen = rig.Things.Modern!.Screen;
        EnbUiRect[] Slots() => [.. screen.Bar.Hits.OrderBy(static h => h.Index).Select(static h => h.Bounds)];
        double Warp() => screen.Engine.Hits.Single(static h => h.Part == EnbOwnEngine.Warp).Bounds.Center.X;
        Assert.True(rig.Window.Begin());
        rig.Turns();
        var (slots, engine) = (Slots(), screen.Engine.Bounds);
        Assert.True(engine.Right < slots[0].X && rig.Edit.Elements.Contains(EnbUiGroup.Engine));
        void Choose(string label)
        {
            if (rig.Edit.OptionsOpen != EnbUiGroup.ActionBar) rig.Click(rig.Edit.OptionsAction(EnbUiGroup.ActionBar));
            rig.Click(rig.Edit.OptionRows().Single(o => o.Label == label).Row);
        }

        if (rig.Edit.PanelsOpen) rig.Click(rig.Edit.Action(19));
        // Its tooltip says when there is no room for it, and only then.
        string Said(EnbUiSize size)
        {
            rig.Layout.SetContext(false, size);
            rig.Edit.Move(rig.Edit.OptionRows().Single(static o => o.Label == "Engine in the middle, twelve slots").Row.Center);
            return rig.Edit.Tip() ?? "";
        }

        var full = rig.Layout.Size;
        rig.Click(rig.Edit.OptionsAction(EnbUiGroup.ActionBar));
        Assert.EndsWith("There is no room for it on this screen.", Said(new(853, 480)));
        string room = Said(full);
        Assert.StartsWith("Slots 1-6, the engine, then A1-A6.\nThe engine is moved and scaled with the bar.", room);
        Assert.DoesNotContain("room", room);
        Choose("Engine in the middle, twelve slots");
        var halves = Slots();
        Assert.True(Warp() > halves[5].Right && Warp() < halves[6].X);
        Assert.False(rig.Edit.Elements.Contains(EnbUiGroup.Engine));
        Assert.DoesNotContain(rig.Edit.Groups, static g => g.Key == EnbUiGroup.Engine);
        var whole = rig.Edit.Groups.Single(static g => g.Key == EnbUiGroup.ActionBar).Value;
        Assert.Equal(screen.Engine.Bounds.Y, whole.Y, 3);
        // The original's: three, the engine, three.
        Choose("Engine in the middle, six slots");
        Assert.Equal(8, Slots().Length);
        EnbUiRect[] six = [.. screen.Bar.Hits.Where(static h => h.Part == EnbOwnActionBar.Shortcut).Select(static h => h.Bounds)];
        Assert.True(six.Length == 6 && Warp() > six[2].Right && Warp() < six[3].X);
        Assert.False(rig.Edit.Elements.Contains(EnbUiGroup.Engine) || rig.Layout.Option(EnbOwnHud.TwoHalves));
        Assert.Equal(screen.Bar.Hits.Min(static h => h.Bounds.X), rig.Edit.Groups.Single(static g => g.Key == EnbUiGroup.ActionBar).Value.X, 3);
        Choose("One row of twelve");
        Assert.True(Warp() < Slots()[0].X && Slots()[6].X - Slots()[5].Right < 10 && rig.Edit.Elements.Contains(EnbUiGroup.Engine));
        Choose("Engine in the middle, twelve slots");
        Assert.Equal(halves, Slots());
        rig.Click(rig.Edit.Action(4));
        Assert.False(rig.Window.IsOpen);
        Assert.Equal(halves, Slots());
        Assert.True(new EnbUiLayoutProfiles(FileOf(rig)).Option(EnbOwnHud.TwoHalves));
        Assert.True(rig.Window.Begin());
        rig.Turns();
        Choose("Engine in the middle, twelve slots");
        Assert.Equal((slots[0], engine), (Slots()[0], screen.Engine.Bounds));
    });

    /// <summary>The windows of retail that are open are found where they are seen, and not the client's own that Next has one for.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsOpenIsWhereItIsSeen() => With(false, rig =>
    {
        Dictionary<EnbUiGroup, EnbUiRect> Seen()
        {
            Dictionary<EnbUiGroup, EnbUiRect> found = [];
            EnbOwnClassicLayout.Look((EnbUiView)rig.Session.ActiveView1350!, rig.Layout.Size, (part, r) => found[part] = found.TryGetValue(part, out var was) ? was.Union(r) : r);
            return found;
        }

        // The place that stands for one that is closed is about where it is when it is open.
        void Near(EnbUiGroup part, double by = 24)
        {
            var (there, usual) = (Seen()[part], EnbOwnLayoutEditor.Usual(part, rig.Layout.Size, 1, EnbOwnDesk.ZoomOf(rig.Layout.Size, 1, null)));
            Assert.True(Math.Abs(there.X - usual.X) < by && Math.Abs(there.Y - usual.Y) < by && Math.Abs(there.Right - usual.Right) < by && Math.Abs(there.Bottom - usual.Bottom) < by, $"{part} {there} {usual}");
        }

        Assert.DoesNotContain(EnbUiGroup.Equipment, Seen().Keys);
        Near(EnbUiGroup.Scanner);
        Near(EnbUiGroup.Cockpit);
        Near(EnbUiGroup.Chat, 40);
        var chat = (EnbChatPanel)rig.Session.ChatPanel!;
        foreach (var (name, part) in new[] { ("Friends List", EnbUiGroup.Friends), ("Find / Leave", EnbUiGroup.GroupFinder), ("Camera", EnbUiGroup.Options) })
        {
            chat.Choose(System.Text.Encoding.Latin1.GetBytes(name));
            rig.Turns();
            Near(part);
        }

        // Where it is put, there it is taken: a window of retail is dragged by the mouse.
        rig.Window.Begin();
        rig.Turns();
        Assert.Contains(rig.Edit.Groups, g => g.Key == EnbUiGroup.Options); // it was open, so it is shown from the start
        MakeProfile(rig, "mine");
        var was = There(rig, EnbUiGroup.Scanner);
        rig.Drag(new(was.Right - 20, was.Y + 20), new(was.Right - 120, was.Y - 30)); // where nothing else lies
        Assert.Equal(-100, There(rig, EnbUiGroup.Scanner).X - was.X, 0);
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.False(rig.Window.IsOpen || rig.Layout.Editing);
        Assert.Equal(EnbUiPlacement.Identity, rig.Layout.Placement(EnbUiGroup.Scanner));
        Assert.False(File.Exists(FileOf(rig)));
    });

    /// <summary>Edit mode is shut by a fault while a name is typed: the keys of the ship come once again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysComeOnceAgainBehindAFault() => With(true, rig =>
    {
        rig.Window.Begin();
        rig.Turns();
        rig.Click(rig.Edit.Action(10));
        rig.Click(rig.Edit.Action(1));
        rig.Turns();
        Assert.Equal((1, 1), (rig.Edit.Naming, EnbInputHandlers.KeyRepeatCount));
        var desk = rig.Things.Desk;
        var sound = desk.Sound;
        desk.Sound = static _ => throw new InvalidOperationException("made up");
        rig.Click(rig.Edit.Action(1));
        desk.Sound = sound;
        rig.Turns();
        Assert.False(rig.Window.IsOpen || rig.Layout.Editing);
        Assert.Equal(0, EnbInputHandlers.KeyRepeatCount);
    });

    /// <summary>The grid and Shift, which leaves it; the options of a part; a profile that is deleted after a question; what is typed is a name and nothing else hears it; another program in front lets go; in a station the drag ends.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheRestOfTheEditor() => With(true, rig =>
    {
        rig.Window.Begin();
        rig.Turns();
        MakeProfile(rig, "wasd");
        Assert.False(rig.Things.Modern!.Chat.Local.IsOpen);
        rig.Click(rig.Edit.Action(14));
        int before = rig.Window.Elements.Count();
        rig.Click(rig.Edit.Action(15));
        Assert.True(rig.Edit.GridVisible && rig.Window.Elements.Count() > before + 50);
        rig.Click(rig.Edit.Action(16));
        rig.Click(rig.Edit.Action(20));
        rig.Click(rig.Edit.Action(19)); // the list of the parts lies over the group
        Assert.False(rig.Edit.PanelsOpen || rig.Edit.GridToolsOpen);
        var part = EnbUiGroup.ModernGroup;
        var was = There(rig, part);
        EnbUiPoint hand = new(was.Center.X, was.Bottom - 8);
        Assert.Equal(-1, rig.Edit.ToolAt(hand));
        rig.Drag(hand, new(hand.X - 71, hand.Y - 45));
        var now = There(rig, part);
        double step = rig.Edit.GridSpacing / rig.Things.Desk.Scale;
        Assert.True(Math.Abs(now.X / step - Math.Round(now.X / step)) < 1e-6 && Math.Abs(now.Y / step - Math.Round(now.Y / step)) < 1e-6 && now.X < was.X, now.ToString());
        rig.Edit.BypassSnap = true;
        rig.Edit.Press(new(now.Center.X, now.Bottom - 8));
        rig.Edit.Move(new(now.Center.X + 7, now.Bottom - 8));
        Assert.Equal(7, There(rig, part).X - now.X, 3);
        rig.Edit.Release(new(now.Center.X + 7, now.Bottom - 8));

        // The buttons of the target twice as large, and one row of the bar.
        void Choose(EnbUiGroup of, string label)
        {
            if (rig.Edit.OptionsOpen != of) rig.Click(rig.Edit.OptionsAction(of));
            Assert.Equal(of, rig.Edit.OptionsOpen);
            rig.Click(rig.Edit.OptionRows().Single(r => r.Label == label).Row);
        }

        Choose(EnbUiGroup.TargetFrame, "Buttons 150%");
        Choose(EnbUiGroup.TargetFrame, "Buttons 200%");
        Assert.True(rig.Layout.Option(EnbModernMeasures.VerbSizeOption + "200") && !rig.Layout.Option(EnbModernMeasures.VerbSizeOption + "150"));

        // The background of the small buttons, with the slider in their list: seen at once.
        var buttons = rig.Things.Modern!.Screen.Buttons;
        float Solid() => buttons.Elements.OfType<EnbOwnFrame>().First().Opacity;
        if (rig.Edit.OptionsOpen != EnbUiGroup.Utility) rig.Click(rig.Edit.OptionsAction(EnbUiGroup.Utility));
        var line = rig.Edit.OptionRows().Single(static r => r.Label == "Background").Row;
        var track = rig.Edit.SliderIn(line);
        Assert.Equal(1f, Solid());
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, track.Center);
        Assert.Equal("How solid this bar's background is. Applies to every profile.", rig.Edit.Tip());
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, track.Center);
        rig.Turns();
        Assert.Equal(.5f, Solid(), .011f);
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, new(track.X - 40, track.Center.Y + 60)); // beyond its end
        rig.Turns();
        Assert.Equal((0f, 0d), (Solid(), rig.Layout.Level(EnbModernMeasures.MicroBackgroundOption)));
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(track.X - 40, track.Center.Y));
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, track.Center);
        rig.Turns();
        Assert.Equal(0f, Solid()); // he has let go
        rig.Things.Desk.Grounds.SetAll(.8);
        rig.Turns();
        Assert.Equal(0f, Solid());
        rig.Layout.SetLevel(EnbModernMeasures.MicroBackgroundOption, .3);
        rig.Layout.SetLevel(EnbModernMeasures.MicroBackgroundOption, .35);
        Assert.Equal(["Utility/Background=35"], rig.Layout.Document.Options.Where(static o => o.StartsWith("Utility/Background", StringComparison.Ordinal)));
        rig.Layout.SetLevel(EnbModernMeasures.MicroBackgroundOption, 1);
        Assert.DoesNotContain(rig.Layout.Document.Options, static o => o.StartsWith("Utility/Background", StringComparison.Ordinal));
        rig.Layout.SetLevel(EnbModernMeasures.MicroBackgroundOption, .35);

        // Another program comes to the front while he drags.
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, new(now.Center.X, now.Bottom - 8));
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, new(now.Center.X, now.Bottom - 8));
        Assert.True(rig.Edit.Dragging);
        rig.Client.Surface.IsFront = false;
        rig.Turns();
        Assert.False(rig.Edit.Dragging);
        rig.Client.Surface.IsFront = true;
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(now.Center.X, now.Bottom - 8));
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, new(now.Center.X, now.Bottom - 8));
        Assert.True(rig.Edit.Dragging);
        ((IEnbOwnWindow)rig.Window).Rests(true); // the client loads: he lets go, and what he has done stays
        Assert.True(!rig.Edit.Dragging && rig.Window.IsOpen && rig.Layout.Editing);
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(now.Center.X, now.Bottom - 8));
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, new(now.Center.X, now.Bottom - 8));
        Assert.True(rig.Edit.Dragging);
        rig.Dock(true);
        Assert.False(rig.Edit.Dragging);
        Assert.True(rig.Window.IsOpen);
        rig.Dock(false);
        rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(now.Center.X, now.Bottom - 8));

        rig.Click(rig.Edit.Action(10));
        void Delete(bool yes)
        {
            rig.Click(rig.Edit.Action(11));
            Assert.True(rig.Edit.ConfirmDelete);
            var words = rig.Window.QuestionPlaces;
            rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, words.Yes.Center);
            rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, words.Yes.Center);
            rig.Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, words.No.Center);
            rig.Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, words.No.Center);
            Assert.True(rig.Edit.ConfirmDelete); // it was not a click on either
            rig.Click(yes ? words.Yes : words.No);
            Assert.False(rig.Edit.ConfirmDelete);
        }

        Delete(false);
        Assert.Equal("wasd", rig.Layout.Selected?.Name);
        rig.Click(rig.Edit.Action(11));
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.True(!rig.Edit.ConfirmDelete && rig.Edit.Managing && rig.Layout.Selected is not null);
        // Alt+N and Alt+Y answer; the letter alone does not.
        void Answers(ushort key, ushort flags)
        {
            var e = new EnbInputEvent { Key = key, Flags = flags };
            Assert.True(rig.Window.Key(in e));
        }

        rig.Click(rig.Edit.Action(11));
        Answers('Y', 0);
        Assert.True(rig.Edit.ConfirmDelete);
        Answers('N', 0x400);
        Assert.Equal((false, "wasd"), (rig.Edit.ConfirmDelete, rig.Layout.Selected?.Name));
        rig.Layout.Create("other", false);
        rig.Turns();
        rig.Click(rig.Edit.Action(11));
        Answers('Y', 0x400);
        Assert.Equal((false, "wasd"), (rig.Edit.ConfirmDelete, Assert.Single(rig.Layout.Document.Profiles).Name));
        rig.Layout.Select(rig.Layout.Document.Profiles[0].Id);
        rig.Turns();
        Delete(true);
        Assert.True(rig.Layout.Locked && rig.Layout.Document.Profiles.Count == 0);
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.True(rig.Window.IsOpen && !rig.Edit.Managing);
        rig.Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.False(rig.Window.IsOpen);
        Assert.Null((rig.Session.ChatPanel as EnbChatPanel)?.Page104); // Escape was the editor's
        // The session ends while he is at it: nothing is kept.
        rig.Window.Begin();
        rig.Layout.Create("lost", false);
        rig.Turns();
        rig.Click(rig.Edit.Action(10));
        rig.Click(rig.Edit.Action(1));
        rig.Turns();
        Assert.Equal((1, 1), (rig.Edit.Naming, EnbInputHandlers.KeyRepeatCount));
        var layout = rig.Layout;
        rig.Client.Host.End();
        Assert.False(layout.Editing);
        Assert.Equal(0, EnbInputHandlers.KeyRepeatCount); // the next session begins with keys that come once
        Assert.False(File.Exists(FileOf(rig)));
    });

    /// <summary>Opened and closed a hundred times it leaves nothing, and while nothing happens it is not laid out anew. It lies over every other window, also one that comes later.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ItLeavesNothing(bool modern) => With(modern, rig =>
    {
        uint blocks = 0;
        for (int i = 0; i < 100; i++)
        {
            Assert.True(rig.Window.Begin());
            rig.Client.Own.Behind(rig.Client.Host.Kernel!);
            rig.Window.Draw();
            rig.Key0();
            Assert.False(rig.Window.IsOpen);
            if (i == 10) blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }

        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        rig.Window.Begin();
        rig.Turns();
        int layouts = rig.Window.Layouts;
        rig.Turns(10);
        Assert.Equal(layouts, rig.Window.Layouts);
        rig.Things.Desk.Menu.Show("Somebody", "Heading", [new("One", () => { })], new(300, 300));
        Assert.Same(rig.Window, rig.Things.Desk.WindowAt(new(305, 305)));
        rig.Things.Desk.Menu.Close();
        rig.Edit.Cancel();
        rig.Turns();
        Assert.False(rig.Window.IsOpen);
    });
}
