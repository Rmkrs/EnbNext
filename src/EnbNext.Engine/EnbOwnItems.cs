using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A slot of an inventory, as the server knows it.</summary>
internal readonly record struct EnbOwnSlot(EnbInventoryKind Inventory, int Slot);

/// <summary>What was in a slot when it was looked at last.</summary>
internal struct EnbOwnItem
{
    /// <summary>The client's window it lies in, which moves, throws away and examines it.</summary>
    public EnbInventoryWindow? Owner;

    /// <summary>The slot's number in its inventory; the kind of the item, -1 none; how many.</summary>
    public int Slot, Id, Count;

    /// <summary>The kind; none for an empty slot, and until the server has told of it.</summary>
    public EnbItemDefinition? Item;

    /// <summary>Its icon, not counted.</summary>
    public EnbTextureClass? Icon;

    /// <summary>The player can use it.</summary>
    public bool Usable;

    /// <summary>It is the ammunition in that slot, not what is mounted there.</summary>
    public bool IsAmmunition;

    /// <summary>The player has locked the slot for it.</summary>
    public bool IsLocked;

    public readonly bool IsThere => Id is not (-1 or -2);
}

/// <summary>The coloured rings of the items, by their kind, each read when it is first shown.</summary>
internal sealed class EnbOwnRings
{
    private readonly EnbTextureClass?[] _rings = new EnbTextureClass?[6];

    /// <summary>The ring of a kind of item; brown for all that have none of their own (retail has none for those).</summary>
    public EnbTextureClass? Of(EnbItemDefinition item)
    {
        int ring = item.ItemType0C switch { 2 or 6 or 7 or 11 => 0, 10 or 14 or 15 or 16 => 1, 18 => 2, _ => Is(item, 10) ? 3 : Is(item, 11) ? 4 : 5 };
        return _rings[ring] ??= EnbW3DAssetManager.Instance!.GetTexture(ring switch { 0 => "icon_grey.tga", 1 => "icon_red.tga", 2 => "icon_blue.tga", 3 => "icon_yellow.tga", 4 => "icon_green.tga", _ => "icon_brown.tga" }, 1, 0, true);
    }

    /// <summary>It is one of that place in the list of kinds (<see cref="EnbItemInformation.Filters"/>).</summary>
    public static bool Is(EnbItemDefinition item, int kind) => EnbItemInformation.Matches((uint)item.ItemType0C, (uint)item.Flags58, (uint)item.Category04, (uint)item.Subcategory08, kind);

    public void Release()
    {
        foreach (ref var ring in _rings.AsSpan())
        {
            ring?.ReleaseRef();
            ring = null;
        }
    }
}

/// <summary>Not in the original client: a window of the Modern UI with the items of one of the client's (<see cref="Client"/>) or of several (<see cref="InventoryOf"/>), which stay open and unseen: they have the lists, and move, throw away, examine and sell by the
/// number of the slot, so what is sent is retail's. Here is what all such windows have: a slot with its item, the press on it, and the item that goes with the mouse. A slot is named by its window and its place in that one's list (<see cref="Nth"/>); with one window
/// that is the place alone.</summary>
internal abstract unsafe class EnbOwnItemWindow(EnbOwnDesk desk) : EnbOwnPage(desk)
{
    /// <summary>The place of a slot; its index is that of <see cref="Nth"/>, for the first window the one in <see cref="Items"/>.</summary>
    protected internal const int ItemSlot = 1;

    // What one of the client's windows has.
    private struct Lot
    {
        public EnbOwnItem[]? Items;
        public int Count;
    }

    private Lot[] _lots = [];
    private EnbOwnItem _pressed;
    private int _tipOf = -1;
    private string? _tip;
    private EnbTooltipCard? _card;

    /// <summary>The client's window that has them; none before there is one. A window over several says <see cref="InventoryOf"/>.</summary>
    protected virtual EnbInventoryWindow? Client => null;

    /// <summary>How many of the client's windows it has the items of, and each of them; none as long as it is not there.</summary>
    protected virtual int Inventories => 1;
    protected virtual EnbInventoryWindow? InventoryOf(int which) => which == 0 ? Client : null;

    /// <summary>Not what is in the slots of that window, but the ammunition in them.</summary>
    protected virtual bool IsAmmunition(int which) => false;

    /// <summary>The index of a slot: that place in the list of that window.</summary>
    protected internal static int Nth(int which, int place) => which << 16 | place;

