using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what an item is, after a right click on it, in the Modern UI on the ported client. What the client's own examination would say (<see cref="EnbItemExaminationWindow"/>), in one column; one window for all
/// inventories. It stays as long as that item lies in that slot.</summary>
internal sealed unsafe class EnbOwnDetails(EnbOwnDesk desk) : EnbOwnPage(desk)
{
    /// <summary>Its places: the head by which it is moved, a line with a tooltip, the button to the wiki, the tick of a weapon, the button to the database, the one that locks its slot.</summary>
    internal const int Head_ = 1, Attribute = 2, Special = 3, Description = 4, WikiButton = 5, AutoFire = 6, DatabaseButton = 7, LockButton = 8;
    private const int DescriptionLines = 6;

    private static readonly EnbRgb s_label = new(.76f, .8f, .9f), s_kind = new(.55f, 1, .55f), s_orange = new(1, .78f, .45f), s_unmet = new(1, .45f, .45f);

    private readonly EnbOwnItemFacts _facts = new();
    private readonly List<string> _description = [];
    private readonly List<List<string>> _lines = [];
    private EnbInventoryData? _data;
    private int _slot, _id, _first;
    private bool _ofAmmunition;
    private (EnbInventoryData Data, int Slot, int Id)? _last;
    private EnbUiPoint _at, _from;
    private bool? _wanted;
    private uint _state;
    private bool _locked;

    // Only what lies in the hold or the vault; that the client alone knows of it.
    private EnbNextLocks? Locks => !_ofAmmunition && _data is { } data && EnbNextLocks.CanBe((int)data.Kind50) ? data.Client20?.GetSClient()?.OwnLocks : null;

    internal const string Called = "Details";
    public override string Name => Called;
    protected override List<EnbModernMenuItem> Settings() => [BackgroundEntry(() => GroundSolid, SetGround, KeepGround)];
    protected override bool EndsWithSector => true;

    /// <summary>The page of an item in the wiki.</summary>
    public Action<string>? Wiki;
    /// <summary>The page of an item in the database of Net-7.</summary>
    public Action<string>? Database;

    internal (EnbInventoryData? Data, int Slot) Shown => (_data, _slot);
    internal EnbOwnItemFacts FactsNow => _facts;

    private static ref EnbInventoryPeek ListOf(EnbInventoryData data, bool ammunition) => ref ammunition ? ref data.AmmoD8 : ref data.Items54;

    // The list of a window that is gone has no client any more.
    protected override bool Stands => _data is { Client20: not null } data && ListOf(data, _ofAmmunition).GetItemId(_slot) == _id;
    protected override void CloseTheirs() => _data = null;
    protected override object? About => _data;

    /// <summary>The item in that slot, or the ammunition in the weapon there; the same one once more closes it. Its corner goes to the mouse.</summary>
    public void Show(EnbInventoryData data, int slot, EnbUiPoint at, bool ofAmmunition = false)
    {
        if (IsOpen && _data == data && _slot == slot && _ofAmmunition == ofAmmunition && Stands)
        {
            Close();
            return;
        }
        ref var items = ref ListOf(data, ofAmmunition);
        if (items.FindItem(slot, false) is null) return;
        (_data, _slot, _ofAmmunition, _id, _at, _wanted) = (data, slot, ofAmmunition, items.GetItemId(slot), at, null);
        // The same item again has its description where it was left.
        if (_last != (data, slot, _id)) _first = 0;
        _last = (data, slot, _id);
        Open();
    }

    /// <summary>A window of the client that has no other look yet examines an item: it is shown here instead.</summary>
    internal void Adopt()
    {
        if (EnbSlotInfoWindow.Active is not EnbItemExaminationWindow { DataB0: { } data } window) return;
        int slot = window.SlotAC;
        window.Close();
        Show(data, slot, Desk.Pointer);
    }

    protected override bool HasChanged()
    {
        if (_data is not { } data) return false;
        _state = (uint)data.Items54.GetItemState(_slot);
        bool changed = EnbOwnHud.Keep(ref _locked, Locks?.IsLocked((int)data.Kind50, _slot, _id) == true);
        // What he has learned changes the colour of what is asked of him.
        var client = data.Client20?.GetSClient();
        return changed || data.IsNew18() || (client is not null && client.PlayerTree12C0 != null && client.PlayerTree12C0->Property.State > 1);
    }

