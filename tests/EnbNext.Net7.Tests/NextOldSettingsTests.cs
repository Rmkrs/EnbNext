using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbNext.Installation;

namespace EnbNext.Net7.Tests;

/// <summary>What a player has chosen in the earlier client or in an older one holds in the ported client: one set for all characters, retail's options among them, and the older choice of one character for all. The player here is made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextOldSettingsTests : IDisposable
{
    private const uint Session = 555;
    private static readonly uint s_number = BinaryPrimitives.ReverseEndianness(Session);

    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-old-settings-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<string> _log = [];
    private readonly (IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?) _was =
        (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles);

    private string Output => Path.Combine(_root, "output");
    private string Shared(string name) => Path.Combine(_root, "all-characters", name);
    private string Scopes => Path.Combine(_root, "settings-scopes.json");
    private string Old => Path.Combine(_root, "shared-character-settings.json");
    private static string NameOf(uint session) => $"player{BinaryPrimitives.ReverseEndianness(session) % 1000000000}_options.ini";

    public NextOldSettingsTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "release"));
        Directory.CreateDirectory(Path.Combine(_root, "all-characters"));
        Directory.CreateDirectory(Output);
        EnbGameFiles.StartOver();
    }

    public void Dispose()
    {
        EnbClientStart.EndOptions();
        EnbGameFiles.StartOver();
        (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles) = _was;
        Directory.Delete(_root, true);
    }

    private static string Ini(string warp, string gamma, string more = "")
        => $"[BOOL-000]\nOptionName=Camera_Warp\nOptionValue={warp}\n\n[FLOAT-000]\nOptionName=Graphics_Gamma\nOptionValue={gamma}\n\n{more}";

    private static Dictionary<string, string> Values(string path) => EnbRetailIniDocument.Parse(File.ReadAllText(path, Encoding.Latin1)).EnumerateSections()
        .Where(s => s.Value.ContainsKey("OptionName")).ToDictionary(s => s.Value["OptionName"], s => s.Value.GetValueOrDefault("OptionValue", ""));

    private void ForAll(bool game) => File.WriteAllText(Scopes, JsonSerializer.Serialize(new SettingsScopes(GameOptions: game)));

    private EnbHostFiles Files(Action<Action>? post = null)
    {
        var files = new EnbHostFiles(new EnbRetailFileResolver(Path.Combine(_root, "release"), null), Output, null, post ?? (static work => work()), (name, fault) => _log.Add(name + ": " + fault.Message), static _ => { });
        files.Give();
        return files;
    }

    private static EnbOptionsManager Load() => EnbClientStart.TakeOptions(s_number);

    /// <summary>The older choice is taken over; the old file goes, and what the player changes afterwards stays.</summary>
    [Fact]
    public void OneCharacterForAllBecomesOneSetForEachSection()
    {
        const string Server = "play.Server", Login = "Somebody";
        // The earlier client's own paths (SdlApplication.ModernUi.cs, .SharedSettings.cs, .Multibox.cs).
        string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("PLAY.SERVER/SOMEBODY")))[..16];
        (string From, string To, string Text)[] files =
        [
            (Path.Combine(Output, NameOf(3_000_000_123)), "game-options.ini", Ini("no", "20", "; caf\u00e9\n")),
            (Path.Combine(_root, "characters", "0000000000000007-0000000000000009-interface.json"), "navigation.json", "{\"RoutePlanner\":true,\"Newer\":1}"),
            (Path.Combine(_root, "multibox", key + "-3000000123.json"), "multibox.json", "{\"Enabled\":true}"),
            (Path.Combine(_root, "modern-chat", key + "-3000000123.json"), "chat-tabs.json", "{\"Tabs\":[],\"Active\":0}"),
        ];
        foreach (var (from, _, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(from)!);
            File.WriteAllText(from, text, Encoding.Latin1);
        }

        void Write() => File.WriteAllText(Old, JsonSerializer.Serialize(new { Name = "Made Up", Server, Login, Account = 7, Avatar = 9, Session = 3_000_000_123 }));
        Write();
        // One of the files is held: nothing is given up, and the next character tries it again.
        using (File.Open(files[2].From, FileMode.Open, FileAccess.Read, FileShare.None)) NextOldSettings.Take(_root, Output, _log.Add);
        Assert.Single(_log);
        Assert.True(File.Exists(Old) && !File.Exists(Scopes));
        _log.Clear();
        File.WriteAllText(Scopes, "{\"Newer\":5}");
        NextOldSettings.Take(_root, Output, _log.Add);
        Assert.Empty(_log);
        Assert.False(File.Exists(Old));
        foreach (var (from, to, text) in files) Assert.Equal((text, text), (File.ReadAllText(Shared(to), Encoding.Latin1), File.ReadAllText(from, Encoding.Latin1)));
        Assert.Equal(new SettingsScopes(true, true, true, true), SettingsScopes.Read(Scopes));
        Assert.Contains("\"Newer\":5", File.ReadAllText(Scopes));

        // It is done once.
        File.WriteAllText(Shared("multibox.json"), "{}");
        NextOldSettings.Take(_root, Output, _log.Add);
        Assert.Equal("{}", File.ReadAllText(Shared("multibox.json")));

        // Two clients at once: the other one has done it while this one waited, and the player has changed something since.
        Write();
        using (var others = new Mutex(false, "EnbNext-own-" + EnbDisk.Hash(Path.GetFullPath(Old))))
        {
            others.WaitOne();
            var second = new Thread(() => NextOldSettings.Take(_root, Output, _log.Add)) { IsBackground = true };
            second.Start();
            Thread.Sleep(100);
            File.Delete(Old);
            others.ReleaseMutex();
            Assert.True(second.Join(TimeSpan.FromSeconds(30)), "the second client still waits");
        }

        Assert.Equal("{}", File.ReadAllText(Shared("multibox.json")));
        Assert.Empty(_log);

        // The scopes cannot be written now: the old choice stays until they are.
        Write();
        File.WriteAllText(Scopes, "{}");
        using (File.Open(Scopes, FileMode.Open, FileAccess.Read, FileShare.Read)) NextOldSettings.Take(_root, Output, _log.Add);
        Assert.True(File.Exists(Old) && _log.Count == 1);
        _log.Clear();

        // A character without files leaves the shared ones as they are; a file that is none is told and stays.
        File.WriteAllText(Old, "{\"Name\":\"Made Up\",\"Account\":1,\"Avatar\":2,\"Session\":3}");
        NextOldSettings.Take(_root, Output, _log.Add);
        Assert.True(!File.Exists(Old) && File.ReadAllText(Shared("navigation.json")) == files[1].Text);
        File.WriteAllText(Old, "{");
        NextOldSettings.Take(_root, Output, _log.Add);
        Assert.True(File.Exists(Old) && _log.Count == 1);
    }

    /// <summary>Retail's options, one set for all: they are his before anybody asks them, only his picture, sound, channels and page of the log stay; a change goes to and fro, through the folder of the player's files alone.</summary>
    [Fact]
    public void RetailsOptionsForAllCharacters()
    {
        string own = Path.Combine(Output, NameOf(Session));
        File.WriteAllText(own, Ini("yes", "20"));
        File.WriteAllText(Shared("game-options.ini"), Ini("no", "70", "[INT-000]\nOptionName=Inv_Sort_Cargo\nOptionValue=2\n\n"));
        var files = Files();
        using var game = new NextGameOptions(_root, _log.Add);

        // A player who never chose has no file of the scopes: each has his own, and nothing is told.
        File.Delete(Scopes);
        game.Begin(Load(), files.Player);
        Assert.False(game.Step());
        Assert.Equal("yes", Values(own)["Camera_Warp"]);
        Assert.Empty(_log);

        // Each has his own.
        ForAll(false);
        var options = Load();
        Assert.Equal(NameOf(Session), options.FileName);
        game.Begin(options, files.Player);
        Assert.True(options.GetBoolean("Camera_Warp"u8));
        Assert.False(game.Step());
        Assert.Equal("yes", Values(own)["Camera_Warp"]);

        ForAll(true);
        options = Load();
        game.Begin(options, files.Player);
        Assert.Equal((false, 20f, 2), (options.GetBoolean("Camera_Warp"u8), options.GetFloat("Graphics_Gamma"u8), options.GetInteger("Inv_Sort_Cargo"u8)));
        Assert.Equal(("no", "20", "2"), (Values(own)["Camera_Warp"], Values(own)["Graphics_Gamma"], Values(own)["Inv_Sort_Cargo"]));

        // He changes something: it goes to all when it is saved.
        unsafe { options.FindBoolean("Camera_Warp"u8)->Value = 1; }
        options.Save(files, files.Player);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Assert.False(game.Step());
            return Values(Shared("game-options.ini"))["Camera_Warp"] == "yes";
        }, TimeSpan.FromSeconds(30)));

        // Another client changes something: his file has it within a second, and nothing of the other's picture.
        File.WriteAllText(Shared("game-options.ini"), Ini("no", "90"));
        Assert.True(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(30)));
        Assert.Equal(("no", "20.000000", "2"), (Values(own)["Camera_Warp"], Values(own)["Graphics_Gamma"], Values(own)["Inv_Sort_Cargo"]));
        Assert.False(options.GetBoolean("Camera_Warp"u8));

        // The last thing he does: it is saved with the end of the session, and goes to all then.
        File.WriteAllText(own, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(own), @"(OptionName=Inv_Sort_Cargo\s+OptionValue=)2", "${1}1"));
        game.Leave();
        Assert.Equal("1", Values(Shared("game-options.ini"))["Inv_Sort_Cargo"]);
        string gone = File.ReadAllText(own);
        File.WriteAllText(Shared("game-options.ini"), File.ReadAllText(Shared("game-options.ini")).Replace("OptionValue=no", "OptionValue=yes"));
        Assert.False(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(1.5)));
        Assert.Equal(gone, File.ReadAllText(own));
        File.WriteAllText(Shared("game-options.ini"), File.ReadAllText(Shared("game-options.ini")).Replace("OptionValue=yes", "OptionValue=no"));

        // One who has no file yet gets all of it.
        File.Delete(own);
        var another = Load();
        game.Begin(another, files.Player);
        Assert.False(another.GetBoolean("Camera_Warp"u8));
        Assert.Equal("1", Values(own)["Inv_Sort_Cargo"]);
        Assert.Empty(_log);

        // The scopes cannot be read: told once, his own hold.
        File.WriteAllText(Scopes, "{");
        game.Begin(another, files.Player);
        game.Step();
        game.Begin(another, files.Player);
        Assert.Single(_log);
    }

    /// <summary>Somebody holds his file while he comes: it is not "no file yet". Nothing is taken and nothing is shared until it can be read; then he has what is the same for all, and his own picture, sound, channels and page of the log.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public unsafe void HisFileIsHeldWhileHeComes(bool saves, bool same)
    {
        // The same: nothing has to be written, and still the client must read what it could not read before.
        string warp = same ? "yes" : "no", other = same ? "no" : "yes";
        static string All(string warp, string his) => $"[BOOL-000]\nOptionName=Camera_Warp\nOptionValue={warp}\n\n[FLOAT-000]\nOptionName=Graphics_Gamma\nOptionValue={his}\n\n[FLOAT-001]\nOptionName=Sound_Volume_Music\nOptionValue={his}\n\n"
            + $"[INT-000]\nOptionName=Channel_Test\nOptionValue={his}\n\n[INT-001]\nOptionName=Current_Log_Page\nOptionValue={his}\n\n[INT-002]\nOptionName=Inv_Sort_Cargo\nOptionValue=2\n\n";
        string[] stays = ["Graphics_Gamma", "Sound_Volume_Music", "Channel_Test", "Current_Log_Page"];
        string own = Path.Combine(Output, NameOf(Session)), shared = Shared("game-options.ini");
        File.WriteAllText(own, All("yes", "4"));
        File.WriteAllText(shared, same ? File.ReadAllText(own) : All(warp, "7"));
        // Older than the watch calls new: only the failure itself makes it try again.
        foreach (string path in new[] { own, shared }) File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
        ForAll(true);
        File.SetLastWriteTimeUtc(Scopes, DateTime.UtcNow.AddMinutes(-5));
        string all = File.ReadAllText(shared);
        var files = Files();
        files.Player.WindowIsThere();
        using var game = new NextGameOptions(_root, _log.Add);
        EnbOptionsManager options;
        using (File.Open(own, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            options = Load();
            files.Player.BeganWith(options.FileName, writing => options.Save(files, writing));
            game.Begin(options, files.Player);
            Assert.NotEmpty(_log);
            _log.Clear();
            if (saves)
            {
                options.FindInteger("Inv_Sort_Cargo"u8)->Value = 1;
                options.Save(files, files.Player);
            }
            // Longer than two of its looks.
            Assert.False(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(2.5)));
            Assert.Equal(all, File.ReadAllText(shared));
        }

        Assert.Equal("yes", Values(own)["Camera_Warp"]);
        if (saves) Assert.True(files.Player.Finish(TimeSpan.FromSeconds(30)));
        Assert.True(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(30)));
        Assert.True(files.Player.Finish(TimeSpan.FromSeconds(30)));
        var now = Values(own);
        Assert.Equal(warp, now["Camera_Warp"]);
        foreach (string name in stays) Assert.Equal(4f, float.Parse(now[name], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal((same, 4f, 2), (options.GetBoolean("Camera_Warp"u8), options.GetFloat("Graphics_Gamma"u8), options.GetInteger("Inv_Sort_Cargo"u8)));

        // From here on it is as with any other: nothing of his went to all, a change of his does, and what he saves is whole.
        Assert.False(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(1.5)));
        Assert.Equal((warp, "2"), (Values(shared)["Camera_Warp"], Values(shared)["Inv_Sort_Cargo"]));
        options.FindBoolean("Camera_Warp"u8)->Value = same ? (byte)0 : (byte)1;
        options.Save(files, files.Player);
        Assert.True(files.Player.Finish(TimeSpan.FromSeconds(30)));
        Assert.True(SpinWait.SpinUntil(() => !game.Step() && Values(shared)["Camera_Warp"] == other, TimeSpan.FromSeconds(30)));
        foreach (string name in stays) Assert.Equal(4f, float.Parse(Values(own)[name], System.Globalization.CultureInfo.InvariantCulture));
        if (!same) return;

        // Held only while the client reads it, and free again when this looks.
        Assert.Equal(File.ReadAllText(own), File.ReadAllText(shared));
        game.Leave();
        EnbClientStart.EndOptions();
        EnbGameFiles.StartOver();
        files = Files();
        files.Player.WindowIsThere();
        using (File.Open(own, FileMode.Open, FileAccess.Read, FileShare.None)) options = Load();
        Assert.NotEqual(4f, options.GetFloat("Graphics_Gamma"u8));
        game.Begin(options, files.Player);
        Assert.Equal(4f, options.GetFloat("Graphics_Gamma"u8));
    }

    /// <summary>What another client changes in the same second in which this one writes his file is not lost, and neither is what he changed here: each option goes by who changed it, not by which file was written last. A save alone, which writes all options out, changes none.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public unsafe void TwoClientsChangeOptionsAtOnce(bool changes, bool unsaved)
    {
        string own = Path.Combine(Output, NameOf(Session)), shared = Shared("game-options.ini");
        File.WriteAllText(own, Ini("no", "20"));
        File.WriteAllText(shared, Ini("no", "70", "[INT-000]\nOptionName=Inv_Sort_Cargo\nOptionValue=2\n\n[FLOAT-001]\nOptionName=Camera_Test\nOptionValue=20\n\n"));
        ForAll(true);
        var files = Files();
        using var game = new NextGameOptions(_root, _log.Add);
        var options = Load();
        game.Begin(options, files.Player);
        Assert.False(game.Step());
        if (changes) options.FindInteger("Inv_Sort_Cargo"u8)->Value = 1;
        if (!unsaved) options.Save(files, files.Player);
        else
        {
            // Nobody else has changed anything, though the file is another one: he has not saved it, so it is not written.
            string his = File.ReadAllText(own);
            File.WriteAllText(shared, File.ReadAllText(shared));
            Assert.False(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(1.5)));
            Assert.Equal(his, File.ReadAllText(own));
        }

        string theirs = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(shared), @"(OptionName=Camera_Warp\s+OptionValue=)no", "${1}yes");
        Assert.NotEqual(theirs, File.ReadAllText(shared));
        File.WriteAllText(shared, theirs);
        Assert.True(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(30)));
        int cargo = changes ? 1 : 2;
        Assert.Equal((true, cargo, 20f), (options.GetBoolean("Camera_Warp"u8), options.GetInteger("Inv_Sort_Cargo"u8), options.GetFloat("Graphics_Gamma"u8)));
        foreach (string path in new[] { own, shared }) Assert.Equal(("yes", cargo.ToString()), (Values(path)["Camera_Warp"], Values(path)["Inv_Sort_Cargo"]));
        string[] texts = [File.ReadAllText(own), File.ReadAllText(shared)];
        Assert.False(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(1.5)));
        Assert.Equal((texts[0], texts[1]), (File.ReadAllText(own), File.ReadAllText(shared))); // and it is over
        Assert.Empty(_log);
    }

    /// <summary>The same for a section of Next's own: the other client's switch and this one's both hold.</summary>
    [Fact]
    public void TwoClientsChangeASectionAtOnce()
    {
        File.WriteAllText(Scopes, JsonSerializer.Serialize(new SettingsScopes(Multibox: true)));
        string shared = Shared("multibox.json");
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbMultiboxOptions(Enabled: true, EncounterPauseSeconds: 10)));
        using var box = new NextMultiboxFile(_root, _log.Add);
        box.Begin("Somewhere", "madeup", 555);
        Assert.False(box.Step());
        box.Keep(box.Now with { FollowLeaderFire = true });
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbMultiboxOptions(Enabled: true, EncounterPauseSeconds: 25)));
        Assert.True(SpinWait.SpinUntil(box.Step, TimeSpan.FromSeconds(30)));
        Assert.Equal(new EnbMultiboxOptions(Enabled: true, EncounterPauseSeconds: 25, FollowLeaderFire: true), box.Now);
        Assert.Equal(box.Now, JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(shared)));

        // The other one's file is damaged: his is put in its place, as before.
        box.Keep(box.Now with { FollowLeaderTarget = true });
        File.WriteAllText(shared, "{");
        Assert.True(SpinWait.SpinUntil(() => !box.Step() && File.ReadAllText(shared).Length > 1, TimeSpan.FromSeconds(30)));
        Assert.Equal(box.Now, JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(shared)));
        Assert.True(box.Now.FollowLeaderTarget);
        Assert.Empty(_log);
    }

    /// <summary>The other client is between reading and writing the file for all when this one wants to write it: it waits, and what both changed holds.</summary>
    [Fact]
    public void TheOtherClientIsInTheMiddle()
    {
        File.WriteAllText(Scopes, JsonSerializer.Serialize(new SettingsScopes(Multibox: true)));
        string shared = Shared("multibox.json");
        File.WriteAllText(shared, JsonSerializer.Serialize(new EnbMultiboxOptions(Enabled: true, EncounterPauseSeconds: 10)));
        using var box = new NextMultiboxFile(_root, _log.Add);
        box.Begin("Somewhere", "madeup", 557);
        Assert.False(box.Step());
        using var reads = new ManualResetEventSlim();
        var other = new Thread(() =>
        {
            using var one = EnbNext.Installation.EnbWholeFile.Alone(shared);
            var its = JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(shared))!;
            reads.Set();
            Thread.Sleep(400);
            File.WriteAllText(shared, JsonSerializer.Serialize(its with { EncounterPauseSeconds = 25 }));
        });
        other.Start();
        Assert.True(reads.Wait(TimeSpan.FromSeconds(30)));
        box.Keep(box.Now with { FollowLeaderFire = true });
        box.Step();
        other.Join();
        var both = new EnbMultiboxOptions(Enabled: true, EncounterPauseSeconds: 25, FollowLeaderFire: true);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            box.Step();
            return box.Now == both;
        }, TimeSpan.FromSeconds(10)), box.Now.ToString());
        Assert.Equal(both, JsonSerializer.Deserialize<EnbMultiboxOptions>(File.ReadAllText(shared)));
        Assert.Empty(_log);
    }

    /// <summary>A character without a file of his own, and no file for all: both clients choose something in the first second.</summary>
    [Fact]
    public void TwoClientsBeginASectionAtOnce()
    {
        File.WriteAllText(Scopes, JsonSerializer.Serialize(new SettingsScopes(Multibox: true)));
        string shared = Shared("multibox.json");
        using var box = new NextMultiboxFile(_root, _log.Add);
        box.Begin("Somewhere", "madeup", 556);
        Assert.False(box.Step());
        box.Keep(box.Now with { FollowLeaderFire = true });
        File.WriteAllText(shared, "{\"EncounterPauseSeconds\":25,\"OfANewerOne\":1}");
        Assert.True(SpinWait.SpinUntil(() =>
        {
            box.Step();
            return box.Now.FollowLeaderFire && File.ReadAllText(shared).Contains("FollowLeaderFire\":true", StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(30)));
        Assert.Contains("OfANewerOne", File.ReadAllText(shared));
        Assert.Empty(_log);
    }

    /// <summary>Which options count as changed: another value, not another way to write it.</summary>
    [Theory]
    [InlineData("BOOL", "yes", "1", false)]
    [InlineData("BOOL", "no", "yes", true)]
    [InlineData("FLOAT", "20", "20.000000", false)]
    [InlineData("FLOAT", "0.33333334", "0.333333", false)]
    [InlineData("FLOAT", "20", "20.5", true)]
    [InlineData("VECTOR3", "1,2,3", "1.000000,2.000000,3.000000", false)]
    [InlineData("VECTOR3", "1,2,3", "1.000000,2.500000,3.000000", true)]
    [InlineData("VECTOR3", "1,2", "1,2,3", true)]
    [InlineData("INT", "2", "3", true)]
    [InlineData("STRING", "a", "A", true)]
    [InlineData("STRING", "1", "1.0", true)]
    public void AnotherValueIsAChange(string kind, string before, string after, bool isOne)
    {
        string Of(string value, string name = "Camera_Test") => $"[{kind}-000]\nOptionName={name}\nOptionValue={value}\n";
        const string Theirs = "theirs";
        string now = Of(Theirs), all = EnbRetailCinematicOptionsWriter.JoinOptions(Of(before), Of(after), now);
        Assert.Equal(isOne ? Of(after) : now, all);
        Assert.Equal(now, EnbRetailCinematicOptionsWriter.JoinOptions("", Of(after), now)); // written out, not chosen
        Assert.Contains("OptionValue=" + after, EnbRetailCinematicOptionsWriter.JoinOptions("", Of(after, "Camera_New"), now)); // the other one does not have it
        Assert.Equal(now, EnbRetailCinematicOptionsWriter.JoinOptions(Of(before, "Graphics_Test"), Of(after, "Graphics_Test"), now)); // each one's own
    }

    /// <summary>The folder of the player's files: held is not none, for one who asks so; once it could be read it is as any other, and what was read stands when somebody holds it again.</summary>
    [Fact]
    public void HeldIsNotNone()
    {
        const string Name = "held.ini";
        string path = Path.Combine(Output, Name);
        var player = Files().Player;
        player.WindowIsThere();
        Assert.Null(player.OwnOrHeld(Name, out bool late));
        File.WriteAllText(path, "[A]\nB=1\n");
        for (int i = 0; i < 2; i++)
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Throws<IOException>(() => player.OwnOrHeld(Name, out _));
        Assert.Equal(File.ReadAllBytes(path), player.OwnOrHeld(Name, out late));
        Assert.True(late);
        byte[] had = File.ReadAllBytes(path);
        File.WriteAllText(path, "[A]\nB=22\n");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Equal(had, player.OwnOrHeld(Name, out late));
        Assert.False(late);
        Assert.Equal(File.ReadAllBytes(path), player.OwnOrHeld(Name, out late));
        Assert.False(late);
    }

    /// <summary>His file is retail's and goes through the folder of the player's files: what the disk does not have yet counts already, and what comes from another client waits there too.</summary>
    [Fact]
    public unsafe void HisFileGoesThroughThePlayersFolder()
    {
        string own = Path.Combine(Output, NameOf(Session)), before = Ini("yes", "20");
        File.WriteAllText(own, before);
        File.WriteAllText(Shared("game-options.ini"), before);
        ForAll(true);
        var waits = new List<Action>();
        var files = Files(waits.Add);
        using var game = new NextGameOptions(_root, _log.Add);
        var options = Load();
        game.Begin(options, files.Player);
        options.FindInteger("Inv_Sort_Cargo"u8)->Value = 2;
        options.Save(files, files.Player);
        Assert.False(game.Step());
        Assert.Equal("2", Values(Shared("game-options.ini"))["Inv_Sort_Cargo"]);
        File.WriteAllText(Shared("game-options.ini"), Ini("no", "20"));
        Assert.True(SpinWait.SpinUntil(game.Step, TimeSpan.FromSeconds(30)));
        Assert.False(options.GetBoolean("Camera_Warp"u8));
        Assert.Equal(before, File.ReadAllText(own));
        foreach (var work in waits.ToArray()) work();
        Assert.Equal(("no", "2"), (Values(own)["Camera_Warp"], Values(own)["Inv_Sort_Cargo"]));
        Assert.Empty(_log);
    }
}
