using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what a vendor has, in the Modern UI on the ported client: all wares of a kind in one list, by name or price, or those that are like what the player has; buy and sell, one or a pile. The client's window
/// (<see cref="EnbVendorWindow"/>) stays open behind it: it has the kinds, the order and what is chosen, asks before a pile or a loss, and sends. What is to be sold is chosen in the hold, which stands beside it.</summary>
internal sealed unsafe class EnbOwnVendor(EnbOwnDesk desk, Func<EnbVendorWindow?> find, Func<string> speaker) : EnbOwnItemWindow(desk)
{
    /// <summary>Its places: a ware by its slot; a kind by its place, or <see cref="Like"/>; the two headings; a button by its id in the client's window; the question, and its two answers.</summary>
    internal const int Row = 2, Kind = 3, Heading_ = 4, Press = 5, Question = 6, Answer = 7;
    internal const int Like = 100;
    private const int Rows = 8;

    private static readonly EnbRgb s_quiet = new(.65f, .7f, .82f);

    private readonly record struct State(EnbVendorWindow? Window, int Kind, int Kinds, int First, bool ByName, int Chosen, int Selling, int SellingId, int SellingCount, ulong Money, string? Asks, int Can);
    private readonly record struct Ware(int Item, int Slot, int Id, string Name, string Detail, string Price);

    private readonly List<Ware> _wares = [];
    private readonly List<string> _lines = [];
    private int[] _order = [];
    private int _ordered, _first;
    private State _state;
    private (int Slot, int Id) _pressedWare = (-1, -1);
    private object _about = new();

    public override string Name => "Vendor";
    protected override EnbInventoryWindow? Client => find();
    private EnbVendorWindow? Theirs => find() is { Open7C: true } window ? window : null;

    // The question is asked here, and the client's window of it is not seen.
    public override bool Replaces(nuint window) => base.Replaces(window) || Theirs is { Asks174: not 0 } theirs && theirs.QuestionKey == window;

    protected override void CloseTheirs() => Act(EnbVendorWindow.ExitId);

    private void Act(int id)
    {
        if (Theirs is not { } window) return;
        var sort = new EnbLocalInterfaceSort(window);
        try { window.OnAction(id); }
        finally { sort.Close(); }
    }

    protected override bool CanTake(in EnbOwnItem item) => false;
    protected override object? About => _about;

    protected override void Closed()
    {
        base.Closed();
        _first = 0;
    }

