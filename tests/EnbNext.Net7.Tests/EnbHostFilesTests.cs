using System.Reflection;
using System.Text;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.Installation;

namespace EnbNext.Net7.Tests;

/// <summary>The files of the player in data/client/output, shared with retail, and the game's own files, which are only read. The installation here is a folder of the test's own, made like the game's; the game's defaults lie in data/client/ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-files-" + Guid.NewGuid().ToString("N"));
    private readonly (IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?, IEnbFileFactory?) _was =
        (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles);

    private string Game => Path.Combine(_root, "Game");
    private string Output => Path.Combine(Game, "data", "client", "output");
    private string Mine => Output;
    private string Defaults_ => Path.Combine(Game, "data", "client", "ini");
    private string Nexts => Path.Combine(_root, "Next");

    public EnbHostFilesTests()
    {
        Directory.CreateDirectory(Path.Combine(Game, "release"));
        Directory.CreateDirectory(Path.Combine(Game, "data", "client", "ini"));
        EnbGameFiles.StartOver();
    }

    public void Dispose()
    {
        EnbGameFiles.StartOver();
        (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbCameraModes.PlayerFiles) = _was;
        Directory.Delete(_root, true);
    }

    private EnbRetailFileResolver Installed() => new(Path.Combine(Game, "release"), null);
    private EnbHostFiles Files(Action<Action>? post = null, Action<string, Exception>? failed = null, Action<Action>? later = null) => new(Installed(), Mine, Nexts, post ?? (static write => write()), failed, later ?? (static _ => { }));
    private void Install(string name, string text) => File.WriteAllText(Path.Combine(Defaults_, name), text.Replace("\n", "\r\n"), Encoding.Latin1);
    private string Own(string name) => Path.Combine(Mine, name);

    private static string Text(string path)
    {
        string text = File.ReadAllText(path, Encoding.Latin1);
        Assert.Equal(text.Count(c => c == '\n'), text.Split("\r\n").Length - 1); // as retail writes them
        return text.Replace("\r\n", "\n");
    }

    private static string Value(IEnbFileFactory files, string name, string section, string key)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, name);
        Span<byte> text = stackalloc byte[0x100];
        ini.GetString(Encoding.Latin1.GetBytes(section + "\0"), Encoding.Latin1.GetBytes(key + "\0"), "none\0"u8, text);
        return Encoding.Latin1.GetString(text[..EnbIniClass.StrLen(text)]);
    }

    // As every save of the port: the file read, a value changed, all of it written.
    private static void Put(EnbHostFiles files, string name, string section, string key, string value)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, name);
        ini.PutString(Encoding.Latin1.GetBytes(section + "\0"), Encoding.Latin1.GetBytes(key + "\0"), Encoding.Latin1.GetBytes(value + "\0"));
        ini.Save(files.Player, name);
    }

    private Dictionary<string, (long, DateTime, string)> Snapshot() => Directory.GetFileSystemEntries(Game, "*", SearchOption.AllDirectories)
        .ToDictionary(p => p, p => File.Exists(p) ? (new FileInfo(p).Length, File.GetLastWriteTimeUtc(p), Convert.ToHexString(File.ReadAllBytes(p))) : (0L, default, ""));

    [Fact]
    public void TheFirstWriteTakesOverTheWholeFileOfTheInstallation()
    {
        Install("keymap.ini", "; made by hand\n[Default]\nUser=Mine\n\n[Mine]\n1_FORWARD=W   ; the usual one\n1_NOBODY_KNOWS=Q\nEmpty=\n\n[Another client's]\nx=1\n\n[Nothing in it]\n\n");
        var files = Files();
        Assert.Equal("W", Value(files, "keymap.ini", "Mine", "1_FORWARD"));
        Assert.False(Directory.Exists(Mine));                // reading makes nothing
        Put(files, "keymap.ini", "Mine", "1_FORWARD", "Z");
        Assert.Equal("; made by hand\n[Default]\nUser=Mine\n\n[Mine]\n1_FORWARD=Z\n1_NOBODY_KNOWS=Q\nEmpty=\n\n[Another client's]\nx=1\n\n[Nothing in it]\n\n", Text(Own("keymap.ini")));
        Assert.Equal("Z", Value(files, "keymap.ini", "Mine", "1_FORWARD"));
        // The next one the same, and the default is not asked again.
        Install("keymap.ini", "[Mine]\n1_FORWARD=P\n");
        Put(files, "keymap.ini", "Mine", "1_BACK", "S");
        Assert.Equal("; made by hand\n[Default]\nUser=Mine\n\n[Mine]\n1_FORWARD=Z\n1_NOBODY_KNOWS=Q\nEmpty=\n1_BACK=S\n\n[Another client's]\nx=1\n\n[Nothing in it]\n\n", Text(Own("keymap.ini")));
        Assert.Equal("Z", Value(Files(), "keymap.ini", "Mine", "1_FORWARD"));
        Assert.Equal(["keymap.ini"], Directory.GetFiles(Mine).Select(Path.GetFileName));
    }

    [Fact]
    public void ThePortsOwnSavesGoThereAndNowhereElseInTheGame()
    {
        Install("player7_options.ini", "[BOOL-000]\nOptionName=A_Name_The_Port_Does_Not_Know\nOptionValue=yes\nMore=kept\n\n[Else]\nk=v\n");
        Install("login.ini", "[Login]\nName=somebody\n");
        Install("cam7.ini", "[Mode00]\nHeading=10\nDistance=20\nTilt=5\nFOV=80\nElevationOffset=1\n\n[Mode01]\nHeading=10\nDistance=20\nTilt=5\nFOV=80\nElevationOffset=1\nMine=1\n");
        Directory.CreateDirectory(Output);
        var before = Snapshot();
        {
            var files = Files();
            files.Give();
            var options = EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), EnbGameFiles.Factory);
            unsafe { options.FindFloat("Sound_Music"u8)->Value = 12.5f; }
            options.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
            options.Destroy();
            var again = EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), EnbGameFiles.Factory);
            Assert.Equal(12.5f, again.GetFloat("Sound_Music"u8));
            again.Destroy();
            Assert.Equal("v", Value(files, "player7_options.ini", "Else", "k"));
            Assert.Equal("kept", Value(files, "player7_options.ini", "BOOL-000", "More"));
            Assert.Equal(2, Text(Own("player7_options.ini")).Split("More=kept").Length);        // with its option, and nowhere else

            var cameras = new EnbCameraModes();
            cameras.Load(EnbGameFiles.Factory, 7);
            Assert.True(cameras.Save(EnbGameFiles.Factory, 7));
            Assert.Contains("[Mode01]\nHeading=10.000000\nDistance=20.000000\n", Text(Own("cam7.ini")));
            Assert.Contains("\nMine=1\n", Text(Own("cam7.ini")));

            // Whatever else asks for a file to write gets none, there or elsewhere.
            foreach (string name in (string[])["player7_options.ini", "..\\data\\client\\output\\x.ini", "new.tga", Path.Combine(Defaults_, "login.ini")])
            {
                var file = files.GetFile(name)!;
                Assert.Equal((0, 0, 0, false), (file.Open(2), file.Write("x"u8), file.Create(), file.SetDateTime(1)));
                Assert.Equal(0, file.Open(3));
                Assert.Equal(0, file.Delete());
                files.ReturnFile(file);
            }
            foreach (string name in (string[])["..\\x.ini", "C:\\x.ini", "a/b.ini", "", ".", "..", "x.ini:y"])
            {
                var file = files.Player.GetFile(name)!;
                Assert.Equal((0, 0, false), (file.Open(2), file.Write("x"u8), file.IsAvailable(0)));
            }
        }
        Assert.Equal(["cam7.ini", "player7_options.ini"], Directory.GetFiles(Output).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(before, Snapshot().Where(e => Path.GetDirectoryName(e.Key) != Output).ToDictionary());
    }

    [Fact]
    public void EveryPlaceOfThePortHasTheOneFactory()
    {
        var files = Files();
        files.Give();
        Assert.Same(files, EnbGameFiles.Factory);
        // Every static of the port that holds a factory, found by its type: one that is new has to be given here as well.
        List<string> held = [];
        foreach (var assembly in (Assembly[])[typeof(EnbGameFiles).Assembly, typeof(EnbIniClass).Assembly])
            foreach (var type in assembly.GetTypes())
            {
                if (type.ContainsGenericParameters) continue;
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(IEnbFileFactory).IsAssignableFrom(field.FieldType)) continue;
                    object? value = field.GetValue(null);
                    held.Add(type.Name + "." + field.Name + (ReferenceEquals(value, files) ? "" : ReferenceEquals(value, files.Player) ? " the player's" : " another"));
                }
            }
        Assert.Equal(["EnbCameraModes.PlayerFiles the player's", "EnbClientGameObject.Files", "EnbEffectFactory.FileFactory", "EnbGameFiles.s_factory", "EnbIniClass.WritingFiles the player's",
            "EnbThumbnailManager.MixfileFiles another", "EnbWWAudioClass.OwnFiles"], held.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("")]                                                        // empty
    [InlineData("\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0")]                        // what a lost disk write leaves
    public void AFileWithNothingInItCountsAsNotThere(string broken)
    {
        Install("chat.ini", "[A]\nx=1\ny=1\n");
        Directory.CreateDirectory(Mine);
        File.WriteAllText(Own("chat.ini"), broken, Encoding.Latin1);
        var files = Files();
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        Assert.Equal(broken, File.ReadAllText(Own("chat.ini"), Encoding.Latin1));       // read, and left alone
        Put(files, "chat.ini", "A", "y", "5");
        Assert.Equal("[A]\nx=1\ny=5\n\n", Text(Own("chat.ini")));
        Assert.Single(Directory.GetFiles(Mine)); // nothing of ours stays beside retail's files
    }

    // ---- retail beside us

    // As retail writes (00684340 with GENERIC_WRITE): in place, and nobody else has it open meanwhile.
    private void Retail(string name, string text)
    {
        Directory.CreateDirectory(Output);
        using var file = new FileStream(Own(name), FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(Encoding.Latin1.GetBytes(text.Replace("\n", "\r\n")));
    }

    private const string Bars = "[7_PDA_EQUIP]\nNum=1\n0_Bar=0\n0_Group=0\n0_Button=1\n0_Key=K1\nShortcutBeenCreated=yes\n\n[8_Skills]\nNum=0\n\n";

    [Fact]
    public void WhatIsChangedInTheOneIsThereInTheOther()
    {
        Retail("shortcut.ini", Bars);
        var files = Files();
        Assert.Equal("K1", Value(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key"));
        Put(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key", "K2");
        Assert.Equal(Bars.Replace("K1", "K2"), Text(Own("shortcut.ini")));      // retail's file, and one value of it another
        Retail("shortcut.ini", Bars.Replace("K1", "K3"));
        Assert.Equal("K3", Value(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key"));
        Assert.Equal(["shortcut.ini"], Directory.GetFiles(Output).Select(Path.GetFileName));
    }

    [Fact]
    public void WhatRetailWritesInTheLastMomentIsNotLost()
    {
        Retail("shortcut.ini", Bars);
        var files = Files();
        int times = 0;
        files.Player.Replacing = name =>
        {
            if (times++ == 0) Retail(name, Bars.Replace("Num=0", "Num=5"));
        };
        Put(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key", "K2");
        Assert.Equal(2, times);
        Assert.Equal(Bars.Replace("Num=0", "Num=5").Replace("K1", "K2"), Text(Own("shortcut.ini")));
        Assert.Single(Directory.GetFiles(Output));
    }

    /// <summary>A scanner has each new file open for a moment, and would have it behind the move too.</summary>
    [Theory]
    [InlineData(100)]
    [InlineData(100000)] // one that does not let go holds nothing up
    public void ANewFileTakesItsPlaceWhenNobodyHasItOpen(int milliseconds)
    {
        Retail("shortcut.ini", Bars);
        var files = Files();
        FileStream? scanner = null;
        bool free = false, asked = false;
        using var over = new ManualResetEvent(false);
        Thread? lets = null;
        files.Player.Written = path =>
        {
            scanner = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            lets = new Thread(() => { over.WaitOne(milliseconds); Volatile.Write(ref free, true); scanner.Dispose(); }) { IsBackground = true };
            lets.Start();
        };
        files.Player.Replacing = _ => asked = Volatile.Read(ref free);
        var since = System.Diagnostics.Stopwatch.StartNew();
        Put(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key", "K2");
        Assert.Equal(milliseconds == 100, asked);
        Assert.True(since.Elapsed < TimeSpan.FromSeconds(20));
        over.Set();
        Assert.True(lets!.Join(20000));
        Assert.Equal(Bars.Replace("K1", "K2"), Text(Own("shortcut.ini")));
        Assert.Single(Directory.GetFiles(Output));
    }

    // As if it had been written some time ago.
    private void Older(string name, int seconds) => File.SetLastWriteTimeUtc(Own(name), DateTime.UtcNow.AddSeconds(-seconds));

    /// <summary>Retail loses the head of the file it saves when somebody has it open at that moment.</summary>
    [Fact]
    public void AFileIsOpenedOnceForEachChange()
    {
        Retail("shortcut.ini", Bars);
        Older("shortcut.ini", 60);
        var files = Files();
        int opened = 0;
        files.Player.Opened = _ => opened++;
        for (int i = 0; i < 3; i++) Assert.Equal("K1", Value(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key"));
        Assert.Equal(1, opened);
        // A save reads the file for the port, looks at it for the merge, and writes a new one: nothing of it opens the old one again.
        Put(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key", "K2");
        Assert.Equal(1, opened);
        Assert.Equal(Bars.Replace("K1", "K2"), Text(Own("shortcut.ini")));
        // Its own write is a change too.
        Older("shortcut.ini", 50);
        for (int i = 0; i < 3; i++) Assert.Equal("K2", Value(files, "shortcut.ini", "7_PDA_EQUIP", "0_Key"));
        Assert.Equal(2, opened);
        // Retail's, of the same size: by its date.
        Retail("shortcut.ini", Bars.Replace("K1", "K3"));
        Older("shortcut.ini", 40);
        Put(files, "shortcut.ini", "7_PDA_EQUIP", "1_Key", "K9");
        Assert.Equal(3, opened);
        Assert.Contains("0_Key=K3\n", Text(Own("shortcut.ini")));
        Assert.Contains("1_Key=K9\n", Text(Own("shortcut.ini")));
    }

    /// <summary>Of another size with the same date, as a clock that goes in steps can give it.</summary>
    [Fact]
    public void AnotherSizeIsAChangeToo()
    {
        Retail("chat.ini", "[A]\nx=1\n\n");
        var date = DateTime.UtcNow.AddMinutes(-1);
        File.SetLastWriteTimeUtc(Own("chat.ini"), date);
        var files = Files();
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        Retail("chat.ini", "[A]\nx=22\n\n");
        File.SetLastWriteTimeUtc(Own("chat.ini"), date);
        Assert.Equal("22", Value(files, "chat.ini", "A", "x"));
    }

    /// <summary>Two writes in one step of the clock have the same date, and here the same size: a file that is that new is read again.</summary>
    [Fact]
    public void AFileOfThisMomentIsReadAgain()
    {
        var files = Files();
        var date = DateTime.UtcNow.AddMinutes(1);       // however slow the test is, it is of this moment
        Retail("chat.ini", "[A]\nx=1\n\n");
        File.SetLastWriteTimeUtc(Own("chat.ini"), date);
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        Retail("chat.ini", "[A]\nx=2\n\n");
        File.SetLastWriteTimeUtc(Own("chat.ini"), date);
        Assert.Equal("2", Value(files, "chat.ini", "A", "x"));
    }

    [Fact]
    public void AFileThatIsGoneOrEmptyIsTheInstallationsAgain()
    {
        Install("chat.ini", "[A]\nx=9\n\n");
        Retail("chat.ini", "[A]\nx=1\n\n");
        Older("chat.ini", 60);
        var files = Files();
        int opened = 0;
        files.Player.Opened = _ => opened++;
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        File.Delete(Own("chat.ini"));
        Assert.Equal("9", Value(files, "chat.ini", "A", "x"));
        Assert.Equal(1, opened);
        File.WriteAllBytes(Own("chat.ini"), new byte[12]);       // what a lost write leaves
        Older("chat.ini", 50);
        for (int i = 0; i < 3; i++) Assert.Equal("9", Value(files, "chat.ini", "A", "x"));
        Assert.Equal(2, opened);
    }

    [Fact]
    public void RetailCanWriteWheneverWeAreNotAtIt()
    {
        Retail("chat.ini", "[A]\nx=1\n\n");
        var files = Files();
        var read = files.GetFile("chat.ini")!;
        Assert.Equal(1, read.Open(1));
        Retail("chat.ini", "[A]\nx=2\n\n");         // what the client has open is in memory
        files.ReturnFile(read);
        Assert.Equal("2", Value(files, "chat.ini", "A", "x"));
    }

    [Fact]
    public void ThePlayersOwnFileIsNoDefault()
    {
        // There is none in the game, and the game's search ends in the output folder.
        Keep("player7_options.ini", Whole);
        var files = Files();
        files.Player.WindowIsThere();
        using (Hold("player7_options.ini")) Assert.Equal("none", Value(files, "player7_options.ini", "INT-000", "OptionValue"));
        WriteAll(files, "player7_options.ini", Defaults);
        Assert.Equal(Whole, Text(Own("player7_options.ini")));
    }

    [Fact]
    public void NothingOfNextsGoesIntoTheOptions()
    {
        var files = Files();
        var options = EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), files);
        options.Save(files, files.Player);
        options.Destroy();
        Assert.DoesNotContain("next", Text(Own("player7_options.ini")), StringComparison.OrdinalIgnoreCase);
        // What is there already stays.
        Keep("player8_options.ini", "[BOOL-000]\nOptionName=Next_Autopilot\nOptionValue=yes\n\n");
        options = EnbOptionsManager.Load(8, new(8000, 8000, 8, 1), files);
        options.Save(files, files.Player);
        options.Destroy();
        Assert.StartsWith("[BOOL-000]\nOptionName=Next_Autopilot\nOptionValue=yes\n\n[BOOL-001]\n", Text(Own("player8_options.ini")));
    }

    /// <summary>client.exe has the name of every option that is written.</summary>
    [InstalledRetailFact]
    public void RetailKnowsEveryOptionThatIsWritten()
    {
        var files = Files();
        var options = EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), files);
        options.Save(files, files.Player);
        options.Destroy();
        byte[] client = File.ReadAllBytes(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath);
        var names = Text(Own("player7_options.ini")).Split('\n').Where(l => l.StartsWith("OptionName=", StringComparison.Ordinal)).Select(l => l[11..]).ToArray();
        Assert.True(names.Length > 100);
        Assert.DoesNotContain(names, name => client.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name + "\0")) < 0);
    }

    /// <summary>A file as retail writes it, each line with 13 and 10 and an empty line behind each section, is the same, to the byte, when it was read and written here with nothing changed.</summary>
    [InstalledRetailTheory]
    [InlineData("keymap.ini", "[Default]\nUser=7\n\n[7]\n1_Fire All Weapons=F\n2_Fire All Weapons=\n1_Toggle Chat Window=\n1_Target Near Friendly=.\n1_Next Camera=^$F1\n\n[-8]\n1_Warp=Q\n\n")]
    [InlineData("player7_options.ini", "[BOOL-000]\nOptionName=Show_Tooltips\nOptionValue=yes\n\n[INT-000]\nOptionName=Gamma\nOptionValue=-3\n\n[FLOAT-000]\nOptionName=Delay\nOptionValue=0.250000\n\n[STRING-000]\nOptionName=Tab Name\nOptionValue=\n\n")]
    [InlineData("cam7.ini", "[Mode00]\nHeading=10.000000\nDistance=-20.500000\nTilt=5.000000\nFOV=80.000000\nElevationOffset=1.000000\n\n")]
    [InlineData("player7_log-1.ini", "[Log]\nLine0=one /:, two\nLine1=three\n\n")]
    public void AFileOfRetailsIsWrittenAsRetailWroteIt(string name, string text)
    {
        Directory.CreateDirectory(Output);
        byte[] bytes = Encoding.Latin1.GetBytes(text.Replace("\n", "\r\n"));
        File.WriteAllBytes(Own(name), bytes);
        var files = Files();
        using (var ini = new EnbIniClass())
        {
            ini.LoadFile(files, name);
            ini.Save(files.Player, name);
        }
        Assert.Equal(text, Text(Own(name)));
        Assert.Equal(bytes, File.ReadAllBytes(Own(name)));
    }

    // ---- another program holds the file

    private const string Whole = "[BOOL-000]\nOptionName=A\nOptionValue=yes\n\n[INT-000]\nOptionName=B\nOptionValue=77\n\n", Defaults = "[BOOL-000]\nOptionName=A\nOptionValue=no\n\n[INT-000]\nOptionName=B\nOptionValue=1\n\n";

    // The player's file as retail or Next wrote it.
    private void Keep(string name, string text)
    {
        Directory.CreateDirectory(Mine);
        File.WriteAllText(Own(name), text.Replace("\n", "\r\n"), Encoding.Latin1);
    }

    private FileStream Hold(string name, FileShare share = FileShare.None) => new(Own(name), FileMode.Open, FileAccess.Read, share);

    private static void WriteAll(EnbHostFiles files, string name, string text)
    {
        var file = files.Player.GetFile(name)!;
        Assert.Equal(1, file.Open(2));
        file.Write(Encoding.Latin1.GetBytes(text.Replace("\n", "\r\n")));
        file.Close();
    }

    [Fact]
    public void AFileThatIsHeldAtTheStartIsWaitedFor()
    {
        Keep("player7_options.ini", Whole);
        List<string> told = [];
        var files = Files(failed: (name, _) => told.Add(name));
        var held = Hold("player7_options.ini");
        var other = new Thread(() => { Thread.Sleep(300); held.Dispose(); });
        other.Start();
        Assert.Equal("77", Value(files, "player7_options.ini", "INT-000", "OptionValue"));
        other.Join();
        Assert.Empty(told);
        files.Player.BeganWith("player7_options.ini", _ => Assert.Fail("It was read."));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatWasNeverReadIsNeverWrittenAsAWhole(bool installed)
    {
        const string name = "player7_options.ini";
        Keep(name, Whole + "[Next]\nmore=1\n\n");
        if (installed) Install(name, Defaults);
        List<string> told = [];
        var files = Files(failed: (n, _) => told.Add(n));
        files.Player.WindowIsThere();
        using (Hold(name))
        {
            Assert.Equal(installed ? "1" : "none", Value(files, name, "INT-000", "OptionValue"));
            Assert.Equal(installed ? "1" : "none", Value(files, name, "INT-000", "OptionValue"));
        }
        Assert.Equal([name], told);         // once
        // At the end of the session the client writes all it has: the defaults, in its own way of writing them.
        WriteAll(files, name, Defaults.Replace("=1\n", "=1.000000\n") + "[FLOAT-000]\nOptionName=C\nOptionValue=1.5\n\n");
        Assert.Equal(Whole + "[Next]\nmore=1\n\n[FLOAT-000]\nOptionName=C\nOptionValue=1.5\n\n", Text(Own(name)));
        // And again: the client never knows more of it.
        WriteAll(files, name, Defaults);
        Assert.Equal(Whole + "[Next]\nmore=1\n\n[FLOAT-000]\nOptionName=C\nOptionValue=1.5\n\n", Text(Own(name)));
        Assert.Single(Directory.GetFiles(Mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheOptionsOfASessionThatBeganWithoutTheirFileKeepOnlyWhatThePlayerChanged(bool installed)
    {
        const string name = "player7_options.ini";
        static EnbOptionsManager Load(IEnbFileFactory files) => EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), files);
        static unsafe void Set(EnbOptionsManager options, float music, byte tell)
        {
            options.FindFloat("Sound_Music"u8)->Value = music;
            options.FindBoolean("Chat_Tell"u8)->Value = tell;
        }
        // An earlier session: two choices of the player.
        var before = Files();
        var options = Load(before);
        Set(options, 12.5f, 0);
        options.Save(before, before.Player);
        options.Destroy();
        // His file as retail has it, in another order, and an option the port does not know.
        string own = Text(Own(name));
        string[] parts = own.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        var floats = parts.Where(p => p.StartsWith("[FLOAT-", StringComparison.Ordinal)).Select(p => p[(p.IndexOf('\n') + 1)..]).Reverse().Prepend("OptionName=Unknown\nOptionValue=3").Select((p, i) => $"[FLOAT-{i:D3}]\n{p}");
        Keep(name, string.Join("\n\n", parts.Where(p => !p.StartsWith("[FLOAT-", StringComparison.Ordinal)).Concat(floats)) + "\n\n");
        if (installed) Install(name, "[FLOAT-000]\nOptionName=Sound_SFX\nOptionValue=5.000000\n\n");

        var files = Files();
        files.Player.WindowIsThere();
        EnbOptionsManager session;
        using (Hold(name))
        {
            session = Load(files);
            files.Player.BeganWith(name, to => session.Save(files, to));
        }
        Assert.Equal((30f, installed ? 5f : 80f), (session.GetFloat("Sound_Music"u8), session.GetFloat("Sound_SFX"u8)));
        // One thing is changed; the port writes all it has. Then it is changed back.
        void Changed(float scanner, bool guild)
        {
            unsafe
            {
                session.FindFloat("Scanner_Y_Pos"u8)->Value = scanner;
                session.FindBoolean("Channel_Guild"u8)->Value = guild ? (byte)1 : (byte)0;
            }
            session.Save(files, files.Player);
            var now = Load(Files());
            Assert.Equal((12.5f, 80f, false, scanner, guild), (now.GetFloat("Sound_Music"u8), now.GetFloat("Sound_SFX"u8), now.GetBoolean("Chat_Tell"u8), now.GetFloat("Scanner_Y_Pos"u8), now.GetBoolean("Channel_Guild"u8)));
            now.Destroy();
            Assert.Contains("[FLOAT-000]\nOptionName=Unknown\nOptionValue=3\n", Text(Own(name)));
        }
        Changed(-7f, false);
        Changed(-161f, true);
        session.Destroy();
    }

    [Fact]
    public void AClientThatNeverReadTheFileTakesNothingOutOfIt()
    {
        Install("chat.ini", "[A]\nx=1\nz=1\n\n");
        Keep("chat.ini", "[A]\nx=1\nz=7\n\n");
        var files = Files();
        files.Player.WindowIsThere();
        using (Hold("chat.ini")) Assert.Equal("1", Value(files, "chat.ini", "A", "z"));
        WriteAll(files, "chat.ini", "[A]\nx=3\n\n");
        Assert.Equal("[A]\nx=3\nz=7\n\n", Text(Own("chat.ini")));
    }

    [Fact]
    public void AnOptionTheFileDoesNotHaveComesBehindTheLastOfItsKind()
    {
        const string name = "player7_options.ini";
        Keep(name, "[BOOL-000]\nOptionName=X\nOptionValue=yes\n\n[BOOL-001]\nOptionName=Y\nOptionValue=yes\n\n");
        WriteAll(Files(), name, "[BOOL-000]\nOptionName=Y\nOptionValue=no\n\n[BOOL-001]\nOptionName=Z\nOptionValue=no\n\n");
        Assert.Equal("[BOOL-000]\nOptionName=X\nOptionValue=yes\n\n[BOOL-001]\nOptionName=Y\nOptionValue=no\n\n[BOOL-002]\nOptionName=Z\nOptionValue=no\n\n", Text(Own(name)));
    }

    [Fact]
    public void ShortcutsThatWereHeldAtTheStartAreAllThereWhenOneIsMoved()
    {
        // As the port writes them (00614D90): the section anew, with what the bars have now.
        static string Section(params int[] places) => "[7_PDA_EQUIP]\n" + string.Concat(places.Select((p, i) => $"{i}_Bar=0\n{i}_Group=0\n{i}_Button={p}\n{i}_Key=K{p}\n")) + $"Num={places.Length}\nShortcutBeenCreated=yes\n\n";
        Keep("shortcut.ini", Section(1, 2, 3, 4) + "[8_Skills]\nNum=0\n\n");
        var files = Files();
        files.Player.WindowIsThere();
        using (Hold("shortcut.ini")) Assert.Equal("none", Value(files, "shortcut.ini", "7_PDA_EQUIP", "Num"));
        WriteAll(files, "shortcut.ini", Section(9) + "[8_Skills]\nNum=0\n\n");
        Assert.Equal(Section(1, 2, 3, 4) + "[8_Skills]\nNum=0\n\n", Text(Own("shortcut.ini")));      // the one that was moved is not kept: which it replaces nobody can say
        WriteAll(files, "shortcut.ini", Section(9, 8) + "[8_Skills]\nNum=0\n\n");         // nor the next one
        Assert.Equal(Section(1, 2, 3, 4) + "[8_Skills]\nNum=0\n\n", Text(Own("shortcut.ini")));
    }

    [Fact]
    public void TheChangeOfAPlayerWhoseFileWasHeldGoesIntoIt()
    {
        const string name = "player7_options.ini";
        Keep(name, Whole);
        Install(name, Defaults);
        var files = Files();
        files.Player.WindowIsThere();
        using (Hold(name)) Assert.Equal("1", Value(files, name, "INT-000", "OptionValue"));
        WriteAll(files, name, Defaults.Replace("=1\n", "=5\n"));
        Assert.Equal(Whole.Replace("77", "5"), Text(Own(name)));
    }

    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Delete)]          // it could be moved away, but not read
    public void AFileThatIsHeldWhenItIsWrittenIsNotPutAsideAndIsWrittenLater(FileShare share)
    {
        const string name = "player7_options.ini";
        Keep(name, Whole);
        List<string> told = [];
        var later = new Queue<Action>();
        var files = Files(failed: (n, _) => told.Add(n), later: later.Enqueue);
        Assert.Equal("77", Value(files, name, "INT-000", "OptionValue"));
        using (Hold(name, share))
        {
            Put(files, name, "INT-000", "OptionValue", "78");
            Assert.Equal("78", Value(files, name, "INT-000", "OptionValue"));
            later.Dequeue()();
            Assert.Single(later);
            Assert.False(files.Player.Finish(TimeSpan.Zero));
            Assert.Equal([name], told);
            Assert.Single(Directory.GetFiles(Mine));
        }
        Assert.Equal(Whole, Text(Own(name)));
        later.Dequeue()();
        Assert.Empty(later);
        Assert.Equal(Whole.Replace("77", "78"), Text(Own(name)));
        Assert.Single(Directory.GetFiles(Mine));
        // And the next one that is held is told again; the end of the client takes it along.
        using (Hold(name, share)) Put(files, name, "INT-000", "OptionValue", "79");
        Assert.Equal(2, told.Count);
        Assert.True(files.Player.Finish(TimeSpan.Zero));
        Assert.Equal(Whole.Replace("77", "79"), Text(Own(name)));
        later.Dequeue()();                  // nothing is left for it
        Assert.Equal(Whole.Replace("77", "79"), Text(Own(name)));
    }

    [Fact]
    public void OneValueOfAFileThatWasNeverAskedForGoesInWhenItCanBeRead()
    {
        const string name = "player7_options.ini";
        Keep(name, Whole);
        var later = new Queue<Action>();
        var files = Files(later: later.Enqueue);
        using (Hold(name, FileShare.Delete)) WriteAll(files, name, "[INT-000]\nOptionName=B\nOptionValue=5\n\n");
        later.Dequeue()();
        Assert.Equal(Whole.Replace("77", "5"), Text(Own(name)));
        Assert.Single(Directory.GetFiles(Mine));
    }

    [Fact]
    public void InPlayTheClientKeepsWhatItHasReadBefore()
    {
        Keep("chat.ini", "[A]\nx=1\ny=1\n\n");
        List<string> told = [];
        var files = Files(failed: (n, _) => told.Add(n));
        files.Player.WindowIsThere();
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        using (Hold("chat.ini")) Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
        Put(files, "chat.ini", "A", "x", "2");
        Assert.Equal("[A]\nx=2\ny=1\n\n", Text(Own("chat.ini")));
        Assert.Empty(told);
    }

    [Fact]
    public void AFileOfAnotherKindThatWasNeverReadStays()
    {
        Keep("notes.dat", "all my notes\n");
        string before = File.ReadAllText(Own("notes.dat"));
        List<string> told = [];
        var files = Files(failed: (n, _) => told.Add(n));
        files.Player.WindowIsThere();
        using (Hold("notes.dat")) Assert.False(files.Player.GetFile("notes.dat")!.IsAvailable(0));
        WriteAll(files, "notes.dat", "none\n");
        Assert.Equal(before, File.ReadAllText(Own("notes.dat")));
        Assert.Equal(["notes.dat"], told);
    }

    [Fact]
    public void TheEndOfTheClientComesWhileTheWriterWrites()
    {
        // Both take the same names.
        string[] names = ["a.ini", "b.ini", "c.ini", "d.ini"];
        for (int round = 0; round < 60; round++)
        {
            using var queue = new System.Collections.Concurrent.BlockingCollection<Action>();
            Exception? fault = null;
            var writer = new Thread(() =>
            {
                foreach (var write in queue.GetConsumingEnumerable())
                    try { write(); }
                    catch (Exception ex) { fault = ex; }
            });
            writer.Start();
            var files = Files(queue.Add);
            foreach (string name in names) WriteAll(files, name, $"[A]\nx={round}\n\n");
            foreach (string name in names) WriteAll(files, name, $"[A]\nx={round}\ny={round}\n\n");
            Assert.True(files.Player.Finish(TimeSpan.FromMinutes(1)));
            queue.CompleteAdding();
            writer.Join();
            Assert.Null(fault);
            foreach (string name in names) Assert.Equal($"[A]\nx={round}\ny={round}\n\n", Text(Own(name)));
        }
    }

    [Fact]
    public void AClientThatHangsInTheMiddleDoesNotKeepTheOthers()
    {
        List<string> told = [];
        var files = Files(failed: (name, ex) => told.Add(name + " " + ex.GetType().Name));
        string key = (string)typeof(EnbPlayerFolder).GetField("_mutex", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(files.Player)!;
        using var taken = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        var other = new Thread(() =>
        {
            using var one = new Mutex(true, key);
            taken.Set();
            go.Wait();
            one.ReleaseMutex();
        });
        other.Start();
        taken.Wait();
        try
        {
            Put(files, "chat.ini", "A", "x", "1");
            Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
            Assert.False(files.Player.Finish(TimeSpan.Zero));
            Assert.Equal(["chat.ini TimeoutException"], told);
        }
        finally
        {
            go.Set();
            other.Join();
        }
        Assert.True(files.Player.Finish(TimeSpan.Zero));
        Assert.Equal("[A]\nx=1\n\n", Text(Own("chat.ini")));
    }

    [Fact]
    public void SixClientsThatWriteAtOnceLoseNothing()
    {
        Install("shortcut.ini", "[Everybody]\nold=1\n\n");
        const int clients = 6, rounds = 40;
        var faults = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var start = new Barrier(clients);
        var threads = Enumerable.Range(0, clients).Select(client => new Thread(() =>
        {
            try
            {
                // Each with its own of everything, as a process has: only the folder is the same.
                var files = Files(failed: (name, ex) => faults.Enqueue(name + ": " + ex.Message));
                start.SignalAndWait();
                for (int i = 0; i < rounds; i++)
                {
                    Put(files, "shortcut.ini", "Client " + client, "key" + i, client + "-" + i);
                    Put(files, "shortcut.ini", "Everybody", "of" + client, i.ToString());
                    if (Value(files, "shortcut.ini", "Client " + client, "key" + i) != client + "-" + i) faults.Enqueue("does not see its own " + i);
                    if (Value(files, "shortcut.ini", "Everybody", "old") != "1") faults.Enqueue("half a file in round " + i);
                }
            }
            catch (Exception ex) { faults.Enqueue(ex.ToString()); }
        })).ToArray();
        foreach (var thread in threads) thread.Start();
        foreach (var thread in threads) thread.Join();
        Assert.Empty(faults);
        var last = Files();
        for (int client = 0; client < clients; client++)
        {
            Assert.Equal((rounds - 1).ToString(), Value(last, "shortcut.ini", "Everybody", "of" + client));
            for (int i = 0; i < rounds; i++) Assert.Equal(client + "-" + i, Value(last, "shortcut.ini", "Client " + client, "key" + i));
        }
        Assert.Equal(["shortcut.ini"], Directory.GetFiles(Mine).Select(Path.GetFileName));
    }

    [Fact]
    public void WhatAnotherClientChangedMeanwhileStays()
    {
        Install("keymap.ini", "[M]\na=1\nb=1\nc=1\nd=1\n\n[Gone]\nx=1\n\n");
        EnbHostFiles one = Files(), two = Files();
        using var ini = new EnbIniClass();
        ini.LoadFile(one, "keymap.ini");                    // the one client has it open
        Put(two, "keymap.ini", "M", "b", "2");              // the other writes
        Put(two, "keymap.ini", "M", "c", "2");
        Put(two, "keymap.ini", "New", "x", "2");
        ini.PutString("M"u8, "a"u8, "3"u8);
        ini.PutString("M"u8, "c"u8, "3"u8);                 // both: the last one
        ini.RemoveSection("Gone"u8);
        ini.Save(one.Player, "keymap.ini");
        Assert.Equal("[M]\na=3\nb=2\nc=3\nd=1\n\n[New]\nx=2\n\n", Text(Own("keymap.ini")));
    }

    [Fact]
    public void APageOfTheLogIsOneTextAndNotValues()
    {
        const string name = "player7_log-3.ini";
        const string Old = "[NUM_LINES]\nLINES=2\n\n[LINE-0000]\nTEXT=one\n\n[LINE-0001]\nTEXT=two\n\n", First = "[NUM_LINES]\nLINES=3\n\n[LINE-0000]\nTEXT=new\n\n[LINE-0001]\n\n[LINE-0002]\nTEXT=one \n\n", Second = "[NUM_LINES]\nLINES=1\n\n[LINE-0000]\nTEXT=short\n\n";
        Install(name, Old);
        EnbHostFiles a = Files(), b = Files();
        Assert.Equal("two", Value(a, name, "LINE-0001", "TEXT"));
        Assert.Equal("two", Value(b, name, "LINE-0001", "TEXT"));
        WriteAll(a, name, First);
        Assert.Equal(First, Text(Own(name)));           // an empty line, and a space at the end of one, are the player's
        WriteAll(b, name, Second);
        Assert.Equal(Second, Text(Own(name)));
        // One that could not be read is not written over.
        var held = Files();
        held.Player.WindowIsThere();
        using (Hold(name)) Assert.Equal("two", Value(held, name, "LINE-0001", "TEXT"));
        WriteAll(held, name, First);
        Assert.Equal(Second, Text(Own(name)));
    }

    [Fact]
    public void ASecondWriteOfTheSameFileChangesOnlyWhatIsNew()
    {
        Install("keymap.ini", "[M]\na=1\nb=1\n\n");
        EnbHostFiles one = Files(), two = Files();
        using var ini = new EnbIniClass();
        ini.LoadFile(one, "keymap.ini");
        ini.PutString("M"u8, "a"u8, "2"u8);
        ini.Save(one.Player, "keymap.ini");
        Put(two, "keymap.ini", "M", "a", "9");
        ini.PutString("M"u8, "b"u8, "2"u8);                 // without another look at the file
        ini.Save(one.Player, "keymap.ini");
        Assert.Equal("[M]\na=9\nb=2\n\n", Text(Own("keymap.ini")));
    }

    [Fact]
    public void ANoteBehindAValueIsNoChange()
    {
        Install("keymap.ini", "[M]\na=1 ; by hand\nb=1\n\n");
        EnbHostFiles one = Files(), two = Files();
        using var ini = new EnbIniClass();
        ini.LoadFile(one, "keymap.ini");
        Put(two, "keymap.ini", "M", "a", "9");
        ini.PutString("M"u8, "b"u8, "2"u8);
        ini.Save(one.Player, "keymap.ini");
        Assert.Equal("[M]\na=9\nb=2\n\n", Text(Own("keymap.ini")));
    }

    [Fact]
    public void WhatWasReadLastIsWhatAChangeIsMeasuredBy()
    {
        Install("keymap.ini", "[M]\na=1\nb=1\n\n");
        EnbHostFiles one = Files(), two = Files();
        Put(one, "keymap.ini", "M", "a", "2");
        Put(two, "keymap.ini", "M", "a", "9");
        using var ini = new EnbIniClass();
        ini.LoadFile(one.Player, "keymap.ini");             // as the cameras read theirs
        Put(two, "keymap.ini", "M", "a", "8");
        ini.PutString("M"u8, "b"u8, "2"u8);
        ini.Save(one.Player, "keymap.ini");
        Assert.Equal("[M]\na=8\nb=2\n\n", Text(Own("keymap.ini")));
    }

    [Fact]
    public void AFileOfTheInstallationIsNeverOpenedToBeWritten()
    {
        // Nothing protects it here but the factory.
        string path = Path.Combine(Game, "data", "client", "ini", "b.dat");
        File.WriteAllText(path, "abc");
        var before = Snapshot();
        var files = Files();
        foreach (string name in (string[])["b.dat", "new.dat", "..\\data\\client\\ini\\b.dat"])
        {
            var file = files.GetFile(name)!;
            Assert.Equal((0, 0, 0, 0, 0, false), (file.Open(2), file.Open(3), file.Write("x"u8), file.Create(), file.Delete(), file.SetDateTime(1)));
            files.ReturnFile(file);
        }
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void AFileThatIsOpenedAndNotWrittenStaysAsItIs()
    {
        Install("chat.ini", "[A]\nx=1\n");
        var files = Files();
        for (int i = 0; i < 2; i++)
        {
            var file = files.Player.GetFile("chat.ini")!;
            Assert.Equal(1, file.Open(2));
            file.Close();
            Assert.Equal(i == 1, File.Exists(Own("chat.ini")));
            Assert.Equal("1", Value(files, "chat.ini", "A", "x"));
            Put(files, "chat.ini", "A", "y", "1");
        }
        Assert.Equal("[A]\nx=1\ny=1\n\n", Text(Own("chat.ini")));
    }

    [Fact]
    public void AWriteWithoutAReadTakesNothingAway()
    {
        Install("login.ini", "[Login]\nName=old\nOther=1\n");
        var files = Files();
        using (var ini = new EnbIniClass())
        {
            ini.PutString("Login"u8, "Name"u8, "new"u8);
            ini.Save(files.Player, "login.ini");
        }
        Assert.Equal("[Login]\nName=new\nOther=1\n\n", Text(Own("login.ini")));
        using (var ini = new EnbIniClass())
        {
            ini.PutString("LOGIN"u8, "NAME"u8, "newer"u8);      // the same, whatever the case
            ini.Save(files.Player, "login.ini");
        }
        Assert.Equal("[Login]\nNAME=newer\nOther=1\n\n", Text(Own("login.ini")));
        // A file the game does not have, and one that is no ini.
        Put(files, "chat.ini", "A", "x", "1");
        Assert.Equal("[A]\nx=1\n\n", Text(Own("chat.ini")));
        var notes = files.Player.GetFile("notes.dat")!;
        notes.Write("a=1"u8);
        Assert.Equal("a=1", File.ReadAllText(Own("notes.dat")));
    }

    [Fact]
    public void TheGameDoesNotWaitForTheDisk()
    {
        var later = new Queue<Action>();
        var files = Files(later.Enqueue);
        Put(files, "chat.ini", "A", "x", "1");
        Assert.False(Directory.Exists(Mine));
        Assert.Equal("1", Value(files, "chat.ini", "A", "x"));             // from memory
        Put(files, "chat.ini", "A", "y", "2");
        Assert.Equal("none", Value(Files(), "chat.ini", "A", "x"));        // another client does not see it yet
        Put(Files(), "chat.ini", "B", "z", "3");
        Assert.Equal(2, later.Count);
        later.Dequeue()();
        Assert.Equal("[B]\nz=3\n\n[A]\nx=1\ny=2\n\n", Text(Own("chat.ini")));  // both changes at once
        var stamp = File.GetLastWriteTimeUtc(Own("chat.ini"));
        later.Dequeue()();
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(Own("chat.ini")));     // and nothing more to do
        Assert.Equal("3", Value(files, "chat.ini", "B", "z"));
    }

    [Fact]
    public void AWriteThatFailsIsToldAndComesWithTheNext()
    {
        Install("chat.ini", "[A]\nx=1\ny=1\n");
        List<string> told = [];
        var files = Files(failed: (name, ex) => told.Add(name + " " + ex.GetType().Name));
        File.WriteAllText(Mine, "a file where the folder should be");
        Put(files, "chat.ini", "A", "x", "2");
        Assert.StartsWith("chat.ini ", Assert.Single(told));
        Assert.Equal("2", Value(files, "chat.ini", "A", "x"));             // the client itself goes on with it
        File.Delete(Mine);
        Put(files, "chat.ini", "A", "y", "3");
        Assert.Equal("[A]\nx=2\ny=3\n\n", Text(Own("chat.ini")));
        Assert.Single(told);
    }

    [Fact]
    public void AWriteDuringAWriteIsNotLost()
    {
        Install("chat.ini", "[A]\nx=1\ny=1\n");
        var writes = new Queue<Action>();
        var installation = new Meanwhile(new EnbRetailFileFactory(Installed(), readOnly: true));
        var folder = new EnbPlayerFolder(Mine, installation, writes.Enqueue);
        void Change(string key, string value)
        {
            using var ini = new EnbIniClass();
            ini.LoadFile(folder, "chat.ini");
            ini.PutString("A"u8, Encoding.Latin1.GetBytes(key + "\0"), Encoding.Latin1.GetBytes(value + "\0"));
            ini.Save(folder, "chat.ini");
        }
        Change("x", "2");
        installation.Once = () => Change("y", "3");         // the commit asks the installation's file, after it has taken what it writes
        writes.Dequeue()();
        Assert.Null(installation.Once);
        Assert.Equal("[A]\nx=2\ny=1\n\n", Text(Own("chat.ini")));
        Assert.Single(writes);
        Put(Files(), "chat.ini", "A", "x", "9");             // another client, between the two
        writes.Dequeue()();
        Assert.Equal("[A]\nx=9\ny=3\n\n", Text(Own("chat.ini")));
    }

    private sealed class Meanwhile(IEnbFileFactory files) : IEnbFileFactory
    {
        public Action? Once;
        public IEnbFileClass? GetFile(string name)
        {
            var once = Once;
            Once = null;
            once?.Invoke();
            return files.GetFile(name);
        }
        public void ReturnFile(IEnbFileClass file) => files.ReturnFile(file);
    }

    [Fact]
    public void WhatAClientLeftHalfwayIsClearedAwayAfterADay()
    {
        Directory.CreateDirectory(Mine);
        File.WriteAllText(Own("chat.ini.1-1.enbnext-tmp"), "old");
        File.SetLastWriteTimeUtc(Own("chat.ini.1-1.enbnext-tmp"), DateTime.UtcNow.AddDays(-2));
        File.WriteAllText(Own("chat.ini.2-1.enbnext-tmp"), "another client is at it");
        Files();
        File.WriteAllText(Own("retails.tmp"), "whoever's it is");
        File.SetLastWriteTimeUtc(Own("retails.tmp"), DateTime.UtcNow.AddDays(-2));
        Files();
        Assert.Equal(["chat.ini.2-1.enbnext-tmp", "retails.tmp"], Directory.GetFiles(Mine).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TwoInstallationsHaveAFolderEach()
    {
        string user = Path.Combine(_root, "user");
        string a = EnbOwnPlaces.OfGame(user, Path.Combine(_root, "one", "Earth & Beyond"))!, b = EnbOwnPlaces.OfGame(user, Path.Combine(_root, "two", "Earth & Beyond"))!;
        Assert.NotEqual(a, b);
        Assert.StartsWith(Path.Combine(user, "EnbNext", "Installations", "Earth & Beyond-"), a);
        Assert.Equal(a, EnbOwnPlaces.OfGame(user, Path.Combine(_root, "one", "x", "..", "Earth & Beyond") + Path.DirectorySeparatorChar));
        if (OperatingSystem.IsWindows()) Assert.EndsWith(a[^8..], EnbOwnPlaces.OfGame(user, Path.Combine(_root, "ONE", "EARTH & BEYOND")));
        Assert.Null(EnbOwnPlaces.OfGame("", _root));
    }

    [Fact]
    public void TheLightOfAPlanetIsKeptInNextsFolder()
    {
        var files = Files();
        var file = files.GetFile("sector_1.pld")!;
        Assert.Equal(Path.Combine(Nexts, "Light", "sector_1.pld"), file.FileName());
        Assert.True(Directory.Exists(Path.Combine(Nexts, "Light")));
        Assert.False(file.IsAvailable(0));
        File.WriteAllText(file.FileName(), "x");
        Assert.True(files.GetFile("..\\SECTOR_1.pld")!.IsAvailable(0));
    }

    [Fact]
    public void AnythingElseComesFromTheInstallation()
    {
        File.WriteAllText(Path.Combine(Game, "data", "client", "ini", "fc_x.ini"), "[A]\r\nx=1\r\n");
        File.WriteAllBytes(Path.Combine(Game, "data", "client", "ini", "b.dat"), [1, 2, 3]);
        var files = Files();
        Assert.Equal("1", Value(files, "fc_x.ini", "A", "x"));
        Assert.Equal("1", Value(files, "..\\data\\client\\ini\\fc_x.ini", "A", "x"));
        var file = files.GetFile("b.dat")!;
        Assert.Equal(1, file.Open(1));
        byte[] bytes = new byte[8];
        Assert.Equal((3, 3), (file.Read(bytes), file.Size()));
        file.Close();
        files.ReturnFile(file);
        Assert.False(files.GetFile("none.ini")!.IsAvailable(0));
        // One of the player's is read like any other file.
        Put(files, "chat.ini", "A", "x", "1");
        var own = files.GetFile("CHAT.INI")!;
        Assert.Equal((true, 1, 12), (own.IsAvailable(0), own.Open(1), own.Size()));
        Assert.Equal((4, 4, 8, 12, 0), (own.Read(bytes.AsSpan(0, 4)), own.Tell(), own.Seek(-4, 2), own.Seek(99, 0), own.Read(bytes)));
        Assert.Equal((0, 5), (own.Seek(-99, 1), own.Seek(5, 1)));
        files.ReturnFile(own);
        Assert.False(own.IsOpen);
    }
}