    /// <summary>What is in the slots of the first window, and of any of them, as looked at last.</summary>
    protected ReadOnlySpan<EnbOwnItem> Items => ItemsOf(0);
    protected ReadOnlySpan<EnbOwnItem> ItemsOf(int which) => (uint)which < (uint)_lots.Length ? _lots[which].Items.AsSpan(0, _lots[which].Count) : default;

    // Empty when there is no such slot any more.
    private EnbOwnItem At(int index)
    {
        var items = ItemsOf(index >> 16);
        int place = index & 0xFFFF;
        return index >= 0 && place < items.Length ? items[place] : new() { Slot = -1, Id = -1 };
    }

    private static EnbInventoryData? DataOf(in EnbOwnItem item) => item.Owner?.Data98 as EnbInventoryData;

    protected override bool Stands => Client is { Open7C: true };
    public override bool Replaces(nuint window) => Client is { Open7C: true } client && client.Key == window;
    protected override bool OnlyLeft => true;

    /// <summary>The first of the client's windows it stands for whose items are on their way and have come that far (<see cref="EnbInventoryTransaction.State00"/>); null: none.</summary>
    internal EnbInventoryWindow? InTransaction(int state)
    {
        for (int i = 0; i < Inventories; i++) if (InventoryOf(i) is { TransactionC4: { } way } window && way.State00 == state) return window;
        return null;
    }

    // ---- what is in the slots

    /// <summary>Once a frame: something in them is new.</summary>
    protected bool LookAtItems()
    {
        int windows = Inventories;
        if (_lots.Length != windows) Array.Resize(ref _lots, windows);
        if (Held.Part == Nothing && _pressed.Owner is not null) _pressed = new() { Id = -1 };
        bool changed = false;
        for (int i = 0; i < windows; i++) changed |= LookAt(ref _lots[i], InventoryOf(i), IsAmmunition(i));
        return changed;
    }

    // What was behind that is not kept: it names a window of the client's, a kind and an icon.
    private static void Shorten(ref Lot lot, int count)
    {
        if (count >= lot.Count) return;
        Array.Clear(lot.Items!, count, lot.Count - count);
        lot.Count = count;
    }

    private bool LookAt(ref Lot lot, EnbInventoryWindow? owner, bool ammunition)
    {
        if (owner is not { Data98: EnbInventoryData data })
        {
            bool had = lot.Count != 0;
            Shorten(ref lot, 0);
            return had;
        }
        int count = data.GetSlotCount();
        // The card compares with what is on the ship.
        bool changed = count != lot.Count || data.IsNew18() || Hover.Part == ItemSlot && EnbOwnCards.IsNew(data.Client20?.GetSClient());
        Shorten(ref lot, count);
        if (lot.Items is null || lot.Items.Length < count) Array.Resize(ref lot.Items, count);
        for (int i = lot.Count; i < count; i++) lot.Items[i] = new() { Slot = -1, Id = -1 };
        lot.Count = count;
        ref var items = ref ammunition ? ref data.AmmoD8 : ref data.Items54;
        var client = data.Client20?.GetSClient();
        // With something new about the player each item is asked anew whether he can use it.
        bool learned = client is not null && client.PlayerTree12C0 != null && client.PlayerTree12C0->Property.State > 1;
        for (int i = 0; i < count; i++)
        {
            ref var seen = ref lot.Items[i];
            int slot = data.GetKey(i), id = items.GetItemId(slot), many = items.GetStackCount(slot);
            var item = id is -1 or -2 ? null : data.Client20?.FindItem((uint)id);
            var icon = item?.GetIconTexture();
            icon?.ReleaseRef();
            bool other = owner != seen.Owner || ammunition != seen.IsAmmunition || slot != seen.Slot || id != seen.Id || item != seen.Item, usable = seen.Usable;
            if (other || learned) usable = item is null || EnbInventoryRender.CanUse(client, item, data, slot);
            bool locked = !ammunition && id > 0 && client?.OwnLocks?.IsLocked(owner.InventoryC0, slot, id) == true;
            changed |= other || usable != seen.Usable || icon != seen.Icon || locked != seen.IsLocked;
            seen = new() { Owner = owner, Slot = slot, Id = id, Count = many, Item = item, Icon = icon, Usable = usable, IsAmmunition = ammunition, IsLocked = locked };
        }
        return changed;
    }

