using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The guild (00819420) and the window for its texts (0081E030), with their installed models and texts. The chat makes the window (its own menu, <see cref="EnbChatPanel.MakePage"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGuildWindowTests
{
    private static EnbGuildWindow OpenGuild(Stage s)
    {
        s.Panel.Real = true;
        s.Choose(1, "Guild Info");
        return Assert.IsType<EnbGuildWindow>(s.Panel.PageF8);
    }

    private static string Shown(EnbGuildWindow window) => string.Join("|", Enumerable.Range(0, 7).Select(i => (Rig.TextOf(window.Names138[i]!) + "@" + Rig.TextOf(window.Texts154[i]!)).Trim(' ', '@')).Where(static row => row.Length > 0));
    /// <summary>The buttons from recruit on: '+' works, 'o' does not.</summary>
    private static string Works(EnbGuildWindow window) => string.Concat(Enumerable.Range(2, 12).Select(id => window.Button(id)!.IsEnabled() ? '+' : 'o'));

    private static void Members(EnbGuildWindow window, params string[] lines)
    {
        using var list = new Names(lines);
        ((IEnbServerGuild)window).ShowMembers(&list.List);
    }

    private static void Texts(EnbGuildWindow window, params string[] lines)
    {
        using var list = new Names(lines);
        ((IEnbServerGuild)window).ShowTexts(&list.List);
    }

    internal static void Ranks(EnbGuildWindow window, params string[] names)
    {
        EnbHeapVector<EnbGuildRankName> ranks = default;
        ranks.Construct();
        for (int i = 0; i < names.Length; i++)
        {
            EnbGuildRankName rank = default;
            rank.Rank = (uint)i;
            rank.Name.Construct();
            rank.Name.AssignManaged(names[i]);
            ranks.Append(&rank);
        }
        ((IEnbServerGuild)window).SetRankNames(&ranks);
        ranks.Destruct(&EnbGuildRankName.Destruct);
    }

    private static void Type(EnbTextEntryWindow line, string text, bool yes = true)
    {
        Assert.True(line.Open7C);
        line.SetText(Encoding.ASCII.GetBytes(text + "\0"));
        line.OnAction(yes ? 3 : 1);
    }

    private static string TitleOf(EnbTextEntryWindow line) => Rig.TextOf(EnbAttachedTexts.Instance!.Get("TITLE01\0"u8, line.Mesh84.Model1C));

    [InstalledRetailFact(windowsOnly: true)]
    public void The_members_are_sorted_and_the_one_who_is_chosen_stays_it() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(3);
        s.Client.Asked.Clear();
        var window = OpenGuild(s);
        IEnbServerGuild guild = window;
        Assert.Same(guild, ((IEnbServerChat)s.Panel).GuildE0);
        Assert.Empty(rig.Said); // every part, text and tooltip is in tsi35a, tsi36a, their files and the texts
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal(["ranks", "line /gc list all 3"], s.Client.Asked);
        Assert.Equal((true, true, false, false, false), (guild.Open7C, window.Button(1)!.IsEnabled(), window.TextsBC!.Open7C, window.LongC0!.Open7C, window.ShortC4!.Open7C));
        Assert.Equal((false, true), (window.LongC0.AsNameCD, window.ShortC4.AsNameCD)); // a message is no name
        foreach (var row in window.Rows11C) Assert.Equal((0x400u, false), (row!.Flags2C & 0x400, row.IsEnabled()));
        Assert.Equal(("oooooooooooo", ""), (Works(window), Shown(window)));

        Members(window, "Zoe \"Captain\" Jove", "Ann \"Recruit\" (offline)", "bob \"Recruit\"  Mars", "Dax \"Captain\" (offline)", "\"Two Words\" \"Member\" Aral", "Cid", "", "  Eva\t\"Member\"", "\"no end");
        Assert.Equal(9, window.Entries); // the two that are no lines are without a name
        Assert.Equal(["\"Member\"", "\"Member\" Aral", "\"Captain\" Jove", "\"Recruit\"  Mars"], new[] { 3, 4, 5, 6 }.Select(i => Rig.TextOf(window.Texts154[i]!)));
        Assert.Equal(["", "", "Cid", "Eva", "Two Words", "Zoe", "bob"], Enumerable.Range(0, 7).Select(i => Rig.TextOf(window.Names138[i]!).Trim())); // the capitals first
        window.SliderA0!.SetValue(2f, false);
        EnbSymbolChatTests.Step(window);
        Assert.Equal((2, "Cid|Eva@\"Member\"|Two Words@\"Member\" Aral|Zoe@\"Captain\" Jove|bob@\"Recruit\"  Mars|Ann@\"Recruit\" (offline)|Dax@\"Captain\" (offline)"), (window.FirstA4, Shown(window)));

        window.SliderA0.SetValue(50f, false);
        EnbSymbolChatTests.Step(window);
        Assert.Equal(2, window.FirstA4); // no further than to the last

        // Lit are the row under the mouse and the chosen one.
        Assert.True(Press(s.View, window.Rows11C[3]!)); // Zoe
        Assert.Equal(5, window.SelectedA8);
        PutMouseOn(window.Rows11C[0]);
        EnbSymbolChatTests.Step(window);
        bool[] lit = [true, false, false, true, false, false, false];
        Assert.Equal(lit, window.Names138.ToArray().Select(static text => text!.Field44C != 0));
        Assert.Equal(lit, window.Texts154.ToArray().Select(static text => text!.Field44C != 0));

        // He stays it in another list, wherever he stands in it, until he is not in it any more.
        Members(window, "Zoe \"Captain\" Jove", "Yan");
        Assert.Equal((1, 0, "Yan|Zoe@\"Captain\" Jove"), (window.SelectedA8, window.FirstA4, Shown(window)));
        Assert.Equal([true, true, false, false, false, false, false], window.Rows11C.ToArray().Select(static row => row!.IsEnabled()));
        Members(window, "Yan");
        Assert.Equal(-1, window.SelectedA8);
        Members(window, "Zoe \"Captain\" Jove", "Yan");
        Assert.Equal(-1, window.SelectedA8);
        window.OnAction(0xF + 5); // nobody stands there
        Assert.Equal(5, window.SelectedA8);
        ((IEnbServerGuild)window).SetPermissions(0xFFF, 9, 9, 0);
        Assert.Equal("++ooo+o+++o+".Length, Works(window).Length);
        Assert.False(window.Button(EnbGuildWindow.Tag)!.IsEnabled());
        Assert.False(window.OnAction(0xE) || window.OnAction(0) || window.OnAction(0x16));
        window.OnAction(1);
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, window.Count3C));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_the_player_may_do_is_said_by_the_server() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(3);
        var window = OpenGuild(s);
        IEnbServerGuild guild = window;
        string all = "";
        foreach (int bit in Enumerable.Range(0, 12))
        {
            guild.SetPermissions(1u << bit, 0, unchecked((uint)-1), 9);
            all += bit + ":" + string.Join(",", Enumerable.Range(2, 12).Where(id => window.Button(id)!.IsEnabled())) + " ";
        }
        Assert.Equal("0:13 1: 2:11 3:2 4: 5:8 6: 7: 8:6 9: 10:9 11:10 ", all); // 1, 4 and 9 are about one who is chosen
        Members(window, "Ann \"Member\" Mars", "Bob \"Officer\" Mars", "Cid \"Leader\" Mars", "Dax \"Stranger\" Mars", "Eva");
        guild.SetPermissions(0x202, 9, 9, unchecked((uint)-1));
        window.OnAction(0xF);
        Assert.Equal("o+++o+ooooo+".Length, Works(window).Length);
        Assert.Equal((true, true), (window.Button(EnbGuildWindow.Tag)!.IsEnabled(), window.Button(EnbGuildWindow.Contributions)!.IsEnabled()));
        guild.SetPermissions(0x200, 9, 9, 0);
        Assert.Equal((true, false), (window.Button(EnbGuildWindow.Tag)!.IsEnabled(), window.Button(EnbGuildWindow.Contributions)!.IsEnabled()));
        guild.SetPermissions(2, 9, 9, unchecked((uint)-1));
        Assert.Equal((false, true), (window.Button(EnbGuildWindow.Tag)!.IsEnabled(), window.Button(EnbGuildWindow.Contributions)!.IsEnabled()));

        // By the rank of both: removed "3", promoted "4", demoted "5". No name of a rank is known yet: each is of the rank 0.
        string About(int row)
        {
            window.OnAction(0xF + row);
            return string.Concat(new[] { 3, 4, 5 }.Select(id => window.Button(id)!.IsEnabled() ? id.ToString() : "-"));
        }
        Assert.Equal(["345", "345", "345", "345", "345"], Enumerable.Range(0, 5).Select(About));
        Ranks(window, "Recruit", "Member", "Officer", "Leader");
        Assert.Equal(["345", "345", "3--", "34-", "34-"], Enumerable.Range(0, 5).Select(About)); // -1 for a rank that is not known
        guild.SetPermissions(0, 2, 9, 1);
        Assert.Equal(["34-", "3-5", "3--", "34-", "34-"], Enumerable.Range(0, 5).Select(About));
        guild.SetPermissions(0, 9, 1, 9);
        Assert.Equal(["34-", "-4-", "---", "34-", "34-"], Enumerable.Range(0, 5).Select(About));
        s.SetGuild(1);
        guild.SetPermissions(0, 9, 9, 0);
        Assert.Equal(["3--", "---", "---", "34-", "34-"], Enumerable.Range(0, 5).Select(About));
        Ranks(window, "Leader", "Officer", "Member", "Recruit"); // other names
        Assert.Equal(["---", "3--", "34-", "34-", "34-"], Enumerable.Range(0, 5).Select(About));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_pressed_and_typed_goes_to_the_server() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(3);
        var window = OpenGuild(s);
        IEnbServerGuild guild = window;
        Members(window, "Ann \"Member\" Mars", "\"Two Words\"");
        guild.SetPermissions(0xFFF, 9, 9, unchecked((uint)-1));
        List<string> Sent(Action act)
        {
            s.Client.Asked.Clear();
            s.Sounds.Clear();
            act();
            return [.. s.Client.Asked.Select(static x => x.EndsWith(" 3") && x.StartsWith("line ") ? x[5..^2] : "? " + x)];
        }
        Assert.Empty(Sent(() => window.OnAction(EnbGuildWindow.Kick))); // nobody is chosen
        window.OnAction(0x10);
        foreach (var (id, line) in new[] { (3, "/gc remove Two Words"), (4, "/gc promote Two Words"), (5, "/gc demote Two Words"), (12, "/gc contributions Two Words"), (6, "/gc disband"), (9, "/gc publicstats on"), (10, "/gc publicstats off"), (11, "/gc leave") })
        {
            Assert.Equal([line], Sent(() => Assert.True(window.OnAction(id))));
            Assert.Equal(["Roll_Select02b.wav"], s.Sounds);
        }

        // What has to be typed. As long nothing else can be pressed but what is about the chosen one (retail); after a yes and after a no all is as it was.
        string before = Works(window);
        foreach (var (id, title, line) in new[] { (2, "Recruit Member", "/gc recruit Dax"), (7, "Set Member Tag", "/gc tag Two Words \"Dax\""), (8, "Enter Guild Message", "/gc message Dax"), (13, "Enter Guild Name", "/gc stats Dax") })
        {
            Assert.Empty(Sent(() => Assert.True(window.OnAction(id))));
            var typing = id is 2 or 7 ? window.ShortC4! : window.LongC0!;
            Assert.Equal((true, title, false, false), (typing.Open7C, TitleOf(typing), window.Button(1)!.IsEnabled(), window.Button(EnbGuildWindow.Disband)!.IsEnabled()));
            Assert.True(window.Button(1)!.Tooltip14 == null);
            Assert.Empty(Sent(() => EnbSymbolChatTests.Step(window)));
            Type(typing, "Dax", false);
            Assert.Empty(Sent(() => EnbSymbolChatTests.Step(window)));
            Assert.Equal((false, true, before), (typing.Open7C, window.Button(1)!.IsEnabled(), Works(window)));
            Assert.True(window.Button(1)!.Tooltip14 != null);
            window.OnAction(id);
            Type(typing, "Dax");
            Assert.Equal([line], Sent(() => EnbSymbolChatTests.Step(window)));
            Assert.Equal((false, before), (typing.Open7C, Works(window)));
        }
        // What was typed does not stay.
        uint Round()
        {
            window.OnAction(EnbGuildWindow.Recruit);
            Type(window.ShortC4!, "Somebody");
            EnbSymbolChatTests.Step(window);
            return EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }
        Round();
        Assert.Equal(Round(), Round());
        // A tag for one who has left meanwhile.
        window.OnAction(EnbGuildWindow.Tag);
        Members(window, "Ann \"Member\" Mars");
        Type(window.ShortC4!, "Dax");
        Assert.Empty(Sent(() => EnbSymbolChatTests.Step(window)));
        // A long message.
        window.OnAction(EnbGuildWindow.Message);
        Type(window.LongC0!, new string('x', 300));
        Assert.Equal([$"/gc message {new string('x', 254)}"], Sent(() => EnbSymbolChatTests.Step(window)));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void One_without_a_guild_can_make_a_new_one_and_one_who_leaves_it_has_no_window() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(-1);
        s.Client.Asked.Clear();
        var window = OpenGuild(s);
        Assert.Equal((true, true, true, "Create a new Guild", 0), (window.Open7C, window.Model84!.IsHidden(), window.LongC0!.Open7C, TitleOf(window.LongC0), s.Client.Asked.Count));
        for (int i = 0; i < 3; i++) s.Frame();
        Assert.Same(window, s.Panel.PageF8);
        s.Client.Asked.Clear();
        for (int i = 0; i < 3; i++) EnbSymbolChatTests.Step(window);
        Assert.True(window.Open7C && window.LongC0.Open7C); // as long as he types
        Type(window.LongC0, "The New");
        EnbSymbolChatTests.Step(window);
        Assert.Equal((false, false, "line /gc create The New 3"), (window.Open7C, window.LongC0.Open7C, string.Join(",", s.Client.Asked)));
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, window.Count3C));
        s.Client.Asked.Clear();
        window = OpenGuild(s);
        Type(window.LongC0!, "The New", false);
        EnbSymbolChatTests.Step(window);
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, s.Client.Asked.Count));

        s.SetGuild(2);
        window = OpenGuild(s);
        Assert.False(window.Model84!.IsHidden());
        EnbSymbolChatTests.Step(window);
        Assert.True(window.Open7C);
        s.SetGuild(-1);
        EnbSymbolChatTests.Step(window);
        Assert.Equal((false, 1), (window.Open7C, window.Value98));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_texts_come_into_a_window_of_their_own() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(3);
        var window = OpenGuild(s);
        var texts = window.TextsBC!;
        string Lines() => string.Join("|", texts.TextsC4.ToArray().Select(static text => Rig.TextOf(text!).Trim()));
        Texts(window, "one", "", "three");
        Assert.Equal((true, 3, "one||three||||||", s.View), (texts.Open7C, texts.Count, Lines(), texts.View48));
        Assert.Empty(MissingTooltips(s.View));
        Assert.True(texts.Button(1)!.IsEnabled() && texts.Button(2)!.IsEnabled());
        Texts(window, "4", "5", "6", "7", "8", "9", "10", "11"); // behind the others
        Assert.Equal((11, "one||three|4|5|6|7|8|9"), (texts.Count, Lines()));
        texts.SliderA0!.SetValue(2f, false);
        EnbSymbolChatTests.Step(texts);
        Assert.Equal((2, "three|4|5|6|7|8|9|10|11"), (texts.FirstA4, Lines()));
        Texts(window, "12");
        Assert.Equal((2, "three|4|5|6|7|8|9|10|11"), (texts.FirstA4, Lines())); // it stays where the player reads
        foreach (int id in new[] { 1, 2 })
        {
            s.Sounds.Clear();
            Assert.True(texts.Open7C);
            Press(s.View, texts.Button(id)!);
            Assert.Equal((1, "Roll_Select02b.wav"), (texts.ResultA8, string.Join(" ", s.Sounds)));
            EnbSymbolChatTests.Step(window);
            Assert.Equal((false, 0, 0), (texts.Open7C, texts.ResultA8, texts.Count));
            Texts(window, "new");
            Assert.Equal((0, "new||||||||"), (texts.FirstA4, Lines()));
        }
        Assert.False(texts.OnAction(3) || texts.OnAction(1));
        EnbSymbolChatTests.Step(window);
        // Another player's part is read from its first line on.
        Members(window, "Ann \"Member\" Mars");
        window.OnAction(0xF);
        foreach (int id in new[] { EnbGuildWindow.Contributions, EnbGuildWindow.ShowStats })
        {
            Texts(window, "new");
            window.OnAction(id);
            if (id == EnbGuildWindow.ShowStats)
            {
                Assert.True(texts.Open7C);
                Type(window.LongC0!, "The New");
                EnbSymbolChatTests.Step(window);
            }
            Assert.False(texts.Open7C);
        }
        Texts(window, "new");
        s.Panel.ClosePage(); // they go with the guild
        Assert.Equal((0, 0, false), (window.Count3C, texts.Count3C, texts.Open7C));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_guilds_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.SetGuild(3);
        s.Client.Asked.Capacity = 100_000;
        var window = OpenGuild(s);
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        using var lines = new Names([.. Enumerable.Range(0, 100).Select(static i => $"Member{i * 37 % 100:00} \"Officer\" {(i % 3 == 0 ? "(offline)" : "Jove")}")]);
        var list = &lines.List;
        IEnbServerGuild guild = window;
        guild.ShowMembers(list);
        window.OnAction(0x10);
        guild.ShowTexts(list);
        for (int i = 0; i < 20; i++) EnbSymbolChatTests.Step(window);
        EnbAllocations.None(200, () => { EnbSymbolChatTests.Step(window); EnbSymbolChatTests.Step(window.TextsBC!); });
        // The whole guild anew, as after each change of it.
        for (int i = 0; i < 5; i++) guild.ShowMembers(list);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbAllocations.None(20, () => guild.ShowMembers(list));
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (uint, int, int, int, int) before = default;
        long made = 0;
        for (int i = 0; i < 130; i++)
        {
            s.Panel.ClosePage();
            Assert.Equal(0, window.Count3C);
            if (i > 0)
            {
                var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live);
                if (i == 30) before = now;
                else if (i > 30) Assert.True(before == now, $"{i}: {before} {now}");
            }
            s.SetGuild(i % 5 == 0 ? -1 : 3);
            long start = GC.GetAllocatedBytesForCurrentThread();
            window = OpenGuild(s);
            made = GC.GetAllocatedBytesForCurrentThread() - start;
            if (i % 5 == 0) continue;
            Members(window, "Zoe \"Captain\" Jove", "Ann \"Recruit\" (offline)");
            Ranks(window, "Recruit", "Captain");
            window.OnAction(0xF);
            if (i % 2 == 0) Texts(window, "a", "b");
            if (i % 3 == 0) window.OnAction(EnbGuildWindow.Tag);
            EnbSymbolChatTests.Step(window);
            if (i % 4 == 0) window.OnAction(1);
        }
        Assert.InRange(made, 1, 1_500_000); // one window of the player's own click, with the three that belong to it
        Assert.Empty(rig.Said);
    });
}
