using System.Reflection;
using System.Text;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What Next has added to the original interface, in the whole ported client as the program makes it, reached as the player does it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClassicWholeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-classic-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // The client has heard it, and has made two pictures since.
    private static void Heard(Whole client)
    {
        client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the events");
        int shown = client.Surface.Presented;
        client.Until(() => client.Surface.Presented >= shown + 2, "two pictures");
    }

    private static void Mouse(Whole client, SDL_EventType type, EnbUiPoint at)
    {
        (client.Surface.X, client.Surface.Y) = ((float)(at.X / 640 * client.Surface.PixelWidth), (float)(at.Y / 480 * client.Surface.PixelHeight));
        SDL_Event e = default;
        e.type = (uint)type;
        if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
        else (e.button.button, e.button.x, e.button.y) = (1, client.Surface.X, client.Surface.Y);
        client.Surface.Events.Enqueue(e);
        Heard(client);
    }

    private static void Click(Whole client, in EnbAABoxClass box)
    {
        var at = new EnbUiPoint(320 + box.Center.X, 240 - box.Center.Y);
        Mouse(client, SDL_EventType.SDL_EVENT_MOUSE_MOTION, at);
        Mouse(client, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, at);
        Mouse(client, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, at);
    }

    private static string[] Said(Whole client)
    {
        var lines = client.Own.Lines;
        var all = new List<string>();
        for (long i = lines.First; i < lines.End; i++) all.Add(lines[i].Text.ToString());
        return [.. all];
    }

    private static string[] TextsOf(EnbComboBox menu) => [.. Enumerable.Range(0, menu.Count).Select(i => Encoding.ASCII.GetString(menu.GetText(i)).TrimEnd('\0'))];

    /// <summary>The five menus at the top of the original chat have the lines they had before: retail's, and Next's own behind them; "Quick Setup" is the first of the options. Each of Next's pages of the options opens with its line, and closes with OK without retail's menu of the options, as the pages of
    /// retail do that were opened there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenusAtTheTop() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false));
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        Heard(client);
        var panel = Assert.IsType<EnbChatPanel>(session.ChatPanel);
        Assert.Equal(["Set Channels", "Set Messages", "Ignore List", "Reply List", "Private Channel", "---------------------", "-send to:-"], TextsOf(panel.MenusC0[0]!).Take(7));
        Assert.Equal(["Find / Leave", "Friends List", "Guild Info"], TextsOf(panel.MenusC0[1]!));
        var menu = panel.MenusC0[2]!;
        string[] retail = ["Quick Setup", "Camera", "Control", "Interface", "Graphics", "Sound", "Chat Font", "Credits"], own = ["Advanced Graphics", "Social", "Navigation", "Quality of Life", "Modern UI", "Labels"];
        Assert.Equal([.. retail, .. own], TextsOf(menu));
        Assert.Equal(["Loop", "Dive", "Barrel Left", "Barrel Right", "Spin Left", "Spin Right", "Wing Wave"], TextsOf(panel.MenusC0[4]!));
        for (int i = 0; i < own.Length; i++)
        {
            Click(client, menu.TitleD4.Text68.GetBoundingBox());
            client.Until(() => menu.StateC8 == EnbComboBox.Way.Open, "the menu");
            Heard(client);
            Assert.True(menu.GetLine(retail.Length + i).IsCommand78);
            Click(client, menu.GetLine(retail.Length + i).Text68.GetBoundingBox());
            client.Until(() => panel.PageF8 is { Open7C: true }, own[i]);
            Assert.Equal((own[i], i - 1), (own[i], panel.PageF8 is EnbOptionNextWindow page ? page.What : panel.PageF8 is EnbOptionDisplayWindow ? -1 : -2));
            Heard(client);
            Assert.True(panel.PageF8!.OnAction(EnbOptionNextWindow.Ok));
            client.Until(() => panel.PageF8 is null, own[i] + " goes");
            for (int n = 0; n < 5; n++) Assert.True(client.Host.Turn());
            Assert.Null(panel.Page104);
            client.Until(() => menu.StateC8 == EnbComboBox.Way.Shut, "the menu is shut");
        }

        // It stands here.
        Click(client, menu.TitleD4.Text68.GetBoundingBox());
        client.Until(() => menu.StateC8 == EnbComboBox.Way.Open, "the menu");
        Heard(client);
        Assert.True(menu.GetLine(0).IsCommand78);
        Click(client, menu.GetLine(0).Text68.GetBoundingBox());
        client.Until(() => session.ShownQuestion is { Open7C: true }, "the question of Quick Setup");
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The places the original windows and the client have for a thing of Next's own, which are empty with the original interface; each with the reason.</summary>
    private static readonly (string Name, string Why)[] s_empty =
    [
        ("EnbClientWorld.NextLogin", "of the login, not of the game: EnbClientWorldTests"),
        ("EnbGutterData.OwnDistance", "made with the sign of an object: NextLabelsTests"),
        ("EnbMissionWindow.OwnMissions", "made when the player opens his missions: NextPanelsTests, NextClicksTests"),
        ("EnbMissionWindow.OwnTrack", "the same"),
        ("EnbMissionWindow.OwnWord", "the same"),
        ("EnbOpenGlDX8Device.OwnProgram", "a program of the graphics card, nothing the player has"),
        ("EnbPlayerWindows.OwnCharacter", "the Modern UI's"),
        ("EnbPlayerWindows.OwnMaps", "the Modern UI's"),
        ("EnbSClient.OwnChatKeys", "the Modern UI's"),
        ("EnbSClient.OwnEscape", "the Modern UI's"),
        ("EnbSClient.OwnLocks", "the Modern UI's"),
        ("EnbStarMapPip.OwnDrawing", "made when the player opens the map: NextMapMarkerTests"),
        ("EnbStarMapPip.OwnRouteLine", "made when the player puts a way of the warp together: NextWarpRouteTests"),
        ("EnbStarMapWindow.OwnButton", "the same"),
        ("EnbStarMapWindow.OwnHand", "the same"),
        ("EnbStationRoom.OwnWalk", "in a station: NextMultiboxStationTests"),
    ];

    // Every such place: a member "Own..." or "Next..." of a class that is not Next's own, with what is in it in this client.
    private static List<(string Name, object? Value)> Places(params object[] there)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var all = new List<(string Name, object? Value)>();
        foreach (var type in typeof(EnbSClient).Assembly.GetTypes().Where(static t => !t.IsNested && !t.IsInterface && !t.ContainsGenericParameters && !EnbOwnThingsTests.IsOwn(t) && !t.Name.StartsWith("EnbModern", StringComparison.Ordinal)))
            foreach (var member in type.GetMembers(All))
            {
                if (!(member.Name.StartsWith("Own", StringComparison.Ordinal) || member.Name.StartsWith("Next", StringComparison.Ordinal)) || member.Name.Length < 5 || !char.IsUpper(member.Name[member.Name[0] == 'O' ? 3 : 4])) continue;
                var of = member switch { FieldInfo f => f.FieldType, PropertyInfo p when p.GetIndexParameters().Length == 0 => p.PropertyType, _ => typeof(int) };
                if (of.IsValueType || of.IsPointer || member.Name[0] == 'N' && !of.Name.Contains("Next", StringComparison.Ordinal)) continue;
                bool fixedOne = member is FieldInfo { IsStatic: true } || member is PropertyInfo { GetMethod.IsStatic: true };
                object? one = there.FirstOrDefault(type.IsInstanceOfType);
                all.Add((type.Name + "." + member.Name, !fixedOne && one is null ? null : member is FieldInfo field ? field.GetValue(one) : ((PropertyInfo)member).GetValue(one)));
            }

        return all;
    }

    /// <summary>All that Next adds to the original interface at once, as a player has it who has switched everything on: each is there, none of the Modern UI's windows is; what has an option goes with it; and all of it is there again after a turn with the
    /// Modern UI. What each of them does when it is clicked is held by its own test.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllAdditionsTogether() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false));
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        Heard(client);
        var (things, windows, panel) = (client.Own.Things!, (EnbPlayerWindows)session.Player1284!, (EnbChatPanel)session.ChatPanel!);
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        void Turns(int count) { for (int i = 0; i < count; i++) Assert.True(client.Host.Turn()); }
        void Chooses(bool all, bool modern = false)
        {
            things.TakeCharacter(new() { RoutePlanner = all, AutoPilot = all });
            var options = session.OwnOptions!;
            options.Keep(options.Kept with { Multibox = options.Kept.Multibox with { Enabled = all, EnableDamageMeter = all } });
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { LootAll = all, FixedTooltips = all, MissionTracker = all, ModernUi = modern } });
            Turns(6);
        }

        static bool IsSeen(EnbGadget? button) => (button is EnbNextRoundButton round ? round.Object30 : (button as EnbUiButtonGadget)?.Object30) is { } robj && !robj.IsHidden();
        string[] There() => [.. new (string Name, bool Is)[]
        {
            ("autopilot", IsSeen(cockpit.NextAutopilot)), ("damage meter", IsSeen(cockpit.NextMeter)), ("loot all", cockpit.HulkC8!.LootAllOf is not null && cockpit.HarvestCC!.LootAllOf is not null),
            ("multibox", IsSeen(windows.Multibox)), ("circles", things.Circles.IsOpen), ("route planner", windows.StarMapA8!.OwnRoutes == things.Play.Routes), ("tooltips", things.Desk.TooltipArea is not null),
            ("edit mode", panel.Page104 is EnbQuitWindow { OwnEdit: { } edit } && IsSeen(edit)), ("pages", TextsOf(panel.MenusC0[2]!).Contains("Quality of Life")), ("report", TextsOf(panel.MenusC0[3]!).Contains("Send a report")), ("Modern UI", things.Modern is not null),
        }.Where(static x => x.Is).Select(static x => x.Name)];

        string[] always = ["circles", "edit mode", "pages", "report"], all = ["autopilot", "damage meter", "loot all", "multibox", "circles", "route planner", "tooltips", "edit mode", "pages", "report"];
        panel.SetNextOptionsPage(2);
        client.Until(() => panel.Page104 is EnbQuitWindow { Open7C: true }, "the way out");
        Chooses(true);
        Assert.Equal(all, There());
        var places = Places(session, windows, cockpit, panel, panel.Page104!, windows.StarMapA8!);
        Assert.True(places.Count > 20, places.Count.ToString());
        EnbOwnThingsTests.Differ(places.Where(static p => p.Value is null).Select(static p => p.Name), s_empty, "a place for a thing of Next's own that is empty with the original interface");
        Chooses(false);
        Assert.Equal(always, There());
        Chooses(true, true);
        Assert.Contains("Modern UI", There());
        Assert.DoesNotContain("circles", There());
        Chooses(true);
        if (panel.Page104 is not EnbQuitWindow { Open7C: true })
        {
            panel.SetNextOptionsPage(2);
            client.Until(() => panel.Page104 is EnbQuitWindow { Open7C: true }, "the way out again");
            Turns(3);
        }

        Assert.Equal(all, There());
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>"Send a report" is in the menu "Help" of the original chat, and does what "/report" does; behind it is "Save black box", which does what "/blackbox" does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AReportFromTheHelp() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false));
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        Heard(client);
        var panel = Assert.IsType<EnbChatPanel>(session.ChatPanel);
        var menu = panel.MenusC0[3]!;
        Assert.Equal(["Commands", "Get Help", "Self Help", "Captain's Log", "Send a report", "Save black box"], TextsOf(menu));
        Click(client, menu.TitleD4.Text68.GetBoundingBox());
        client.Until(() => menu.StateC8 == EnbComboBox.Way.Open, "the menu");
        Heard(client);
        Assert.DoesNotContain(Said(client), static l => l.Contains("Recording 30 seconds"));
        Assert.True(menu.GetLine(4).IsCommand78);
        Click(client, menu.GetLine(4).Text68.GetBoundingBox());
        client.Until(() => Said(client).Any(static l => l.Contains("Recording 30 seconds")), "the report");
        client.Until(() => menu.StateC8 == EnbComboBox.Way.Shut, "the end of the menu");
        Click(client, menu.TitleD4.Text68.GetBoundingBox());
        client.Until(() => menu.StateC8 == EnbComboBox.Way.Open, "the menu again");
        Heard(client);
        Click(client, menu.GetLine(5).Text68.GetBoundingBox());
        client.Until(() => Said(client).Any(static l => l.Contains("already being recorded")), "the box"); // this client has none
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });
}
