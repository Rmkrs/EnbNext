using System.Text.Json;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The pages of Next's options in the client's menu of the options, and the file of the character.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextOptionsTests : IDisposable
{
    private readonly EnbOptionPagesTests _around = new();
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-options-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        _around.Dispose();
        Directory.Delete(_root, true);
    }

    private sealed class Keeper(EnbNextChoices first) : IEnbNextChoicesKeeper
    {
        public int Times;
        public EnbNextChoices Kept { get; private set; } = first;

        public void Keep(EnbNextChoices now)
        {
            Times++;
            Kept = now;
        }
    }


    private static readonly EnbNextChoices s_plain = new(new(), new(), new(), false, false);
    private static readonly EnbNextChoices s_all = new(new(AutoAcceptGroupInvites: true, AutoAcceptTrade: true, AutoFormUp: true, LootAll: true, MapSectorShading: true, MapMarkers: true, WaypointArrow: true, WaypointArrowSize: 150, WaypointArrowDistance: false, WaypointArrowHeight: true,
        MissionTracker: true, MissionTrackerStations: true, MissionTrackerBackground: false, MissionTrackerAutoTrack: true, ModernUi: true, FixedTooltips: true, ModernChatTextSize: 15, AlwaysShowLabels: true, LabelKinds: 5, BarPercentages: true, ExperiencePercentages: true, ExperienceValues: true,
        RightClickCancelsTarget: true, HideCorpses: true, KeepLocalOnEscape: true, StationFreeMovement: true, ConnectionIndicator: true, AttackerNames: true, RouteWormholes: true, LagReports: true, LagReportsAutomatic: true, BlackBox: true, BlackBoxAutomatic: true, StrictTargeting: true, StrictHarvestTypes: true, StrictEnemyNames: true, HideWarpTunnel: true, StationLetterKeys: false, OwnPortrait: false, Clock: true, Stopwatch: true, HideHarvestables: true),
        new() { Enabled = true, IncludeCharacterName = true }, new() { Enabled = true, EnableDamageMeter = true, EncounterPauseSeconds = 25 }, true, true);

    // The places of the model as those of the earlier client's page: from the upper left corner of 640 x 480.
    private static Rect RectOf(in EnbAABoxClass box) => new(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);
    private static Rect RectOf(EnbChatPanelBase window, string part) => RectOf(EnbOwnParts.BoxOf(window.Model84!, part));

    private static void Same(Rect here, string what)
        => NextFixed.Is(here.X, here.Y, here.Right, here.Bottom);

    /// <summary>In the whole client as the program makes it: the pages are there, what he chooses goes to its file and to who lives by it, at once where the earlier client's does, and the last thing he does is written although its file was held.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InTheWholeClient() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new EnbHostLoopTests.Client(_root, server, choices: new(WaypointArrow: true));
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.NotNull(client.Own.Things!.Play.Waypoints.Ship);
        var (own, things, play) = (client.Own, client.Own.Things!, client.Own.Things!.Play);
        Assert.Same(own.Options, session.OwnOptions);

        // The button of the meter: an option of the character, in his file at once.
        string box = NextMultiboxFile.PathFor(client.Folder, client.Host.Server.ToUpperInvariant(), client.Host.AccountName.ToLowerInvariant(), (uint)EnbHostLaunch.NumberOf((uint)session.AvatarId));
        EnbMultiboxOptions InFile() => JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(box))!;
        own.Options.Keep(own.Options.Kept with { Multibox = new(ShowDamageMeter: true, EnableDamageMeter: true) });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        var meter = play.Damage.Show(things.Desk);
        Assert.True(InFile() is { ShowDamageMeter: true, EnableDamageMeter: true } && meter.IsOpen);
        play.Damage.Toggle();
        Assert.True(InFile() is { ShowDamageMeter: false, EnableDamageMeter: true });
        Assert.True(client.Host.Turn());
        Assert.True(!meter.IsOpen && !own.Box!.Options.ShowDamageMeter);
        play.Damage.Toggle();
        Assert.True(client.Host.Turn());
        Assert.True(meter.IsOpen);

        // The pages.
        Assert.False(play.Autopilot.IsAllowed);
        session.SetMode(0); // in space, with the chat
        var chat = (EnbChatPanel)session.ChatPanel!;
        T Next<T>() where T : EnbOptionPage
        {
            for (int i = 0; i < 100 && chat.Page104 is not T { Value98: 0 }; i++) Assert.True(client.Host.Turn());
            return Assert.IsType<T>(chat.Page104);
        }

        EnbOptionNextWindow Page(int what)
        {
            Assert.True(Next<EnbOptionsMenuWindow>().OnAction(EnbOptionsMenuWindow.FirstOwn + what));
            return Next<EnbOptionNextWindow>();
        }

        chat.SetNextOptionsPage(1); // "Ok" and "Cancel" come back to the menu
        var page = Page(EnbOptionNextWindow.Navigation);
        page.OnAction(EnbOptionNextWindow.FirstRow);
        page.OnAction(EnbOptionNextWindow.FirstRow + 1);
        Assert.False(play.Autopilot.IsAllowed);
        // The arrow shows itself while its options are chosen; its waypoint is nobody's.
        var arrow = play.Waypoints.Show(things.Desk);
        Assert.True(client.Host.Turn());
        Assert.True(arrow.IsOpen && play.Waypoints.Target is { Label: "Preview" });
        Assert.Null(play.Waypoints.Book.Active);
        page.OnAction(EnbOptionNextWindow.Ok);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.True(!arrow.IsOpen && play.Waypoints.Target is null);
        Assert.True(play.Autopilot.IsAllowed && things.Character.RoutePlanner);
        Assert.True(EnbCharacterInterfaceSettings.Load(client.Host.Account, client.Host.Character, Path.Combine(client.Folder, "characters")).AutoPilotAvailable);
        Assert.True(client.Host.Turn());
        page = Page(EnbOptionNextWindow.Quality);
        page.OnAction(EnbOptionNextWindow.FirstRow + 13);
        Assert.True(client.Host.Turn());
        Assert.True(play.Walk.FreeMovement && client.Host.Window.Preferences.QualityOfLife!.StationFreeMovement == false); // at once
        Assert.False(arrow.IsOpen); // only with the options of the navigation
        page.OnAction(EnbOptionNextWindow.Cancel);
        Assert.True(client.Host.Turn());
        Assert.False(play.Walk.FreeMovement);
        page = Page(EnbOptionNextWindow.Quality);
        page.OnAction(EnbOptionNextWindow.FirstRow + 4);
        page.OnAction(EnbOptionNextWindow.Ok);
        Assert.True(client.Host.Window.Preferences.QualityOfLife is { LootAll: true, WaypointArrow: true });
        Assert.True(client.Host.Turn());
        page = Page(EnbOptionNextWindow.Quality);
        page.OnAction(EnbOptionNextWindow.FirstRow + 13);
        Assert.True(client.Host.Turn());
        Assert.True(play.Walk.FreeMovement);

        // A file that was held is written a second later, while he plays.
        Assert.Empty(client.Told);
        void Held(string path, Action change)
        {
            using var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
            change();
        }

        Held(box, play.Damage.Toggle);
        Assert.True(InFile().ShowDamageMeter);
        client.Until(() => !InFile().ShowDamageMeter, "the meter's file");

        // The last things he does cannot be written at once: the end of the program writes them, before the window goes. The page that stood open keeps nothing.
        string markers = Path.Combine(client.Folder, "map-markers.json"), tracked = Path.Combine(client.Folder, "mission-tracker.json");
        string his = EnbCharacterInterfaceSettings.PathFor(client.Host.Account, client.Host.Character, Path.Combine(client.Folder, "characters"));
        play.Waypoints.Book.Add(11, "Luna", default, "One");
        play.Missions.Toggle(500);
        int told = client.Told.Count();
        Held(box, play.Damage.Toggle);
        Held(markers, () => play.Waypoints.Book.Add(11, "Luna", default, "Last"));
        Held(tracked, () => play.Missions.Toggle(501));
        Held(his, () => own.Options.Keep(own.Options.Kept with { AutoPilot = false }));
        own.Options.Show(own.Options.Kept.Quality with { StationFreeMovement = true });
        Assert.Equal(told + 4, client.Told.Count());
        bool all = false;
        client.Surface.OnHide = () => all = InFile().ShowDamageMeter && new NextMarkerFile(client.Folder, static _ => { }).Book.Notes.Count == 2 && File.ReadAllText(tracked).Contains("501", StringComparison.Ordinal)
            && EnbCharacterInterfaceSettings.Load(client.Host.Account, client.Host.Character, Path.Combine(client.Folder, "characters")) is { RoutePlanner: true, AutoPilot: false };
        client.Host.End();
        Assert.True(all);
        Assert.True(!meter.IsOpen && session.OwnOptions is null && !own.Options.Now.StationFreeMovement);
    });

    private static string TextOf(EnbInterfaceTextElementRenderObj word) => Rig.TextOf(word);

    /// <summary>Without Next's own the menu is retail's; with it the earlier client's buttons stand where the earlier client's do, and each brings its page.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuHasTodaysButtons() => With(s =>
    {
        var menu = Page<EnbOptionsMenuWindow>(s, 1);
        var retail = RectOf(menu, "bttn03");
        Assert.Equal(9, menu.Gadgets64.Count);
        Assert.Null(menu.Own(0));
        Assert.False(menu.OnAction(EnbOptionsMenuWindow.FirstOwn));
        s.Panel.CloseOptionsPage();
        s.Panel.SetNextOptionsPage(EnbChatPanel.OwnPages);
        s.Frame();
        Assert.Null(s.Panel.Page104);

        s.Client.OwnOptions = new(new Keeper(s_plain));
        menu = Page<EnbOptionsMenuWindow>(s, 1);
        Assert.Equal(14, menu.Gadgets64.Count);
        Assert.NotEqual(retail, RectOf(menu, "bttn03"));
        for (int i = 0; i < 7; i++) Same(RectOf(menu, $"bttn{i:00}"), "button " + i);
        Same(RectOf(menu, "frame"), "frame");
        for (int i = 0; i < 5; i++)
        {
            var button = menu.Own(i)!;
            Same(RectOf(button.Object30!.GetBoundingBox()), "Next's " + i);
            Assert.True(button.IsEnabled() && Seen(button));
            NextFixed.Is(TextOf(button.Text34!));
            var word = default(EnbAABoxClass);
            button.Text34!.GetObjectBox(ref word);
            var face = button.Object30.GetBoundingBox();
            Assert.InRange(button.Text34.Transform.M14 + word.Center.X - face.Center.X, -1.1f, 1.1f);
            Assert.InRange(button.Text34.Transform.M24 + word.Center.Y - face.Center.Y, -1.1f, 1.1f);
        }

        for (int i = 0; i < 5; i++)
        {
            menu = Page<EnbOptionsMenuWindow>(s, 1);
            Assert.True(menu.OnAction(EnbOptionsMenuWindow.FirstOwn + i));
            Done(s, menu, EnbChatPanel.OwnPages + i);
            var page = Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + i);
            Assert.Same(EnbOptionNextWindow.Pages[i].Rows, page.Rows);
        }

        menu = Page<EnbOptionsMenuWindow>(s, 1);
        Assert.False(menu.OnAction(EnbOptionsMenuWindow.FirstOwn + 5));
        s.Sounds.Clear();
        Assert.True(menu.OnAction(2)); // retail's own are as they were
        Done(s, menu, 4);
        s.Client.OwnOptions = null;
    });

    /// <summary>Each line of each page, as the earlier client's: its words, whether it is on and can be changed, where it stands, and what a click makes of it, from options that are plain and from others.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(EnbOptionNextWindow.Social, false), InlineData(EnbOptionNextWindow.Social, true)]
    [InlineData(EnbOptionNextWindow.Navigation, false), InlineData(EnbOptionNextWindow.Navigation, true)]
    [InlineData(EnbOptionNextWindow.Quality, false), InlineData(EnbOptionNextWindow.Quality, true)]
    [InlineData(EnbOptionNextWindow.Modern, false), InlineData(EnbOptionNextWindow.Modern, true)]
    [InlineData(EnbOptionNextWindow.Labels, false), InlineData(EnbOptionNextWindow.Labels, true)]
    public void APageIsTodays(int what, bool all) => With(s =>
    {
        var kept = all ? s_all : s_plain;

        s.Client.OwnOptions = new(new Keeper(kept));
        var window = Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + what);
        NextFixed.Is(window.Rows.Length);
        foreach (string part in (string[])["FRAME", "OK", "CANCEL"]) Same(RectOf(window, part.ToLowerInvariant()), part);
        Assert.True(RectOf(window, "frame") is { Y: >= 0, Bottom: <= 480 }, RectOf(window, "frame").ToString()); // the whole screen is 480 high
        Assert.Equal(["Social Options", "Navigation Options", "Quality of Life", "Modern UI", "Object Labels"], EnbOptionNextWindow.Pages.Select(static p => p.Title));
        Assert.Equal(EnbOptionNextWindow.Pages[what].Title, EnbOptionPagesTests.TextOf(window, "title_opt04a"));
        foreach (string name in (string[])["text01", "low", "high"]) Assert.True(EnbAttachedTexts.Instance!.Get(EnbOwnParts.Named(name + "_opt04a"), window.Model84).IsHidden());
        void Compare(string when)
        {
            for (int i = 0; i < window.Rows.Length; i++)
            {
                NextFixed.Is(i, TextOf(window.Word(i)!), window.Word(i)!.Field2FC, window.Switch(i)?.IsEnabled(), window.Switch(i)?.On64, window.Switch(i) is { } box ? RectOf(box.Object30!.GetBoundingBox()) : null, Slide(window)?.IsEnabled());
                if (window.Switch(i) is { } its) Assert.True(Seen(its));
                else Assert.NotNull(window.Slide(i));
            }

            NextFixed.Is((window.Now.Quality, window.Now.Discord, window.Now.Multibox, window.Now.RoutePlanner, window.Now.AutoPilot));
            Assert.Equal(window.Now.Quality, s.Client.OwnOptions!.Now);
        }

        Compare("as it opens");
        if (Slide(window) is not null)
        {
            Same(RectOf(window, "track00"), "track");
        }

        // Each is clicked from the first to the last, and back: what hangs on another one follows it.
        for (int round = 0; round < 2; round++)
            for (int i = 0; i < window.Rows.Length; i++)
            {
                if (window.Switch(i) is not { } its || !its.IsEnabled()) continue;
                s.Sounds.Clear();
                Assert.True(window.OnAction(EnbOptionNextWindow.FirstRow + i));
                its.SetOn(!its.On64); // as the switch does behind it
                Assert.Equal("fontclick.wav", string.Join(" ", s.Sounds));
                Compare($"round {round}, clicked {i}");
            }

        Assert.False(window.OnAction(EnbOptionNextWindow.FirstRow + window.Rows.Length) || window.OnAction(EnbOptionNextWindow.FirstRow - 1));
        s.Client.OwnOptions = null;
    });

    private static EnbSliderGadget? Slide(EnbOptionNextWindow window) => window.Slide(Array.FindIndex(window.Rows, static r => r.Slides is not null));

    /// <summary>The sliders: the number beside the name goes with them, each step is one of the earlier client's, and one that is off stands still.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(EnbOptionNextWindow.Navigation, 8, 16, "Arrow size (50%)", "Arrow size (200%)")]
    [InlineData(EnbOptionNextWindow.Quality, 3, 60, "Encounter pause (1s)", "Encounter pause (60s)")]
    [InlineData(EnbOptionNextWindow.Quality, 15, 59, "Camera turn speed (10%)", "Camera turn speed (300%)")]
    [InlineData(EnbOptionNextWindow.Modern, 1, 11, "Chat text size (10)", "Chat text size (20)")]
    public void TheSliders(int what, int row, int count, string least, string most) => With(s =>
    {
        s.Client.OwnOptions = new(new Keeper(s_all));
        var window = Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + what);
        var slider = window.Slide(row)!;
        Assert.Equal((float)count, slider.Count_C0);
        string first = TextOf(window.Word(row)!);
        window.Step();
        Assert.Equal((first, s_all), (TextOf(window.Word(row)!), window.Now));
        var said = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            slider.SetValue(i, false);
            window.Step();
            said.Add(TextOf(window.Word(row)!));
            if (i == 0) Assert.Equal(least, TextOf(window.Word(row)!));
        }

        Assert.Equal((most, count), (TextOf(window.Word(row)!), said.Count));
        Assert.Equal(window.Now.Quality, s.Client.OwnOptions.Now);
        Assert.Equal((200, 60, 20), (what == 1 ? window.Now.Quality.WaypointArrowSize : 200, what == 2 && row == 3 ? window.Now.Multibox.EncounterPauseSeconds : 60, what == 3 ? window.Now.Quality.ModernChatTextSize : 20));
        EnbAllocations.None(50, window.Step);
        s.Client.OwnOptions = null;
    });

    /// <summary>The wheel belongs to the slider on whose line the mouse is, and to none anywhere else: on Next's pages and on those of the original client (the graphics, the sound, the interface).</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(EnbChatPanel.OwnPages + EnbOptionNextWindow.Navigation, 1)]
    [InlineData(EnbChatPanel.OwnPages + EnbOptionNextWindow.Quality, 2)]
    [InlineData(EnbChatPanel.OwnPages + EnbOptionNextWindow.Modern, 1)]
    [InlineData(5, 2)]
    [InlineData(6, 2)]
    [InlineData(7, 1)]
    public void TheWheelTurnsTheSliderUnderTheMouse(int page, int least) => With(s =>
    {
        s.Client.OwnOptions = new(new Keeper(s_all));
        EnbInterfaceWindow window = page < EnbChatPanel.OwnPages ? Page<EnbOptionSliderWindow>(s, page) : Page<EnbOptionNextWindow>(s, page);
        EnbSliderGadget[] sliders = window switch
        {
            EnbOptionSliderWindow own => [.. Enumerable.Range(0, EnbOptionSliderWindow.Sliders).Select(i => own.Slider(i)!)],
            EnbOptionNextWindow next => [.. Enumerable.Range(0, next.Rows.Length).Select(i => next.Slide(i)).OfType<EnbSliderGadget>()],
            _ => [],
        };
        Assert.InRange(sliders.Length, least, 5);
        EachHasItsWheel(sliders);
        s.Client.OwnOptions = null;
    });

    internal static void EachHasItsWheel(EnbSliderGadget[] sliders)
    {
        var before = EnbGadget.LastEvent;
        try
        {
            foreach (ushort key in (ushort[])[0x101, 0x102])
            {
                EnbGadget.LastEvent = new EnbInputEvent { Key = key };
                foreach (var slider in sliders)
                    foreach (float across in (float[])[slider.Left_A4 + 1f, (slider.Left_A4 + slider.Right_AC) / 2, slider.Right_AC - 1f])
                        foreach (float from in (float[])[.1f, .5f, .9f])
                            Assert.Equal([slider], sliders.Where(x => Hit(x, across, slider.Bottom_A8 + (slider.Top_B0 - slider.Bottom_A8) * from)));
                Assert.DoesNotContain(sliders, x => Hit(x, sliders[0].Left_A4, sliders.Max(static y => y.Top_B0) + 40f));
            }
        }
        finally { EnbGadget.LastEvent = before; }

        static bool Hit(EnbSliderGadget slider, float x, float y) => slider.HitTest((x + 320f) / 640f, (240f - y) / 480f);
    }

    /// <summary>"Mute audio in background" stands on the page of the sound where the earlier client's does; only "Ok" keeps it, with retail's own choices, and without Next the page is retail's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSoundInTheBackground() => With(s =>
    {
        const int Sound = 6;
        var page = Page<EnbOptionSliderWindow>(s, Sound);
        Assert.Null(page.MuteSwitch);
        Assert.False(page.OnAction(EnbOptionSliderWindow.Mutes));
        var keeper = new Keeper(s_plain);
        s.Client.OwnOptions = new(keeper);
        page = Page<EnbOptionSliderWindow>(s, Sound);
        NextFixed.Is(TextOf(page.MuteWord!));
        Assert.Equal(EnbAttachedTexts.Instance!.Get("ok_opt04a\0"u8, page.Model84!).GetStaticSortLevel(), page.MuteWord!.GetStaticSortLevel());
        Assert.NotEqual(0, page.MuteWord.GetStaticSortLevel()); // what has none lies over everything
        NextFixed.Is(RectOf(((EnbRenderObjectGadget)page.MuteSwitch!).Object30!.GetBoundingBox()));
        void Turn()
        {
            Assert.True(page.OnAction(EnbOptionSliderWindow.Mutes));
            page.MuteSwitch!.SetOn(!page.MuteSwitch.On64); // the gadget does it by itself when it is clicked
        }

        foreach (int way in (int[])[EnbOptionPage.ExitId, EnbOptionSliderWindow.Cancel])
        {
            Assert.False(page.MuteSwitch!.On64);
            Turn();
            page.OnAction(way);
            Assert.Equal(0, keeper.Times);
            page = Page<EnbOptionSliderWindow>(s, Sound);
        }

        page.OnAction(EnbOptionSliderWindow.Ok);
        Assert.Equal(0, keeper.Times); // nothing is another
        page = Page<EnbOptionSliderWindow>(s, Sound);
        Turn();
        page.OnAction(EnbOptionSliderWindow.Ok);
        Assert.Equal((1, s_plain.Quality with { MuteBackgroundAudio = true }), (keeper.Times, keeper.Kept.Quality));
        page = Page<EnbOptionSliderWindow>(s, Sound);
        Assert.True(page.MuteSwitch!.On64);
        Turn();
        page.OnAction(EnbOptionSliderWindow.Ok);
        Assert.Equal((2, s_plain.Quality), (keeper.Times, keeper.Kept.Quality));
        Assert.Null(Page<EnbOptionSliderWindow>(s, 5).MuteSwitch); // not on the page of the graphics
        s.Client.OwnOptions = null;
    });

    /// <summary>What stands there holds at once; "Ok" keeps it, and each other way out gives back what was.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyOkKeepsIt() => With(s =>
    {
        var keeper = new Keeper(s_plain);
        var own = s.Client.OwnOptions = new(keeper);
        EnbOptionNextWindow Changed()
        {
            var page = Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + EnbOptionNextWindow.Quality);
            page.OnAction(EnbOptionNextWindow.FirstRow + 4);
            page.OnAction(EnbOptionNextWindow.FirstRow + 12);
            Assert.True(own.Now is { LootAll: true, FixedTooltips: true });
            Assert.Equal((0, s_plain.Quality), (keeper.Times, keeper.Kept.Quality));
            s.Sounds.Clear();
            return page;
        }

        foreach (int way in (int[])[EnbOptionPage.ExitId, EnbOptionNextWindow.Cancel])
        {
            var page = Changed();
            Assert.True(page.OnAction(way));
            Done(s, page, way == EnbOptionPage.ExitId ? 0 : 1);
            Assert.Same(s_plain.Quality, own.Now);
        }

        // The chat closes it, or the view goes.
        Changed();
        s.Panel.CloseOptionsPage();
        Assert.Same(s_plain.Quality, own.Now);

        var kept = Changed();
        Assert.True(kept.OnAction(EnbOptionNextWindow.Ok));
        Done(s, kept, 1);
        Assert.Equal((1, s_plain.Quality with { LootAll = true, FixedTooltips = true }), (keeper.Times, keeper.Kept.Quality));
        Assert.Same(keeper.Kept.Quality, own.Now);
        keeper.Keep(s_all); // another way than the page
        Assert.Same(s_all.Quality, own.Now);
        s.Client.OwnOptions = null;
    });

    /// <summary>"Ok" lays what the player changed on this page over what is kept by then: what another way changed meanwhile stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatChangedMeanwhileStays() => With(s =>
    {
        var keeper = new Keeper(s_all);
        s.Client.OwnOptions = new(keeper);
        foreach (int what in (int[])[EnbOptionNextWindow.Quality, EnbOptionNextWindow.Social, EnbOptionNextWindow.Navigation])
        {
            keeper.Keep(s_all);
            var page = Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + what);
            var other = s_all with
            {
                Multibox = s_all.Multibox with { ShowDamageMeter = true, Enabled = false, EncounterPauseSeconds = 33 },
                Quality = s_all.Quality with { LootAll = false, AutoAcceptTrade = false, MapMarkers = false, WaypointArrowSize = 70 }, AutoPilot = false,
            };
            keeper.Keep(other);
            var wanted = other;
            if (what == EnbOptionNextWindow.Quality)
            {
                page.OnAction(EnbOptionNextWindow.FirstRow + 1);
                page.OnAction(EnbOptionNextWindow.FirstRow + 4); // the same as the other way did
                page.OnAction(EnbOptionNextWindow.FirstRow + 6);
                page.OnAction(EnbOptionNextWindow.FirstRow + 6); // and back
                Slide(page)!.SetValue(6, false);
                page.Step();
                wanted = other with { Quality = other.Quality with { AutoFormUp = false }, Multibox = other.Multibox with { EncounterPauseSeconds = 7 } };
            }

            Assert.True(page.OnAction(EnbOptionNextWindow.Ok));
            Assert.Equal(wanted, keeper.Kept);
            s.Panel.CloseOptionsPage();
        }

        s.Client.OwnOptions = null;
    });

    /// <summary>Opened again and again nothing of the pages stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeft() => With(s =>
    {
        s.Client.OwnOptions = new(new Keeper(s_all));
        (uint, int) before = default;
        for (int round = 0; round < 6; round++)
        {
            Page<EnbOptionsMenuWindow>(s, 1);
            for (int i = 0; i < 5; i++) Page<EnbOptionNextWindow>(s, EnbChatPanel.OwnPages + i);
            s.Panel.CloseOptionsPage();
            s.Frame();
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 2) before = now;
            else if (round > 2) Assert.Equal(before, now);
        }

        s.Client.OwnOptions = null;
    });

    // ---- the file of the character

    private string Own(ulong account, ulong character) => EnbCharacterInterfaceSettings.PathFor(account, character, Path.Combine(_root, "characters"));

    /// <summary>The file is Next's: each client reads what the other has written, and the layout, which is not chosen here, stays.</summary>
    [Fact]
    public void TheFileOfTheCharacterIsTodays()
    {
        var log = new List<string>();
        var layout = Guid.NewGuid();
        EnbCharacterInterfaceSettings.Load(7, 9, Path.Combine(_root, "characters")).Save(true, false, layout);
        using var file = new NextCharacterFile(_root, log.Add);
        file.Keep(true, true);
        Assert.True(file.Now.AutoPilotAvailable);
        Assert.Single(Directory.GetFiles(_root, "*", SearchOption.AllDirectories)); // nobody plays yet
        file.Begin(7, 9);
        Assert.Equal((true, false, layout), (file.Now.RoutePlanner, file.Now.AutoPilot, file.Now.LayoutProfile));
        file.Keep(true, true);
        var today = EnbCharacterInterfaceSettings.Load(7, 9, Path.Combine(_root, "characters"));
        Assert.Equal((true, true, layout, true), (today.RoutePlanner, today.AutoPilot, today.LayoutProfile, file.Now.AutoPilotAvailable));

        // Another character has his own, and nothing without a file.
        file.Begin(7, 10);
        Assert.Equal((false, false), (file.Now.RoutePlanner, file.Now.AutoPilot));
        file.Keep(false, false);
        Assert.False(File.Exists(Own(7, 10)));
        Assert.Empty(log);
        Assert.False(Directory.Exists(Path.Combine(_root, "all-characters")));
    }

    /// <summary>Each option goes to its place, and only what is another; who lives by the two of the character hears of it once. While nothing changes the same object is given.</summary>
    [Fact]
    public void EachIsKeptInItsPlace()
    {
        var log = new List<string>();
        using var file = new NextCharacterFile(_root, log.Add);
        file.Begin(7, 9);
        var preferences = new EnbStartupPreferences { MusicRaces = 3 };
        using var box = new NextMultiboxFile(_root, log.Add);
        box.Begin("Server", "Somebody", 5);
        string boxed = NextMultiboxFile.PathFor(_root, "Server", "Somebody", 5);
        int changes = 0, taken = 0;
        var choices = new NextChoices(() => preferences, change => { changes++; preferences = change(preferences); }, file, box, () => taken++);
        var own = new EnbNextOptions(choices);
        var first = own.Kept;
        Assert.Equal((new EnbQualityOfLifeOptions(), new EnbDiscordPresenceOptions(), false, false), (first.Quality, first.Discord, first.RoutePlanner, first.AutoPilot));
        EnbAllocations.None(50, () => Assert.True(ReferenceEquals(first, own.Kept) && ReferenceEquals(first.Quality, own.Now)));
        own.Keep(first);
        Assert.Equal((0, false, 0), (changes, File.Exists(boxed), taken));
        own.Keep(first with { Quality = first.Quality with { LootAll = true } });
        Assert.Equal((1, false, 0, true, 3), (changes, File.Exists(boxed), taken, preferences.QualityOfLife!.LootAll, preferences.MusicRaces));
        Assert.True(own.Now.LootAll); // at once, before anything else is another
        Assert.Null(preferences.DiscordPresence);
        own.Keep(own.Kept with { Discord = new() { Enabled = true } });
        Assert.Equal((2, true, true), (changes, preferences.DiscordPresence!.Enabled, own.Now.LootAll));
        own.Keep(own.Kept with { Multibox = new() { EncounterPauseSeconds = 7 } });
        Assert.Equal((2, 0, 7, 7), (changes, taken, box.Now.EncounterPauseSeconds, JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(boxed))!.EncounterPauseSeconds));
        var written = File.GetLastWriteTimeUtc(boxed);
        own.Keep(own.Kept with { RoutePlanner = true, AutoPilot = true });
        Assert.Equal((2, written, 1, true), (changes, File.GetLastWriteTimeUtc(boxed), taken, file.Now.AutoPilotAvailable));
        Assert.True(own.Kept is { RoutePlanner: true, AutoPilot: true, Quality.LootAll: true });
        choices.Step();
        Assert.Equal(1, taken);

        // Another client changes the set of all characters.
        string shared = Path.Combine(_root, "all-characters", "navigation.json");
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), JsonSerializer.Serialize(new SettingsScopes(Navigation: true, Multibox: true)));
        string sharedBox = Path.Combine(_root, "all-characters", "multibox.json");
        Assert.True(SpinWait.SpinUntil(() => { choices.Step(); return File.Exists(shared) && File.Exists(sharedBox); }, TimeSpan.FromSeconds(30)));
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbCharacterInterfaceSettings()));
        Assert.True(SpinWait.SpinUntil(() => { choices.Step(); return taken == 2; }, TimeSpan.FromSeconds(30)));
        Assert.False(own.Kept.RoutePlanner);
        File.WriteAllText(sharedBox, JsonSerializer.Serialize(new EnbMultiboxOptions(true)));
        Assert.True(SpinWait.SpinUntil(() => { choices.Step(); return own.Kept.Multibox.Enabled; }, TimeSpan.FromSeconds(30)));
        Assert.Empty(log);
    }

    /// <summary>What could not be written goes to the files when the program ends, also less than a second later; a file that stays held costs no more than the time there is.</summary>
    [Fact]
    public void WhatWaitsIsWrittenAtTheEnd()
    {
        var log = new List<string>();
        string markers = Path.Combine(_root, "map-markers.json"), tracked = Path.Combine(_root, "mission-tracker.json"), own = Own(7, 9);
        Directory.CreateDirectory(Path.GetDirectoryName(own)!);
        foreach (string path in (string[])[markers, tracked, own]) File.WriteAllText(path, "{}");
        NextMarkerFile one = new(_root, log.Add);
        NextTrackerFile two = new(_root, log.Add);
        using var three = new NextCharacterFile(_root, log.Add);
        three.Begin(7, 9);
        void Held(string path, Action change)
        {
            using var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
            change();
        }

        Held(markers, () => one.Book.Add(11, "Luna", default, "Last"));
        Held(tracked, () => { two.Book.Of(555, true)!.Add(500); two.Book.Changed!(); });
        Held(own, () => three.Keep(true, true));
        Assert.Equal(3, log.Count);
        one.Finish(TimeSpan.Zero);
        two.Finish(TimeSpan.Zero);
        three.Finish(TimeSpan.Zero);
        Assert.Single(new NextMarkerFile(_root, log.Add).Book.Notes);
        Assert.Equal([500], new NextTrackerFile(_root, log.Add).Book.Of(555)!);
        Assert.True(EnbCharacterInterfaceSettings.Load(7, 9, Path.Combine(_root, "characters")).AutoPilotAvailable);

        // Another character comes: what waits for the one before goes into his file, not into the new one's.
        Held(own, () => three.Keep(false, true));
        three.Begin(7, 10);
        Assert.False(three.Now.AutoPilot);
        var before = EnbCharacterInterfaceSettings.Load(7, 9, Path.Combine(_root, "characters"));
        Assert.Equal((false, true, false), (before.RoutePlanner, before.AutoPilot, File.Exists(Own(7, 10))));

        // It is let go while the end waits; and it is not.
        var held = File.Open(markers, FileMode.Open, FileAccess.Read, FileShare.None);
        one.Book.Add(11, "Luna", default, "Later");
        var free = new Thread(() => { Thread.Sleep(200); held.Dispose(); });
        free.Start();
        one.Finish(TimeSpan.FromSeconds(30));
        free.Join();
        Assert.Equal(2, new NextMarkerFile(_root, log.Add).Book.Notes.Count);
        Held(markers, () =>
        {
            one.Book.Add(11, "Luna", default, "Never");
            var since = System.Diagnostics.Stopwatch.StartNew();
            one.Finish(TimeSpan.FromMilliseconds(100));
            Assert.InRange(since.ElapsedMilliseconds, 90, 5000);
        });
    }

    /// <summary>The multibox options are in Next's file: by its name, with its limits, an old one with the one switch it had; one set for all characters comes and goes.</summary>
    [Fact]
    public void TheMultiboxOptionsAreTodays()
    {
        var log = new List<string>();
        // The name of the file.
        string path = Path.Combine(_root, "multibox", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("PLAY.SERVER/SOMEBODY"u8))[..16] + "-555.json");
        Assert.Equal(path, NextMultiboxFile.PathFor(_root, "play.Server", "somebody", 555));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        void Write(string json) => File.WriteAllText(path, json);
        EnbMultiboxOptions Today() => JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(path))!;
        using var file = new NextMultiboxFile(_root, log.Add);
        file.Keep(new(true));
        Assert.True(file.Now.Enabled);
        Assert.False(File.Exists(path));
        file.Begin("play.Server", "somebody", 555);
        Assert.Equal(new EnbMultiboxOptions(), file.Now);
        file.Keep(new());
        Assert.False(File.Exists(path));

        Write("{\"Enabled\":true,\"ShortcutButtons\":99,\"EncounterPauseSeconds\":0,\"AutoFormation\":9,\"StationFollowDistance\":0,\"Newer\":4}");
        file.Begin("play.Server", "somebody", 555);
        Assert.Equal(new EnbMultiboxOptions(true, ShortcutButtons: 12, EncounterPauseSeconds: 1) with { AutoFormation = 3, StationFollowDistance = 1 }, file.Now);
        file.Keep(file.Now with { FollowLeaderDock = true, EncounterPauseSeconds = 999, ShortcutButtons = -1, AutoFormation = -1, StationFollowDistance = 31 });
        Assert.Equal((true, true, 60, 0, 0, 30), (Today().Enabled, Today().FollowLeaderDock, Today().EncounterPauseSeconds, Today().ShortcutButtons, Today().AutoFormation, Today().StationFollowDistance));
        Assert.Equal(Today(), file.Now);
        Assert.Contains("\"Newer\":4", File.ReadAllText(path));

        foreach (var (json, button) in new[] { ("{\"ShowDamageMeter\":true}", true), ("{\"ShowDamageMeter\":true,\"EnableDamageMeter\":false}", false), ("{\"ShowDamageMeter\":false}", false) })
        {
            Write(json);
            file.Begin("play.Server", "somebody", 555);
            Assert.Equal(button, file.Now.EnableDamageMeter);
        }

        // One set for all: his comes from there, and a change goes to and fro.
        string shared = Path.Combine(_root, "all-characters", "multibox.json");
        Directory.CreateDirectory(Path.GetDirectoryName(shared)!);
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbMultiboxOptions(true, StationFollowDistance: 7)));
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), JsonSerializer.Serialize(new SettingsScopes(Navigation: true)));
        file.Begin("play.Server", "somebody", 555);
        Assert.False(file.Now.Enabled);
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), JsonSerializer.Serialize(new SettingsScopes(Multibox: true)));
        file.Begin("play.Server", "somebody", 555);
        Assert.Equal((true, 7), (file.Now.Enabled, file.Now.StationFollowDistance));
        file.Keep(file.Now with { StationFollowDistance = 8 });
        Assert.False(file.Step());
        Assert.Equal(8, JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(shared))!.StationFollowDistance);
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbMultiboxOptions(true, StationFollowDistance: 99)));
        Assert.True(SpinWait.SpinUntil(file.Step, TimeSpan.FromSeconds(30)));
        Assert.Equal(30, file.Now.StationFollowDistance);
        Assert.Empty(log);
    }

    /// <summary>One set for all characters (settings-scopes.json): it goes into the character's file when he comes; what is changed here goes there, and what another client changes comes from there.</summary>
    [Fact]
    public void OneSetForAllCharacters()
    {
        var log = new List<string>();
        string shared = Path.Combine(_root, "all-characters", "navigation.json");
        Directory.CreateDirectory(Path.GetDirectoryName(shared)!);
        void Write(string path, bool planner, bool pilot) => File.WriteAllText(path, JsonSerializer.Serialize(new EnbCharacterInterfaceSettings { RoutePlanner = planner, AutoPilot = pilot }));
        (bool, bool) Read(string path) => JsonSerializer.Deserialize<EnbCharacterInterfaceSettings>(File.ReadAllText(path)) is { } s ? (s.RoutePlanner, s.AutoPilot) : default;
        Write(shared, true, false);
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), JsonSerializer.Serialize(new SettingsScopes(Navigation: true)));
        using var file = new NextCharacterFile(_root, log.Add);
        file.Begin(7, 9);
        Assert.Equal((true, false), (file.Now.RoutePlanner, file.Now.AutoPilot));
        Assert.Equal((true, false), Read(Own(7, 9)));
        file.Keep(true, true);
        Assert.False(file.Step());
        Assert.Equal((true, true), Read(shared));
        bool taken = false;
        Write(shared, false, true);
        Assert.True(SpinWait.SpinUntil(() => taken |= file.Step(), TimeSpan.FromSeconds(30)));
        Assert.Equal((false, true), (file.Now.RoutePlanner, file.Now.AutoPilot));
        Assert.Equal((false, true), Read(Own(7, 9)));

        // Each has his own again: nothing goes to and fro.
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), JsonSerializer.Serialize(new SettingsScopes()));
        file.Keep(true, false);
        Assert.False(file.Step());
        Assert.Equal((false, true), Read(shared));
        Assert.Empty(log);

        // A file that nobody can read is told once, and what is there holds.
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), "{");
        file.Keep(false, false);
        file.Step();
        file.Keep(true, true);
        file.Step();
        Assert.Single(log);
        Assert.True(file.Now.AutoPilotAvailable);
    }
}
