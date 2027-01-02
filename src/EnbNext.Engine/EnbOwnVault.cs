using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the vault in the Modern UI on the ported client: its slots a few rows at a time, a line to search in, the kinds, the sort. The client's own vault (<see cref="EnbVaultWindow"/>) stays open behind it: it sorts, keeps the kind
/// that is chosen in the options, and sends what is moved. The hold opens beside it, and closes with it when it was closed before. In space it is only looked at: nothing is dragged and nothing sorted on the server, and the hold stays as it is.</summary>
internal sealed unsafe class EnbOwnVault : EnbOwnStock
{
    /// <summary>Its places: the two buttons, the list of the kinds, a kind of it, the ground under the slots.</summary>
    internal const int KindButton = 2, SortButton = 3, KindList = 4, Kind = 5, Ground = 6;
    private const int MostRows = 6, ListRows = 16;

    private static readonly EnbRgb s_chosen = new(1, 1, .3f), s_quiet = new(.7f, .75f, .85f), s_full = new(1, .55f, .4f);

    private readonly record struct State(EnbVaultWindow? Vault, int Kind, int Sort, EnbUiRect? Hold, bool Looks);

    private readonly Func<EnbPlayerWindows?> _windows;
    private readonly EnbOwnInventory _hold;
    private readonly EnbOwnTextBox _search;
    private State _state;
    private bool _kinds, _stands, _openedHold;
    private int _first, _shownFrom, _shownTo;
    // Where the hold stands, or stood when it was closed beside it: the vault does not move then.
    private EnbUiRect? _beside;

    public EnbOwnVault(EnbOwnDesk desk, Func<EnbPlayerWindows?> windows, EnbOwnInventory hold) : base(desk)
    {
        (_windows, _hold) = (windows, hold);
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

    public override string Name => "Vault";
    private EnbVaultWindow? Theirs => _windows()?.VaultA0;
    protected override EnbInventoryWindow? Client => Theirs;
    internal string SearchText => _search.Text;
    internal bool KindsOpen => _kinds;
    private bool OnlyLooks => Theirs is { IsOnlyLookedAt: true };

    // ---- open and closed

    protected override void CloseTheirs() => _windows()!.Close(EnbPlayerWindows.Vault, true);
    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    protected override void Closed()
    {
        base.Closed();
        if (_openedHold && _windows() is { } windows) windows.Close(EnbPlayerWindows.Cargo, true);
        (_kinds, _stands, _openedHold, _first, _beside) = (false, false, false, 0, null);
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || !_kinds) return base.Key(in e);
        _kinds = false;
        Dirty();
        return true;
    }

    // ---- what changed

    // Where the player's layout has it.
    private EnbUiRect PlaceOfHold => Desk.Layout is { } layout ? layout.Placement(_hold.AsAWhole).Apply(_hold.Bounds, Desk.Size) : _hold.Bounds;

    protected override bool HasChanged()
    {
        if (!_stands)
        {
            _stands = true;
            _openedHold = !OnlyLooks && _windows() is { } windows && !windows.IsOpen(EnbPlayerWindows.Cargo) && windows.Open(EnbPlayerWindows.Cargo);
        }
        if (_hold.IsOpen) _beside = PlaceOfHold;
        var vault = Theirs;
        var state = new State(vault, vault?.FilterE0?.SelectedE0 ?? 0, vault?.SortE4 ?? 0, IsPlaced ? null : _beside, OnlyLooks);
        bool changed = state != _state;
        _state = state;
        return LookAtItems() | LookAtRows() | changed;
    }

    // ---- how it looks

