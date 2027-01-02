using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window with items in its slots: the hold, the equipment, the vault, what a vendor has, a trade (0xD0 bytes, vtable 00AF252C, constructor 0059F3D0; ui_inv.cpp). Its <see cref="KindBC"/> says whose items they are and what can be
/// done with them. A press takes an item, letting it go says where to: a slot of this or another window, the shortcut bar, or nowhere, which throws it away; without a way in between it is bought, sold or brought to the vault. The items go
/// by an <see cref="EnbInventoryTransaction"/>; the server moves them. Managed with the other windows. Type: base +0xBC, +0xD0.</summary>
public abstract unsafe class EnbInventoryWindow : EnbSlotWindow
{
    /// <summary>00B803B0: ui_inv.cpp.</summary>
    private const uint File = 0x00B803B0;
    private const uint NoSlot = 0x00B805F8, NotVendor = 0x00B8061C;

    /// <summary>The numbers of the inventories the server knows (+0xC0) that are looked at here: nothing, the hold, the vault, a vendor, away with it, what the player gives in a trade.</summary>
    private const int Nothing = 0, Hold = 1, Vault = 3, Vendor = 4, Away = 0xB, Trade = 0x10;

    /// <summary>What an item was pressed with (+0x1C of the drag): with Ctrl one of them, without a key as many as the player says, with Shift all.</summary>
    private const int One = 1, Some = 2, All = 3;

    /// <summary>A press: Shift and Ctrl (the event's flags), let go.</summary>
    private const ushort Shift = 0x100, Control = 0x200, Released = 0x1000;

    /// <summary>The types of items (a bit each) that can lie in the shortcut bar whatever they do: 1, 5, 14, 15 and 16.</summary>
    private const uint AlwaysUsable = 0x1C022;

    private static ReadOnlySpan<byte> LayoutFile => "fc_inv.ini\0"u8;

    /// <summary>+0xBC: what it shows.</summary>
    public readonly EnbInventoryWindowKind KindBC;
    /// <summary>+0xC0: the number of its inventory for the server; 0 before <see cref="Load"/>.</summary>
    public int InventoryC0 { get; private set; }
    /// <summary>+0xC4: what moves its items; there after <see cref="Load"/>.</summary>
    public EnbInventoryTransaction? TransactionC4 { get; private set; }
    /// <summary>+0xC8: the types of items that can have a shortcut, a bit each; 0: no shortcuts.</summary>
    public uint ShortcutTypesC8 { get; private set; }
    // +0xCC: the name its shortcuts are saved under; 0 before Load.
    private byte[]? _sectionCC;

    private bool _hasLayout;

    /// <summary>0059F3D0(client, kind) (thunk, RET 8; decompile). <paramref name="size"/>: retail's size of the derived class.</summary>
    protected EnbInventoryWindow(IEnbInterfaceClient? client, EnbInventoryWindowKind kind, uint size) : base(client, size) => KindBC = kind;

    /// <summary>vt+0x90 005851A0: this one.</summary>
    public override EnbInventoryWindowKind ItemsKind90 => KindBC;
    /// <summary>vt+0xA8 005851C0: the section.</summary>
    protected override ReadOnlySpan<byte> ShortcutSectionA8 => _sectionCC;

    /// <summary>0059FE10: its list.</summary>
    public EnbInventoryData Items => (EnbInventoryData)Data98!;

    /// <summary>vt+0x88 0059FA00 (raw).</summary>
    protected override EnbSlotDataBase MakeData88() => new EnbInventoryData((EnbInventoryKind)InventoryC0, Client40!.GetSClient());

    // ---- made and freed ----

