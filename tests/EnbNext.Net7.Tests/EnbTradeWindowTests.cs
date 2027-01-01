using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What a vendor has (ui_trade.cpp), the trade between players (ui_ptrade.cpp) and the window a number is typed in (ui_stringentry.cpp), with the installed models, texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTradeWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;

    public EnbTradeWindowTests()
    {
        s_sounds.Clear();
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputGadget.ActiveUI = null;
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbInputHandlers.Host = _hostBefore;
        EnbInputGadget.ActiveUI = null;
    }

    /// <summary>The player's windows: the hold alone.</summary>
    private sealed class Windows : IEnbPlayerWindows
    {
        public EnbCargoWindow? Cargo;
        public bool Others, MayOpen = true;
        public readonly List<string> Calls = [];
        public void Toggle(int window) { }
        public void Close(int window, bool bridge)
        {
            Calls.Add("close " + window + (bridge ? " bridge" : ""));
            Cargo?.Close();
        }
        public bool Open(int window)
        {
            Calls.Add("open " + window);
            if (!MayOpen) return false;
            Cargo?.Open();
            return true;
        }
        public void ChooseInHold(bool on)
        {
            Calls.Add("choose " + on);
            Cargo!.SetChooses(on);
            if (on) Cargo.Open();
            else Cargo.Close();
        }
        public EnbInventoryWindow? Hold => Cargo;
        public bool IsAnyOpen => Others || Cargo is { Open7C: true };
    }

    /// <summary>The question of the view.</summary>
    private sealed class Question : IEnbViewQuestion
    {
        public string? Asked;
        public string Text = "";
        public int Answer, Width, Away;
        public bool Open7C => Asked is not null;
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => (Asked, Text, Width, Answer) = (Latin(kind), Latin(text), width, 0);
        public int TakeAnswer(ReadOnlySpan<byte> kind) => Asked == Latin(kind) ? Answer : 0;
        public void Close() => Asked = null;
        public void Cancel(ReadOnlySpan<byte> kind)
        {
            Away++;
            if (Asked == Latin(kind)) Asked = null;
        }
        private static string Latin(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View, Windows, Question> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 0);
        world.AddItem(101, 14, world.Icon1, "Zeta Beam", 1, 1);
        world.AddItem(102, 14, world.Icon2, "Alpha Beam", 2, 1);
        world.AddItem(103, 10, world.Icon1, "Rounds", 1, 100);
        world.AddItem(104, 13, world.Icon2, "Ore", 0, 10);
        world.AddItem(105, 0, world.Icon2, "Cloak", 3, 1);
        world.Gadgets1278 = view.Gadgets2C;
        world.OptionsManager = EnbOptionsManager.Load(9, default, new EnbControlKeysTests.Disk());
        var windows = new Windows();
        world.PlayerWindows1284 = windows;
        var question = new Question();
        var own = view.Object34; // the view's own window
        view.Object34 = question;
        SetMoney(world, 1234567);
        windows.Cargo = new EnbCargoWindow(world, windows);
        windows.Cargo.Load();
        windows.Cargo.SetView(view, false);
        rig.Said.Clear();
        s_sounds.Clear();
        body(rig, world, view, windows, question);
        windows.Cargo.SetView(null, false);
        windows.Cargo.Release();
        view.Object34 = own;
        world.OptionsManager.Destroy();
    });

    private static void SetUInt64(EnbAuxDataUInt64* to, ulong value)
    {
        to->Value = value;
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    private static void SetMoney(EnbItemsTestWorld world, ulong value) => SetUInt64(&((EnbLocalPlayerAuxData*)world.Tree)->Money, value);

    private static EnbItemAuxData* Ware(EnbItemsTestWorld world, int slot) => (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->VendorInventory.Begin[slot];

    private static void Put(EnbItemAuxData* item, int id, int count, ulong price, float paid = 0f)
    {
        EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
        EnbItemsTestWorld.Set(&item->StackCount, count);
        SetUInt64(&item->Price, price);
        EnbItemsTestWorld.Set(&item->AveCost, paid);
    }

    // 0 Zeta 300, 1 Alpha 500, 2 Rounds 3, 3 nothing, 4 Ore 40, 5 Zeta 200, 6 Cloak 900, 7 Rounds 3, 8 Alpha 300, 9 Zeta 100, 10 Zeta 300.
    private static void Stock(EnbItemsTestWorld world)
    {
        (int Id, ulong Price)[] wares = [(101, 300), (102, 500), (103, 3), (-1, 0), (104, 40), (101, 200), (105, 900), (103, 3), (102, 300), (101, 100), (101, 300)];
        for (int i = 0; i < 128; i++) Put(Ware(world, i), i < wares.Length ? wares[i].Id : -2, 1, i < wares.Length ? wares[i].Price : 0);
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    // Nothing is new any more; a question goes when the slots are looked at anew.
    private static void Known(EnbItemsTestWorld world)
    {
        world.Ship!.NormalizeAuxData();
        world.Partner?.NormalizeAuxData();
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
    }

    private static bool Act(EnbInterfaceWindow window, int id)
    {
        var sort = new EnbLocalInterfaceSort(window);
        bool used = window.OnAction(id);
        sort.Close();
        return used;
    }

    private static string Text(string name, EnbRenderObjClass model) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), model));
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    private static int[] Slots(EnbSlotWindow window) => [.. Enumerable.Range(0, window.GadgetCount).Select(i => window.GetGadget(i)!.GetSlot())];
    private static string On(EnbVendorWindow window, int from, int count) => string.Concat(Enumerable.Range(from, count).Select(i => window.GetButton(i)!.IsEnabled() ? 'x' : '-'));

    private static EnbVendorWindow Vendor(EnbItemsTestWorld world, EnbUiView? view)
    {
        var window = new EnbVendorWindow(world);
        window.Load();
        if (view is not null) window.SetView(view, true);
        return window;
    }

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    // A press on a slot, by its gadget's event.
    private static void Choose(EnbSlotWindow window, int place)
    {
        var sort = new EnbLocalInterfaceSort(window);
        var e = new EnbInputEvent { Key = 1 };
        window.GetGadget(place)!.OnEvent(ref e, 0f, 0f, 1);
        e.Flags = 0x1000;
        window.GetGadget(place)!.OnEvent(ref e, 0f, 0f, 4);
        sort.Close();
    }

    // ---- the vendor ----

    [InstalledRetailFact(windowsOnly: true)]
    public void TheVendorsWindowHasItsPartsInTheInstalledModel() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        var window = Vendor(world, view);
        Assert.Empty(rig.Said);
        var model = window.ModelD0!;
        Assert.Equal((5, EnbInventoryWindowKind.VendorTrade, 4), (window.GadgetCount, window.KindBC, window.InventoryC0));
        string[] parts = ["category00", "category01", "category02", "category03", "category04", "category05", "buy", "buy_stack", "sell", "sellall", "compare", "sort", "exit"];
        for (int i = 0; i < parts.Length; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            Assert.NotNull(part);
            var button = window.GetButton(i)!;
            Assert.Same(part, button.Object30);
            part.ReleaseRef();
            Assert.Equal((0x55u, 4u, window.GetGadget(0)!.Sort0C), (button.EventMask10, button.Looks60, button.Sort0C));
            if (i < 12) Assert.Same(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(parts[i] + "_ce02a\0"), model), button.Text34);
            else Assert.Null(button.Text34);
        }
        Assert.NotEmpty(Tooltip(window.GetButton(10)!));
        for (int i = 0; i < 5; i++)
        {
            var bar = window.GetBar(i)!;
            var part = model.GetSubObjectByName($"HIGHLIGHT{i:00}")!;
            Assert.Same(part, bar.Object30);
            part.ReleaseRef();
            Assert.Same(window.GetGadget(i), bar.Target64);
            Assert.Equal((0x55u, window.GetGadget(i)!.Sort0C - 1), (bar.EventMask10, bar.Sort0C));
        }
        Assert.Equal((false, 5, 1, window.GetGadget(0)!.Sort0C), (window.Slider160!.Horizontal84, window.Slider160.VisibleNotches134, window.Slider160.SlotsPerNotch130, window.Slider160.Sort0C));
        Assert.Same(model, window.Slider160.Slider60);
        Assert.Null(model.GetSubObjectByName("tutorial")); // which client.exe hides when it is there
        Assert.Equal(2, window.Keys4C.Count);
        Close(window);
        Assert.Equal(1, world.LinesEnded);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_ce02a.ini"));
        Assert.Empty(rig.Said);

        // Without the player's windows.
        world.PlayerWindows1284 = null;
        window = new EnbVendorWindow(world);
        Assert.Equal([$"{0x6A}"], rig.Said);
        window.Load();
        window.SetView(view, false);
        window.Open();
        Assert.Equal([$"{0x6A}", $"{0xF7}"], rig.Said);
        Close(window);
        world.PlayerWindows1284 = windows;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKindsOfWaresAndTheirOrder() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        var window = Vendor(world, view);
        var model = window.ModelD0!;
        Frame(rig, view);
        Assert.Equal("1,234,567", Text("credits00_ce02a", model));
        Assert.True(windows.Cargo!.Open7C);
        Assert.Equal(["choose True"], windows.Calls);
        // By the number of the kind: devices (0), ammunition (10), goods (13), beams (14). The first one is shown.
        Assert.Equal((4, 0, "xxxx--"), (window.KindCount138, window.Kind13C, On(window, 0, 6)));
        Assert.Equal(["Devices", "Ammo", "Goods", "Beam"], Enumerable.Range(0, 4).Select(i => Rig.TextOf(window.GetButton(i)!.Text34!)));
        Assert.Equal([1, 0, 0, 0], Enumerable.Range(0, 4).Select(i => window.GetButton(i)!.Text34!.Field44C));
        Assert.Equal([6, -1, -1, -1, -1], Slots(window));
        // What the slot says below the name: how many the player has. A slot nobody has shown yet has an empty name.
        Assert.Equal(" ", Text("WRAP_text01_ce02a", model));
        foreach (var (items, slots, said) in new[] { (1, 1, "Owned: 1"), (0, 0, " "), (5, 2, "Owned: 5 in 2 slots"), (7, 1, "Owned: 7") })
        {
            world.Owned = _ => (items, slots);
            window.GetGadget(0)!.Step(true);
            Assert.Equal(said, Text("owned00_ce02a", model));
        }
        world.Owned = null;
        // By the price, of two equal ones the first first.
        s_sounds.Clear();
        Assert.True(Act(window, 6 + 3));
        Assert.Equal(["fontclick.wav"], s_sounds);
        Assert.Equal([9, 5, 0, 8, 10, 1], window.Order.ToArray());
        Assert.Equal((3, "9 5 0 8 10"), (window.Kind13C, string.Join(' ', Slots(window))));
        Assert.Equal([0, 0, 0, 1], Enumerable.Range(0, 4).Select(i => window.GetButton(i)!.Text34!.Field44C));
        Frame(rig, view);
        window.Slider160!.HitTest(0f, 0f); // which counts the slots
        window.Slider160.SetValue(1f, false);
        Assert.Equal([5, 0, 8, 10, 1], Slots(window));
        // By the name; the button says the other way.
        Assert.Equal(("Name sort", false), (Rig.TextOf(window.GetButton(11)!.Text34!), world.OptionsManager!.GetBoolean("Trade_Sort_By_Name"u8)));
        string tooltip = Tooltip(window.GetButton(11)!);
        Assert.True(Act(window, 0x11));
        Assert.Equal(("Price sort", true), (Rig.TextOf(window.GetButton(11)!.Text34!), world.OptionsManager.GetBoolean("Trade_Sort_By_Name"u8)));
        Assert.NotEqual(tooltip, Tooltip(window.GetButton(11)!));
        Assert.Equal([1, 8, 0, 5, 9, 10], window.Order.ToArray());
        Act(window, 0x11);
        Assert.Equal("Name sort", Rig.TextOf(window.GetButton(11)!.Text34!));
        // A place without a kind is the last one.
        Act(window, 6 + 5);
        Assert.Equal(3, window.Kind13C);
        // The goods are sold out: the same place is another kind.
        Act(window, 6 + 2);
        Assert.Equal([4], window.Order.ToArray());
        EnbItemsTestWorld.Set(&Ware(world, 4)->ItemTemplateID, -2);
        Frame(rig, view);
        // As in retail the old order is shown once more before the new one is made, so the ware that is gone is asked for its name.
        Assert.All(rig.Said, line => Assert.Equal($"{0x73}", line));
        rig.Said.Clear();
        Assert.Equal((3, 2, "Beam", "xxx---"), (window.KindCount138, window.Kind13C, Rig.TextOf(window.GetButton(2)!.Text34!), On(window, 0, 6)));
        // Money that is new is written.
        SetMoney(world, 5);
        Frame(rig, view);
        Assert.Equal("5", Text("credits00_ce02a", model));
        // Closed with the hold; opened again at the first kind.
        s_sounds.Clear();
        Assert.True(Act(window, 0x12));
        Assert.Equal((false, false, 0, EnbVendorWindow.NoKind), (window.Open7C, windows.Cargo.Open7C, window.Order.Length, window.Kind13C));
        Assert.Equal(["Roll_Select02b.wav"], s_sounds);
        window.Open();
        Assert.Equal(0, window.Kind13C);
        // None of the player's windows is open any more: it closes too. Another one keeps it.
        windows.Others = true;
        windows.Cargo.Close();
        Frame(rig, view);
        Assert.True(window.Open7C);
        windows.Others = false;
        Frame(rig, view);
        Assert.False(window.Open7C);
        Close(window);

        // Eight kinds: the first six. None at all: all names are bright, and nothing is there.
        for (int i = 0; i < 8; i++)
        {
            world.AddItem((uint)(200 + i), i + 1, world.Icon1, "Thing " + i);
            Put(Ware(world, i), 200 + i, 1, 1);
        }
        window = Vendor(world, view);
        Assert.Equal((6, "xxxxxx", "Engines"), (window.KindCount138, On(window, 0, 6), Rig.TextOf(window.GetButton(5)!.Text34!)));
        Close(window);
        for (int i = 0; i < 128; i++) EnbItemsTestWorld.Set(&Ware(world, i)->ItemTemplateID, -2);
        window = Vendor(world, view);
        for (int i = 0; i < 4; i++) Frame(rig, view);
        Assert.Equal((0, EnbVendorWindow.NoKind, "------"), (window.KindCount138, window.Kind13C, On(window, 0, 6)));
        Assert.Equal([1, 1, 1, 1, 1, 1], Enumerable.Range(0, 6).Select(i => window.GetButton(i)!.Text34!.Field44C));
        Assert.Equal([-1, -1, -1, -1, -1], Slots(window));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThePlayerHasIsComparedWithTheWares() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        Put(world.Cargo(0), 102, 1, 1);
        Put(world.Cargo(1), -1, 1, 1);
        EnbItemsTestWorld.Set(&world.Ammo(0)->ItemTemplateID, 103);
        EnbItemsTestWorld.Set(&((EnbItemAuxData*)world.Equipped(1))->ItemTemplateID, 105);
        var window = Vendor(world, view);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Assert.True(Act(window, 0x10));
        Assert.Equal(EnbVendorWindow.Comparing, window.Kind13C);
        // As in retail an empty place of the vendor's list is shown with them.
        Assert.Equal([3, 2, 7, 8, 1, 6], window.Order.ToArray());
        Assert.Equal([0, 0, 0, 0], Enumerable.Range(0, 4).Select(i => window.GetButton(i)!.Text34!.Field44C));
        // Sorted the other way it stays the comparison.
        Act(window, 0x11);
        Assert.Equal((EnbVendorWindow.Comparing, "1 8 6 3 2 7"), (window.Kind13C, string.Join(' ', window.Order.ToArray())));
        // Something new in the hold is looked for at once.
        Put(world.Cargo(1), 104, 1, 1);
        Frame(rig, view);
        Assert.Equal([1, 8, 6, 3, 4, 2, 7], window.Order.ToArray());
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WaresAreBought() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        var window = Vendor(world, view);
        Act(window, 6 + 1); // ammunition: 2 and 7
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Assert.Equal("----", On(window, 6, 4));
        s_sounds.Clear();
        Assert.True(Act(window, 0xC)); // nothing is chosen
        Assert.Empty(s_sounds);
        var plain = window.GetBar(1)!.GetTexture();
        Choose(window, 1);
        Assert.Equal((7, 1), (window.SelectedB4, window.Place170));
        Assert.NotSame(plain, window.GetBar(1)!.GetTexture());
        Assert.Same(plain, window.GetBar(0)!.GetTexture());
        Frame(rig, view);
        Assert.Equal("xx--", On(window, 6, 4));
        s_sounds.Clear();
        Assert.True(Act(window, 0xC));
        Assert.Equal([(4, 7, 1, -1, 1)], world.SentMoves);
        Assert.Contains("Roll_Select02b.wav", s_sounds);
        Assert.Null(question.Asked);
        for (int i = 0; i < 3; i++) Frame(rig, view);
        // A pile: asked first.
        world.SentMoves.Clear();
        SetUInt64(&Ware(world, 7)->Price, 1234);
        for (int i = 0; i < 3; i++) Frame(rig, view);
        Known(world);
        Frame(rig, view);
        Choose(window, Array.IndexOf(Slots(window), 7));
        Act(window, 0xD);
        Assert.Equal(("BUY_CONFIRMATION", "Confirm purchase of 100 Rounds for 123,400 credits?", 0x140, 1), (question.Asked, question.Text, question.Width, window.Asks174));
        Frame(rig, view);
        Assert.NotNull(question.Asked);
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal([(4, 7, 1, -1, 100)], world.SentMoves);
        Assert.Equal((null, 0), (question.Asked, window.Asks174));
        // No.
        world.SentMoves.Clear();
        for (int i = 0; i < 3; i++) Frame(rig, view);
        Act(window, 0xD);
        question.Answer = 2;
        Frame(rig, view);
        Assert.Equal((0, null, 0), (world.SentMoves.Count, question.Asked, window.Asks174));
        // Another kind, and the question goes.
        Act(window, 0xD);
        Assert.NotNull(question.Asked);
        Act(window, 6);
        Assert.Equal((null, 0, -1, -1), (question.Asked, window.Asks174, window.SelectedB4, window.Place170));
        Assert.Same(plain, window.GetBar(1)!.GetTexture());
        // One of which only one goes in a pile.
        Choose(window, 0);
        Frame(rig, view);
        Assert.Equal("x---", On(window, 6, 4));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThingsAreSold() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        for (int i = 0; i < 40; i++) EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, i < 6 ? -1 : -2);
        Put(world.Cargo(0), 103, 40, 7);
        Put(world.Cargo(1), 104, 3, 100, 150.9f);
        Put(world.Cargo(2), 104, 2, 70, 150.9f);
        Put(world.Cargo(3), 101, 1, 10, 900f);
        Put(world.Cargo(4), 104, 1, 150, 150.9f);
        var window = Vendor(world, view);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        var hold = windows.Cargo!;
        void Hold(int slot)
        {
            Choose(hold, slot);
            Assert.Equal(slot, hold.SelectedB4);
            for (int i = 0; i < 3; i++) Frame(rig, view);
            world.SentMoves.Clear();
        }
        Assert.False(Act(window, 0xE) && s_sounds.Contains("Roll_Select02b.wav")); // nothing is chosen
        Hold(0);
        Assert.Equal("--xx", On(window, 6, 4));
        Act(window, 0xE);
        Assert.Equal([(1, 0, 4, -1, 1)], world.SentMoves);
        // All of them: asked with the sum.
        Hold(0);
        Act(window, 0xF);
        Assert.Equal(("Are you sure you want to sell the whole stack for 280 credits?", 4), (question.Text, window.Asks174));
        Frame(rig, view);
        Assert.NotNull(question.Asked);
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal([(1, 0, 4, -1, 40)], world.SentMoves);
        Assert.Equal((null, 0), (question.Asked, window.Asks174));
        // Goods for less than they cost, and for less than half of it.
        Hold(1);
        Act(window, 0xE);
        Assert.Equal(("You will take a loss on this sale. Do you wish to proceed?", 2, 0), (question.Text, window.Asks174, world.SentMoves.Count));
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal([(1, 1, 4, -1, 1)], world.SentMoves);
        Hold(2);
        Act(window, 0xF);
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal(("You will take significant losses on this sale. Do you wish to proceed?", 3, 0), (question.Text, window.Asks174, world.SentMoves.Count));
        Assert.NotNull(question.Asked);
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal([(1, 2, 4, -1, 2)], world.SentMoves);
        // Something else, whatever it cost; and goods that cost no more, as a whole number.
        Hold(3);
        Assert.Equal("--x-", On(window, 6, 4));
        Act(window, 0xE);
        Assert.Equal([(1, 3, 4, -1, 1)], world.SentMoves);
        Hold(4);
        Act(window, 0xE);
        Assert.Equal([(1, 4, 4, -1, 1)], world.SentMoves);
        // It is gone while the question stands there: no answer counts, and none is chosen.
        Hold(1);
        Act(window, 0xF);
        Assert.NotNull(question.Asked);
        Put(world.Cargo(1), -1, 0, 0);
        question.Answer = 1;
        Frame(rig, view);
        Assert.Equal((null, 0, -1, 0), (question.Asked, window.Asks174, hold.SelectedB4, world.SentMoves.Count));
        Frame(rig, view);
        Assert.Equal("----", On(window, 6, 4));
        Close(window);
        Assert.Empty(rig.Said);
    });

    // What lies in the view for a window, front first.
    private static List<EnbGadget> GadgetsOf(EnbUiView view, EnbInterfaceWindow window)
    {
        var all = new List<EnbGadget>();
        for (var gadgets = new EnbGadgetIterator(view.Gadgets2C); gadgets.Current() is { } gadget; gadgets.Next()) if (gadget.Group08 == window.Key) all.Add(gadget);
        return all;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheVendorsWindowShowsAtOnceAndLooksAtAnew() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        Known(world);
        var window = Vendor(world, view);
        // The money before the first frame; the background behind all.
        Assert.Equal("1,234,567", Text("credits00_ce02a", window.ModelD0!));
        Assert.IsType<EnbWindowBackGadget>(GadgetsOf(view, window)[^1]);
        // For three frames it looks at the wares itself, whatever the server says; then only when something is new.
        Ware(world, 6)->ItemTemplateID.Value = -2;
        Frame(rig, view);
        Assert.Equal(3, window.KindCount138);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Ware(world, 6)->ItemTemplateID.Value = 105;
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Assert.Equal(3, window.KindCount138);
        EnbItemsTestWorld.Set(&Ware(world, 6)->ItemTemplateID, 105);
        Frame(rig, view);
        Assert.Equal(4, window.KindCount138);
        Known(world);
        Frame(rig, view);
        // A ware becomes one of another kind, in the slots that are there: seen when the wares are chosen anew, as when the hold is new. Then the names are new, and a place without a kind has the first name of all.
        Act(window, 6 + 3);
        Put(Ware(world, 4), 101, 1, 10);
        Frame(rig, view);
        Assert.Equal(4, window.KindCount138);
        EnbItemsTestWorld.Set(&world.Cargo(0)->StackCount, 1);
        Frame(rig, view);
        Assert.Equal((3, "Beam", "Devices"), (window.KindCount138, Rig.TextOf(window.GetButton(2)!.Text34!), Rig.TextOf(window.GetButton(3)!.Text34!)));
        Known(world);
        Frame(rig, view);
        // The button of the order says the other way, by its own texts.
        string Said(string key)
        {
            window.GetButton(0)!.SetLocalizedTooltip("UI_TRADE\0"u8, Encoding.ASCII.GetBytes(key + "\0"));
            return Tooltip(window.GetButton(0)!);
        }
        Assert.Equal(Said("SORT_NAME"), Tooltip(window.GetButton(11)!));
        Act(window, 0x11);
        Assert.Equal(Said("SORT_PRICE"), Tooltip(window.GetButton(11)!));
        Act(window, 0x11);
        // Closed it keeps what its slots show.
        Act(window, 6 + 2);
        int[] shown = Slots(window);
        Assert.NotEqual(-1, shown[0]);
        window.Close();
        EnbItemsTestWorld.Set(&Ware(world, 12)->ItemTemplateID, 101);
        Frame(rig, view);
        Assert.Equal(shown, Slots(window));
        Close(window);
        // Its two pictures of a bar are let go.
        var chosen = rig.Assets.GetTexture("I_blank_SEL.tga", 1, 0, true)!;
        int before = chosen.RefCount;
        window = Vendor(world, view);
        var plain = window.GetBar(0)!.GetTexture()!;
        Close(window);
        int plainBefore = plain.RefCount;
        Close(Vendor(world, view));
        Assert.Equal((before, plainBefore), (chosen.RefCount, plain.RefCount));
        chosen.ReleaseRef();
        rig.Said.Clear(); // the ware that went without a word of the server is asked for its name
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionGoesWithWhatItWasAbout() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        for (int i = 11; i < 17; i++) Put(Ware(world, i), 103, 1, 3);
        for (int i = 0; i < 40; i++) EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, i < 6 ? -1 : -2);
        Put(world.Cargo(0), 103, 40, 7);
        Put(world.Cargo(1), 103, 30, 7);
        var window = Vendor(world, view);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Known(world);
        Frame(rig, view);
        var hold = windows.Cargo!;
        void AskToSell()
        {
            Choose(hold, 0);
            Frame(rig, view);
            Act(window, 0xF);
            Frame(rig, view);
            Assert.NotNull(question.Asked);
        }
        foreach (int id in new[] { 6 + 1, 0x10, 0x11 })
        {
            AskToSell();
            Act(window, id);
            Assert.Equal((id, null, 0), (id, question.Asked, window.Asks174));
        }
        // Another thing in the hold.
        AskToSell();
        Choose(hold, 1);
        Frame(rig, view);
        Assert.Null(question.Asked);
        // Something else is bought, by its key: Alt+B; without Alt it is no key of this window.
        Act(window, 6 + 1);
        Choose(window, 0);
        Frame(rig, view);
        AskToSell();
        world.SentMoves.Clear();
        bool Press(ushort key, ushort flags)
        {
            var e = new EnbInputEvent { Key = key, Flags = flags };
            var sort = new EnbLocalInterfaceSort(window);
            bool used = view.Dispatcher04.Dispatch(in e);
            sort.Close();
            return used;
        }
        Assert.False(Press(0x42, 0));
        Assert.NotNull(question.Asked);
        Assert.True(Press(0x42, 0x400));
        Assert.Equal((null, (4, 2, 1, -1, 1)), (question.Asked, Assert.Single(world.SentMoves)));
        world.SentMoves.Clear();
        Assert.True(Press(0x53, 0x400));
        Assert.Equal((1, 0, 4, -1, 1), Assert.Single(world.SentMoves));
        // The window goes.
        AskToSell();
        window.Close();
        Assert.Null(question.Asked);
        window.Open();
        for (int i = 0; i < 5; i++) Frame(rig, view);

        // The question about a ware goes when the slots are looked at anew; the bar goes with the ware. Its name is only lent to the question.
        Act(window, 6 + 1);
        Choose(window, 1);
        Frame(rig, view);
        byte* name = world.FindItem(103)!.Name14.Ptr;
        byte shared = name[-1];
        Act(window, 0xD);
        Assert.NotNull(question.Asked);
        Assert.Equal(shared, name[-1]);
        window.Slider160!.HitTest(0f, 0f);
        window.Slider160.SetValue(1f, false);
        Assert.Equal((null, 1, 0), (question.Asked, window.FirstA8, window.Place170));
        window.Slider160.SetValue(3f, false);
        Assert.Equal(-2, window.Place170);
        // It stays down there when the hold is new. As in retail a new price shows them from the first one, though the slider stays.
        EnbItemsTestWorld.Set(&world.Cargo(5)->StackCount, 1);
        Frame(rig, view);
        Assert.Equal((3, 3f), (window.FirstA8, window.Slider160.Value_D4));
        Known(world);
        SetUInt64(&Ware(world, 2)->Price, 4);
        Frame(rig, view);
        Assert.Equal((0, 3f), (window.FirstA8, window.Slider160.Value_D4));
        Known(world);

        // Compared: none is chosen; in the other order none too. The vault counts as well.
        var kept = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin[0];
        EnbItemsTestWorld.Set(&kept->ItemTemplateID, 105);
        Put(world.Cargo(2), 104, 1, 1);
        Act(window, 0x10);
        Assert.Equal(-1, window.SelectedB4);
        Assert.Contains(6, window.Order.ToArray());
        int place = window.Order.IndexOf(4);
        Assert.InRange(place, 0, 13);
        window.Slider160.HitTest(0f, 0f);
        window.Slider160.SetValue(place, false);
        Choose(window, place - window.FirstA8);
        Assert.Equal(4, window.SelectedB4);
        Act(window, 0x11);
        Assert.Equal(-1, window.SelectedB4);
        Act(window, 0x11);
        // The chosen one is compared no more: as in retail it counts as the first of all.
        window.Slider160.SetValue(place, false);
        Choose(window, place - window.FirstA8);
        Assert.Equal(4, window.SelectedB4);
        Put(world.Cargo(2), -1, 0, 0);
        Frame(rig, view);
        Assert.DoesNotContain(4, window.Order.ToArray());
        Assert.Equal((4, -window.FirstA8), (window.SelectedB4, window.Place170));
        // The lists of what the player has are made once.
        for (int i = 0; i < 3; i++) Act(window, 0x10);
        uint used = Used;
        for (int i = 0; i < 20; i++) Act(window, 0x10);
        Assert.Equal(used, Used);
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLineStartsAnewAndTheTradeToo() => WithPartner((rig, world, view, windows) =>
    {
        var line = new EnbTextEntryWindow(world, EnbTextEntryWindow.Number, 5);
        line.Load();
        line.SetView(view, true);
        Assert.IsType<EnbMovableBackGadget>(GadgetsOf(view, line)[^1]);
        Assert.NotEqual(0u, line.LineAC!.Flags7C & EnbTextGadget.Centred);
        foreach (char key in "12")
        {
            var e = new EnbInputEvent { Key = key };
            line.LineAC.OnEvent(ref e, 0f, 0f, 0x100);
        }
        Frame(rig, view);
        Assert.Equal("12", Rig.TextOf(line.LineAC.Text44!));
        line.OnAction(3);
        line.Close();
        line.Open();
        Assert.Equal((0, "", true, true), (line.ResultC0, Typed(line), line.GetButton(0)!.IsEnabled(), line.LineAC.Active3C));
        line.Close();
        Assert.Null(EnbInputGadget.ActiveUI);
        Close(line);
        // A name is written anew each frame, and leaves nothing.
        line = new EnbTextEntryWindow(world, EnbTextEntryWindow.Name, 12) { AsNameCD = true };
        line.Load();
        line.SetView(view, true);
        Type(line, "loric");
        for (int i = 0; i < 5; i++) Frame(rig, view);
        uint used = Used;
        for (int i = 0; i < 50; i++) Frame(rig, view);
        Assert.Equal((used, "Loric"), (Used, Typed(line)));
        Close(line);

        var window = Trade(world, view);
        var model = window.Mesh84.Model1C!;
        // Done, but closed by hand before the two seconds are over: the next trade is a new one.
        window.SetDone();
        window.Close();
        window.Open();
        Assert.Equal((0f, true, true, true), (window.ClosesD8, window.GetButton(2)!.IsEnabled(), window.MineAC!.Open7C, window.TheirsB0!.Open7C));
        Act(window, 4);
        window.Close();
        Assert.False(window.AmountB4!.Open7C);
        window.Open();
        // The other one's money is written when it is new, and only then; a text that was hidden is seen again.
        Known(world);
        Frame(rig, view);
        var theirs = EnbAttachedTexts.Instance!.Get("CRED2_TRADE00\0"u8, model);
        theirs.SetTextWidgetText("?\0"u8, 0);
        theirs.SetHidden(true);
        Frame(rig, view);
        Assert.Equal(("?", true), (Rig.TextOf(theirs), theirs.IsHidden()));
        SetUInt64(OfferedMoney(world.Partner!), 12);
        Frame(rig, view);
        Assert.Equal(("12", false), (Rig.TextOf(theirs), theirs.IsHidden()));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowOfTheViewAsksWithItsInstalledAnswers() => With((rig, world, view, windows, question) =>
    {
        // The question itself, not the one of this test.
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        var asks = new EnbQuestionWindow(view, in layer);
        layer.Release();
        asks.Load();
        view.Object34 = asks;
        Stock(world);
        var window = Vendor(world, view);
        Act(window, 6 + 1);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Known(world);
        Frame(rig, view);
        Choose(window, 1);
        Frame(rig, view);
        Act(window, 0xD);
        Assert.Equal((true, "BUY_CONFIRMATION", 1), (asks.Open7C, Encoding.ASCII.GetString(asks.Name18C), window.Asks174));
        // Another kind of wares, and it goes.
        Act(window, 6);
        Assert.False(asks.Open7C);
        Act(window, 6 + 1);
        Choose(window, 0);
        Frame(rig, view);
        Act(window, 0xD);
        Assert.True(asks.Open7C);
        world.SentMoves.Clear();
        asks.OnAction(1);
        for (int i = 0; i < 3; i++) Frame(rig, view);
        Assert.Equal([(4, 2, 1, -1, 100)], world.SentMoves);
        Assert.False(asks.Open7C);
        Close(window);
        view.Object34 = question;
        asks.SetView(null, false);
        asks.Release();
        Assert.Empty(rig.Said);
    });

    // ---- a line to type in ----

    private static void Type(EnbTextEntryWindow window, string text) => window.SetText(Encoding.Latin1.GetBytes(text + "\0"));

    private static string Typed(EnbTextEntryWindow window)
    {
        byte* text = window.CopyText();
        string s = Encoding.Latin1.GetString(EnbGadget.TextOf(text));
        EnbRetailHeap.FreeMemory(text);
        return s;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ANumberOrANameIsTyped() => With((rig, world, view, windows, question) =>
    {
        foreach (int kind in new[] { EnbTextEntryWindow.Number, EnbTextEntryWindow.Name, 2 })
        {
            var window = new EnbTextEntryWindow(world, kind, 5);
            Assert.True(window.CopyText() == null);
            window.Load();
            Assert.Empty(rig.Said);
            var model = window.Mesh84.Model1C!;
            string[] parts = ["CANCEL", "EXIT", "CONFIRM", "VALUE_BUTTON", "TEXT_BOX"];
            for (int i = 0; i < 5; i++)
            {
                var part = model.GetSubObjectByName(parts[i]);
                Assert.NotNull(part);
                if (i < 4)
                {
                    Assert.Same(part, window.GetButton(i)!.Object30);
                    Assert.Equal((-1001, 0x55u, 3u), (window.GetButton(i)!.Sort0C, window.GetButton(i)!.EventMask10, window.GetButton(i)!.Looks60));
                    Assert.NotEmpty(Tooltip(window.GetButton(i)!));
                }
                else Assert.Same(part, window.LineAC!.Model48);
                part.ReleaseRef();
            }
            window.SetTitle("How much\0"u8);
            Assert.Equal("How much", Text("TITLE01", model));
            window.SetView(view, true);
            Assert.Same(window.LineAC, EnbInputGadget.ActiveUI);
            Assert.Equal((0, ""), (window.ResultC0, Typed(window)));
            Assert.True(window.GetButton(2)!.IsEnabled());
            // What the kind lets in, key by key, and no more than its length.
            foreach (char key in "1A 2B")
            {
                var e = new EnbInputEvent { Key = key };
                Assert.True(window.LineAC!.OnEvent(ref e, 0f, 0f, 0x100));
            }
            Assert.Equal(kind == EnbTextEntryWindow.Number ? "12" : kind == EnbTextEntryWindow.Name ? "ab" : "1a 2b", Typed(window));
            Type(window, kind == EnbTextEntryWindow.Number ? "1234567" : "abCdefg");
            Assert.Equal(kind == EnbTextEntryWindow.Number ? "12345" : "abCde", Typed(window));
            if (kind == EnbTextEntryWindow.Name)
            {
                window.AsNameCD = true;
                Frame(rig, view);
                Assert.Equal("Abcde", Typed(window));
            }
            Frame(rig, view);
            Assert.Equal(0, window.ResultC0);
            // Return: the line lets go of the keys.
            window.LineAC!.SetActive(false);
            Frame(rig, view);
            Assert.Equal(2, window.ResultC0);
            window.Close();
            Assert.False(window.Open7C || window.GetButton(0)!.IsEnabled());
            s_sounds.Clear();
            foreach (var (id, result) in new[] { (1, 1), (2, 1), (3, 2) })
            {
                window.Open();
                Type(window, "12");
                Assert.True(window.OnAction(id));
                Assert.Equal((result, false), (window.ResultC0, window.LineAC.Active3C));
                Frame(rig, view);
                Assert.Equal(result, window.ResultC0);
                window.Close();
            }
            Assert.Equal(3, s_sounds.Count(s => s == "Roll_Select02b.wav"));
            // A click on the line empties it.
            window.Open();
            Type(window, "12");
            Assert.True(window.OnAction(4));
            Assert.Equal(("", true, "message_1.wav"), (Typed(window), window.LineAC.Active3C, s_sounds[^1]));
            Assert.False(window.OnAction(5));
            Close(window);
            Assert.Null(EnbInputGadget.ActiveUI);
        }
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("FA_TRADE01A.INI"));
        Assert.Empty(rig.Said);
    });

    // ---- the trade between players ----

    private static EnbItemAuxData* Offer(EnbClientGameObject ship, int slot) => (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(ship)->PlayerTrade.Begin[slot];
    private static EnbAuxDataUInt64* OfferedMoney(EnbClientGameObject ship) => &((EnbShipAuxData*)ship.AuxDataTree)->TradeMoney;

    private static void WithPartner(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View, Windows> body) => With((rig, world, view, windows, question) =>
    {
        world.Player = world.Ship;
        world.Partner = world.NewShip();
        (world.PlayerId112C, world.PartnerId1134) = (7, 9);
        world.Names[7] = "Jenna";
        foreach (var ship in new[] { world.Ship!, world.Partner })
            for (int i = 0; i < 6; i++) Put(Offer(ship, i), -1, 0, 0);
        world.View1350 = view;
        body(rig, world, view, windows);
        world.View1350 = null;
    });

    private static EnbPlayerTradeWindow Trade(EnbItemsTestWorld world, EnbUiView? view, bool open = true)
    {
        var window = new EnbPlayerTradeWindow(world);
        window.Load();
        if (view is not null) window.SetView(view, open);
        return window;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTradeHasItsPartsInTheInstalledModel() => WithPartner((rig, world, view, windows) =>
    {
        var window = Trade(world, view);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        string[] parts = ["exit", "cancel", "confirm", "money"], texts = ["", "CANCEL_TRADE00", "CONFIRM_TRADE00", "MONEY_TRADE00"];
        for (int i = 0; i < 4; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            Assert.NotNull(part);
            var button = window.GetButton(i)!;
            Assert.Same(part, button.Object30);
            Assert.Equal((0x55u, 3u), (button.EventMask10, button.Looks60));
            Assert.NotEmpty(Tooltip(button));
            if (i > 0)
            {
                Assert.Same(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(texts[i] + "\0"), model), button.Text34);
                Assert.Equal(part.GetStaticSortLevel() - 1, button.Text34!.GetStaticSortLevel());
            }
            part.ReleaseRef();
        }
        Assert.Equal(Tooltip(window.GetButton(0)!), Tooltip(window.GetButton(1)!));
        Assert.Equal((6, EnbInventoryWindowKind.PlayerTrade, 6, EnbInventoryWindowKind.TargetTrade), (window.MineAC!.GadgetCount, window.MineAC.KindBC, window.TheirsB0!.GadgetCount, window.TheirsB0.KindBC));
        Assert.Same(window, window.MineAC.Local78);
        Assert.Same(window, window.TheirsB0.Local78);
        Assert.Equal((true, true, true, false), (window.Open7C, window.MineAC.Open7C, window.TheirsB0.Open7C, window.AmountB4!.Open7C));
        Assert.Equal("Enter Amount of Credits", Text("TITLE01", window.AmountB4.Mesh84.Model1C!));
        // Both persons in their parts, not from near.
        foreach (var (pip, name) in new[] { (window.MeCC!, "AVATAR_YOU"), (window.OtherD0!, "AVATAR_THEM") })
        {
            var part = model.GetSubObjectByName(name);
            Assert.NotNull(part);
            Assert.Same(part, pip.Place10);
            part.ReleaseRef();
            Assert.Equal((view, false), (pip.View04, pip.Near38));
        }
        Assert.Equal(["open 0"], windows.Calls);
        Assert.Equal(("Jenna", ""), (Text("PLAYER_NAME_TRADE00", model), Text("RECIPIENT_NAME_TRADE00", model).TrimEnd()));
        world.AskedPeople.Clear();
        Frame(rig, view);
        Assert.Equal([7u, 9u], world.AskedPeople);
        var (personalities, tutorial, definitions) = (EnbPersonalityManager.Current, EnbTutorialManager.Current, new EnbReadFiles());
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        var jenna = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
        world.People[7] = jenna;
        Frame(rig, view);
        Assert.Same(jenna, window.MeCC!.Person2C);
        Assert.Null(window.OtherD0!.Person2C);
        rig.Said.Clear(); // what the person says about its own parts here is not the window's
        // The other one's name comes later, and stays.
        world.Names[9] = "Loric";
        Frame(rig, view);
        world.Names[9] = "Else";
        Frame(rig, view);
        Assert.Equal("Loric", Text("RECIPIENT_NAME_TRADE00", model));
        window.Close();
        Assert.False(window.Open7C || window.MineAC.Open7C || window.TheirsB0.Open7C || windows.Cargo!.Open7C);
        Assert.Equal(["open 0", "close 0 bridge"], windows.Calls);
        Assert.Equal((null, 0), (window.MeCC.Shown30, window.StateD4));
        world.People.Clear();
        Assert.Equal(1, jenna.RefCount);
        jenna.ReleaseRef();
        (EnbPersonalityManager.Current, EnbTutorialManager.Current) = (personalities, tutorial);
        definitions.Dispose();
        // A hold that stood there already stays.
        windows.MayOpen = false;
        window.Open();
        window.Close();
        Assert.Equal(["open 0", "close 0 bridge", "open 0"], windows.Calls);
        // Freed while it is open: closed by its view first.
        window.Open();
        Close(window);
        Assert.Null(window.MeCC);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_trade00a.ini"));
        Assert.Empty(rig.Said);
        // Nobody knows the player's name.
        world.Names.Clear();
        window = Trade(world, view);
        Assert.Equal([$"{0xBD}"], rig.Said);
        Close(window);
    });

    /// <summary>Not in the original client: with Shift all of it and with Ctrl one goes by the right button into the first free box, and back into the hold; a box is kept until the server has answered, or has not.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AClickWithAKeyPutsItIntoTheTrade(bool docked) => WithPartner((rig, world, view, windows) =>
    {
        world.IsStationShown = docked;
        // Three piles and two free slots.
        for (int i = 0; i < 40; i++) Put(world.Cargo(i), i < 3 ? 103 : i is 3 or 5 ? -1 : i == 4 ? 104 : -2, i < 3 ? 10 + i : i == 4 ? 1 : 0, 0);
        var window = Trade(world, view);
        world.ShownTrade = window;
        Frame(rig, view);
        var hold = windows.Cargo!;
        Assert.True(hold.Open7C);
        List<(int From, int FromSlot, int To, int ToSlot, int Count)> Click(EnbInventoryWindow on, int slot, ushort keys, bool right = true)
        {
            int place = Array.IndexOf(Slots(on), slot);
            var sort = new EnbLocalInterfaceSort(on);
            var e = new EnbInputEvent { Key = (ushort)(right ? 2 : 1), Flags = keys };
            ((IEnbSlotListener)on).OnSlotEvent(on.GetGadget(place)!, ref e, right ? 0x10u : 1u);
            e.Flags = 0x1000;
            ((IEnbSlotListener)on).OnSlotEvent(on.GetGadget(place)!, ref e, right ? 0x40u : 4u);
            sort.Close();
            var sent = world.SentMoves.ToList();
            world.SentMoves.Clear();
            Frame(rig, view);
            return sent;
        }

        // One behind the other, before the server has said anything.
        Assert.Equal([(1, 0, 16, 0, 10)], Click(hold, 0, 0x100));
        Assert.Equal([(1, 1, 16, 1, 11)], Click(hold, 1, 0x100));
        Assert.Equal([(1, 2, 16, 2, 1)], Click(hold, 2, 0x200));
        Assert.Empty(Click(hold, 3, 0x100));
        Assert.Empty(Click(hold, 0, 0x100, right: false));
        // The first two lie there, the third was refused.
        Put(Offer(world.Ship!, 0), 103, 10, 0);
        Put(Offer(world.Ship!, 1), 103, 11, 0);
        Frame(rig, view);
        Assert.Equal([(1, 2, 16, 3, 12)], Click(hold, 2, 0x100));
        Frame(rig, view, 1700);
        Assert.Equal([(1, 2, 16, 4, 12)], Click(hold, 2, 0x100));
        Frame(rig, view, 300);
        Assert.Equal([(1, 2, 16, 2, 12)], Click(hold, 2, 0x100));
        // A box that was filled and taken empty is free at once.
        Put(Offer(world.Ship!, 2), 103, 12, 0);
        Frame(rig, view);
        Put(Offer(world.Ship!, 2), -1, 0, 0);
        Frame(rig, view);
        Assert.Equal([(1, 2, 16, 2, 12)], Click(hold, 2, 0x100));

        // Back.
        Assert.Equal([(16, 1, 1, 3, 11)], Click(window.MineAC!, 1, 0x100));
        Assert.Equal([(16, 1, 1, 5, 1)], Click(window.MineAC!, 1, 0x200));
        // Both free slots are kept; without an answer they are free again.
        Assert.Empty(Click(window.MineAC!, 1, 0x200));
        Frame(rig, view, 2100);
        Assert.Equal([(16, 1, 1, 3, 11)], Click(window.MineAC!, 1, 0x100));
        // The hold is full.
        foreach (int i in new[] { 3, 5 }) Put(world.Cargo(i), 104, 1, 0);
        Frame(rig, view);
        Assert.Empty(Click(window.MineAC!, 1, 0x100));
        foreach (int i in new[] { 3, 5 }) Put(world.Cargo(i), -1, 0, 0);
        Frame(rig, view);
        Assert.Equal([(16, 1, 1, 3, 11)], Click(window.MineAC!, 1, 0x100));
        Assert.Empty(Click(window.MineAC!, 5, 0x100));
        Put(Offer(world.Partner!, 0), 103, 5, 0);
        Frame(rig, view);
        Assert.Empty(rig.Said);
        Assert.Empty(Click(window.TheirsB0!, 0, 0x100));
        // As in retail it is examined there, whatever key is held; its category here is none of the game's (line 0xD1).
        Assert.True(window.TheirsB0!.Info9C!.Open7C);
        window.TheirsB0.Info9C.Close();
        Assert.Equal([$"{0xD1}"], rig.Said);
        rig.Said.Clear();

        // Full.
        for (int i = 0; i < 6; i++) Put(Offer(world.Ship!, i), 104, 1, 0);
        Frame(rig, view);
        Assert.Empty(Click(hold, 0, 0x100));
        // The credits are typed.
        for (int i = 0; i < 6; i++) Put(Offer(world.Ship!, i), -1, 0, 0);
        Frame(rig, view);
        Act(window, 4);
        Assert.Empty(Click(hold, 0, 0x100));
        window.AmountB4!.OnAction(1);
        Frame(rig, view);
        Assert.Equal([(1, 0, 16, 0, 10)], Click(hold, 0, 0x100));
        // Another trade keeps no box of the last one.
        window.Close();
        window.Open();
        Frame(rig, view);
        Assert.Equal([(1, 0, 16, 0, 10)], Click(hold, 0, 0x100));
        // Done: nothing, until the window is gone.
        window.SetDone();
        Assert.Empty(Click(hold, 0, 0x100));
        Assert.Empty(world.Chat);
        window.Close();
        hold.Open();
        Frame(rig, view);
        Assert.Equal(docked ? [(1, 0, 3, -1, 10)] : [], Click(hold, 0, 0x100));
        world.ShownTrade = null;
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void MoneyIsLaidDownAndTheServerIsTold() => WithPartner((rig, world, view, windows) =>
    {
        SetUInt64(OfferedMoney(world.Partner!), 2500);
        var window = Trade(world, view);
        var model = window.Mesh84.Model1C!;
        string Money() => string.Join(' ', new[] { "CREDITS_TRADE00", "CRED1_TRADE00", "CRED2_TRADE00" }.Select(t => Text(t, model)));
        Assert.Equal("1234567 0 2500", Money());
        void Known() => EnbTradeWindowTests.Known(world);
        Known();
        Frame(rig, view);
        world.Actions.Clear();
        s_sounds.Clear();
        Assert.True(Act(window, 4));
        Assert.Equal((true, "", false, false, "Roll_Select02b.wav"), (window.AmountB4!.Open7C, Typed(window.AmountB4), window.GetButton(2)!.IsEnabled(), window.MineAC!.Open7C, s_sounds[0]));
        Type(window.AmountB4, "1000");
        Frame(rig, view);
        Assert.True(window.AmountB4.Open7C);
        window.AmountB4.OnAction(3);
        Frame(rig, view);
        Assert.Equal((1000L, false, true, true), (window.OfferE0, window.AmountB4.Open7C, window.GetButton(2)!.IsEnabled(), window.MineAC.Open7C));
        Assert.Equal([(0x18, 9u, 1000)], world.Actions);
        Assert.Equal("1234567 1000 2500", Money());
        // What was laid down stands there; not more than there is, with that. No: as it was.
        SetMoney(world, 500);
        foreach (var (typed, sent) in new[] { ("1501", false), ("1500", true) })
        {
            world.Actions.Clear();
            world.Chat.Clear();
            Act(window, 4);
            Assert.Equal("1000", Typed(window.AmountB4));
            Type(window.AmountB4, typed);
            window.AmountB4.OnAction(3);
            Frame(rig, view);
            Assert.Equal((sent ? 1500L : 1000L, sent ? 1 : 0), (window.OfferE0, world.Actions.Count));
            Assert.Equal(sent ? [] : ["17 Insufficient credits."], world.Chat);
        }
        Act(window, 4);
        Type(window.AmountB4, "3");
        window.AmountB4.OnAction(1);
        Frame(rig, view);
        Assert.Equal((1500L, true), (window.OfferE0, window.GetButton(0)!.IsEnabled()));

        // Yes, no.
        world.Actions.Clear();
        Assert.True(Act(window, 3) && Act(window, 1) && Act(window, 2));
        Assert.False(Act(window, 5));
        Assert.Equal([(0x15, 9u, 0), (0x16, 9u, 0), (0x16, 9u, 0)], world.Actions);
        // They only ask: the server says what comes of it.
        Assert.Equal((true, true, true, 1500L, false, false), (window.Open7C, window.MineAC.Open7C, window.TheirsB0!.Open7C, window.OfferE0, window.ConfirmedDD, window.OtherConfirmedDE));
        // The player lays something down, or other money: a yes counts no more. The other one's money is only written.
        world.Actions.Clear();
        Known();
        Frame(rig, view);
        Assert.Empty(world.Actions);
        SetUInt64(OfferedMoney(world.Partner!), 99);
        Frame(rig, view);
        Assert.Equal(("500 1500 99", 0), (Money(), world.Actions.Count));
        Known();
        Put(Offer(world.Ship!, 2), 104, 5, 1);
        Frame(rig, view);
        Assert.Equal([(0x17, 9u, 0)], world.Actions);
        Known();
        SetUInt64(OfferedMoney(world.Ship!), 1500);
        Frame(rig, view);
        Assert.Equal([(0x17, 9u, 0), (0x17, 9u, 0)], world.Actions);
        Known();

        // Whoever has said yes: what the player changes is told, what the other one changes is not, and nobody's yes is taken back here.
        foreach (var (mine, theirs) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            window.SetConfirmed(mine);
            window.SetOtherConfirmed(theirs);
            for (int change = 0; change < 4; change++)
            {
                Known();
                Frame(rig, view);
                world.Actions.Clear();
                if (change == 0) Put(Offer(world.Ship!, 1), 104, 1, 1);
                else if (change == 1) SetUInt64(OfferedMoney(world.Ship!), 1500);
                else if (change == 2) SetUInt64(OfferedMoney(world.Partner!), 98);
                else Put(Offer(world.Partner!, 1), 104, 1, 1);
                Frame(rig, view);
                Assert.Equal(change < 2 ? [(0x17, 9u, 0)] : [], world.Actions);
                Assert.Equal((mine, theirs), (window.ConfirmedDD, window.OtherConfirmedDE));
                Assert.Equal(change < 2 ? Text("CRED2_TRADE00", model) : "98", Text("CRED2_TRADE00", model));
            }
        }
        SetUInt64(OfferedMoney(world.Partner!), 99);
        Frame(rig, view);
        Known();
        window.SetConfirmed(false);
        window.SetOtherConfirmed(false);

        // The limit counts in signed 64 bits: more than 32 bits of money, and so much that it is below 0.
        foreach (var (money, typed, sent) in new[] { (5_000_000_000UL, "999999999", true), (0x8000_0000_0000_0000UL, "1", false), (ulong.MaxValue, "999999999", false), (ulong.MaxValue, "999999998", true), (500UL, "1500", true) })
        {
            // -1 with the 999999999 that lie there is 999999998.
            SetMoney(world, money);
            world.Actions.Clear();
            world.Chat.Clear();
            Act(window, 4);
            Type(window.AmountB4, typed);
            window.AmountB4.OnAction(3);
            Frame(rig, view);
            Assert.Equal((typed, sent ? 1 : 0, sent ? 0 : 1), (typed, world.Actions.Count, world.Chat.Count));
        }
        Assert.Equal(1500L, window.OfferE0);
        Known();
        Frame(rig, view);

        // What the server says.
        string Told() => Text("REC_CONFIRM_TRADE00", model).TrimEnd();
        Assert.Equal("", Told());
        window.SetConfirmed(true);
        Assert.Equal(("Awaiting Trade Confirmation", true), (Told(), window.ConfirmedDD));
        window.SetOtherConfirmed(true);
        Assert.Equal(("Trade has been confirmed", true), (Told(), window.OtherConfirmedDE));
        window.SetDone();
        Assert.Equal(("Trading has successfully completed.", 2f, false), (Told(), window.ClosesD8, window.GetButton(0)!.IsEnabled()));
        Frame(rig, view, 1500);
        Assert.True(window.Open7C);
        Assert.Equal(0.5f, window.ClosesD8, 0.001f);
        Frame(rig, view, 600);
        Assert.Equal((false, 0f, false, false, ""), (window.Open7C, window.ClosesD8, window.ConfirmedDD, window.OtherConfirmedDE, Told()));
        // As in retail the money of the last trade is still written when it opens.
        window.Open();
        Assert.Equal((0L, "500 1500 99"), (window.OfferE0, Money()));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundTakesNothingWhileTheMoneyIsAsked() => WithPartner((rig, world, view, windows) =>
    {
        var model = rig.Assets.CreateRenderObj("TRADE00A")!;
        var asked = new EnbTextEntryWindow(world, 0, 9);
        asked.Load();
        asked.SetView(view, false);
        int count = asked.Count3C;
        var back = new EnbTradeBackGadget(model, asked);
        Assert.Equal(count + 1, asked.Count3C);
        var plain = new EnbWindowBackGadget(model);
        bool Takes(EnbGadget gadget)
        {
            var e = new EnbInputEvent { Key = 1 };
            return gadget.HandleInput(ref e, 0.5f, 0.5f, 1);
        }
        Assert.True(Takes(plain));
        Assert.True(Takes(back));
        asked.Open();
        Assert.False(Takes(back));
        asked.Close();
        Assert.True(Takes(back));
        EnbGadget.Destroy(back);
        EnbGadget.Destroy(plain);
        Assert.Equal(count, asked.Count3C);
        Close(asked);
        model.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheyLeaveNothingBehindAndAFrameMakesNoGarbage() => WithPartner((rig, world, view, windows) =>
    {
        Stock(world);
        void Round(int i)
        {
            var vendor = Vendor(world, view);
            Act(vendor, 6 + i % 4);
            if (i % 3 == 0) Act(vendor, 0x10);
            Choose(vendor, 0);
            Frame(rig, view);
            Act(vendor, 6 + 1);
            Choose(vendor, 0);
            Frame(rig, view);
            Act(vendor, 0xD);
            Close(vendor);
            var trade = Trade(world, view);
            if (i % 2 == 0)
            {
                Act(trade, 4);
                Type(trade.AmountB4!, "5");
                trade.AmountB4!.OnAction(3);
            }
            Frame(rig, view);
            Close(trade);
            world.Actions.Clear();
            windows.Calls.Clear();
            s_sounds.Clear();
        }
        for (int i = 0; i < 24; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 48; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));

        world.Ship!.NormalizeAuxData();
        world.Partner!.NormalizeAuxData();
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        world.Names[9] = "Loric";
        var shop = Vendor(world, view);
        Act(shop, 6 + 3);
        for (int i = 0; i < 8; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        long made = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 8; i++) Act(shop, 6 + (i & 3));
        made = (GC.GetAllocatedBytesForCurrentThread() - made) / 8;
        Assert.True(made < 40_000, "a kind chosen makes " + made); // the texts of five wares are made anew, as in retail
        Close(shop);
        var open = Trade(world, view);
        for (int i = 0; i < 8; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        Close(open);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsAskedAndSaidIsWhole() => WithPartner((rig, world, view, windows) =>
    {
        var window = Trade(world, view);
        var tooltips = Enumerable.Range(1, 3).Select(i => Tooltip(window.GetButton(i)!)).ToArray();
        Assert.All(tooltips, text => Assert.DoesNotContain("not found", text));
        Assert.Equal(3, tooltips.Distinct().Count());
        // The title is another text, and no new beginning for its effects.
        var title = EnbAttachedTexts.Instance!.Get("TITLE01\0"u8, window.AmountB4!.Mesh84.Model1C);
        title.Field440 = 7;
        window.AmountB4.SetTitle("How much is it\0"u8);
        Assert.Equal(("How much is it", 7), (Rig.TextOf(title).TrimEnd(), title.Field440));
        window.Close();
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AVendorWhoHasNothingMore() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        var window = Vendor(world, view);
        // What cannot be done now is used up all the same.
        Frame(rig, view);
        s_sounds.Clear();
        for (int id = 0xC; id <= 0xF; id++) Assert.True(Act(window, id), $"{id}");
        Assert.Empty(s_sounds);
        // A bar is known by the number of its place.
        for (int i = 0; i < 5; i++) Assert.Equal(0x14 + i, IdOf(window.Gadgets64, window.GetBar(i)!));
        // Everything goes: the kind that was shown stays as it is, without wares.
        Act(window, 6 + 2);
        Assert.Equal(2, window.Kind13C);
        for (int i = 0; i < 128; i++) EnbItemsTestWorld.Set(&Ware(world, i)->ItemTemplateID, -2);
        Frame(rig, view);
        Assert.Equal((0, 2), (window.KindCount138, window.Kind13C));
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ForThreeFramesTheWaresAreLookedAtAnew() => With((rig, world, view, windows, question) =>
    {
        foreach (int frames in new[] { 1, 2, 3, 4 })
        {
            Stock(world);
            var window = Vendor(world, view);
            Known(world);
            for (int i = 0; i < frames; i++)
            {
                Frame(rig, view);
                Known(world);
            }
            Assert.Equal([6], window.Order.ToArray());
            Ware(world, 6)->ItemTemplateID.Value = -2; // which nothing has told
            Frame(rig, view);
            // Without devices the first kind is the ammunition.
            Assert.Equal((frames, frames < 3 ? "2 7" : "6"), (frames, string.Join(' ', window.Order.ToArray())));
            Close(window);
        }
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void APileOfNothing() => With((rig, world, view, windows, question) =>
    {
        Stock(world);
        var window = Vendor(world, view);
        Act(window, 6 + 1);
        for (int i = 0; i < 5; i++) Frame(rig, view);
        Choose(window, 1);
        Frame(rig, view);
        Assert.Equal("xx--", On(window, 6, 4));
        // Sold to somebody else since that frame.
        EnbItemsTestWorld.Set(&Ware(world, 7)->ItemTemplateID, -2);
        Act(window, 0xD);
        Assert.Equal("Confirm purchase of 0  for 0 credits?", question.Text);
        Close(window);
        rig.Said.Clear();
    });

    private static int IdOf(EnbWindowGadgets gadgets, EnbGadget gadget)
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        object list = typeof(EnbWindowGadgets).GetField("_list", any)!.GetValue(gadgets)!;
        object? Part(object of, string name) => of.GetType().GetProperty(name, any) is { } property ? property.GetValue(of) : of.GetType().GetField(name, any)!.GetValue(of);
        for (object? node = Part(list, "Head"); node is not null; node = Part(node, "Next0"))
        {
            object entry = node.GetType().GetFields(any).Select(f => f.GetValue(node)).Concat(node.GetType().GetProperties(any).Select(p => p.GetValue(node))).First(v => v?.GetType().Name == "Entry")!;
            if (ReferenceEquals(Part(entry, "Gadget"), gadget)) return (int)Part(entry, "Id")!;
        }
        return -1;
    }
}
