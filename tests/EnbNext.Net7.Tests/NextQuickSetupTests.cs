using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>"Quick Setup" in the whole client, as the program makes it: what it switches on and gives back, that it asks by itself once and only in a quiet moment, and the ways to it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextQuickSetupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-quick-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // The options of the list; every other one is never touched.
    private static readonly string[] s_list = ["ModernUi", "BarPercentages", "ExperiencePercentages", "AttackerNames", "ConnectionIndicator", "AlwaysShowLabels", "MapMarkers", "WaypointArrow", "WaypointArrowDistance", "MapSectorShading", "LootAll", "MissionTracker", "MissionTrackerAutoTrack", "StationFreeMovement"];

    // As he had it: two of the list on, one that is on by itself off, and of the others some on and some off.
    private static readonly EnbQualityOfLifeOptions s_mixed = new(AutoAcceptTrade: true, LootAll: true, MapMarkers: true, WaypointArrowDistance: false, WaypointArrowSize: 150, RightClickCancelsTarget: true, HideCorpses: true, LabelKinds: 5, ModernChatTextSize: 15, LagReports: false, BlackBox: true);

    private static void Turns(Whole client, int count = 3)
    {
        for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
    }

    private static EnbSClient Enters(Whole client)
    {
        var session = EnbOwnThingsTests.Enters(client);
        session.SetMode(0);
        Turns(client);
        return session;
    }

    private static EnbQuestionWindow? Asked(EnbSClient session) => session.ShownQuestion is { Open7C: true, Nexts: not null } question ? question : null;

    private static EnbQuestionWindow Type(Whole client, EnbSClient session, string line)
    {
        Assert.True(session.OwnCommands!.Run(Encoding.ASCII.GetBytes(line)));
        Turns(client);
        return Asked(session)!;
    }

    private static Dictionary<string, object?> Of(EnbQualityOfLifeOptions options)
        => typeof(EnbQualityOfLifeOptions).GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static p => p.CanWrite).ToDictionary(static p => p.Name, p => p.GetValue(options));

    /// <summary>Modern switches on what is off of its list and touches nothing else; Original gives back exactly what was, but for what he changed himself meanwhile; and both are in the files.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ModernAndTheWholeWayBack() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_mixed);
        var session = Enters(client);
        var (own, display) = (client.Own.Options, session.OwnDisplay!);
        var graphics = new EnbEnhancedGraphicsOptions(false, true, BloomStrength: 40);
        display.Enhanced = graphics;
        own.Keep(own.Kept with { AutoPilot = true, Multibox = new(CombinePresence: true, EncounterPauseSeconds: 25) });
        var before = own.Kept;

        // No is no, and so is Escape.
        foreach (int no in new[] { 2, 3 })
        {
            Assert.True(Type(client, session, " /Modern ").OnAction(no));
            Turns(client);
            Assert.Null(Asked(session));
            Assert.Equal((before, graphics), (own.Kept, display.Enhanced));
        }

        Assert.True(Type(client, session, "/modern").OnAction(1));
        Turns(client);
        Assert.Null(Asked(session));
        var (was, now) = (Of(before.Quality), Of(own.Kept.Quality));
        foreach (string name in now.Keys) Assert.Equal((name, s_list.Contains(name) ? true : was[name]), (name, now[name]));
        Assert.Equal((true, true), (own.Kept.RoutePlanner, own.Kept.AutoPilot));
        Assert.Equal(before.Multibox with { EnableDamageMeter = true }, own.Kept.Multibox);
        Assert.Equal(before.Discord, own.Kept.Discord);
        // Sharper textures alone: what lay ready under the better graphics does not come with them.
        Assert.Equal(new EnbEnhancedGraphicsOptions(true, false, AnisotropicFiltering: true, BloomStrength: 40), display.Enhanced);
        Assert.NotNull(client.Own.Things!.Modern);
        client.Until(() => File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Contains("\"IsModern\":true", StringComparison.Ordinal), "the file");

        // Once more: what the first time switched on still goes back. And he changes three things himself.
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { StationFreeMovement = false } });
        Assert.True(Type(client, session, "/modern").OnAction(1));
        Turns(client);
        Assert.True(own.Kept.Quality.StationFreeMovement);
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { MissionTracker = false, FixedTooltips = true, LabelKinds = 7 } });
        display.Enhanced = display.Enhanced with { Supersampling = true };
        Assert.True(Type(client, session, "/original").OnAction(1));
        Turns(client);
        Assert.Equal(before with { Quality = before.Quality with { FixedTooltips = true, LabelKinds = 7 } }, own.Kept);
        Assert.Equal(graphics with { Supersampling = true }, display.Enhanced);
        Assert.Null(client.Own.Things!.Modern);

        // Chosen without Modern before: the list goes off, and nothing else.
        Assert.True(Type(client, session, "/original").OnAction(1));
        Turns(client);
        was = Of(before.Quality with { FixedTooltips = true, LabelKinds = 7 });
        now = Of(own.Kept.Quality);
        foreach (string name in now.Keys) Assert.Equal((name, s_list.Contains(name) ? false : was[name]), (name, now[name]));
        Assert.Equal((false, true), (own.Kept.RoutePlanner, own.Kept.AutoPilot));
        // The graphics functions of this test do nothing, so the scene in double size cannot be made there.
        Assert.Equal("", string.Join(" / ", client.Told.Where(static line => !line.StartsWith("Better graphics are off: Supersampling", StringComparison.Ordinal))));
        client.Host.End();
    });

    private sealed class Stub : IEnbQuickSetupHost
    {
        public int Times;
        public EnbQuickSetup Kept { get; set { field = value; Times++; } } = new();
        public string Character { get; set; } = "1-1";
        public bool MayAsk { get; set; } = true;
        public bool IsForAll(string section) => false;
    }

    /// <summary>By itself: once, in a quiet moment, never in a fight, beside a window, in a client that follows, or for one who has the Modern UI.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItAsksByItselfOnce() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = Enters(client);
        var stub = new Stub();
        bool busy = false;
        var setup = new EnbNextQuickSetup(session, stub, () => busy);
        void Pass(uint milliseconds)
        {
            setup.Step();
            session.FrameTime += milliseconds;
            setup.Step();
            setup.Step();
        }

        void Quiet(bool asks, string when)
        {
            Pass(EnbNextQuickSetup.Quiet + 1);
            Assert.Equal((when, asks), (when, Asked(session) is not null));
            Assert.Equal((when, asks), (when, stub.Kept.Asked));
        }

        // Not one of these moments, and the time counts anew behind each.
        busy = true;
        Quiet(false, "a window");
        busy = false;
        stub.MayAsk = false;
        Quiet(false, "one that follows");
        stub.MayAsk = true;
        session.IsLoading = true;
        Quiet(false, "loading");
        session.IsLoading = false;
        var enemy = EnbClientGameObject.Create(session, 1, 4711);
        session.AddGameObject(enemy);
        enemy.SetRelationship(new() { IsAttacking = 1 });
        Quiet(false, "a fight");
        enemy.SetRelationship(new() { IsAttacking = 0 });
        Pass(EnbNextQuickSetup.Quiet / 2);
        enemy.SetRelationship(new() { IsAttacking = 1 });
        Pass(1);
        enemy.SetRelationship(new() { IsAttacking = 0 });
        Pass(EnbNextQuickSetup.Quiet / 2 + 100);
        Assert.Null(Asked(session));

        // Some of the list are on already: no answer leaves them.
        client.Own.Options.Keep(client.Own.Options.Kept with { RoutePlanner = true, Quality = client.Own.Options.Kept.Quality with { LootAll = true } });
        var before = client.Own.Options.Kept;
        Quiet(true, "a quiet moment");
        var question = Asked(session)!;
        Assert.Equal(2, question.AnswerCountAC);
        Assert.Equal(["Original", "Modern"], question.Nexts!.Answers);
        // Escape, as the player presses it.
        var escape = new EnbInputEvent { Key = 0x1B };
        session.HandleEvent(ref escape);
        setup.Step();
        Assert.Null(Asked(session));
        Assert.Null(((EnbChatPanel)session.ChatPanel!).Page104);
        Assert.Equal(before, client.Own.Options.Kept);
        for (int i = 0; i < 5; i++) Pass(60000);
        Assert.Null(Asked(session));

        // It was seen, but the way to another place closed it: not again.
        stub.Kept = new();
        Quiet(true, "anew");
        session.ShownQuestion!.Close();
        setup.Step();
        for (int i = 0; i < 5; i++) Pass(60000);
        Assert.Null(Asked(session));
        Assert.Equal(before, client.Own.Options.Kept);

        // He has the Modern UI: he is not asked, now or when he switches it off.
        stub.Kept = new();
        client.Own.Options.Keep(before with { Quality = before.Quality with { ModernUi = true } });
        Pass(60000);
        Assert.True(Asked(session) is null && stub.Kept.Asked);
        client.Own.Options.Keep(before);
        for (int i = 0; i < 5; i++) Pass(60000);
        Assert.Null(Asked(session));

        // A quiet frame makes nothing.
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, setup.Step);
        stub.Kept = new();
        busy = true;
        setup.Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, setup.Step);
        client.Host.End();
    });

    /// <summary>Chosen in the installer, before EnbNext was there: it is so from the first moment, without a question, and can be given back as ever.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Modern")]
    [InlineData("Original")]
    public void AWishOfBeforeIsDoneWithoutAQuestion(string wish) => EnbHostLoopTests.Alone(server =>
    {
        string folder = Path.Combine(_root, "wish"), file = Path.Combine(folder, "startup.json");
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, "{\"QuickSetup\":{\"Wish\":\"" + wish + "\"}}");
        using var client = new Whole(_root, server, folder: folder, firstTime: true);
        bool modern = wish == "Modern";
        // The login, the choice of a character and its making have the better graphics already.
        var first = new EnbStartupPreferencesFile(file, static _ => { }).Read();
        Assert.Equal((true, modern, null, modern), (first.QuickSetup!.Asked, first.QuickSetup.IsModern, first.QuickSetup.Wish, first.QualityOfLife?.ModernUi == true));
        Assert.Equal(modern ? new EnbEnhancedGraphicsOptions(true, false, AnisotropicFiltering: true) : null, first.EnhancedGraphics);
        var session = Enters(client);
        Assert.Equal((modern, modern), (client.Own.Options.Kept.Quality.ModernUi, client.Own.Options.Kept.RoutePlanner));
        session.FrameTime += 60000;
        Turns(client, 20);
        Assert.Null(Asked(session));
        client.Until(() => new EnbStartupPreferencesFile(file, static _ => { }).Read().QuickSetup is { Asked: true, Wish: null } kept && kept.IsModern == modern, "the file");
        if (modern)
        {
            Assert.True(Type(client, session, "/original").OnAction(1));
            Turns(client);
            Assert.Equal(new EnbQualityOfLifeOptions(), client.Own.Options.Kept.Quality);
        }

        client.Host.End();
    });

    /// <summary>The program's own: the first time there is, and never more, also with the next start.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnceOnThisPc() => EnbHostLoopTests.Alone(server =>
    {
        string folder = Path.Combine(_root, "pc");
        using (var client = new Whole(_root, server, folder: folder, firstTime: true))
        {
            var session = Enters(client);
            client.Until(() => Asked(session) is not null, "the question");
            Assert.True(Asked(session)!.OnAction(2));
            Turns(client);
            Assert.True(client.Own.Options.Kept.Quality.ModernUi && client.Own.Options.Kept.RoutePlanner);
            client.Host.End();
        }

        Assert.True(new EnbStartupPreferencesFile(Path.Combine(folder, "startup.json"), static _ => { }).Read().QuickSetup is { Asked: true, IsModern: true });
        using (var client = new Whole(_root, server, folder: folder))
        {
            var session = Enters(client);
            Assert.True(client.Own.Options.Kept.Quality.ModernUi);
            Assert.True(Type(client, session, "/original").OnAction(1));
            Turns(client);
            Assert.True(client.Own.Options.Kept is { Quality.ModernUi: false, RoutePlanner: false });
            Assert.Equal(new EnbQualityOfLifeOptions(), client.Own.Options.Kept.Quality);
            session.FrameTime += 60000;
            Turns(client, 20);
            Assert.Null(Asked(session));
            client.Host.End();
        }
    });

    /// <summary>The route planner and the damage meter are each character's own: another one gets them when he comes, and gives back only what he got.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisOtherCharactersHaveItToo() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = Enters(client);
        var own = client.Own.Options;
        var stub = new Stub();
        var setup = new EnbNextQuickSetup(session, stub, static () => false);
        void Choose(string line)
        {
            Assert.True(setup.Run(Encoding.ASCII.GetBytes(line)));
            setup.Step();
            Assert.True(Asked(session)!.OnAction(1));
            setup.Step();
        }

        void Comes(string character, bool planner, bool meter)
        {
            stub.Character = character;
            own.Keep(own.Kept with { RoutePlanner = planner, Multibox = own.Kept.Multibox with { EnableDamageMeter = meter } });
            setup = new(session, stub, static () => false);
            setup.Step();
        }

        (bool, bool) Has() => (own.Kept.RoutePlanner, own.Kept.Multibox.EnableDamageMeter);
        Choose("/modern");
        Assert.Equal((true, true), Has());
        Comes("1-2", true, false);
        Assert.Equal((true, true), Has());
        // By hand off again: it stays off, also when he comes the next time.
        own.Keep(own.Kept with { RoutePlanner = false });
        Comes("1-2", false, true);
        Assert.Equal((false, true), Has());
        // The first one chooses Original: the second gives back the meter, and has the planner as he left it.
        Comes("1-1", true, true);
        Choose("/original");
        Assert.Equal((false, false), Has());
        Comes("1-2", true, true);
        Assert.Equal((true, false), Has());
        // One who was never here in the meantime keeps what is his.
        Comes("1-3", true, true);
        Assert.Equal((true, true), Has());
        Assert.Equal("", stub.Kept.Characters);
        client.Host.End();
    });

    /// <summary>The button in the client's own menu of the options, and the line in the window of the Modern UI: both close what is open and ask; and a question of the server that comes meanwhile waits for its turn.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheButtonInTheOptions(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern));
        var session = Enters(client);
        var chat = (EnbChatPanel)session.ChatPanel!;
        chat.SetNextOptionsPage(1);
        client.Until(() => chat.Page104 is EnbOptionsMenuWindow && client.Own.Things!.OptionPages.IsOpen == modern, "the options");
        if (modern)
        {
            Assert.Equal(("setup", "Quick Setup"), client.Own.Things!.OptionPages.Categories[0]);
            client.Own.Things.OptionPages.Select("setup");
        }
        else
        {
            var menu = (EnbOptionsMenuWindow)chat.Page104!;
            var button = menu.Own(EnbOptionsMenuWindow.Setup)!;
            Assert.Equal("Quick Setup", EnbInstalledInterfaceRig.TextOf(button.Text34!));
            // Above all others, in the middle of the two columns, and in nobody's place.
            var place = button.Object30!.GetBoundingBox();
            EnbAABoxClass[] others = [.. Enumerable.Range(0, 7).Select(i => EnbOwnParts.BoxOf(menu.Model84!, "bttn0" + i)), .. Enumerable.Range(0, EnbOptionsMenuWindow.Setup).Select(menu.Own).OfType<EnbUiButtonGadget>().Select(static b => b.Object30!.GetBoundingBox())];
            Assert.True(others.Length >= 12);
            Assert.All(others, b => Assert.True(EnbOwnParts.Top(b) < EnbOwnParts.Bottom(place) + .01f));
            Assert.Equal(others.Length, others.Select(static b => (MathF.Round(b.Center.X), MathF.Round(b.Center.Y))).Distinct().Count());
            var frame = EnbOwnParts.BoxOf(menu.Model84!, "frame");
            Assert.All(others, b => Assert.True(EnbOwnParts.Bottom(b) > EnbOwnParts.Bottom(frame)));
            Assert.True(menu.OnAction(EnbOptionsMenuWindow.FirstOwn + EnbOptionsMenuWindow.Setup));
        }

        client.Until(() => Asked(session) is not null, "the question");
        Assert.Null(chat.Page104);
        var question = Asked(session)!;
        if (modern)
        {
            var window = client.Own.Things!.Modern!.Question;
            client.Until(() => window.IsOpen, "the window");
            Assert.StartsWith("How do you want to play?", window.Asks);
        }

        question.Ask("OK"u8, false, "The server says something."u8, 0x140, false, false);
        Assert.True(question.Nexts is not null && question.WaitingCount == 1);
        Assert.True(question.OnAction(1));
        Turns(client);
        Assert.True(question.Open7C && question.Nexts is null && question.Name18C.SequenceEqual("OK"u8));
        question.Close();
        Assert.False(client.Own.Options.Kept.Quality.ModernUi);
        Assert.Equal("", string.Join(" / ", client.Told));
        client.Host.End();
    });

    // What the player's hand does, as events of the window; the place in parts of the screen.
    private static void Press(Whole client, double x, double y)
    {
        (client.Surface.X, client.Surface.Y) = ((float)(x * client.Surface.PixelWidth), (float)(y * client.Surface.PixelHeight));
        foreach (var type in new[] { SDL_EventType.SDL_EVENT_MOUSE_MOTION, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP })
        {
            SDL_Event e = default;
            e.type = (uint)type;
            if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            else (e.button.button, e.button.x, e.button.y) = (1, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
            Turns(client);
        }
    }

    // The answer with that word, where it stands in the window that is seen.
    private static void Press(Whole client, EnbSClient session, string word)
    {
        client.Until(() => Asked(session) is not null, "the question");
        var question = Asked(session)!;
        int answer = Array.IndexOf(question.Nexts!.Answers, word);
        if (client.Own.Things!.Modern is { } modern)
        {
            client.Until(() => modern.Question.IsOpen, "the window");
            Turns(client);
            var (at, screen) = (modern.Question.Hits.Single(h => (h.Part, h.Index) == (EnbOwnQuestion.Answer, answer)).Bounds.Center, client.Own.Things.Desk.Size);
            Press(client, at.X / screen.Width, at.Y / screen.Height);
        }
        else
        {
            Turns(client);
            var at = question.AnswerText(answer)!.RenderObject08!.GetBoundingBox().Center;
            Press(client, (at.X + 320) / 640, (240 - at.Y) / 480);
        }

        Assert.Null(Asked(session));
    }

    /// <summary>What every new player does first: the question comes by itself, and he presses an answer with the mouse. Both answers, in the original look and in Modern, and beside them nothing answers.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMousePressesBoth() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, firstTime: true);
        var session = Enters(client);
        client.Until(() => Asked(session) is not null, "the question by itself");
        Turns(client);
        Press(client, .5, .2);
        Assert.NotNull(Asked(session));

        // From the original look: Modern, and in Modern both; back in the original one, Original.
        foreach (var (from, word) in new[] { (false, "Modern"), (true, "Modern"), (true, "Original"), (false, "Original") })
        {
            Assert.Equal((word, from), (word, client.Own.Things!.Modern is not null));
            if (Asked(session) is null) client.Own.Things.Setup.Ask();
            Press(client, session, word);
            bool isModern = word == "Modern";
            client.Until(() => client.Own.Things.Modern is not null == isModern, "the look");
            Assert.Equal((word, isModern, isModern), (word, client.Own.Options.Kept.Quality.ModernUi, client.Own.Options.Kept.RoutePlanner));
            Assert.True(client.Host.Window.Preferences.QuickSetup is { Asked: true } kept && kept.IsModern == isModern);
        }

        // The two of the chat: No leaves all, Yes does it.
        foreach (var (line, word, isModern) in new[] { ("/modern", "No", false), ("/modern", "Yes", true), ("/original", "No", true), ("/original", "Yes", false) })
        {
            Assert.True(session.OwnCommands!.Run(Encoding.ASCII.GetBytes(line)));
            Press(client, session, word);
            client.Until(() => client.Own.Things!.Modern is not null == isModern, "the look");
            Assert.Equal((line, word, isModern), (line, word, client.Own.Options.Kept.Quality.ModernUi));
        }

        Assert.Equal("", string.Join(" / ", client.Told));
        client.Host.End();
    });

    /// <summary>He has two clients open and chooses in the other one: it holds here too, with the two options that are each character's own, and this one asks nothing any more; and Original there gives back here what this character got.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHeChoosesInAnotherClient() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(LootAll: true), firstTime: true);
        var session = Enters(client);
        var own = client.Own.Options;
        string path = Path.Combine(client.Folder, "startup.json");
        void Other(Func<EnbQuickSetup, EnbQuickSetup> chooses)
        {
            var there = JsonNode.Parse(NextSharedSettingsTests.Text(path))!;
            var kept = chooses(there["QuickSetup"]?.Deserialize<EnbQuickSetup>() ?? new());
            there["QuickSetup"] = JsonSerializer.SerializeToNode(kept);
            there["QualityOfLife"]!["ModernUi"] = kept.IsModern;
            there["EnhancedGraphics"] = JsonSerializer.SerializeToNode(new EnbEnhancedGraphicsOptions(kept.IsModern, false, AnisotropicFiltering: kept.IsModern));
            NextSharedSettingsTests.Write(path, there.ToJsonString());
        }

        own.Keep(own.Kept with { Multibox = own.Kept.Multibox with { EnableDamageMeter = true } }); // he has one of the two already
        Other(static _ => new(true, true, "ModernUi", "9-9=RoutePlanner"));
        client.Until(() => own.Kept is { Quality.ModernUi: true, RoutePlanner: true }, "Modern");
        Assert.True(own.Kept is { Quality.LootAll: true, Multibox.EnableDamageMeter: true });
        client.Until(() => JsonNode.Parse(NextSharedSettingsTests.Text(path))!["QuickSetup"]!["Characters"]!.AsObject().Count == 2 && client.Host.Window.Preferences.QuickSetup!.Characters.Split(';').Length == 2, "both characters");
        Assert.Contains("9-9=RoutePlanner", client.Host.Window.Preferences.QuickSetup!.Characters);
        // The sharper graphics hold here too, and what this client wrote behind it did not undo them there.
        Assert.True(client.Host.Window.Preferences.EnhancedGraphics is { Enabled: true, AnisotropicFiltering: true });
        Assert.True((bool)JsonNode.Parse(NextSharedSettingsTests.Text(path))!["EnhancedGraphics"]!["Enabled"]!);
        // A third client wrote at the same time and had not seen this one: both stay.
        Other(static kept => kept with { Characters = "8-8=;9-9=RoutePlanner" });
        client.Until(() => client.Host.Window.Preferences.QuickSetup!.Characters.Split(';').Length == 3 && JsonNode.Parse(NextSharedSettingsTests.Text(path))!["QuickSetup"]!["Characters"]!.AsObject().Count == 3, "all three");

        Other(static kept => kept with { IsModern = false, Set = "", Characters = string.Join(';', kept.Characters.Split(';').Where(static c => !c.StartsWith("9-9", StringComparison.Ordinal) && !c.StartsWith("8-8", StringComparison.Ordinal))) });
        client.Until(() => own.Kept is { Quality.ModernUi: false, RoutePlanner: false }, "Original");
        Assert.True(own.Kept is { Quality.LootAll: true, Multibox.EnableDamageMeter: true });
        client.Until(() => client.Host.Window.Preferences.QuickSetup is { IsModern: false, Characters: "" }, "nothing is kept any more");
        Assert.True(client.Host.Window.Preferences.EnhancedGraphics is { Enabled: false });
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.ElapsedMilliseconds < EnbNextQuickSetup.Quiet + 1500;) Turns(client, 1);
        Assert.Null(Asked(session));
        Assert.Equal("", string.Join(" / ", client.Told));
        client.Host.End();
    });

    // One of three clients of the player, each with a character of its own, on the same startup.json. The two sections of a character are here, as his file and the one for all have them.
    private sealed class Seat(string name, EnbHostWindow window, string path, Dictionary<string, bool> forAll) : IEnbQuickSetupHost, IEnbNextChoicesKeeper
    {
        private readonly NextSharedQuality _shared = new(window, path, static _ => { });
        private readonly EnbStartupPreferencesFile _file = new(path, static _ => { });
        private EnbStartupPreferences _written = window.Preferences;
        private EnbNextChoices? _kept;
        public readonly Dictionary<string, bool> Own = new() { [IEnbOwnScopes.Navigation] = false, [IEnbOwnScopes.Multibox] = false };
        public EnbNextQuickSetup Setup = null!;
        public EnbNextOptions Options = null!;

        public EnbQuickSetup Kept { get => window.Preferences.QuickSetup ?? s_none; set => window.Change(p => p with { QuickSetup = value }); }
        private static readonly EnbQuickSetup s_none = new(Asked: true);
        public string Character => name;
        public bool MayAsk => false;
        public bool IsForAll(string section) => forAll.ContainsKey(section);
        public bool Planner => Is(IEnbOwnScopes.Navigation);
        public bool Meter => Is(IEnbOwnScopes.Multibox);
        public bool IsModern => window.Preferences.QualityOfLife?.ModernUi == true;

        // What is for all goes into his file too, as the mirror does it.
        private bool Is(string section) => forAll.TryGetValue(section, out bool on) ? Own[section] = on : Own[section];
        private void Put(string section, bool on)
        {
            Own[section] = on;
            if (forAll.ContainsKey(section)) forAll[section] = on;
        }

        EnbNextChoices IEnbNextChoicesKeeper.Kept
        {
            get
            {
                var now = new EnbNextChoices(window.Preferences.QualityOfLife ?? new(), new(), new(EnableDamageMeter: Meter), Planner, false);
                return _kept is { } kept && kept == now ? kept : _kept = now;
            }
        }

        public void Keep(EnbNextChoices now)
        {
            window.Change(p => p with { QualityOfLife = now.Quality });
            Put(IEnbOwnScopes.Navigation, now.RoutePlanner);
            Put(IEnbOwnScopes.Multibox, now.Multibox.EnableDamageMeter);
        }

        public void Share(string section)
        {
            forAll[section] = Own[section];
            Setup.Share(section);
        }

        // As the client at its start: the file is read, and who writes it hears what came from it.
        public void Begin()
        {
            _file.Read();
            window.Taken = _file.Took;
        }

        public void Step(EnbSClient session)
        {
            session.OwnOptions = Options;
            _shared.Step();
            Setup.Step();
        }

        public void Write()
        {
            if (window.Preferences == _written || !_file.Write(window.Preferences)) return;
            _written = window.Preferences;
        }

        public void Dispose() => _shared.Dispose();
    }

    private void Three(Action<EnbSClient, Seat[], Dictionary<string, bool>, Action<Seat, string>, Action<string, Func<Seat, bool>>, string> body) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = Enters(client);
        var (options, display) = (session.OwnOptions, session.OwnDisplay);
        session.OwnDisplay = null;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "three")).FullName, "startup.json");
        var file = new EnbStartupPreferencesFile(path, static _ => { });
        Assert.True(file.Write(file.Read() with { QualityOfLife = new(), QuickSetup = new(Asked: true) }));
        var forAll = new Dictionary<string, bool>();
        var seats = new[] { "1-1", "1-2", "1-3" }.Select(name => new Seat(name, new EnbHostWindow(client.Surface, file.Read(), static () => 0), path, forAll)).ToArray();
        foreach (var seat in seats)
        {
            (seat.Options, seat.Setup) = (new(seat), new(session, seat, static () => true));
            seat.Begin();
        }

        // All look, then all write, one behind the other, as clients do that hear of the same thing at once.
        void Pass()
        {
            foreach (var seat in seats) seat.Step(session);
            foreach (var seat in seats) seat.Write();
        }

        void Until(string what, Func<Seat, bool> done)
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            for (int stands = 0; stands < 30;)
            {
                Pass();
                stands = Array.TrueForAll(seats, s => done(s)) && Array.TrueForAll(seats, s => s.Kept == seats[0].Kept) && file.Read().QuickSetup == seats[0].Kept ? stands + 1 : 0;
                Assert.True(since.ElapsedMilliseconds < 15000, what + ": " + string.Join(" | ", seats.Select(static s => $"{s.IsModern} {s.Planner} {s.Meter} {s.Kept}")));
                Thread.Sleep(10);
            }
        }

        void Choose(Seat seat, string line)
        {
            session.OwnOptions = seat.Options;
            Assert.True(seat.Setup.Run(Encoding.ASCII.GetBytes(line)));
            seat.Setup.Step();
            Assert.True(Asked(session)!.OnAction(1));
            seat.Setup.Step();
        }

        Until("the start", static _ => true);
        body(session, seats, forAll, Choose, Until, path);
        foreach (var seat in seats) seat.Dispose();
        (session.OwnOptions, session.OwnDisplay) = (options, display);
        client.Host.End();
    });

    /// <summary>Three clients are open and one chooses: the others write themselves into the list at the same moment, and none is lost by it. What any of them chooses next holds for all, also at once behind the last choice, and each has at the end what he had.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThreeClientsAtOnce() => Three((session, seats, forAll, choose, until, path) =>
    {
        var (a, b, c) = (seats[0], seats[1], seats[2]);
        c.Own[IEnbOwnScopes.Multibox] = true; // his own choice
        foreach (var (first, second) in new[] { (a, b), (c, a), (b, b) })
        {
            choose(first, "/modern");
            until("Modern", static s => s is { IsModern: true, Planner: true, Meter: true } && EnbQuickSetup.Of(s.Kept.Characters).Count == 3);
            Assert.Equal("1-1=DamageMeter,RoutePlanner;1-2=DamageMeter,RoutePlanner;1-3=RoutePlanner", a.Kept.Characters);
            choose(second, "/original");
            until("Original", s => s is { IsModern: false, Planner: false, Kept.Characters: "" } && s.Meter == (s == c));
        }
    });

    /// <summary>A section that is the same for all his characters: what Modern switched on in it goes back from whichever of them, whether it was made so before Modern was chosen or behind it, and when each has his own again. What was on before stays on.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public void SectionsThatAreTheSameForAll(bool before, bool wasOn, bool apartAgain) => Three((session, seats, forAll, choose, until, path) =>
    {
        var (a, b, c) = (seats[0], seats[1], seats[2]);
        string[] sections = [IEnbOwnScopes.Navigation, IEnbOwnScopes.Multibox];
        foreach (string section in sections) b.Own[section] = wasOn;
        void Share() { foreach (string section in sections) b.Share(section); }
        if (before) Share();
        choose(a, "/modern");
        until("Modern", static s => s is { IsModern: true, Planner: true, Meter: true } && EnbQuickSetup.Of(s.Kept.Characters).Count == 3);
        if (!before) Share();
        until("for all", static s => s is { Planner: true, Meter: true });
        if (apartAgain)
        {
            forAll.Clear();
            until("each his own", static s => s is { Planner: true, Meter: true });
        }

        choose(c, "/original");
        until("Original", s => s is { IsModern: false, Kept.Characters: "" } && (s.Planner, s.Meter) == (wasOn, wasOn));
    });

    /// <summary>The same in the whole client, with the player's files: made the same for all behind Modern, and before it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSameForAllInTheClient(bool before) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = Enters(client);
        var own = client.Own;
        void Share()
        {
            foreach (string section in new[] { IEnbOwnScopes.Navigation, IEnbOwnScopes.Multibox })
            {
                own.SetForAll(section, true);
                Assert.True(own.IsForAll(section));
            }
        }

        if (before) Share();
        Assert.True(Type(client, session, "/modern").OnAction(1));
        Turns(client);
        if (!before) Share();
        Turns(client);
        string set = client.Host.Window.Preferences.QuickSetup!.Set;
        Assert.True(set.Contains("RoutePlanner", StringComparison.Ordinal) && set.Contains("DamageMeter", StringComparison.Ordinal), set);
        Assert.True(own.Options.Kept is { RoutePlanner: true, Multibox.EnableDamageMeter: true });
        Assert.True(Type(client, session, "/original").OnAction(1));
        Turns(client);
        Assert.True(own.Options.Kept is { RoutePlanner: false, Multibox.EnableDamageMeter: false });
        client.Host.End();
    });

    /// <summary>What this client could not write yet, because somebody held the file, is not lost by what another one chose meanwhile; and each character is a value of its own in the file.</summary>
    [Fact]
    public void WhatBothHaveChanged()
    {
        var alike = new EnbQuickSetup(true, true, "LootAll", "1-1=RoutePlanner;1-2=");
        Assert.Equal(new(true, false, "", "1-2=;1-3=DamageMeter"), (alike with { Characters = "1-1=RoutePlanner;1-2=;1-3=DamageMeter" }).Taking(new(true, false, "", "1-2="), alike));
        Assert.Equal(new(true, false, "", "1-2="), (alike with { IsModern = false, Set = "", Characters = "1-2=" }).Taking(alike with { Asked = false }, alike));
        string text = JsonSerializer.Serialize(alike);
        Assert.Contains("\"Characters\":{\"1-1\":\"RoutePlanner\",\"1-2\":\"\"}", text);
        Assert.Equal(alike, JsonSerializer.Deserialize<EnbQuickSetup>(text));
    }

    /// <summary>Clients that write without having seen each other: each entry stays, and one that its own client has taken out does not come back by another one that had only read it.</summary>
    [Fact]
    public void NoneWritesOverAnother()
    {
        string path = Path.Combine(Directory.CreateDirectory(_root).FullName, "startup.json");
        EnbStartupPreferencesFile Client() => new(path, static _ => { });
        static EnbStartupPreferences With(EnbStartupPreferences kept, string characters) => kept with { QuickSetup = new(true, true, "LootAll", characters) };
        Assert.True(Client().Write(With(new(), "")));
        var (a, b, c) = (Client(), Client(), Client());
        var (ofA, ofB, ofC) = (a.Read(), b.Read(), c.Read());
        Assert.True(a.Write(With(ofA, "1-1=")) && b.Write(With(ofB, "1-2=RoutePlanner")));
        string both = Client().Read().QuickSetup!.Characters;
        Assert.Equal("1-1=;1-2=RoutePlanner", both);

        c.Took(kept => With(kept, both));
        ofC = With(ofC, both);
        Assert.True(b.Write(With(ofB, "")));
        Assert.True(c.Write(With(ofC, both + ";1-3=")));
        Assert.Equal("1-1=;1-3=", Client().Read().QuickSetup!.Characters);
    }
}
