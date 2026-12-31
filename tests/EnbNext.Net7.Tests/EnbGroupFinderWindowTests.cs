using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>To look for a group (ui_groupopt.cpp) and who looks for one (ui_groupfind.cpp), with their installed models and texts. The chat makes the window (its own menu, <see cref="EnbChatPanel.MakePage"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGroupFinderWindowTests
{
    private static EnbGroupFinderWindow OpenFinder(Stage s)
    {
        s.Panel.Real = true;
        s.Choose(1, "Find / Leave");
        return Assert.IsType<EnbGroupFinderWindow>(s.Panel.PageF8);
    }

    internal static string Row(EnbFoundPlayersWindow found, int row) => string.Join(" ", Enumerable.Range(0, 3).Select(column => Rig.TextOf(found.Text(row, column)).Trim()));
    private static string Names(EnbFoundPlayersWindow found) => string.Join(" ", Enumerable.Range(0, 8).Select(row => Rig.TextOf(found.Text(row, 0)))).Trim();
    private static string TextOn(EnbGroupFinderWindow window, int id) => Rig.TextOf(window.Button(id)!.Text34!);

    /// <summary>The packet as it was read.</summary>
    internal static void Found(EnbFoundPlayersWindow found, params (uint Id, uint Level, uint Race, uint Profession)[] players)
    {
        var frame = new EnbPacketTestFrame().Int(players.Length);
        foreach (var player in players)
            foreach (uint number in new[] { player.Id, player.Level, player.Race, player.Profession }) frame.Byte((byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number);
        var packet = frame.Make(0x53);
        found.Show((EnbFindMemberPacket*)packet);
        EnbPacket.Delete(packet);
    }

    /// <summary>The buttons and then the switches: '+' works, 'o' does not, '-' is hidden.</summary>
    private static string Controls(EnbGroupFinderWindow window)
        => string.Concat(Enumerable.Range(1, 5).Select(id => (EnbRenderObjectGadget?)window.Button(id)).Concat(Enumerable.Range(7, 5).Select(id => (EnbRenderObjectGadget?)window.Check(id)))
            .Select(static gadget => gadget!.Object30!.IsHidden() ? '-' : gadget.IsEnabled() ? '+' : 'o'));

    private static string Checks(EnbGroupFinderWindow window) => string.Concat(Enumerable.Range(7, 4).Select(id => window.Check(id)!.On64 ? 'x' : '.'));

    [InstalledRetailFact(windowsOnly: true)]
    public void It_shows_the_group_and_asks_the_server() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        EnbGroupWindowTests.SetGroup(s.Client, false, -1, "");
        EnbGroupWindowTests.EndPacket(s.Client);
        var group = &((EnbLocalPlayerAuxData*)s.Client.LocalPlayer.Player)->GroupInfo;
        (group->LookingForGroup.Value, group->AllowGroupInvite.Value, group->ForceAutoSplit.Value, group->RestrictedLootingRights.Value, group->AutoReleaseLootingRestrictions.Value) = (0, 0, 0, 0, 0);
        var window = OpenFinder(s);
        Assert.Empty(rig.Said); // every part, text and tooltip is in tsi24a, tsi25a, their files and the texts
        Assert.Equal((true, false), (window.Open7C, window.FoundA8!.Open7C));
        Assert.Equal(("+++oo+--+-", "....", "Look for new Group", "Available Recruits"), (Controls(window), Checks(window), TextOn(window, 2), TextOn(window, 3)));

        // What the group is, whenever a packet has changed it.
        foreach (var (leads, grouped, shown) in new[] { (true, true, "+o+o+++++-"), (false, true, "+o++++ooo-") })
        {
            EnbGroupWindowTests.SetGroup(s.Client, leads, -1, "", grouped ? [("Dax", 20, -1)] : []);
            EnbSymbolChatTests.Step(window);
            EnbGroupWindowTests.EndPacket(s.Client);
            Assert.Equal((leads, shown), (leads, Controls(window)));
        }
        EnbGroupWindowTests.SetGroup(s.Client, false, -1, "");
        EnbSymbolChatTests.Step(window);
        EnbGroupWindowTests.EndPacket(s.Client);
        Assert.Equal("+++oo+--+-", Controls(window));
        foreach (int one in new[] { 0, 1, 2, 3, 4 })
        {
            group->LookingForGroup.Value = one == 0 ? (byte)1 : (byte)0;
            group->AllowGroupInvite.Value = one == 1 ? (byte)1 : (byte)0;
            group->ForceAutoSplit.Value = one == 2 ? (byte)1 : (byte)0;
            group->RestrictedLootingRights.Value = one == 3 ? (byte)1 : (byte)0;
            group->AutoReleaseLootingRestrictions.Value = one == 4 ? (byte)1 : (byte)0;
            EnbSymbolChatTests.Step(window);
            if (one == 0) Assert.False(window.LooksA0); // no packet has changed it
            group->Object.Property.State = 2;
            EnbSymbolChatTests.Step(window);
            EnbGroupWindowTests.EndPacket(s.Client);
            Assert.Equal((one == 0, one == 0 ? "Stop Looking" : "Look for new Group", one switch { 1 => "x...", 2 => ".x..", 3 => "..x.", 4 => "...x", _ => "...." }), (window.LooksA0, TextOn(window, 2), Checks(window)));
        }

        // The buttons.
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        window.OnAction(EnbGroupFinderWindow.Look);
        Assert.Equal((true, "Stop Looking"), (window.LooksA0, TextOn(window, 2)));
        window.OnAction(EnbGroupFinderWindow.Look);
        Assert.Equal((false, "Look for new Group"), (window.LooksA0, TextOn(window, 2)));
        window.OnAction(EnbGroupFinderWindow.Leave);
        window.OnAction(EnbGroupFinderWindow.Disband);
        Assert.Equal(["option 0 True", "option 0 False", "action 14 9 0", "action 13 9 0"], s.Client.Asked);
        Assert.Equal(Enumerable.Repeat("Roll_Select02b.wav", 4), s.Sounds);

        // The switches: a press turns one over, and the window tells the server. Of the last two one at most is on.
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        void Press(int id)
        {
            var check = window.Check(id)!;
            check.SetEnabled(true);
            var e = new EnbInputEvent { Key = 1 };
            check.OnEvent(ref e, 0f, 0f, 1);
            Assert.True(window.OnAction(id));
        }
        for (int id = 7; id <= 10; id++) if (window.Check(id)!.On64) window.Check(id)!.SetOn(false);
        Press(7);
        Press(7);
        Press(8);
        Press(9);
        Assert.Equal(".xx.", Checks(window));
        Press(10);
        Assert.Equal(".x.x", Checks(window));
        Press(9);
        window.Check(10)!.SetOn(true); // as the server may have it
        Press(9);
        Assert.Equal(".x.x", Checks(window)); // what goes off takes nothing with it
        window.Check(10)!.SetOn(false);
        Press(10);
        Press(10);
        Assert.Equal(["option 1 True", "option 1 False", "option 3 True", "option 4 True", "option 5 True", "option 4 True", "option 4 False", "option 5 True", "option 5 False"], s.Client.Asked);
        Assert.All(s.Sounds, static sound => Assert.Equal("fontclick.wav", sound));
        foreach (int id in new[] { 0, 6, 11, 12 }) Assert.False(window.OnAction(id));

        // The list: opened and closed with the same button, which says so, and closed when the player has another object.
        s.Client.Asked.Clear();
        EnbSymbolChatTests.Step(window);
        var found = window.FoundA8!;
        window.OnAction(EnbGroupFinderWindow.Find);
        Assert.Equal((true, "Close List", "action 16 9 0"), (found.Open7C, TextOn(window, 3), string.Join(",", s.Client.Asked)));
        EnbSymbolChatTests.Step(window);
        Assert.Equal((true, "Close List"), (found.Open7C, TextOn(window, 3)));
        window.OnAction(EnbGroupFinderWindow.Find);
        Assert.Equal((false, 1), (found.Open7C, s.Client.Asked.Count));
        EnbSymbolChatTests.Step(window);
        Assert.Equal("Available Recruits", TextOn(window, 3));
        window.OnAction(EnbGroupFinderWindow.Find);
        s.Add(40, 1);
        s.Client.PlayerObjectId = 40;
        EnbSymbolChatTests.Step(window);
        Assert.False(found.Open7C);
        window.OnAction(EnbGroupFinderWindow.Find);
        EnbSymbolChatTests.Step(window);
        Assert.True(found.Open7C);
        Assert.Empty(MissingTooltips(s.View));
        window.OnAction(EnbGroupFinderWindow.Exit);
        Assert.Equal((false, false), (window.Open7C, found.Open7C));
        s.Frame();
        Assert.Equal((null, 0, 0), (s.Panel.PageF8, window.Count3C, found.Count3C));

        // No tree of the player.
        var tree = s.Client.LocalPlayer.Player;
        s.Client.LocalPlayer.Player = null;
        window = OpenFinder(s);
        Assert.Equal(["414"], rig.Said);
        rig.Said.Clear();
        s.Client.LocalPlayer.Player = tree;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_looks_for_a_group() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        s.Client.Targeting12A4 = new EnbTargeting(s.Client);
        foreach (var (id, name) in new[] { (20u, "Dax"), (21u, "Ann"), (22u, "Bob"), (23u, "Cid"), (24u, "Eva"), (25u, "Fay"), (26u, "Gus"), (27u, "Zoe"), (28u, "Abe") }) SetName(s.Add(id, 1), name);
        var window = OpenFinder(s);
        EnbSymbolChatTests.Step(window);
        window.OnAction(EnbGroupFinderWindow.Find);
        var found = window.FoundA8!;
        Assert.Empty(rig.Said);
        Assert.Equal((0, "", false), (found.Entries, Names(found), found.Row(0)!.IsEnabled()));
        for (int id = 1; id <= 4; id++) Assert.Equal(id == 1 ? 0u : 0x400u, found.Button(id)!.Flags2C & 0x400);

        // By the level, what he is, and the name; the player himself is not in it.
        Found(found, (20, 30, 0, 0), (21, 5, 2, 0), (22, 30, 0, 0), (9, 1, 0, 0), (23, 5, 1, 1), (24, 30, 0, 1), (25, 12, 0, 2), (26, 40, 1, 0), (27, 40, 1, 2), (28, 40, 2, 1), (77, 50, 2, 2));
        Assert.Equal((10, "Cid Ann Fay Bob Dax Eva Gus Zoe"), (found.Entries, Names(found)));
        Assert.Equal(["Cid Jen/Skr 5", "Ann Pro/War 5", "Fay Ter/Sct 12", "Bob Ter/Enf 30", "Dax Ter/Enf 30", "Eva Ter/Tra 30", "Gus Jen/Def 40", "Zoe Jen/Exp 40"], Enumerable.Range(0, 8).Select(row => Row(found, row)));
        found.SliderA0!.SetValue(2f, false);
        EnbSymbolChatTests.Step(found);
        Assert.Equal(("Fay Bob Dax Eva Gus Zoe Abe Anonymous", "Abe Pro/Pvt 40", "Anonymous Pro/Sen 50"), (Names(found), Row(found, 6), Row(found, 7)));
        s.Sounds.Clear();
        Assert.True(found.OnAction(EnbFoundPlayersWindow.ByName));
        Assert.Equal((2, "Anonymous Bob Cid Dax Eva Fay Gus Zoe", "fontclick.wav"), (found.FirstA4, Names(found), string.Join(" ", s.Sounds)));
        Assert.True(found.OnAction(EnbFoundPlayersWindow.ByKind));
        found.SliderA0.SetValue(0f, false);
        EnbSymbolChatTests.Step(found);
        Assert.Equal("Gus Zoe Cid Abe Anonymous Ann Bob Dax", Names(found));

        // The mouse lights a row, and a press makes him the target.
        PutMouseOn(found.Row(1));
        EnbSymbolChatTests.Step(found);
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 3; column++) Assert.Equal(row == 1, found.Text(row, column).Field44C != 0);
        PutMouseOn(null);
        EnbSymbolChatTests.Step(found);
        Assert.Equal(0, found.Text(1, 0).Field44C);
        Assert.True(found.OnAction(EnbFoundPlayersWindow.FirstRowId + 1));
        Assert.True(s.Client.Targeting12A4.IsPending10);
        Assert.All(rig.Said, static line => Assert.Contains(line, new[] { "210", "117 Player" })); // what kind of a target it is: these ships have no data of a group
        rig.Said.Clear();
        Assert.True(found.OnAction(EnbFoundPlayersWindow.FirstRowId + 4)); // not in the sector
        Assert.Equal(["361"], rig.Said);
        rig.Said.Clear();
        s.Client.Targeting12A4 = null;
        found.OnAction(EnbFoundPlayersWindow.FirstRowId);
        Assert.Equal(["358"], rig.Said);
        rig.Said.Clear();

        // Few, with numbers that are none.
        Found(found, (20, 1, 3, 1), (21, 2, 1, 7), (0, 3, 0, 0));
        Assert.Equal(["410", "413"], rig.Said);
        Assert.Equal((3, "Dax Ter/Tra 1", "Ann Jen/Def 2", "Anonymous Ter/Enf 3", "  "), (found.Entries, Row(found, 0), Row(found, 1), Row(found, 2), Row(found, 3)));
        Assert.Equal((true, false), (found.Row(2)!.IsEnabled(), found.Row(3)!.IsEnabled()));
        rig.Said.Clear();
        found.OnAction(EnbFoundPlayersWindow.FirstRowId + 2); // the number 0 is nobody
        Assert.Empty(rig.Said);
        found.OnAction(EnbFoundPlayersWindow.FirstRowId + 3);
        Assert.Equal(["347"], rig.Said);
        rig.Said.Clear();
        Assert.False(found.OnAction(0) || found.OnAction(5) || found.OnAction(14));
        s.Sounds.Clear();
        Assert.True(found.OnAction(EnbFoundPlayersWindow.Exit));
        Assert.Equal((false, true, 0, "Roll_Select02b.wav"), (found.Open7C, window.Open7C, found.Entries, string.Join(" ", s.Sounds)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_both_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        SetName(s.Add(20, 1), "Dax");
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var window = OpenFinder(s);
        EnbSymbolChatTests.Step(window);
        for (int i = 0; i < 20; i++) EnbSymbolChatTests.Step(window);
        EnbAllocations.None(300, () => EnbSymbolChatTests.Step(window));
        window.OnAction(EnbGroupFinderWindow.Find);
        Found(window.FoundA8!, (20, 5, 0, 0), (21, 6, 1, 1));
        void Both()
        {
            EnbSymbolChatTests.Step(window);
            EnbSymbolChatTests.Step(window.FoundA8!);
        }
        for (int i = 0; i < 20; i++) Both();
        EnbAllocations.None(300, Both);
        (uint, int, int, int, int, int) before = default;
        long made = 0;
        for (int i = 0; i < 130; i++)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            window = OpenFinder(s);
            made = GC.GetAllocatedBytesForCurrentThread() - start;
            EnbSymbolChatTests.Step(window);
            window.OnAction(EnbGroupFinderWindow.Find);
            Found(window.FoundA8!, (20, 5, 0, 0), (21, 6, 1, 1));
            Assert.Equal(2, window.FoundA8!.Entries);
            if (i % 2 == 0) window.OnAction(EnbGroupFinderWindow.Exit);
            s.Panel.ClosePage();
            Assert.Equal(0, window.Count3C);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live,
                EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.InRange(made, 1, 900_000); // both windows, of the player's own click
        Assert.Empty(rig.Said);
    });
}
