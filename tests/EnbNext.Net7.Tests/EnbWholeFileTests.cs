using System.Text.Json;
using System.Text.RegularExpressions;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Client.Models;
using EnbNext.Installation;

namespace EnbNext.Net7.Tests;

/// <summary>A file of the player's is never seen empty or in part, whoever reads it and whenever the process ends; somebody who reads it does not keep a change from being written; and what cannot be read is not lost.</summary>
[Collection(EnbSharedGlobalsCollection.Name)] // EnbNextControls.Directory, and what the player is told
public sealed class EnbWholeFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-whole-" + Guid.NewGuid().ToString("N"));
    private readonly string? _before = EnbNextControls.Directory;

    public void Dispose()
    {
        EnbNextControls.Directory = _before;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    // Long enough that a file written in its place is seen in the middle.
    private static string Long(int i) => new((char)('a' + i % 26), 3000 + i % 7 * 900);
    private static SavedLoginGroup Group(string name, string character = "x") => new(Guid.NewGuid(), name, "a server", [new(Guid.NewGuid(), Guid.NewGuid(), character), new(Guid.NewGuid(), Guid.NewGuid(), "y")]);

    /// <summary>Each file by what writes it in the client: its place, and a change of it.</summary>
    private static (string Path, Action<int> Write) Of(string what, string folder)
    {
        string path = Path.Combine(folder, what + ".json");
        switch (what)
        {
            case "keys":
                EnbNextControls.Directory = folder;
                return (Path.Combine(folder, "next-keys", "made up.json"), static i => EnbNextControls.Save("made up", (_, _) => Long(i)));
            case "accounts":
                var accounts = new SavedAccountStore(path);
                return (path, i => accounts.Save([new(Guid.NewGuid(), "a server", "one", [new(0, Long(i), null, null)])]));
            case "groups":
                var groups = new SavedGroupStore(path);
                var group = Group("wing");
                return (path, i => groups.Save(group with { Name = "wing " + i }));
            case "character":
                var one = EnbCharacterInterfaceSettings.Load(1, 2, Path.Combine(folder, "characters"));
                return (EnbCharacterInterfaceSettings.PathFor(1, 2, Path.Combine(folder, "characters")), i => one.Save(i % 2 == 0, true, Guid.NewGuid()));
            case "installation": return (path, i => new EnbInstallSettings().Save(path));
            default: return (path, i => EnbWholeFile.Write(path, JsonSerializer.Serialize(Long(i))));
        }
    }

    private static readonly string[] s_all = ["keys", "accounts", "groups", "character", "installation", "any"];
    public static readonly TheoryData<string> All = new(s_all);

    [Theory]
    [MemberData(nameof(All))]
    public void WhoeverReadsItSeesAWholeOne(string what)
    {
        var (path, write) = Of(what, _folder);
        write(0);
        bool ends = false;
        int read = 0;
        var wrong = new List<string>();
        // As somebody who knows nothing of this reads a file: nobody may write or replace it meanwhile.
        var reader = new Thread(() =>
        {
            while (!Volatile.Read(ref ends))
            {
                try
                {
                    string text = File.ReadAllText(path);
                    if (text.Length == 0) wrong.Add("empty");
                    else JsonDocument.Parse(text).Dispose();
                    read++;
                }
                catch (JsonException) { wrong.Add("a part"); }
                catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { } // it is being replaced
                Thread.Sleep(1); // nobody reads without a rest, and one who did would keep everybody out
            }
        });
        reader.Start();
        try
        {
            for (int i = 1; i <= 150; i++) write(i); // and none of them fails
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref read) > 20, TimeSpan.FromSeconds(60)));
        }
        finally
        {
            Volatile.Write(ref ends, true);
            reader.Join();
        }

        Assert.Empty(wrong);
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!)); // nothing is left beside it
    }

    /// <summary>One that somebody holds for longer: the change is refused, and what was there is there.</summary>
    [Fact]
    public void OneThatIsHeldStaysAsItWas()
    {
        if (!OperatingSystem.IsWindows()) return; // nobody can hold a file there
        string path = Path.Combine(_folder, "x.json");
        EnbWholeFile.Write(path, "\"before\"");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.True(Record.Exception(() => EnbWholeFile.Write(path, "\"behind\"")) is IOException or UnauthorizedAccessException);
        Assert.Equal("\"before\"", EnbWholeFile.Read(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.Null(EnbWholeFile.Read(path + "x"));
    }

    /// <summary>Zeros (the PC went off), a part, nothing, or something else: whoever goes on without it keeps a copy, and the player is told in one line.</summary>
    [Theory]
    [InlineData("\0\0\0\0")]
    [InlineData("{\"Next Hide\":[\"F5\",")]
    [InlineData("")]
    [InlineData("[1]")]
    public void WhatCannotBeReadIsKept(string there)
    {
        while (EnbWholeFile.TakeWord(out _)) { }
        var (path, write) = Of("keys", _folder);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, there);
        Assert.Null(EnbNextControls.Load("made up"));
        write(1);
        Assert.Equal(there, File.ReadAllText(path + EnbWholeFile.Damaged));
        Assert.NotNull(EnbNextControls.Load("made up"));
        Assert.True(EnbWholeFile.TakeWord(out string? word));
        Assert.Equal("made up.json could not be read and was begun anew. The old one is beside it as made up.json.damaged.", word);
        write(2); // that one is whole
        Assert.False(EnbWholeFile.TakeWord(out _));
        Assert.Equal(there, File.ReadAllText(path + EnbWholeFile.Damaged));
    }

    /// <summary>A file of several values (EnbOwnFile) says it too.</summary>
    [Fact]
    public void TheOtherKindOfFileSaysItToo()
    {
        while (EnbWholeFile.TakeWord(out _)) { }
        string path = Path.Combine(_folder, "own.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "[\"a");
        var own = new EnbOwnFile<string[]>(path, static () => [], static _ => { });
        Assert.Empty(own.Read());
        Assert.True(own.Write(["b"]));
        Assert.Equal("[\"a", File.ReadAllText(path + ".damaged"));
        Assert.True(EnbWholeFile.TakeWord(out string? word));
        Assert.StartsWith("own.json could not be read", word);
    }

    /// <summary>Damaged, and held by somebody who lets it be read and not replaced: as long as the old one stands there he hears nothing, then once.</summary>
    [Fact]
    public void ADamagedOneThatIsHeldIsToldOnce()
    {
        if (!OperatingSystem.IsWindows()) return; // nobody can hold a file there
        while (EnbWholeFile.TakeWord(out _)) { }
        string path = Path.Combine(_folder, "own.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "[\"a");
        var own = new EnbOwnFile<string[]>(path, static () => [], static _ => { });
        own.Read();
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            for (int i = 0; i < 3; i++) Assert.False(own.Write(["b"]));
        Assert.False(EnbWholeFile.TakeWord(out _));
        Assert.Equal("[\"a", File.ReadAllText(path));
        Assert.True(own.Write(["b"]));
        Assert.True(EnbWholeFile.TakeWord(out _));
        Assert.False(EnbWholeFile.TakeWord(out _));
    }

    /// <summary>Accounts and groups that cannot be read are the player's too much for that: they are refused and stay.</summary>
    [Fact]
    public void GroupsThatCannotBeReadStay()
    {
        var (path, write) = Of("groups", _folder);
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "[{");
        Assert.ThrowsAny<JsonException>(() => write(1));
        Assert.Equal("[{", File.ReadAllText(path));
    }

    /// <summary>Several clients of the player change the same file at once: each read it at its start, and nothing of what the others wrote is lost.</summary>
    [Fact]
    public void WhatTheOthersWroteStays()
    {
        string groups = Path.Combine(_folder, "groups.json"), accounts = Path.Combine(_folder, "accounts.json");
        var faults = new System.Collections.Concurrent.ConcurrentQueue<Exception?>();
        var clients = Enumerable.Range(0, 4).Select(n => new Thread(() => faults.Enqueue(Record.Exception(() =>
        {
            var (some, one) = (new SavedGroupStore(groups), new SavedAccountStore(accounts));
            some.Load();
            for (int i = 0; i < 25; i++)
            {
                some.Save(Group($"{n}-{i}"));
                using var alone = EnbWholeFile.Alone(accounts);
                one.Load();
                one.Save([.. one.Accounts, new(Guid.NewGuid(), "a server", $"{n}-{i}", [])]);
            }
        })))).ToArray();
        foreach (var client in clients) client.Start();
        foreach (var client in clients) client.Join();
        Assert.All(faults, Assert.Null);
        var (all, them) = (new SavedGroupStore(groups), new SavedAccountStore(accounts));
        all.Load();
        them.Load();
        string[] expected = [.. Enumerable.Range(0, 100).Select(static i => $"{i / 25}-{i % 25}").Order(StringComparer.Ordinal)];
        Assert.Equal(expected, all.Groups.Select(static g => g.Name).Order(StringComparer.Ordinal));
        Assert.Equal(expected, them.Accounts.Select(static a => a.Login).Order(StringComparer.Ordinal));
        // One takes away what the other made meanwhile, and no more.
        var (first, second) = (new SavedGroupStore(groups), new SavedGroupStore(groups));
        first.Load();
        second.Save(Group("new"));
        first.Delete(first.Groups[0].Id);
        Assert.Equal(100, first.Groups.Length);
        Assert.Contains(first.Groups, static g => g.Name == "new");
    }

    /// <summary>The history of the chat grows at its end; whoever sees a new one sees its first lines in it.</summary>
    [Fact]
    public void AHistoryBeginsWithItsLines()
    {
        Directory.CreateDirectory(_folder);
        int empty = 0, seen = 0;
        for (uint who = 1; who <= 60; who++)
        {
            string path = Path.Combine(_folder, who + ".history.jsonl");
            var store = new EnbModernChatStore { HistoryPath = c => Path.Combine(_folder, c + ".history.jsonl") };
            store.SetCharacter(who, "Me");
            store.KeepHistory = true;
            store.StartSession();
            store.Add(0, "made up", null, false, null, false);
            var reader = new Thread(() =>
            {
                for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(30);)
                    if (new FileInfo(path) is { Exists: true } file)
                    {
                        if (file.Length == 0) empty++;
                        seen++;
                        return;
                    }
            });
            reader.Start();
            store.Update();
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(30)));
            reader.Join();
            store.Dispose();
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(30)));
            Assert.Contains("made up", File.ReadAllText(path));
        }

        Assert.Equal((0, 60), (empty, seen));
    }

    /// <summary>The process itself (StartupHook): it writes all of them again and again, and is ended in the middle, as the player does it with the task manager.</summary>
    internal static void End()
    {
        string folder = Environment.GetEnvironmentVariable("ENBNEXT_TEST_FOLDER")!;
        var all = s_all.Select(what => Of(what, folder)).ToArray();
        foreach (var (_, write) in all) write(0);
        new Thread(() =>
        {
            Thread.Sleep(Random.Shared.Next(100, 400));
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }).Start();
        for (int i = 1; ; i++) foreach (var (_, write) in all) write(i);
    }

    [Fact]
    public void AnEndInTheMiddleLeavesAWholeOne()
    {
        string[] paths = [.. s_all.Select(what => Of(what, _folder).Path)];
        for (int round = 0; round < 8; round++)
        {
            Assert.NotEqual(0, EnbCrashFileTests.Run("files", _folder).Exit);
            foreach (string path in paths)
            {
                string text = File.ReadAllText(path);
                Assert.True(text.Length != 0, Path.GetFileName(path) + " is empty");
                JsonDocument.Parse(text).Dispose();
                Assert.False(File.Exists(path + EnbWholeFile.Damaged));
            }
        }
    }

    // Who writes a file himself, and why that is right.
    private static readonly Dictionary<string, string> s_others = new()
    {
        ["EnbHostDump.cs"] = "a note beside a dump",
        ["EnbGameUpdate.cs"] = "what is fetched for the game, beside its place; what it notes goes through the one place",
        ["EnbUpdateLocks.cs"] = "files that are only held open",
        ["EnbHostReports.cs"] = "a report: made aside, then moved to those that wait",
        ["EnbHostSilentEnd.cs"] = "the mark of a process that runs",
        ["MultiboxPeer.cs"] = "the mark of a client that runs, and its lease",
        ["CefBrowserService.cs"] = "the lease of a folder of the browser",
        ["SessionDiagnosticLog.cs"] = "a log",
        ["EnbThumbnailFiles.cs"] = "pictures that can be made anew",
        ["AngleProgramCache.cs"] = "programs of the card that can be made anew",
        ["EnbUiLayoutProfiles.cs"] = "its lock; the layouts go through the one place",
        ["EnbRawFileClass.cs"] = "retail's own class; what the client writes with it goes to EnbPlayerFolder",
        ["DemoPackage.cs"] = "the installer unpacks the game: into a folder beside its place, which is put there when all in it is right",
        ["Download.cs"] = "what the installer fetches: beside its place, and put there when its checksum is right",
        ["SetupHost.cs"] = "the installer's lock, its log and an empty mark; a game that is taken over goes into a folder beside its place first",
        ["SetupLibraries.cs"] = "a library of the installer: made aside, and its checksum is looked at before it is loaded",
    };

    [Fact]
    public void NobodyElseWritesAFileOfThePlayers()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        var writes = new Regex(@"\bFile\.(WriteAll\w+|AppendAll\w+|Create|CreateText|OpenWrite)\(|\bFileMode\.(Create|Truncate|OpenOrCreate|Append)\b|new StreamWriter\(\s*[^)\s]*[pP]ath");
        foreach (string sample in new[] { "File.WriteAllText(path, x)", "File.Create(x)", "new FileStream(x, FileMode.Create, y)" }) Assert.Matches(writes, sample);
        Assert.DoesNotMatch(writes, "new FileStream(x, FileMode.CreateNew, y)");
        var found = Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(static f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && Path.GetFileName(f) != "EnbWholeFile.cs")
            .Where(f => writes.IsMatch(File.ReadAllText(f))).Select(static f => Path.GetFileName(f)).ToHashSet();
        Assert.Empty(found.Except(s_others.Keys)); // EnbWholeFile.Write, or a reason above
        Assert.Empty(s_others.Keys.Except(found));
    }
}