    /// <summary>The slot of a place, for what is let go over it.</summary>
    protected override EnbOwnSlot? SlotOf(int part, int index) => part == ItemSlot && At(index) is { Owner: { IsDragged: true } owner } item ? new((EnbInventoryKind)owner.InventoryC0, item.Slot) : null;

    protected override object? About => null;

    // ---- how a slot looks

    // The laboratory's own: what is laid on it and what it asks for. As retail's slots there (EnbManufacturingSlotRender) they do not say how many there are nor what the player cannot use, and are half as bright when there is none of it.
    private static bool IsOfTheLab(EnbInventoryWindow? owner) => owner is { InventoryC0: (int)EnbInventoryKind.ManufactureTarget or (int)EnbInventoryKind.ManufactureComponents };

    /// <summary>A slot of the earlier client's size with what is in it. <paramref name="dim"/>: it is not one of those that are looked for. <paramref name="chosen"/>: the vendor is asked about it. <paramref name="many"/>: it says how
    /// many there are. <paramref name="empty"/>: what is said about it while nothing is in it; null: what the client says. <paramref name="light"/>: the light under the mouse; none where a whole line has it. <paramref name="level"/>: its level stands on it.</summary>
    protected void Slot(int index, EnbUiRect bounds, bool dim, bool chosen = false, bool many = true, string? empty = null, bool light = true, bool level = true)
    {
        var seen = At(index);
        bool ofTheLab = IsOfTheLab(seen.Owner);
        if (Desk.Models["tsi04a", "FRAME00"] is { } box)
        {
            // Bright under the mouse, dark as long as a button is held on it.
            var frame = Model(box, bounds);
            if (Held == (ItemSlot, index)) frame.Colour = EnbOwnModel.Dim;
            else frame.Lit = Hover == (ItemSlot, index);
        }
        Place(ItemSlot, index, bounds);
        if (Hover == (ItemSlot, index))
        {
            _tipOf = index;
            _tip = empty is not null && !seen.IsThere ? empty : Describe(seen, ofTheLab);
            _card = seen.Item is { } shown && DataOf(seen) is { } data ? Desk.Cards.Item(shown, data, seen.Slot, _tip, ofAmmunition: seen.IsAmmunition) : null;
        }
        if (seen.Item is { } item)
        {
            bool taken = Held == (ItemSlot, index) && _pressed.IsThere || Desk.Dragged.Shows(seen);
            if (ofTheLab) seen.Usable = true;
            Contents(this, item, seen, bounds, dim ? .3f : 1, taken ? .35f : dim ? .18f : ofTheLab && seen.Count == 0 ? .5f : 1);
            var colour = dim ? new EnbRgb(0, .35f, 0) : new(0, 1, 0);
            double size = bounds.Height * .22, line = bounds.Height * .26;
            if (level) Level(this, item, new(bounds.X, bounds.Y, bounds.Width, bounds.Height * .2), colour, size);
            if (many && !ofTheLab) Many(this, seen.Count, new(bounds.X, bounds.Bottom - line - bounds.Height * .04, bounds.Width, line), colour, size);
            if (chosen) Edge(bounds);
            if (seen.IsLocked) LockSign(bounds);
        }
        if (!light) return;
        Light(ItemSlot, index, bounds);
        DropLight(index, bounds);
    }

    // In the corner that neither the level nor the number has.
    private void LockSign(EnbUiRect slot)
    {
        int pixels = (int)Math.Round(Math.Max(slot.Height * .34, 11 * Unit) * Desk.Scale);
        double side = pixels / Desk.Scale;
        if (EnbModernSymbols.Get("lock", pixels, false) is { } sign) Picture(sign, new(Snap(slot.X + Unit), Snap(slot.Bottom - side - Unit), side, side));
    }

    /// <summary>The same round a slot among the icons, out into the gap: the dragged item is as large as the slot and lies over it.</summary>
    protected void DropLight(int index, EnbUiRect slot)
    {
        double out_ = Math.Round(3 * Unit * Desk.Scale) / Desk.Scale;
        var round = new EnbUiRect(slot.X - out_, slot.Y - out_, slot.Width + 2 * out_, slot.Height + 2 * out_);
        DropLight(index, round, round);
    }

    /// <summary>The light on the place that what is dragged goes to, as a row of the list has it: brighter ground, and the light of a hovered slot.</summary>
    protected void DropLight(int index, EnbUiRect ground, EnbUiRect bounds)
    {
        if (!IsAimedAt(ItemSlot, index)) return;
        Picture(EnbModernIcons.Fill(new(.6f, .75f, 1), 70), ground);
        Picture(EnbModernIcons.SlotHighlight((int)Math.Round(bounds.Width * Desk.Scale), (int)Math.Round(bounds.Height * Desk.Scale)), bounds);
    }

