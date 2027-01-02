using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The window of items (ui_inv.cpp), on parts of the installed model of the hold.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInventoryWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbInventoryWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name) + " " + kind);
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private sealed class Window(EnbItemsTestWorld world, EnbRenderObjClass model, EnbInventoryWindowKind kind, int count = 12, string format = "TSI04A.C%02d") : EnbPartsInventoryWindow(world, model, count, format, kind)
    {
        public bool Tell(EnbSlotGadget gadget, ref EnbInputEvent e, uint events) => HandleSlotEvent(gadget, ref e, events);
        public string Section => Encoding.ASCII.GetString(ShortcutSectionA8);
        public void Choose(int slot) => SelectedB4 = slot;
        public string NameOf(int place) => Encoding.Latin1.GetString(EnbGadget.TextOf(GetGadget(place)!.Name24));
    }

    /// <summary>A gadget that the mouse is on.</summary>
    private sealed class Spot(int slot18, int slot1C) : EnbGadget(0)
    {
        public override int Slot18() => slot18;
        public override int Slot1C() => slot1C;
    }

    private const uint Left = 1, LeftUp = 4, Right = 0x10, RightUp = 0x40, Bar = 0x1000;

    private static EnbInputEvent Down(ushort flags = 0) => new() { Key = 1, Flags = flags };
    private static EnbInputEvent Up => new() { Key = 1, Flags = 0x1000 };

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private sealed class Question : IEnbQuestion
    {
        public bool Open7C { get; set; }
        public int Answer;
        private string _name = "";
        public ReadOnlySpan<byte> Name18C => Encoding.ASCII.GetBytes(_name);
        public void Ask(ReadOnlySpan<byte> name) => (Open7C, _name) = (true, Encoding.ASCII.GetString(name));
        public int TakeAnswer(ReadOnlySpan<byte> name) => Answer;
        public void Close() => Open7C = false;
    }

    private static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View, EnbRenderObjClass> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 30);
        world.Gadgets1278 = new EnbGadgetListManager();
        world.Question34 = new Question();
        var model = rig.Assets.CreateRenderObj("TSI04A")!;
        rig.Said.Clear();
        body(rig, world, view, model);
        model.ReleaseRef();
        world.Gadgets1278.Destroy();
    });

    private static Window Open(EnbItemsTestWorld world, EnbUiView view, EnbRenderObjClass model, EnbInventoryWindowKind kind)
    {
        var window = new Window(world, model, kind);
        window.Load();
        window.SetView(view, true);
        return window;
    }

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    /// <summary>The mouse is on that gadget, or on none.</summary>
    internal static void PutUnderMouse(EnbItemsTestWorld world, EnbGadget? gadget)
    {
        var list = world.Gadgets1278!.UnderMouse3C;
        list.Erase(0, list.Count);
        if (gadget is null) return;
        gadget.Flags2C = gadget.Flags2C & ~0x10u | 0x24u;
        list.PushBack(gadget);
    }

    /// <summary>The item was pressed, and the mouse went away with it.</summary>
    private static void Drag(EnbItemsTestWorld world, Window window, int place, ushort flags = 0, bool right = false)
    {
        var e = Down(flags);
        Assert.False(window.Tell(window.GetGadget(place)!, ref e, right ? Right : Left));
        Assert.Equal(EnbMouseDrag.Pressed, window.DragA0!.State10);
        window.DragA0.Step(0.9f, 0.9f);
        Assert.Equal(EnbMouseDrag.Moves, window.DragA0.State10);
    }

    private static void LetGo(Window window, int place, bool right = false)
    {
        var e = Up;
        Assert.False(window.Tell(window.GetGadget(place)!, ref e, right ? RightUp : LeftUp));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachKindHasItsInventoryAndWhatAPressDoes() => With((rig, world, view, model) =>
    {
        List<string> log = [];
        world.MakeShortcuts = section => new EnbSlotWindowTests.Shortcuts(section, log);
        const byte hides = 8;
        (string Section, int Inventory, int Flags, uint Shortcuts)[] kinds =
        [
            ("SHIP_CARGO", 1, 4 | hides, 0x1000), ("SHIP_EQUIP", 2, 4 | hides, uint.MaxValue), ("HULK_CARGO", 6, 2 | hides, 0), ("HULK_EQUIP", 5, 2 | hides, 0), ("HARVEST_CARGO", 0x12, 2 | hides, 0),
            ("COMMOD_EXCHANGE_CARGO", 1, 5 | hides, 0), ("COMMOD_EXCHANGE_VENDOR", 4, 5 | hides, 0), ("VENDOR_TRADE", 4, 5 | hides, 0), ("SHIP_EQUIP_CARGO", 1, 5 | hides, 0), ("SHIP_EQUIP_EQUIP", 2, 5 | hides, 0),
            ("PDA_CARGO", 1, 4, 0x1000), ("PDA_EQUIP", 2, 4 | hides, uint.MaxValue), ("MANUFACTURE_DISPLAY", 0xD, hides, 0), ("MANUFACTURE_SLOT", 0xC, 4 | hides, 0), ("MANUFACTURING_OVERRIDE", 0xE, 4 | hides, 0),
            ("PLAYER_TRADE_DISPLAY", 0x10, 4 | hides, 0), ("TARGET_TRADE_DISPLAY", 0x11, hides, 0), ("PLAYER_VAULT", 3, 4 | hides, 0), ("REWARD_SLOT", 0x13, hides, 0),
        ];
        for (int i = 0; i < kinds.Length; i++)
        {
            var window = new Window(world, model, (EnbInventoryWindowKind)i, 1);
            Assert.Equal((0, "", 0), (window.InventoryC0, window.Section, window.GadgetCount));
            window.Load();
            Assert.Equal((kinds[i].Section, kinds[i].Inventory, kinds[i].Flags, kinds[i].Shortcuts, -1, 1), (window.Section, window.InventoryC0, window.FlagsB8, window.ShortcutTypesC8, window.SortB0, window.GadgetCount));
            Assert.Equal((i, kinds[i].Inventory), ((int)window.ItemsKind90, (int)window.Items.Kind50));
            Assert.Equal(kinds[i].Shortcuts != 0 ? kinds[i].Section : null, ((EnbSlotWindowTests.Shortcuts?)window.Shortcuts84)?.Section);
            Assert.Equal(kinds[i].Section + "_-1_0", window.NameOf(0));
            window.Release();
        }
        rig.Said.Clear(); // the kinds without a layer of their own

        // No such kind: said, and by its list too.
        var none = new Window(world, model, (EnbInventoryWindowKind)19, 0);
        none.Load();
        Assert.Equal($"{0x132}", rig.Said[0]);
        none.Release();
        rig.Said.Clear();
        // A part that is not there is left out; one that was never loaded keeps none; not loaded, no view for its items.
        var some = new Window(world, model, EnbInventoryWindowKind.PdaCargo, 14);
        Assert.Equal([$"{0x6C}", $"{0x6C}"], rig.Said);
        rig.Said.Clear();
        int refs;
        some.SetView(null, false);
        Assert.Equal([$"{0x17F}"], rig.Said);
        some.Release();
        rig.Said.Clear();
        some = new Window(world, model, EnbInventoryWindowKind.PdaCargo);
        some.Load();
        Assert.Equal(12, some.GadgetCount);
        some.Release();
        // The layout file is let go with each of them, and no part is kept.
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_inv.ini"));
        var first = model.GetSubObjectByName("TSI04A.C00")!;
        refs = first.RefCount;
        new Window(world, model, EnbInventoryWindowKind.PdaCargo).Release();
        some = new Window(world, model, EnbInventoryWindowKind.PdaCargo);
        some.Load();
        some.Release();
        Assert.Equal(refs, first.RefCount);
        first.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void APressTakesAnItem() => With((rig, world, view, model) =>
    {
        var window = Open(world, view, model, EnbInventoryWindowKind.ShipEquipCargo);
        Assert.Equal("SHIP_EQUIP_CARGO_4_0", window.NameOf(4));
        // The icon stands on the slots of this window alone.
        var fresh = rig.Assets.CreateRenderObj("TSI04A")!;
        var part = fresh.GetSubObjectByName("TSI04A.C00")!;
        Assert.NotSame(EnbRenderObjFunctions.GetTexture(part, 0), EnbRenderObjFunctions.GetTexture(window.GetGadget(0)!.Object30, 0));
        part.ReleaseRef();
        fresh.ReleaseRef();
        var drag = window.DragA0!;
        foreach (var (flags, right, count) in new (ushort, bool, int)[] { (0, false, 2), (0x100, false, 3), (0x200, true, 1), (0x300, false, 1) })
        {
            var e = Down(flags);
            Assert.False(window.Tell(window.GetGadget(4)!, ref e, right ? Right : Left));
            Assert.Equal((4, EnbMouseDrag.Pressed, 4, count, right), (window.SelectedB4, drag.State10, drag.GetSlot(), drag.Count1C, drag.Flag20));
            Assert.NotNull(window.SelectedA4!.PeekScene());
            Assert.Equal(["TextClick03.wav 2"], s_sounds);
            // Meanwhile no other one.
            Assert.False(window.Tell(window.GetGadget(0)!, ref e, Left));
            Assert.Equal((4, 4), (window.SelectedB4, drag.GetSlot()));
            drag.Cancel();
            s_sounds.Clear();
        }
        // An empty slot, and one that cannot be used.
        var down = Down();
        window.Tell(window.GetGadget(5)!, ref down, Left);
        EnbItemsTestWorld.Set(&world.Cargo(6)->ItemTemplateID, -2);
        window.Tell(window.GetGadget(6)!, ref down, Left);
        Assert.Equal((4, EnbMouseDrag.Inactive, 0), (window.SelectedB4, drag.State10, s_sounds.Count));
        // Another window asks whether its item shall be thrown away: nothing here meanwhile.
        world.Question34!.Ask("UI_TRANSACTION_DUMP_ITEM"u8);
        window.Tell(window.GetGadget(1)!, ref down, Left);
        Assert.Equal((4, EnbMouseDrag.Inactive), (window.SelectedB4, drag.State10));
        world.Question34.Close();
        // A slot that can be used from now on: its step sees it.
        world.Known();
        Assert.Equal(29, window.Items.GetKey(29));
        EnbItemsTestWorld.Set(&world.Cargo(35)->ItemTemplateID, 70);
        window.Step();
        Assert.Equal(35, window.Items.GetKey(29)); // the slot 6 is no longer one
        // While something is on its way: nothing.
        world.IsStationShown = true;
        window.TransactionC4!.Start(1, 0, 5, false, 3, -1);
        window.Tell(window.GetGadget(1)!, ref down, Left);
        Assert.Equal((4, EnbMouseDrag.Inactive), (window.SelectedB4, drag.State10));
        Close(window);

        // A window that does not choose takes an empty slot as well; one that does nothing takes none.
        window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        window.Tell(window.GetGadget(5)!, ref down, Left);
        Assert.Equal((-1, EnbMouseDrag.Pressed, 0), (window.SelectedB4, window.DragA0!.State10, s_sounds.Count));
        Close(window);
        window = Open(world, view, model, EnbInventoryWindowKind.ManufactureDisplay);
        window.Tell(window.GetGadget(0)!, ref down, Left);
        Assert.Equal(EnbMouseDrag.Inactive, window.DragA0!.State10);
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAWayItIsExaminedUsedBoughtOrSold() => With((rig, world, view, model) =>
    {
        var window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        var drag = window.DragA0!;
        var info = window.Info9C!;
        // The right button: examined, and what was pressed is let go; with Ctrl or Shift not, and not when it moved.
        void Click(int place, ushort flags, bool right)
        {
            var down = Down(flags);
            window.Tell(window.GetGadget(place)!, ref down, right ? Right : Left);
            var up = Up;
            Assert.Equal(right && flags == 0, window.Tell(window.GetGadget(place)!, ref up, right ? RightUp : LeftUp));
            Assert.Equal(EnbMouseDrag.Inactive, drag.State10);
        }
        Click(4, 0, true);
        Assert.Equal((true, 4, EnbMouseDrag.Inactive), (info.Open7C, info.SlotAC, drag.State10));
        info.SetView(null, false);
        Click(4, 0, false);
        Click(4, 0x100, true);
        Click(4, 0x200, true);
        Assert.False(info.Open7C);
        Assert.Empty(world.SentMoves);
        Assert.Empty(world.Chat);

        // In a station: with Ctrl one and with Shift all, by the right button, into the vault and back.
        world.IsStationShown = true;
        Click(4, 0x200, true);
        Click(4, 0x100, true);
        Click(0, 0x100, true); // there is one of it
        Assert.Equal([(1, 4, 3, -1, 1), (1, 4, 3, -1, 5), (1, 0, 3, -1, 1)], world.SentMoves);
        Assert.Equal(["0 Transferring Coolant to vault.", "0 Transferring stack of 5 Coolant to vault.", "0 Transferring Coolant to vault."], world.Chat);
        Click(4, 0, true); // no key: examined
        info.SetView(null, false);
        world.SentMoves.Clear();
        world.Chat.Clear();
        // None there: nothing.
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 0);
        Click(4, 0x100, true);
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 5);
        Click(5, 0x100, false);

        // The left button: sold, when what the vendor has is open.
        Click(4, 0x200, false);
        Assert.Empty(world.SentMoves);
        world.IsVendorOpen1298 = true;
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 0);
        rig.Said.Clear();
        Click(4, 0x100, false);
        Assert.Equal((0, 0), (world.Chat.Count, rig.Said.Count));
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 5);
        Click(4, 0x200, false);
        Click(4, 0x100, false);
        Click(4, 0, false);
        Assert.Equal([(1, 4, 4, 0, 1), (1, 4, 4, 0, 5)], world.SentMoves);
        Assert.Equal(["0 Selling Coolant.", "0 Selling stack of 5 Coolant."], world.Chat);
        world.SentMoves.Clear();
        world.Chat.Clear();
        Close(window);

        // Out of the vault into the hold.
        var vault = &((EnbNext.Net7.Retail.EnbLocalPlayerAuxData*)world.Tree)->SecureInventory;
        var kept = (EnbNext.Net7.Retail.EnbItemAuxData*)vault->Begin[0];
        EnbItemsTestWorld.Set(&kept->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&kept->StackCount, 9);
        window = Open(world, view, model, EnbInventoryWindowKind.PlayerVault);
        drag = window.DragA0!;
        Click(0, 0x100, true);
        Assert.Equal((3, 0, 1, -1, 9), world.SentMoves.Single());
        Assert.Equal("0 Transferring stack of 9 Coolant to cargo.", world.Chat.Single());
        Click(0, 0x100, false); // the vault sells nothing
        Assert.Single(world.SentMoves);
        world.SentMoves.Clear();
        world.Chat.Clear();
        Close(window);

        // The equipment is neither sold nor put away.
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.StackCount, 3);
        window = Open(world, view, model, EnbInventoryWindowKind.PdaEquip);
        drag = window.DragA0!;
        Click(0, 0x200, true);
        Click(0, 0x200, false);
        Assert.Empty(world.SentMoves);
        Close(window);
        Assert.Empty(world.Chat);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWareIsBoughtByAClickWithAKey() => With((rig, world, view, model) =>
    {
        var wares = &((EnbNext.Net7.Retail.EnbLocalPlayerAuxData*)world.Tree)->VendorInventory;
        for (int i = 0; i < 4; i++) EnbItemsTestWorld.Set(&((EnbNext.Net7.Retail.EnbItemAuxData*)wares->Begin[i])->ItemTemplateID, i == 2 ? -1 : 70);
        EnbItemsTestWorld.Set(&((EnbNext.Net7.Retail.EnbItemAuxData*)wares->Begin[3])->StackCount, 5);
        var window = Open(world, view, model, EnbInventoryWindowKind.VendorTrade);
        Assert.IsType<EnbInventoryTradeRender>(window.GetGadget(0)!.Render64);
        rig.Said.Clear();
        void Click(int place, ushort flags)
        {
            EnbInputEvent down = Down(flags), up = Up;
            window.Tell(window.GetGadget(place)!, ref down, Left);
            window.Tell(window.GetGadget(place)!, ref up, LeftUp);
        }
        Click(3, 0x200);
        Assert.Equal((4, 3, 1, -1, 1), world.SentMoves.Single());
        Click(1, 0x100);
        Assert.Equal((4, 1, 1, -1, 25), world.SentMoves[1]);
        Click(0, 0);
        Click(2, 0x100);
        Assert.Equal(2, world.SentMoves.Count);
        Assert.Equal(["0 Buying Coolant.", "0 Buying stack of Coolant."], world.Chat);
        // It is not thrown away.
        var spot = new Spot(0, 1);
        PutUnderMouse(world, spot);
        Drag(world, window, 3, 0x100);
        LetGo(window, 3);
        Assert.Equal((2, EnbMouseDrag.Inactive, false), (world.SentMoves.Count, window.DragA0!.State10, ((Question)world.Question34!).Open7C));
        PutUnderMouse(world, null);
        EnbGadget.Destroy(spot);
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShortcutUsesItsItem() => With((rig, world, view, model) =>
    {
        var window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        var render = EnbSlotRenders.Make(EnbSlotRenders.InShortcutBar, window, null)!;
        var shortcut = new EnbShortcutSlotGadget(window, render, new EnbRenderLayer());
        shortcut.SetSlot(3);
        int slot = shortcut.GetSlot(); // the last one of its kind, for it stands for all of them
        Assert.Equal(70, world.Cargo(slot)->ItemTemplateID.Value);
        rig.Said.Clear();
        // By its key: when that is let go.
        EnbInputEvent down = Down(), up = Up;
        Assert.True(window.Tell(shortcut, ref down, Bar));
        Assert.Empty(world.Uses);
        Assert.True(window.Tell(shortcut, ref up, Bar));
        Assert.Equal([(1, slot)], world.Uses);
        Assert.False(window.Tell(window.GetGadget(0)!, ref up, Bar));
        Assert.Equal([$"{0x1E6}"], rig.Said);
        rig.Said.Clear();
        // By the mouse, and not by one who cannot.
        window.Tell(shortcut, ref down, Left);
        window.Tell(shortcut, ref up, LeftUp);
        Assert.Equal(((1, slot), 2, EnbMouseDrag.Inactive), (world.Uses[1], world.Uses.Count, window.DragA0!.State10));
        world.Incapacitated = true;
        window.Tell(shortcut, ref down, Left);
        window.Tell(shortcut, ref up, LeftUp);
        Assert.Equal((2, "17 Cannot perform action while incapacitated."), (world.Uses.Count, world.Chat.Single()));
        // Dragged out of the bar it goes nowhere.
        var spot = new Spot(0, 1);
        PutUnderMouse(world, spot);
        window.Tell(shortcut, ref down, Left);
        window.DragA0.Step(0.9f, 0.9f);
        window.Tell(shortcut, ref up, LeftUp);
        Assert.Equal((0, EnbMouseDrag.Inactive), (world.SentMoves.Count, window.DragA0.State10));
        PutUnderMouse(world, null);
        EnbGadget.Destroy(spot);
        EnbGadget.Destroy(shortcut);
        render.ReleaseRef();
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesWhereItIsLetGo() => With((rig, world, view, model) =>
    {
        List<string> log = [];
        world.MakeShortcuts = section => new EnbSlotWindowTests.Shortcuts(section, log);
        var window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        var vaultModel = rig.Assets.CreateRenderObj("TSI04A")!;
        var vault = Open(world, view, vaultModel, EnbInventoryWindowKind.PlayerVault);
        rig.Said.Clear();
        var question = (Question)world.Question34!;

        // Over nothing at all, and over a gadget that is no place for it: back into its slot.
        Drag(world, window, 4);
        LetGo(window, 4);
        Assert.Equal((EnbMouseDrag.Inactive, 0), (window.DragA0!.State10, world.SentMoves.Count));
        var spot = new Spot(0, 0);
        PutUnderMouse(world, spot);
        Drag(world, window, 4);
        LetGo(window, 4);
        Assert.Equal((EnbMouseDrag.Inactive, 0), (window.DragA0.State10, world.SentMoves.Count));
        EnbGadget.Destroy(spot);

        world.IsStationShown = true;
        // Another slot of the window, of another window: with Shift or by the right button all, with Ctrl one.
        window.Choose(4);
        PutUnderMouse(world, window.GetGadget(2)!);
        Drag(world, window, 4, 0x100);
        LetGo(window, 4);
        Assert.Equal((-1, EnbMouseDrag.Inactive), (window.SelectedB4, window.DragA0.State10));
        PutUnderMouse(world, vault.GetGadget(7)!);
        Drag(world, window, 4, 0, true);
        LetGo(window, 4, true);
        Drag(world, window, 4, 0x200);
        LetGo(window, 4);
        Assert.Equal([(1, 4, 1, 2, 5), (1, 4, 3, vault.GetGadget(7)!.GetSlot(), 5), (1, 4, 3, vault.GetGadget(7)!.GetSlot(), 1)], world.SentMoves);
        world.SentMoves.Clear();
        // No key: the player is asked how many; the item stays with the mouse until he says it.
        Drag(world, window, 4);
        LetGo(window, 4);
        Assert.Equal((1, EnbMouseDrag.Dropped, 0), (window.TransactionC4!.State00, window.DragA0.State10, world.SentMoves.Count));
        window.Step();
        Assert.Equal(EnbMouseDrag.Dropped, window.DragA0.State10);
        // The button let go once more while the player is asked changes nothing.
        LetGo(window, 4);
        Assert.Equal((1, EnbMouseDrag.Dropped), (window.TransactionC4.State00, window.DragA0.State10));
        (window.TransactionC4.Quantity08!.Count48, window.TransactionC4.Quantity08.Done40) = (3, true);
        window.Step();
        Assert.Equal((0, EnbMouseDrag.Inactive, 3), (window.TransactionC4.State00, window.DragA0.State10, world.SentMoves.Single().Count));
        world.SentMoves.Clear();
        // The button let go on another window than the one the item is from: that one has nothing to let go.
        rig.Said.Clear();
        Drag(world, window, 4);
        LetGo(vault, 0);
        Assert.Equal(EnbMouseDrag.Moves, window.DragA0.State10);
        Assert.Empty(rig.Said);
        window.DragA0.Cancel();
        // A slot that does not hear of it, and an empty one.
        vault.GetGadget(7)!.Tells68 = false;
        Drag(world, window, 4, 0x100);
        LetGo(window, 4);
        vault.GetGadget(7)!.Tells68 = true;
        Drag(world, window, 5, 0x100);
        LetGo(window, 5);
        Assert.Equal((0, EnbMouseDrag.Inactive), (world.SentMoves.Count, window.DragA0.State10));

        // Out of the windows: thrown away, after a question. How many there are is all that is asked, not whether there is an item.
        EnbItemsTestWorld.Set(&world.Cargo(5)->StackCount, 0);
        // One is one, by the right button all.
        foreach (var (a, b) in new[] { (1, 0), (0, 1) })
        {
            spot = new Spot(a, b);
            PutUnderMouse(world, spot);
            question.Answer = 0;
            Drag(world, window, 4, 0, true);
            LetGo(window, 4, true);
            Assert.Equal((true, EnbMouseDrag.Dropped), (question.Open7C, window.DragA0.State10));
            question.Answer = 2;
            window.Step();
            Assert.Equal((1, 4, 0xB, -1, 5), world.SentMoves.Single());
            Assert.Equal(EnbMouseDrag.Inactive, window.DragA0.State10);
            world.SentMoves.Clear();
            Drag(world, window, 4, 0x200);
            LetGo(window, 4);
            window.Step();
            Assert.Equal((1, 4, 0xB, -1, 1), world.SentMoves.Single());
            world.SentMoves.Clear();
            rig.Said.Clear();
            Drag(world, window, 5, 0x100); // none there
            LetGo(window, 5);
            window.Step();
            Assert.Empty(world.SentMoves);
            Assert.Empty(rig.Said);
            PutUnderMouse(world, null);
            EnbGadget.Destroy(spot);
        }

        // Closing the window takes back what is asked.
        spot = new Spot(0, 1);
        PutUnderMouse(world, spot);
        question.Answer = 0;
        Drag(world, window, 4, 0x100);
        LetGo(window, 4);
        Assert.True(question.Open7C);
        window.Close();
        Assert.Equal((false, 0, EnbMouseDrag.Inactive), (question.Open7C, window.TransactionC4.State00, window.DragA0.State10));
        window.Open();
        // Out of a weapon come its rounds, and without rounds the weapon.
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.StackCount, 1);
        EnbItemsTestWorld.Set(&world.Ammo(0)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Ammo(0)->StackCount, 12);
        var equipment = Open(world, view, model, EnbInventoryWindowKind.PdaEquip);
        PutUnderMouse(world, window.GetGadget(2)!);
        Drag(world, equipment, 0, 0x100);
        LetGo(equipment, 0);
        EnbItemsTestWorld.Set(&world.Ammo(0)->StackCount, 0);
        Drag(world, equipment, 0, 0x100);
        LetGo(equipment, 0);
        Assert.Equal([(2, 0, 1, 2, 12), (2, 0, 1, 2, 1)], world.SentMoves);
        world.SentMoves.Clear();
        Close(equipment);
        PutUnderMouse(world, spot);
        // What the player gives in a trade comes back into the hold.
        var trade = Open(world, view, model, EnbInventoryWindowKind.PlayerTrade);
        var given = (EnbNext.Net7.Retail.EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(world.Ship!)->PlayerTrade.Begin[0];
        EnbItemsTestWorld.Set(&given->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&given->StackCount, 2);
        trade.Step();
        Drag(world, trade, 0, 0x100);
        LetGo(trade, 0);
        Assert.Equal((0x10, 0, 1, -1, 2), world.SentMoves.Single());
        world.SentMoves.Clear();
        PutUnderMouse(world, null);
        EnbGadget.Destroy(spot);
        Close(trade);

        // Over the bar: a shortcut, for a window that has them.
        var layer = new EnbRenderLayer();
        var place = new EnbShortcutGadget(null!, null, in layer, 0, 0);
        PutUnderMouse(world, place);
        log.Clear();
        Drag(world, window, 4);
        LetGo(window, 4);
        Drag(world, vault, 0);
        LetGo(vault, 0);
        Assert.Equal(["save 4"], log);
        PutUnderMouse(world, null);
        EnbGadget.Destroy(place);
        Close(vault);
        Close(window);
        vaultModel.ReleaseRef();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHulkIsEmptiedByAClick() => With((rig, world, view, model) =>
    {
        world.Target = world.NewShip();
        var window = Open(world, view, model, EnbInventoryWindowKind.HulkCargo);
        rig.Said.Clear();
        EnbInputEvent down = Down(), up = Up;
        var gadget = window.GetGadget(0)!;
        gadget.SetSlot(2);
        Assert.True(window.Tell(gadget, ref down, Left));
        Assert.Empty(world.SentMoves);
        Assert.True(window.Tell(gadget, ref up, LeftUp));
        Assert.Equal([(6, 2, 0, -1, -1)], world.SentMoves);
        gadget.SetSlot(-1);
        Assert.True(window.Tell(gadget, ref up, LeftUp));
        Assert.Single(world.SentMoves);
        Assert.Empty(rig.Said);
        gadget.SetSlot(2);
        window.TransactionC4!.Start(6, 0, 5, false, 1, -1);
        Assert.True(window.Tell(gadget, ref up, LeftUp));
        Assert.Equal((1, "17 Unable to tractor.  Dialog open.", "On_Fail 2"), (world.SentMoves.Count, world.Chat.Single(), s_sounds.Single()));
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheWindowsOfAVendorAsk() => With((rig, world, view, model) =>
    {
        // A pile of 25 is what the kind says; the player has less of it.
        var window = Open(world, view, model, EnbInventoryWindowKind.ShipEquipCargo);
        Assert.False(window.Sell(true) || window.Buy(true));
        Assert.Equal([$"{0x25B}", $"{0x23A}", $"{0x23D}"], rig.Said);
        rig.Said.Clear();
        window.Choose(4);
        Assert.True(window.Sell(true) && window.Sell(false));
        Assert.Equal([(1, 4, 4, -1, 5), (1, 4, 4, -1, 1)], world.SentMoves);
        world.SentMoves.Clear();
        int pile = 7;
        EnbHeapString name = default;
        fixed (byte* old = "of before\0"u8) name.Construct(old);
        window.Choose(-1);
        window.GetChosenWare(ref pile, ref name);
        Assert.Equal((7, "of before", $"{0x21F} {0x222}"), (pile, name.ToString(), string.Join(' ', rig.Said)));
        rig.Said.Clear();
        window.Choose(5);
        window.GetChosenWare(ref pile, ref name);
        Assert.Equal((7, "of before"), (pile, name.ToString()));
        window.Choose(4);
        window.GetChosenWare(ref pile, ref name);
        Assert.Equal((25, "Coolant"), (pile, name.ToString()));
        name.Destruct();
        // The hold is no vendor's, which each of them says; one that is not there is bought once.
        Assert.True(window.Buy(true) && window.Buy(false));
        window.Choose(5);
        Assert.True(window.Buy(true));
        Assert.Equal([(1, 4, 1, -1, 25), (1, 4, 1, -1, 1), (1, 5, 1, -1, 1)], world.SentMoves);
        world.SentMoves.Clear();
        rig.Said.Clear();

        // How many there are of a kind, the rounds with them.
        window.Count(70, out int items, out int slots);
        Assert.Equal((Enumerable.Range(1, 30).Where(i => i % 3 != 0).Sum(), 20), (items, slots));
        window.Count(99, out items, out slots);
        Assert.Equal((0, 0), (items, slots));

        // What can lie in the bar.
        Assert.False(window.CanHaveShortcut9C(4, false)); // this window has none
        Close(window);
        window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        void Kind(uint id, int type, int usage)
        {
            world.AddItem(id, type, world.Icon1, "Kind " + id, 1);
            world.FindItem(id)!.EffectUsage54 = usage;
        }
        (int Type, int Usage, bool Any, bool Player)[] cases = [(12, 0, true, false), (12, 1, true, true), (12, 4, true, true), (12, 2, true, false), (14, 0, false, false), (0, 5, false, false), (-1, 0, true, false), (-1, 1, true, true)];
        for (uint i = 0; i < cases.Length; i++)
        {
            Kind(100 + i, cases[i].Type, cases[i].Usage);
            EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, (int)(100 + i));
            Assert.Equal((i, cases[i].Any, cases[i].Player), (i, window.CanHaveShortcut9C(0, false), window.CanHaveShortcut9C(0, true)));
        }
        Assert.False(window.CanHaveShortcut9C(5, false));
        Close(window);
        window = Open(world, view, model, EnbInventoryWindowKind.PdaEquip);
        for (int type = 0; type < 20; type++)
        {
            Kind((uint)(200 + type), type, 0);
            EnbItemsTestWorld.Set(&world.Equipped(0)->Item.ItemTemplateID, 200 + type);
            Assert.Equal((type, true, type is 1 or 5 or 14 or 15 or 16), (type, window.CanHaveShortcut9C(0, false), window.CanHaveShortcut9C(0, true)));
        }
        // The rounds of a weapon.
        EnbItemsTestWorld.Set(&world.Ammo(0)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Ammo(0)->StackCount, 12);
        EnbItemsTestWorld.Set(&world.Equipped(1)->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Equipped(1)->Item.StackCount, 1);
        window.Count(70, out items, out slots);
        Assert.Equal((13, 2), (items, slots));
        Close(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsLeaveNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, view, model) =>
    {
        var spot = new Spot(0, 1);
        PutUnderMouse(world, spot);
        void Round(int i)
        {
            var window = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
            Drag(world, window, 4, 0x100);
            if (i % 2 == 0) LetGo(window, 4);
            Close(window);
        }
        for (int i = 0; i < 6; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 100; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));

        var open = Open(world, view, model, EnbInventoryWindowKind.PdaCargo);
        world.Known();
        void Frame()
        {
            var sort = new EnbLocalInterfaceSort(open);
            open.Step();
            sort.Close();
        }
        Frame();
        EnbAllocations.None(300, Frame);
        // A press and a release on an item, sounds and all.
        EnbInputEvent down = Down(), up = Up;
        void Click()
        {
            open.Tell(open.GetGadget(4)!, ref down, Left);
            open.Tell(open.GetGadget(4)!, ref up, LeftUp);
        }
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        Click();
        EnbAllocations.None(50, Click);
        PutUnderMouse(world, null);
        EnbGadget.Destroy(spot);
        Close(open);
        Assert.Empty(rig.Said);
    });
}
