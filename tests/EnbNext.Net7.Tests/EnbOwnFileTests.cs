using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Next's own files, shared by several clients, in a folder of the test.</summary>
public sealed class EnbOwnFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enb-own-file-" + Guid.NewGuid().ToString("N")), _path;
    private readonly List<string> _log = [];
    private static readonly EnbStartupPreferences Mine = new() { UiScale = 1.5, PlayStartupIntro = false, ModernMapX = 0.3, TexturePack = "mine", X = 10, Y = 10 };

    public EnbOwnFileTests() => _path = Path.Combine(Directory.CreateDirectory(_folder).FullName, "startup.json");

    public void Dispose() => Directory.Delete(_folder, true);

    private EnbStartupPreferencesFile Client() => new(_path, text => { lock (_log) _log.Add(text); }) { AtStart = TimeSpan.FromMilliseconds(60) };
    private EnbStartupPreferences There => JsonSerializer.Deserialize<EnbStartupPreferences>(File.ReadAllText(_path))!;
    private FileStream Hold() => new(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    [Fact]
    public void WhatWasNeverReadIsNeverWrittenAsAWhole()
    {
        Client().Write(Mine);
        var file = Client();
        EnbStartupPreferences read;
        using (Hold()) read = file.Read();
        Assert.Equal((new EnbStartupPreferences(), "Held"), (read, file.Found.ToString()));
        Assert.StartsWith("startup.json could not be read: ", Assert.Single(_log));
        Assert.True(file.Write(read with { X = 200, Y = 100 }));
        Assert.Equal(Mine with { X = 200, Y = 100 }, There);
    }

    /// <summary>The history of the chat is deleted when its option is off. A file of the options that says nothing does not say that.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("{ \"X\": 5")]
    [InlineData("{ \"QualityOfLife\": 5 }")]
    [InlineData("held")]
    public void AHistoryThatIsThereIsKeptWithoutTheFile(string file)
    {
        string history = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "modern-chat")).FullName, "someone.history.jsonl");
        bool isHeld = file == "held";
        if (isHeld) Client().Write(Mine with { QualityOfLife = new(ChatKeepHistory: true) });
        else if (file.Length != 0) File.WriteAllText(_path, file);
        Assert.NotEqual(true, isHeld ? null : Client().Read().QualityOfLife?.ChatKeepHistory);
        File.WriteAllText(history, "");
        var client = Client();
        EnbStartupPreferences read;
        using (isHeld ? Hold() : null) read = client.Read();
        Assert.True(read.QualityOfLife?.ChatKeepHistory);
        if (file.Contains("Quality")) return; // whole, with a value that is not understood: it stays as it is
        Assert.True(client.Write(read with { X = 200 }));
        Assert.Equal((200, true), (There.X, There.QualityOfLife!.ChatKeepHistory));
        Assert.True(client.Write(read with { X = 200, QualityOfLife = read.QualityOfLife! with { ChatKeepHistory = false } }));
        Assert.False(Client().Read().QualityOfLife!.ChatKeepHistory); // the player's own word counts
    }

    /// <summary>The choices of a part (Quality of Life, the graphics, Discord) that could not be read: one of them is changed, and the others stay in the file.</summary>
    [Fact]
    public void OneChoiceOfAPartThatWasNeverReadLeavesTheOthers()
    {
        var all = Mine with { QualityOfLife = new(LootAll: true, MapMarkers: true), EnhancedGraphics = new(true, true), DiscordPresence = new() { Enabled = true, IncludeCharacterName = true } };
        Client().Write(all);
        var file = Client();
        EnbStartupPreferences read;
        using (Hold()) read = file.Read();
        Assert.True(file.Write(read with { QualityOfLife = (read.QualityOfLife ?? new()) with { HideCorpses = true } }));
        Assert.Equal(all with { QualityOfLife = all.QualityOfLife with { HideCorpses = true } }, There);
    }

    [Fact]
    public void WhoNeverLookedWritesOnlyWhatHeWants()
    {
        Client().Write(Mine);
        Assert.True(Client().Write(new() { X = 5 }));
        Assert.Equal(Mine with { X = 5 }, There);
    }

    [Fact]
    public void WhatIsThereAlreadyCostsNothing()
    {
        var file = Client();
        file.Write(Mine);
        EnbAllocations.None(1000, () => Assert.True(file.Write(Mine)));
    }

    [Fact]
    public void AHeldFileIsWaitedFor()
    {
        Client().Write(Mine);
        var file = Client();
        file.AtStart = TimeSpan.FromSeconds(30);
        var hold = Hold();
        var other = new Thread(() => { Thread.Sleep(200); hold.Dispose(); });
        other.Start();
        Assert.Equal(Mine, file.Read());
        other.Join();
        Assert.Empty(_log);
    }

    [Fact]
    public void InPlayAHeldFileKeepsAFrameForAMomentAndTheNextWriteBringsAll()
    {
        Client().Write(Mine);
        var file = Client();
        file.Read();
        using (Hold())
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            Assert.False(file.Write(Mine with { X = 1 }));
            Assert.False(file.Write(Mine with { X = 2, UiScale = 2 }));
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(3));
            Assert.StartsWith("startup.json could not be saved: ", Assert.Single(_log)); // told once
        }
        Assert.True(file.Write(Mine with { X = 2, UiScale = 2 }));
        Assert.Equal(Mine with { X = 2, UiScale = 2 }, There);
        using (Hold()) Assert.False(file.Write(Mine));
        Assert.Equal(2, _log.Count); // it had gone meanwhile
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void TwoClientsDoNotTakeEachOthersChoicesAway()
    {
        var (a, b) = (Client(), Client());
        a.Write(Mine);
        var (hasA, hasB) = (a.Read(), b.Read());
        Assert.True(a.Write(hasA = hasA with { UiScale = 2, QualityOfLife = new() }));
        Assert.True(b.Write(hasB = hasB with { TexturePack = null, X = 77 }));
        Assert.True(a.Write(hasA with { Y = 5 }));
        Assert.Equal(Mine with { UiScale = 2, QualityOfLife = new(), TexturePack = null, X = 77, Y = 5 }, There);
        Assert.True(b.Write(hasB with { X = 10 })); // back to what it was at first is a change too
        Assert.Equal(10, There.X);
        Assert.Empty(_log);
    }

    [Fact]
    public void ManyAtOnceLoseNothing()
    {
        Client().Write(Mine);
        int lost = 0, over = 0;
        var writers = Enumerable.Range(0, 3).Select(n => new Thread(() =>
        {
            var file = Client();
            file.InPlay = TimeSpan.FromSeconds(20);
            var has = file.Read();
            for (int i = 1; i <= 60; i++) if (!file.Write(has = n switch { 0 => has with { X = i }, 1 => has with { Y = i }, _ => has with { DisplayWidth = i } })) Interlocked.Increment(ref lost);
            Interlocked.Increment(ref over);
        })).ToArray();
        var readers = Enumerable.Range(0, 3).Select(_ => new Thread(() =>
        {
            while (Volatile.Read(ref over) < 3)
            {
                var file = Client();
                file.AtStart = TimeSpan.FromSeconds(20);
                if (file.Read().TexturePack != "mine") Interlocked.Increment(ref lost);
                Thread.Sleep(1);
            }
        })).ToArray();
        foreach (var t in (Thread[])[.. writers, .. readers]) t.Start();
        foreach (var t in (Thread[])[.. writers, .. readers]) t.Join();
        Assert.Equal((0, Mine with { X = 60, Y = 60, DisplayWidth = 60 }), (lost, There));
        Assert.Empty(_log);
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    /// <summary>Another program knows nothing of the mutex.</summary>
    [Fact]
    public void WhatComesInTheLastMomentIsReadFirst()
    {
        var file = Client();
        file.Write(Mine);
        int times = 0;
        file.Replacing = () => { if (++times == 1) File.WriteAllText(_path, JsonSerializer.Serialize(Mine with { TexturePack = "of another" })); };
        Assert.True(file.Write(Mine with { X = 3 }));
        Assert.Equal((2, Mine with { TexturePack = "of another", X = 3 }), (times, There));
        file.Replacing = () => File.WriteAllText(_path, JsonSerializer.Serialize(Mine with { Server = new string('s', ++times) }));
        Assert.False(file.Write(Mine with { X = 4 }));
        Assert.Equal(7, times);
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("{ \"X\": ")]
    [InlineData("[1]")]
    [InlineData("null")]
    public void ADamagedFileIsPutAsideAndWrittenAnew(string text)
    {
        File.WriteAllText(_path, text);
        var file = Client();
        Assert.Equal((new EnbStartupPreferences(), "Damaged"), (file.Read(), file.Found.ToString()));
        Assert.Single(_log);
        Assert.True(file.Write(Mine));
        Assert.Equal((Mine, text), (There, File.ReadAllText(_path + ".damaged")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\0\0\0\0")] // what a lost write leaves
    public void WhereNothingIsAllIsWritten(string? text)
    {
        if (text != null) File.WriteAllText(_path, text);
        var file = Client();
        Assert.Equal((new EnbStartupPreferences(), "NotThere"), (file.Read(), file.Found.ToString()));
        Assert.True(file.Write(new()));
        Assert.Equal(text != null, File.Exists(_path)); // nothing to say yet
        Assert.True(file.Write(Mine));
        Assert.Equal(Mine, There);
        Assert.Empty(_log);
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    /// <summary>A newer Next has values this one does not know, or has them in another form.</summary>
    [Fact]
    public void WhatThisClientDoesNotUnderstandStays()
    {
        File.WriteAllText(_path, "\uFEFF{\"UiScale\":\"large\",\"Newer\":{\"a\":[1]},\"X\":1}", new System.Text.UTF8Encoding(false));
        var file = Client();
        var read = file.Read();
        Assert.Equal((new EnbStartupPreferences(), "Whole"), (read, file.Found.ToString()));
        Assert.Single(_log);
        Assert.True(file.Write(read with { X = 9 }));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("{\"UiScale\":\"large\",\"Newer\":{\"a\":[1]},\"X\":9}"), JsonNode.Parse(File.ReadAllText(_path))));
    }

    [Theory]
    // objects
    [InlineData("""{"a":1,"b":{"c":1,"d":1}}""", """{"a":1,"b":{"c":2,"d":1}}""", """{"a":5,"b":{"c":1,"d":6},"e":7}""", """{"a":5,"b":{"c":2,"d":6},"e":7}""")]
    [InlineData("""{"a":1,"b":1}""", """{"b":1,"c":null}""", """{"a":1,"b":2}""", """{"b":2,"c":null}""")]
    [InlineData("""{"a":null}""", """{"a":{"x":1}}""", """{"a":{"y":2}}""", """{"a":{"y":2,"x":1}}""")]
    [InlineData("""{"a":{"x":1}}""", """{"a":null}""", """{"a":{"x":1,"y":2}}""", """{"a":null}""")]
    [InlineData("""{"a":1}""", """{"a":2}""", """{}""", """{"a":2}""")]
    [InlineData("""{"a":[1]}""", """{"a":[1,2]}""", """{"a":[3]}""", """{"a":[1,2]}""")] // no things with an Id: the last one that is written stays
    [InlineData("""{}""", """{"a":{"x":1}}""", """{"a":{"y":2}}""", """{"a":{"y":2,"x":1}}""")]
    [InlineData("""[{"Id":1,"n":1}]""", """[{"Id":1,"n":1},{"Id":4}]""", """[{"Id":1,"n":2}]""", """[{"Id":1,"n":2},{"Id":4}]""")]
    // things with an Id: changed, new, taken away, by this one and by another one
    [InlineData("""[{"Id":1,"n":1},{"Id":2,"n":1},{"Id":3,"n":1}]""", """[{"Id":1,"n":2},{"Id":3,"n":1},{"Id":4,"n":1}]""", """[{"Id":1,"n":1,"m":1},{"Id":2,"n":1},{"Id":5,"n":1}]""", """[{"Id":1,"n":2,"m":1},{"Id":5,"n":1},{"Id":4,"n":1}]""")]
    [InlineData("""[{"Id":1,"n":1}]""", """[{"Id":1,"n":2}]""", """[]""", """[{"Id":1,"n":2}]""")] // the other one took away what this one changed: it is there again
    [InlineData("""null""", """[{"Id":1}]""", """[{"Id":2}]""", """[{"Id":2},{"Id":1}]""")]
    [InlineData("""[]""", """[{"Id":1},{"Id":1}]""", """[{"Id":2}]""", """[{"Id":1},{"Id":1}]""")]
    [InlineData("""[]""", """[{"Id":1}]""", """[3]""", """[{"Id":1}]""")]
    [InlineData("""[3]""", """[{"Id":1}]""", """[{"Id":2}]""", """[{"Id":1}]""")]
    public void OnlyWhatWasChangedGoesIn(string from, string mine, string now, string expected)
    {
        var there = JsonNode.Parse(now);
        Assert.Equal(JsonNode.Parse(expected)!.ToJsonString(), EnbOwnFile<object>.Merge(JsonNode.Parse(from), JsonNode.Parse(mine), there)!.ToJsonString());
        Assert.Equal(JsonNode.Parse(now)!.ToJsonString(), there!.ToJsonString());
    }

    private sealed record Thing(Guid Id, string Name);

    [Fact]
    public void AListOfThingsIsAFileToo()
    {
        var (one, two, three) = (new Thing(Guid.NewGuid(), "one"), new Thing(Guid.NewGuid(), "two"), new Thing(Guid.NewGuid(), "three"));
        EnbOwnFile<Thing[]> Things() => new(_path, () => [], _log.Add, new() { WriteIndented = true });
        var (a, b) = (Things(), Things());
        Assert.True(a.Write([one])); // without a reading before it
        Assert.Equal([one], b.Read());
        Assert.True(a.Write([one, two]));
        Assert.True(b.Write([one with { Name = "1" }, three]));
        Assert.Equal([one with { Name = "1" }, two, three], Things().Read());
        Assert.Contains("\n", File.ReadAllText(_path));
        var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_path, stamp);
        Assert.True(a.Write([one, two])); // another list with the same in it
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(_path));
        Assert.Empty(_log);
    }
}