    private void Edge(EnbUiRect r)
    {
        double thin = 1 / Desk.Scale;
        foreach (var side in (ReadOnlySpan<EnbUiRect>)[new(r.X, r.Y, r.Width, thin), new(r.X, r.Bottom - thin, r.Width, thin), new(r.X, r.Y, thin, r.Height), new(r.Right - thin, r.Y, thin, r.Height)])
            Next().Show(EnbTextureImage.WhiteTexel, side, fill: new(1, 0, 0));
    }

    // The part of a slot the icon has: retail's slot of 640 x 480, one to the left and right and two above and below.
    protected static EnbUiRect Inner(EnbUiRect r, EnbUiSize screen) => new(r.X + screen.Width / 640, r.Y + screen.Height / 240, r.Width - screen.Width / 320, r.Height - screen.Height / 120);

    /// <summary>The ring, the icon, and the sign of what cannot be used, on a window; the sign is dark where the ring is.</summary>
    internal static void Contents(EnbOwnWindow on, EnbItemDefinition item, in EnbOwnItem seen, EnbUiRect bounds, float ring, float icon)
    {
        var inner = Inner(bounds, on.Desk.Size);
        if (item.ItemType0C != -1 && on.Desk.Rings.Of(item) is { } round) on.Icon(round, bounds, brightness: ring);
        if (seen.Icon is { } picture) on.Icon(picture, inner, brightness: icon);
        if (seen.Usable || on.Desk.Models["item_noskill"] is not { } not) return;
        var sign = on.Model(not, inner);
        sign.Runs = true;
        if (ring < 1) sign.Colour = EnbOwnModel.Dim;
    }

    internal static void Level(EnbOwnWindow on, EnbItemDefinition item, EnbUiRect area, EnbRgb colour, double size) => on.Text(EnbItemNumbers.Roman(item.TechLevel48), area, colour, size, 1);

    internal static void Many(EnbOwnWindow on, int count, EnbUiRect area, EnbRgb colour, double size)
    {
        if (count <= 1) return;
        Span<char> text = stackalloc char[12];
        count.TryFormat(text, out int length, default, CultureInfo.InvariantCulture);
        on.Text(text[..length], area, colour, size, 1);
    }

    /// <summary>What the client says about the slot.</summary>
    private static string? Describe(in EnbOwnItem item, bool ofTheLab)
    {
        if (DataOf(item) is not { } data) return null;
        EnbHeapString text = default;
        text.Construct();
        byte* key = ofTheLab ? EnbManufacturingSlotRender.Describe(data, item.Slot, ref text) : item.IsAmmunition ? EnbInventoryRender.Describe(ref data.AmmoD8, item.Slot, ref text) : EnbInventoryRender.Describe(data, item.Slot, ref text);
        string said = EnbGadget.LocalizedText("GD_SLOT_DATA\0"u8, EnbGadget.TextOf(key), new EnbTooltipArgument(text.CStr()));
        text.Destruct();
        return said;
    }

    protected override string? Says(int part, int index) => part == ItemSlot && index == _tipOf ? _tip : null;
    protected override EnbTooltipCard? CardOf(int part, int index) => part == ItemSlot && index == _tipOf ? _card : null;

    // ---- the mouse on a slot

    // It lies there yet.
    protected bool IsSame(int index) => _pressed.IsThere && At(index) is { Owner: not null } now && now.Owner == _pressed.Owner && now.Slot == _pressed.Slot && now.IsAmmunition == _pressed.IsAmmunition && DataOf(now) is { } data && ListOf(data, _pressed.IsAmmunition).GetItemId(_pressed.Slot) == _pressed.Id;

    private static ref EnbInventoryPeek ListOf(EnbInventoryData data, bool ammunition) => ref ammunition ? ref data.AmmoD8 : ref data.Items54;

    /// <summary>What goes with the mouse out of this window.</summary>
    protected EnbOwnItem? Taken => Desk.Dragged.IsOf(this) && Desk.Dragged.Shows(_pressed) ? _pressed : null;

    /// <summary>It is let go.</summary>
    protected void EndDrag()
    {
        Desk.Dragged.End();
        Desk.Sound?.Invoke("TextClick02.wav");
    }