    protected override EnbUiRect AsDragged(EnbUiRect slot) => IsList ? slot with { Width = _hold.Measured().Slot, Height = _hold.Measured().Slot } : slot;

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
        // Slots of the size the hold has.
        bool sorts = !IsList && !_state.Looks;
        var sizes = _hold.Measured();
        double u = Unit, text = 14 * u, gap = 4 * u, pad = 10 * u, row = 24 * u, slot = sizes.Slot;
        int columns = Math.Max(1, (int)((sizes.Content + gap) / (slot + gap))), all = Math.Max(1, (Items.Length + columns - 1) / columns), rows = Math.Min(MostRows, all);
        _first = Math.Clamp(_first, 0, Math.Max(0, all - rows));
        double full = IsList ? ListRoom(sizes.Content) : sizes.Content + (all > rows ? BarRoom : 0), high = IsList ? row + 2 * u + ListRows * LineHeight : rows * slot + (rows - 1) * gap, width = full + pad * 2, height = pad * 2 + row * 3 + gap * 3 + high;
        var at = _state.Hold is { } hold ? PlaceAt(width, height, hold.X - width - 10 * u, hold.Bottom - height) : PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .5);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text(_state.Looks ? "Vault (view only)" : "Vault", new(x, y, full - row, row), Title, 16 * u);
        Cross(new(at.X + width - pad - row, y, row, row));
        ViewSwitch(new(x, y, full - row - GearRoom(row) - gap * 2, row), text);
        y += row + gap;
        double searchWidth = full - sizes.KindWidth - gap - (sorts ? sizes.SortWidth + gap : 0);
        SearchBox(_search, new(x, y, searchWidth, row), text, "Search", "Search the vault by name");
        var kinds = new EnbUiRect(x + searchWidth + gap, y, sizes.KindWidth, row);
        Button(KindButton, 0, EnbOwnInventory.KindLabel(_state.Kind), kinds, text, "Show one kind of item");
        if (sorts) Button(SortButton, 0, EnbOwnInventory.SortLabel(_windows()?.Cargo9C, _state.Sort), new(kinds.Right + gap, y, sizes.SortWidth, row), text, HasLock ? LockedTip : "Left-click to change the vault sort.\nRight-click to reverse the sort order.", !HasLock);
        y += row + gap;
        int used = 0;
        foreach (ref readonly var item in Items) if (item.IsThere) used++;
        var grid = new EnbUiRect(x, y, full, high);
        if (IsList) ShowRows(x, y, full, ListRows, text);
        else Place(Ground, 0, grid);
        (_shownFrom, _shownTo) = (_first * columns, (_first + rows) * columns);
        for (int n = 0, first = _shownFrom; !IsList && n < rows * columns && first + n < Items.Length; n++)
            Slot(first + n, new(Snap(x + n % columns * (slot + gap)), Snap(y + n / columns * (slot + gap)), slot, slot), !Matches(Items[first + n].Item));
        if (!IsList) ScrollBar(0, grid, all, rows, _first);
        y += grid.Height + gap;
        if (Items.Length == 0) Text("Waiting for your vault from the server.", grid, s_quiet, text, 1);
        else Text(string.Create(CultureInfo.InvariantCulture, $"{used} / {Items.Length} slots"), new(x, y, full, row), used >= Items.Length && Items.Length > 0 ? s_full : s_quiet, text, 2);
        if (_kinds) Kinds(kinds, text, gap);
    }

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

    // The wheel can have taken the slot away from under the mouse.
    private bool IsShown(int part, int index) => IsList || part != ItemSlot || index >= _shownFrom && index < _shownTo;
    protected override string? Says(int part, int index) => IsShown(part, index) ? base.Says(part, index) : "";
    protected override EnbTooltipCard? CardOf(int part, int index) => IsShown(part, index) ? base.CardOf(part, index) : null;

    // ---- what a click does

    protected override void Scroll(int bar, int first)
    {
        if (IsList) ScrollRows(first);
        else _first = first;
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Nothing or KindButton or KindList or Kind) return;
        if (IsList) TurnRows(by);
        else _first = Math.Max(0, _first - by);
    }

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (part == ItemSlot && ClickedItem(index, right)) return;
        if (part == SortButton)
        {
            Theirs?.SortBy(right);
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
                Theirs?.FilterE0?.Select(index); // which is heard
                _kinds = false;
                break;
            case KindList: break;
            default:
                _kinds = false;
                break;
        }
    }
}
