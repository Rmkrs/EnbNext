using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>A file of the player's that somebody holds when the client wants it (for longer than it waits, 5 seconds): nothing in it is lost, whatever he changes meanwhile, and what is in it holds as soon as it can be read. His keys and his window: NextKeysTests, NextDisplayScopeTests.</summary>
public sealed class NextHeldFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-held-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<string> _log = [];

    public void Dispose() => Directory.Delete(_root, true);

    private void Log(string line) { lock (_log) _log.Add(line); }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HisFilesAreReadLater(bool changes)
    {
        string character = EnbCharacterInterfaceSettings.PathFor(7, 9, Path.Combine(_root, "characters")), multibox = NextMultiboxFile.PathFor(_root, "s", "l", 5);
        string markers = Path.Combine(_root, "map-markers.json"), tracker = Path.Combine(_root, "mission-tracker.json");
        var layout = Guid.NewGuid();
        var note = new EnbMapNote(Guid.NewGuid(), 3, "Somewhere", new Vector3(1, 2, 3), "One");
        (string Path, string Text)[] files =
        [
            (character, "{\"RoutePlanner\":true,\"AutoPilot\":true,\"Newer\":1}"),
            (multibox, "{\"Enabled\":true,\"EnableDamageMeter\":true,\"ShortcutButtons\":7,\"Newer\":1}"),
            (markers, JsonSerializer.Serialize(new { Notes = new[] { note }, Active = (object?)null }, new JsonSerializerOptions { IncludeFields = true })),
            (tracker, "{\"5\":[1,2],\"6\":[9]}"),
        ];
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
        }

        using var his = new NextCharacterFile(_root, Log);
        using var box = new NextMultiboxFile(_root, Log);
        NextMarkerFile notes = null!;
        NextTrackerFile missions = null!;
        bool told = false;
        void Step()
        {
            told |= his.Step();
            box.Step();
            notes.Step();
            missions.Step();
            Thread.Sleep(5);
        }

        var held = files.Select(f => File.Open(f.Path, FileMode.Open, FileAccess.Read, FileShare.None)).ToArray();
        try
        {
            // Each waits for its own file.
            Parallel.Invoke(new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => his.Begin(7, 9), () => box.Begin("s", "l", 5), () => notes = new(_root, Log), () => missions = new(_root, Log));
            Assert.Equal((false, false, 0, 0), (his.Now.RoutePlanner, box.Now.Enabled, notes.Book.Notes.Count, missions.Book.Characters.Count));
            Assert.Equal(4, _log.Count);
            if (changes)
            {
                his.Keep(layout);
                box.Keep(box.Now with { ShortcutButtons = 9 });
                notes.Book.Add(4, "Elsewhere", default, "Two");
                missions.Book.Of(5, true)!.AddRange([2, 3]);
                missions.Book.Changed!();
            }

            for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.2);) Step();
            Assert.False(told);
        }
        finally
        {
            foreach (var one in held) one.Dispose();
        }

        foreach (var (path, text) in files) Assert.Equal(text, File.ReadAllText(path));
        for (var since = Stopwatch.StartNew(); !(told && box.Now.Enabled && notes.Book.Notes.Count == (changes ? 2 : 1) && missions.Book.Characters.Count == 2); Step()) Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), "nothing was read again");
        Assert.Equal((true, true, changes ? layout : default), (his.Now.RoutePlanner, his.Now.AutoPilot, his.Now.LayoutProfile));
        Assert.Equal((true, changes ? 9 : 7), (box.Now.EnableDamageMeter, box.Now.ShortcutButtons));
        Assert.Contains(note, notes.Book.Notes);
        Assert.Equal((changes ? [1, 2, 3] : new List<int> { 1, 2 }, [9]), (missions.Book.Of(5)!, missions.Book.Of(6)!), new Lists());

        // On the disk too, with what only a newer client knows; and from here on each file is as any other: a change goes in, and nothing is told again.
        told = false;
        his.Keep(false, true);
        missions.Book.Of(6)!.Clear();
        missions.Book.Changed!();
        his.Finish(TimeSpan.FromSeconds(30));
        box.Finish(TimeSpan.FromSeconds(30));
        notes.Finish(TimeSpan.FromSeconds(30));
        missions.Finish(TimeSpan.FromSeconds(30));
        for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.2);) Step();
        Assert.False(told);
        var its = JsonNode.Parse(File.ReadAllText(character))!;
        Assert.Equal((false, true, 1), ((bool)its["RoutePlanner"]!, (bool)its["AutoPilot"]!, (int)its["Newer"]!));
        its = JsonNode.Parse(File.ReadAllText(multibox))!;
        Assert.Equal((true, true, changes ? 9 : 7, 1), ((bool)its["Enabled"]!, (bool)its["EnableDamageMeter"]!, (int)its["ShortcutButtons"]!, (int)its["Newer"]!));
        Assert.Equal(changes ? 2 : 1, JsonNode.Parse(File.ReadAllText(markers))!["Notes"]!.AsArray().Count);
        Assert.Equal(changes ? "{\"5\":[1,2,3],\"6\":[]}" : "{\"5\":[1,2],\"6\":[]}", JsonNode.Parse(File.ReadAllText(tracker))!.ToJsonString());
    }

    private sealed class Lists : IEqualityComparer<(List<int>, List<int>)>
    {
        public bool Equals((List<int>, List<int>) a, (List<int>, List<int>) b) => a.Item1.SequenceEqual(b.Item1) && a.Item2.SequenceEqual(b.Item2);
        public int GetHashCode((List<int>, List<int>) all) => 0;
    }

    /// <summary>One set for all characters, and his file is held when he comes: as soon as it is free he has theirs, though no file has changed.</summary>
    [Fact]
    public void WhatIsForAllIsTakenLater()
    {
        string character = EnbCharacterInterfaceSettings.PathFor(7, 9, Path.Combine(_root, "characters")), all = Path.Combine(_root, "all-characters", "navigation.json"), scopes = Path.Combine(_root, "settings-scopes.json");
        foreach (var (path, text) in new[] { (character, "{\"RoutePlanner\":false}"), (all, "{\"RoutePlanner\":true}"), (scopes, "{\"Navigation\":true}") })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
        }

        using var his = new NextCharacterFile(_root, Log);
        using (File.Open(character, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            his.Begin(7, 9);
            for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.2); Thread.Sleep(5)) Assert.False(his.Step());
        }

        for (var since = Stopwatch.StartNew(); !his.Now.RoutePlanner; Thread.Sleep(5))
        {
            his.Step();
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), "it is not taken");
        }

        Assert.Equal(("{\"RoutePlanner\":true}", "{\"RoutePlanner\":true}"), (File.ReadAllText(character), File.ReadAllText(all)));
    }
}