    protected override void Down(int part, int index, bool right)
    {
        _pressed = part == ItemSlot && PressedButton != 4 ? At(index) : new() { Id = -1 };
        if (_pressed.IsThere && !right) Desk.Sound?.Invoke("TextClick03.wav");
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        double x = to.X - from.X, y = to.Y - from.Y;
        if (part != ItemSlot || Desk.Dragged.IsOpen || x * x + y * y <= 16 || !IsSame(index) || At(index) is not { Item: not null, Owner: { IsMoving: false, IsDragged: true } } now || !CanTake(now)) return;
        _pressed = now;
        foreach (var hit in Hits)
        {
            if ((hit.Part, hit.Index) != (part, index)) continue;
            Desk.Dragged.Begin(this, _pressed, AsDragged(hit.Bounds));
            Desk.Sound?.Invoke("SR_ziprollover02.wav");
            Dirty();
            break;
        }
    }

    /// <summary>How large it is with the mouse: as its slot.</summary>
    protected virtual EnbUiRect AsDragged(EnbUiRect slot) => slot;

    /// <summary>What is in that slot can go with the mouse; whether the client lets anything of that window be moved now (<see cref="EnbSlotWindow.IsDragged"/>) is asked before.</summary>
    protected virtual bool CanTake(in EnbOwnItem item) => true;

    // It still lies there, as many as when it was picked up, and may go.
    private bool CanGo(int index) => IsSame(index) && _pressed.Owner is { IsDragged: true } && DataOf(_pressed) is { } data && ListOf(data, _pressed.IsAmmunition).GetStackCount(_pressed.Slot) == _pressed.Count;

    // Where it goes when it is let go there, in one of these windows: a place for a shortcut (no slot), or another slot. Null: nowhere.
    private (EnbOwnWindow Window, int Part, int Index, EnbOwnSlot? Slot)? Goes(int index, EnbUiPoint at)
    {
        if (!CanGo(index) || _pressed.Owner is not { } client || Desk.WindowAt(at) is not { } window) return null;
        if (window.ShortcutPlace(client, _pressed.Slot, at) is var (part, place)) return (window, part, place, null);
        if (window.SlotAt(at) is not { } to || to == new EnbOwnSlot((EnbInventoryKind)client.InventoryC0, _pressed.Slot) || !client.MayDrop(_pressed.Slot, EnbInventoryWindow.PressedWith(PressFlags))) return null;
        var hit = window.HitAt(at);
        return (window, hit.Part, hit.Index, to);
    }

    /// <summary>The place that what is dragged out of this window goes to when it is let go now: it is lit. The release asks the same (<see cref="Dropped"/>).</summary>
    internal (EnbOwnWindow? Window, int Part, int Index) Aim() => Held.Part == ItemSlot && Desk.Dragged.Shows(_pressed) && Goes(Held.Index, Desk.Pointer) is { } to && !IsRefused(to.Slot) ? (to.Window, to.Part, to.Index) : default;

    // A lock holds what is dragged, or the place; that is said when it is let go.
    private bool IsRefused(EnbOwnSlot? to) => to is { } its && _pressed.Owner is { } owner && owner.Client40?.GetSClient()?.OwnLocks?.Stops(owner.InventoryC0, _pressed.Slot, (int)its.Inventory, its.Slot) == true;

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!Desk.Dragged.IsOf(this) || !Desk.Dragged.Shows(_pressed)) return false;
        Desk.Dragged.End();
        Desk.Sound?.Invoke("TextClick02.wav");
        // Something else lies there now, or not as many.
        if (!CanGo(index) || _pressed.Owner is not { } client) return true;
        var how = EnbInventoryWindow.PressedWith(PressFlags);
        if (Desk.WindowAt(at) is null) client.DropOutside(_pressed.Slot, how, PressedRight, (float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
        else if (Goes(index, at) is { } goes)
        {
            if (goes.Slot is { } to) client.DropInto(_pressed.Slot, how, PressedRight, (int)to.Inventory, to.Slot);
            else goes.Window.TakeShortcut(client, _pressed.Slot, null, at);
        }
        return true;
    }

    /// <summary>A click on a slot that has the item it was pressed on. With Ctrl or Shift, one or all: with the right button into a trade that is open or out of it, or to the vault or back, with the left one bought or sold while the vendor is open. The right button alone examines it.
    /// False: nothing of that.</summary>
    protected bool ClickedItem(int index, bool right)
    {
        if (!IsSame(index) || _pressed.Owner is not { } client) return false;
        int slot = _pressed.Slot;
        bool with = (PressFlags & 0x300) != 0;
        if (right)
        {
            if (with) client.QuickMove(slot, EnbInventoryWindow.PressedWith(PressFlags), true);
            else Examine(_pressed);
            return true;
        }
        if (!with || client.Client40?.GetSClient() is not { IsVendorOpen1298: true }) return false;
        client.QuickMove(slot, EnbInventoryWindow.PressedWith(PressFlags), false);
        return true;
    }

    // As retail does in 0062E8B0, with Next's window; the ammunition, which has a slot of its own here, by itself.
    private void Examine(in EnbOwnItem item)
    {
        if (DataOf(item) is not { } data) return;
        Desk.Details.Show(data, item.Slot, PressPoint, item.IsAmmunition);
        if (item.Owner is not EnbVaultWindow { IsOnlyLookedAt: true }) item.Owner!.Client40?.GetSClient()?.SendUiTrigger(0xE);
    }

    protected override void Closed()
    {
        base.Closed();
        if (Desk.Dragged.IsOf(this)) Desk.Dragged.End();
        foreach (ref var lot in _lots.AsSpan()) Shorten(ref lot, 0);
        _pressed = new() { Id = -1 };
        if (_card is null) return;
        _card = null;
        Desk.Cards.Pictures.Begin();
    }
}

