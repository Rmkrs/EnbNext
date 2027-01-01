using System.Reflection;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The trade between two players of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernTrade), with the hold beside it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernTradeTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernTradeTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
    }

    private static readonly (int Id, int Type, string Name, int Level, int Flags)[] s_things =
    [
        (370, 0xD, "Trade Ore", 0, 0x80), (371, 0xE, "Zeta Beam", 2, 0), (372, 0xA, "Rounds", 1, 0), (373, 2, "Shield", 4, 0), (374, 6, "Engine", 5, 0),
    ];

    private const uint Me = 7, Other = 9;

    private sealed class Both : IDisposable
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbPlayerTradeWindow Window;
        public readonly EnbOwnTrade Trade;
        private readonly EnbClientGameObject _partner;
        public int Compared;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            var world = pair.World;
            foreach (var t in s_things) world.AddItem((uint)t.Id, t.Type, world.Icon1, t.Name, t.Level, 100, t.Flags);
            world.Player = world.Ship;
            world.Partner = _partner = world.NewShip();
            world.PlayerId112C = Me;
            world.Names[Me] = "Jenna";
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < 6; i++) Set(side == 1, i, -1, 0);
            world.View1350 = pair.View;
            Window = new(world);
            Window.Load();
            Window.SetView(pair.View, false);
            Trade = new(pair.Desk, () => Window, pair.Here);
            pair.Desk.Followers.Add(Trade);
        }

        public void Dispose()
        {
            Trade.Leave();
            Pair.Desk.Followers.Remove(Trade);
            Window.SetView(null, false);
            Window.Release();
            Pair.World.Partner = _partner;
            Pair.World.View1350 = null;
        }

        /// <summary>What one of them lays down in a slot, in both, -1 nothing.</summary>
        public void Set(bool others, int slot, int id, int count)
        {
            var item = (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(others ? _partner : Pair.World.Ship!)->PlayerTrade.Begin[slot];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
            EnbItemsTestWorld.Set(&item->Structure, -1f);
            EnbItemsTestWorld.Set(&item->Quality, -1f);
            if (id >= 0)
            {
                var t = s_things.Single(t => t.Id == id);
            }
        }

        public void OtherLays(ulong credits)
        {
            var money = &((EnbShipAuxData*)_partner.AuxDataTree)->TradeMoney;
            money->Value = credits;
            money->Property.Vt->FinalizeIncomingUpdate(&money->Property, &money->Property);
        }

        public void Named(string name)
        {
            Pair.World.Names[Other] = name;
        }

        public void Frames(int count = 4)
        {
            for (int i = 0; i < count; i++)
            {
                Pair.Frame();
                _partner.NormalizeAuxData();
            }
        }

        /// <summary>What the server says, as the client's packet 0x1F does it, and to the earlier client's session.</summary>
        public void Server(byte what)
        {
            var world = Pair.World;
            switch (what)
            {
                case 0:
                    (world.PartnerId1134, world.Partner) = (Other, _partner);
                    Window.Open();
                    break;
                case 1:
                    Window.Close();
                    (world.PartnerId1134, world.Partner) = (0, null);
                    break;
                case 2:
                    Window.SetDone();
                    (world.PartnerId1134, world.Partner) = (0, null);
                    break;
                case 3 or 4: Window.SetConfirmed(what == 3); break;
                default: Window.SetOtherConfirmed(what == 5); break;
            }
            Frames();
        }

        public void Open()
        {
            Server(0);
            NextFixed.Is(Trade.IsOpen && Pair.Here.IsOpen && Window.Open7C);
            Forget();
        }

        public void Forget()
        {
            foreach (var list in (List<string>[])[Pair.Asked, Pair.Sounds, s_sounds]) list.Clear();
            Pair.World.Actions.Clear();
        }

        public string Typed
        {
            get
            {
                var line = Window.AmountB4!.LineAC!.Text30;
                return $"{new string((sbyte*)line->Text00)} {line->Cursor18 - line->Text00} {line->Insert1C}";
            }
        }

        public bool Asks => Window.AmountB4!.Open7C;

        public string? IdOf(EnbOwnWindow window, int part, int index) => part switch
        {
            EnbOwnWindow.Body => "playerTradeFrame/modern",
            EnbOwnWindow.CloseButton => Asks ? "tradeCreditClose" : "playerTradeClose",
            EnbOwnItemWindow.ItemSlot => "playerTradeSlot/" + ((index >> 16) * 6 + (index & 0xFFFF)),
            EnbOwnTrade.Press => index == EnbPlayerTradeWindow.MoneyId ? "playerTradeMoney" : index == EnbPlayerTradeWindow.ConfirmId ? "playerTradeConfirm" : "playerTradeCancel",
            EnbOwnTrade.Answer => index == EnbTextEntryWindow.ConfirmId ? "tradeCreditConfirm" : "tradeCreditCancel",
            EnbOwnTrade.Asked => "tradeCreditModal",
            _ => $"?{part}/{index}",
        };

        public void Compare(string what) => Compared += NextModernSame.Compare(Pair.Desk, Trade.IsOpen ? [Trade] : [], what);

        public void CompareAll(string what)
        {
            Compare(what);
            foreach (var hit in Trade.Hits.ToArray())
            {
                // Under the question nothing is found.
                Pair.Point(new(1, 1));
                Pair.Point(hit.Bounds.Center);
                Compare($"{what}, mouse on {IdOf(Trade, hit.Part, hit.Index)}");
            }
        }

        public void Click(int part, int index = 0, byte button = 1, ushort flags = 0)
        {
            Pair.PointAt(Trade, part, index);
            Pair.Press(button, flags);
            Pair.Release();
            Frames();
        }

        /// <summary>A key, which Next's window gives to the client's line.</summary>
        public void Type(ushort key)
        {
            Assert.True(Pair.Put(key));
            Frames();
        }

        public void SameDeeds(string what)
        {
            // (0x17, that something else is laid down now, the earlier client's session sends by itself.)
            var here = Pair.World.Actions.Where(a => a.Action != 0x17).Select(a => $"{a.Action switch { 0x15 => "Confirm", 0x16 => "Cancel", 0x18 => "Credits", _ => a.Action.ToString() }} {a.Value}").ToList();
            Assert.All(Pair.World.Actions, a => Assert.Equal(Other, a.Target));
            NextFixed.Is(what, here);
            Pair.World.Actions.Clear();
            // Out of the trade the earlier client names no slot of the hold; the client says over which one it was let go.
            for (int i = 0; i < Pair.World.SentMoves.Count; i++) if (Pair.World.SentMoves[i] is { From: 16, To: 1 } back) Pair.World.SentMoves[i] = back with { ToSlot = -1 };
            var way = Window.MineAC!.TransactionC4!;
            if (way.State00 == 1)
            {
                NextFixed.Is(way.Quantity08!.Most44);
            }
            if (way.State00 != 0 && !Pair.World.Question34!.Open7C) way.Cancel();
            // Each key in the client's line clicks, which the earlier client's does not.
            Pair.Sounds.AddRange(s_sounds.Where(s => s != "fontclick.wav"));
            s_sounds.Clear();
            Pair.SameDeeds(what);
            way.Cancel();
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        rig.Said.Clear();
        var icon = world.FindItem(70)!.GetIconTexture()!;
        string name = icon.Name.ToString();
        icon.ReleaseRef();
        for (int i = 0; i < 28; i++) pair.Put(i, i % 3 == 0 ? 70 + i % 4 : -1, i % 3 == 0 ? 1 + i : 0);
        using (var both = new Both(pair)) body(both);
        // (221: while it is done there is no partner any more, whose picture the client looks for in each frame.)
        Assert.Empty(rig.Said.Except(["221"]));
    });

    private static void Lay(Both both, int seed)
    {
        var random = new Random(seed);
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < 6; i++) both.Set(side == 1, i, random.Next(3) == 0 ? -1 : s_things[random.Next(s_things.Length)].Id, 1 + random.Next(2) * random.Next(90));
    }

    /// <summary>The slots of a window that are lit, by the picture of the light.</summary>
    private static List<int> Lit(EnbOwnWindow window) => [.. window.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot && window.Elements.OfType<EnbInterfaceTextElement>().Any(e => Math.Abs(e.Bounds.Center.X - h.Bounds.Center.X) + Math.Abs(e.Bounds.Center.Y - h.Bounds.Center.Y) < .01
        && ReferenceEquals(e.Texture, EnbModernIcons.SlotHighlight((int)Math.Round(e.Bounds.Width * window.Desk.Scale), (int)Math.Round(e.Bounds.Height * window.Desk.Scale))))).Select(static h => h.Index).Distinct()];

    /// <summary>A box of the player's own is lit while an item is dragged over it, full or not, and no box of the other one; out of a box the slot of the hold.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBoxItGoesToIsLit(bool list) => With(both =>
    {
        var (pair, hold, trade) = (both.Pair, both.Pair.Here, both.Trade);
        for (int i = 0; i < 20; i++) pair.Put(i, i is 2 or 4 ? 370 : -1, i is 2 or 4 ? 12 : 0);
        both.Set(false, 1, 371, 1);
        hold.Restore((list, EnbOwnStock.ByName, false));
        both.Server(0);
        EnbUiPoint Middle(EnbOwnWindow window, int index) => window.Hits.Last(h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, index)).Bounds.Center;
        const int Theirs = 1 << 16;
        foreach (var (from, start, to, end) in ((EnbOwnWindow, int, EnbOwnWindow, int)[])[(hold, 2, trade, 0), (hold, 2, trade, 1), (hold, 2, trade, Theirs), (trade, 1, hold, 5), (trade, 1, hold, 4), (trade, 1, trade, 3)])
        {
            pair.Point(Middle(from, start));
            pair.Press(1, 0x100);
            pair.Point(Middle(to, end));
            both.Frames(2);
            Assert.True(pair.Desk.Dragged.IsOpen);
            string what = $"{from.Name} {start} to {to.Name} {end}";
            Assert.Equal((what, to == hold ? $"{end}" : "", to == trade && end != Theirs ? $"{end}" : ""), (what, string.Join(",", Lit(hold)), string.Join(",", Lit(trade))));
            pair.Release();
            both.Frames(2);
            Assert.Equal((what, end == Theirs ? 0 : 1), (what, pair.World.SentMoves.Count));
            pair.World.SentMoves.Clear();
        }
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, "Loric Vale", 1234567UL, 25UL)]
    [InlineData(1.25, "A pilot whose name is far too long for any of the two columns of it", 9999999999UL, 4294967295UL)]
    [InlineData(1.5, "L", 0UL, 0UL)]
    public void TheTradeLooksAsTodays(double scale, string name, ulong money, ulong others) => With(both =>
    {
        both.Pair.Rich(money, 0);
        both.Open();
        both.Compare("nobody's name is known");
        both.Named(name);
        both.Frames();
        both.CompareAll("empty");
        Lay(both, (int)(money % 97));
        both.OtherLays(others);
        both.Frames();
        both.CompareAll("laid down");
        // What the server says about the two of them, the last word stands there.
        foreach (byte what in new byte[] { 3, 5, 4, 3, 6, 5, 3 })
        {
            both.Server(what);
            both.Compare("the server says " + what);
        }
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        Assert.True(both.Asks);
        both.CompareAll("asked for the credits");
        both.Click(EnbOwnWindow.CloseButton);
        Assert.True(!both.Asks && both.Trade.IsOpen);
        both.Compare("not asked any more");
        // It is done: two seconds long it stands there, and nothing can be pressed.
        both.Pair.Point(new(1, 1));
        both.Server(2);
        both.CompareAll("done");
        Assert.DoesNotContain(both.Trade.Hits, h => h.Part == EnbOwnWindow.CloseButton);
        both.Frames(110);
        NextFixed.Is(both.Trade.IsOpen || both.Window.Open7C || both.Pair.Here.IsOpen);
        Assert.True(both.Compared > 500, both.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCreditsAreTypedAsToday() => With(both =>
    {
        both.Pair.Rich(4_000_000_000, 0);
        both.Named("Loric");
        both.Open();
        ushort[][] rows =
        [
            [.. "1234567890".Select(c => (ushort)c), EnbInventoryKeys.Left, EnbInventoryKeys.Left, EnbInventoryKeys.Back, '5', EnbInventoryKeys.Enter],
            // (Not full: into nine digits the client's line writes nothing, also not over one of them, which the earlier client's does.)
            [EnbInventoryKeys.Home, EnbInventoryKeys.Delete, EnbInventoryKeys.Delete, EnbInventoryKeys.Delete, 'A', '7', EnbInventoryKeys.Insert, '8', '8', EnbInventoryKeys.End, '9', EnbInventoryKeys.Tab],
            [EnbInventoryKeys.Back, EnbInventoryKeys.Back, EnbInventoryKeys.Escape],
            [EnbInventoryKeys.Back, EnbInventoryKeys.Enter],
        ];
        int number = 0;
        foreach (var row in rows)
        {
            both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
            Assert.True(both.Asks);
            both.Compare($"row {number}");
            foreach (ushort key in row)
            {
                both.Type(key);
                both.Compare($"row {number}, after {key:X}, here {both.Typed}");
            }
            Assert.False(both.Asks);
            both.SameDeeds($"row {number++}");
        }
        Assert.True(both.Window.OfferE0 > 0);
        // By the buttons too: not, and yes.
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        both.Type('1');
        both.Click(EnbOwnTrade.Answer, EnbTextEntryWindow.CancelId);
        both.SameDeeds("Cancel");
        both.Compare("Cancel");
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        both.Click(EnbOwnTrade.Answer, EnbTextEntryWindow.ConfirmId, 2); // with the right button too
        Assert.False(both.Asks);
        both.SameDeeds("Offer");
        both.Compare("Offer");
        // More than he has: the client says so, and sends nothing.
        both.Pair.Rich(5, 0);
        both.Frames();
        long before = both.Window.OfferE0;
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        foreach (char c in "999999999") both.Type(EnbInventoryKeys.Back);
        foreach (char c in "999999999") both.Type(c);
        both.Forget();
        Assert.True(both.Pair.Put(EnbInventoryKeys.Enter));
        both.Frames();
        Assert.Equal((before, false), (both.Window.OfferE0, both.Asks));
        Assert.DoesNotContain(both.Pair.World.Actions, a => a.Action == 0x18);
        Assert.Equal(["17 Insufficient credits."], both.Pair.World.Chat);
        both.Pair.World.Chat.Clear();
    });

    /// <summary>The mouse goes down on the cross of the credits, Enter offers them, and it goes up on the cross of the trade: nobody has pressed that one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APressOnTheCrossOfTheCreditsEndsNoTrade() => With(both =>
    {
        both.Pair.Rich(100, 0);
        both.Named("Loric");
        both.Open();
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        Assert.True(both.Asks);
        both.Pair.PointAt(both.Trade, EnbOwnWindow.CloseButton, 0);
        Assert.True(both.Pair.Put(1));
        Assert.True(both.Pair.Put(EnbInventoryKeys.Enter));
        both.Frames();
        Assert.False(both.Asks);
        both.Pair.World.Actions.Clear();
        both.Pair.PointAt(both.Trade, EnbOwnWindow.CloseButton, 0);
        Assert.True(both.Pair.Put(1, 0x1000));
        both.Frames();
        Assert.Empty(both.Pair.World.Actions);
        Assert.True(both.Trade.IsOpen);
        // A press of its own does.
        both.Click(EnbOwnWindow.CloseButton);
        Assert.Contains(both.Pair.World.Actions, static a => a.Action == 0x16);
        both.Pair.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksAndDragsDoTheSame() => With(both =>
    {
        both.Pair.Rich(100_000, 0);
        both.Named("Loric");
        Lay(both, 4);
        both.Open();
        var pair = both.Pair;
        var random = new Random(4);
        int moved = 0, sent = 0, said = 0;
        for (int step = 0; step < 250; step++)
        {
            string what = "step " + step;
            if (random.Next(5) == 0) both.Set(random.Next(2) == 0, random.Next(6), random.Next(4) == 0 ? -1 : s_things[random.Next(s_things.Length)].Id, 1 + random.Next(40));
            if (random.Next(10) == 0) both.Server((byte)(3 + random.Next(4)));
            both.Frames(1);
            var parts = both.Trade.Hits.Where(h => h.Part != EnbOwnTrade.Asked && (both.Asks ? h.Part is EnbOwnTrade.Answer or EnbOwnWindow.CloseButton : h.Part != EnbOwnWindow.Body || random.Next(4) == 0)).ToArray();
            bool fromHold = !both.Asks && random.Next(3) == 0;
            var hold = pair.Here.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray();
            var hit = fromHold ? hold[random.Next(hold.Length)] : parts[random.Next(parts.Length)];
            pair.Point(hit.Bounds.Center);
            byte button = (byte)(random.Next(5) == 0 ? 2 : 1);
            ushort flags = (ushort)(random.Next(5) switch { 0 => 0x100, 1 => 0x200, _ => 0 });
            pair.Press(button, flags);
            both.Frames(1);
            if (!fromHold) both.Compare(what + " pressed");
            if (hit.Part == EnbOwnItemWindow.ItemSlot && random.Next(3) != 0)
            {
                var slots = both.Trade.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).Concat(random.Next(2) == 0 ? hold : []).ToArray();
                pair.Point(random.Next(8) == 0 ? new EnbUiPoint(3, 3) : slots[random.Next(slots.Length)].Bounds.Center);
                moved++;
            }
            pair.Release();
            both.Frames();
            sent += pair.World.SentMoves.Count;
            said += pair.World.Actions.Count(static a => a.Action != 0x17);
            both.SameDeeds($"{what} on {(fromHold ? "the hold" : both.IdOf(both.Trade, hit.Part, hit.Index))} {hit.Index:X}, {button} {flags:X}");
            both.Frames(1);
            both.Compare(what + " let go");
        }
        Assert.True(moved > 50 && sent > 5 && said > 20, $"{moved} {sent} {said}");
    });

    /// <summary>With Shift all of it and with Ctrl one goes by the right button from the hold, as icons or as a list, into the first free box, and back; the vault sends to the hold as ever.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AClickWithAKeyPutsItIntoTheTrade(bool docked, bool list) => With(both =>
    {
        var (pair, world) = (both.Pair, both.Pair.World);
        (world.ShownTrade, world.IsStationShown) = (both.Window, docked);
        pair.Here.Restore((list, EnbOwnStock.ByName, false));
        both.Named("Loric");
        both.Server(0);
        List<(int From, int FromSlot, int To, int ToSlot, int Count)> Sent()
        {
            var sent = world.SentMoves.ToList();
            world.SentMoves.Clear();
            return sent;
        }

        List<(int From, int FromSlot, int To, int ToSlot, int Count)> Hold(int slot, ushort keys)
        {
            pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, slot);
            pair.Press(2, keys);
            pair.Release();
            return Sent();
        }

        List<(int From, int FromSlot, int To, int ToSlot, int Count)> Box(int index, ushort keys)
        {
            both.Click(EnbOwnItemWindow.ItemSlot, index, 2, keys);
            return Sent();
        }

        Assert.Equal([(1, 3, 16, 0, 4)], Hold(3, 0x100));
        Assert.Equal([(1, 6, 16, 1, 7)], Hold(6, 0x100));
        Assert.Equal([(1, 9, 16, 2, 1)], Hold(9, 0x200));
        // Two lie there; the third was refused, and its box is free again after two seconds.
        both.Set(false, 0, 373, 4);
        both.Set(false, 1, 372, 7);
        both.Frames();
        Assert.Equal([(1, 12, 16, 3, 13)], Hold(12, 0x100));
        both.Frames(110);
        Assert.Equal([(1, 12, 16, 2, 13)], Hold(12, 0x100));
        // Back, and nothing from the other side.
        Assert.Equal([(16, 1, 1, 1, 7)], Box(1, 0x100));
        Assert.Equal([(16, 1, 1, 2, 1)], Box(1, 0x200));
        for (int i = 0; i < 28; i++) if (i % 3 != 0) pair.Put(i, 70, 1);
        both.Frames();
        Assert.Empty(Box(1, 0x100));
        for (int i = 0; i < 28; i++) if (i % 3 != 0) pair.Put(i, -1, 0);
        both.Frames();
        Assert.Equal([(16, 1, 1, 1, 7)], Box(1, 0x100));
        both.Set(true, 0, 372, 9);
        both.Frames();
        Assert.Empty(Box(EnbOwnItemWindow.Nth(1, 0), 0x100));
        // The vault, which is only in a station.
        var kept = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin[0];
        EnbItemsTestWorld.Set(&kept->ItemTemplateID, 372);
        EnbItemsTestWorld.Set(&kept->StackCount, 8);
        both.Frames();
        pair.Windows.VaultA0!.QuickMove(0, 3, true);
        Assert.Equal(docked ? [(3, 0, 1, -1, 8)] : [], Sent());
        world.Chat.Clear();
        // Full.
        for (int i = 2; i < 6; i++) both.Set(false, i, 371, 1);
        both.Frames();
        Assert.Empty(Hold(3, 0x100));
        // The credits are typed.
        for (int i = 0; i < 6; i++) both.Set(false, i, -1, 0);
        both.Frames();
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        Assert.True(both.Asks);
        Assert.Empty(Hold(3, 0x100));
        both.Click(EnbOwnTrade.Answer, EnbTextEntryWindow.CancelId);
        Assert.Equal([(1, 3, 16, 0, 4)], Hold(3, 0x100));
        // It ends and another begins; that one is done.
        both.Server(1);
        both.Server(0);
        Assert.Equal([(1, 3, 16, 0, 4)], Hold(3, 0x100));
        both.Server(2);
        Assert.Empty(Hold(3, 0x100));
        Assert.Empty(world.Chat);
        both.Frames(110);
        Assert.False(both.Window.Open7C);
        Assert.True(pair.Windows.OnAction(8));
        both.Frames();
        Assert.Equal(docked ? [(1, 3, 3, -1, 4)] : [], Hold(3, 0x100));
        (world.ShownTrade, world.IsStationShown) = (null, false);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerOpensAndClosesIt() => With(both =>
    {
        var pair = both.Pair;
        both.Named("Loric");
        both.Open();
        foreach (var window in new EnbInterfaceWindow[] { both.Window, both.Window.MineAC!, both.Window.TheirsB0!, both.Window.AmountB4! }) Assert.True(EnbOwnInterface.Replaces(window.Key));
        // Escape and the cross ask the server, and it stands until that says so.
        Assert.True(pair.Put(0x1B));
        both.Frames();
        both.Click(EnbOwnWindow.CloseButton);
        both.Click(EnbOwnWindow.CloseButton, 0, 2);
        Assert.Equal([(0x16, Other, 0), (0x16, Other, 0)], pair.World.Actions);
        Assert.True(both.Trade.IsOpen && both.Window.Open7C);
        // Escape while the credits are asked is only no to that.
        both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        pair.World.Actions.Clear();
        Assert.True(pair.Put(0x1B));
        both.Frames();
        Assert.True(!both.Asks && both.Trade.IsOpen && pair.World.Actions.Count == 0);
        // A button that was pressed when it was done does nothing.
        pair.PointAt(both.Trade, EnbOwnTrade.Press, EnbPlayerTradeWindow.ConfirmId);
        pair.Put(1);
        both.Server(2);
        pair.Put(1, 0x1000);
        both.Frames();
        both.Trade.Close();
        both.Frames();
        Assert.Empty(pair.World.Actions);
        both.Server(1);
        Assert.False(both.Trade.IsOpen || both.Window.Open7C || pair.Here.IsOpen || EnbOwnInterface.Replaces(both.Window.Key));
        // Somebody else, whose name comes later; the hold was open already and stays.
        pair.World.Names.Remove(Other);
        pair.Windows.OnAction(8);
        both.Frames();
        both.Server(0);
        Assert.Equal("", both.Window.PartnerName);
        Assert.Equal(0, both.Window.Told);
        both.Server(1);
        Assert.True(!both.Trade.IsOpen && pair.Here.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        both.Named("Loric");
        Lay(both, 6);
        both.Set(false, 0, 370, 12);
        both.Open();
        var pair = both.Pair;
        pair.PointAt(both.Trade, EnbOwnItemWindow.ItemSlot, 0);
        both.Frames();
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
        }

        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < 300; i++) Quiet();
            int layouts = both.Trade.Layouts;
            EnbAllocations.None(300, Quiet);
            Assert.Equal(layouts, both.Trade.Layouts);
            // While the credits are asked, too.
            both.Click(EnbOwnTrade.Press, EnbPlayerTradeWindow.MoneyId);
        }
        Assert.True(pair.Put(EnbInventoryKeys.Escape));
        both.Frames();
        Assert.False(both.Asks);
        NextModernChatTests.NoFault();
        uint heap = 0;
        var icon = pair.World.FindItem(370)!.GetIconTexture()!;
        int references = 0;
        for (int i = 0; i < 100; i++)
        {
            both.Server(1);
            Assert.False(both.Trade.IsOpen || pair.Here.IsOpen);
            both.Server(0);
            Assert.True(both.Trade.IsOpen && both.Trade.Elements.OfType<EnbOwnIcon>().Any());
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal((heap, references), (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount));
        icon.ReleaseRef();
    });
}