    // Escape is no to a question, and else closes the window, with the sound of the client's.
    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || Theirs is not { Asks174: not 0 } window) return base.Key(in e);
        window.AnswerQuestion(false);
        Dirty();
        return true;
    }

    // ---- what changed

    private static int Can(EnbVendorWindow window)
    {
        int can = 0;
        for (int id = EnbVendorWindow.BuyId; id <= EnbVendorWindow.SellAllId; id++) if (window.CanPress(id)) can |= 1 << id - EnbVendorWindow.BuyId;
        return can;
    }

    protected override bool HasChanged()
    {
        bool changed = LookAtItems();
        if (Theirs is not { } window)
        {
            _state = default;
            return true;
        }
        var hold = window.Hold;
        int selling = hold?.SelectedB4 ?? -1, sellingId = -1, sellingCount = 0;
        if (selling != -1) (sellingId, sellingCount) = (hold!.Items.Items54.GetItemId(selling), hold.Items.Items54.GetStackCount(selling));
        var tree = window.Client40?.GetSClient() is { } client ? client.PlayerTree12C0 : null;
        var state = new State(window, window.Kind13C, window.KindCount138, window.KindCount138 > 0 ? window.KindAt(0) : -1, window.IsByName, window.SelectedB4, selling, sellingId, sellingCount, EnbCargoWindow.CreditsOf(tree), window.AskedText, Can(window));
        // How many he has of a ware is counted from all he has.
        changed |= state != _state || hold is not null && hold.Items.IsNew18();
        if (state.Asks != _state.Asks) _about = new();
        _state = state;
        var order = window.Order;
        if (order.Length != _ordered || !order.SequenceEqual(_order.AsSpan(0, _ordered)))
        {
            if (_order.Length < order.Length) _order = new int[order.Length];
            order.CopyTo(_order);
            _ordered = order.Length;
            changed = true;
        }
        return changed;
    }

    private static string NameOf(EnbItemDefinition? item) => item is null ? "" : Encoding.Latin1.GetString(item.Name14.Span);
    private static string Number(ulong value) => value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>What one of it costs, behind <paramref name="before"/>; nothing while the server has not said it (the tree has its largest number then, which the original leaves out too).</summary>
    private static string Each(string before, ulong price) => price == ulong.MaxValue ? "" : before + Number(price) + " each";

    private string Owned(int id)
    {
        int count = 0, slots = 0;
        Theirs?.Client40?.GetSClient()?.CountOwned(id, out count, out slots);
        return slots >= 2 ? string.Create(CultureInfo.InvariantCulture, $"Owned: {count} in {slots} slots") : count >= 1 ? string.Create(CultureInfo.InvariantCulture, $"Owned: {count}") : "";
    }

    /// <summary>What is said of the thing that is chosen; null: nothing is.</summary>
    internal string? Chosen { get; private set; }
    /// <summary>What stands behind each ware.</summary>
    internal IEnumerable<string> Prices => _wares.Select(static w => w.Price);

    private void Read(EnbVendorWindow window)
    {
        _wares.Clear();
        for (int i = 0; i < _ordered; i++)
        {
            int slot = _order[i], item = -1;
            for (int n = 0; n < Items.Length && item < 0; n++) if (Items[n].Slot == slot) item = n;
            if (item < 0 || !Items[item].IsThere) continue;
            string owned = Owned(Items[item].Id), pile = Items[item].Item is { MaxStack50: > 1 } many ? string.Create(CultureInfo.InvariantCulture, $"{many.MaxStack50} per stack") : "";
            _wares.Add(new(item, slot, Items[item].Id, NameOf(Items[item].Item), owned.Length > 0 && pile.Length > 0 ? owned + ", " + pile : owned + pile, Each("", window.Items.Items54.GetPrice(slot))));
        }
    }

    // ---- how it looks

    protected override void Build()
    {
        if (Theirs is not { } window) return;
        Read(window);
        double u = Unit, text = Letters, small = Small, title = 16 * u, gap = Gap, pad = 12 * u, head = Head, button = 28 * u, rowHeight = Math.Round(46 * u), icon = rowHeight - Math.Round(6 * u), content = Math.Round(560 * u);
        double prices = Math.Round(Math.Max(Measure("999,999,999 each", text), Measure("Price", text)) + 16 * u);
        double height = pad + head + gap * 2 + head + gap + head + gap + Rows * rowHeight + gap * 2 + head + gap + button + pad, width = content + pad * 2;
        var at = PlaceAt(width, height, Desk.Size.Width * .5 - width - 40 * u, Desk.Size.Height * .14);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        string who = speaker();
        Text(Cut(who.Length > 0 ? "Trade: " + who : "Trade", content - head - GearRoom(head) - gap, title), new(x, y, content - head - GearRoom(head) - gap, head), Title, title);
        Cross(new(at.X + width - pad - head, y, head, head), 1, "Close the trade");
        y += head + gap * 2;

        bool asks = _state.Asks is not null;
        double next = x;
        void Tab(int index, string label, bool on, string tip)
        {
            var tab = new EnbUiRect(Snap(next), y, Math.Round(Measure(label, text) + 20 * u), head);
            bool hot = Hover == (Kind, index);
            Place(Kind, index, tab, tip);
            if (on) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), tab);
            else if (hot) Picture(EnbModernIcons.Fill(new(.6f, .75f, 1), 30), tab);
            double thin = Math.Max(1, Math.Round(2 * u));
            if (on) Picture(EnbModernIcons.Fill(Title, 220), new(tab.X, tab.Bottom - thin, tab.Width, thin));
            Text(label, tab, on || hot ? Title : new(.8f, .84f, .92f), text, 1);
            next += tab.Width + gap;
        }

        for (int i = 0; i < window.KindCount138; i++) Tab(i, EnbVendorList.CategoryNames[window.KindAt(i)], window.Kind13C == i, "Show this kind of ware");
        Tab(Like, "Compare", window.Kind13C == EnbVendorWindow.Comparing, EnbOwnWords.Tip("UI_TRADE", "COMPARE") is { Length: > 0 } words ? words : "Show wares like the ones you own");
        y += head + gap;

        double nameX = x + icon + 10 * u, wide = content - BarRoom, names = wide - (nameX - x) - prices;
        void Over(int index, string label, EnbUiRect area, bool sorted, string tip)
        {
            Place(Heading_, index, area, tip);
            Text(label, new(area.X, area.Y, area.Width - 8 * u, area.Height), Hover == (Heading_, index) ? Hot : sorted ? Title : new(.7f, .75f, .85f), text, index == 0 ? 0 : 2);
        }

        Over(0, "Name", new(nameX, y, names, head), window.IsByName, window.IsByName ? "Sorted by name" : "Sort by name");
        Over(1, "Price", new(x + wide - prices, y, prices, head), !window.IsByName, window.IsByName ? "Sort by price" : "Sorted by price, lowest first");
        y += head + gap;

        var list = new EnbUiRect(x, y, content, Rows * rowHeight);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        _first = Math.Clamp(_first, 0, Math.Max(0, _wares.Count - Rows));
        if (_wares.Count == 0) Text(window.Kind13C == EnbVendorWindow.Comparing ? "Nothing here is like what you own." : "Nothing for sale here.", new(x + 10 * u, y, content - 20 * u, rowHeight), new(.75f, .8f, .92f), text);
        for (int n = 0; n < Rows && _first + n < _wares.Count; n++)
        {
            var ware = _wares[_first + n];
            var row = new EnbUiRect(x, Snap(y + n * rowHeight), wide, rowHeight);
            Place(Row, ware.Slot, row, ware.Name + "\nClick to choose it, then Buy\nControl-click buys one, Shift-click a stack");
            var band = new EnbUiRect(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height);
            bool chosen = ware.Slot == window.SelectedB4;
            if ((_first + n) % 2 == 1) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), band);
            if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), band);
            DropLight(ware.Item, band, row);
            if (Hover == (Row, ware.Slot) || Hover == (ItemSlot, ware.Item)) Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * Desk.Scale), (int)Math.Round(row.Height * Desk.Scale)), row);
            Slot(ware.Item, new(Snap(x + 4 * u), Snap(row.Y + (rowHeight - icon) / 2), icon, icon), false, light: false);
            bool two = ware.Detail.Length > 0;
            Text(Cut(ware.Name, names - 8 * u, text), new(nameX, two ? row.Y + 2 * u : row.Y, names - 8 * u, two ? rowHeight / 2 : rowHeight), chosen ? Title : Plain, text);
            if (two) Text(Cut(ware.Detail, names - 8 * u, small), new(nameX, row.Y + rowHeight / 2, names - 8 * u, rowHeight / 2 - 2 * u), s_quiet, small);
            Text(ware.Price, new(x + wide - prices, row.Y, prices - 8 * u, rowHeight), new(.85f, .88f, .95f), text, 2);
        }
        ScrollBar(0, list, _wares.Count, Rows, _first);
        y += Rows * rowHeight + gap * 2;

        // What is chosen, here or in the hold, and what it costs or brings.
        bool buys = window.SelectedB4 != -1 && window.Items.Items54.FindItem(window.SelectedB4, false) is not null, sells = !buys && _state.SellingId is not (-1 or -2);
        string? choice = buys ? "Buy " + NameOf(window.Items.Items54.FindItem(window.SelectedB4, false)) + Each(": ", window.Items.Items54.GetPrice(window.SelectedB4))
            : sells ? "Sell " + NameOf(window.Hold!.Items.Items54.FindItem(_state.Selling, false)) + Each(": ", window.Hold.Items.Items54.GetPrice(_state.Selling)) : null;
        Chosen = choice;
        Text(Cut(choice ?? "Choose a ware to buy, or an item in your inventory to sell.", content, text), new(x, y, content, head), choice is null ? s_quiet : Plain, text);
        y += head + gap;
        Text("Credits: " + Number(_state.Money), new(x, y, content / 2, button), Title, text);
        double right = at.X + width - pad;
        void Do(int id, string label, string tip)
        {
            double wider = Math.Round(Math.Max(96 * u, Measure(label, text) + 28 * u));
            right -= wider;
            Button(Press, id, label, new(right, y, wider, button), text, tip, !asks && window.CanPress(id));
            right -= gap * 2;
        }

        if (buys)
        {
            Do(EnbVendorWindow.BuyPileId, "Buy stack", "Buy a full stack");
            Do(EnbVendorWindow.BuyId, "Buy", "Buy one");
        }
        if (sells)
        {
            if (_state.SellingCount > 1 && window.Hold!.Items.Items54.FindItem(_state.Selling, false) is { MaxStack50: > 1 }) Do(EnbVendorWindow.SellAllId, "Sell stack", "Sell the whole stack");
            Do(EnbVendorWindow.SellId, "Sell", "Sell one");
        }
        if (_state.Asks is { } question) Ask(question);
    }

    // The client's question, over the window, which takes no click until it is answered.
    private void Ask(string question)
    {
        double u = Unit, text = Letters, gap = Gap, pad = 14 * u, line = Math.Round(20 * u), button = 28 * u, width = Math.Round(420 * u), inner = width - pad * 2;
        Wrap(question, inner, text, _lines);
        double height = pad + _lines.Count * line + gap * 4 + button + pad, x = Snap(Bounds.X + (Bounds.Width - width) / 2), y = Snap(Bounds.Y + (Bounds.Height - height) / 2);
        Place(Question, 0, Bounds);
        Frame(EnbOwnFrameKind.Window, new(x, y, width, height), Question, 1);
        for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(x + pad, y + pad + i * line, inner, line), Plain, text, 1);
        double low = y + pad + _lines.Count * line + gap * 4, wide = Math.Round(Math.Max(96 * u, Measure("Yes", text) + 28 * u));
        Button(Answer, 0, "Yes", new(x + width / 2 - gap - wide, low, wide, button), text, "Go ahead");
        Button(Answer, 1, "No", new(x + width / 2 + gap, low, wide, button), text, "Cancel");
    }

    // The wheel can have taken the ware away from under the mouse.
    private bool IsShown(int part, int index)
    {
        if (part is not (Row or ItemSlot)) return true;
        for (int i = 0; i < Hits.Count; i++) if ((Hits[i].Part, Hits[i].Index) == (part, index)) return true;
        return false;
    }

    protected override string? Says(int part, int index) => IsShown(part, index) ? base.Says(part, index) : "";
    protected override EnbTooltipCard? CardOf(int part, int index) => IsShown(part, index) ? base.CardOf(part, index) : null;

    // ---- what a click does

    /// <summary>The slot of the hold that is to be sold, for the hold's window: -1 none, null without a vendor.</summary>
    internal int? ToSell => Theirs is { } window ? window.Hold?.SelectedB4 ?? -1 : null;

    /// <summary>A click in the hold.</summary>
    internal void ChooseToSell(int slot)
    {
        if (Theirs is not { Asks174: 0 } window || window.Hold is not { } hold) return;
        window.ChooseNoWare();
        hold.ChooseSlot(slot);
        Dirty();
    }

    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Row or ListPart) _first = Math.Max(0, _first - 3 * by);
    }

    protected override void Down(int part, int index, bool right)
    {
        base.Down(part, index, right);
        int slot = part == Row ? index : part == ItemSlot && (uint)index < (uint)Items.Length ? Items[index].Slot : -1;
        _pressedWare = slot == -1 || Theirs is not { } window ? (-1, -1) : (slot, window.Items.Items54.GetItemId(slot));
    }

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (Theirs is not { } window) return;
        if (part is Row or ItemSlot)
        {
            // Another ware can have come to that slot since the press.
            var (slot, id) = _pressedWare;
            if (slot == -1 || id is -1 or -2 || window.Items.Items54.GetItemId(slot) != id) return;
            if (right)
            {
                if (part == ItemSlot) ClickedItem(index, true);
                else Choose(window, slot);
                return;
            }
            Choose(window, slot);
            // One with Ctrl, a pile with Shift, and nothing is asked.
            if ((PressFlags & 0x300) != 0) window.QuickMove(slot, EnbInventoryWindow.PressedWith(PressFlags), false);
            return;
        }
        if (right) return;
        switch (part)
        {
            // With other wares nothing is chosen any more, in the hold neither.
            case Kind:
                if (index != Like || window.Kind13C != EnbVendorWindow.Comparing) window.Hold?.Unchoose();
                Act(index == Like ? EnbVendorWindow.CompareId : EnbVendorWindow.FirstKindId + index);
                break;
            case Heading_:
                if (window.IsByName != (index == 0))
                {
                    window.Hold?.Unchoose();
                    Act(EnbVendorWindow.SortId);
                }
                _first = 0;
                break;
            case Press:
                // The client asks about the ware on one of its five places, and its list may have turned since.
                if (index == EnbVendorWindow.BuyPileId) window.ChooseWare(window.SelectedB4);
                Act(index);
                break;
            case Answer:
                window.AnswerQuestion(index == 0);
                if (window.Asks174 != 0) Desk.Sound?.Invoke("Roll_Select02b.wav"); // the next question, about the loss
                break;
        }
    }

    // Either something is bought or something is sold.
    private static void Choose(EnbVendorWindow window, int slot)
    {
        window.Hold?.Unchoose();
        window.ChooseWare(slot);
    }
}