/// <summary>Not in the original client: the item that goes with the mouse, as large as the slot it was taken from, over all windows; the mouse finds nothing on it and has no picture of its own meanwhile.</summary>
internal sealed class EnbOwnItemDrag(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    private EnbOwnItemWindow? _from;
    private EnbOwnItem _item;
    private EnbUiRect _slot;
    private EnbUiPoint _at;
    private IEnbInterfaceMouse? _mouse;

    public override string Name => "Dragged";
    protected internal override int Layer => OverAll;
    protected override bool ClosesWithEscape => false;
    internal override bool Contains(EnbUiPoint point) => false;

    /// <summary>It is what was taken from that slot.</summary>
    public bool Shows(in EnbOwnItem item) => _from is not null && _item.Owner == item.Owner && _item.Slot == item.Slot && _item.IsAmmunition == item.IsAmmunition;
    public bool IsOf(EnbOwnItemWindow window) => _from == window;

    public void Begin(EnbOwnItemWindow from, in EnbOwnItem item, EnbUiRect slot)
    {
        (_from, _item, _slot) = (from, item, slot);
        // The mouse of the client, whose picture goes while an item goes with it.
        _mouse = item.Owner?.Client40?.GetSClient()?.Mouse1274;
        if (!Open()) End();
    }

    public void End()
    {
        (_from, _item) = (null, default);
        Lights(default);
        Close();
        _mouse?.Restore00515400();
        _mouse = null;
    }

    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (first) End();
    }

    /// <summary>Once in each frame, before the windows: closed from without (a fault, another sector), the mouse gets its picture back; and the place it goes to now is lit.</summary>
    internal void Look()
    {
        if (_from is not null && !IsOpen) End();
        Lights(_from?.Aim() ?? default);
    }

    /// <summary>The place it goes to when it is let go now, in which window; none: nowhere.</summary>
    internal (EnbOwnWindow? Window, int Part, int Index) Target { get; private set; }

    private void Lights((EnbOwnWindow? Window, int Part, int Index) target)
    {
        if (target == Target) return;
        Target.Window?.Dirty();
        target.Window?.Dirty();
        Target = target;
    }

    protected override bool HasChanged()
    {
        _mouse?.Hide005153B0();
        var at = Desk.Pointer;
        if (at == _at) return false;
        _at = at;
        return true;
    }

    protected override void Build()
    {
        if (_item.Item is not { } item) return;
        var r = new EnbUiRect(Snap(_at.X - _slot.Width / 2), Snap(_at.Y - _slot.Height / 2), _slot.Width, _slot.Height);
        EnbOwnItemWindow.Contents(this, item, _item, r, 1, 1);
        var green = new EnbRgb(0, 1, 0);
        EnbOwnItemWindow.Level(this, item, new(r.X, r.Y, r.Width, r.Height * .2), green, r.Height * .22);
        EnbOwnItemWindow.Many(this, _item.Count, new(r.X, r.Bottom - r.Height * .3, r.Width, r.Height * .26), green, r.Height * .22);
    }
}
