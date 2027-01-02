using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the hold and the vault of the Modern UI can show their slots as a list too: a row for each, those with an item in the order of one of the columns, the empty ones below them in their own. The order is only that of the list; what lies in which slot stays as it is. As long as the mouse is on the rows they stay where they are, whatever comes into the slots, so a second click on the same spot is for the same slot. A row is the place of its slot
/// (<see cref="EnbOwnItemWindow.ItemSlot"/>), so the mouse does on it what it does on the slot.</summary>
internal abstract unsafe class EnbOwnStock(EnbOwnDesk desk) : EnbOwnItemWindow(desk)
{
    /// <summary>The button between slots and list, and the heading of a column.</summary>
    internal const int ViewButton = 10, Column = 11;

    /// <summary>The columns by their number.</summary>
    internal const int ByName = 0, ByLevel = 1, ByQuality = 2, ByStructure = 3, ByCount = 4, ByCategory = 5;
    private static readonly string[] s_columns = ["Name", "Level", "Quality", "Structure", "Quantity", "Category"];

    private const double ListWidth = 730, LeastName = 140;

    // What stands in a row, and its place among the others: the items, those nobody has told of yet, the empty slots; then those that are not looked for, which are left out.
    private const int LeftOut = 3;
    private readonly record struct Row(int Index, int Group, string Name, int Level, float Quality, float Structure, int Count, string Category);

    private readonly List<Row> _rows = [];
    private readonly double[] _widths = new double[s_columns.Length];
    private readonly List<int> _shown = [], _order = [];
    // By what the rows were put in order last; no slots: not yet.
    private (int By, bool Down, int Kind, string Search, int Slots) _ordered;
    private EnbUiRect _rowsAt;
    private bool _onRows;
    private int _by, _firstRow;
    private bool _down;

    /// <summary>It shows the list.</summary>
    internal bool IsList { get; private set; }

    /// <summary>The view, the column it is in the order of, and whether that is turned round.</summary>
    internal (bool IsList, int By, bool Down) View => (IsList, _by, _down);

    /// <summary>The player has chosen another view or order.</summary>
    internal Action? ViewChanged;

    /// <summary>As it was kept.</summary>
    internal void Restore((bool IsList, int By, bool Down) view)
    {
        (IsList, _by, _down) = (view.IsList, view.By is >= ByName and <= ByCategory ? view.By : ByName, view.Down);
        _ordered = default;
        Dirty();
    }

    /// <summary>How wide the list is: two of them stand side by side on the screen when there is room, and it is not narrower than the icons are.</summary>
    protected double ListRoom(double icons) => Math.Max(icons, Math.Floor(Math.Min(ListWidth * Unit, (Desk.Size.Width - 24 * Unit) / 2 - 26 * Unit)));

    /// <summary>A slot of it is locked: then the server is not asked to sort.</summary>
    protected bool HasLock
    {
        get
        {
            foreach (ref readonly var item in Items) if (item.IsLocked) return true;
            return false;
        }
    }

    protected const string LockedTip = "Not while a slot is locked.";

    /// <summary>It is one of those that are looked for.</summary>
    protected abstract bool Matches(EnbItemDefinition? item);

    /// <summary>The kind and the words that are looked for.</summary>
    protected abstract (int Kind, string Search) LookedFor { get; }

    /// <summary>The vendor is asked about it.</summary>
    protected virtual bool IsChosen(in EnbOwnItem item) => false;

    protected double LineHeight => Math.Round(26 * Unit);

    // ---- what is in it

    private void ReadRows()
    {
        _rows.Clear();
        for (int i = 0; i < Items.Length; i++) _rows.Add(Read(i));
    }

    private Row Read(int i)
    {
        var item = Items[i];
        if (item.Item is not { } kind) return new(i, item.IsThere ? 1 : 2, "", 0, -1, -1, 0, "");
        float quality = -1, structure = -1;
        if (item.Owner?.Data98 is EnbInventoryData data)
        {
            quality = data.Items54.GetQuality(item.Slot);
            if (quality != -1) structure = data.Items54.GetStructure(item.Slot);
        }
        return new(i, Matches(kind) ? 0 : LeftOut, Encoding.Latin1.GetString(kind.Name14.Span), kind.TechLevel48, quality, structure, kind.MaxStack50 > 1 ? item.Count : 0, EnbItemInformation.TypeName((uint)kind.Subcategory08));
    }