    private bool IsOn
    {
        get
        {
            bool on = (_state & 0x2000) != 0;
            // The tick shows what was chosen until the server says the same.
            if (_wanted == on) _wanted = null;
            return _wanted ?? on;
        }
    }

    // One line, cut with dots where it does not fit.
    private void Cut(string text, EnbUiRect area, EnbRgb colour, double size, int align = 0)
    {
        Text(Cut(text, area.Width, size), area, colour, size, align);
    }

    protected override void Build()
    {
        if (_data is not { } data || ListOf(data, _ofAmmunition).FindItem(_slot, false) is not { } item) return;
        _facts.Read(data.Client20?.GetSClient(), item, data, _slot, _ofAmmunition);
        double u = Unit, text = 14 * u, small = 13 * u, pad = Math.Round(11 * u), gap = Math.Round(6 * u), head = Math.Round(20 * u), row = Math.Round(18 * u), line = Math.Round(17 * u), iconSize = Math.Round(42 * u), close = Math.Round(22 * u);
        double width = Math.Round(400 * u), inner = width - pad * 2;
        // Measured first, so that the window fits.
        int specialLines = 0;
        for (int i = 0; i < _facts.Specials.Count; i++)
        {
            if (i == _lines.Count) _lines.Add([]);
            Wrap(_facts.Specials[i].Special.Text, inner, small, _lines[i]);
            specialLines += Math.Max(1, _lines[i].Count);
        }
        Wrap(_facts.Description, inner - BarRoom, small, _description);
        int shown = Math.Min(DescriptionLines, _description.Count);
        double height = pad + iconSize + (_facts.Attributes.Count > 0 ? gap + head + _facts.Attributes.Count * row : 0) + (_facts.Specials.Count > 0 ? gap + head + specialLines * line : 0) + (shown > 0 ? gap + head + shown * line : 0)
            + (_facts.HasAutoFire ? gap + head : 0) + (Locks is null ? 0 : gap + close) + pad;
        double x = Snap(Math.Clamp(_at.X, 0, Math.Max(0, Desk.Size.Width - width))), y = Snap(Math.Clamp(_at.Y, 0, Math.Max(0, Desk.Size.Height - height)));
        Bounds = new(x, y, width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Body);

        double wiki = _facts.Name.Trim().Length > 0 ? Math.Ceiling(Measure("Wiki", small) + 18 * u) : 0, beside = (wiki > 0 ? wiki + gap : 0) + GearRoom(close);
        // Under the other one, where the kind of the item is short: beside it a long name would have no room.
        double entry = wiki > 0 ? Math.Ceiling(Measure("Database", small) + 18 * u) : 0, low = Math.Round(18 * u);
        Place(Head_, 0, new(x, y, width - pad - Math.Max(close + beside, entry), pad + iconSize));
        Cross(new(x + width - pad - close, y + pad, close, close));
        var icon = new EnbUiRect(x + pad, y + pad, iconSize, iconSize);
        if (item.ItemType0C != -1 && Desk.Rings.Of(item) is { } ring) Icon(ring, icon);
        if (item.GetIconTexture() is { } picture)
        {
            Icon(picture, new(icon.X + 2 * u, icon.Y + 3 * u, icon.Width - 4 * u, icon.Height - 6 * u));
            picture.ReleaseRef();
        }
        if (wiki > 0) Button(WikiButton, 0, "Wiki", new(x + width - pad - close - GearRoom(close) - gap - wiki, y + pad, wiki, close), small, "Look this item up on the Net-7 Wiki.");
        if (entry > 0) Button(DatabaseButton, 0, "Database", new(x + width - pad - entry, y + pad + iconSize - low, entry, low), small, "Look this item up in the Net-7 Database.");
        double tx = icon.Right + gap + 2 * u, tw = x + width - pad - close - gap - beside - tx;
        Cut(_facts.Name, new(tx, y + pad, tw, iconSize / 2), Plain, 16 * u);
        Cut(_facts.Kind, new(tx, y + pad + iconSize / 2, Math.Min(tw, x + width - pad - entry - gap - tx), iconSize / 2), s_kind, small);

        double cy = y + pad + iconSize;
        void Part(string title)
        {
            Picture(EnbModernIcons.Fill(new(.45f, .55f, .85f), 70), new(x + pad, Snap(cy + gap / 2), inner, Math.Max(1, Math.Round(Desk.Scale)) / Desk.Scale));
            cy += gap;
            Text(title, new(x + pad, cy, inner, head), Section, small);
            cy += head;
        }

        if (_facts.Attributes.Count > 0)
        {
            Part("Attributes");
            double half = inner * .58;
            for (int i = 0; i < _facts.Attributes.Count; i++, cy += row)
            {
                var (name, value, help, _) = _facts.Attributes[i];
                var r = new EnbUiRect(x + pad - 3 * u, cy, inner + 6 * u, row);
                bool hot = Told(Attribute, i, r, help);
                Cut(name, new(x + pad, cy, half - 4 * u, row), hot ? Hot : s_label, small);
                Cut(value, new(x + pad + half, cy, inner - half, row), Plain, small, 2);
            }
        }
        if (_facts.Specials.Count > 0)
        {
            Part("Specials");
            for (int i = 0; i < _facts.Specials.Count; i++)
            {
                var special = _facts.Specials[i].Special;
                var r = new EnbUiRect(x + pad - 3 * u, cy, inner + 6 * u, Math.Max(1, _lines[i].Count) * line);
                bool hot = Told(Special, i, r, special.Tooltip);
                for (int n = 0; n < _lines[i].Count; n++) Text(_lines[i][n], new(x + pad, cy + n * line, inner, line), hot ? Hot : special.Unmet ? s_unmet : s_orange, small);
                cy += r.Height;
            }
        }
        if (shown > 0)
        {
            Part("Description");
            var area = new EnbUiRect(x + pad, cy, inner, shown * line);
            Place(Description, 0, area);
            _first = Math.Clamp(_first, 0, Math.Max(0, _description.Count - DescriptionLines));
            for (int n = 0; n < shown && _first + n < _description.Count; n++) Text(_description[_first + n], new(area.X, area.Y + n * line, area.Width - BarRoom, line), Words, small);
            ScrollBar(0, area, _description.Count, DescriptionLines, _first);
            cy += area.Height;
        }
        if (Locks is not null)
        {
            string word = _locked ? "Unlock slot" : "Lock slot";
            Button(LockButton, 0, word, new(x + pad, cy + gap, Math.Ceiling(Measure("Unlock slot", small) + 18 * u), close), small, LockTip);
            cy += gap + close;
        }

        if (!_facts.HasAutoFire) return;
        double by = cy + gap;
        bool lit = Hover.Part == AutoFire;
        int box = (int)Math.Round(16 * u * Desk.Scale);
        var check = new EnbUiRect(x + pad, Snap(by + head / 2 - box / Desk.Scale / 2), box / Desk.Scale, box / Desk.Scale);
        Picture(EnbModernIcons.Check(box, IsOn, lit), check);
        double label = Measure("Auto Fire", text) + 12 * u;
        Place(AutoFire, 0, new(check.X - 3 * u, by, check.Width + 10 * u + label, head), "When selected, weapon will fire automatically.");
        Text("Auto Fire", new(check.Right + 10 * u, by, label, head), lit ? Hot : new(.92f, .94f, 1), text);
    }

    internal const string LockTip = "Protects this item against your own clicks.";

    // A line that something is said about when the mouse is on it.
    private bool Told(int part, int index, EnbUiRect r, string help)
    {
        if (help.Length == 0) return false;
        Place(part, index, r, help);
        Light(part, index, r);
        return Hover == (part, index);
    }

    protected override bool OnlyLeft => true;
    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Description or ScrollThumb or ScrollTrack) _first = Math.Max(0, _first - by);
    }

    protected override void Down(int part, int index, bool right) => _from = _at;

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Head_ || PressedButton != 1) return;
        _at = new(_from.X + to.X - from.X, _from.Y + to.Y - from.Y);
        Dirty();
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || _data is not { } data) return;
        if (part == WikiButton) Wiki?.Invoke(_facts.Name);
        else if (part == DatabaseButton) Database?.Invoke(_facts.Name);
        else if (part == LockButton)
        {
            Locks?.Toggle((int)data.Kind50, _slot);
            Desk.Sound?.Invoke("TextClick03.wav");
        }
        else if (part == AutoFire && data.Client20?.GetSClient() is { } client)
        {
            _wanted = !IsOn;
            client.SendItemState(2, (byte)_slot, 0x2000, _wanted.Value);
            Dirty();
        }
    }
}