    /// <summary>vt+0x54 InventoryPanel_InitializeByType 0059F470 (raw): the kind says the section, the inventory and what a press does; then as every window of slots, its part of the shortcut bar when it has shortcuts, and what moves its
    /// items. A kind that is none: asserted ("InvType != INV_NONE" 00B803F0, line 0x132).</summary>
    public override void Load()
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        _hasLayout = true;
        // The kinds 5, 6, 8 and 9 leave the sort of the slots as it is, which is -1 too.
        switch (KindBC)
        {
            case EnbInventoryWindowKind.ShipCargo: Set("SHIP_CARGO"u8, 1, 0, Drags, 0x1000); break;
            case EnbInventoryWindowKind.ShipEquip: Set("SHIP_EQUIP"u8, 2, 0, Drags, uint.MaxValue); break;
            case EnbInventoryWindowKind.HulkCargo: Set("HULK_CARGO"u8, 6, 0, Takes); break;
            case EnbInventoryWindowKind.HulkEquip: Set("HULK_EQUIP"u8, 5, 0, Takes); break;
            case EnbInventoryWindowKind.HarvestCargo: Set("HARVEST_CARGO"u8, 0x12, 0, Takes); break;
            case EnbInventoryWindowKind.ExchangeCargo: Set("COMMOD_EXCHANGE_CARGO"u8, 1, 0, Chooses | Drags); break;
            case EnbInventoryWindowKind.ExchangeVendor: Set("COMMOD_EXCHANGE_VENDOR"u8, 4, 0, Chooses | Drags); break;
            case EnbInventoryWindowKind.VendorTrade: Set("VENDOR_TRADE"u8, 4, 0, Chooses | Drags); break;
            case EnbInventoryWindowKind.ShipEquipCargo: Set("SHIP_EQUIP_CARGO"u8, 1, 0, Chooses | Drags); break;
            case EnbInventoryWindowKind.ShipEquipEquip: Set("SHIP_EQUIP_EQUIP"u8, 2, 0, Chooses | Drags); break;
            case EnbInventoryWindowKind.PdaCargo: Set("PDA_CARGO"u8, 1, HidesEmpty, Drags, 0x1000); break;
            case EnbInventoryWindowKind.PdaEquip: Set("PDA_EQUIP"u8, 2, 0, Drags, uint.MaxValue); break;
            case EnbInventoryWindowKind.ManufactureDisplay: Set("MANUFACTURE_DISPLAY"u8, 0xD, Chooses | Takes | Drags, 0); break;
            case EnbInventoryWindowKind.ManufactureSlot: Set("MANUFACTURE_SLOT"u8, 0xC, Chooses, Drags); break;
            case EnbInventoryWindowKind.ManufacturingOverride: Set("MANUFACTURING_OVERRIDE"u8, 0xE, Chooses, Drags); break;
            case EnbInventoryWindowKind.PlayerTrade: Set("PLAYER_TRADE_DISPLAY"u8, Trade, Chooses, Drags); break;
            case EnbInventoryWindowKind.TargetTrade: Set("TARGET_TRADE_DISPLAY"u8, 0x11, Chooses | Drags, 0); break;
            case EnbInventoryWindowKind.PlayerVault: Set("PLAYER_VAULT"u8, Vault, 0, Drags); break;
            case EnbInventoryWindowKind.RewardSlot: Set("REWARD_SLOT"u8, 0x13, Chooses | Drags, 0); break;
        }
        if (InventoryC0 == Nothing) EnbRetailReport.ReportAssertionFailure(0x00B803F0, File, 0x132);
        base.Load();
        if (ShortcutTypesC8 != 0) MakeShortcuts();
        TransactionC4 = new EnbInventoryTransaction();
    }

    private void Set(ReadOnlySpan<byte> section, int inventory, int off, int on, uint shortcuts = 0)
    {
        _sectionCC = section.ToArray();
        InventoryC0 = inventory;
        FlagsB8 = (byte)(FlagsB8 & ~off | on);
        if (shortcuts != 0) ShortcutTypesC8 = shortcuts;
    }

    /// <summary>vt+0 0059F440 -&gt; 0059F940 (decompile): what is on its way is taken back, the layout let go.</summary>
    protected override void Destruct()
    {
        TransactionC4?.Destroy();
        TransactionC4 = null;
        if (_hasLayout) EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _hasLayout = false;
        base.Destruct();
    }

    // ---- as a window ----

    /// <summary>vt+0x7C 0059FD00(view, open) (RET 8; raw): the items move in that view from now on; not loaded: reported ("!InvTransaction" 00B80584, line 0x17F).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        base.SetView(view, open);
        if (TransactionC4 is null) EnbRetailReport.ReportFailIfTriggered(0x00B80584, File, 0x17F);
        else TransactionC4.SetView(view);
    }

    /// <summary>vt+0x5C 0059FD70 (raw): what is asked is taken back.</summary>
    public override void Close()
    {
        TransactionC4!.Cancel();
        base.Close();
    }

    /// <summary>vt+0x60 0059FDA0 (raw): what is on its way goes on; when that is over, what was dragged goes back into its slot.</summary>
    public override void Step()
    {
        base.Step();
        if (!IsMoving) return;
        TransactionC4!.Continue();
        if (!IsMoving) DragA0!.Cancel();
    }

    /// <summary>Items are on their way, or it is asked about them.</summary>
    internal bool IsMoving => TransactionC4!.State00 != 0 || TransactionC4.IsQuestionOpen();

    // ---- the slots ----

    /// <summary>vt+0x9C 0059FA80(slot, by the player) (RET 8; raw): an item of a type that this window has shortcuts for; by the player also only what is used (the types 1, 5, 14, 15 and 16, and what has an effect that is switched on or used). An item
    /// without a type has nothing against it.</summary>
    public override bool CanHaveShortcut9C(int slot, bool byPlayer)
    {
        if (Items.Items54.FindItem(slot, false) is not { } item) return false;
        uint type = item.ItemType0C == -1 ? 0 : 1u << item.ItemType0C;
        if (byPlayer && (type & AlwaysUsable) == 0 && (item.EffectUsage54 & 5) == 0) return false;
        return (ShortcutTypesC8 & type) == type;
    }

    /// <summary>vt+0xA4 0059FB20(text, slot, place) (RET 0xC; raw at the start): "VENDOR_TRADE_4", by the slot; "Unknown" (00B74C2C) without a section.</summary>
    protected override void GetSlotName(ref EnbHeapString text, int slot, int place)
    {
        Span<byte> name = stackalloc byte[0x40];
        var line = new EnbCrtSnprintf(name, "%s_%d"u8);
        line.Str(_sectionCC is null ? "Unknown"u8 : _sectionCC);
        line.Int(slot);
        line.End();
        fixed (byte* p = name) text.Assign(p);
    }

    /// <summary>vt+0x98 InventoryShortcutSlotGadget_Activate 0059FE30(gadget, event, events) (RET 0xC; raw). The right button let go on an item that did not move, and was pressed with neither Ctrl nor Shift: examined. The place of a
    /// shortcut bar (0x1000): the item is used when it is let go; another gadget that says so is reported ("!gadget-&gt;As_SlotDataShortcutGadget()" 00B805CC, line 0x1E6). In a window that takes, the item goes to the player, all of it; not
    /// while something else is on its way, which the player is told. Else a press takes it, and letting it go says where to.</summary>
    protected override bool HandleSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events)
    {
        bool released = (e.Flags & Released) != 0, right = (events & 0xF0) != 0;
        int slot = gadget.GetSlot();
        var drag = DragA0!;
        if (released && right && drag.State10 != EnbMouseDrag.Moves && drag.Count1C is 0 or Some)
        {
            drag.Cancel();
            return base.HandleSlotEvent(gadget, ref e, events);
        }
        if ((events & 0x1000) != 0)
        {
            if (gadget.AsShortcutSlot() is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B805CC, File, 0x1E6);
                return false;
            }
            if (released) Client40!.SendUseItem((byte)InventoryC0, (byte)slot);
            return true;
        }
        if ((FlagsB8 & Takes) != 0)
        {
            if (released && slot >= 0) TakeOut(slot);
            return true;
        }
        if (!released) Press(gadget, ref e, right);
        else if ((FlagsB8 & Drags) != 0 && !IsMoving && View48!.GetMouse()?.Drag2C == drag && LetGo(gadget)) drag.Cancel();
        return false;
    }

    /// <summary>InventoryShortcutSlot_HandleClickOrDragStart 005A05B0(gadget, event, right button) (thunk 00410087, RET 0xC; raw): the slot is chosen, when it has an item, with a sound; and its item is taken. Not while something is on its way or
    /// is dragged.</summary>
    private void Press(EnbSlotGadget gadget, ref EnbInputEvent e, bool right)
    {
        if (IsMoving || View48!.GetMouse()?.Drag2C is not null) return;
        int slot = gadget.GetSlot();
        if ((FlagsB8 & Chooses) != 0)
        {
            if (Items.Items54.GetItemId(slot) is -1 or -2) return;
            SelectedB4 = slot;
            ShowSelectedC8();
            EnbRslSoundSystem.LoadAudioResource("TextClick03.wav"u8, 2);
        }
        if ((FlagsB8 & Drags) != 0) DragA0!.Begin(slot, PressedWith(e.Flags), right);
    }

    /// <summary>What a press with these keys takes.</summary>
    internal static int PressedWith(ushort flags) => (flags & Control) != 0 ? One : (flags & Shift) != 0 ? All : Some;

    /// <summary>In 0059FE30: all that is in that slot goes to the player. False: something else is on its way, which he is told, or it cannot be.</summary>
    internal bool TakeOut(int slot)
    {
        if (!IsMoving) return TransactionC4!.Start(InventoryC0, slot, -1, true, Nothing, -1);
        Say(0x11, "Unable to tractor.  Dialog open."u8);
        EnbRslSoundSystem.LoadAudioResource("On_Fail"u8, 2);
        return false;
    }

    // ---- for Next's own windows, which show the same items without gadgets: what the drag did not move, or where it was let go ----

    /// <summary>As a click with Ctrl or Shift on that slot.</summary>
    internal void QuickMove(int slot, int pressed, bool right)
    {
        if (IsMoving || Client40!.GetSClient() is not { } client) return;
        if (right) ToOrFromVault(client, slot, pressed == One);
        else BuyOrSell(client, slot, pressed == One);
    }

    /// <summary>What was dragged out of that slot is let go beside Next's windows, at that place of the screen (0 to 1).</summary>
    internal void DropOutside(int slot, int pressed, bool right, float x, float y)
    {
        if (!IsMoving && Client40!.GetSClient() is { } client) DropOn(EnbGadget.At(client.Gadgets1278, x, y), client, slot, pressed, right, false);
    }

    /// <summary>InventoryShortcutSlot_HandleDropOrUse 005A0740(gadget) (thunk 0040DC97, RET 4; raw): what is dragged is let go. True: nothing is on its way, so it goes back into its slot. No client is reported (line 0x2E8), so is no slot (line 0x2EF).
    /// <para>It did not move. A place of the shortcut bar: the item is used, or the player is told that he cannot. With Ctrl or Shift, one or all: with the right button in a station from the hold to the vault or back; with the left one a ware is
    /// bought, or, with the vendor's window open, an item of the hold sold. Not as in retail: while a trade is open, the right button moves between the hold and the trade.</para>
    /// <para>It moved, and the mouse is over the shortcut bar: a shortcut. Over a slot of items that hears of it: it goes there. Over space (<see cref="EnbSpaceGadget"/>) or the floor of a room (<see cref="EnbStationFloorGadget"/>), it is thrown away, or, out of a trade, back into the hold.</para>
    /// Not as in retail: an item that is not known has no name in what is said; retail reads through the null.</summary>
    private bool LetGo(EnbSlotGadget gadget)
    {
        if (Client40!.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x2E8);
            return true;
        }
        var drag = DragA0!;
        int slot = drag.GetSlot();
        if (slot == -1)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B80738, File, 0x2EF);
            return true;
        }
        if (!drag.Drop())
        {
            if (gadget.AsShortcutSlot() is not null)
            {
                if (client.IsPlayerIncapacitated()) Say(0x11, "Cannot perform action while incapacitated."u8);
                else client.SendUseItem((byte)InventoryC0, (byte)slot);
            }
            else if (drag.Count1C is One or All)
            {
                if (drag.Flag20) ToOrFromVault(client, slot, drag.Count1C == One);
                else BuyOrSell(client, slot, drag.Count1C == One);
            }
            return true;
        }
        return DropOn(EnbGadget.FindUnderMouse(client.Gadgets1278, true, false), client, slot, drag.Count1C, drag.Flag20, gadget.AsShortcutSlot() is not null);
    }

    /// <summary>In 005A0740, where the drag has moved.</summary>
    private bool DropOn(EnbGadget? under, IEnbInterfaceClient client, int slot, int pressed, bool right, bool fromBar)
    {
        if (under?.AsShortcut() is { } place)
        {
            Shortcuts84?.AddAndSave(slot, place);
            return true;
        }
        if (fromBar || under is null) return true;
        if (under is EnbSlotGadget to && to.GetData() is EnbInventoryData)
        {
            if (!to.Tells68) return true;
            MoveTo(slot, to, pressed, right);
        }
        else
        {
            if (under.Slot1C() == 0 && under.Slot18() == 0) return true;
            ThrowAway(slot, pressed, right);
        }
        return !IsMoving;
    }

    /// <summary>In 005A0740, from 005A084C on.</summary>
    private void ToOrFromVault(IEnbInterfaceClient client, int slot, bool one)
    {
        if (InventoryC0 is Hold or Trade && client.ShownTrade is { Open7C: true } trade)
        {
            ToOrFromTrade(trade, slot, one);
            return;
        }
        if (!client.IsStationShown || InventoryC0 is not (Hold or Vault) || client.OwnLocks?.Refuses(InventoryC0, slot, Nothing, -1) == true) return;
        int count = Items.Items54.GetStackCount(slot);
        if (count == 0) return;
        if (one) count = 1;
        bool toVault = InventoryC0 == Hold;
        TransactionC4!.Start(InventoryC0, slot, count, true, toVault ? Vault : Hold, -1);
        if (Items.Items54.FindItem(slot, false) is not { } item) return;
        var name = item.Name14.Span;
        if (count == 1) Say("Transferring %s to %s."u8, null, name, toVault ? "vault"u8 : "cargo"u8);
        else Say("Transferring stack of %d %s to %s."u8, count, name, toVault ? "vault"u8 : "cargo"u8);
    }

    /// <summary>Not in the original client: out of the hold into the first free box of the trade, or out of a box into the first free slot of the hold. Nothing while the boxes are closed (the credits are typed, or it is done), or when
    /// none is free. The slot is named, as by a drag onto it: a move out of the trade without one (-1) can stay without an answer.</summary>
    private void ToOrFromTrade(EnbPlayerTradeWindow trade, int slot, bool one)
    {
        int count = Items.Items54.GetStackCount(slot);
        if (!trade.IsActive || count == 0) return;
        if (one) count = 1;
        bool back = InventoryC0 == Trade;
        int to = trade.FindFree(back);
        if (to >= 0 && TransactionC4!.Start(InventoryC0, slot, count, true, back ? Hold : Trade, to)) trade.Keep(back, to);
    }

    /// <summary>In 005A0740, from 005A095A on. As in retail the ware that is bought is the chosen one, which a press on it made it.</summary>
    private void BuyOrSell(IEnbInterfaceClient client, int slot, bool one)
    {
        var item = Items.Items54.FindItem(slot, true);
        var name = item is null ? default : item.Name14.Span;
        if (InventoryC0 == Vendor)
        {
            Buy(!one);
            Say(one ? "Buying %s."u8 : "Buying stack of %s."u8, null, name);
        }
        else if (InventoryC0 == Hold && client.IsVendorOpen1298)
        {
            int count = one ? 1 : Items.Items54.GetStackCount(slot);
            if (count == 0 || client.OwnLocks?.Refuses(InventoryC0, slot, Nothing, -1) == true) return;
            TransactionC4!.Start(InventoryC0, slot, count, true, Vendor, 0);
            if (one) Say("Selling %s."u8, null, name);
            else Say("Selling stack of %d %s."u8, count, name);
        }
    }

    /// <summary>InventoryShortcutSlot_StartMoveTransaction 005A0D00(slot, gadget) (thunk 004092C3, RET 8; raw): into that slot of the other window, or of this one; no slot is chosen any more. All that are there, unless it was pressed with Ctrl; how many
    /// is asked when it was pressed with the left button and no key. An empty slot: nothing. A slot that shows no items: reported ("!to" 00B80764, line 0x3C9). (No gadget is reported in retail, line 0x3AE;
    /// here there always is one, for the only caller has looked at it.)</summary>
    private bool MoveTo(int slot, EnbSlotGadget gadget, int pressed, bool right)
    {
        if (Items.Items54.GetItemId(slot) is -1 or -2) return false;
        if (gadget.GetData() is not EnbInventoryData to)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B80764, File, 0x3C9);
            return false;
        }
        return DropInto(slot, pressed, right, (int)to.Kind50, gadget.GetSlot());
    }

    /// <summary>The rest of 005A0D00, for a slot of that inventory.</summary>
    internal bool DropInto(int slot, int pressed, bool right, int to, int toSlot)
    {
        if (Items.Items54.GetItemId(slot) is -1 or -2) return false;
        int count = CountToMove(slot, pressed);
        bool all = pressed == All || pressed == Some && right;
        SelectedB4 = -1;
        ShowSelectedC8();
        return TransactionC4!.Start(InventoryC0, slot, count, all, to, toSlot);
    }

    /// <summary>Not in the original client: <see cref="DropInto"/> would begin with that slot now.</summary>
    internal bool MayDrop(int slot, int pressed) => !IsMoving && Items.Items54.GetItemId(slot) is not (-1 or -2) && CountToMove(slot, pressed) != 0;

    /// <summary>How many: one, or the rounds in the slot, or, when there are none, the items.</summary>
    private int CountToMove(int slot, int pressed)
    {
        if (pressed == One) return 1;
        int count = Items.AmmoD8.GetStackCount(slot);
        return count != 0 ? count : Items.Items54.GetStackCount(slot);
    }

    /// <summary>005A0EB0(slot, pressed with) (thunk 0040831E, RET 8; raw): away with it; what the player gives in a trade goes back into the hold; a vendor's ware stays.</summary>
    private bool ThrowAway(int slot, int pressed, bool right)
    {
        if (InventoryC0 == Vendor) return false;
        int count = CountToMove(slot, pressed);
        if (count == 0) return false;
        bool all = pressed == All || right;
        return TransactionC4!.Start(InventoryC0, slot, count, all, InventoryC0 == Trade ? Hold : Away, -1);
    }

    // ---- what the windows of a vendor ask ----

    private bool IsChosen(int line)
    {
        if (SelectedB4 != -1) return true;
        EnbRetailReport.ReportFailIfTriggered(NoSlot, File, line);
        return false;
    }

    /// <summary>005A00C0(pile, name) (RET 8; decompile): how many of the chosen ware make a pile, and its name. Not a vendor's window: asserted ("InvType == INV_VENDOR" 00B8061C, line 0x21F); none is chosen: reported (line 0x222), and both stay as they are.</summary>
    public void GetChosenWare(ref int pile, ref EnbHeapString name)
    {
        if (InventoryC0 != Vendor) EnbRetailReport.ReportAssertionFailure(NotVendor, File, 0x21F);
        if (!IsChosen(0x222) || Items.Items54.FindItem(SelectedB4, false) is not { } item) return;
        pile = item.MaxStack50;
        name.Assign(ref item.Name14);
    }

    /// <summary>005A02E0(a pile) (thunk 0040D03A, RET 4; raw): the chosen ware into the hold, one or a pile. Not a vendor's window: asserted (line 0x23A); none is chosen: reported (line 0x23D).</summary>
    public bool Buy(bool pile)
    {
        if (InventoryC0 != Vendor) EnbRetailReport.ReportAssertionFailure(NotVendor, File, 0x23A);
        if (!IsChosen(0x23D)) return false;
        int count = pile && Items.Items54.FindItem(SelectedB4, false) is { } item ? item.MaxStack50 : 1;
        return TransactionC4!.Start(InventoryC0, SelectedB4, count, true, Hold, -1);
    }

    /// <summary>005A03B0(all) (RET 4; raw): the chosen item to the vendor, one or all that are in the slot. None is chosen: reported (line 0x25B).</summary>
    public bool Sell(bool all)
    {
        if (!IsChosen(0x25B)) return false;
        return TransactionC4!.Start(InventoryC0, SelectedB4, all ? Items.Items54.GetStackCount(SelectedB4) : 1, true, Vendor, -1);
    }

    /// <summary>005A0450(kind, items, slots) (RET 0xC; raw): how many of that kind there are, and in how many slots; the rounds of the weapons count too. (Retail reports a place for
    /// one of the numbers that is null, lines 0x275 and 0x276; an out parameter never is.)</summary>
    public void Count(int kind, out int items, out int slots)
    {
        items = slots = 0;
        ref var all = ref Items.Items54;
        for (int i = 0; i < all.Count44; i++) Add(ref all, i, kind, ref items, ref slots);
        for (int i = 0; i < all.Count44; i++) Add(ref Items.AmmoD8, i, kind, ref items, ref slots);
    }

    private static void Add(ref EnbInventoryPeek list, int slot, int kind, ref int items, ref int slots)
    {
        if (list.GetItemId(slot) != kind) return;
        items += list.GetStackCount(slot);
        slots++;
    }

    // ---- what the player is told ----

    private void Say(int kind, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) Client40!.GetSClient()!.AddChatMessage(kind, p, false);
    }

    // FormatAndAddChatMessage 0074DF70 (cdecl): 0x1FF letters at most.
    private void Say(ReadOnlySpan<byte> format, int? number, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second = default)
    {
        Span<byte> text = stackalloc byte[0x200];
        var line = new EnbCrtSnprintf(text, format);
        if (number is { } n) line.Int(n);
        line.Str(first);
        if (!second.IsEmpty) line.Str(second);
        line.End();
        text[^1] = 0;
        Say(0, text);
    }
}