    // Anew, or as they stood, with what is in the slots now.
    private void PutInOrder()
    {
        var (kind, search) = LookedFor;
        var by = (_by, _down, kind, search, _rows.Count);
        if (!_onRows || by != _ordered)
        {
            _ordered = by;
            _rows.RemoveAll(static r => r.Group == LeftOut);
            _rows.Sort(Order);
            _order.Clear();
            foreach (var row in _rows) _order.Add(row.Index);
            return;
        }
        // A slot that had no row and is to have one now gets it below the others.
        foreach (var row in _rows) if (row.Group != LeftOut && !_order.Contains(row.Index)) _order.Add(row.Index);
        var now = _rows.ToArray();
        _rows.Clear();
        foreach (int index in _order) _rows.Add(now[index] with { Group = now[index].Group == LeftOut ? 0 : now[index].Group });
    }

    // What has nothing in that column comes last in both orders; what is alike there by its name, then by its slot.
    private int Order(Row a, Row b)
    {
        if (a.Group != b.Group) return a.Group.CompareTo(b.Group);
        if (a.Group != 0) return a.Index.CompareTo(b.Index);
        int last = _by switch
        {
            ByLevel => (a.Level <= 0).CompareTo(b.Level <= 0),
            ByQuality => (a.Quality < 0).CompareTo(b.Quality < 0),
            ByStructure => (a.Structure < 0).CompareTo(b.Structure < 0),
            ByCount => (a.Count <= 0).CompareTo(b.Count <= 0),
            _ => 0,
        };
        if (last != 0) return last;
        int way = _by switch
        {
            ByLevel => a.Level.CompareTo(b.Level),
            ByQuality => a.Quality.CompareTo(b.Quality),
            ByStructure => a.Structure.CompareTo(b.Structure),
            ByCount => a.Count.CompareTo(b.Count),
            ByCategory => string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase),
            _ => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase),
        };
        if (way != 0) return _down ? -way : way;
        way = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        return way != 0 ? way : a.Index.CompareTo(b.Index);
    }

    /// <summary>Once a frame: the mouse came onto the rows or left them, which puts them in order again.</summary>
    protected bool LookAtRows()
    {
        bool was = _onRows;
        _onRows = IsList && IsOpen && _rowsAt.Contains(Inside(Desk.Pointer)); // also under another window, which can go again without the mouse
        return was && !_onRows;
    }

    // ---- how it looks

    protected void ViewSwitch(EnbUiRect title, double text)
    {
        double wide = Math.Round(Math.Max(Measure("List", text), Measure("Icons", text)) + 20 * Unit);
        Button(ViewButton, 0, IsList ? "Icons" : "List", new(title.Right - wide, title.Y, wide, title.Height), text, IsList ? "Show the items as icons" : "Show the items as a list");
    }

    private static string Percent(float value) => value < 0 ? "" : (value * 100).ToString("F0", CultureInfo.InvariantCulture) + "%";

    /// <summary>The headings and that many rows, at this place.</summary>
    protected void ShowRows(double x, double y, double width, int rows, double text)
    {
        ReadRows();
        double u = Unit, head = 24 * u, rowHeight = LineHeight, icon = rowHeight - Math.Round(2 * u), room = Math.Round(8 * u), arrow = Math.Round(12 * u), wide = width - BarRoom;
        // Each as wide as the longest it has, also of those that are left out, so nothing moves with the search; the name has the rest.
        for (int i = ByLevel; i < s_columns.Length; i++) _widths[i] = Measure(s_columns[i], text) + arrow + room * 2;
        foreach (var row in _rows)
        {
            _widths[ByCount] = Math.Max(_widths[ByCount], Measure(row.Count.ToString(CultureInfo.InvariantCulture), text) + room * 2);
            _widths[ByCategory] = Math.Max(_widths[ByCategory], Measure(row.Category, text) + room * 2);
        }
        PutInOrder();
        // Without room for the name the last column goes, then the one of the structure.
        double nameX = x + icon + Math.Round(8 * u), left = x + wide - nameX;
        for (int i = ByLevel; i < s_columns.Length; i++) left -= _widths[i];
        foreach (int column in (ReadOnlySpan<int>)[ByCategory, ByStructure])
        {
            if (left >= LeastName * u) break;
            left += _widths[column];
            _widths[column] = 0;
        }
        _widths[ByName] = Math.Max(0, left);

        double at = nameX;
        for (int i = 0; i < s_columns.Length; i++)
        {
            if (_widths[i] > 0) ShowHeading(i, new(at, y, _widths[i], head), text, arrow, room);
            at += _widths[i];
        }
        y += head + 2 * u;

        var list = _rowsAt = new EnbUiRect(x, y, width, rows * rowHeight);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        _firstRow = Math.Clamp(_firstRow, 0, Math.Max(0, _rows.Count - rows));
        bool moved = false;
        for (int n = 0; n < rows; n++)
        {
            int index = _firstRow + n < _rows.Count ? _rows[_firstRow + n].Index : -1;
            if (n == _shown.Count) _shown.Add(-1);
            moved |= _shown[n] != index;
            _shown[n] = index;
        }
        if (moved) LookAgain(); // another row lies under the mouse
        for (int n = 0; n < rows && _firstRow + n < _rows.Count; n++) ShowRow(_rows[_firstRow + n], (_firstRow + n) % 2 == 1, new(x, Snap(y + n * rowHeight), wide, rowHeight), nameX, icon, room, text);
        ScrollBar(0, list, _rows.Count, rows, _firstRow);
    }

    private static bool IsNumber(int column) => column is >= ByLevel and <= ByCount;

    private void ShowHeading(int column, EnbUiRect area, double text, double arrow, double room)
    {
        bool sorted = column == _by, hot = Hover == (Column, column), number = IsNumber(column);
        string from = number ? "low to high" : "A to Z", to = number ? "high to low" : "Z to A";
        Place(Column, column, area, sorted ? $"Sorted {(_down ? to : from)}. Click to reverse." : "Sort by " + s_columns[column].ToLowerInvariant());
        var words = number ? area with { Width = area.Width - room } : column == ByName ? area : area with { X = area.X + room };
        Text(s_columns[column], words, hot ? Hot : sorted ? Title : new(.7f, .75f, .85f), text, number ? 2 : 0);
        if (!sorted) return;
        double wide = Measure(s_columns[column], text), x = number ? words.Right - wide - arrow - 2 * Unit : words.X + wide + 2 * Unit;
        int pixels = (int)Math.Round(arrow * Desk.Scale);
        Picture(EnbModernIcons.Chevron(pixels, hot, !_down), new(Snap(x), Snap(area.Center.Y - arrow / 2), pixels / Desk.Scale, pixels / Desk.Scale));
    }

    private void ShowRow(in Row row, bool second, EnbUiRect r, double nameX, double icon, double room, double text)
    {
        double u = Unit;
        var item = Items[row.Index];
        bool away = Desk.Dragged.Shows(item);
        var band = new EnbUiRect(r.X + 2 * u, r.Y, r.Width - 4 * u, r.Height);
        if (second) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), band);
        if (row.Group == 0 && IsChosen(item)) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), band);
        DropLight(row.Index, band, r);
        Light(ItemSlot, row.Index, r);
        Slot(row.Index, new(Snap(r.X + 3 * u), Snap(r.Y + (r.Height - icon) / 2), icon, icon), false, many: false, light: false, level: false);
        Place(ItemSlot, row.Index, r);
        if (row.Group != 0) return;
        EnbRgb bright = away ? new(.4f, .43f, .5f) : Plain, quiet = away ? new(.35f, .38f, .45f) : new(.85f, .88f, .95f);
        Text(Cut(row.Name, _widths[ByName] - room, text), new(nameX, r.Y, _widths[ByName] - room, r.Height), bright, text);
        double at = nameX + _widths[ByName];
        for (int i = ByLevel; i < s_columns.Length; i++)
        {
            if (_widths[i] <= 0) continue;
            string said = i switch
            {
                ByLevel => row.Level > 0 ? row.Level.ToString(CultureInfo.InvariantCulture) : "",
                ByQuality => Percent(row.Quality),
                ByStructure => Percent(row.Structure),
                ByCount => row.Count > 0 ? row.Count.ToString(CultureInfo.InvariantCulture) : "",
                _ => row.Category,
            };
            var area = new EnbUiRect(at, r.Y, _widths[i], r.Height);
            Text(said, IsNumber(i) ? area with { Width = area.Width - room } : area with { X = area.X + room }, quiet, text, IsNumber(i) ? 2 : 0);
            at += _widths[i];
        }
    }

    // The wheel can have taken the row away from under the mouse.
    private bool IsRowShown(int index)
    {
        for (int i = 0; i < Hits.Count; i++) if ((Hits[i].Part, Hits[i].Index) == (ItemSlot, index)) return true;
        return false;
    }

    protected override string? Says(int part, int index) => IsList && part == ItemSlot && !IsRowShown(index) ? "" : base.Says(part, index);
    protected override EnbTooltipCard? CardOf(int part, int index) => IsList && part == ItemSlot && !IsRowShown(index) ? null : base.CardOf(part, index);

    // ---- what a click does

    protected override void Closed()
    {
        base.Closed();
        (_firstRow, _onRows, _ordered) = (0, false, default);
    }

    /// <summary>A click on the switch or a heading.</summary>
    protected bool ClickedList(int part, int index)
    {
        switch (part)
        {
            case ViewButton:
                IsList = !IsList;
                _ordered = default;
                break;
            case Column:
                (_by, _down) = (index, index == _by && !_down);
                break;
            default: return false;
        }
        ViewChanged?.Invoke();
        Desk.Sound?.Invoke("TextClick03.wav");
        return true;
    }

    protected void ScrollRows(int first) => _firstRow = Math.Max(0, first);
    protected void TurnRows(int by) => _firstRow = Math.Max(0, _firstRow - 3 * by);
}
