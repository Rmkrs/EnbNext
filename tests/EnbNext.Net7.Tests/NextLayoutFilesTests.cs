using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The file of the layouts (ui-layouts.json), with several clients of the player at it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextLayoutFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-layouts-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<string> _told = [];

    public void Dispose() => Directory.Delete(_root, true);

    private string File_ => Path.Combine(_root, "ui-layouts.json");

    /// <summary>One client: the layouts as it has them, its file, and which profile its character has.</summary>
    private sealed class One : IDisposable
    {
        public readonly EnbUiLayoutProfiles Layout = new(null);
        public readonly NextLayoutFile File;
        public Guid Chosen;

        public One(string root, List<string> told, Guid chosen = default)
        {
            Chosen = chosen;
            File = new(root, told.Add);
            Layout.SetContext(false, new(1280, 960));
            Open();
        }

        public void Open() => Layout.OpenStore(File, Chosen, id => Chosen = id);

        public Guid Make(string name, params (EnbUiGroup Part, EnbUiPlacement At)[] places)
        {
            Layout.Begin();
            Layout.Create(name, false);
            foreach (var (part, at) in places) Layout.Set(part, at);
            Assert.True(Layout.Save(), Layout.Error);
            return Chosen;
        }

        public void Dispose() => File.Dispose();
    }

    private static readonly EnbUiPlacement s_a = new(.1, .2, 1.5), s_b = new(-.1, .05, .75), s_c = new(.3, 0, 2);

    /// <summary>What was written is read whole; a value and a part that only a newer client knows stay, and so does the choice that stands in the file.</summary>
    [Fact]
    public void TodaysFileIsReadAndWrittenBack()
    {
        var today = new EnbUiLayoutProfiles(File_);
        today.Begin();
        today.Create("One", false);
        foreach (var part in Enum.GetValues<EnbUiGroup>()) if (part != EnbUiGroup.None) today.Set(part, new(.01 * (int)part, -.02, 1 + .02 * (int)part));
        today.SetContext(true, new(1280, 960));
        today.Set(EnbUiGroup.Chat, s_b);
        today.SetOption("TargetFrame/Verbs=150", true);
        Assert.True(today.Save(), today.Error);
        var (id, was) = (today.Selected!.Id, JsonNode.Parse(File.ReadAllText(File_))!.AsObject());
        was["Newer"] = "stays";
        was["Profiles"]![0]!["Colour"] = 7;
        was["Profiles"]![0]!["Space"]!["HoloDeck"] = JsonNode.Parse("{\"X\":1,\"Y\":2,\"Scale\":3}");
        was["Profiles"]![0]!["Space"]!["5"] = JsonNode.Parse("{\"X\":4,\"Y\":5,\"Scale\":1}"); // no name of a part
        File.WriteAllText(File_, was.ToJsonString());

        using var here = new One(_root, _told, id);
        Assert.Null(here.Layout.Error);
        Assert.True(here.Layout.Option("TargetFrame/Verbs=150"));
        foreach (var part in Enum.GetValues<EnbUiGroup>()) if (part is not (EnbUiGroup.None or EnbUiGroup.ModernChat)) Assert.Equal((part, new EnbUiPlacement(.01 * (int)part, -.02, 1 + .02 * (int)part)), (part, here.Layout.Placement(part)));
        here.Layout.SetContext(true, new(1280, 960));
        Assert.Equal(s_b, here.Layout.Placement(EnbUiGroup.Chat));
        here.Layout.Begin();
        here.Layout.Set(EnbUiGroup.Chat, s_c);
        Assert.True(here.Layout.Save(), here.Layout.Error);
        Assert.Equal(s_c, here.Layout.Placement(EnbUiGroup.Chat));

        // One value is another; everything else is as it was.
        var now = JsonNode.Parse(File.ReadAllText(File_))!;
        Assert.Equal(2.0, (double)now["Profiles"]![0]!["Docked"]!["Chat"]!["Scale"]!);
        was["Profiles"]![0]!["Docked"]!["Chat"] = now["Profiles"]![0]!["Docked"]!["Chat"]!.DeepClone();
        Assert.True(JsonNode.DeepEquals(was, now), now.ToJsonString());
        Assert.Empty(_told);

        foreach (string unknown in new[] { "HoloDeck", "5" }) ((JsonObject)now["Profiles"]![0]!["Space"]!).Remove(unknown); // which older versions do not read
        File.WriteAllText(File_, now.ToJsonString());
        var after = new EnbUiLayoutProfiles(File_);
        Assert.Null(after.Error);
        after.SetContext(true, new(1280, 960));
        after.Begin();
        after.Select(id);
        Assert.Equal(s_c, after.Placement(EnbUiGroup.Chat));
    }

    /// <summary>Two clients at once: each one's profiles stay, a part that each has moved in the same profile too; what one takes away is away for the other, and what the other made meanwhile is not; the same name twice is refused and nothing is lost.</summary>
    [Fact]
    public void TwoClientsAtOnce()
    {
        using var a = new One(_root, _told);
        using var b = new One(_root, _told);
        a.Layout.Begin();
        b.Layout.Begin();
        a.Layout.Create("Mine", false);
        a.Layout.Set(EnbUiGroup.Chat, s_a);
        b.Layout.Create("Yours", false);
        b.Layout.Set(EnbUiGroup.Chat, s_b);
        Assert.True(a.Layout.Save() && b.Layout.Save());
        Assert.Equal(["Mine", "Yours"], b.Layout.Document.Profiles.Select(static p => p.Name));
        Assert.Equal((s_b, b.Layout.Selected!.Id), (b.Layout.Placement(EnbUiGroup.Chat), b.Chosen));

        // The same profile, another part each.
        a.Open();
        Assert.Equal(2, a.Layout.Document.Profiles.Count);
        a.Layout.Begin();
        b.Layout.Begin();
        b.Layout.Select(a.Chosen);
        a.Layout.Set(EnbUiGroup.Group, s_c);
        b.Layout.Set(EnbUiGroup.Map, s_b);
        Assert.True(a.Layout.Save() && b.Layout.Save());
        a.Open();
        Assert.Equal((s_a, s_c, s_b), (a.Layout.Placement(EnbUiGroup.Chat), a.Layout.Placement(EnbUiGroup.Group), a.Layout.Placement(EnbUiGroup.Map)));

        // The same name.
        a.Layout.Begin();
        b.Layout.Begin();
        a.Layout.Create("Third", false);
        b.Layout.Create("third", false);
        b.Layout.Set(EnbUiGroup.Chat, s_c);
        Assert.True(a.Layout.Save());
        byte[] before = File.ReadAllBytes(File_);
        Assert.False(b.Layout.Save());
        Assert.True(b.Layout.Editing && b.Layout.Placement(EnbUiGroup.Chat) == s_c && b.Layout.Error!.Contains("third", StringComparison.Ordinal));
        Assert.Equal(before, File.ReadAllBytes(File_));
        b.Layout.Rename("Fourth");
        Assert.True(b.Layout.Save(), b.Layout.Error);

        // One is taken away here, one was made there meanwhile. The editor begins with what is there now, and a name that was given back is free.
        a.Layout.Begin();
        Assert.Contains(a.Layout.Document.Profiles, static p => p.Name == "Fourth");
        a.Layout.Select(a.Layout.Document.Profiles.Single(static p => p.Name == "Fourth").Id);
        a.Layout.Delete();
        a.Layout.Create("Fourth", false);
        Assert.True(a.Layout.Save(), a.Layout.Error);
        a.Layout.Begin();
        a.Layout.Select(a.Layout.Document.Profiles.Single(static p => p.Name == "Third").Id);
        a.Layout.Delete();
        b.Make("Fifth");
        Assert.True(a.Layout.Save(), a.Layout.Error);
        Assert.Equal(["Mine", "Yours", "Fourth", "Fifth"], new EnbUiLayoutProfiles(File_).Document.Profiles.Select(static p => p.Name));
        Assert.True(a.Layout.Locked && a.Chosen == default);
    }

    /// <summary>A file that is held: the layouts stay as they are, what is saved stays in the editor, and it goes when the file is free. A damaged one is kept beside the new one.</summary>
    [Fact]
    public void AHeldOneAndADamagedOne()
    {
        using var a = new One(_root, _told);
        a.Make("Mine", (EnbUiGroup.Chat, s_a));
        File.SetLastWriteTimeUtc(File_, DateTime.UtcNow.AddMinutes(-5));
        for (var quiet = System.Diagnostics.Stopwatch.StartNew(); quiet.Elapsed < TimeSpan.FromSeconds(1.5); Thread.Sleep(20)) if (a.File.Step()) quiet.Restart(); // the file alone gives no reason to look
        using (File.Open(File_, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            a.Open();
            Assert.Equal(s_a, a.Layout.Placement(EnbUiGroup.Chat));
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !a.File.Step(); Thread.Sleep(20)) Assert.True(since.Elapsed < TimeSpan.FromSeconds(30));
            a.Layout.Begin();
            a.Layout.Set(EnbUiGroup.Chat, s_b);
            Assert.False(a.Layout.Save());
            Assert.True(a.Layout.Editing && a.Layout.Placement(EnbUiGroup.Chat) == s_b && a.Layout.Error is not null);
        }

        Assert.True(a.Layout.Save(), a.Layout.Error);
        Assert.Equal(s_b, a.Layout.Placement(EnbUiGroup.Chat));
        const string broken = "{\"Version\":1,\"Profiles\":[{";
        File.WriteAllText(File_, broken);
        using var b = new One(_root, _told, a.Chosen);
        Assert.True(b.Layout.Locked);
        b.Make("New");
        Assert.Equal(broken, File.ReadAllText(File_ + ".damaged"));
        Assert.Single(new EnbUiLayoutProfiles(File_).Document.Profiles);
    }

    /// <summary>In the whole client: what another client saves holds here within a second, though not while the player edits; a quiet frame looks at nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherClientSaves() => EnbHostLoopTests.Alone(server =>
    {
        Guid mine = default;
        using var client = new Whole(_root, server, before: client =>
        {
            using var other = new One(client.Folder, _told);
            mine = other.Make("Mine", (EnbUiGroup.DamageMeter, s_a));
            File.WriteAllText(Path.Combine(client.Folder, "settings-scopes.json"), "{\"Navigation\":true}");
            Directory.CreateDirectory(Path.Combine(client.Folder, "all-characters"));
            File.WriteAllText(Path.Combine(client.Folder, "all-characters", "navigation.json"), "{\"LayoutProfile\":\"" + mine + "\"}");
        });
        client.Login();
        client.Enter();
        var layout = client.Own.Things!.Desk.Layout!;
        client.Until(() => layout.Placement(EnbUiGroup.DamageMeter) == s_a, "his profile");
        using var today = new One(client.Folder, _told, mine);
        void Moves(EnbUiPlacement to)
        {
            today.Open();
            today.Layout.Begin();
            today.Layout.Set(EnbUiGroup.DamageMeter, to);
            Assert.True(today.Layout.Save(), today.Layout.Error);
        }

        Moves(s_b);
        client.Until(() => layout.Placement(EnbUiGroup.DamageMeter) == s_b, "what the other one saved");
        Assert.True(client.Own.Things.Editor.Begin());
        layout.Set(EnbUiGroup.Map, s_c);
        Moves(s_c);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.5);) Assert.True(client.Host.Turn());
        // Another client gives all characters another profile meanwhile: it waits too.
        string character = Path.Combine(client.Folder, "all-characters", "navigation.json"), his = File.ReadAllText(character);
        File.WriteAllText(character, "{\"LayoutProfile\":\"" + default(Guid) + "\"}");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.5);) Assert.True(client.Host.Turn());
        Assert.True(layout.Editing && layout.Placement(EnbUiGroup.DamageMeter) == s_b && layout.Placement(EnbUiGroup.Map) == s_c);
        Assert.DoesNotContain(client.Told, static line => line.Contains("profile storage", StringComparison.Ordinal)); // the editor has it, and nobody else tried
        File.WriteAllText(character, his);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.5);) Assert.True(client.Host.Turn());
        Assert.True(layout.Save(), layout.Error);
        Assert.Equal((s_c, s_c), (layout.Placement(EnbUiGroup.DamageMeter), layout.Placement(EnbUiGroup.Map))); // both moved something, and both hold

        // He gives up what he did: then he sees what was saved long before.
        Assert.True(client.Host.Turn()); // the window goes
        Assert.True(client.Own.Things.Editor.Begin());
        Moves(s_a);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(5);) Assert.True(client.Host.Turn());
        Assert.Equal(s_c, layout.Placement(EnbUiGroup.DamageMeter));
        layout.Cancel();
        client.Until(() => layout.Placement(EnbUiGroup.DamageMeter) == s_a, "what was saved while he edited");
        Moves(s_c);
        client.Until(() => layout.Placement(EnbUiGroup.DamageMeter) == s_c, "the last one");

        // The file goes, and comes again: Default, and then his profile again, for that is still his choice.
        string file = Path.Combine(client.Folder, "ui-layouts.json"), text = File.ReadAllText(file);
        File.Delete(file);
        client.Until(() => layout.Locked, "Default");
        File.WriteAllText(file, text);
        client.Until(() => layout.Placement(EnbUiGroup.DamageMeter) == s_c, "his profile again");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(5);) Assert.True(client.Host.Turn()); // a file is looked at again for some seconds behind a change
        int revision = layout.Revision;
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(2.5);) Assert.True(client.Host.Turn());
        Assert.Equal(revision, layout.Revision);
    });
}
