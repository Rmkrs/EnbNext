using System.Reflection;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The vendor of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernVendor), with the hold beside it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernVendorTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernVendorTests()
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
        EnbOwnWords.Forget();
    }

    private static readonly (int Id, int Type, string Name, int Level, int Most, int Flags)[] s_wares =
    [
        (170, 0xD, "Vendor's Ore", 0, 10, 0x80), (171, 0xE, "Zeta Beam", 2, 1, 0), (172, 0xE, "Alpha Beam", 9, 1, 0), (173, 0xA, "Rounds of an uncommonly long name that has no place in its column at all", 1, 100, 0),
        (174, 0, "Cloak", 3, 1, 0), (175, 2, "Shield", 4, 1, 0), (176, 6, "Engine", 5, 1, 0), (177, 0xD, "Silk", 1, 40, 0x88),
    ];

    /// <summary>The question of the view, which the client's window asks.</summary>
    private sealed class Question : IEnbViewQuestion
    {
        public string? Asked;
        public bool Open7C => Asked is not null;
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => Asked = Latin(kind);
        public int TakeAnswer(ReadOnlySpan<byte> kind) => 0;
        public void Close() => Asked = null;
        public void Cancel(ReadOnlySpan<byte> kind)
        {
            if (Asked == Latin(kind)) Asked = null;
        }
        private static string Latin(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
    }

    private sealed class Both : IDisposable
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbVendorWindow Window;
        public readonly EnbOwnTalks Talks;
        public readonly Question Asks = new();
        private readonly object? _own;
        public int Compared;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            foreach (var w in s_wares) pair.World.AddItem((uint)w.Id, w.Type, pair.World.Icon1, w.Name, w.Level, w.Most, w.Flags);
            _own = pair.View.Object34;
            pair.View.Object34 = Asks;
            for (int i = 0; i < 128; i++) Set(i, -2, 0);
            pair.World.Owned = kind =>
            {
                pair.Windows.CountOwned(kind, out int items, out int slots);
                return (items, slots);
            };
            Window = new(pair.World);
            Window.Load();
            Talks = new(pair.Desk, () => null, () => null);
            Vendor = new(pair.Desk, () => Window, () => "");
            pair.Desk.Followers.Add(Vendor);
            (pair.Here.ToSell, pair.Here.ChosenToSell) = (() => Vendor.ToSell, Vendor.ChooseToSell);
        }

        public readonly EnbOwnVendor Vendor;

        public void Dispose()
        {
            Vendor.Leave();
            Pair.Desk.Followers.Remove(Vendor);
            Window.SetView(null, false);
            Window.Release();
            Pair.View.Object34 = _own;
        }

        public void Known() => Pair.World.Tree->Property.Vt->NormalizeUpdatedState(&Pair.World.Tree->Property);

        /// <summary>A ware in both, -1 none in that slot, -2 no slot.</summary>
        public void Set(int slot, int id, ulong price)
        {
            var item = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)Pair.World.Tree)->VendorInventory.Begin[slot];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, id < 0 ? 0 : 1);
            EnbItemsTestWorld.Set(&item->Structure, -1f);
            EnbItemsTestWorld.Set(&item->Quality, -1f);
            item->Price.Value = price;
            item->Price.Property.Vt->FinalizeIncomingUpdate(&item->Price.Property, &item->Price.Property);
            if (id >= 0)
            {
                var w = s_wares.Single(w => w.Id == id);
            }
        }

        public void Open()
        {
            Window.SetView(Pair.View, true);
            Pair.World.IsVendorOpen1298 = true;
            for (int i = 0; i < 6; i++) Pair.Frame();
            NextFixed.Is(Vendor.IsOpen && Pair.Here.IsOpen);
        }

        // The hold is compared by its own tests; it stands apart here.
        public string? IdOf(EnbOwnWindow window, int part, int index) => part switch
        {
            EnbOwnWindow.Body => "vendorFrame/modern",
            EnbOwnWindow.CloseButton => "vendorClose",
            EnbOwnWindow.ScrollTrack => "vendor/list/scrollTrack",
            EnbOwnWindow.ScrollThumb => "vendor/list/scrollThumb",
            EnbOwnPage.ListPart => "vendor/list",
            EnbOwnVendor.Row => "vendorSelect/" + index,
            EnbOwnItemWindow.ItemSlot => $"vendorSelect/{Window.Data98!.GetKey(index)}/icon",
            EnbOwnVendor.Kind => index == EnbOwnVendor.Like ? "vendorCompare" : "vendorCategory/" + index,
            EnbOwnVendor.Heading_ => index == 0 ? "vendorSortName" : "vendorSortPrice",
            EnbOwnVendor.Press => index == EnbVendorWindow.BuyId ? "vendorBuy" : index == EnbVendorWindow.BuyPileId ? "vendorBuyStack" : index == EnbVendorWindow.SellId ? "vendorSell" : "vendorSellStack",
            EnbOwnVendor.Question => index == 0 ? "tradeConfirmModal" : "tradeConfirm/frame",
            EnbOwnVendor.Answer => index == 0 ? "tradeYes" : "tradeNo",
            _ => $"?{part}/{index}",
        };

        public void Compare(string what) => Compared += NextModernSame.Compare(Pair.Desk, Vendor.IsOpen ? [Vendor] : [], what);

        public void Point(int part, int index = 0)
        {
            Pair.Point(new(1, 1));
            var hit = Vendor.Hits.Last(h => (h.Part, h.Index) == (part, index));
            // Beside the icon of a row.
            Pair.Point(part == EnbOwnVendor.Row ? new(hit.Bounds.Right - 5, hit.Bounds.Center.Y) : hit.Bounds.Center);
        }

        /// <summary>A click there on both.</summary>
        public void Click(int part, int index = 0, ushort flags = 0, bool right = false)
        {
            Point(part, index);
            string id = IdOf(Vendor, part, index)!;
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Pair.Put(key, flags) && Pair.Put(key, 0x1000));
            for (int i = 0; i < 4; i++) Pair.Frame(); // what can be pressed follows what is chosen
        }

        public void Sell(int slot)
        {
            int index = Enumerable.Range(0, 40).First(i => Pair.Windows.Cargo9C!.Data98!.GetKey(i) == slot);
            Pair.PointAt(Pair.Here, EnbOwnItemWindow.ItemSlot, index);
            Pair.Put(1);
            Pair.Put(1, 0x1000);
            for (int i = 0; i < 4; i++) Pair.Frame();
        }

        public void SameDeeds(string what)
        {
            var here = Pair.World.SentMoves.Select(m => $"{m.From}/{m.FromSlot} to {m.To} x{m.Count}").ToList();
            NextFixed.Is(what, here, Pair.World.Chat.ToArray());
            Pair.World.SentMoves.Clear();
            Pair.World.Chat.Clear();
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        rig.Said.Clear();
        var icon = world.FindItem(70)!.GetIconTexture()!;
        string name = icon.Name.ToString();
        icon.ReleaseRef();
        using (var both = new Both(pair)) body(both);
        Assert.Empty(rig.Said);
    });

    private static void Stock(Both both, int seed, int count)
    {
        var random = new Random(seed);
        for (int i = 0; i < 128; i++) both.Set(i, i >= count ? -2 : random.Next(8) == 0 ? -1 : s_wares[random.Next(s_wares.Length)].Id, (ulong)random.Next(1, 90000));
        both.Pair.Put(0, 70, 5, price: 400, cost: 500);
        both.Pair.Put(1, 71, 1, price: 100, cost: 900);
        both.Pair.Put(2, 73, 3, price: 77);
        both.Pair.Put(3, 72, 1, price: 1234567);
        both.Pair.Rich(1234567, 0);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 40)]
    [InlineData(1.25, 2, 20)]
    [InlineData(1.5, 3, 5)]
    [InlineData(1, 4, 0)]
    public void TheVendorLooksAsTodays(double scale, int seed, int count) => With(both =>
    {
        Stock(both, seed, count);
        both.Open();
        both.Compare("opened");
        for (int kind = -1; kind < both.Window.KindCount138; kind++)
        {
            both.Click(EnbOwnVendor.Kind, kind < 0 ? EnbOwnVendor.Like : kind);
            both.Compare("kind " + kind);
            foreach (var hit in both.Vendor.Hits.ToArray())
            {
                both.Point(hit.Part, hit.Index);
                both.Compare($"kind {kind}, mouse on {both.IdOf(both.Vendor, hit.Part, hit.Index)}");
            }
        }
        // (On the smallest screen the vendor lies over the hold.)
        for (int slot = 0; slot < 4 && scale < 1.5; slot++)
        {
            both.Sell(slot);
            both.Compare("to be sold: " + slot);
        }
        Assert.True(both.Compared > 100, both.Compared.ToString());
    }, scale);

    /// <summary>A price the server has not sent is no number ("18,446,744,073,709,551,615 each"): not of a ware, not of the thing that is to be sold; a price of nothing is one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APriceTheServerHasNotSentIsNotWritten() => With(both =>
    {
        Stock(both, 1, 0);
        both.Set(0, s_wares[0].Id, ulong.MaxValue);
        both.Set(1, s_wares[0].Id, 0);
        both.Set(2, s_wares[0].Id, 1200); // the same thing, for the window shows one kind
        both.Pair.Put(0, 70, 5, price: ulong.MaxValue);
        both.Pair.Put(1, 71, 1, price: 0);
        both.Pair.Put(2, 73, 3, price: 77);
        both.Open();
        Assert.Equal(["", "0 each", "1,200 each"], both.Vendor.Prices.Order(StringComparer.Ordinal));
        foreach (var (slot, price) in new[] { (0, ""), (1, ": 0 each"), (2, ": 77 each") })
        {
            both.Sell(slot);
            Assert.StartsWith("Sell ", both.Vendor.Chosen);
            Assert.True(price.Length == 0 ? !both.Vendor.Chosen!.Contains(" each") && !both.Vendor.Chosen.Contains(':') : both.Vendor.Chosen!.EndsWith(price), both.Vendor.Chosen);
        }

        foreach (string price in both.Vendor.Prices.ToArray())
        {
            both.Click(EnbOwnVendor.Row, both.Vendor.Prices.ToList().IndexOf(price));
            Assert.StartsWith("Buy ", both.Vendor.Chosen);
            Assert.True(price.Length == 0 ? !both.Vendor.Chosen!.Contains(" each") : both.Vendor.Chosen!.EndsWith(": " + price), both.Vendor.Chosen);
        }
    });

    [Fact]
    public void ACostTheServerHasNotSentIsNothing()
    {
        EnbManufacturingLabAuxData lab = default;
        lab.NegotiatedCost.Value = 5;
        Assert.Equal((0ul, 0ul), (EnbOwnLaboratory.CostOf(null), EnbOwnLaboratory.CostOf(&lab)));
        lab.NegotiatedCost.Property.State = 2;
        Assert.Equal(5ul, EnbOwnLaboratory.CostOf(&lab));
        lab.NegotiatedCost.Value = ulong.MaxValue;
        Assert.Equal(0ul, EnbOwnLaboratory.CostOf(&lab));
    }

    /// <summary>It could not be moved as the other windows, and lay over all of them, as retail's does. In the Modern UI it is a window as each other: it goes where it is dragged and is there the next time, comes to the front with a press, and lies behind
    /// when another one is pressed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsMovedAndComesAndGoesAsEachOtherWindow() => With(both =>
    {
        Stock(both, 6, 20);
        both.Open();
        var (pair, vendor, hold, desk) = (both.Pair, both.Vendor, both.Pair.Here, both.Pair.Desk);
        void Drag(EnbOwnWindow window, double x, double y)
        {
            // On the frame, where nothing else is.
            var from = new EnbUiPoint(window.Bounds.X + 3, window.Bounds.Y + 3);
            pair.Point(from);
            Assert.Equal(EnbOwnWindow.Body, window.Hover.Part);
            Assert.True(pair.Put(1));
            pair.Point(new(from.X + x / 2, from.Y + y / 2));
            pair.Point(new(from.X + x, from.Y + y));
            Assert.True(pair.Put(1, 0x1000));
            pair.Frame();
        }

        // Over the left half of the hold, which is behind it then.
        var (before, other) = (vendor.Bounds, hold.Bounds);
        double x = Math.Round(other.X + other.Width / 2 - before.Width) - before.X, y = Math.Round(Math.Min(other.Y, desk.Size.Height - before.Height)) - before.Y;
        Drag(vendor, x, y);
        var there = vendor.Bounds;
        Assert.True(Math.Abs(there.X - before.X - x) < 1 && Math.Abs(there.Y - before.Y - y) < 1 && there.Width == before.Width && there.Height == before.Height, $"{before} by {x} {y}: {there}");
        Assert.Equal(other, hold.Bounds);
        var shared = new EnbUiPoint(Math.Max(there.X, other.X) + 5, Math.Max(there.Y, other.Y) + 5);
        Assert.True(there.Contains(shared) && other.Contains(shared));
        Assert.Same(vendor, desk.WindowAt(shared));
        void Press(EnbOwnWindow window, EnbOwnWindow over)
        {
            // Where only this one is.
            var at = Enumerable.Range(0, 400).Select(i => new EnbUiPoint(window.Bounds.X + 3, window.Bounds.Y + 3 + i)).Concat(Enumerable.Range(0, 400).Select(i => new EnbUiPoint(window.Bounds.Right - 3, window.Bounds.Y + 3 + i)))
                .First(p => window.Bounds.Contains(p) && !over.Bounds.Contains(p));
            pair.Point(at);
            Assert.True(pair.Put(1) && pair.Put(1, 0x1000));
            pair.Frame();
        }

        for (int round = 0; round < 2; round++)
        {
            Press(hold, vendor);
            Assert.Same(hold, desk.WindowAt(shared));
            Press(vendor, hold);
            Assert.Same(vendor, desk.WindowAt(shared));
        }

        // Closed and opened again it stands where he put it.
        both.Click(EnbOwnWindow.CloseButton);
        both.Window.SetView(null, false);
        for (int i = 0; i < 3; i++) pair.Frame();
        Assert.False(vendor.IsOpen);
        both.Window.SetView(pair.View, true);
        for (int i = 0; i < 6; i++) pair.Frame();
        Assert.True(vendor.IsOpen);
        Assert.Equal(there, vendor.Bounds);
    });

    /// <summary>The client opens it out of a talk, and the talk is there again when it is closed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATalkOpensTheVendor() => With(both =>
    {
        Stock(both, 5, 9);
        var pair = both.Pair;
        both.Vendor.Leave();
        pair.Desk.Followers.Remove(both.Vendor);
        var talk = new EnbTalkWindow(pair.World, true);
        talk.Load();
        talk.SetView(pair.View, false);
        var talks = new EnbOwnTalks(pair.Desk, () => talk, () => null);
        talks.Serve(pair.Here);
        void Frames()
        {
            for (int i = 0; i < 5; i++)
            {
                talks.Follow();
                pair.Frame();
            }
        }

        var packet = new EnbPacketTestFrame().Text("Look at my wares.").Text("").Byte(1).Int(4).Text("No").Make(0x54);
        talk.Show((Engine.Packets.EnbTalkTreePacket*)packet);
        EnbPacket.Delete(packet);
        talk.SetName("Loki\0"u8);
        talk.Do(3);
        Frames();
        Assert.True(talks.Talk.IsOpen && !talks.Vendor.IsOpen);
        Assert.Null(pair.Here.ToSell!());
        void Press(EnbOwnWindow window, int part, int index)
        {
            pair.Point(new(1, 1));
            pair.Point(window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center);
            Assert.True(pair.Put(1) && pair.Put(1, 0x1000));
            Frames();
        }

        Press(talks.Talk, EnbOwnDialogue.Press, EnbTalkWindow.TradeId);
        Assert.True(talk.IsVendorOpen && talks.Vendor.IsOpen && !talks.Talk.IsOpen && pair.Here.IsOpen);
        Assert.True(EnbOwnInterface.Replaces(talk.Vendor15C!.Key));
        Assert.Equal(-1, pair.Here.ToSell!());
        Press(pair.Here, EnbOwnItemWindow.ItemSlot, 1);
        Assert.Equal(1, pair.Here.ToSell!());
        Press(talks.Vendor, EnbOwnWindow.CloseButton, 0);
        Assert.True(talks.Talk.IsOpen && !talks.Vendor.IsOpen && !talk.IsVendorOpen && !pair.Here.IsOpen);
        talks.Leave();
        talk.SetView(null, false);
        talk.Release();
        pair.World.TalkActions.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWheelTurnsTheWares() => With(both =>
    {
        for (int i = 0; i < 20; i++) both.Set(i, 171 + i % 2, (ulong)(100 + i * 37 % 50));
        both.Pair.Rich(1000, 0);
        both.Open();
        int First() => both.Vendor.Hits.First(h => h.Part == EnbOwnVendor.Row).Index;
        void Turn(int by)
        {
            both.Point(EnbOwnVendor.Row, First());
            both.Pair.Wheel(by, both.IdOf(both.Vendor, EnbOwnVendor.Row, First())!);
            both.Compare("the wheel " + by);
        }

        both.Compare("opened");
        Assert.Equal(both.Window.Order[0], First());
        foreach (int by in new[] { -1, -1, 1, -1, -1, -1, -1 }) Turn(by);
        Assert.NotEqual(both.Window.Order[0], First());
        // In another order, and opened again, it begins at the top.
        both.Click(EnbOwnVendor.Heading_, both.Window.IsByName ? 1 : 0);
        both.Compare("another order");
        Assert.Equal(both.Window.Order[0], First());
        Turn(-1);
        Assert.NotEqual(both.Window.Order[0], First());
        both.Vendor.Close();
        both.Pair.Frame();
        both.Pair.Frame();
        Assert.False(both.Vendor.IsOpen);
        both.Window.Open();
        for (int i = 0; i < 5; i++) both.Pair.Frame();
        Assert.Equal(both.Window.Order[0], First());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionIsAnsweredHereAlone() => With(both =>
    {
        both.Set(0, 173, 7);
        both.Set(1, 170, 9);
        both.Pair.Put(0, 70, 5, price: 400, cost: 500);
        both.Open();
        // A ware that is chosen takes the place of what was to be sold.
        both.Sell(0);
        Assert.Equal((0, -1), (both.Vendor.ToSell, both.Window.SelectedB4));
        both.Click(EnbOwnVendor.Row, 0);
        Assert.Equal((-1, 0), (both.Vendor.ToSell, both.Window.SelectedB4));
        // Escape is no.
        both.Click(EnbOwnVendor.Press, EnbVendorWindow.BuyPileId);
        Assert.Equal("BUY_CONFIRMATION", both.Asks.Asked);
        both.Compare("asked");
        foreach (int part in new[] { EnbOwnVendor.Question, EnbOwnVendor.Answer })
            foreach (var hit in both.Vendor.Hits.Where(h => h.Part == part).ToArray())
            {
                both.Point(hit.Part, hit.Index);
                both.Compare($"asked, mouse on {hit.Part}/{hit.Index}");
            }
        // Nothing behind it can be pressed, in the hold neither.
        both.Pair.Point(both.Vendor.Hits.First(h => h.Part == EnbOwnVendor.Kind).Bounds.Center);
        both.Pair.Put(1);
        both.Pair.Put(1, 0x1000);
        both.Vendor.ChooseToSell(0);
        both.Pair.Frame();
        Assert.True(both.Window.Asks174 != 0 && both.Window.SelectedB4 == 0 && both.Window.Hold!.SelectedB4 == -1);
        Assert.True(both.Pair.Put(0x1B));
        both.Pair.Frame();
        Assert.True(both.Vendor.IsOpen && both.Window.Asks174 == 0 && both.Asks.Asked is null);
        Assert.Empty(both.Pair.World.SentMoves);
        Assert.True(both.Pair.Put(0x1B));
        both.Pair.Frame();
        Assert.False(both.Vendor.IsOpen || both.Window.Open7C);
    });

    /// <summary>The client asks about the ware on one of its five places, wherever its unseen list stands.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AStackOfTheLastWareIsAskedWithItsOwnPrice() => With(both =>
    {
        for (int i = 0; i < 20; i++) both.Set(i, 173, (ulong)(10 + i));
        both.Pair.Rich(1_000_000, 0);
        both.Open();
        if (both.Window.IsByName) both.Click(EnbOwnVendor.Heading_, 1);
        for (int i = 0; i < 8; i++)
        {
            both.Point(EnbOwnVendor.Row, both.Vendor.Hits.First(h => h.Part == EnbOwnVendor.Row).Index);
            both.Pair.Wheel(-1, "vendor/list");
        }
        both.Click(EnbOwnVendor.Row, 19);
        Assert.Equal(19, both.Window.SelectedB4);
        both.Window.Slider160!.CountSlots(false);
        both.Window.Slider160.SetValue(0, true);
        both.Pair.Frame();
        both.Click(EnbOwnVendor.Press, EnbVendorWindow.BuyPileId);
        Assert.Contains("2900", both.Window.AskedText!.Replace(",", ""));
        both.Window.AnswerQuestion(false);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherWareUnderAHeldButtonIsNotBought() => With(both =>
    {
        both.Set(0, 173, 7);
        both.Open();
        both.Point(EnbOwnVendor.Row, 0);
        both.Pair.Put(1, 0x200);
        both.Set(0, 171, 90000);
        both.Pair.Frame();
        both.Pair.Put(1, 0x1000);
        both.Pair.Frame();
        Assert.Equal(-1, both.Window.SelectedB4);
        Assert.Empty(both.Pair.World.SentMoves);
        // A ware is not taken by the mouse.
        both.Point(EnbOwnItemWindow.ItemSlot, 0);
        both.Pair.Put(1);
        both.Pair.Point(new(both.Pair.Pointer.X + 60, both.Pair.Pointer.Y + 60));
        Assert.False(both.Pair.Desk.Dragged.IsOpen);
        both.Pair.Put(1, 0x1000);
        both.Pair.Frame();
        // The right button on the icon examines it.
        both.Click(EnbOwnItemWindow.ItemSlot, 0, 0, true);
        Assert.True(both.Pair.Desk.Details.IsOpen);
        both.Pair.Desk.Details.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        Stock(both, 6, 60);
        both.Open();
        var pair = both.Pair;
        both.Point(EnbOwnItemWindow.ItemSlot, both.Vendor.Hits.First(h => h.Part == EnbOwnItemWindow.ItemSlot).Index);
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Vendor.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Vendor.Layouts);
        NextModernChatTests.NoFault();
        uint heap = 0;
        var icon = pair.World.FindItem(170)!.GetIconTexture()!;
        int references = 0;
        for (int i = 0; i < 100; i++)
        {
            both.Vendor.Close();
            pair.Frame();
            pair.Frame();
            Assert.False(both.Vendor.IsOpen || both.Window.Open7C || pair.Here.IsOpen);
            both.Window.Open();
            for (int n = 0; n < 5; n++) pair.Frame();
            Assert.True(both.Vendor.IsOpen && both.Vendor.Elements.OfType<EnbOwnIcon>().Any());
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal((heap, references), (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount));
        icon.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksOnTheVendorDoTheSame() => With(both =>
    {
        Stock(both, 9, 60);
        both.Open();
        both.SameDeeds("opened");
        var random = new Random(3);
        int asked = 0, traded = 0;
        for (int step = 0; step < 300; step++)
        {
            string what = "step " + step;
            if (random.Next(5) == 0 && both.Window.Asks174 == 0) both.Sell(random.Next(4));
            var hits = both.Vendor.Hits.Where(h => h.Part is EnbOwnVendor.Row or EnbOwnVendor.Kind or EnbOwnVendor.Heading_ or EnbOwnVendor.Press or EnbOwnVendor.Answer).ToArray();
            if (both.Window.Asks174 != 0) hits = [.. hits.Where(h => h.Part == EnbOwnVendor.Answer)];
            var buttons = hits.Where(h => h.Part == EnbOwnVendor.Press && both.Window.CanPress(h.Index)).ToArray();
            var hit = buttons.Length > 0 && random.Next(2) == 0 ? buttons[random.Next(buttons.Length)] : hits[random.Next(hits.Length)];
            // A pile of one is nothing the client asks about.
            if (hit.Part == EnbOwnVendor.Press && !both.Window.CanPress(hit.Index)) continue;
            both.Click(hit.Part, hit.Index, hit.Part == EnbOwnVendor.Row ? (ushort)(random.Next(4) switch { 0 => 0x100, 1 => 0x200, _ => 0 }) : (ushort)0);
            if (both.Window.Asks174 != 0) asked++;
            traded += both.Pair.World.SentMoves.Count;
            both.SameDeeds($"{what}, {both.IdOf(both.Vendor, hit.Part, hit.Index)}");
            // Of what makes no pile the client buys none, so the button is dim; the earlier client asks about a pile of one.
            if (both.Vendor.Hits.All(h => h.Part != EnbOwnVendor.Press || both.Window.CanPress(h.Index))) both.Compare($"{what}, {both.IdOf(both.Vendor, hit.Part, hit.Index)} ({both.Window.SelectedB4} {both.Window.Hold!.SelectedB4})");
            else Assert.Equal(EnbVendorWindow.BuyPileId, both.Vendor.Hits.Single(h => h.Part == EnbOwnVendor.Press && !both.Window.CanPress(h.Index)).Index);
        }
        Assert.True(asked > 20 && traded > 40, $"{asked} {traded}");
    });
}
