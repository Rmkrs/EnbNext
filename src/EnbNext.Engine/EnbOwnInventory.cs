using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the hold in the Modern UI on the ported client: every slot at once, a line to search in, the kinds, the sort, the credits. The client's own hold (<see cref="EnbCargoWindow"/>) stays open behind it and is not
/// seen: it sorts, keeps the kind that is chosen in the options, and sends what is moved.</summary>
internal sealed unsafe class EnbOwnInventory : EnbOwnStock
{
    /// <summary>Its places: the two buttons, the list of the kinds, a kind of it.</summary>
    internal const int KindButton = 2, SortButton = 3, KindList = 4, Kind = 5;
    private const int ListRows = 14;

    private static readonly EnbRgb s_chosen = new(1, 1, .3f), s_quiet = new(.7f, .75f, .85f), s_full = new(1, .55f, .4f);

    /// <summary>All of what it shows beside its slots.</summary>
    private readonly record struct State(EnbCargoWindow? Hold, int Kind, int Sort, ulong Credits, int Debt, EnbUiRect? Anchor, int ToSell);

    private readonly Func<EnbCargoWindow?> _hold;
    private readonly EnbOwnTextBox _search;
    private State _state;
    private bool _kinds;

    public EnbOwnInventory(EnbOwnDesk desk, Func<EnbCargoWindow?> hold) : base(desk)
    {
        _hold = hold;
        _search = MakeLine(32);
        // Escape clears it, Enter and Tab keep it; the keys go to the game again.
        _search.OtherKey = key =>
        {
            if (key is not (EnbInventoryKeys.Enter or EnbInventoryKeys.Escape or EnbInventoryKeys.Tab)) return;
            if (key == EnbInventoryKeys.Escape) _search.Editor.Text = "";
            Desk.Type(null);
            Dirty();
        };
    }

    public override string Name => "Inventory";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernInventory;
    protected override EnbInventoryWindow? Client => _hold();

    /// <summary>The slot whose item the vendor is asked about, -1 none; null while no vendor is there. Its window says it.</summary>
    public Func<int?>? ToSell;

    /// <summary>A click on an item while the vendor is there.</summary>
    public Action<int>? ChosenToSell;

    internal string SearchText => _search.Text;
    internal bool KindsOpen => _kinds;

    // ---- open and closed

    protected override void CloseTheirs() => _hold()!.CloseByPlayer();

