using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatCommandTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What a game master sees of a player (0073F2E0, 0073F1F0; 006AF220..006B3A40): from the packet of the server to the window in the view of a client that made itself, and to the bytes that go back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGameMasterWindowTests : IDisposable
{
    private const int Exit = 1, One = 2, All = 3, Row = 6;
    private readonly EnbChatCommandTests _client = new();

    public void Dispose() => _client.Dispose();

    private static void Comes(EnbSClient client, int opcode, int id, params string[] lines)
    {
        var frame = new EnbPacketTestFrame().Net(id, lines.Length);
        foreach (string line in lines) frame = frame.Text(line);
        var packet = frame.Make<EnbGameMasterTextsPacket>((short)opcode);
        Assert.True(packet->Base.Vt->ProcessPacket(&packet->Base, client));
        EnbPacket.Delete(&packet->Base);
    }

    private static List<EnbGameMasterWindow> Windows(EnbSClient client)
    {
        List<EnbGameMasterWindow> all = [];
        for (var node = client.MainView1354!.Windows08.Head; node is not null; node = node.Next0)
            if (EnbSList<IEnbMainViewInterface>.DataOf(node) is EnbGameMasterWindow window) all.Add(window);
        return all;
    }

    private static string[] Rows(EnbGameMasterWindow window)
    {
        var rows = new string[7];
        for (int i = 0; i < 7; i++) rows[i] = Rig.TextOf(window.RowTexts[i]!) + (window.RowGadgets[i]!.IsEnabled() ? "" : "-");
        return rows;
    }

    private static string Lit(EnbGameMasterWindow window)
    {
        var lit = new char[7];
        for (int i = 0; i < 7; i++) lit[i] = window.RowTexts[i]!.Field44C != 0 ? 'x' : '.';
        return new string(lit);
    }

    private static string TextIn(EnbGameMasterWindow window, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(System.Text.Encoding.ASCII.GetBytes(name + "\0"), window.Model84));

    private static string Sent(int opcode, uint id, uint ends, string line) => $"{opcode:X2} {id:X8}{ends:X8}{Convert.ToHexString(System.Text.Encoding.Latin1.GetBytes(line))}00";

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatAPlayerHas() => _client.With(client =>
    {
        Comes(client, 0xEA, 77, "InvShipEquipped", "Laser", "InvShipCargo", "Ore", "Tin", "InvPlayerSecure", "Gem", "Hat", "Cup");
        var window = Assert.IsType<EnbPlayerPackWindow>(Assert.Single(Windows(client)));
        Assert.Equal((true, 77u, 9, 0, -1, 1), (window.Open7C, window.IdF4, window.Entries, window.FirstA4, window.SelectedA8, window.Count3C));
        Assert.Equal(("Inventory", "Remove", "Remove All", ""), (TextIn(window, "ignore00_tsi27a"), TextIn(window, "button01_tsi27a"), TextIn(window, "button02_tsi27a"), TextIn(window, "button03_tsi27a").Trim()));
        Assert.Equal((false, false, false, true), (window.ButtonsAC[0]!.Object30!.IsHidden(), window.ButtonsAC[1]!.Object30!.IsHidden(), window.ButtonsAC[2]!.Object30!.IsHidden(), window.ButtonsAC[3]!.Object30!.IsHidden()));
        Assert.Equal((true, false, true), (window.ButtonsAC[0]!.IsEnabled(), window.ButtonsAC[1]!.IsEnabled(), window.ButtonsAC[2]!.IsEnabled()));
        Assert.Equal(["Equipped:", "Laser", "Cargo:", "Ore", "Tin", "Vault:", "Gem"], Rows(window));     // a press on a heading is heard as long as the list is new (retail)
        EnbSymbolChatTests.PutMouseOn(null);
        Frame(client);
        Assert.Equal("x.x..x.", Lit(window));
        EnbSymbolChatTests.PutMouseOn(window.RowGadgets[3]);
        Frame(client);
        Assert.Equal("x.xx.x.", Lit(window));
        EnbSymbolChatTests.PutMouseOn(null);

        // A heading is nothing to take away.
        s_sent.Clear();
        Assert.True(window.OnAction(Row + 1));
        Assert.Equal((1, true), (window.SelectedA8, window.ButtonsAC[1]!.IsEnabled()));
        Frame(client);
        Assert.Equal("xxx..x.", Lit(window));
        Assert.True(window.OnAction(Row + 2));
        Assert.Equal((2, false), (window.SelectedA8, window.ButtonsAC[1]!.IsEnabled()));
        Assert.Empty(s_sent);

        Assert.True(window.OnAction(Row + 1));
        Assert.True(window.OnAction(One));
        Assert.Equal([Sent(0xEC, 77, 0, "Laser")], s_sent);
        Assert.Equal((8, -1, false), (window.Entries, window.SelectedA8, window.ButtonsAC[1]!.IsEnabled()));
        Assert.Equal(["Equipped:-", "Cargo:-", "Ore", "Tin", "Vault:-", "Gem", "Hat"], Rows(window));
        Assert.True(window.OnAction(One));       // nothing is chosen
        Assert.Single(s_sent);

        // Further down, the last one.
        Assert.Equal((8f, 7f, 1f), (window.SliderA0!.Count_C0, window.SliderA0.Seen_C8, window.SliderA0.Largest_C4));
        window.SliderA0.SetValue(1f, false);
        Frame(client);
        Assert.Equal(["Cargo:-", "Ore", "Tin", "Vault:-", "Gem", "Hat", "Cup"], Rows(window));
        s_sent.Clear();
        window.OnAction(Row + 6);
        window.OnAction(One);
        Assert.Equal([Sent(0xEC, 77, 0, "Cup")], s_sent);
        Assert.Equal(["Equipped:-", "Cargo:-", "Ore", "Tin", "Vault:-", "Gem", "Hat"], Rows(window));

        s_sent.Clear();
        Assert.True(window.OnAction(All));
        Assert.Equal([Sent(0xEC, 77, 1, "")], s_sent);
        Assert.Equal((false, 1, 0, 0xFFFFFFFFu), (window.Open7C, window.Value98, window.Entries, window.IdF4));
        Frame(client);
        Assert.Empty(Windows(client));
        Assert.Equal((0, (nuint)0), (window.Count3C, window.Key));
        Assert.Empty(_client.Reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void HisMissions() => _client.With(client =>
    {
        string[] missions = [.. Enumerable.Range(0, 10).Select(i => i == 1 ? "InvShipCargo" : "Mission " + i)];
        Comes(client, 0xEB, 5, missions);
        var window = Assert.IsType<EnbMissionLogWindow>(Assert.Single(Windows(client)));
        Assert.Equal(("Mission Log", "Reset", "Reset All"), (TextIn(window, "ignore00_tsi27a"), TextIn(window, "button01_tsi27a"), TextIn(window, "button02_tsi27a")));
        Assert.Equal(missions[..7], Rows(window));       // no headings here
        window.SliderA0!.SetValue(3f, false);
        Frame(client);
        Assert.Equal(missions[3..], Rows(window));
        s_sent.Clear();
        window.OnAction(Row);
        window.OnAction(One);
        Assert.Equal([Sent(0xED, 5, 0, "Mission 3")], s_sent);
        Assert.Equal((9, 2), (window.Entries, window.FirstA4));

        // Another one beside it, each with its own player; a press on an empty row chooses nothing.
        Comes(client, 0xEB, 6, "Ann's");
        Comes(client, 0xEA, 7);
        var all = Windows(client);
        Assert.Equal([5u, 6u, 7u], all.Select(w => w.IdF4));
        Assert.Equal((typeof(EnbPlayerPackWindow), 0), (all[2].GetType(), all[2].Entries));
        Assert.True(all[1].OnAction(Row + 1));
        Assert.Equal((-1, false), (all[1].SelectedA8, all[1].ButtonsAC[1]!.IsEnabled()));
        Assert.False(all[1].OnAction(5));
        Assert.False(all[1].OnAction(Row + 7));
        s_sent.Clear();
        Assert.True(all[1].OnAction(Exit));
        Assert.Equal((false, 1), (all[1].Open7C, all[1].Value98));
        Frame(client);
        Assert.Equal([5u, 7u], Windows(client).Select(w => w.IdF4));
        Assert.True(window.OnAction(All));
        Assert.Equal([Sent(0xED, 5, 1, "")], s_sent);
        Frame(client);
        Assert.Same(all[2], Assert.Single(Windows(client)));     // and this one goes with the client
        Assert.Empty(_client.Reports);
    });

    /// <summary>Before the lines are there it is empty; another list takes the place of the one that is shown.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherList() => _client.With(client =>
    {
        var window = new EnbPlayerPackWindow(client);
        window.Load();
        window.SetView(client.MainView1354, true);
        window.Release();
        Assert.Equal((true, 0, 0xFFFFFFFFu), (window.Open7C, window.Entries, window.IdF4));
        Assert.All(Rows(window), static row => Assert.Equal("", row.Trim()));
        using (var names = new EnbSymbolChatTests.Names("Ore", "Tin", "Gem")) window.ShowLines(3, &names.List);
        window.OnAction(Row + 2);
        using (var names = new EnbSymbolChatTests.Names("InvShipCargo", "Hat")) window.ShowLines(4, &names.List);
        Assert.Equal((4u, 2, -1, false), (window.IdF4, window.Entries, window.SelectedA8, window.ButtonsAC[1]!.IsEnabled()));
        Assert.Equal(["Cargo:", "Hat", "", "", "", "", ""], Rows(window).Select(static row => row.Trim()));
    });

    /// <summary>The numbers of the gadgets begin anew behind 0xFFFF (EnbGadget.NextNumber), so a new window can have those of one that is gone: nobody who still has an old one hits the new window by it. Who has a number is only
    /// the list of the keys of a view (gone with the window) and an event on its way; the focus, the front gadget and the mouse have the gadget itself. And no quiet frame takes one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NumbersThatAreUsedAgain() => _client.With(client =>
    {
        var view = client.MainView1354!;
        bool Click(uint number)
        {
            var e = new EnbInputEvent { Key = (ushort)number };
            return view.Dispatcher04.Dispatch(in e);
        }
        uint next = EnbGadget.NextNumber;
        Comes(client, 0xEB, 5, "a", "b");
        var old = Windows(client)[0];
        uint exit = old.ButtonsAC[Exit - 1]!.Number04, all = old.ButtonsAC[All - 1]!.Number04;
        EnbSymbolChatTests.PutMouseOn(old.ButtonsAC[All - 1]);
        Frame(client);
        var under = EnbGadget.FrontGadget;
        Assert.True(Click(exit));
        Frame(client);
        Assert.Empty(Windows(client));
        s_sent.Clear();
        Assert.False(Click(exit) || Click(all));                       // what was still on its way to it goes nowhere
        uint behind = EnbGadget.NextNumber;
        Assert.NotEqual(next, behind);
        for (int i = 0; i < 300; i++) Frame(client);
        Assert.Equal(behind, EnbGadget.NextNumber);                    // a quiet frame makes none and looks for none

        // The next ones go on behind the last; the same come only after all others, which is made so here.
        EnbGadget.NextNumber = next;
        Comes(client, 0xEB, 6, "a", "b");
        var now = Windows(client)[0];
        Assert.Equal((exit, all), (now.ButtonsAC[Exit - 1]!.Number04, now.ButtonsAC[All - 1]!.Number04));
        EnbGadget.NextNumber = Math.Max(behind, EnbGadget.NextNumber);
        Assert.NotSame(under, now.ButtonsAC[All - 1]);
        Assert.Equal((0, false), (old.Count3C, old.Open7C));
        Assert.True(Click(all));                                        // the new window's own, once
        Assert.Equal([Sent(0xED, 6, 1, "")], s_sent);
        Assert.False(now.Open7C);
        Assert.False(Click(all));
    });

    /// <summary>In a station it belongs to the view of the station.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InAStation() => _client.With(client =>
    {
        var shown = client.ActiveView1350;
        client.ActiveView1350 = client.CockpitView135C = new EnbPacketTestClient.Cockpit();
        uint used = 0;
        for (int i = 0; i < 3; i++)
        {
            used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            Comes(client, 0xEA, 77, "InvShipCargo", "Ore");      // the view of the station has no windows in this test, so nobody holds it
            Assert.Empty(Windows(client));
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        client.CockpitView135C = null;
        client.ActiveView1350 = shown;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => _client.With(client =>
    {
        string[] lines = ["InvShipEquipped", "a very long name of a thing that stands on the heap", "Ore", "4", "5", "6", "7", "8"];
        void Once(int i)
        {
            Comes(client, i % 2 == 0 ? 0xEA : 0xEB, i, lines);
            var window = Assert.Single(Windows(client));
            window.OnAction(Row + 1);
            window.OnAction(One);
            Frame(client);
            window.OnAction(i % 3 == 0 ? All : Exit);
            Frame(client);
            Assert.Empty(Windows(client));
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        (long, long, long, long, long, long) Now() => (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        for (int i = 0; i < 12; i++) Once(i);
        var before = Now();
        for (int i = 0; i < 102; i++) Once(i);
        Assert.Equal(before, Now());

        Comes(client, 0xEA, 1, lines);
        for (int i = 0; i < 5; i++) Frame(client);
        EnbAllocations.None(300, () => Frame(client));
    });
}