/// <summary>A window of items whose slots lie on parts of another window's model, by their names (0xE0 bytes, vtable 00AF2644, constructor 0059EDC0; ui_inv.cpp): the slots of the laboratory, of a trade between players and of the vault. Type: base
/// +0xD0, +0xE0.</summary>
public class EnbPartsInventoryWindow : EnbInventoryWindow
{
    private const uint File = 0x00B803B0;

    // +0xD0 (its entries +0xD4..+0xDC), counted.
    private readonly EnbStdVector<EnbRenderObjClass?> _partsD0 = new();

    /// <summary>0059EDC0(client, model, how many, name with its number, kind) (RET 0x14; raw): a part that is not there is reported ("!robj" 00B7200C, line 0x6C) and left out.</summary>
    public EnbPartsInventoryWindow(IEnbInterfaceClient? client, EnbRenderObjClass model, int count, string format, EnbInventoryWindowKind kind, uint size = 0xE0) : base(client, kind, size)
    {
        for (int i = 0; i < count; i++)
        {
            if (model.GetSubObjectByName(EnbSlotRenders.PartName(format, i)) is { } part) _partsD0.PushBack(part);
            else EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x6C);
        }
    }

    /// <summary>vt+0x54 0059F2C0 (raw): each part, its materials made its own (the parts of it too), gets a slot.</summary>
    public override void Load()
    {
        base.Load();
        int count = _partsD0.Count;
        for (int i = 0; i < count; i++)
        {
            var part = _partsD0[i]!;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
            AddSlot(part, null);
            part.ReleaseRef();
            _partsD0.AsWritableSpan()[i] = null;
        }
        _partsD0.Erase(0, count);
    }

    /// <summary>vt+0 0059EF40 -&gt; 0059EF70 (raw). Not as in retail: the parts of one that was never loaded are let go; retail forgets them.</summary>
    protected override void Destruct()
    {
        foreach (var part in _partsD0.AsSpan()) part?.ReleaseRef();
        _partsD0.Tidy();
        base.Destruct();
    }
}
