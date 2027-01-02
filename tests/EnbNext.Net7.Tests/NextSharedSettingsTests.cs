using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The four sections of the settings that are one set for all characters or each character's own, in the whole client, and the options that all characters share anyway.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextSharedSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-shared-settings-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, true);

    // Another client writes it, as they all do.
    internal static void Write(string path, string text)
    {
        File.WriteAllText(path + ".other", text);
        for (int i = 0; ; i++)
            try
            {
                File.Move(path + ".other", path, true);
                return;
            }
            catch (IOException) when (i < 200) { Thread.Sleep(5); }
    }

    internal static string Text(string path)
    {
        for (int i = 0; ; i++)
            try { return File.ReadAllText(path, System.Text.Encoding.Latin1); }
            catch (IOException) when (i < 200) { Thread.Sleep(5); }
    }

    private static string Ini(string warp) => $"[BOOL-000]\nOptionName=Camera_Warp\nOptionValue={warp}\n\n";

    /// <summary>Each of the four: set for all it begins as he has it, and he is told; what another client changes comes to him; each its own again, it does not. One does not touch the others.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachSectionIsSetAndTaken() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        client.Login();
        string[] sections = ["game", "navigation", "multibox", "chat"];
        Assert.All(sections, s => Assert.Null(client.Own.IsForAll(s))); // nobody plays
        client.Own.SetForAll("chat", true);
        client.Enter();
        var (own, session) = (client.Own, client.Host.Session!);
        var things = own.Things!;
        string all = Path.Combine(client.Folder, "all-characters"), scopes = Path.Combine(client.Folder, "settings-scopes.json");
        Assert.False(File.Exists(scopes) || Directory.Exists(all));
        Assert.Null(own.IsForAll("else"));
        own.SetForAll("else", true);

        // What he has.
        own.Options.Keep(own.Options.Kept with { RoutePlanner = true, Multibox = own.Options.Kept.Multibox with { SharedHarvest = true } });
        things.Modern!.Chat.NewTab(0);
        int tabs = things.Modern.Chat.Tabs.Count;
        session.Options!.FindBoolean("Camera_Warp"u8)->Value = 1;
        session.Options.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
        var names = new[] { "Game options", "Navigation and UI layout", "Multibox settings", "Chat tabs" };
        string[] files = [Path.Combine(all, "game-options.ini"), Path.Combine(all, "navigation.json"), Path.Combine(all, "multibox.json"), Path.Combine(all, "chat-tabs.json")];
        int Said(string words)
        {
            int count = 0;
            for (long i = own.Lines.First; i < own.Lines.End; i++) if (own.Lines[i].Text.ToString().Contains(words, StringComparison.Ordinal)) count++;
            return count;
        }

        void For(double seconds)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(seconds);) Assert.True(client.Host.Turn());
        }

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal((sections[i], false), (sections[i], own.IsForAll(sections[i])));
            own.SetForAll(sections[i], true);
            own.SetForAll(sections[i], true); // it is so already
            Assert.Equal(new SettingsScopes(true, i > 0, i > 1, i > 2), SettingsScopes.Read(scopes));
            Assert.True(File.Exists(files[i]), files[i]);
            For(1.2);
            Assert.Equal((sections[i], true, 1), (sections[i], own.IsForAll(sections[i]), Said(names[i] + " are now the same for all your characters.")));
        }

        Assert.Matches("OptionName=Camera_Warp\\s+OptionValue=(yes|1)", Text(files[0]));
        Assert.True((bool)JsonNode.Parse(Text(files[1]))!["RoutePlanner"]! && (bool)JsonNode.Parse(Text(files[2]))!["SharedHarvest"]!);
        Assert.Equal(tabs, JsonNode.Parse(Text(files[3]))!["Tabs"]!.AsArray().Count);

        // Another client.
        Write(files[0], Ini("no"));
        Write(files[1], "{\"RoutePlanner\":false,\"AutoPilot\":true}");
        Write(files[2], "{\"Enabled\":true,\"SharedHarvest\":false,\"FollowLeaderFire\":true}");
        Write(files[3], "{\"Tabs\":[{\"Name\":\"Only\",\"Kinds\":[\"Say\"]}],\"Active\":0}");
        client.Until(() => !session.Options.GetBoolean("Camera_Warp"u8) && !own.Options.Kept.RoutePlanner && own.Options.Kept.Multibox.FollowLeaderFire && things.Modern.Chat.Tabs.Count == 1, "what the other one changed");
        Assert.Equal("Only", things.Modern.Chat.Tabs[0].Name);
        Assert.False(own.Options.Kept.Multibox.SharedHarvest);

        // What he changes goes to them.
        things.Modern.Chat.NewTab(0);
        client.Until(() => JsonNode.Parse(Text(files[3]))!["Tabs"]!.AsArray().Count == 2, "his tab");

        // Each its own again: what he has stays, and theirs does not come any more.
        for (int i = 0; i < 4; i++)
        {
            own.SetForAll(sections[i], false);
            Assert.Equal((sections[i], false), (sections[i], own.IsForAll(sections[i])));
            Assert.Equal((sections[i], 1), (sections[i], Said(names[i] + " are now each character's own again.")));
        }

        Assert.Equal(new SettingsScopes(), SettingsScopes.Read(scopes));
        Write(files[0], Ini("yes"));
        Write(files[1], "{\"RoutePlanner\":true}");
        Write(files[2], "{\"Enabled\":true}");
        Write(files[3], "{\"Tabs\":[{\"Name\":\"Other\",\"Kinds\":[\"Say\"]}],\"Active\":0}");
        For(2.5);
        Assert.False(session.Options.GetBoolean("Camera_Warp"u8) || own.Options.Kept.RoutePlanner || !own.Options.Kept.Multibox.FollowLeaderFire);
        Assert.Equal(2, things.Modern.Chat.Tabs.Count);

        // Another client switches it, off and on again, and meanwhile both had their own: what stands for all then comes to him, and his do not go over it.
        own.SetForAll("chat", true);
        For(1.2);
        Write(scopes, "{}");
        client.Until(() => own.IsForAll("chat") == false, "the other one has switched it off");
        things.Modern.Chat.NewTab(0);
        Write(files[3], "{\"Tabs\":[{\"Name\":\"Else\",\"Kinds\":[\"Say\"]}],\"Active\":0}");
        For(1.2);
        Assert.Equal(3, things.Modern.Chat.Tabs.Count);
        Write(scopes, "{\"ChatTabs\":true}");
        client.Until(() => things.Modern.Chat.Tabs is [{ Name: "Else" }], "and on again");
        own.SetForAll("chat", false);
        things.Modern.Chat.NewTab(0);

        // It cannot be written: it is as it was, and he is not told that it is done.
        using (File.Open(scopes, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            own.SetForAll("chat", true);
            Assert.False(own.IsForAll("chat"));
        }

        Assert.Equal(2, Said("Chat tabs are now the same for all your characters."));

        // The next session begins with the tabs of all, and the last thing he does in this one goes there.
        own.SetForAll("chat", true);
        things.Modern.Chat.NewTab(0);
        Assert.True(session.OwnCommands!.Run("/reconnect"u8));
        client.Until(() => client.Own.Things is null, "the end of the session");
        Assert.Equal(3, JsonNode.Parse(Text(files[3]))!["Tabs"]!.AsArray().Count);
        Write(files[3], "{\"Tabs\":[{\"Name\":\"New\",\"Kinds\":[\"Say\"]}],\"Active\":0}");
        client.Until(() => client.Own.Things?.Modern is not null, "the next one");
        Assert.Equal("New", Assert.Single(client.Own.Things!.Modern!.Chat.Tabs).Name);

        // The last thing before the program ends, with no turn behind it.
        For(1.2);
        client.Own.Things.Modern.Chat.NewTab(0);
        client.Host.End();
        Assert.Equal(2, JsonNode.Parse(Text(files[3]))!["Tabs"]!.AsArray().Count);
    });

    /// <summary>The colours of the chat belong to the game options: one that another client changed is seen here too, and when he changes another one here the first is not put back for all.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AColourOfTheChatComesFromAnotherClient() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        client.Enter().IsLoading = false;
        var session = client.Host.Session!;
        session.SetMode(0);
        client.Own.SetForAll(IEnbOwnScopes.Game, true);
        string all = Path.Combine(client.Folder, "all-characters", "game-options.ini");
        System.Numerics.Vector3 green = new(.25f, .75f, .5f), red = new(1, .25f, .25f), other = session.ChatColours13CC[3];
        string Of(string name) => System.Text.RegularExpressions.Regex.Match(Text(all), "OptionName=" + name + "\\s+OptionValue=(\\S+)").Groups[1].Value;
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Write(all, Text(all) + "\r\n\r\n[VECTOR3-900]\r\nOptionName=Color_Guild\r\nOptionValue=0.25,0.75,0.5\r\n"); // replaced below when it is there already
        Write(all, System.Text.RegularExpressions.Regex.Replace(Text(all), "(OptionName=Color_Guild\\s+OptionValue=)\\S+", "${1}0.250000,0.750000,0.500000"));
        client.Until(() => session.Options!.GetVector("Color_Guild"u8) == green, "the option");
        Assert.Equal((green, other), (session.ChatColours13CC[8], session.ChatColours13CC[3]));
        fixed (byte* line = "/setcolor group 1 0.25 0.25\0"u8) Assert.True(session.RunCommand34(line));
        session.Options!.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
        client.Until(() => Of("Color_Group").StartsWith("1.0", StringComparison.Ordinal), "his own goes to all");
        Assert.Equal((green, red), (session.ChatColours13CC[8], session.ChatColours13CC[4]));
        Assert.StartsWith("0.25", Of("Color_Guild"));
    });

    /// <summary>A color that is only tried on the page never goes to the other clients, though he types /setcolor meanwhile and another client changes one: with Cancel it is gone, and the two that were chosen stay everywhere.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATriedColourStaysHere() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        var session = NextTypingTests.Enters(client, false);
        client.Own.SetForAll(IEnbOwnScopes.Game, true);
        var pages = client.Own.Things!.OptionPages;
        string all = Path.Combine(client.Folder, "all-characters", "game-options.ini");
        System.Numerics.Vector3 first = session.ChatColours13CC[7], tried = new(.2f, .4f, .6f), red = new(1, .25f, .25f), green = new(.25f, .75f, .5f);
        string Of(string name) => System.Text.RegularExpressions.Regex.Match(Text(all), "OptionName=" + name + "\\s+OptionValue=(\\S+)").Groups[1].Value;
        session.Options!.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
        client.Until(() => Of("Color_Guild").Length > 0, "all of his options in the file");
        ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
        client.Until(() => pages.IsOpen, "the options");
        pages.Select("chatcolors");
        pages.Paint("chatcolors/7", new(tried.X, tried.Y, tried.Z));
        fixed (byte* line = "/setcolor group 1 0.25 0.25\0"u8) Assert.True(session.RunCommand34(line));
        Write(all, System.Text.RegularExpressions.Regex.Replace(Text(all), "(OptionName=Color_Guild\\s+OptionValue=)\\S+", "${1}0.250000,0.750000,0.500000"));
        client.Until(() => session.ChatColours13CC[8] == green, "the color of the other client");
        client.Until(() => Of("Color_Group").StartsWith("1.0", StringComparison.Ordinal), "his own goes to all");
        Assert.Equal((tried, red), (session.ChatColours13CC[7], session.ChatColours13CC[4]));
        Assert.DoesNotContain("0.200000,0.400000,0.600000", Text(all));
        pages.Cancel();
        client.Until(() => !pages.IsOpen, "the game");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn());
        Assert.Equal((first, red, green), (session.ChatColours13CC[7], session.ChatColours13CC[4], session.ChatColours13CC[8]));
        Assert.Equal(("1.000000,0.250000,0.250000", "0.250000,0.750000,0.500000"), (Of("Color_Group"), Of("Color_Guild")));
        Assert.DoesNotContain("0.200000,0.400000,0.600000", Text(all));
    });

    /// <summary>One who has never changed his tabs has no file of them; for all are then those he sees.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTabsOfTheBeginningGoToAll() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        client.Enter().IsLoading = false;
        client.Host.Session!.SetMode(0);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        int tabs = client.Own.Things!.Modern!.Chat.Tabs.Count;
        client.Own.SetForAll(IEnbOwnScopes.Chat, true);
        Assert.Equal(tabs, JsonNode.Parse(Text(Path.Combine(client.Folder, "all-characters", "chat-tabs.json")))!["Tabs"]!.AsArray().Count);

        // Somebody holds his file when the chat reads it: his tabs are back as soon as it is free, with nobody's doing.
        client.Own.SetForAll(IEnbOwnScopes.Chat, false);
        var chat = client.Own.Things.Modern.Chat;
        chat.NewTab(0);
        using (File.Open(Assert.Single(Directory.GetFiles(Path.Combine(client.Folder, "modern-chat"), "*.json")), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            chat.Reload();
            Assert.Equal(tabs, chat.Tabs.Count);
        }

        client.Until(() => chat.Tabs.Count == tabs + 1, "his tabs");
    });

    /// <summary>What he changes in the last second of a session goes to all with its end.</summary>
    [Fact]
    public void TheLastChangeGoesToAll()
    {
        var log = new List<string>();
        using var tabs = new NextChatTabs(_root, log.Add);
        File.WriteAllText(Path.Combine(_root, "settings-scopes.json"), "{\"ChatTabs\":true}");
        string his = Path.Combine(_root, "his.json"), shared = Path.Combine(_root, "all-characters", "chat-tabs.json");
        File.WriteAllText(his, "{\"Tabs\":[1]}");
        tabs.Begin(his);
        tabs.Step();
        File.WriteAllText(his, "{\"Tabs\":[1,2]}");
        tabs.Leave();
        Assert.Equal("{\"Tabs\":[1,2]}", File.ReadAllText(shared));
        File.WriteAllText(his, "{\"Tabs\":[3]}");
        tabs.Leave();
        Assert.False(tabs.Step());
        Assert.Equal("{\"Tabs\":[1,2]}", File.ReadAllText(shared)); // it is over
        Assert.Empty(log);
    }

    /// <summary>The tabs of all in a character's file: over thousands of made-up files.</summary>
    [Fact]
    public void TheTabsAreMergedAsToday()
    {
        // SdlApplication.MergeChatTabs, line by line; the tests are not built with that class.
        static string Today(string shared, string? own)
        {
            if (own is null) return shared;
            try
            {
                if (JsonNode.Parse(own) is not JsonObject mine || JsonNode.Parse(shared) is not JsonObject theirs) return shared;
                mine["Tabs"] = theirs["Tabs"]?.DeepClone();
                if (mine["Active"] is JsonValue active && active.TryGetValue(out int index) && theirs["Tabs"] is JsonArray tabs && index >= tabs.Count) mine["Active"] = 0;
                return mine.ToJsonString();
            }
            catch (JsonException) { return shared; }
        }

        var random = new Random(3042);
        string Some() => random.Next(9) switch
        {
            0 => "{", 1 => "[]", 2 => "{}", 3 => "{\"Tabs\":null,\"Active\":3}", 4 => "{\"Tabs\":[],\"Active\":\"x\"}",
            _ => JsonSerializer.Serialize(new { Tabs = Enumerable.Range(0, random.Next(5)).Select(i => new { Name = "T" + i }), Active = random.Next(5), DialogX = random.NextDouble() }),
        };
        for (int i = 0; i < 5000; i++)
        {
            string shared = Some();
            string? own = random.Next(6) == 0 ? null : Some();
            Assert.Equal(Today(shared, own), NextChatTabs.Merge(shared, own));
        }
    }

    /// <summary>The options that are the same for all characters anyway: what another client keeps holds here within a second, but not in the middle of a choice; what this one keeps is not undone by it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatAnotherClientKeepsHoldsHere() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(LootAll: true));
        client.Enter();
        var own = client.Own;
        string path = Path.Combine(client.Folder, "startup.json");
        void For(double seconds)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(seconds);) Assert.True(client.Host.Turn());
        }

        void Other(string option, bool value)
        {
            var there = JsonNode.Parse(Text(path))!;
            there["QualityOfLife"]![option] = value;
            there["MusicRaces"] = 7;
            Write(path, there.ToJsonString());
        }

        For(1.5);
        Other("HideCorpses", true);
        client.Until(() => own.Options.Now.HideCorpses, "what the other one kept");
        Assert.True(own.Options.Kept.Quality is { HideCorpses: true, LootAll: true });
        Assert.NotEqual(7, client.Host.Window.Preferences.MusicRaces); // that is each client's while it runs

        // He tries something on a page: nothing comes into the middle of it.
        own.Options.Show(own.Options.Kept.Quality with { MissionTracker = true });
        Other("AlwaysShowLabels", true);
        For(2.5);
        Assert.False(own.Options.Now.AlwaysShowLabels);
        Assert.True(own.Options.Now.MissionTracker);
        own.Options.Show(null);
        client.Until(() => own.Options.Now.AlwaysShowLabels, "behind it");

        // The page of the display is open, and "Cancel" brings back all choices as they were at its opening: what came meanwhile is not lost by it.
        client.Host.Window.Begin();
        Other("HideCorpses", false);
        For(2.5);
        client.Host.Window.Cancel();
        client.Until(() => !own.Options.Now.HideCorpses, "behind the page of the display");

        // What he keeps himself stays.
        own.Options.Keep(own.Options.Kept with { Quality = own.Options.Kept.Quality with { LootAll = false } });
        client.Until(() => !(bool)JsonNode.Parse(Text(path))!["QualityOfLife"]!["LootAll"]!, "it is written");
        For(2.5);
        Assert.True(own.Options.Now is { LootAll: false, AlwaysShowLabels: true, HideCorpses: false });

        // He chooses twice quickly, and what he chose first is what is read there: it is his own.
        foreach (bool all in new[] { true, false })
        {
            own.Options.Keep(own.Options.Kept with { Quality = own.Options.Kept.Quality with { LootAll = all } });
            For(.05);
        }

        client.Until(() => !(bool)JsonNode.Parse(Text(path))!["QualityOfLife"]!["LootAll"]!, "the second is written");
        Other("LootAll", true);
        For(2.5);
        Assert.False(own.Options.Now.LootAll);
        Assert.DoesNotContain(client.Told, static line => line.Contains("startup.json", StringComparison.Ordinal));
    });
}
