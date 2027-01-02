using System.Reflection;
using EnbNext.App;
using EnbNext.Presentation;
using Xunit.Abstractions;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What Next has of its own in the game, in the whole ported client as the program makes it. Who ports a window or another thing of Next's own makes it in <see cref="EnbOwnThings"/> and takes its line out of the lists here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOwnThingsTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-own-things-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>Classes of Next's own that the ported client does not have yet, or not from there; each with the reason. A line whose class is there is red too.</summary>
    private static readonly (string Name, string Why)[] ToCome =
    [
        ("EnbNextRouteBox", "made when the player has the map open with the route planner: NextClassicRouteTests"),
    ];

    /// <summary>What such a class can be given and is not; each with the reason.</summary>
    private static readonly (string Name, string Why)[] Empty =
    [
        ("EnbOwnDesk.TooltipArea", "only while the player wants the tooltips in a fixed position (NextHideInterfaceTests)"),
        ("EnbNextKeyWindow.Cover80", "it has keys alone, and nothing to see"),
        ("EnbOwnModel.Colour", "only when it shines in another colour than its own"),
        ("EnbOwnModel.Filled", "only of a gauge"),
        ("EnbOwnModel.Range", "only of the ring of a range"),
        ("EnbOwnTextBox.Changed", "only some lines want it"),
        ("EnbOwnChatWindow.Position", "only when the player has moved it"),
        ("EnbOwnChatWindow.Size", "only when the player has made it larger or smaller"),
        ("EnbNextStationWalk.Leader", "only while another client of the player leads, in the same station: NextMultiboxStationTests"),
        ("NextMultibox.LaunchGroup", "only in a group that is started together: EnbHostGroupsTests.AGroupIsStarted"),
        ("NextMultibox.Presence", "only what he shows his friends: EnbHostToldTests.SeveralShowThemselvesAsOne"),
        ("NextMultiboxFocus.Bus", "only when the player wants his other clients: EnbHostFocusTests"),
        ("NextMultibox.Bus", "only when the player wants his other clients: HisOtherClientsAreLookedForWhenHeWantsThat"),
    ];

    internal static bool IsOwn(Type type) => type is { IsNested: false, IsAbstract: false, IsInterface: false, IsValueType: false } && !type.IsSubclassOf(typeof(Delegate)) && !type.Name.EndsWith("Tests", StringComparison.Ordinal)
        && !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)) && (type.Name.StartsWith("EnbOwn", StringComparison.Ordinal) || type.Name.StartsWith("EnbNext", StringComparison.Ordinal) || type.Name.StartsWith("NextMultibox", StringComparison.Ordinal)
        || type.Name.StartsWith("NextRemote", StringComparison.Ordinal) || type.Name == "NextCircles" || type.Name.StartsWith("NextMarker", StringComparison.Ordinal)) && type.Namespace is "EnbNext.Engine" or "EnbNext.App";

    // A window, or a thing that works on the client or stands on the desk; and all of the player's other clients. The rest (a frame, a picture, a row of a list) belongs to one of these.
    private static bool HasToBeThere(Type type) => IsOwn(type) && (typeof(IEnbOwnWindow).IsAssignableFrom(type) || type.Name.StartsWith("Next", StringComparison.Ordinal)
        || type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(static c => c.GetParameters().Any(static p => p.ParameterType == typeof(EnbSClient) || p.ParameterType == typeof(EnbOwnDesk))));

    // Every object that can be reached from there, by its fields, as far as the classes of Next's own and what holds them (lists, arrays, closures) go.
    private static List<object> Reach(object from)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var waiting = new Queue<object>([from]);
        var all = new List<object>();
        while (waiting.TryDequeue(out var one))
        {
            if (!seen.Add(one)) continue;
            var type = one.GetType();
            if (IsOwn(type)) all.Add(one);
            else if (!ReferenceEquals(one, from) && type.Assembly != typeof(List<>).Assembly && !type.IsArray && !type.IsNested) continue;
            if (type.IsPrimitive || one is string or Pointer or MemberInfo or Assembly or Module or Thread or Task) continue;
            if (one is Array list)
            {
                if (type.GetElementType() is { IsPointer: false, IsPrimitive: false }) foreach (object? item in list) if (item is not null) waiting.Enqueue(item);
                continue;
            }

            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
                foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType.IsPointer || field.FieldType.IsPrimitive || field.FieldType.IsFunctionPointer || field.FieldType.IsByRefLike) continue;
                    if (field.GetValue(one) is { } value) waiting.Enqueue(value);
                }
        }

        return all;
    }

    internal static void Differ(IEnumerable<string> found, (string Name, string Why)[] named, string what)
    {
        string[] all = [.. found.Distinct().Order(StringComparer.Ordinal)];
        string unnamed = string.Join("\n", all.Where(n => !named.Any(x => x.Name == n)));
        Assert.True(unnamed.Length == 0, what + ":\n" + unnamed);
        string idle = string.Join("\n", named.Select(static x => x.Name).Where(n => !all.Contains(n)));
        Assert.True(idle.Length == 0, "named here without need:\n" + idle);
    }

    private static readonly EnbQualityOfLifeOptions s_modern = new(ModernUi: true, WaypointArrow: true, MissionTracker: true, Clock: true, ClockSeconds: true, ClockDate: true, Stopwatch: true);

    internal static EnbSClient Enters(Whole client)
    {
        client.Login();
        client.Enter();
        return Arrives(client);
    }

    /// <summary>He is in the game: the server of the tests says no word of his sector.</summary>
    internal static EnbSClient Arrives(Whole client)
    {
        var session = client.Host.Session!;
        // The server of the tests tells of no sector: it is there, with his ship.
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        return session;
    }

    /// <summary>Nothing of Next's own is forgotten in silence: what is a class in src is in the client, or stands in the list.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EverythingOfNextsOwnIsInTheClient() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern, pages: new EnbHostPagesTests.Source());
        Enters(client).SetMode(0); // in space, with the client's keys
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        var there = Reach(client.Own);
        var types = there.Select(static o => o.GetType()).ToHashSet();
        output.WriteLine(string.Join(" ", types.Select(static t => t.Name).Order(StringComparer.Ordinal)));
        var own = typeof(EnbOwnThings).Assembly.GetTypes().Concat(typeof(EnbHostOwnThings).Assembly.GetTypes()).Where(HasToBeThere).ToArray();
        Assert.True(own.Length > 30, own.Length.ToString());
        List<string> empty = [];
        foreach (object one in there)
            foreach (var member in one.GetType().GetMembers(BindingFlags.Instance | BindingFlags.Public))
            {
                var (type, value) = member switch
                {
                    FieldInfo { IsInitOnly: false } f => (f.FieldType, f.GetValue(one)),
                    PropertyInfo { CanWrite: true, CanRead: true } p when p.GetIndexParameters().Length == 0 && p.SetMethod!.IsPublic => (p.PropertyType, p.GetValue(one)),
                    _ => (typeof(int), 0),
                };
                if (value is null && (type.IsClass && type != typeof(string) || type.IsInterface || Nullable.GetUnderlyingType(type) is not null)) empty.Add(one.GetType().Name + "." + member.Name);
            }

        output.WriteLine("EMPTY " + string.Join(" ", empty.Distinct()));
        Differ(own.Where(t => !types.Contains(t)).Select(static t => t.Name), ToCome, "of Next's own, and not in the client (EnbOwnThings)");
        Differ(empty, Empty, "nobody fills it");
    });

    /// <summary>The windows of the Modern UI come and go with the player's choice, and nothing is left of them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowsComeAndGoWithTheInterface() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        Enters(client);
        var things = client.Own.Things!;
        Assert.Null(things.Modern);
        uint before = 0;
        bool same = false;
        // Two rounds to begin with, then two at a time: the client lets go of blocks of its own meanwhile, once; what a round leaves behind would be there each time.
        for (int round = 0; round < 14 && !same; round++)
        {
            if (round >= 2 && round % 2 == 0) before = Blocks;
            client.Host.Window.Change(static p => p with { QualityOfLife = s_modern });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var modern = things.Modern!;
            Assert.True(modern.Chat.Windows.Count > 0 && modern.Chat.Windows[0].IsOpen);
            Assert.Equal<object>([modern.Hold, modern.Equipment, modern.Vault, modern.Trade, modern.Loot, modern.HowMany, modern.Question], things.Desk.Followers);
            Assert.Same(client.Own.Lines, client.Host.Session!.ChatListener);
            // Another choice reaches the windows that are there.
            client.Host.Window.Change(static p => p with { QualityOfLife = s_modern with { ModernChatTextSize = 15, ChatTimes = !s_modern.ChatTimes, KeepLocalOnEscape = true, LootAll = true } });
            Assert.True(client.Host.Turn());
            Assert.Same(modern, things.Modern);
            Assert.Equal((15d, !s_modern.ChatTimes, true, true), (modern.Chat.TextSize, modern.Chat.Times, modern.Chat.Local.StaysWithEscape, modern.Loot.OffersAll));
            Assert.Same(client.Own.Box, modern.Loot.Others);
            var player = things.Play.Music.Player;
            if (round == 0)
            {
                things.Play.Music.MakeRadio = static () => new NextRadioFake();
                player.Listen(new(Guid.NewGuid(), "One", "http://one/"));
                player.Paused = true;
            }

            client.Host.Window.Change(static p => p with { QualityOfLife = s_modern with { ModernUi = false } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            Assert.Null(things.Modern);
            Assert.Null(player.Station); // its window is gone, and the game's music comes back
            Assert.False(player.Paused);
            Assert.Empty(modern.Chat.Windows);
            Assert.Empty(things.Desk.Followers);
            same = round >= 3 && round % 2 == 1 && Blocks == before;
        }

        Assert.True(same, before + " " + Blocks);
        Assert.Empty(client.Told);
    });

    /// <summary>The hold, the equipment and the vault: each alone in the Modern UI, whatever else is open; in retail's the hold closes the character, and the equipment stands beside the hold. Also when the player changes over while he plays, with one of them open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheHoldStandsAloneInTheModernUi() => EnbHostLoopTests.Alone(server =>
    {
        const int EquipmentKey = 7, CargoKey = 8, CharacterKey = 0xA;
        const int Hold = EnbPlayerWindows.Cargo, Equipment = EnbPlayerWindows.Equipment, Character = EnbPlayerWindows.Character;
        using var client = new Whole(_root, server);
        var session = Enters(client);
        var windows = Assert.IsType<EnbPlayerWindows>(session.Player1284);
        windows.SetView(session.MainView1354, true); // as when he arrives
        string State() => $"open {string.Join(' ', Enumerable.Range(0, 5).Where(windows.IsOpen))}, waits {windows.Waiting is not null}, itself {windows.Open7C} {windows.WorksBC}, bridge {session.Bridge128C?.CameraIndex18} {session.Bridge128C?.CameraIndex1C}, view {windows.View48 is not null}";
        void Has(string when, params int[] open)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); windows.Waiting is not null || session.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18 || !Enumerable.Range(0, 5).Where(windows.IsOpen).SequenceEqual(open);)
            {
                Assert.True(client.Host.Turn());
                windows.Step(); // the view of space does that when it is shown
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), when + ": " + State());
            }
        }

        void Take(bool modern)
        {
            client.Host.Window.Change(p => p with { QualityOfLife = s_modern with { ModernUi = modern } });
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        }

        for (int round = 0; round < 2; round++)
        {
            // Retail's.
            Assert.False(windows.Apart);
            Assert.True(windows.OnAction(CharacterKey));
            Has("the character", Character);
            Assert.True(windows.OnAction(CargoKey));
            Has("the hold instead of the character", Hold);
            Assert.True(windows.OnAction(CargoKey));
            Has("nothing");
            Assert.True(windows.OnAction(EquipmentKey));
            Has("the equipment beside the hold", Hold, Equipment);

            // The other one, with these two open.
            Take(true);
            Has("nothing of retail's");
            Assert.True(windows.Apart);
            Assert.True(session.Bridge128C is null or { CameraIndex18: 0 }, "the bridge has not turned home");
            Assert.True(windows.OnAction(CharacterKey));
            windows.Open(Character);
            Has("the character", Character);
            Assert.True(windows.OnAction(EquipmentKey));
            Has("the equipment alone, and the character stays", Equipment, Character);
            var modern = client.Own.Things!.Modern!;
            Assert.True(client.Host.Turn());
            Assert.False(modern.Hold.IsOpen);
            Assert.True(windows.OnAction(CargoKey));
            Has("the hold too", Hold, Equipment, Character);
            Assert.True(client.Host.Turn());
            Assert.True(modern.Hold.IsOpen); // Next's stands for the client's
            Assert.True(windows.OnAction(CargoKey));
            Has("only the hold closes", Equipment, Character);
            Assert.True(client.Host.Turn());
            Assert.False(modern.Hold.IsOpen);
            windows.Close(Character, true);
            Assert.True(windows.OnAction(CargoKey));
            Has("both", Hold, Equipment);
            Take(false);
            Has("nothing that was opened alone");
        }

        // Asked for while the bridge still turns to the hold.
        Assert.True(windows.OnAction(CargoKey));
        Take(true);
        Has("nothing, for it had been opened as retail's");
        client.Until(() => windows.Apart, "each by itself");
        Assert.True(session.Bridge128C is null or { CameraIndex18: 0 });
        client.Host.End();
        Assert.Empty(client.Told);
    });

    private static uint Blocks => EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameWithTheModernUiMakesNothing() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        for (int i = 0; i < 400; i++) client.Host.Turn();
        long least = long.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) client.Host.Turn();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.Equal(0, least);
        // The indicator of the connection says how many there are a second.
        var rate = client.Own.Things!.Modern!.Screen.Buttons.Performance!;
        for (var since = System.Diagnostics.Stopwatch.StartNew(); rate() is null && since.Elapsed < TimeSpan.FromSeconds(20);) client.Host.Turn();
        Assert.InRange(rate()!.Fps, 0.1, 100_000);
    });

    /// <summary>Where a window lies and how large it is stands in startup.json, by the name it has there; one that keeps it elsewhere, or not at all, is named here.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachWindowHasItsPlaceInTheChoices() => EnbHostLoopTests.Alone(server =>
    {
        string[] elsewhere = ["Abilities", "ActionBar", "Buttons", "Chat", "ChatDialog", "ChatReplies", "Circle", "ClassicCircles", "Details", "Dragged", "DraggedShortcut", "Edit mode", "Engine", "Experience", "FinderList", "FrameRate", "Group", "GuildQuestion", "GuildTexts", "HowMany", "MapMarker", "Menu", "Multibox", "Player", "Question", "Quit", "Target", "TargetButtons", "Tooltip"];
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        var places = client.Own.Things!.Desk.Places!;
        List<string> without = [];
        double at = .1;
        foreach (string name in Reach(client.Own).OfType<EnbOwnWindow>().Select(static w => w.Name).Append("LocalStation").Distinct())
        {
            at += .01;
            places.Moved(name, new(at, at / 2));
            if (places.PlaceOf(name) is not { } there) without.Add(name);
            else Assert.Equal(new(at, at / 2), there);
            if (places.SizeOf(name) is null) places.Resized(name, new(300 + at, 200));
            if (name is "Local" or "LocalStation" or "Wiki" or "Database" or "Map" or "Galaxy" or "Items") Assert.Equal(new(300 + at, 200), places.SizeOf(name));
            if (name is "Clock" or "Stopwatch") Assert.Equal(new(300 + at, 300 + at), places.SizeOf(name)); // one number
        }

        output.WriteLine(string.Join(" ", without.Order(StringComparer.Ordinal)));
        Assert.Equal(elsewhere, without.Order(StringComparer.Ordinal));
        var maps = client.Own.Things.Modern!.Chat.Maps;
        maps.Sector.ChoiceChanged!();
        maps.Galaxy.ChoiceChanged!();
        client.Own.Things.Modern.Chat.Local.OpacityChanged!(.5);
        client.Own.Things.Modern.Chat.Local.ColumnsChanged!(3);
        client.Own.Things.Modern.Chat.Local.WantedChanged!(true);
        var kept = client.Host.Window.Preferences;
        Assert.Equal((true, .5, 3), (kept.ModernLocalOpen, kept.ModernLocalOpacity, kept.ModernLocalColumns));
        Assert.True(client.Host.Turn());
        Assert.Contains("\"ModernLocalOpacity\":0.5", File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", ""));
    });

    /// <summary>Which windows have the gear; the others stay as solid as they are. What was chosen for their backgrounds is there again, and what is for all is Local's too, which keeps it with its own choices.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundsAreKept() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        client.Host.Window.Change(static p => p with { ModernBackgrounds = new() { ["Skills"] = .25, ["*"] = .6 }, ModernLocalOpacity = .1 });
        Enters(client);
        var desk = client.Own.Things!.Desk;
        var local = client.Own.Things.Modern!.Chat.Local;
        Assert.Equal((.25, .6, .1), (desk.Grounds.Of("Skills"), desk.Grounds.Of("Inventory"), local.Opacity));
        var has = typeof(EnbOwnWindow).GetProperty("HasSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        string gears = string.Join(' ', Reach(client.Own).OfType<EnbOwnWindow>().Where(w => (bool)has.GetValue(w)!).Select(static w => w.Name).Distinct().Order(StringComparer.Ordinal));
        output.WriteLine(gears);
        Assert.Equal("Clock Commands Database Details Equipment Factions Finder FinderList Friends Galaxy Guild GuildTexts Inventory Items Local Log Loot Map Meter Missions Music Options Skills StationMap Stopwatch Talk Terminal Trade Vault Vendor Wiki", gears);

        desk.Grounds.SetAll(.3);
        Assert.Equal((.3, .3, .3), (desk.Grounds.Of("Skills"), desk.Grounds.Of("Inventory"), local.Opacity));
        Assert.Equal(.59, client.Own.Things.Modern.Chat.Maps.Sector.Solid);
        Assert.True(client.Host.Turn());
        string file = File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", "");
        Assert.Contains("\"ModernBackgrounds\":{\"*\":0.3}", file.Replace("\r", "").Replace("\n", ""));
        Assert.Contains("\"ModernLocalOpacity\":0.3", file);
    });

    /// <summary>Two clients of the player: what one chooses for a window is seen in the other, and "Use for all windows" in one leaves nothing of what the other has chosen, and is seen there too, in "Local" as well. The details of an item keep what was chosen for them, also by the other client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundsOfTwoClients() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        var desk = client.Own.Things!.Desk;
        string path = Path.Combine(client.Folder, "startup.json");
        string File_()
        {
            try { return string.Join(' ', (System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["ModernBackgrounds"] as System.Text.Json.Nodes.JsonObject ?? []).Select(static p => p.Key + "=" + p.Value)); }
            catch (IOException) { return "held"; }
        }

        void Other(Action<Dictionary<string, double>> change)
        {
            var file = new EnbStartupPreferencesFile(path, static _ => { });
            var kept = file.Read();
            Dictionary<string, double> all = new(kept.ModernBackgrounds ?? []);
            change(all);
            Assert.True(file.Write(kept with { ModernBackgrounds = all }));
        }

        desk.Grounds.Set("Skills", .5);
        desk.Grounds.Keep("Skills");
        client.Until(() => File_() == "Skills=0.5", "the one of this client");
        Other(static all => all["Inventory"] = .3);
        client.Until(() => desk.Grounds.Of("Inventory") == .3, "the other one's here");
        Assert.Equal(.5, desk.Grounds.Of("Skills"));
        // While a gear is open here the desk waits with what the other one chooses, and what is kept behind it takes nothing of that away.
        desk.SettingsOf = client.Own.Things.Modern!.Hold;
        Other(static all => all["Inventory"] = .4);
        client.Until(() => client.Host.Window.Preferences.ModernBackgrounds!["Inventory"] == .4, "the other one's in the choices");
        Assert.Equal(.3, desk.Grounds.Of("Inventory"));
        desk.Grounds.Set("Skills", .1);
        desk.Grounds.Keep("Skills");
        client.Until(() => File_() == "Skills=0.1 Inventory=0.4", "both");
        desk.SettingsOf = null;
        client.Until(() => desk.Grounds.Of("Inventory") == .4, "the other one's here behind it");
        // Both choose for one window, the other one later, and for a second window too: the later one counts.
        desk.Grounds.Set("Skills", .15);
        desk.Grounds.Keep("Skills");
        client.Until(() => File_().Contains("Skills=0.15", StringComparison.Ordinal), "this client's");
        Other(static all => (all["Skills"], all["Inventory"]) = (.9, .8));
        client.Until(() => desk.Grounds.Of("Inventory") == .8 && desk.Grounds.Of("Skills") == .9, "the later ones");
        for (int i = 0; i < 50; i++) Assert.True(client.Host.Turn());
        Assert.Equal("Skills=0.9 Inventory=0.8", File_());
        // The other one sees what is chosen here and puts it back at once: that is a choice too.
        desk.Grounds.Set("Skills", .45);
        desk.Grounds.Keep("Skills");
        client.Until(() => File_().Contains("Skills=0.45", StringComparison.Ordinal), "this client's again");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.ElapsedMilliseconds < 1200;) Assert.True(client.Host.Turn());
        Other(static all => all["Skills"] = .9);
        client.Until(() => desk.Grounds.Of("Skills") == .9, "put back");
        desk.Grounds.SetAll(.7);
        client.Until(() => File_() == "*=0.7", "one for all");
        Other(static all =>
        {
            all.Clear();
            all["*"] = .2;
        });
        client.Until(() => desk.Grounds.Of("Skills") == .2, "the other one's for all");
        Assert.Equal(.2, client.Own.Things.Modern!.Chat.Local.Opacity);
        Assert.Equal(.2, client.Host.Window.Preferences.ModernLocalOpacity);
        for (int i = 0; i < 50; i++) Assert.True(client.Host.Turn());
        Assert.Equal("*=0.2", File_());
        Assert.Equal((1, .2), (desk.Grounds.Of("Details"), desk.Grounds.Of("Vault")));
        desk.SettingsOf = client.Own.Things.Modern.Hold;
        Other(static all => all["Details"] = .35);
        client.Until(() => client.Host.Window.Preferences.ModernBackgrounds!.ContainsKey("Details"), "the other one's details");
        desk.Grounds.SetAll(.6);
        desk.SettingsOf = null;
        client.Until(() => File_() == "*=0.6 Details=0.35", "one for all but them");
        Assert.Equal((.35, .6), (desk.Grounds.Of("Details"), desk.Grounds.Of("Vault")));
    });

    /// <summary>Who has only the old choice of the maps, see-through or not, sees the same as before. The older versions read what the slider has set as that choice, and what they set counts here.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundOfTheMapsIsKept() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        EnbOwnMaps Maps() => client.Own.Things!.Modern!.Chat.Maps;
        void Again(Func<EnbStartupPreferences, EnbStartupPreferences> change)
        {
            foreach (bool modern in new[] { false, true })
            {
                client.Host.Window.Change(p => change(p) with { QualityOfLife = s_modern with { ModernUi = modern } });
                for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            }
        }

        Assert.Equal((.59, .59), (Maps().Sector.Solid, Maps().Galaxy.Solid));
        Again(static p => p with { ModernMapSeeThrough = false });
        Assert.Equal((1, .59), (Maps().Sector.Solid, Maps().Galaxy.Solid));
        Maps().Sector.Restore(7, false, .25);
        Maps().Sector.ChoiceChanged!();
        Maps().Galaxy.Restore(1, false);
        Maps().Galaxy.ChoiceChanged!();
        var kept = client.Host.Window.Preferences;
        Assert.Equal((true, .25, false, 1), (kept.ModernMapSeeThrough, kept.ModernMapSolid, kept.ModernGalaxySeeThrough, kept.ModernGalaxySolid));
        Again(static p => p);
        Assert.Equal((.25, 1), (Maps().Sector.Solid, Maps().Galaxy.Solid));
        Assert.Contains("\"ModernMapSolid\":0.25", File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", ""));
        Again(static p => p with { ModernMapSeeThrough = false, ModernGalaxySeeThrough = true }); // as an older version leaves the file
        Assert.Equal((1, .59), (Maps().Sector.Solid, Maps().Galaxy.Solid));
    });

    /// <summary>The hold and the vault have each their own view and order. Who has never chosen has the icons, and so has who comes back from an older version, which does not write them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheListsOfTheItemsAreKept() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        EnbOwnModern Modern() => client.Own.Things!.Modern!;
        void Again(Func<EnbStartupPreferences, EnbStartupPreferences> change)
        {
            foreach (bool modern in new[] { false, true })
            {
                client.Host.Window.Change(p => change(p) with { QualityOfLife = s_modern with { ModernUi = modern } });
                for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            }
        }

        Assert.Equal(((false, 0, false), (false, 0, false)), (Modern().Hold.View, Modern().Vault.View));
        Modern().Hold.Restore((true, EnbOwnStock.ByQuality, true));
        Modern().Hold.ViewChanged!();
        Assert.Equal((false, 0, false), (client.Host.Window.Preferences.ModernVaultList, client.Host.Window.Preferences.ModernVaultSort, client.Host.Window.Preferences.ModernVaultSortDown));
        Modern().Vault.Restore((true, EnbOwnStock.ByCategory, false));
        Modern().Vault.ViewChanged!();
        Again(static p => p);
        Assert.Equal(((true, EnbOwnStock.ByQuality, true), (true, EnbOwnStock.ByCategory, false)), (Modern().Hold.View, Modern().Vault.View));
        string file = File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", "");
        Assert.Contains("\"ModernInventoryList\":true", file);
        Assert.Contains("\"ModernVaultSort\":5", file);
        // A number of no column.
        Again(static p => p with { ModernInventorySort = 77 });
        Assert.Equal((true, EnbOwnStock.ByName, true), Modern().Hold.View);
        var older = System.Text.Json.Nodes.JsonNode.Parse(file)!.AsObject();
        foreach (string name in older.Select(static p => p.Key).Where(static k => k.StartsWith("ModernInventoryL", StringComparison.Ordinal) || k.StartsWith("ModernInventoryS", StringComparison.Ordinal) || k.StartsWith("ModernVaultL", StringComparison.Ordinal) || k.StartsWith("ModernVaultS", StringComparison.Ordinal)).ToArray()) older.Remove(name);
        var read = System.Text.Json.JsonSerializer.Deserialize<EnbStartupPreferences>(older.ToJsonString())!;
        Assert.Equal((false, 0, false, false), (read.ModernInventoryList, read.ModernInventorySort, read.ModernInventorySortDown, read.ModernVaultList));
    });

    /// <summary>The game ends while the slider of a map is held: where it stands is kept.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundIsKeptWhenTheGameEnds() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client).SetMode(0);
        var map = client.Own.Things!.Modern!.Chat.Maps.Galaxy;
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        map.Want(true);
        client.Until(() => map.IsOpen && map.Hits.Any(static h => h.Part == EnbOwnWindow.Gear), "the map");
        void Mouse(SDL.SDL_EventType type, double part)
        {
            var track = map.Desk.Menu.TrackOf("Background") ?? map.Hits.Last(static h => h.Part == EnbOwnWindow.Gear).Bounds;
            (client.Surface.X, client.Surface.Y) = ((float)((track.X + track.Width * part) / map.Desk.Size.Width * client.Surface.PixelWidth), (float)(track.Center.Y / map.Desk.Size.Height * client.Surface.PixelHeight));
            SDL.SDL_Event e = default;
            e.type = (uint)type;
            if (type == SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            else (e.button.button, e.button.x, e.button.y) = (1, client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the event");
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        }

        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, .5);
        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, .5);
        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, .5);
        Assert.NotNull(map.Desk.Menu.TrackOf("Background"));
        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, .5);
        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, .5);
        Mouse(SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, .25);
        double solid = map.Solid;
        Assert.InRange(solid, .2, .3);
        Assert.Null(client.Host.Window.Preferences.ModernGalaxySolid);
        client.Host.End();
        Assert.Contains("\"ModernGalaxySolid\":" + solid.ToString(System.Globalization.CultureInfo.InvariantCulture), File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", ""));
    });

    /// <summary>What the Modern windows have of the damage meter and of the missions that are followed: "Local" counts only while it shows a column of damage, and its button "Track" goes with the option; with retail's interface nothing of it is asked for any more.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowsHaveTheMeterAndTheTracker() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        var (things, play) = (client.Own.Things!, client.Own.Things!.Play);
        var chat = things.Modern!.Chat;
        Assert.Same(play.Damage.Ledger, chat.Local.Combat);
        client.Host.Session!.SetMode(0); // in space, with what is drawn over it
        void Turns(EnbQualityOfLifeOptions? options = null)
        {
            if (options is not null) client.Host.Window.Change(p => p with { QualityOfLife = options });
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        }

        void Local(bool open, int columns)
        {
            chat.Local.Restore(open, 1, columns);
            Turns();
            if (chat.Local.IsOpen != open) chat.Local.Toggle(); // closed by the player: Restore closes nothing
            Turns();
            Assert.True(open == chat.Local.IsOpen, $"{chat.Local.IsOpen} loading {client.Host.Session!.IsLoading} ship {client.Host.Session.GetPlayerObject() is not null} wanted {chat.Local.Wanted}");
        }

        Local(true, 1); // the speed alone
        Assert.False(play.Damage.WantsLedger);
        Assert.Equal(EnbOwnLocal.DamageColumns, EnbOwnLocal.Columns.Select(static (c, n) => c.Tip.Contains("amage", StringComparison.Ordinal) ? 1 << n : 0).Sum());
        for (int column = 1; column < EnbOwnLocal.Columns.Length; column++)
        {
            Local(true, 1 << column);
            Assert.True(play.Damage.WantsLedger && play.Damage.Combat.Collects);
        }

        Local(false, 2);
        Assert.False(play.Damage.WantsLedger);
        Local(true, 2);
        Assert.Same(play.Missions, chat.Person.Tracked);
        Turns(s_modern with { MissionTracker = false });
        Assert.Null(chat.Person.Tracked);
        Turns(s_modern);

        // A click on the tracker shows the mission in Next's window.
        var session = client.Host.Session!;
        if (session.LocalPlayer.Player == null) session.LocalPlayer.Initialize(session.PlayerObjectId);
        var missions = &((EnbNext.Net7.Retail.EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->Missions;
        missions->Property.State = 1;
        NextOwnWorld.Set(&((EnbNext.Net7.Retail.EnbMissionAuxData*)missions->Begin[0])->ID, 500);
        NextOwnWorld.Set(&((EnbNext.Net7.Retail.EnbMissionAuxData*)missions->Begin[0])->Name, "One");
        play.Missions.Click(500);
        Turns();
        Assert.True(chat.Person.Missions.IsOpen);
        Assert.Equal(500, chat.Person.Missions.Chosen);
        Turns(s_modern with { ModernUi = false });
        Assert.True(!play.Damage.WantsLedger && play.Missions.Opened is null);
        Assert.Empty(client.Told);
    });

    /// <summary>The size of the text of a talk is the player's: it is kept in startup.json, and the next windows have it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTextOfATalkStaysAsLargeAsHeMadeIt() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        var talks = client.Own.Things!.Modern!.Chat.Talks;
        Assert.Equal(1.15, talks.TextSize);
        Assert.Null(client.Host.Window.Preferences.ModernDialogueTextScale);
        talks.Entries().Single(static e => e.Label == "Larger text").Run!();
        Assert.Equal((1.3, 1.3), (talks.TextSize, client.Host.Window.Preferences.ModernDialogueTextScale));
        foreach (bool modern in new[] { false, true })
        {
            client.Host.Window.Change(p => p with { QualityOfLife = s_modern with { ModernUi = modern } });
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        }

        var next = client.Own.Things.Modern!.Chat.Talks;
        Assert.NotSame(talks, next);
        Assert.Equal(1.3, next.TextSize);
        Assert.Contains("\"ModernDialogueTextScale\":1.3", File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", ""));
    });

    /// <summary>Each session has its own; the lines of the chat and the markers are the player's. The title names who plays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSessionHasItsOwn() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        var first = Enters(client);
        var (things, box) = (client.Own.Things!, client.Own.Box!);
        Assert.Equal("EnbNext: " + client.Host.CharacterName, client.Surface.Title);
        Assert.Equal("madeup", client.Host.AccountName);
        Assert.True(client.Host.CharacterName.Length > 0);
        Assert.True(first.OwnCommands!.Run("/fps"u8) && things.Title.IsShown);
        Assert.True(ReferenceEquals(first.OwnDeeds, box) && ReferenceEquals(first.OwnEars, box) && ReferenceEquals(box.Play, things.Play));
        Assert.True(first.OwnCommands.Run("/reconnect"u8));
        client.Until(() => client.Own.Things is null, "the end of the session");
        Assert.Equal("EnbNext", client.Surface.Title);
        Assert.True(first.OwnDeeds is null && first.OwnEars is null && first.OwnPilot is null && first.ChatListener is null);
        client.Until(() => client.Own.Things is { } now && !ReferenceEquals(now, things), "the next one");
        Assert.NotSame(first, client.Host.Session);
        Assert.Same(client.Own.Lines, client.Host.Session!.ChatListener);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The player's other clients are looked for when he has that switched on for this character; and with the end of the session this one is not there any more.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisOtherClientsAreLookedForWhenHeWantsThat() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        Enters(client);
        client.Until(() => client.Own.Box!.Capture() is not null, "who plays");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn()); // it looks once a second
        Assert.Null(client.Own.Box!.Bus);
        string folder = Path.Combine(client.Folder, "multibox");
        client.Own.Options.Keep(client.Own.Options.Kept with { Multibox = client.Own.Options.Kept.Multibox with { Enabled = true } });
        client.Until(() => client.Own.Box.Bus is not null, "the way to the others");
        client.Until(() => Directory.Exists(folder) && Directory.GetFiles(folder, "*.peer").Length == 1, "it can be found");
        var box = client.Own.Box;
        client.Host.End();
        Assert.Null(box.Bus);
        Assert.Empty(Directory.GetFiles(folder, "*.peer"));
    });

    /// <summary>The route planner is the choice of each character, in Next's file; it is there from the login on, with either interface, and it is taken anew when the player changes it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCharactersOwnSettingsAreTaken(bool plans) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        const ulong Account = 0, Avatar = 0xBC02_0000_0000_0000; // of the first in the list: its 700, read from the other end
        string folder = Directory.CreateDirectory(Path.Combine(client.Folder, "characters")).FullName;
        var first = EnbNext.Assets.EnbCharacterInterfaceSettings.Load(Account, Avatar, folder);
        first.Save(plans, plans, Guid.Empty);
        Enters(client);
        var things = client.Own.Things!;
        Assert.Equal((Account, Avatar), (client.Host.Account, client.Host.Character));
        Assert.Equal((plans, plans, plans), (things.Character.AutoPilotAvailable, things.Play.Autopilot.IsAllowed, things.Modern!.Chat.Maps.PlansRoutes));
        client.Own.Options.Keep(client.Own.Options.Kept with { RoutePlanner = !plans, AutoPilot = false });
        Assert.Equal((false, !plans), (things.Play.Autopilot.IsAllowed, things.Modern.Chat.Maps.PlansRoutes));
    });

    /// <summary>An old Next's choice, one character's settings for all, becomes the earlier client's before anything of the character is read; retail's options for all characters are his then, what he changes last goes to all, at the end of a session and of the program, and
    /// what another client changes comes to him while he plays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHoldsForAllCharacters() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        string forAll = Path.Combine(client.Folder, "all-characters", "game-options.ini"), old = Path.Combine(client.Folder, "shared-character-settings.json");
        string Ini(string warp) => $"[BOOL-000]\nOptionName=Camera_Warp\nOptionValue={warp}\n\n";
        bool ForAll(string warp)
        {
            try { return File.ReadAllText(forAll).Replace("\r", "").Contains($"OptionName=Camera_Warp\nOptionValue={warp}\n", StringComparison.Ordinal); }
            catch (IOException) { return false; }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(forAll)!);
        File.WriteAllText(forAll, Ini("no"));
        File.WriteAllText(old, "{\"Account\":1,\"Avatar\":2,\"Session\":3}");
        client.Login();
        Assert.True(File.Exists(old));
        var session = client.Enter();
        Assert.False(File.Exists(old));
        Assert.Equal(new SettingsScopes(true, true, true, true), SettingsScopes.Read(Path.Combine(client.Folder, "settings-scopes.json")));
        Assert.False(session.Options!.GetBoolean("Camera_Warp"u8));

        // Another client.
        File.WriteAllText(forAll, Ini("yes"));
        client.Until(() => session.Options.GetBoolean("Camera_Warp"u8), "what the other client changed");

        // The last thing before the session ends, and before the program does.
        session.Options.FindBoolean("Camera_Warp"u8)->Value = 0;
        Assert.True(session.OwnCommands!.Run("/reconnect"u8));
        client.Until(() => client.Own.Things is null, "the end of the session");
        Assert.True(client.Host.Turn());
        Assert.True(client.Own.Things is null && ForAll("no")); // not only when the next one comes
        client.Until(() => client.Own.Things is not null, "the next one");
        session = client.Host.Session!;
        Assert.False(session.Options!.GetBoolean("Camera_Warp"u8));
        session.Options.FindBoolean("Camera_Warp"u8)->Value = 1;
        client.Host.End();
        Assert.True(ForAll("yes"));
        Assert.DoesNotContain(client.Told, static line => line.Contains("all characters", StringComparison.Ordinal));
    });

    /// <summary>With keys as Windows sends them, the windows of the Modern UI that have no key in retail open and close with theirs; one that is given on the page of the keys holds at once and is in Next's file; without the Modern UI none of them does anything.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NextsWindowsHaveTheirKeys()
    {
        EnbControlKeysManager.Forget(); // as at the start of the program: another test may have read control_keys.ini without Next's
        try { EnbHostLoopTests.Alone(server =>
        {
            using var client = new Whole(_root, server, choices: s_modern);
            var session = Enters(client);
            session.SetMode(0);
            for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
            void Press(char letter, SDL.SDL_Keymod with = 0)
            {
                foreach (var type in new[] { SDL.SDL_EventType.SDL_EVENT_KEY_DOWN, SDL.SDL_EventType.SDL_EVENT_KEY_UP })
                {
                    SDL.SDL_Event e = default;
                    e.type = (uint)type;
                    (e.key.scancode, e.key.key, e.key.mod, e.key.down) = ((SDL.SDL_Scancode)((int)SDL.SDL_Scancode.SDL_SCANCODE_A + letter - 'a'), (SDL.SDL_Keycode)letter, with, type == SDL.SDL_EventType.SDL_EVENT_KEY_DOWN);
                    client.Surface.Events.Enqueue(e);
                }

                client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the keys");
                int shown = client.Surface.Presented;
                client.Until(() => client.Surface.Presented >= shown + 3, "the pictures behind them");
            }

            var (own, chat) = (client.Own, client.Own.Things!.Modern!.Chat);
            Assert.False(chat.Local.IsOpen);
            Press('b');
            Assert.True(chat.Local.IsOpen);
            Press('b');
            Assert.False(chat.Local.IsOpen);

            // He gives the others a key, as the page of the keys does it.
            var keys = EnbControlKeysManager.Find(session)!;
            foreach (var (action, key) in ((string, string)[])[(EnbNext.Assets.EnbNextControls.Factions, "@^F"), (EnbNext.Assets.EnbNextControls.CaptainLog, "@^L"), (EnbNext.Assets.EnbNextControls.Items, "@^I"), (EnbNext.Assets.EnbNextControls.Music, "@^M")])
                foreach (ref var mapping in keys.Keys) if (mapping.Definition->Name.ToString() == action) mapping.First = EnbControlKeysManager.ChordOf(key);
            keys.Save(EnbNext.RetailRender.EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            var both = SDL.SDL_Keymod.SDL_KMOD_LALT | SDL.SDL_Keymod.SDL_KMOD_LCTRL;
            Press('f', both);
            Assert.True(chat.Person.Factions.IsOpen);
            Press('f', both);
            Assert.False(chat.Person.Factions.IsOpen);
            Press('l', both);
            Assert.True(chat.Social.Log.IsOpen);
            Press('l', both);
            Assert.True(chat.Social.Log.IsOpen); // he writes there, so the key is the page's
            EnbGadget.StickyLeft = null; // as when he goes out of the text
            Press('l', both);
            Assert.False(chat.Social.Log.IsOpen);
            var (items, music) = (own.Things!.Modern!.Items, own.Things.Modern.Music);
            foreach (bool open in (bool[])[true, false])
            {
                Press('i', both);
                Assert.Equal((open, false), (items.IsOpen, music.IsOpen));
            }

            foreach (bool open in (bool[])[true, false])
            {
                Press('m', both);
                Assert.Equal((false, open), (items.IsOpen, music.IsOpen));
            }

            Assert.Contains("@^F", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(client.Folder, "next-keys")))));

            // Without the Modern UI.
            own.Options.Keep(own.Options.Kept with { Quality = s_modern with { ModernUi = false } });
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            Press('b');
            Press('f', both);
            Press('i', both);
            Press('m', both);
            Assert.True(own.Things!.Modern is null && !chat.Local.IsOpen && !chat.Person.Factions.IsOpen && !items.IsOpen && !music.IsOpen);
            Assert.False(EnbControlKeysManager.Own!.IsModern); // so the page of the keys does not show them

            // The last thing he does, while somebody has the file.
            string file = Assert.Single(Directory.GetFiles(Path.Combine(client.Folder, "next-keys")));
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                foreach (ref var mapping in keys.Keys) if (mapping.Definition->Name.ToString() == EnbNext.Assets.EnbNextControls.Factions) mapping.First = EnbControlKeysManager.ChordOf("@^G");
                keys.Save(EnbNext.RetailRender.EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            }

            Assert.DoesNotContain("@^G", File.ReadAllText(file));
            Assert.Single(client.Told);
            client.Host.End();
            Assert.Contains("@^G", File.ReadAllText(file));
            Assert.Null(EnbControlKeysManager.Own);
        }); }
        finally { EnbControlKeysManager.Forget(); }
    }

    /// <summary>What the player chooses on the pages of the graphics takes effect in the client as the program makes it, at once and on trial until "Ok": the size, the scale, the card. His own size and place are in his file, those for all in startup.json, whichever are in use when a session ends
    /// and when the program does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsChosenOfTheGraphicsHolds() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        client.Surface.Sizes = [new(1024, 768, EnbDisplayMode.Windowed), new(1600, 1200, EnbDisplayMode.Windowed)];
        var session = Enters(client);
        session.SetMode(0);
        string startup = Path.Combine(client.Folder, "startup.json"), his = EnbCharacterDisplayPreferences.PathFor(startup, client.Host.Account, client.Host.Character);
        EnbStartupPreferences ForAll() => System.Text.Json.JsonSerializer.Deserialize<EnbStartupPreferences>(File.ReadAllText(startup))!;
        EnbCharacterDisplayPreferences His() => System.Text.Json.JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(his))!;
        void Turns(int count = 3)
        {
            for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
        }

        T Page<T>(int page) where T : EnbOptionPage
        {
            var chat = (EnbChatPanel)session.ChatPanel!;
            chat.CloseOptionsPage();
            Turns();
            chat.SetNextOptionsPage(page);
            for (int i = 0; i < 100 && chat.Page104 is not T { Value98: 0 }; i++) Turns(1);
            return Assert.IsType<T>(chat.Page104);
        }

        // The size, for him alone.
        Assert.False(File.Exists(his));
        int all = client.Surface.Size;
        Assert.NotEqual(1600, all);
        var graphics = Page<EnbOptionSliderWindow>(5);
        graphics.OnAction(EnbOptionSliderWindow.ForCharacter);
        graphics.OnAction(EnbOptionSliderWindow.Resolution);
        graphics.OnAction(EnbOptionSliderWindow.FirstSize + 1);
        Assert.Equal(1600, client.Surface.Size);
        Turns();
        Assert.False(File.Exists(his)); // on trial
        graphics.OnAction(EnbOptionSliderWindow.Cancel);
        Assert.Equal(all, client.Surface.Size);
        graphics = Page<EnbOptionSliderWindow>(5);
        Assert.Equal(client.Host.CharacterName, EnbInstalledInterfaceRig.TextOf(graphics.Whose(1)!));
        graphics.OnAction(EnbOptionSliderWindow.ForCharacter);
        graphics.OnAction(EnbOptionSliderWindow.Resolution);
        graphics.OnAction(EnbOptionSliderWindow.FirstSize + 1);
        graphics.OnAction(EnbOptionSliderWindow.Ok);
        Turns();
        Assert.Equal((true, 1600), (His().Enabled, His().DisplayWidth));
        Assert.NotEqual(1600, ForAll().DisplayWidth);

        // The card and the scale.
        const int Advanced = EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced, Lines = EnbOptionDisplayWindow.FirstLine, Most = EnbOptionDisplayWindow.Most;
        var page = Page<EnbOptionDisplayWindow>(Advanced);
        void Choose(int list, int line)
        {
            page.OnAction(EnbOptionDisplayWindow.FirstList + list);
            page.OnAction(Lines + list * Most + line);
            Turns();
        }

        Assert.Equal(3, client.Host.Card.Choices().Length);
        Choose(EnbOptionDisplayWindow.Card, 2);
        Assert.Equal(2, client.Surface.OnCard);
        page.OnAction(EnbOptionDisplayWindow.Cancel);
        Turns();
        Assert.Equal(1, client.Surface.OnCard);
        page = Page<EnbOptionDisplayWindow>(Advanced);
        Choose(EnbOptionDisplayWindow.Card, 2);
        Choose(EnbOptionDisplayWindow.Scale, 2);
        Assert.Equal((2L, (double?)1.25, 1.25), (client.Surface.OnCard, client.Surface.UiScale, client.Own.Things!.Desk.Scale));
        // With the original interface nothing is larger by it; with the Modern UI it comes on top.
        void Modern(bool on)
        {
            client.Own.Options.Show(client.Own.Options.Now with { ModernUi = on });
            Turns();
        }

        bool before = client.Own.Options.Now.ModernUi;
        Modern(true);
        Assert.Equal(1.25, client.Own.Things!.Desk.Factor);
        Modern(false);
        Assert.Equal(1, client.Own.Things!.Desk.Factor);
        Modern(before);
        page.OnAction(EnbOptionDisplayWindow.FirstRow); // the better graphics
        page.OnAction(EnbOptionDisplayWindow.Ok);
        Turns();
        client.Until(() => ForAll().GraphicsAdapter == "two", "the card in the file");
        Assert.NotEqual((client.Host.Window.Preferences.EnhancedGraphics ?? EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default).Enabled, EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default.Enabled);

        // The session ends: the window is that of all; he comes again, and it is his.
        Assert.True(session.OwnCommands!.Run("/reconnect"u8));
        client.Until(() => client.Own.Things is null, "the end of the session");
        Assert.True(client.Surface.Size == all && session.OwnDisplay is null);
        client.Until(() => client.Own.Things is not null, "the next one");
        Assert.Equal(1600, client.Surface.Size);
        Assert.NotNull(client.Host.Session!.OwnDisplay);

        // The program ends, and he had moved the window just before: that is his place, not that of all, and the window is not moved any more.
        client.Surface.Events.Enqueue(new SDL.SDL_Event { type = (uint)SDL.SDL_EventType.SDL_EVENT_WINDOW_MOVED }); // as the system tells of the new place
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1);) Turns(1);
        client.Surface.Position = (77, 88);
        client.Host.End();
        Assert.Equal((1600, (77, 88)), (client.Surface.Size, client.Surface.Position));
        Assert.Equal((77, 88, 1600), (His().X, His().Y, His().DisplayWidth));
        Assert.True(ForAll() is { X: not 77, DisplayWidth: not 1600, GraphicsAdapter: "two" });
    });

    /// <summary>Without a font nothing of Next's is written.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFontIsThereAndGoes() => EnbHostLoopTests.Alone(server =>
    {
        var before = EnbModernText.Renderer;
        EnbModernText.Renderer = null;
        try
        {
            using (var client = new Whole(_root, server, choices: s_modern))
            {
                Enters(client);
                Assert.NotNull(EnbModernText.Renderer);
            }

            Assert.Null(EnbModernText.Renderer);
        }
        finally { EnbModernText.Renderer = before; }
    });

    /// <summary>One of his files could not be read: he hears it once, when he is in the game and sees the chat.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeHearsOfAFileThatCouldNotBeRead() => EnbHostLoopTests.Alone(server =>
    {
        while (EnbNext.Installation.EnbWholeFile.TakeWord(out _)) { }
        using var client = new Whole(_root, server, choices: s_modern);
        Enters(client);
        client.Host.Session!.IsLoading = true;
        EnbNext.Installation.EnbWholeFile.TellDamaged(Path.Combine(client.Folder, "made up.json"));
        for (int i = 0; i < 5; i++) client.Host.Turn();
        Assert.DoesNotContain(client.Told, static line => line.Contains("made up.json", StringComparison.Ordinal));
        client.Host.Session!.IsLoading = false;
        for (int i = 0; i < 5; i++) client.Host.Turn();
        Assert.Single(client.Told, static line => line.Contains("made up.json could not be read", StringComparison.Ordinal));
        Assert.DoesNotContain(client.Folder, client.Told.Last(static line => line.Contains("made up.json", StringComparison.Ordinal)));
    });

    /// <summary>The files of the chat: by the account, which only stands there as a number, and the character.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTabsAreInTodaysFile() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern with { ChatKeepHistory = true });
        Enters(client);
        var chat = client.Own.Things!.Modern!.Chat;
        chat.Save();
        string account = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((client.Host.Server + "/madeup").ToUpperInvariant())))[..16];
        Assert.True(File.Exists(Path.Combine(client.Folder, "modern-chat", account + "-14.json")));
        client.Host.Session!.AddChatMessage(0x13, "made up"u8, false);
        // Behind the last turn, so that no turn has written it: on the disk before anything that could stand still.
        string history = Path.Combine(client.Folder, "modern-chat", account + "-14.history.jsonl"), then = "";
        client.Surface.OnHide = () =>
        {
            using var file = new StreamReader(new FileStream(history, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            then = file.ReadToEnd();
        };
        client.Host.ForTheDisk = TimeSpan.FromMinutes(1); // the disk of a PC with much to do
        EnbFileWriteQueue.Post(static () => Thread.Sleep(300)); // which has something else to do first
        client.Host.End();
        Assert.Contains("made up", then);
        Assert.Contains("made up", File.ReadAllText(history)); // nobody has it open any more
    });
}
