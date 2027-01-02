using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Client.Models;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Next's files, with texts as the earlier client wrote them: the client reads them, changes one thing, and everything else in them stays, what a newer client has put there too. The player is made up. Held elsewhere, beside the earlier client's own code: the keys
/// (NextKeysTests.TheyAreSavedAsToday), the markers (NextWaypointTests.TheMarkersAreInTodaysFile), the size of a character's window (NextDisplayScopeTests), the accounts with their secrets at the login and login-selection.json (EnbHostLoginTests).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextSharedFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-shared-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<string> _log = [];

    public void Dispose() => Directory.Delete(_root, true);

    // Where two of them are not the same.
    private static List<string> Differ(JsonNode? before, JsonNode? after, string at = "")
    {
        if (JsonNode.DeepEquals(before, after)) return [];
        if (before is JsonObject a && after is JsonObject b) return [.. a.Select(static p => p.Key).Union(b.Select(static p => p.Key)).SelectMany(key => Differ(a[key], b[key], at + "/" + key))];
        if (before is JsonArray c && after is JsonArray d && c.Count == d.Count) return [.. Enumerable.Range(0, c.Count).SelectMany(i => Differ(c[i], d[i], at + "/" + i))];
        return [at];
    }

    private string Put(string name, string text)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static void Only(string path, string before, params string[] changed) => Assert.Equal(changed, Differ(JsonNode.Parse(before), JsonNode.Parse(File.ReadAllText(path))));

    private const string Startup = """
        {"X":200,"Y":150,"Width":1180,"Height":760,"Maximized":false,"DisplayWidth":1600,"DisplayHeight":900,"FullScreen":false,"UiScale":1.25,"TextureOverrides":true,"TexturePack":"Better","GraphicsAdapter":"10DE-2704",
        "MusicCombat":false,"MusicRaces":3,"PlayStartupIntro":false,"BackgroundFpsCap":true,"BackgroundGameplayFps":30,"ModernLocalOpen":true,"ModernLocalColumns":3,"ModernInventoryX":0.25,"ModernInventoryY":0.5,
        "QualityOfLife":{"ModernUi":true,"LootAll":true,"MapMarkers":true,"MissionTracker":true,"WaypointArrowSize":150},"DiscordPresence":{"Enabled":true,"IncludeCharacterName":true},"OfANewerOne":{"This":[1,2]}}
        """;
    private const string Own = """{"RoutePlanner":true,"AutoPilot":true,"LayoutProfile":"6f9619ff-8b86-d011-b42d-00c04fc964ff","OfANewerOne":1}""";
    private const string Markers = """
        {"Notes":[{"Id":"6f9619ff-8b86-d011-b42d-00c04fc964aa","Sector":11,"SectorName":"Luna","Position":{"X":1.5,"Y":2,"Z":3},"Name":"One","Note":"where the ore is"},
        {"Id":"6f9619ff-8b86-d011-b42d-00c04fc964bb","Sector":12,"SectorName":"Mars","Position":{"X":4,"Y":5,"Z":6},"Name":"Two","Note":""}],"Active":{"Sector":11,"SectorName":"Luna","Position":{"X":1.5,"Y":2,"Z":3},"Label":"One","NoteId":"6f9619ff-8b86-d011-b42d-00c04fc964aa"}}
        """;
    private const string Tracked = """{"555":[500,501],"556":[7]}""";
    private const string Multibox = """
        {"Enabled":true,"CombinePresence":true,"InviteAfterLaunch":true,"FollowLeaderTarget":true,"FollowLeaderFire":false,"ShortcutButtons":6,"ShowDamageMeter":true,"EncounterPauseSeconds":25,"EnableDamageMeter":true,"AutoFormation":2,"StationFollowDistance":5,"OfANewerOne":true}
        """;
    private const string Keys = """{"Next Local":["@^L",""],"Next Music":["","F9"]}""";
    private const string Accounts = """
        [{"Id":"6f9619ff-8b86-d011-b42d-00c04fc96411","Server":"Somewhere","Login":"madeup","Characters":[{"Slot":0,"Name":"Aaa Bbb","Race":"Terran","Profession":"Trader","Level":42},{"Slot":3,"Name":"Ccc","Race":null,"Profession":null,"Level":null}]}]
        """;
    private const string Groups = """
        [{"Id":"6f9619ff-8b86-d011-b42d-00c04fc96422","Name":"All of them","Server":"Somewhere","Members":[{"Id":"6f9619ff-8b86-d011-b42d-00c04fc96433","AccountId":"6f9619ff-8b86-d011-b42d-00c04fc96411","Character":"Aaa Bbb"},
        {"Id":"6f9619ff-8b86-d011-b42d-00c04fc96444","AccountId":"6f9619ff-8b86-d011-b42d-00c04fc96455","Character":"Ddd"}]}]
        """;

    /// <summary>Of the three that are joined each can be damaged, and nothing throws: the one that is whole counts.</summary>
    [Theory]
    [InlineData("{\"A\":1,\"B\":1}", "{\"A\":2,\"B\":1}", "{\"A\":1,\"B\":3}", "{\"A\":2,\"B\":3}")]
    [InlineData("{\"A\":", "{\"A\":2,\"B\":1}", "{\"A\":1,\"C\":3}", "{\"A\":2,\"C\":3,\"B\":1}")]
    [InlineData("", "{\"A\":2}", "{\"C\":3}", "{\"C\":3,\"A\":2}")]
    [InlineData("{\"A\":1}", "{\"A\":", "{\"A\":3}", "{\"A\":3}")]
    [InlineData("{\"A\":1}", "{\"A\":2}", "\0\0", "{\"A\":2}")]
    [InlineData("[]", "{\"A\":2}", "{\"A\":3}", "{\"A\":2}")]
    public void ADamagedOneIsJoinedToo(string from, string mine, string now, string all)
    {
        var join = typeof(NextSection<EnbMultiboxOptions>).GetMethod("Join", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.CreateDelegate<Func<string, string, string, string>>();
        Assert.Equal(all, join(from, mine, now));
    }

    /// <summary>The names in the texts are those that are written; so none of them is only read here.</summary>
    [Fact]
    public void TheTextsAreTodays()
    {
        static void Names<T>(string text, T value, params string[] notItsOwn) where T : class
        {
            var its = JsonSerializer.SerializeToNode(value)!.AsObject().Select(static p => p.Key).ToHashSet();
            foreach (var (name, _) in JsonNode.Parse(text)!.AsObject()) Assert.True(its.Contains(name) || name == "OfANewerOne" || notItsOwn.Contains(name), typeof(T).Name + "." + name);
        }

        var startup = JsonSerializer.Deserialize<EnbStartupPreferences>(Startup)!;
        Names(Startup, startup);
        Names(JsonNode.Parse(Startup)!["QualityOfLife"]!.ToJsonString(), startup.QualityOfLife!);
        Names(JsonNode.Parse(Startup)!["DiscordPresence"]!.ToJsonString(), startup.DiscordPresence!);
        Names(Multibox, new EnbMultiboxOptions());
        Names(JsonNode.Parse(Accounts)![0]!.ToJsonString(), JsonSerializer.Deserialize<SavedGameAccount[]>(Accounts)![0]);
        Names(JsonNode.Parse(Groups)![0]!.ToJsonString(), JsonSerializer.Deserialize<SavedLoginGroup[]>(Groups)![0]);
        var own = EnbCharacterInterfaceSettings.Load(7, 9, _root);
        own.Save(true, true, Guid.NewGuid());
        Assert.Equal(["AutoPilot", "LayoutProfile", "RoutePlanner"], JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_root))))!.AsObject().Select(static p => p.Key).Order(StringComparer.Ordinal));
    }

    /// <summary>What Next's own files say, the ported client takes; of what it changes nothing else is touched.</summary>
    [Fact]
    public void EachIsReadAndOnlyWhatChangesIsAnother()
    {
        // startup.json
        string path = Put("startup.json", Startup);
        var startup = new EnbStartupPreferencesFile(path, _log.Add);
        var p = startup.Read();
        Assert.Equal((200, 1600, 1.25, "Better", "10DE-2704", 3, false, 30), (p.X, p.DisplayWidth, p.UiScale, p.TexturePack, p.GraphicsAdapter, p.MusicRaces, p.PlayStartupIntro, p.BackgroundGameplayFps));
        Assert.True(p.QualityOfLife is { ModernUi: true, LootAll: true, MissionTracker: true, WaypointArrowSize: 150 } && p.DiscordPresence is { Enabled: true, IncludeCharacterName: true });
        Assert.True(startup.Write(p with { MusicRaces = 5, QualityOfLife = p.QualityOfLife with { LootAll = false } }));
        Only(path, Startup, "/MusicRaces", "/QualityOfLife/LootAll");

        // the character's
        path = Put(Path.Combine("characters", Path.GetFileName(EnbCharacterInterfaceSettings.PathFor(7, 9, _root))), Own);
        using (var character = new NextCharacterFile(_root, _log.Add))
        {
            character.Begin(7, 9);
            Assert.Equal((true, true, Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff")), (character.Now.RoutePlanner, character.Now.AutoPilot, character.Now.LayoutProfile));
            character.Keep(true, false);
        }

        Only(path, Own, "/AutoPilot");
        var today = EnbCharacterInterfaceSettings.Load(7, 9, Path.Combine(_root, "characters"));
        Assert.Equal((true, false, Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff")), (today.RoutePlanner, today.AutoPilot, today.LayoutProfile));

        // his markers
        path = Put("map-markers.json", Markers);
        var markers = new NextMarkerFile(_root, _log.Add).Book;
        Assert.Equal(("One", 1.5f, "One", "Two"), (markers.Active!.Label, markers.Notes[0].Position.X, markers.Notes[0].Name, markers.Notes[1].Name));
        markers.Update(markers.Notes[1] with { Note = "a gate" });
        Only(path, Markers, "/Notes/1/Note");

        // the missions he follows
        path = Put("mission-tracker.json", Tracked);
        var tracked = new NextTrackerFile(_root, _log.Add).Book;
        Assert.Equal([500, 501], tracked.Of(555)!);
        tracked.Of(555)!.Remove(500);
        tracked.Changed!();
        Assert.Equal("""{"555":[501],"556":[7]}""", JsonNode.Parse(File.ReadAllText(path))!.ToJsonString());

        // multibox
        path = Put(Path.GetRelativePath(_root, NextMultiboxFile.PathFor(_root, "Somewhere", "madeup", 555)), Multibox);
        using (var box = new NextMultiboxFile(_root, _log.Add))
        {
            box.Begin("Somewhere", "madeup", 555);
            Assert.Equal(JsonSerializer.Deserialize<EnbMultiboxOptions>(Multibox), box.Now);
            box.Keep(box.Now with { FollowLeaderFire = true });
        }

        Only(path, Multibox, "/FollowLeaderFire");

        // his keys
        path = Put(Path.Combine("next-keys", "555.json"), Keys); // EnbNextKeyBindings.SavedPath
        var keys = new NextKeyFile(_root, static () => true, _log.Add);
        var his = keys.Load("555")!;
        Assert.Equal(("@^L", "F9"), (his["Next Local"][0], his["Next Music"][1]));
        his = new(his) { ["Next Local"] = ["B", ""] };
        keys.Save("555", his);
        Only(path, Keys, "/Next Local/0");

        // accounts and groups
        path = Put("accounts.json", Accounts);
        var accounts = new SavedAccountStore(path);
        accounts.Load();
        Assert.Equal(("madeup", "Ccc", 42ul), (accounts.Accounts[0].Login, accounts.Accounts[0].Characters[1].Name, accounts.Accounts[0].Characters[0].Level));
        accounts.Save(accounts.Accounts);
        Only(path, Accounts);
        path = Put("groups.json", Groups);
        var groups = new SavedGroupStore(path);
        groups.Load();
        Assert.Equal("Ddd", groups.Find("somewhere", "all of them")!.Members[1].Character);
        groups.Save(groups.Groups[0]);
        Only(path, Groups);
        Assert.Equal(new SettingsScopes(true, false, true, false), SettingsScopes.Read(Put("settings-scopes.json", """{"GameOptions":true,"Navigation":false,"Multibox":true,"ChatTabs":false}""")));
        Assert.Empty(_log);
    }

    /// <summary>The tabs of the chat with their windows, and what was said, in the whole client: it shows them, and a session in which nothing of them is changed leaves the file of the tabs as it was, and only adds to the other one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChatIsWhereItWas() => EnbHostLoopTests.Alone(server =>
    {
        const string Tabs = """
            {"Tabs":[{"Name":"One","Kinds":["Say","Group"],"Channels":["Market"],"AllChannels":false,"Window":0},{"Name":"Two","Kinds":["Combat"],"Channels":[],"AllChannels":true,"Window":1}],"Active":0,"DialogX":0.5,"DialogY":0.25,
            "Windows":[{"Active":0,"X":0.1,"Y":0.2,"Width":500,"Height":240},{"Active":0,"X":0.5,"Y":0.6,"Width":420,"Height":200}]}
            """;
        const string Said = """{"T":"2026-12-01T12:00:00Z","S":"2026-12-01T11:00:00Z","Y":1,"X":"something that was said","P":"Aaa","C":null}""";
        string tabs = "", history = "";
        using var client = new Whole(_root, server, choices: new(ModernUi: true, ChatKeepHistory: true), before: client =>
        {
            tabs = NextMultiboxFile.PathFor(client.Folder, client.Host.Server, "madeup", 14, "modern-chat");
            history = Path.ChangeExtension(tabs, ".history.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(tabs)!);
            File.WriteAllText(tabs, Tabs);
            File.WriteAllText(history, Said + "\n");
        });
        client.Login();
        var session = client.Enter();
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        var chat = client.Own.Things!.Modern!.Chat;
        Assert.Equal(["One", "Two"], chat.Tabs.Select(static t => t.Name));
        Assert.Equal((2, 420d), (chat.Windows.Count, chat.Windows[1].Size!.Value.X));
        bool There()
        {
            for (long i = client.Own.Lines.First; i < client.Own.Lines.End; i++) if (client.Own.Lines[i].Text.ToString() == "something that was said") return true;
            return false;
        }

        client.Until(There, "what was said before"); // it is read beside the game
        session.AddChatMessage(0x13, "made up"u8, false);
        client.Host.End();
        Only(tabs, Tabs);
        string after = File.ReadAllText(history);
        Assert.StartsWith(Said + "\n", after);
        Assert.Contains("made up", after);
    });

    /// <summary>"Keep chat history between sessions" is taken with OK: until then, and with Cancel, the kept lines stay as they are, whichever way it was clicked.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheKeptChatGoesOnlyWithOk(bool keeps) => EnbHostLoopTests.Alone(server =>
    {
        const string Said = """{"T":"2026-12-01T12:00:00Z","S":"2026-12-01T11:00:00Z","Y":1,"X":"something that was said","P":"Aaa","C":null}""";
        string history = "";
        using var client = new Whole(_root, server, choices: new(ModernUi: true, ChatKeepHistory: keeps), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, before: client =>
        {
            history = Path.ChangeExtension(NextMultiboxFile.PathFor(client.Folder, client.Host.Server, "madeup", 14, "modern-chat"), ".history.jsonl");
            if (!keeps) return;
            Directory.CreateDirectory(Path.GetDirectoryName(history)!);
            File.WriteAllText(history, Said + "\n");
        });
        var session = NextTypingTests.Enters(client, false);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        var pages = client.Own.Things!.OptionPages;
        void Turns(string line)
        {
            session.AddChatMessage(0x13, Encoding.ASCII.GetBytes(line), false);
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromMinutes(1)));
        }

        void Click()
        {
            ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
            client.Until(() => pages.IsOpen, "the options");
            pages.Select("modern");
            pages.Toggle("modern/chathistory");
        }

        Turns("before");
        Assert.Equal(keeps, File.Exists(history));
        Click();
        Turns("while it is clicked");
        Assert.Equal(!keeps, client.Own.Options.Now.ChatKeepHistory);
        Assert.Equal(keeps, File.Exists(history));
        pages.Cancel();
        Turns("behind Cancel");
        Assert.Equal(keeps, File.Exists(history));
        if (keeps)
        {
            using var file = new StreamReader(new FileStream(history, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            string there = file.ReadToEnd();
            Assert.StartsWith(Said + "\n", there);
            Assert.Contains("while it is clicked", there);
        }

        Click();
        pages.Ok();
        Turns("behind OK");
        Assert.Equal(!keeps, File.Exists(history));
        client.Host.End();
        Assert.Equal(!keeps, File.Exists(history));
    });

    private static readonly (string Kind, string Name, string Value)[] s_public =
    [
        ("FLOAT-000", "Sound_Music", "11"), ("FLOAT-001", "Sound_SFX", "21"), ("FLOAT-002", "Sound_Dialog", "42"), ("BOOL-000", "Doppler_Enabled", "no"), ("FLOAT-003", "Interface_Tooltip_Delay", "17"),
        ("INT-000", "Inv_Sort_Vault", "2"), ("BOOL-001", "Inv_Sort_Cargo_Reverse", "yes"), ("STRING-000", "Inv_Filter_Vault", "ore"), ("BOOL-002", "Camera_Warp", "no"), ("BOOL-003", "Camera_Gate", "yes"), ("BOOL-004", "Bridge_Mode", "yes"),
        ("BOOL-005", "Starbase_Third_Person_Mode", "yes"), ("BOOL-006", "RestrictedStatus", "yes"), ("BOOL-007", "Galaxymap_Show_All", "yes"), ("BOOL-008", "Trade_Sort_By_Name", "yes"),
    ];

    private static Dictionary<string, string> Values(string path) => EnbRetailIniDocument.Parse(File.ReadAllText(path, Encoding.Latin1)).EnumerateSections()
        .Where(static s => s.Value.ContainsKey("OptionName")).ToDictionary(static s => s.Value["OptionName"], static s => s.Value.GetValueOrDefault("OptionValue", ""));

    /// <summary>Retail's options of a character (player%d_options.ini): what is put into them has names that client.exe has too, and nothing of Next's own; and what one of the two clients writes the other reads, with everything else as it was.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void RetailsOptionsAreRetails()
    {
        const uint Player = 123;
        string output = Path.Combine(_root, "output"), own = Path.Combine(output, "player" + System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Player) % 1000000000 + "_options.ini");
        var was = (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles);
        Directory.CreateDirectory(Path.Combine(_root, "release"));
        EnbGameFiles.StartOver();
        try
        {
            // As older versions write them.
            Directory.CreateDirectory(output);
            File.WriteAllText(own, string.Concat(s_public.Select(static o => $"\n[{o.Kind}]\nOptionName={o.Name}\nOptionValue={o.Value}\n")));
            var before = Values(own);
            Assert.True(before.Count >= 12, string.Join(' ', before.Keys));

            // The ported client's.
            var files = new EnbHostFiles(new EnbRetailFileResolver(Path.Combine(_root, "release"), null), output, null, static work => work(), (name, fault) => _log.Add(name + ": " + fault.Message), static _ => { });
            files.Give();
            var options = EnbClientStart.TakeOptions(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Player));
            Assert.Equal((42f, 17f, false), (options.GetFloat("Sound_Dialog"u8), options.GetFloat("Interface_Tooltip_Delay"u8), options.GetBoolean("Camera_Warp"u8)));
            options.FindFloat("Sound_Music"u8)->Value = 33;
            options.Save(files, files.Player);
            var after = Values(own);
            Assert.Empty(before.Keys.Except(after.Keys)); // nothing got lost, and client.exe knows them all: it writes only those it has
            Assert.DoesNotContain(after.Keys, static name => name.StartsWith("Next", StringComparison.OrdinalIgnoreCase));
            var fresh = EnbOptionsManagerNames();
            Assert.Empty(before.Keys.Except(fresh));
            Assert.Equal(["Sound_Music"], before.Where(p => !Same(p.Value, after[p.Key])).Select(static p => p.Key));
            // And back: under the names it reads.
            Assert.Equal((33.0, 21.0, 42.0), (Number("Sound_Music"), Number("Sound_SFX"), Number("Sound_Dialog")));
            double Number(string name) => double.Parse(after[name], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Empty(_log);

            // Every name the client has by itself, for a player without a file.
            HashSet<string> EnbOptionsManagerNames()
            {
                var nobody = EnbClientStart.TakeOptions(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Player + 1));
                nobody.Save(files, files.Player);
                return [.. Values(Path.Combine(output, nobody.FileName)).Keys];
            }
        }
        finally
        {
            EnbClientStart.EndOptions();
            EnbGameFiles.StartOver();
            (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles) = was;
        }

        static bool Same(string a, string b) => a == b || double.TryParse(a, System.Globalization.CultureInfo.InvariantCulture, out double x) && double.TryParse(b, System.Globalization.CultureInfo.InvariantCulture, out double y) && Math.Abs(x - y) < 1e-4;
    }
}
