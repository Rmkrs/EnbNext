using SDL;
using EnbNext.Assets;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Not in the original client: slots of the hold and the vault that the player has locked, in the whole client with the Modern UI.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextLockedSlotsTests : IDisposable
{
    private const int Ore = 70, Beam = 71, Move = 0x27, Hold = 1, Vault = 3;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-locks-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static EnbItemAuxData* In(EnbSClient session, int inventory, int slot)
        => (EnbItemAuxData*)(inventory == Vault ? ((EnbLocalPlayerAuxData*)((IEnbInterfaceClient)session).PlayerTree12C0)->SecureInventory.Begin[slot] : EnbItemsTestWorld.InventoryOf(session.GetPlayerObject()!)->Cargo.Begin[slot]);

    private static void Put(EnbSClient session, int inventory, int slot, int id, int count)
    {
        var item = In(session, inventory, slot);
        EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
        EnbItemsTestWorld.Set(&item->StackCount, count);
        var windows = (EnbPlayerWindows)session.Player1284!;
        windows.VaultA0!.Data98!.Refresh();
        windows.Cargo9C!.Data98!.Refresh();
    }

    // As in a tree that has just been made: nothing in it, and nothing of it from the server.
    private static void Untold(EnbSClient session, int inventory, int slot)
    {
        Put(session, inventory, slot, -1, 0);
        var item = In(session, inventory, slot);
        (item->ItemTemplateID.Property.State, item->StackCount.Property.State) = (0, 0);
    }

    private static void Fill(EnbSClient session)
    {
        foreach (var (id, type, name) in new[] { (Ore, 0xD, "Ore"), (Beam, 0xE, "Beam") })
            EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(id).Int(80, 2, type).Byte(1).Append(new EnbPacketTestFrame().Int(0)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, 1, 2).Net(5, 100, 0).Int(0x80).Shared(name).Shared("").Shared(""));
        for (int i = 0; i < 96; i++) Put(session, Vault, i, i < 4 ? Ore : i < 12 ? -1 : -2, i < 4 ? 5 : 0);
        for (int i = 0; i < 6; i++) Put(session, Hold, i, i == 1 ? Beam : i < 3 ? Ore : -1, i == 1 ? 1 : i < 3 ? 4 : 0);
    }

    private sealed class Seat : IDisposable
    {
        public readonly Whole Client;
        public readonly EnbSClient Session;
        public readonly Hands Hands;
        private readonly EnbHostNetworkTests.Server _server;
        public EnbOwnModern Modern => Client.Own.Things!.Modern!;
        public EnbOwnDesk Desk => Client.Own.Things!.Desk;
        public EnbPlayerWindows Windows => (EnbPlayerWindows)Session.Player1284!;

        public Seat(string root, EnbHostNetworkTests.Server server, bool station)
        {
            _server = server;
            Client = new(root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, folder: Path.Combine(root, "client"));
            Session = NextTypingTests.Enters(Client, station);
            Hands = new(Client);
            Hands.Heard();
            Assert.True(Windows.OnAction(EnbPlayerWindows.VaultKey));
            Hands.Heard();
            if (!Modern.Hold.IsOpen) Assert.True(Windows.Open(EnbPlayerWindows.Cargo));
            Fill(Session);
            Hands.UntilHeard(() => Modern.Vault.Hits.Any(static h => h.Part == EnbOwnItemWindow.ItemSlot) && Modern.Hold.Hits.Any(static h => h.Part == EnbOwnItemWindow.ItemSlot), "both windows");
            Hands.Heard();
            Sent();
        }

        public void Dispose() => Client.Dispose();

        public List<int> Sent()
        {
            List<int> all = [];
            while (_server.Seen.TryTake(out var one, 150)) all.Add(one.Opcode);
            return all;
        }

        public EnbUiPoint At(int inventory, int slot) => (inventory == Vault ? (EnbOwnWindow)Modern.Vault : Modern.Hold).Hits.Last(h => h.Part == EnbOwnItemWindow.ItemSlot && h.Index == slot).Bounds.Center;

        /// <summary>By the button in the details of the item.</summary>
        public void Lock(int inventory, int slot)
        {
            Hands.Move(Desk, At(inventory, slot));
            Hands.Button(true, 3);
            Hands.Button(false, 3);
            Assert.True(Desk.Details.IsOpen);
            Hands.Click(Desk.Details, Desk.Details.Hits.Single(static h => h.Part == EnbOwnDetails.LockButton));
            Desk.Details.Close();
            Hands.Heard();
        }

        public void Drag(EnbUiPoint from, EnbUiPoint to, byte button = 3)
        {
            Hands.Move(Desk, from);
            Hands.Button(true, button);
            Hands.Move(Desk, new(from.X + 9, from.Y + 2));
            Hands.Move(Desk, to);
            Hands.Button(false, button);
            Hands.Heard();
            Assert.False(Desk.Dragged.IsOpen);
        }

        public void Quick(int inventory, int slot, bool all)
        {
            Hands.Move(Desk, At(inventory, slot));
            if (all) Hands.With(SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, SDL_Keymod.SDL_KMOD_LSHIFT, true);
            else Hands.With(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, SDL_Keymod.SDL_KMOD_LCTRL, true);
            Hands.Button(true, 3);
            Hands.Button(false, 3);
            if (all) Hands.With(SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, default, false);
            else Hands.With(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, default, false);
        }

        /// <summary>A click with these keys held; 1 is the left button and 3 the right one.</summary>
        public void Click(int inventory, int slot, byte button, bool ctrl, bool shift)
        {
            Hands.Move(Desk, At(inventory, slot));
            if (ctrl) Hands.With(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, SDL_Keymod.SDL_KMOD_LCTRL, true);
            if (shift) Hands.With(SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, SDL_Keymod.SDL_KMOD_LSHIFT | (ctrl ? SDL_Keymod.SDL_KMOD_LCTRL : default), true);
            Hands.Button(true, button);
            Hands.Button(false, button);
            if (shift) Hands.With(SDL_Scancode.SDL_SCANCODE_LSHIFT, 0x400000E1, default, false);
            if (ctrl) Hands.With(SDL_Scancode.SDL_SCANCODE_LCTRL, 0x400000E0, default, false);
        }

        public int Lines(string text)
        {
            var (all, count) = (Client.Own.Lines, 0);
            for (long i = all.First; i < all.End; i++) if (all[i].Text.Contains(text, StringComparison.Ordinal)) count++;
            return count;
        }
    }

    /// <summary>Nothing of the player's moves what is in a locked slot, or puts something there; each time he is told. What is in the other slots moves as ever.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingMovesIt() => EnbHostLoopTests.Alone(server =>
    {
        using var seat = new Seat(_root, server, true);
        var (modern, locks) = (seat.Modern, seat.Session.OwnLocks!);
        Assert.DoesNotContain(modern.Hold.Hits, static h => h.Tip == "Not while a slot is locked.");
        seat.Lock(Hold, 0);
        seat.Lock(Vault, 1);
        Assert.Empty(seat.Sent());
        Assert.True(locks.IsLocked(Hold, 0) && locks.IsLocked(Vault, 1) && !locks.IsLocked(Hold, 1) && !locks.IsLocked(Hold, 2) && !locks.IsLocked(Vault, 0));

        const string Said = "That slot is locked.";
        foreach (var (what, does, says) in new (string, Action, int)[]
        {
            ("into the vault", () => seat.Drag(seat.At(Hold, 0), seat.At(Vault, 8)), 1), ("within the hold", () => seat.Drag(seat.At(Hold, 0), seat.At(Hold, 4)), 1), ("onto it", () => seat.Drag(seat.At(Hold, 2), seat.At(Hold, 0)), 1),
            ("out of the vault onto it", () => seat.Drag(seat.At(Vault, 0), seat.At(Hold, 0)), 1), ("out of the vault", () => seat.Drag(seat.At(Vault, 1), seat.At(Hold, 4)), 1), ("how many", () => seat.Drag(seat.At(Hold, 0), seat.At(Hold, 4), 1), 1),
            ("one with Ctrl", () => seat.Quick(Hold, 0, false), 1), ("all with Shift", () => seat.Quick(Hold, 0, true), 1), ("out of the vault with Shift", () => seat.Quick(Vault, 1, true), 1),
            ("the sort of the hold", () => seat.Windows.Cargo9C!.SortBy(false), 0), ("the sort of the vault", () => seat.Windows.VaultA0!.SortBy(true), 0),
            ("its packet", () => ((IEnbInterfaceClient)seat.Session).SendInventoryTransaction(Hold, 0, Hold, 4, 1), 0), ("the packet of a sort", () => ((IEnbInterfaceClient)seat.Session).SendInventorySort(Hold, 1, 2, 3, false), 0),
            ("sold", () => Assert.False(seat.Windows.Cargo9C!.TransactionC4!.Start(Hold, 0, 1, true, 4, 0)), 1), ("traded", () => Assert.False(seat.Windows.Cargo9C!.TransactionC4!.Start(Hold, 0, 1, true, 0x10, 0)), 1),
            ("thrown away", () => Assert.False(seat.Windows.Cargo9C!.TransactionC4!.Start(Hold, 0, 1, true, 0xB, -1)), 1), ("equipped", () => Assert.False(seat.Windows.Cargo9C!.TransactionC4!.Start(Hold, 0, 1, true, 2, 1)), 1),
        })
        {
            int before = seat.Lines(Said);
            does();
            seat.Hands.Heard();
            var sent = seat.Sent();
            Assert.True(sent.Count == 0, what + " sent " + string.Join(' ', sent.Select(static o => o.ToString("X"))));
            Assert.True(seat.Lines(Said) == before + says, what + ": " + (seat.Lines(Said) - before));
            Assert.False(modern.HowMany.IsOpen || seat.Session.ShownQuestion is { Open7C: true }, what);
        }

        Assert.Equal(2, seat.Lines("Not sorted: a slot is locked."));
        Assert.Equal(0, seat.Lines("Transferring"));
        Assert.Contains(modern.Hold.Hits, static h => h is { Part: EnbOwnInventory.SortButton, Tip: "Not while a slot is locked." });
        Assert.Contains(modern.Vault.Hits, static h => h is { Part: EnbOwnVault.SortButton, Tip: "Not while a slot is locked." });

        // The others.
        seat.Drag(seat.At(Hold, 2), seat.At(Hold, 4));
        Assert.Equal([Move], seat.Sent());
        seat.Quick(Vault, 2, true);
        Assert.Equal([Move], seat.Sent());

        // No longer locked.
        seat.Lock(Hold, 0);
        Assert.False(locks.HasAny(Hold));
        seat.Drag(seat.At(Hold, 0), seat.At(Hold, 4));
        Assert.Equal([Move], seat.Sent());
        seat.Windows.Cargo9C!.SortBy(false);
        seat.Hands.Heard();
        Assert.Single(seat.Sent());
        Assert.DoesNotContain(seat.Client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Every click with Ctrl, Shift or both on the hold and the vault, in space and in a station, with a trade or a vendor open or neither: what moves an item moves none out of a locked slot, and the player is told; what does nothing says nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachClickWithAKeyIsRefused(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var seat = new Seat(_root, server, station);
        var session = seat.Session;
        seat.Lock(Hold, 0);
        seat.Lock(Vault, 1);
        List<string> wrong = [];
        int moves = 0;
        foreach (string open in station ? new[] { "nothing", "trade", "vendor" } : ["nothing", "trade"])
        {
            if (open == "trade") session.ShownTrade!.Open();
            if (open == "vendor")
            {
                ((EnbStationView)session.ActiveView1350!).OpenWindow(EnbStationView.Talk, 777);
                EnbStationTestWorld.Packet(session, 0x54, new EnbPacketTestFrame().Text("Welcome to my shop.").Text("").Byte(1).Int(3).Text("Thank you."));
                EnbStationTestWorld.Packet(session, 0x56, new EnbPacketTestFrame().Int(5));
            }

            seat.Hands.Heard();
            seat.Hands.Heard();
            Assert.Equal((open == "trade", open == "vendor"), (session.ShownTrade is { Open7C: true }, ((IEnbInterfaceClient)session).IsVendorOpen1298));
            foreach (int inventory in new[] { Hold, Vault })
                foreach (byte button in new byte[] { 1, 3 })
                    foreach (var (ctrl, shift) in new[] { (true, false), (false, true), (true, true) })
                    {
                        string what = $"{open}, {(inventory == Hold ? "hold" : "vault")}, button {button}{(ctrl ? " Ctrl" : "")}{(shift ? " Shift" : "")}";
                        bool should = button == 3 ? station || open == "trade" && inventory == Hold : open == "vendor" && inventory == Hold;
                        seat.Sent();
                        seat.Click(inventory, 2, button, ctrl, shift);
                        seat.Hands.Heard();
                        int free = seat.Sent().Count(static o => o == Move), before = seat.Lines("That slot is locked.");
                        seat.Click(inventory, inventory == Hold ? 0 : 1, button, ctrl, shift);
                        seat.Hands.Heard();
                        int locked = seat.Sent().Count(static o => o == Move), said = seat.Lines("That slot is locked.") - before;
                        if ((free, locked, said) != (should ? (1, 0, 1) : (0, 0, 0))) wrong.Add($"{what}: {free} {locked} {said}");
                        moves += free;
                    }

            if (open == "trade") session.ShownTrade!.Close();
            seat.Hands.Heard();
        }

        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        Assert.Equal(station ? 21 : 3, moves);
        Assert.DoesNotContain(seat.Client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The details lie over the icons of the hold: what is chosen for all windows is not theirs, and their gear has only their own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDetailsKeepTheirOwnBackground() => EnbHostLoopTests.Alone(server =>
    {
        using var seat = new Seat(_root, server, true);
        var (desk, details) = (seat.Desk, seat.Desk.Details);
        float Solid(EnbOwnWindow window) => window.Elements.OfType<EnbOwnFrame>().First().Opacity;
        desk.Grounds.SetAll(.3);
        seat.Hands.Move(desk, seat.At(Hold, 0));
        seat.Hands.Button(true, 3);
        seat.Hands.Button(false, 3);
        seat.Hands.Heard();
        Assert.Equal((.3f, 1f), (Solid(seat.Modern.Hold), Solid(details)));
        seat.Hands.Click(details, details.Hits.Single(static h => h.Part == EnbOwnWindow.Gear));
        seat.Hands.Heard();
        Assert.Equal(["Background"], desk.Menu.Entries.Select(static e => e.Label));
        var at = desk.Menu.TrackOf("Background")!.Value.Center;
        seat.Hands.Move(desk, at);
        seat.Hands.Button(true);
        seat.Hands.Button(false);
        seat.Hands.Heard();
        float chosen = Solid(details);
        Assert.InRange(chosen, .45f, .55f);
        Assert.Equal(.3f, Solid(seat.Modern.Hold));
        desk.Grounds.SetAll(.8);
        seat.Hands.Heard();
        Assert.Equal((.8f, chosen), (Solid(seat.Modern.Hold), Solid(details)));
    });

    /// <summary>A lock belongs to the kind of item: with more or less of it it stays; with another one there it holds no more, and is forgotten, but not before the server has told of the slot. It is kept for the character and there again in the next client; with the original interface nothing is locked.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItBelongsToWhatLiesThere() => EnbHostLoopTests.Alone(server =>
    {
        using (var seat = new Seat(_root, server, false))
        {
            var locks = seat.Session.OwnLocks!;
            seat.Lock(Hold, 0);
            seat.Lock(Hold, 2);
            seat.Lock(Vault, 3); // only looked at in space, but locked there too
            Assert.Empty(seat.Sent());
            Put(seat.Session, Hold, 0, Ore, 99);
            seat.Hands.Heard();
            Assert.True(locks.IsLocked(Hold, 0));
            // The server has not told of the vault yet, nor of the hold: as if they were empty, for as long as it takes.
            for (int i = 0; i < 96; i++) Untold(seat.Session, Vault, i);
            for (int i = 0; i < 6; i++) Untold(seat.Session, Hold, i);
            seat.Hands.Heard();
            Assert.False(locks.IsLocked(Hold, 0) || locks.IsLocked(Vault, 3));
            // The one comes before the other, and not all of it at once.
            for (int i = 1; i < 6; i++) Put(seat.Session, Hold, i, i == 1 ? Beam : i < 3 ? Ore : -1, i < 3 ? 1 : 0);
            seat.Hands.Heard();
            Put(seat.Session, Hold, 0, Ore, 4);
            seat.Hands.Heard();
            for (int i = 0; i < 96; i++) Put(seat.Session, Vault, i, i < 4 ? Ore : i < 12 ? -1 : -2, i < 4 ? 5 : 0);
            seat.Hands.Heard();
            Assert.True(locks.IsLocked(Hold, 0) && locks.IsLocked(Hold, 2) && locks.IsLocked(Vault, 3));
            // Told of, and empty; and with something else in it.
            seat.Lock(Vault, 0);
            Put(seat.Session, Vault, 0, Beam, 1);
            Assert.False(locks.IsLocked(Vault, 0));
            seat.Hands.Heard();
            Put(seat.Session, Vault, 0, Ore, 5);
            Assert.False(locks.IsLocked(Vault, 0));
            Put(seat.Session, Hold, 0, -1, 0);
            seat.Hands.Heard();
            Put(seat.Session, Hold, 0, Ore, 4);
            seat.Hands.Heard();
            Assert.False(locks.IsLocked(Hold, 0));
            Assert.True(locks.IsLocked(Hold, 2) && locks.IsLocked(Vault, 3));
            seat.Client.Host.End();
        }

        using (var seat = new Seat(_root, server, true))
        {
            var locks = seat.Session.OwnLocks!;
            Assert.True(!locks.IsLocked(Hold, 0) && locks.IsLocked(Hold, 2) && locks.IsLocked(Vault, 3));
            var own = seat.Client.Own.Options;
            own.Keep(own.Kept with { Quality = own.Kept.Quality with { ModernUi = false } });
            seat.Hands.Turns(3);
            Assert.Null(seat.Session.OwnLocks);
            own.Keep(own.Kept with { Quality = own.Kept.Quality with { ModernUi = true } });
            seat.Hands.Turns(3);
            Assert.True(seat.Session.OwnLocks!.IsLocked(Hold, 2));
        }
    });

    /// <summary>The button is there for what lies in the hold and the vault, and for nothing else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyTheHoldAndTheVaultHaveIt() => EnbHostLoopTests.Alone(server =>
    {
        using var seat = new Seat(_root, server, true);
        var details = seat.Desk.Details;
        bool Has(EnbInventoryData data, int slot)
        {
            details.Show(data, slot, new(200, 200));
            seat.Hands.Heard();
            Assert.True(details.IsOpen);
            bool has = details.Hits.Any(static h => h.Part == EnbOwnDetails.LockButton && h.Tip == "Protects this item against your own clicks.");
            details.Close();
            return has;
        }

        Assert.True(Has((EnbInventoryData)seat.Windows.Cargo9C!.Data98!, 0) && Has((EnbInventoryData)seat.Windows.VaultA0!.Data98!, 0));
        var worn = (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(seat.Session.GetPlayerObject()!)->Equipped.Begin[1];
        EnbItemsTestWorld.Set(&worn->ItemTemplateID, Beam);
        EnbItemsTestWorld.Set(&worn->StackCount, 1);
        seat.Windows.Equipment98!.Data98!.Refresh();
        Assert.False(Has((EnbInventoryData)seat.Windows.Equipment98.Data98!, 1));
    });
}
