using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;
using Both = EnbNext.Net7.Tests.NextModernVaultTests.Both;

namespace EnbNext.Net7.Tests;

/// <summary>The hold and the vault of the Modern UI as a list: a row does what its slot does among the icons, and the order is that of the list alone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextModernItemListTests : IDisposable
{
    private readonly NextModernVaultTests _globals = new();
    public void Dispose() => _globals.Dispose();

    private const int Slot = EnbOwnItemWindow.ItemSlot, Unknown = 999;

    // Of the hold: a pile, the same again, one alone, one that the player cannot use, one nobody has told of.
    private static readonly (int Slot, int Id, int Count)[] s_hold = [(3, 70, 40), (5, 70, 7), (9, 73, 1), (12, 85, 1), (14, Unknown, 2)];
    private static readonly (int Slot, int Id, int Count)[] s_vault = [(2, 70, 15), (6, 272, 1), (11, 273, 60)];

    private static void Fill(Both both)
    {
        for (int i = 0; i < 40; i++) both.Pair.Put(i, i < 18 ? -1 : -2, 0);
        for (int i = 0; i < 96; i++) both.Set(i, i < 24 ? -1 : -2, 0);
        foreach (var (slot, id, count) in s_hold) both.Pair.Put(slot, id, count, 1, 1);
        foreach (var (slot, id, count) in s_vault) both.Set(slot, id, count);
    }

    private static void See(EnbOwnStock window, bool list, int by = EnbOwnStock.ByName, bool down = false) => window.Restore((list, by, down));

    private static EnbUiPoint Middle(EnbOwnWindow window, int part, int index = 0) => window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center;

    /// <summary>The slots of the rows from the top, all of them.</summary>
    private static List<int> Rows(Both both, EnbOwnStock window)
    {
        var all = new List<int>();
        both.Pair.Point(new(3, 3));
        for (int i = 0; i < 60; i++) window.Wheeled(1, Middle(window, EnbOwnWindow.Body));
        for (int i = 0; i < 60; i++)
        {
            both.Frames(1);
            foreach (var hit in window.Hits.Where(static h => h.Part == Slot).OrderBy(static h => h.Bounds.Y)) if (!all.Contains(hit.Index)) all.Add(hit.Index);
            window.Wheeled(-1, Middle(window, EnbOwnWindow.Body));
        }
        for (int i = 0; i < 60; i++) window.Wheeled(1, Middle(window, EnbOwnWindow.Body));
        both.Frames(1);
        return all;
    }

    /// <summary>All that was asked of the server and of the player since the last time; then it is taken back.</summary>
    private static string Deeds(Both both)
    {
        var (pair, world) = (both.Pair, both.Pair.World);
        EnbInventoryTransaction here = pair.Windows.Cargo9C!.TransactionC4!, there = both.Theirs.TransactionC4!;
        var details = pair.Desk.Details;
        string said = string.Join("; ", [.. world.SentMoves.Select(static m => $"sent {m}"), .. world.Uses.Select(static u => $"used {u}"), .. world.Sorts.Select(static s => $"sorted {s}"), .. world.Chat.Select(static c => "said " + c), .. pair.Sounds.Select(static s => "heard " + s),
            $"hold {here.State00} {(here.State00 == 1 ? here.Quantity08!.Most44 : 0)}", $"vault {there.State00} {(there.State00 == 1 ? there.Quantity08!.Most44 : 0)}", world.Question34!.Open7C ? "thrown away?" : "",
            details.IsOpen ? $"details of {details.Shown.Slot} in {details.Shown.Data?.Kind50}" : ""]);
        here.Cancel();
        there.Cancel();
        world.Question34.Close();
        pair.CloseDetails();
        foreach (var list in (System.Collections.IList[])[world.SentMoves, world.Uses, world.Sorts, world.Chat, pair.Sounds]) list.Clear();
        return said;
    }

    /// <summary>Each click and each drag there is, from each kind of slot to each kind of place, with each button and key, in space, in a station and with a vendor.</summary>
    private static List<(string What, string Deeds)> Everything(Both both, bool holdAsList, bool vaultAsList)
    {
        var (pair, hold, vault) = (both.Pair, both.Pair.Here, both.Vault);
        Fill(both);
        See(hold, holdAsList);
        See(vault, vaultAsList);
        both.Frames();
        Deeds(both);
        var all = new List<(string, string)>();
        int? selling = null;
        var chosen = new List<int>();
        hold.ToSell = () => selling;
        hold.ChosenToSell = slot => chosen.Add(slot);
        (EnbOwnStock Window, int Slot)[] from = [(hold, 3), (hold, 9), (hold, 12), (hold, 14), (hold, 0), (vault, 2), (vault, 11), (vault, 0)];
        // Another item, the same one, an empty slot, in either window; beside the slots; beside the windows.
        (EnbOwnStock? Window, int Slot)[] to = [(hold, 9), (hold, 5), (hold, 1), (hold, 3), (vault, 6), (vault, 2), (vault, 1), (hold, -1), (vault, -1), (null, 0)];
        EnbUiPoint At((EnbOwnStock? Window, int Slot) place) => place.Window is null ? new(3, 3) : place.Slot < 0 ? new(place.Window.Bounds.X + 90, place.Window.Bounds.Y + 20) : Middle(place.Window, Slot, place.Slot);
        string Name((EnbOwnStock? Window, int Slot) place) => $"{place.Window?.Name ?? "space"} {place.Slot}";
        foreach (string where in (string[])["space", "station", "vendor"])
        {
            pair.World.IsStationShown = where != "space";
            pair.World.IsVendorOpen1298 = where == "vendor";
            selling = where == "vendor" ? -1 : null;
            foreach (byte button in (byte[])[1, 2, 4])
                foreach (ushort keys in (ushort[])[0, 0x100, 0x200, 0x300])
                    foreach (var start in from)
                    {
                        string what = $"{where}, button {button}, keys {keys:X}, {Name(start)}";
                        pair.Point(At(start));
                        pair.Press(button, keys);
                        pair.Release();
                        pair.Frame();
                        all.Add((what + " clicked", Deeds(both) + " chosen " + string.Join(",", chosen)));
                        chosen.Clear();
                        if (where != "station" || keys == 0x300) continue;
                        foreach (var end in to)
                        {
                            if (button == 4 && end.Slot != 1) continue;
                            pair.Point(At(start));
                            pair.Press(button, keys);
                            pair.Point(At(end));
                            bool dragged = pair.Desk.Dragged.IsOpen;
                            pair.Release();
                            pair.Frame();
                            all.Add(($"{what} to {Name(end)}", $"dragged {dragged} " + Deeds(both)));
                            Assert.False(pair.Desk.Dragged.IsOpen);
                        }
                    }
        }
        (hold.ToSell, hold.ChosenToSell) = (null, null);
        return all;
    }

    /// <summary>With the option at 0 the card of an item is there as soon as the mouse stands still, over an icon and over a row, in the hold and in the vault.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCardOfAnItemWaitsForNothing(bool list) => NextModernVaultTests.With(both =>
    {
        var (pair, hold, vault) = (both.Pair, both.Pair.Here, both.Vault);
        EnbClientStart.Options!.FindFloat("Interface_Tooltip_Delay"u8)->Value = 0f;
        pair.Desk.Clock = static () => 5000; // no time goes by
        Fill(both);
        both.Toggle();
        See(hold, list);
        See(vault, list);
        both.Frames();
        foreach (var (window, slot) in new (EnbOwnStock, int)[] { (hold, 3), (hold, 9), (vault, 6), (vault, 11) })
        {
            pair.Point(new(3, 3));
            pair.Frame();
            Assert.Null(pair.Desk.Tooltip.Shown);
            pair.Point(Middle(window, Slot, slot));
            pair.Frame();
            pair.Frame();
            Assert.Equal((Slot, slot), (window.Hover.Part, window.Hover.Index));
            Assert.NotNull(pair.Desk.Tooltip.Shown);
        }

        pair.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ARowDoesWhatItsSlotDoes() => NextModernVaultTests.With(both =>
    {
        Fill(both);
        both.Toggle();
        var icons = Everything(both, false, false);
        Assert.Contains(icons, static i => i.Deeds.Contains("sent (1, 3, 3, 6, 40)", StringComparison.Ordinal));
        Assert.Contains(icons, static i => i.Deeds.Contains("hold 1 40", StringComparison.Ordinal));
        Assert.Contains(icons, static i => i.Deeds.Contains("thrown away?", StringComparison.Ordinal));
        Assert.Contains(icons, static i => i.Deeds.Contains("details of 9", StringComparison.Ordinal));
        Assert.Contains(icons, static i => i.Deeds.Contains("Selling stack", StringComparison.Ordinal));
        Assert.Contains(icons, static i => i.Deeds.EndsWith("chosen 3", StringComparison.Ordinal));
        foreach (var (hold, vault) in ((bool, bool)[])[(true, true), (true, false), (false, true)])
        {
            var list = Everything(both, hold, vault);
            Assert.Equal(icons.Count, list.Count);
            for (int i = 0; i < icons.Count; i++) Assert.True(icons[i] == list[i], $"as a list: hold {hold}, vault {vault}\n{icons[i]}\n{list[i]}");
        }
        both.Pair.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOrderIsThatOfTheListAndTheEmptySlotsAreBelow() => NextModernVaultTests.With(both =>
    {
        var (pair, hold) = (both.Pair, both.Pair.Here);
        var world = pair.World;
        world.AddItem(400, 0xD, world.Icon1, "Bolt", 5, 100, 0x80, 80, 201);
        world.AddItem(401, 0xA, world.Icon1, "anvil", 2, 100, 0, 10, 103);
        world.AddItem(402, 0xE, world.Icon1, "Crane", 9, 1, 0, 10, 100);
        for (int i = 0; i < 40; i++) pair.Put(i, i < 20 ? -1 : -2, 0);
        pair.Put(1, 400, 30, 1, 1.5f);
        pair.Put(4, 401, 200, .5f, 2);
        pair.Put(6, 402, 1, .7f, 1);
        pair.Put(8, 400, 5, -1, -1);
        world.AddItem(403, 0xB, world.Icon1, "Dial", 0, 1, 0, 11, 110);
        pair.Put(9, Unknown, 3, 1, 1);
        both.Toggle();
        int[] empty = [.. Enumerable.Range(0, 20).Except([1, 4, 6, 8, 9])];
        int chosen = 0;
        hold.ViewChanged = () => chosen++;
        pair.Point(Middle(hold, EnbOwnStock.ViewButton));
        pair.Press(1);
        pair.Release();
        pair.Frame();
        Assert.Equal(((true, EnbOwnStock.ByName, false), 1), (hold.View, chosen));
        void Is(params int[] items) => Assert.Equal([.. items, 9, .. empty], Rows(both, hold));
        void Click(int column)
        {
            pair.Point(Middle(hold, EnbOwnStock.Column, column));
            pair.Press(1);
            pair.Release();
            pair.Frame();
        }

        Is(4, 1, 8, 6);
        // Each once and turned round: what has nothing there is last in both.
        foreach (var (column, up, down) in ((int, int[], int[])[])[(EnbOwnStock.ByLevel, [4, 1, 8, 6], [6, 1, 8, 4]), (EnbOwnStock.ByQuality, [6, 1, 4, 8], [4, 1, 6, 8]), (EnbOwnStock.ByStructure, [4, 6, 1, 8], [1, 6, 4, 8]),
            (EnbOwnStock.ByCount, [8, 1, 4, 6], [4, 1, 8, 6]), (EnbOwnStock.ByCategory, [4, 6, 1, 8], [1, 8, 6, 4]), (EnbOwnStock.ByName, [4, 1, 8, 6], [6, 1, 8, 4])])
        {
            Click(column);
            Is(up);
            Click(column);
            Assert.Equal((true, column, true), hold.View);
            Is(down);
        }

        Assert.Equal(13, chosen); // kept once for each click
        // Without a level: last there too.
        pair.Put(4, 403, 1, .5f, 2);
        See(hold, true, EnbOwnStock.ByLevel);
        Is(1, 8, 6, 4);
        See(hold, true, EnbOwnStock.ByLevel, true);
        Is(6, 1, 8, 4);
        pair.Put(4, 401, 200, .5f, 2);
        // What it is told of later comes among the others.
        world.AddItem(Unknown, 0xD, world.Icon1, "Axle", 1, 100, 0x80, 80, 201);
        See(hold, true);
        both.Frames();
        Assert.Equal([4, 9, 1, 8, 6, .. empty], Rows(both, hold));
        // The search and the kind: what matches, and the empty ones below it.
        pair.Point(Middle(hold, EnbOwnWindow.Line));
        pair.Press(1);
        pair.Release();
        foreach (char letter in "BOLT") pair.Put(letter);
        Assert.Equal([1, 8, .. empty], Rows(both, hold));
        pair.Put(0x1B);
        pair.Windows.Cargo9C!.FilterEC!.Select(4);
        both.Frames();
        Assert.Equal([4, .. empty], Rows(both, hold));
        pair.Windows.Cargo9C!.FilterEC!.Select(0);
        both.Frames();
        // Nothing was asked of the server, and every slot has what it had.
        Assert.Empty(world.Sorts);
        Assert.Empty(world.SentMoves);
        // No sort button, whose order is that of the slots; it is back among the icons.
        Assert.DoesNotContain(hold.Hits, static h => h.Part == EnbOwnInventory.SortButton);
        pair.Point(Middle(hold, EnbOwnStock.ViewButton));
        pair.Press(1);
        pair.Release();
        pair.Frame();
        Assert.Contains(hold.Hits, static h => h.Part == EnbOwnInventory.SortButton);
        Assert.Equal(Enumerable.Range(0, 20), hold.Hits.Where(static h => h.Part == Slot).Select(static h => h.Index));
        pair.Rig.Said.Clear();
    });

    /// <summary>Two clicks on the same spot, and what the server does after the first has come before the second: nothing is asked of another slot, and it is what the icons ask.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, EnbOwnStock.ByName)]
    [InlineData(false, EnbOwnStock.ByCount)]
    [InlineData(true, EnbOwnStock.ByName)]
    [InlineData(true, EnbOwnStock.ByCount)]
    public void TwoClicksOnTheSameSpotAreForTheSameSlot(bool down, int by) => NextModernVaultTests.With(both =>
    {
        var (pair, hold, world) = (both.Pair, both.Pair.Here, both.Pair.World);
        both.Toggle();
        pair.World.IsVendorOpen1298 = true;
        List<string> Clicks(EnbOwnStock window, int slot, byte button, ushort keys, bool list)
        {
            Fill(both);
            pair.Put(7, 70, 39, 1, 1);
            both.Set(8, 270, 15);
            pair.Point(new(3, 3));
            See(window, list, by, down);
            both.Frames();
            Deeds(both);
            var all = new List<string>();
            var at = Middle(window, Slot, slot);
            pair.Point(at);
            for (int i = 0; i < 3; i++)
            {
                pair.Press(button, keys);
                pair.Release();
                foreach (var move in world.SentMoves)
                {
                    Assert.Equal(slot, move.FromSlot);
                    // The server takes it: all, or one of them.
                    int left = (window == hold ? ((EnbInventoryData)pair.Windows.Cargo9C!.Data98!) : (EnbInventoryData)both.Theirs.Data98!).Items54.GetStackCount(slot) - move.Count;
                    if (window == hold) pair.Put(slot, left > 0 ? 70 : -1, left, 1, 1);
                    else both.Set(slot, left > 0 ? 70 : -1, left);
                }
                all.Add(Deeds(both));
                both.Frames();
                Assert.Equal(slot, window.Hits.Last(h => h.Bounds.Contains(at)).Index);
            }
            Assert.Contains("sent", all[0], StringComparison.Ordinal);
            return all;
        }

        foreach (var (window, slot) in ((EnbOwnStock, int)[])[(hold, 3), (both.Vault, 2)])
            foreach (var (button, keys) in ((byte, ushort)[])[(1, 0x100), (1, 0x200), (2, 0x100), (2, 0x200)])
                if (window == hold || button == 2) Assert.Equal(Clicks(window, slot, button, keys, false), Clicks(window, slot, button, keys, true));
        pair.Rig.Said.Clear();
    });

    /// <summary>As long as the mouse is on the rows each slot stays where it is; then they are put in order again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheRowsStandStillUnderTheMouse() => NextModernVaultTests.With(both =>
    {
        var (pair, hold) = (both.Pair, both.Pair.Here);
        Fill(both);
        both.Toggle();
        See(hold, true, EnbOwnStock.ByCount, true);
        both.Frames();
        List<int> Now() => [.. hold.Hits.Where(static h => h.Part == Slot).OrderBy(static h => h.Bounds.Y).Select(static h => h.Index).Distinct()];
        pair.Point(Middle(hold, Slot, 5));
        var first = Now();
        Assert.Equal([3, 5], first[..2]);
        // Another number, an item that goes, one that comes into an empty slot.
        pair.Put(5, 70, 90, 1, 1);
        pair.Put(3, -1, 0);
        pair.Put(0, 70, 95, 1, 1);
        both.Frames();
        Assert.Equal(first, Now());
        // The wheel puts nothing in order.
        pair.Put(0x102);
        both.Frames();
        pair.Put(0x101);
        both.Frames();
        Assert.Equal(first, Now());
        // Beside the rows, but in the window.
        pair.Point(new(hold.Bounds.X + 90, hold.Bounds.Y + 20));
        Assert.Equal([0, 5], Now()[..2]);
        Assert.True(Now().IndexOf(3) > Now().IndexOf(14));
        // A kind is chosen while the mouse is on the rows: what does not match goes. Then one that matched is another, and one comes.
        pair.Point(Middle(hold, Slot, 5));
        pair.Windows.Cargo9C!.FilterEC!.Select(1);
        both.Frames();
        var beams = Now();
        Assert.Equal([12, 9, 14], beams[..3]);
        Assert.DoesNotContain(5, beams);
        pair.Put(9, 70, 5, 1, 1);
        pair.Put(1, 70, 6, 1, 1);
        both.Frames();
        Assert.Equal(beams, Now());
        // One that had no row, for it did not match, and is empty now: below the others.
        pair.Put(5, -1, 0);
        both.Frames();
        Assert.Equal(beams, Now());
        for (int i = 0; i < 5; i++) pair.Put(0x102);
        both.Frames();
        Assert.Equal(5, Now()[^1]);
        for (int i = 0; i < 5; i++) pair.Put(0x101);
        pair.Point(new(3, 3));
        both.Frames();
        Assert.Equal(12, Now()[0]);
        Assert.DoesNotContain(9, Now());
        Assert.DoesNotContain(1, Now());
        pair.Rig.Said.Clear();
    });

    /// <summary>Another window lies over the mouse for a while and goes again, and the mouse has not moved: the same slot is under it as before.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheRowsStandStillAlsoUnderAnotherWindow() => NextModernVaultTests.With(both =>
    {
        var (pair, hold, desk) = (both.Pair, both.Pair.Here, both.Pair.Desk);
        var many = new EnbOwnHowMany(desk, () => desk.InTransaction(1));
        desk.Followers.Add(many);
        var before = EnbInventoryTransaction.AsksInstead;
        EnbInventoryTransaction.AsksInstead = many.AsksFor;
        try
        {
            Fill(both);
            both.Toggle();
            See(hold, true, EnbOwnStock.ByCount, true);
            both.Frames();
            int At() => hold.Hits.Last(h => h.Bounds.Contains(desk.Pointer)).Index;
            // A part of a pile is dropped on a row, and it is asked how many.
            pair.Point(Middle(hold, Slot, 3));
            pair.Press(1);
            pair.Point(Middle(hold, Slot, 5));
            pair.Release();
            both.Frames();
            Assert.True(many.IsOpen && desk.WindowAt(desk.Pointer) == many);
            pair.Put(5, 70, 90, 1, 1);
            both.Frames();
            Assert.True(pair.Put(0x1B));
            both.Frames();
            Assert.False(many.IsOpen);
            Assert.Equal(hold, desk.WindowAt(desk.Pointer));
            Assert.Equal(5, At());

            // The details of an item, which open at the mouse; so near to the edge of the screen they lie under it.
            pair.Point(new(3, 3));
            var row = hold.Hits.Last(static h => (h.Part, h.Index) == (Slot, 5)).Bounds;
            pair.Point(new(row.Right - 4, row.Center.Y));
            pair.Press(2);
            pair.Release();
            both.Frames();
            Assert.True(desk.Details.IsOpen && desk.WindowAt(desk.Pointer) == desk.Details);
            pair.Put(3, 70, 99, 1, 1);
            both.Frames();
            pair.CloseDetails();
            both.Frames();
            Assert.Equal(hold, desk.WindowAt(desk.Pointer));
            Assert.Equal(5, At());
            // It moves off them: in order again.
            pair.Point(new(3, 3));
            Assert.Equal(3, hold.Hits.Where(static h => h.Part == Slot).MinBy(static h => h.Bounds.Y).Index);
        }
        finally
        {
            EnbInventoryTransaction.AsksInstead = before;
            many.Leave();
            desk.Followers.Remove(many);
        }
        pair.Rig.Said.Clear();
    });

    /// <summary>The server changes something between the press and the release.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWasPickedUpIsWhatIsSentWhenItsRowMoves() => NextModernVaultTests.With(both =>
    {
        var (pair, hold) = (both.Pair, both.Pair.Here);
        Fill(both);
        both.Toggle();
        See(hold, true, EnbOwnStock.ByCount, true);
        both.Frames();
        int At(EnbUiPoint point) => hold.Hits.Last(h => h.Bounds.Contains(point)).Index;
        var first = Middle(hold, Slot, 3);
        pair.Point(first);
        pair.Press(1, 0x100);
        pair.Point(Middle(hold, Slot, 9));
        Assert.True(pair.Desk.Dragged.IsOpen);
        pair.Put(5, 70, 90, 1, 1);
        both.Frames();
        Assert.Equal(3, At(first));
        // Off the rows they are put in order, and what is held is what it was.
        pair.Point(Middle(both.Vault, Slot, 1));
        both.Frames();
        Assert.Equal(5, At(first));
        pair.Release();
        pair.Frame();
        Assert.Equal((1, 3, 3, 1, 40), Assert.Single(pair.World.SentMoves));
        Deeds(both);
        // Under a click they stay.
        pair.Point(first);
        pair.Press(2);
        pair.Put(3, 70, 99, 1, 1);
        both.Frames();
        pair.Release();
        both.Frames();
        Assert.True(pair.Desk.Details.IsOpen);
        Assert.Equal(5, pair.Desk.Details.Shown.Slot);
        pair.CloseDetails();
        // The light and what is said go by the row that lies under the mouse, also when that did not move.
        pair.Point(new(3, 3));
        pair.Point(first);
        Assert.Equal((Slot, 3), hold.Hover);
        pair.Put(0x102);
        both.Frames();
        Assert.Equal((Slot, At(first)), hold.Hover);
        Assert.NotEqual(3, At(first));
        pair.Rig.Said.Clear();
    });

    /// <summary>The name keeps its room: first the category goes, then the structure. What it is in the order of stays, also without its column, and everything is inside of the window.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 6)]
    [InlineData(1.28, 5)] // as 800 x 600
    [InlineData(1.5, 4)] // the largest scale there is for 1024 x 768
    [InlineData(1.6, 4)] // as 640 x 480, the smallest there is
    public void TheNameKeepsItsRoom(double scale, int columns) => NextModernVaultTests.With(both =>
    {
        var (pair, hold) = (both.Pair, both.Pair.Here);
        Fill(both);
        both.Toggle();
        foreach (var window in (EnbOwnStock[])[hold, both.Vault])
        {
            See(window, true, EnbOwnStock.ByCategory, true);
            both.Frames();
            var headings = window.Hits.Where(static h => h.Part == EnbOwnStock.Column).ToList();
            Assert.Equal(columns, headings.Count);
            Assert.True(headings[0].Bounds.Width >= 140 * pair.Desk.Unit - 1);
            Assert.Equal((true, EnbOwnStock.ByCategory, true), window.View);
            foreach (var hit in window.Hits) Assert.True(hit.Bounds.X >= window.Bounds.X - 1 && hit.Bounds.Right <= window.Bounds.Right + 1 && hit.Bounds.Bottom <= window.Bounds.Bottom + 1, hit.ToString());
            Assert.True(window.Bounds.Y >= 0 && window.Bounds.Bottom <= pair.Desk.Size.Height + 1 && window.Bounds.Right <= pair.Desk.Size.Width + 1);
        }
        pair.Rig.Said.Clear();
    }, scale);

    /// <summary>The slots of a window that are lit, by the picture of the light.</summary>
    private static List<int> Lit(EnbOwnWindow window) => [.. window.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot && window.Elements.OfType<EnbInterfaceTextElement>().Any(e => Math.Abs(e.Bounds.Center.X - h.Bounds.Center.X) + Math.Abs(e.Bounds.Center.Y - h.Bounds.Center.Y) < .01
        && ReferenceEquals(e.Texture, EnbModernIcons.SlotHighlight((int)Math.Round(e.Bounds.Width * window.Desk.Scale), (int)Math.Round(e.Bounds.Height * window.Desk.Scale))))).Select(static h => h.Index).Distinct()];

    /// <summary>While an item is dragged the place it would go to is lit, in the list and among the icons, and no other; where nothing happens nothing is lit. What is sent when it is let go is the lit place.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePlaceItGoesToIsLit(bool list) => NextModernVaultTests.With(both =>
    {
        var (pair, hold, vault) = (both.Pair, both.Pair.Here, both.Vault);
        Fill(both);
        both.Toggle();
        See(hold, list);
        See(vault, list);
        both.Frames();
        Deeds(both);
        foreach (var (from, start) in ((EnbOwnStock, int)[])[(hold, 3), (vault, 2)])
            foreach (var (to, end) in ((EnbOwnStock?, int)[])[(hold, 9), (hold, 1), (vault, 6), (vault, 1), (from, start), (hold, -1), (null, 0)])
            {
                pair.Point(Middle(from, Slot, start));
                pair.Press(1, 0x100);
                pair.Point(new(3, 3)); // on its way, also back to where it came from
                pair.Point(to is null ? new(3, 3) : end < 0 ? new(to.Bounds.X + 90, to.Bounds.Y + 20) : Middle(to, Slot, end));
                both.Frames(2);
                string what = $"{from.Name} {start} to {to?.Name} {end}";
                Assert.True(pair.Desk.Dragged.IsOpen, what);
                bool goes = to is not null && end >= 0 && (to, end) != (from, start);
                Assert.Equal((what, goes && to == hold ? $"{end}" : "", goes && to == vault ? $"{end}" : ""), (what, string.Join(",", Lit(hold)), string.Join(",", Lit(vault))));
                pair.Release();
                both.Frames(2);
                Assert.Equal((what, goes ? 1 : 0), (what, pair.World.SentMoves.Count));
                if (goes) Assert.Equal((to == hold ? 1 : 3, end), (pair.World.SentMoves[0].To, pair.World.SentMoves[0].ToSlot));
                pair.Point(new(3, 3));
                both.Frames(1);
                Assert.Empty(Lit(hold).Concat(Lit(vault)));
                Deeds(both);
            }

        pair.Rig.Said.Clear();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWheelTurnsWhileAnItemIsHeld(bool list) => NextModernVaultTests.With(both =>
    {
        var (pair, vault) = (both.Pair, both.Vault);
        for (int i = 0; i < 96; i++) both.Set(i, i < 90 ? 270 + i % 9 : -1, 1 + i);
        for (int i = 0; i < 28; i++) pair.Put(i, i == 4 ? 70 : -1, i == 4 ? 30 : 0);
        both.Toggle();
        See(vault, list);
        both.Frames();
        pair.Point(Middle(pair.Here, Slot, 4));
        pair.Press(1, 0x100);
        pair.Point(vault.Bounds.Center);
        Assert.True(pair.Desk.Dragged.IsOpen);
        Assert.DoesNotContain(vault.Hits, static h => (h.Part, h.Index) == (Slot, 95));
        for (int i = 0; i < 60; i++) Assert.True(pair.Put(0x102));
        both.Frames();
        Assert.True(pair.Desk.Dragged.IsOpen);
        pair.Point(Middle(vault, Slot, 95));
        pair.Release();
        pair.Frame();
        Assert.Equal((1, 4, 3, 95, 30), Assert.Single(pair.World.SentMoves));
        Deeds(both);
        pair.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietListMakesNothing() => NextModernVaultTests.With(both =>
    {
        Fill(both);
        both.Toggle();
        See(both.Pair.Here, true);
        See(both.Vault, true);
        both.Frames();
        both.Pair.Point(Middle(both.Vault, Slot, 2));
        void Quiet()
        {
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Vault.Layouts + both.Pair.Here.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Vault.Layouts + both.Pair.Here.Layouts);
        both.Pair.Rig.Said.Clear();
    });
}