    protected override void Closed()
    {
        base.Closed();
        _kinds = false;
    }

    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || !_kinds) return base.Key(in e);
        _kinds = false;
        Dirty();
        return true;
    }

    // ---- what changed

    protected override bool HasChanged()
    {
        var hold = _hold();
        var tree = hold?.Client40?.GetSClient() is { } client ? client.PlayerTree12C0 : null;
        var state = new State(hold, hold?.FilterEC?.SelectedE0 ?? 0, hold?.SortF4 ?? 0, EnbCargoWindow.CreditsOf(tree), EnbPlayerSheetWindow.DebtOf(tree), IsPlaced ? null : Desk.ButtonsAt?.Invoke(), ToSell?.Invoke() ?? -1);
        bool changed = state != _state;
        _state = state;
        return LookAtItems() | LookAtRows() | changed;
    }

    // ---- how it looks

    /// <summary>How large its parts are for the slots the ship has; the equipment has slots of the same size.</summary>
    internal readonly record struct Sizes(int Columns, int Rows, double Slot, double Content, double KindWidth, double SortWidth);

    internal static string KindLabel(int kind) => kind <= 0 || kind >= EnbItemInformation.Filters.Length ? "All items" : EnbItemInformation.Filters[kind];

    internal static string SortLabel(EnbCargoWindow? hold, int way)
    {
        string name = hold?.NameOfSort(way) ?? "";
        return name.Length > 0 ? "Sort: " + char.ToUpperInvariant(name[0]) + name[1..] : "Sort";
    }

    /// <summary>How many slots the hold has, also while it is closed.</summary>
    internal int SlotCount => _hold() is { Data98: EnbInventoryData data } ? data.GetSlotCount() : 0;

    internal Sizes Measured()
    {
        int count = Math.Max(SlotCount, 1);
        // About 1.6 times as wide as high: 28 slots are 7 x 4, 40 are 8 x 5.
        int columns = Math.Clamp((int)Math.Ceiling(Math.Sqrt(count * 1.6)), 5, 10), rows = (count + columns - 1) / columns;
        double u = Unit, text = 14 * u, gap = 4 * u, room = 24 * u;
        // Each width is that of the widest text it can have, so nothing moves when something else is chosen.
        double kind = 0, sort = 0;
        for (int i = 0; i < EnbItemInformation.Filters.Length; i++) kind = Math.Max(kind, Measure(KindLabel(i), text));
        for (int way = 0; way < 3; way++) sort = Math.Max(sort, Measure(SortLabel(_hold(), way), text));
        kind += room;
        sort += room;
        double foot = Measure("Credits: 9,999,999,999", text) + Measure(EnbModernMeasures.DebtLine(999_999), text) + Measure("99 / 99 slots", text) + 48 * u;
        double content = Math.Max(Math.Max(columns * 46 * u + (columns - 1) * gap, 140 * u + kind + sort + gap * 2), foot);
        double slot = Math.Floor((content - (columns - 1) * gap) / columns);
        return new(columns, rows, slot, columns * slot + (columns - 1) * gap, kind, sort);
    }

    protected override EnbUiRect AsDragged(EnbUiRect slot) => IsList ? slot with { Width = Measured().Slot, Height = Measured().Slot } : slot;
    protected override bool IsChosen(in EnbOwnItem item) => item.Slot == _state.ToSell;

    protected override (int Kind, string Search) LookedFor => (_state.Kind, _search.Text.Trim());

    protected override bool Matches(EnbItemDefinition? item)
    {
        if (item is null) return true;
        if (_state.Kind > 0 && !EnbOwnRings.Is(item, _state.Kind)) return false;
        string search = _search.Text.Trim();
        return search.Length == 0 || Encoding.Latin1.GetString(item.Name14.Span).Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    protected override void Build()
    {
        var sizes = Measured();
        double u = Unit, text = 14 * u, gap = 4 * u, pad = 10 * u, row = 24 * u, slot = sizes.Slot, content = IsList ? ListRoom(sizes.Content) : sizes.Content;
        double grid = IsList ? row + 2 * u + ListRows * LineHeight : sizes.Rows * slot + (sizes.Rows - 1) * gap;
        double width = content + pad * 2, height = pad * 2 + row * 3 + gap * 3 + grid;
        // At the right, right over the row of small buttons.
        double right = _state.Anchor is { Width: > 0 } a ? a.Right : Desk.Size.Width - 12 * u, bottom = _state.Anchor is { Height: > 0 } b ? b.Y - 10 * u : Desk.Size.Height - 60 * u;
        var at = PlaceAt(width, height, right - width, bottom - height);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text("Inventory", new(x, y, content - row, row), Title, 16 * u);
        Cross(new(at.X + width - pad - row, y, row, row));
        ViewSwitch(new(x, y, content - row - GearRoom(row) - gap * 2, row), text);
        y += row + gap;
        double searchWidth = content - sizes.KindWidth - gap - (IsList ? 0 : sizes.SortWidth + gap);
        SearchBox(_search, new(x, y, searchWidth, row), text, "Search", "Search cargo by name");
        var kinds = new EnbUiRect(x + searchWidth + gap, y, sizes.KindWidth, row);
        Button(KindButton, 0, KindLabel(_state.Kind), kinds, text, "Show one kind of item");
        if (!IsList) Button(SortButton, 0, SortLabel(_state.Hold, _state.Sort), new(kinds.Right + gap, y, sizes.SortWidth, row), text, HasLock ? LockedTip : "Left-click to change the cargo sort.\nRight-click to reverse the sort order.", !HasLock);
        y += row + gap;
        int used = 0;
        for (int i = 0; i < Items.Length; i++)
        {
            if (Items[i].IsThere) used++;
            if (IsList) continue;
            var place = new EnbUiRect(Snap(x + i % sizes.Columns * (slot + gap)), Snap(y + i / sizes.Columns * (slot + gap)), slot, slot);
            Slot(i, place, !Matches(Items[i].Item), Items[i].IsThere && Items[i].Slot == _state.ToSell);
        }
        if (IsList) ShowRows(x, y, content, ListRows, text);
        y += grid + gap;
        var foot = new EnbUiRect(x, y, content, row);
        Text("Credits: " + _state.Credits.ToString("N0", CultureInfo.InvariantCulture), foot, Plain, text);
        if (_state.Debt > 0) Text(EnbModernMeasures.DebtLine(_state.Debt), foot, s_full, text, 1);
        Text(string.Create(CultureInfo.InvariantCulture, $"{used} / {Items.Length} slots"), foot, used >= Items.Length && Items.Length > 0 ? s_full : s_quiet, text, 2);
        if (_kinds) Kinds(kinds, text, gap);
    }

    // As wide as its button, which has room for the longest name.
    private void Kinds(EnbUiRect button, double text, double gap)
    {
        double u = Unit, line = 22 * u;
        var list = new EnbUiRect(button.X, button.Bottom + gap, button.Width, EnbItemInformation.Filters.Length * line + gap * 2);
        Frame(EnbOwnFrameKind.Window, list, KindList);
        // Under all the words, whose letters may reach into the next line.
        if (Hover.Part == Kind) Frame(EnbOwnFrameKind.Option, new(list.X + 2 * u, list.Y + gap + Hover.Index * line, list.Width - 4 * u, line));
        for (int i = 0; i < EnbItemInformation.Filters.Length; i++)
        {
            var r = new EnbUiRect(list.X + 2 * u, list.Y + gap + i * line, list.Width - 4 * u, line);
            Place(Kind, i, r);
            Text(EnbItemInformation.Filters[i], new(r.X + 10 * u, r.Y, r.Width, r.Height), Hover == (Kind, i) || _state.Kind == i ? s_chosen : Plain, text);
        }
    }

    // ---- what a click does

    protected override void Scroll(int bar, int first) => ScrollRows(first);

    protected override void Wheel(int part, int index, int by)
    {
        if (IsList && part is not (Nothing or KindButton or KindList or Kind)) TurnRows(by);
    }

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (part == ItemSlot && ClickedItem(index, right)) return;
        if (part == SortButton)
        {
            _hold()?.SortBy(right);
            return;
        }
        if (right) return;
        if (ClickedList(part, index))
        {
            _kinds = false;
            return;
        }
        switch (part)
        {
            case KindButton:
                _kinds = !_kinds;
                Desk.Sound?.Invoke("TextClick03.wav");
                break;
            case Kind:
                _hold()?.FilterEC?.Select(index); // which is heard
                _kinds = false;
                break;
            case KindList: break;
            case ItemSlot when ToSell?.Invoke() is not null && IsSame(index):
                ChosenToSell?.Invoke(Items[index].Slot);
                Desk.Sound?.Invoke("fontclick.wav");
                break;
            default:
                _kinds = false;
                break;
        }
    }
}
