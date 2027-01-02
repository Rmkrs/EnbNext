using SDL;
using EnbNext.Assets;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Not in the original client: the vault in space with the Modern UI, only to look at, in the whole client: whatever is done with the mouse and the keys on it, the server hears nothing of it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextVaultInSpaceTests : IDisposable
{
    private const int Slots = 96, Ore = 70, Beam = 71, Move = 0x27;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-vault-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static EnbLocalPlayerAuxData* Tree(EnbSClient session) => (EnbLocalPlayerAuxData*)((IEnbInterfaceClient)session).PlayerTree12C0;

    private static void Put(EnbItemAuxData* item, int id, int count)
    {
        EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
        EnbItemsTestWorld.Set(&item->StackCount, count);
    }

    // Two kinds of things in the vault, a few empty slots behind them, and the same in the hold; the rest of the vault is not the player's yet.
    private static void Fill(EnbSClient session)
    {
        foreach (var (id, type, name) in new[] { (Ore, 0xD, "Ore"), (Beam, 0xE, "Beam") })
            EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(id).Int(80, 2, type).Byte(1).Append(new EnbPacketTestFrame().Int(0)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, 1, 2).Net(5, 100, 0).Int(0x80).Shared(name).Shared("").Shared(""));
        for (int i = 0; i < Slots; i++) Put((EnbItemAuxData*)Tree(session)->SecureInventory.Begin[i], i < 6 ? i % 2 == 0 ? Ore : Beam : i < 12 ? -1 : -2, i < 6 ? 1 + i * 2 : 0);
        var hold = EnbItemsTestWorld.InventoryOf(session.GetPlayerObject()!);
        for (int i = 0; i < 6; i++) Put((EnbItemAuxData*)hold->Cargo.Begin[i], i < 3 ? Ore : -1, i < 3 ? 4 : 0);
        var windows = (EnbPlayerWindows)session.Player1284!;
        windows.VaultA0!.Data98!.Refresh();
        windows.Cargo9C!.Data98!.Refresh();
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingIsSentWhateverIsDone(bool asList) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var things = client.Own.Things!;
        var modern = things.Modern!;
        var (desk, vault, hold) = (things.Desk, modern.Vault, modern.Hold);
        var windows = (EnbPlayerWindows)session.Player1284!;
        // The server wants to hear of every window and every item that is looked at.
        EnbItemsTestWorld.Set(&Tree(session)->ClientSendUITriggers, 1);
        foreach (int i in Enumerable.Range(0, Slots)) Put((EnbItemAuxData*)Tree(session)->SecureInventory.Begin[i], -2, 0);
        windows.VaultA0!.Data98!.Refresh();
        hands.Heard();
        List<int> Sent()
        {
            List<int> all = [];
            while (server.Seen.TryTake(out var one, 150)) all.Add(one.Opcode);
            return all;
        }

        void Quiet(string what)
        {
            hands.Heard();
            var sent = Sent();
            Assert.True(sent.Count == 0, what + " sent " + string.Join(' ', sent.Select(static o => o.ToString("X"))));
        }

        // By its button, before the server has told what is in it.
        Sent();
        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Vault));
        Assert.True(vault.IsOpen);
        Assert.False(hold.IsOpen);
        Quiet("its button");
        Assert.DoesNotContain(vault.Hits, static h => h.Part == EnbOwnItemWindow.ItemSlot);
        Fill(session);
        hands.Heard();
        Sent();
        if (asList)
        {
            hands.Click(vault, vault.Hits.Single(static h => h.Part == EnbOwnStock.ViewButton));
            Assert.True(vault.IsList);
        }
        else Assert.False(vault.IsList);

        Assert.DoesNotContain(vault.Hits, static h => h.Part == EnbOwnVault.SortButton);
        Assert.Equal(12, vault.Hits.Where(static h => h.Part == EnbOwnItemWindow.ItemSlot).Select(static h => h.Index).Distinct().Count());
        Quiet("the view");

        // Each of its places with both buttons, alone, with Shift and with Ctrl; what is looked at closely closes again.
        var held = new (SDL_Scancode Place, uint Sign, SDL_Keymod With)?[] { null, (SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, SDL_Keymod.SDL_KMOD_LSHIFT), (SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, SDL_Keymod.SDL_KMOD_LCTRL) };
        foreach (var with in held)
            foreach (byte button in new byte[] { 1, 3 })
                foreach (var (part, index) in vault.Hits.Where(static h => h.Part != EnbOwnWindow.CloseButton && !(h.Part == EnbOwnItemWindow.ItemSlot && h.Index > 7)).Select(static h => (h.Part, h.Index)).Distinct().ToArray())
                {
                    if (part == EnbOwnStock.ViewButton || vault.Hits.LastOrDefault(h => (h.Part, h.Index) == (part, index)) is not { Bounds.Width: > 0 } place) continue;
                    if (with is { } down) hands.With(down.Place, down.Sign, down.With, true);
                    hands.Move(desk, place.Bounds.Center);
                    hands.Button(true, button);
                    hands.Button(false, button);
                    if (with is { } up) hands.With(up.Place, up.Sign, default, false);
                    if (desk.Details.IsOpen) desk.Details.Close();
                    if (desk.Menu.IsOpen) desk.Menu.Close();
                    if (vault.KindsOpen) hands.Escape();
                    Assert.True(vault.IsOpen);
                }

        Quiet("the clicks");
        Assert.Equal(asList, vault.IsList);

        // The hold beside it: to and fro, out into space, onto the action bar, and within.
        Assert.True(windows.Open(EnbPlayerWindows.Cargo));
        hands.UntilHeard(() => hold.IsOpen && hold.Hits.Any(static h => h.Part == EnbOwnItemWindow.ItemSlot), "the hold");
        hands.Heard();
        Sent();
        EnbUiPoint In(EnbOwnWindow window, int slot) => window.Hits.Last(h => h.Part == EnbOwnItemWindow.ItemSlot && h.Index == slot).Bounds.Center;
        var bar = modern.Screen.Bar;
        EnbUiPoint space = new(desk.Size.Width / 2, desk.Size.Height * .42);
        foreach (byte button in new byte[] { 1, 3 })
            foreach (var (from, to, what) in new[]
            {
                (In(vault, 0), In(hold, 4), "the vault into the hold"), (In(vault, 0), In(hold, 0), "the vault onto the same in the hold"), (In(hold, 0), In(vault, 8), "the hold into the vault"), (In(hold, 0), In(vault, 0), "the hold onto the same in the vault"),
                (In(vault, 0), In(vault, 9), "within the vault"), (In(vault, 1), space, "the vault into space"), (In(vault, 1), bar.SlotBounds(0).Center, "the vault onto the bar"),
            })
            {
                hands.Move(desk, from);
                hands.Button(true, button);
                hands.Move(desk, new(from.X + 9, from.Y + 2));
                Assert.Equal(what.StartsWith("the hold", StringComparison.Ordinal), desk.Dragged.IsOpen);
                hands.Move(desk, to);
                hands.Button(false, button);
                if (desk.Details.IsOpen) desk.Details.Close();
                Assert.False(desk.Dragged.IsOpen || session.ShownQuestion is { Open7C: true } || modern.HowMany.IsOpen, what);
                Quiet(what);
            }

        Assert.All(Enumerable.Range(0, 12), i => Assert.Null(bar.ContentsOf(i)));

        // Past the windows: where a move and a sort begin, and where their packets are made.
        IEnbInterfaceClient theirs = session;
        foreach (var (from, to) in new[] { (3, 1), (1, 3), (3, 3), (3, 0xB), (2, 3), (3, 2) })
        {
            Assert.False(windows.VaultA0.TransactionC4!.Start(from, 0, 1, true, to, 8));
            Assert.Equal(0, windows.VaultA0.TransactionC4.State00);
            theirs.SendInventoryTransaction(from, 0, to, 8, 1);
        }

        windows.VaultA0.SortBy(false);
        windows.VaultA0.SortBy(true);
        theirs.SendInventorySort(3, 1, 2, 3, false);
        theirs.SendUseItem(3, 0);
        Quiet("what goes past the windows");
        // The hold is as ever.
        Assert.True(windows.Cargo9C!.TransactionC4!.Start(1, 0, 1, true, 1, 4));
        hands.Heard();
        Assert.Equal([Move], Sent());

        // Closed by its cross, and its key opens it.
        hands.Click(vault, vault.Hits.Last(static h => h.Part == EnbOwnWindow.CloseButton));
        Assert.False(vault.IsOpen);
        Quiet("its cross");
        Assert.True(windows.OnAction(EnbPlayerWindows.VaultKey));
        hands.Heard();
        Assert.True(vault.IsOpen);
        Assert.True(windows.OnAction(EnbPlayerWindows.VaultKey));
        hands.Heard();
        Assert.False(vault.IsOpen);
        Quiet("its key");
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
