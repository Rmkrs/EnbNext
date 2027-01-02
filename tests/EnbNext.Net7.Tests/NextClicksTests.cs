using System.Reflection;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What Next has put into the client's own windows, clicked as the player does: events of the window through the whole client as the program makes it. The tests of the windows themselves call what a click does, and do not say that a click arrives.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClicksTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-clicks-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private void With(EnbQualityOfLifeOptions choices, Action<Whole, EnbSClient, Hands> body) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: choices, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        body(client, session, new Hands(client));
    });

    // The button of a window by the number of what it does.
    private static EnbGadget Of(EnbInterfaceWindow window, int id)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object entries = typeof(EnbWindowGadgets).GetField("_list", all)!.GetValue(window.Gadgets64)!;
        for (object? node = Get(entries, "Head"); node is not null; node = Get(node, "Next0"))
        {
            object entry = entries.GetType().GetMethod("DataOf", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(null, [node])!;
            if ((int)Get(entry, "Id")! == id) return (EnbGadget)Get(entry, "Gadget")!;
        }

        throw new InvalidOperationException("no button " + id);
        static object? Get(object of, string name) => of.GetType().GetField(name, all) is { } field ? field.GetValue(of) : of.GetType().GetProperty(name, all)!.GetValue(of);
    }

    private static T Page<T>(Whole client, EnbSClient session) where T : EnbOptionPage
    {
        var chat = (EnbChatPanel)session.ChatPanel!;
        client.Until(() => chat.Page104 is T { Value98: 0 }, typeof(T).Name);
        return (T)chat.Page104!;
    }

    /// <summary>The menu of the options, a page of Next's, its switches, its slider, "Ok" and "Cancel"; and the page of the display with its switches and a list.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePagesOfTheOptions() => With(new(WaypointArrow: true), (client, session, hands) =>
    {
        var options = client.Own.Options;
        ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
        var menu = Page<EnbOptionsMenuWindow>(client, session);
        hands.Click(menu.Own(EnbOptionNextWindow.Navigation)!, "Navigation");
        var page = Page<EnbOptionNextWindow>(client, session);
        Assert.Equal(EnbOptionNextWindow.Navigation, page.What);
        Assert.False(page.Now.RoutePlanner || page.Now.AutoPilot);
        hands.Click(page.Switch(1)!, "Auto Pilot, which cannot be chosen yet");
        Assert.False(page.Now.AutoPilot);
        hands.Click(page.Switch(0)!, "Route Planner");
        Assert.True(page.Now.RoutePlanner);
        hands.Click(page.Switch(1)!, "Auto Pilot");
        Assert.True(page.Now.AutoPilot);
        int size = page.Now.Quality.ArrowSizePercent;
        hands.Click(page.Slide(Array.FindIndex(page.Rows, static r => r.Slides is { Unit: "%" }))!, "a larger arrow", .97f);
        client.Until(() => page.Now.Quality.ArrowSizePercent > size, "a larger arrow");
        Assert.False(options.Kept.RoutePlanner);
        hands.Click(Of(page, EnbOptionNextWindow.Ok), "Ok");
        menu = Page<EnbOptionsMenuWindow>(client, session);
        Assert.True(options.Kept.RoutePlanner && options.Kept.AutoPilot && options.Kept.Quality.ArrowSizePercent > size);

        hands.Click(menu.Own(EnbOptionNextWindow.Quality)!, "Quality of Life");
        page = Page<EnbOptionNextWindow>(client, session);
        // The wheel: over each of the two sliders it turns that one alone, and over a switch none.
        hands.Click(page.Switch(2)!, "the damage meter");
        var (pause, speed) = (page.Slide(3)!, page.Slide(Array.IndexOf(page.Rows, EnbOptionNextWindow.TurnSpeed))!);
        (int, int) Sliders() => (page.Now.Multibox.EncounterPauseSeconds, page.Now.Quality.TurnSpeedPercent);
        var was = Sliders();
        Wheel(speed);
        Assert.Equal(was.Item1, Sliders().Item1);
        Assert.NotEqual(was.Item2, Sliders().Item2);
        was = Sliders();
        Wheel(pause);
        Assert.NotEqual(was.Item1, Sliders().Item1);
        Assert.Equal(was.Item2, Sliders().Item2);

        void Wheel(EnbSliderGadget over)
        {
            float x = (over.Left_A4 + over.Right_AC) / 2, y = (over.Top_B0 + over.Bottom_A8) / 2;
            (client.Surface.X, client.Surface.Y) = ((x + 320f) / 640f * client.Surface.PixelWidth, (240f - y) / 480f * client.Surface.PixelHeight);
            SDL.SDL_Event e = default;
            e.type = (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            (e.wheel.y, e.wheel.integer_y, e.wheel.mouse_x, e.wheel.mouse_y) = (1f, 1, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            hands.Heard();
        }

        hands.Click(page.Switch(4)!, "Loot all");
        Assert.True(options.Now.LootAll);
        hands.Click(Of(page, EnbOptionNextWindow.Cancel), "Cancel");
        menu = Page<EnbOptionsMenuWindow>(client, session);
        Assert.False(options.Now.LootAll || options.Kept.Quality.LootAll);

        // The display: what is chosen is there at once, and "Cancel" gives it back.
        var display = session.OwnDisplay!;
        hands.Click(menu.Own(EnbOptionsMenuWindow.Advanced)!, "Advanced Graphics");
        var graphics = Page<EnbOptionDisplayWindow>(client, session);
        var (better, scale) = (display.Enhanced.Enabled, display.UiScale);
        hands.Click(graphics.Switch(0)!, "Enhanced graphics");
        Assert.NotEqual(better, display.Enhanced.Enabled);
        hands.Click(Of(graphics, EnbOptionDisplayWindow.FirstList + EnbOptionDisplayWindow.Scale), "the list of the scales");
        int other = Enumerable.Range(0, display.UiScales.Count).First(i => display.UiScales[i] != scale && display.UiScales[i] is not null);
        hands.Click(Of(graphics, EnbOptionDisplayWindow.FirstLine + EnbOptionDisplayWindow.Scale * EnbOptionDisplayWindow.Most + other), "another scale");
        Assert.Equal(display.UiScales[other], display.UiScale);
        hands.Click(Of(graphics, EnbOptionDisplayWindow.Cancel), "Cancel");
        menu = Page<EnbOptionsMenuWindow>(client, session);
        Assert.Equal((better, scale), (display.Enhanced.Enabled, display.UiScale));

        // Retail's page of the graphics: whose size it is, and the sizes of the window.
        client.Surface.Sizes = [new(1024, 768, EnbDisplayMode.Windowed), new(800, 600, EnbDisplayMode.Windowed)];
        hands.Click(Of(menu, 5), "Graphics");
        var sizes = Page<EnbOptionSliderWindow>(client, session);
        Assert.True(display.CanChoose && !display.IsOwn);
        hands.Click(Of(sizes, EnbOptionSliderWindow.ForCharacter), "the character's own");
        Assert.True(display.IsOwn);
        hands.Click(Of(sizes, EnbOptionSliderWindow.ForAll), "for all");
        Assert.False(display.IsOwn);
        hands.Click(sizes.Button(EnbOptionSliderWindow.Resolution)!, "the list of the sizes");
        Assert.True(sizes.SizeList!.IsOpen);
        hands.Click(Of(sizes, EnbOptionSliderWindow.FirstSize + 1), "800 x 600");
        client.Until(() => display.Size.Width == 800, "the other size");
        hands.Click(Of(sizes, EnbOptionPage.ExitId), "the way out");
        client.Until(() => ((EnbChatPanel)session.ChatPanel!).Page104 is null, "no page");

        // The sound while another window is in front.
        ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
        menu = Page<EnbOptionsMenuWindow>(client, session);
        hands.Click(Of(menu, 6), "Sound");
        var sound = Page<EnbOptionSliderWindow>(client, session);
        bool mutes = sound.MuteSwitch!.On64;
        hands.Click(sound.MuteSwitch, "the sound in the background");
        Assert.NotEqual(mutes, sound.MuteSwitch.On64);
    });

    /// <summary>"Track" in the client's own window of the missions: on with a click and off with the next.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMissionIsTracked() => With(new(MissionTracker: true), (client, session, hands) =>
    {
        var missions = client.Own.Things!.Play.Missions;
        var list = &((EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->Missions;
        list->Property.State = 1;
        var mission = (EnbMissionAuxData*)list->Begin[0];
        NextOwnWorld.Set(&mission->ID, 500);
        NextOwnWorld.Set(&mission->Name, "One");
        NextOwnWorld.Set(&mission->StartTime, 10);
        NextOwnWorld.Set(&mission->Stage, 1);
        NextOwnWorld.Set(&mission->StageCount, 1);
        NextOwnWorld.Set(&mission->IsTimed, (byte)0);
        NextOwnWorld.Set(&mission->IsComplete, (byte)0);
        NextOwnWorld.Set(&((EnbMissionStageAuxData*)mission->Stages.Begin[0])->Text, "First.");
        var windows = (EnbPlayerWindows)session.Player1284!;
        windows.Toggle(EnbPlayerWindows.Character);
        var character = (EnbCharacterWindow)windows.CharacterA4!;
        hands.Click(character.GetButton(EnbCharacterWindow.MissionsTab), "the missions");
        var window = character.MissionsB8!;
        client.Until(() => window.Open7C, "the missions");
        hands.Click(Of(window, 1), "the first mission");
        var button = window.OwnTrack!;
        client.Until(button.IsEnabled, "Track");
        Assert.False(missions.IsTracked(500));
        hands.Click(button, "Track");
        Assert.True(missions.IsTracked(500));
        hands.Click(button, "Untrack");
        Assert.False(missions.IsTracked(500));
        hands.PressAndLeave(button, "Track");
        Assert.True(missions.IsTracked(500)); // as any button of the client's
        hands.Click(button, "Untrack");
        Assert.False(missions.IsTracked(500));
    });

    private static int t_sent;
    private static delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void> t_send;

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Sent(int target, int level, int inner, int width, int height, int border, int format, int type, void* pixels)
    {
        t_sent++;
        t_send(target, level, inner, width, height, border, format, type, pixels);
    }

    /// <summary>The list of the missions is dragged: each step moves it, and no texture is made and sent to the card for it. Measuring a text makes none at all, and a text that stays the same is not sent again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTrackerIsDraggedAndNothingIsSent() => With(new(MissionTracker: true), (client, session, hands) =>
    {
        var missions = client.Own.Things!.Play.Missions;
        var list = &((EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->Missions;
        list->Property.State = 1;
        for (int i = 0; i < 2; i++)
        {
            var mission = (EnbMissionAuxData*)list->Begin[i];
            NextOwnWorld.Set(&mission->ID, 500 + i);
            NextOwnWorld.Set(&mission->Name, "A long way");
            NextOwnWorld.Set(&mission->StartTime, 10 + i);
            NextOwnWorld.Set(&mission->Stage, 1);
            NextOwnWorld.Set(&mission->StageCount, 1);
            NextOwnWorld.Set(&mission->IsTimed, (byte)0);
            NextOwnWorld.Set(&mission->IsComplete, (byte)0);
            NextOwnWorld.Set(&((EnbMissionStageAuxData*)mission->Stages.Begin[0])->Text, "Travel to the station in the next sector and bring back what you are given there.");
            missions.Toggle(500 + i);
        }

        var tracker = missions.Show(client.Own.Things.Desk);
        client.Until(() => tracker.IsOpen && tracker.Hits.Count(static h => h.Part == EnbOwnMissionTracker.Mission) == 2, "the tracker");
        var gl = (EnbNext.Rendering.OpenGL.EnbGlApi)typeof(EnbOpenGlDX8Device).GetProperty("_gl", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(EnbW3DAssetManager.Instance!.Dx8!.Device)!;
        var send = typeof(EnbNext.Rendering.OpenGL.EnbGlApi).GetField("pTexImage2D", BindingFlags.Instance | BindingFlags.NonPublic)!;
        nint before = (nint)send.GetValue(gl)!;
        t_send = (delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)before;
        send.SetValue(gl, (nint)(delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)&Sent);
        try
        {
            var at = tracker.Hits.First(static h => h.Part == EnbOwnMissionTracker.Mission).Bounds.Center;
            hands.Move(tracker.Desk, at);
            hands.Button(true);
            hands.Move(tracker.Desk, new(at.X - 20, at.Y));
            var (from, layouts) = (tracker.Bounds, tracker.Layouts);
            t_sent = 0;
            for (int i = 1; i <= 10; i++) hands.Move(tracker.Desk, new(at.X - 20 - i * 8, at.Y + i * 3));
            Assert.Equal((-80, 30), (Math.Round(tracker.Bounds.X - from.X), Math.Round(tracker.Bounds.Y - from.Y)));
            Assert.True(tracker.Layouts >= layouts + 10);
            Assert.Equal(0, t_sent);
            hands.Button(false);

            using var text = new EnbOwnRetailText("FONT_SMALL");
            t_sent = 0;
            double wide = 0;
            foreach (char c in "measured") wide += text.Set([c]) ? text.Width : 0;
            Assert.True(text.Set("measured") && text.Width == wide && text.Height > 0);
            Assert.Equal(0, t_sent);
            Assert.NotNull(text.Texture);
            int once = t_sent;
            Assert.True(once > 0 && text.Set("measured"));
            Assert.NotNull(text.Texture);
            Assert.Equal(once, t_sent);
        }
        finally { send.SetValue(gl, before); }
    });

    /// <summary>The button for a new marker in the client's own window of the maps.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMarkerIsAdded() => With(new(MapMarkers: true), (client, session, hands) =>
    {
        var marks = client.Own.Things!.Play.Waypoints.Marks;
        var windows = (EnbPlayerWindows)session.Player1284!;
        windows.Toggle(EnbPlayerWindows.Map);
        var window = windows.StarMapA8!;
        client.Until(() => window.OwnButton is { } its && its.IsEnabled(), "the button");
        hands.Click(window.OwnButton!, "the marker");
        Assert.True(marks.IsAdding);
        hands.Click(window.OwnButton!, "the marker, not after all");
        Assert.False(marks.IsAdding);
    });

    /// <summary>"My characters" in the client's own look: the arrow folds it and unfolds it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void MyCharactersAreFolded() => With(new(), (client, session, hands) =>
    {
        var (options, panel) = (client.Own.Options, client.Own.Things!.Characters);
        options.Keep(options.Kept with { Multibox = new(true, ShowCharacterPanel: true) });
        // He plays with a saved group; the others of it are not there.
        SavedLoginGroup group = new(Guid.NewGuid(), "Traders", client.Host.Server, [new(Guid.NewGuid(), Guid.NewGuid(), "Somebody"), new(Guid.NewGuid(), Guid.NewGuid(), "Another")]);
        File.WriteAllText(Path.Combine(client.Folder, "groups.json"), System.Text.Json.JsonSerializer.Serialize(new[] { group }));
        var characters = (IEnbOwnCharacters)typeof(EnbHostOwnThings).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client.Own)!;
        characters.LookForGroups();
        Assert.Equal(["Traders"], characters.Groups);
        characters.Choose(1);
        client.Until(() => panel.IsOpen, "the panel");
        hands.Heard();
        EnbOwnWindow.Hit Arrow() => panel.Hits.First(static h => h.Part == EnbOwnMyCharacters.Fold && h.Bounds.Width > 0);
        foreach (bool folded in new[] { true, false })
        {
            hands.Click(panel, Arrow());
            Assert.Equal(folded, panel.IsFolded);
        }
    });

    /// <summary>"Quit" on another of his clients, in both looks: that client is asked to leave, and this one stays.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherClientIsAskedToQuit(bool modern) => With(new(ModernUi: modern), (client, session, hands) =>
    {
        var (options, things) = (client.Own.Options, client.Own.Things!);
        var panel = things.Characters;
        var characters = (IEnbOwnCharacters)typeof(EnbHostOwnThings).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client.Own)!;
        var ann = new MultiboxState(Guid.NewGuid(), client.Host.Server, default, 3, "Ann", 4711, null, false, false, [], "Luna", null, false) { Context = new(3, 4711, 4712, 1, 1) };
        var other = new MultiboxPeer(client.Own.Others, ann);
        try
        {
            options.Keep(options.Kept with { Multibox = new(true, ShowCharacterPanel: true) });
            characters.Claim(); // this client shows it, and not the other one
            int Row() => Array.FindIndex([.. characters.Rows], static r => r is { Name: "Ann", CanQuit: true });
            client.Until(() => panel.IsOpen && Row() >= 0, "the panel with the two");
            Assert.False(characters.Rows.Single(static r => r.Name != "Ann").CanQuit);
            hands.Heard();
            hands.Move(panel.Desk, panel.Hits.Last(h => h.Part == EnbOwnMyCharacters.Row && h.Index == Row()).Bounds.Center);
            hands.Button(true, 3);
            hands.Button(false, 3);
            hands.Heard();
            if (modern)
            {
                Assert.Equal("Quit", panel.Desk.Menu.Entries.Last().Label); // the last one, away from the others
                hands.Move(panel.Desk, panel.Desk.Menu.Entries.Last().Bounds.Center);
                hands.Button(true);
                hands.Button(false);
            }
            else hands.Click(panel, panel.Hits.Last(static h => h.Part == EnbOwnMyCharacters.Leave));
            MultiboxMessage? heard = null;
            client.Until(() => other.TryReceive(out heard), "Ann hears of it");
            Assert.Equal(("event", "leaveGame", 4711u), (heard!.Kind, heard.Action, heard.Command!.Target));
            Assert.False(session.ShownQuestion is { Open7C: true });
            Assert.Equal(0, session.LogoffKind138C);
        }
        finally { other.DisposeAsync().AsTask().Wait(); }
    });

    /// <summary>The menu of multibox: a switch in it, and a press beside it closes it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuOfMultibox() => With(new(), (client, session, hands) =>
    {
        var (options, menu) = (client.Own.Options, client.Own.Things!.Multibox);
        options.Keep(options.Kept with { Multibox = new(true) });
        hands.Heard();
        var size = menu.Desk.Size;
        menu.Toggle(() => new(size.Width / 2, size.Height / 2, 20, 20));
        hands.Heard();
        Assert.True(menu.IsOpen);
        var before = options.Kept.Multibox;
        hands.Click(menu, menu.Hits.First(static h => h.Part == EnbOwnMultiboxMenu.Switch && h.Bounds.Width > 0));
        Assert.NotEqual((before, true), (options.Kept.Multibox, menu.IsOpen));
        hands.Move(.004f, .004f);
        hands.Button(true);
        hands.Button(false);
        Assert.False(menu.IsOpen);
    });
}
