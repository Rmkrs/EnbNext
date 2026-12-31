using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the window "Local" of the Modern UI on the ported client: in space all that the radar can have as a target round the ship, in a station who and what is there; with a line to search in, the kinds to show, and
/// sorted by any of its columns. A click makes the target, opens the loot of a corpse, or walks there.</summary>
internal sealed class EnbOwnLocal : EnbOwnWindow
{
    protected override bool OnlyLeft => true;

    /// <summary>Its places: a row by its number under the slider; the cross; the button of the kinds, one of them, and what they lie on; the column Name, Distance (or Room), and one of Next's; the ground of the list; the corner.</summary>
    internal const int Row = 1, Exit = 2, Kinds = 3, Kind = 4, KindsGround = 5, ByName = 6, ByDistance = 7, Column = 8, Ground = 9, Sizing = 10;

    private const uint ReadsAfter = 250;
    private const double UsualWidth = 360, LeastWidth = 280, MostWidth = 900;
    private const int UsualRows = 14, LeastRows = 5, MostRows = 40;

    private static readonly string[] s_kinds = ["Everything", "Ships", "Players", "Resources", "Corpses", "Navigation", "Other"];
    private static readonly string[] s_stationKinds = ["Everything", "Players", "Characters", "Vendors", "Terminals"];
    private static readonly double[] s_opacities = [1, .8, .6, .4, .2];

    private const string Fight = "over all your time fighting it; shown while you fight it (a fight ends 30 seconds after the last hit while it is no longer attacking you; EMP not counted)";
    internal static readonly (string Heading, string Menu, string Tip)[] Columns =
    [
        ("Speed", "speed", "How fast it is moving, as your own speed gauge shows speed"),
        ("Your DPS", "your damage per second", "Damage per second you deal it, " + Fight),
        ("Their DPS", "their damage per second", "Damage per second it deals you, " + Fight),
        ("Your damage", "your total damage", "All the damage you have dealt it while it has been in Local (EMP not counted)"),
        ("Their damage", "their total damage", "All the damage it has dealt you while it has been in Local (EMP not counted)"),
    ];

    /// <summary>Those of the columns that go by what this ship and the object have done to each other.</summary>
    internal const int DamageColumns = 0b11110;

    private static readonly EnbRgb s_title = new(1, .85f, .3f), s_quiet = new(.7f, .75f, .85f), s_hot = new(1, 1, .45f), s_number = new(.85f, .88f, .95f);

    private readonly EnbSClient _client;
    private readonly EnbOwnContacts _contacts;
    private readonly EnbOwnStationThings _things;
    private readonly EnbOwnErrand _errand;
    private readonly EnbOwnTextBox _search;
    private readonly List<EnbOwnContact> _rows = [];
    private readonly List<EnbOwnStationThing> _stationRows = [];
    private readonly Comparison<EnbOwnContact> _order;
    private readonly Comparison<EnbOwnStationThing> _stationOrder;
    private readonly Predicate<uint> _isThere;
    private readonly double[] _widths = new double[Columns.Length];
    // What blinks and is shown or not without a layout, by the row.
    private readonly List<(EnbInterfaceTextElement Element, EnbOwnContact Contact)> _attacks = [];
    // The names as they fit into the room there is.
    private readonly Dictionary<(string Name, double Room, double Size), string> _cut = [];
    private readonly char[] _letters = new char[48];

    private bool _wanted, _leaves, _inStation, _read, _kindsOpen, _byName, _descending;
    private int _kinds, _stationKinds, _column = -1, _first, _columns;
    private uint _readAt;
    private long _now;
    private double _opacity = 1;
    private EnbUiPoint _sizeFrom;
    private bool _sizes;
    private (int Shown, int Total, bool Station, string Text) _count = (-1, -1, false, "");
    // The object of each row of the picture, so that a click means what was seen.
    private readonly List<uint> _shown = [];
    private readonly List<EnbOwnStationThing> _shownThings = [];
    // What a button went down on: the list is put in order again several times a second, also between the press and the release.
    private uint _pressed;
    private EnbOwnStationThing? _pressedThing;
    // What is said about the place under the mouse, and of what it was made.
    private string? _says;
    private (int Part, int Index, uint Id, string Name, int? Level, int Flags) _saysOf;

    public EnbOwnLocal(EnbOwnDesk desk, EnbSClient client) : base(desk)
    {
        _client = client;
        _contacts = new(client);
        _things = new(client);
        _errand = new(client) { Clock = () => Desk.Clock() };
        _search = MakeLine(32);
        _search.Changed = () => _first = 0;
        _search.OtherKey = key =>
        {
            if (key is not (0xD or 0x1B or 9)) return;
            if (key == 0x1B)
            {
                _search.Editor.Text = "";
                _first = 0;
            }
            Desk.Type(null);
        };
        _order = Compare;
        _stationOrder = Compare;
        _isThere = id => _contacts.Find(id) is not null;
        Walk = thing => _client.OwnWalk?.WalkTo(thing);
    }

    /// <summary>In a station it has a place and a size of its own.</summary>
    public override string Name => _inStation ? "LocalStation" : "Local";

    /// <summary>The player wants it open: it comes back behind a jump, a dock and a start. Only the player's closing ends that.</summary>
    public bool Wanted => _wanted;
    public Action<bool>? WantedChanged;

    /// <summary>Next's option: Escape does not close it.</summary>
    public bool StaysWithEscape;
    protected override bool ClosesWithEscape => !StaysWithEscape;

    /// <summary>How solid its ground is: 1 is the frame of the Modern UI.</summary>
    public double Opacity => _opacity;
    public Action<double>? OpacityChanged;

    /// <summary>Which of Next's columns are shown, a bit for each.</summary>
    public int ShownColumns => _columns;
    public Action<int>? ColumnsChanged;

    /// <summary>What the player and each object have done to each other; the host keeps it.</summary>
    public EnbLocalCombatLedger? Combat;

    /// <summary>To somebody or something in the station: he walks there (<see cref="EnbNextStationWalk"/>).</summary>
    public Action<EnbOwnStationThing>? Walk;

    /// <summary>The choices kept in Next's preferences.</summary>
    public void Restore(bool wanted, double opacity, int columns)
    {
        (_wanted, _opacity, _columns) = (wanted, Math.Clamp(opacity, .2, 1), columns & (1 << Columns.Length) - 1);
        Dirty();
    }

    internal EnbOwnErrand Errand => _errand;
    internal EnbOwnTextBox Search => _search;
    internal IReadOnlyList<EnbOwnContact> Rows => _rows;
    internal IReadOnlyList<EnbOwnStationThing> StationRows => _stationRows;
    internal int First => _first;

    // ---- open and shut

    /// <summary>Its button.</summary>
    public void Toggle()
    {
        if (IsOpen) Close();
        else
        {
            Want(true);
            Appear();
        }
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    /// <summary>In each frame: open while the player wants it and there is a game to look at.</summary>
    internal void Follow()
    {
        bool stands = !_client.IsLoading && (_things.IsThere || _client.GetPlayerObject() is not null);
        _errand.Step();
        if (!stands)
        {
            _errand.Forget();
            _contacts.Clear();
            _read = false;
            Leave();
        }
        else if (_wanted && !IsOpen) Appear();
    }

    private void Appear()
    {
        _kindsOpen = _read = false;
        _first = 0;
        Open();
    }

    /// <summary>It goes, and comes back when it can.</summary>
    internal void Leave()
    {
        _leaves = true;
        Close();
        _leaves = false;
    }

    protected override void Closed()
    {
        _kindsOpen = false;
        if (!_leaves) Want(false);
    }

    private void Want(bool wanted)
    {
        if (_wanted == wanted) return;
        _wanted = wanted;
        WantedChanged?.Invoke(wanted);
    }

    // ---- what it shows

    protected override bool HasChanged()
    {
        uint now = Desk.Clock();
        bool changed = false;
        if (!_read || now - _readAt >= ReadsAfter)
        {
            bool inStation = _things.IsThere;
            if (inStation != _inStation)
            {
                _inStation = inStation;
                _first = 0;
                _kindsOpen = false;
                PlacesChanged();
            }
            changed = !_read | (inStation ? _things.Read() : ReadContacts());
            (_read, _readAt) = (true, now);
        }
        // Who attacks lights up every other moment.
        float light = now / 450 % 2 == 0 ? 1 : 0;
        foreach (var (element, contact) in _attacks) element.Opacity = contact.Attacking ? light : 0;
        return changed;
    }

    private bool ReadContacts()
    {
        _now = Environment.TickCount64;
        _contacts.Read();
        if (Combat is { Count: > 0 } ledger)
        {
            ledger.Retain(_isThere);
            // One that the server says attacks still fights between its hits.
            for (int i = 0; i < _contacts.Count; i++) if (_contacts[i].Attacking) ledger.MarkAttacking(_contacts[i].Id, _now);
        }
        return true;
    }

    /// <summary>The kind an object falls under, 1 to 6.</summary>
    internal static int KindOf(EnbOwnContact contact) => contact.Navigation ? 5 : contact.Type switch { 0 or 2 or 0x23 => 1, 1 => 2, 0x22 or 0x26 => 3, EnbOwnContact.Corpse => 4, 3 or 0xB or 0xC or 0x18 => 5, _ => 6 };

    private ref int KindsNow => ref _inStation ? ref _stationKinds : ref _kinds;
    private bool IsShown(int column) => (_columns & 1 << column) != 0;
    private int SortColumn => _column >= 0 && IsShown(_column) ? _column : -1;
    private bool SeesThrough => _opacity < .999;

    // Of a corpse out of the scanner's range nothing can be had: it is listed only as the target, or while something is to be done with it.
    private bool IsFarCorpse(EnbOwnContact contact) => contact.Type == EnbOwnContact.Corpse && _contacts.ScanRange is { } range && contact.Distance > range && !contact.Selected;

    private double ValueOf(EnbOwnContact contact, int column)
    {
        if (column == 0) return contact.Speed ?? -1;
        if (Combat is null || !Combat.TryRead(contact.Id, _now, out var row)) return -1;
        return Math.Max(0, column switch { 1 => row.DealtPerSecond, 2 => row.TakenPerSecond, 3 => row.Dealt, _ => row.Taken });
    }

    private ReadOnlySpan<char> TextOf(EnbOwnContact contact, int column)
    {
        double value = ValueOf(contact, column);
        int length;
        if (column == 0) return value >= 0 && ((int)Math.Round(value)).TryFormat(_letters, out length, default, CultureInfo.InvariantCulture) ? _letters.AsSpan(0, length) : default;
        if (value <= 0) return default;
        // A low rate keeps one digit; else as the damage meter writes them.
        if (column is 1 or 2 && value < 10) return value.TryFormat(_letters, out length, "0.0", CultureInfo.InvariantCulture) ? _letters.AsSpan(0, length) : default;
        return _letters.AsSpan(0, EnbDamageNumbers.NumberInto(_letters, value, value));
    }

    // By a column of Next's the largest first, then the nearest; by the name, then the nearest; by the distance, then the name.
    private int Compare(EnbOwnContact x, EnbOwnContact y)
    {
        var (a, b) = _descending ? (y, x) : (x, y);
        int column = SortColumn, c;
        if (column >= 0) return (c = ValueOf(b, column).CompareTo(ValueOf(a, column))) != 0 ? c : a.Distance.CompareTo(b.Distance);
        if (_byName) return (c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase)) != 0 ? c : a.Distance.CompareTo(b.Distance);
        return (c = a.Distance.CompareTo(b.Distance)) != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
    }

    // By the name, or this room first and then room by room.
    private int Compare(EnbOwnStationThing x, EnbOwnStationThing y)
    {
        var (a, b) = _descending ? (y, x) : (x, y);
        int name = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase), room = b.InRoom.CompareTo(a.InRoom);
        if (room == 0) room = a.Room.CompareTo(b.Room);
        return _byName ? name != 0 ? name : room : room != 0 ? room : name;
    }

    // Answers how many there are without a choice of the player's.
    private int Choose()
    {
        ReadOnlySpan<char> wanted = _search.Text.AsSpan().Trim();
        _rows.Clear();
        _stationRows.Clear();
        if (_inStation)
        {
            for (int i = 0; i < _things.Count; i++)
            {
                var thing = _things[i];
                if (_stationKinds != 0 && (_stationKinds & 1 << (int)thing.Kind) == 0 || !wanted.IsEmpty && !thing.Name.AsSpan().Contains(wanted, StringComparison.OrdinalIgnoreCase)) continue;
                _stationRows.Add(thing);
            }
            _stationRows.Sort(_stationOrder);
            return _things.Count;
        }
        int all = 0;
        for (int i = 0; i < _contacts.Count; i++)
        {
            var contact = _contacts[i];
            bool isFar = IsFarCorpse(contact);
            if (!isFar) all++;
            if (_kinds != 0 && (_kinds & 1 << KindOf(contact)) == 0 || isFar && _errand.StatusOf(contact.Id) is null || !wanted.IsEmpty && !contact.Name.AsSpan().Contains(wanted, StringComparison.OrdinalIgnoreCase)) continue;
            _rows.Add(contact);
        }
        _rows.Sort(_order);
        return all;
    }

    protected override string? Says(int part, int index) => part != Nothing && (part, index) == (_saysOf.Part, _saysOf.Index) ? _says : null;

    // True: it has to be written anew.
    private bool SaysOther((int, int, uint, string, int?, int) of)
    {
        if (_saysOf == of) return false;
        _saysOf = of;
        return true;
    }

    // ---- laid out

    private (double Width, int Rows) SizeNow
    {
        get
        {
            var kept = KeptSize;
            return (Math.Clamp(kept?.X ?? UsualWidth, LeastWidth, MostWidth), Math.Clamp((int)Math.Round(kept?.Y ?? UsualRows), LeastRows, MostRows));
        }
    }

    private double RowHeight => Math.Round(22 * Unit);

    private static EnbTextureImage Fill(EnbRgb colour, double alpha) => EnbModernIcons.Fill(colour, (byte)Math.Round(alpha));

    protected override void Build()
    {
        _attacks.Clear();
        _shown.Clear();
        _shownThings.Clear();
        int total = Choose();
        double u = Unit, text = 14 * u, small = 12 * u, gap = 4 * u, pad = 10 * u, head = 24 * u, height = RowHeight;
        double places = Math.Round(Math.Max(Measure("999.99k", text), Measure("Distance", text)) + 20 * u);
        // In a station it names the rooms, in full.
        if (_inStation) places = Math.Max(places, Math.Round(Measure("Main Deck", text) + 20 * u));
        string[] kinds = _inStation ? s_stationKinds : s_kinds;
        double choice = Measure("6 kinds", text);
        foreach (string kind in kinds) choice = Math.Max(choice, Measure(kind, text));
        choice = Math.Round(choice + 24 * u);
        var (wide, visible) = SizeNow;
        // Next's columns make the window wider and not the names narrower.
        double more = 0;
        for (int n = 0; n < Columns.Length; n++)
        {
            _widths[n] = 0;
            if (!_inStation && IsShown(n)) more += _widths[n] = Math.Round(Math.Max(Measure("9999.9K", text), Measure(Columns[n].Heading, text)) + 16 * u);
        }
        double content = Math.Round(wide * u) + more, width = pad * 2 + content, whole = pad * 2 + head * 3 + gap * 3 + visible * height;
        var bounds = PlaceAt(width, whole, Desk.Size.Width - width - 12 * u, Desk.Size.Height * .18);
        bool through = SeesThrough;
        if (!through) Frame(EnbOwnFrameKind.Window, bounds, Body);
        else
        {
            Place(Body, 0, bounds);
            Picture(Fill(new(.03f, .05f, .14f), _opacity * 230), Inset(bounds, 1));
            // Its edge is seen however thin the ground is.
            var edge = Fill(new(.36f, .45f, .7f), 80 + _opacity * 60);
            Picture(edge, new(bounds.X, bounds.Y, bounds.Width, 1));
            Picture(edge, new(bounds.X, bounds.Bottom - 1, bounds.Width, 1));
            Picture(edge, new(bounds.X, bounds.Y + 1, 1, bounds.Height - 2));
            Picture(edge, new(bounds.Right - 1, bounds.Y + 1, 1, bounds.Height - 2));
        }
        double x = bounds.X + pad, y = bounds.Y + pad;
        int count = _inStation ? _stationRows.Count : _rows.Count;
        Text("Local", new(x, y, content - head, head), s_title, 16 * u);
        if (_count.Shown != count || _count.Total != total || _count.Station != _inStation) _count = (count, total, _inStation, count >= total ? count + (_inStation ? " here" : " nearby") : count + " of " + total);
        Text(_count.Text, new(x, y, content - head - gap * 2, head), new(.65f, .7f, .85f), small, 2);
        // What is pressed goes with the ground, but not below a third.
        float presses = (float)Math.Max(_opacity, .35);
        var cross = new EnbUiRect(bounds.X + width - pad - head, y, head, head);
        Place(Exit, 0, cross, "Close");
        int pixels = (int)Math.Round(cross.Height * Desk.Scale);
        Picture(EnbModernIcons.CloseButton(pixels, Hover.Part == Exit), new(Snap(cross.X), Snap(cross.Y), pixels / Desk.Scale, pixels / Desk.Scale), presses);
        y += head + gap;

        double line = content - choice - gap;
        var searched = new EnbUiRect(x, y, line, head);
        if (!through) Frame(EnbOwnFrameKind.Info, searched);
        else
        {
            Picture(Fill(new(.08f, .12f, .3f), presses * 200), searched);
            Picture(Fill(new(.36f, .45f, .7f), presses * 160), new(searched.X, searched.Bottom - 1, searched.Width, 1));
        }
        Place(Line, 0, searched, _inStation ? "Find by name" : "Find objects by name");
        _search.Bounds = searched;
        TypedText(_search, new(x + 8 * u, y, line - 16 * u, head), text, "Search");
        var chosen = new EnbUiRect(x + line + gap, y, choice, head);
        Button(Kinds, 0, KindsLabel(kinds), chosen, text, _inStation ? "Choose what to show (several at once)" : "Choose the kinds of object to show (several at once)", true, presses);
        y += head + gap;

        double names = content - places - more - BarRoom, at = x + names + places;
        int column = SortColumn;
        for (int n = 0; n < Columns.Length; n++)
        {
            if (_widths[n] == 0) continue;
            var area = new EnbUiRect(at, y, _widths[n], head);
            bool sorted = column == n, hot = Hover == (Column, n);
            Place(Column, n, area);
            if (hot && SaysOther((Column, n, 0, "", null, sorted ? _descending ? 2 : 1 : 0))) _says = Columns[n].Tip + (!sorted ? "\nClick to sort by it" : _descending ? "\nSorted smallest first. Click for largest first." : "\nSorted largest first. Click for smallest first.");
            Text(Columns[n].Heading, new(area.X, area.Y, area.Width - 8 * u, area.Height), hot ? s_hot : sorted ? s_title : s_quiet, text, 2);
            at += _widths[n];
        }
        double levels = Measure("00", text);
        // The heading of the names stands over them, behind the levels.
        HeadingOf(ByName, column < 0 && _byName, new(x, y, names, head), _inStation ? 0 : levels + 6 * u);
        HeadingOf(ByDistance, column < 0 && !_byName, new(x + names, y, places, head), 0);
        y += head + gap;

        var list = new EnbUiRect(x, y, content, visible * height);
        if (!through) Frame(EnbOwnFrameKind.Info, list, Ground);
        else
        {
            Picture(Fill(new(0, 0, 0), _opacity * 90), list);
            Place(Ground, 0, list);
        }
        _first = Math.Clamp(_first, 0, Math.Max(0, count - visible));
        if (count == 0)
            Text(_inStation ? _things.Count == 0 ? "Nothing here." : "Nothing matches." : _contacts.Count == 0 ? "Nothing in range." : "Nothing matches.", new(x + 8 * u, y, content - 16 * u, height), new(.75f, .8f, .92f), text);
        for (int n = 0; n < visible && _first + n < count; n++)
        {
            var row = new EnbUiRect(x, Snap(y + n * height), content - BarRoom, height);
            bool second = (_first + n) % 2 == 1;
            if (_inStation) BuildThing(_stationRows[_first + n], n, row, second, names, places, text);
            else BuildContact(_rows[_first + n], n, row, second, names, places, levels, text);
        }
        ScrollBar(0, list, count, visible, _first);
        Corner(Sizing);
        if (_kindsOpen) BuildKinds(kinds, chosen, text);
    }

    private string KindsLabel(string[] kinds)
    {
        int now = KindsNow, count = System.Numerics.BitOperations.PopCount((uint)now);
        return count == 0 ? kinds[0] : count == 1 ? kinds[System.Numerics.BitOperations.TrailingZeroCount(now)] : s_several[count];
    }

    private static readonly string[] s_several = [.. Enumerable.Range(0, 8).Select(i => i + " kinds")];

    private void HeadingOf(int part, bool sorted, EnbUiRect area, double indent)
    {
        double u = Unit;
        bool byName = part == ByName, hot = Hover.Part == part;
        // The one it is sorted by says how in words.
        string label = byName ? !sorted ? "Name" : _descending ? "Name, Z to A" : "Name, A to Z" : _inStation ? !sorted ? "Room" : _descending ? "Here last" : "Here first" : !sorted ? "Distance" : _descending ? "Farthest" : "Nearest";
        string tip = byName ? !sorted ? "Sort by name" : _descending ? "Sorted Z to A. Click for A to Z." : "Sorted A to Z. Click for Z to A."
            : _inStation ? !sorted ? "Sort by room" : _descending ? "Other rooms first, this room last. Click for this room first." : "This room first, then the other rooms. Click for this room last."
            : !sorted ? "Sort by distance" : _descending ? "Farthest first. Click for nearest first." : "Nearest first. Click for farthest first.";
        Place(part, 0, area, tip);
        Text(label, new(area.X + 8 * u + indent, area.Y, area.Width - 16 * u - indent, area.Height), hot ? s_hot : sorted ? s_title : s_quiet, 14 * u, byName ? 0 : 2);
    }

    private void BuildThing(EnbOwnStationThing thing, int n, EnbUiRect row, bool second, double names, double places, double text)
    {
        double u = Unit;
        _shownThings.Add(thing);
        string where = EnbStationNames.Room((uint)thing.Room);
        Place(Row, n, row);
        if (Hover == (Row, n) && SaysOther((Row, n, thing.Id, thing.Name, thing.Room, (int)thing.Kind + (thing.InRoom ? 8 : 0))))
            _says = thing.Name + "\n" + thing.Kind switch { EnbStationRosterKind.Player => "Player", EnbStationRosterKind.Vendor => "Vendor", EnbStationRosterKind.Terminal => "Terminal", _ => "Character" }
                + (thing.InRoom ? " in this room" : " in the " + where) + "\nClick to walk there";
        if (second) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), new(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height));
        Light(Row, n, row);
        EnbRgb colour = thing.Kind switch { EnbStationRosterKind.Player => new(.6f, .7f, 1), EnbStationRosterKind.Vendor => new(1, .85f, .45f), EnbStationRosterKind.Terminal => new(.55f, .9f, .9f), _ => new(.92f, .94f, 1) };
        Text(Fitted(thing.Name, names - 16 * u, text), new(row.X + 8 * u, row.Y, names - 16 * u, row.Height), colour, text);
        Text(Fitted(where, places - 8 * u, text), new(row.X + names, row.Y, places - 8 * u, row.Height), thing.InRoom ? s_number : new(.6f, .65f, .78f), text, 2);
    }

    private void BuildContact(EnbOwnContact contact, int n, EnbUiRect row, bool second, double names, double places, double levels, double text)
    {
        double u = Unit;
        var band = new EnbUiRect(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height);
        bool hot = Hover == (Row, n), corpse = contact.Type == EnbOwnContact.Corpse, opened = corpse && _errand.WasOpened(contact.Id);
        _shown.Add(contact.Id);
        Place(Row, n, row);
        bool hulk = corpse && _client.OpenHulk == contact.Id;
        if (hot && SaysOther((Row, n, contact.Id, contact.Name, contact.Level, (corpse ? 1 : 0) + (opened ? 2 : 0) + (hulk ? 4 : 0) + (contact.Attacking ? 8 : 0) + (contact.Selected ? 16 : 0)))) _says = TipOf(contact, opened);
        if (second) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), band);
        Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 46), band, contact.Selected ? 1 : 0);
        Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * Desk.Scale), (int)Math.Round(row.Height * Desk.Scale)), row, hot ? 1 : 0);
        // The colour of the radar, lighter, so that the dark ones can be read; who attacks lights up in it.
        var radar = contact.Colour;
        var colour = !corpse ? new EnbRgb(radar.R * .6f + .4f, radar.G * .6f + .4f, radar.B * .6f + .4f) : opened ? new(.55f, .58f, .65f) : new(.82f, .55f, 1);
        Picture(EnbModernIcons.Fill(radar, 70), band, contact.Attacking && Desk.Clock() / 450 % 2 == 0 ? 1 : 0);
        _attacks.Add((Last, contact));
        double nameX = row.X + 8 * u + levels + 6 * u, room = names - 22 * u - levels;
        if (contact.Level is { } level && level.TryFormat(_letters, out int length, default, CultureInfo.InvariantCulture)) Text(_letters.AsSpan(0, length), new(row.X + 8 * u, row.Y, levels, row.Height), s_number, text, 2);
        Text(Fitted(contact.Name, room, text), new(nameX, row.Y, room, row.Height), colour, text);
        if (_errand.StatusOf(contact.Id) is { } status) Text(status, new(row.X + names - 40 * u, row.Y, places + 32 * u, row.Height), new(1, .78f, .35f), text, 2);
        else
        {
            length = EnbGutterMeasures.WriteDistance(contact.Distance, _letters);
            Text(length == 0 ? "0.00k" : _letters.AsSpan(0, length), new(row.X + names, row.Y, places - 8 * u, row.Height), s_number, text, 2);
        }
        double at = row.X + names + places;
        for (int c = 0; c < Columns.Length; c++)
        {
            if (_widths[c] == 0) continue;
            Text(TextOf(contact, c), new(at, row.Y, _widths[c] - 8 * u, row.Height), c == 0 ? s_number : c is 1 or 3 ? new(1, .88f, .4f) : new(1, .55f, .5f), text, 2);
            at += _widths[c];
        }
    }

    private string TipOf(EnbOwnContact contact, bool opened)
        => contact.Name + (contact.Level is { } level ? "\nLevel " + level.ToString(CultureInfo.InvariantCulture) : "")
            + (contact.Type == EnbOwnContact.Corpse ? (opened ? "\nOpened" : "\nNew") + (_client.OpenHulk == contact.Id ? "\nClick to close its loot" : "\nClick to open its loot")
                : (contact.Attacking ? "\nAttacking" : "") + (contact.Selected ? "\nYour target" : "\nClick to target"))
            + "\nRight-click for more";

    private void BuildKinds(string[] kinds, EnbUiRect button, double text)
    {
        double u = Unit, gap = 4 * u, height = 22 * u, width = Math.Max(button.Width, Measure("Navigation", text) + 40 * u);
        var ground = new EnbUiRect(button.Right - width, button.Bottom + gap, width, kinds.Length * height + gap * 2);
        Frame(EnbOwnFrameKind.Window, ground, KindsGround);
        int now = KindsNow, pixels = (int)Math.Round(14 * u * Desk.Scale);
        double box = pixels / Desk.Scale;
        for (int i = 0; i < kinds.Length; i++)
        {
            var row = new EnbUiRect(ground.X + 2 * u, ground.Y + gap + i * height, ground.Width - 4 * u, height);
            Place(Kind, i, row);
            bool hot = Hover == (Kind, i), on = i == 0 ? now == 0 : (now & 1 << i) != 0;
            if (hot) Frame(EnbOwnFrameKind.Option, row);
            Picture(EnbModernIcons.Check(pixels, on, hot, i == 0), new(Snap(row.X + 6 * u), Snap(row.Y + (row.Height - box) / 2), box, box));
            Text(kinds[i], new(row.X + 12 * u + box, row.Y, row.Width, row.Height), hot || on ? new(1, 1, .3f) : new(1, 1, 1), text);
        }
    }

    private string Fitted(string name, double room, double size)
    {
        if (_cut.TryGetValue((name, room, size), out string? cut)) return cut;
        if (_cut.Count >= 512) _cut.Clear();
        return _cut[(name, room, size)] = Cut(name, room, size);
    }

    // ---- the mouse

    // Another one lies in the row now than when the button went down.
    private bool IsAnother(int index) => _inStation ? index >= _shownThings.Count || _shownThings[index] != _pressedThing : index >= _shown.Count || _shown[index] != _pressed;

    protected override void Click(int part, int index, bool right)
    {
        if (part == Row && IsAnother(index)) return;
        if (right)
        {
            if (part == Row && !_inStation) RowMenu(index);
            else if (part is not (Kinds or Kind or KindsGround)) WindowMenu();
            return;
        }
        switch (part)
        {
            case Exit:
                Close();
                Desk.Sound?.Invoke("TextClick01.wav");
                break;
            case Kinds:
                _kindsOpen = !_kindsOpen;
                Desk.Sound?.Invoke("TextClick03.wav");
                break;
            case Kind:
                // Everything ends the choice; the others are put on and off, and the list stays for the next one.
                if (index == 0) (KindsNow, _kindsOpen) = (0, false);
                else KindsNow ^= 1 << index;
                Sorted();
                break;
            case Column:
                if (_column == index) _descending = !_descending;
                else (_column, _descending) = (index, false);
                Sorted();
                break;
            case ByName or ByDistance:
                bool byName = part == ByName;
                if (_column < 0 && _byName == byName) _descending = !_descending;
                else (_column, _byName, _descending) = (-1, byName, false);
                Sorted();
                break;
            case Row:
                _kindsOpen = false;
                Desk.Sound?.Invoke("fontclick.wav");
                if (_inStation) Walk?.Invoke(_shownThings[index]);
                else
                {
                    uint id = _shown[index];
                    bool isCorpse = _contacts.Find(id)?.Type == EnbOwnContact.Corpse;
                    if (isCorpse && _client.OpenHulk == id) _client.CloseHulk();
                    else if (isCorpse) _errand.Begin(id, false);
                    else _errand.Target(id);
                }
                break;
            case not KindsGround: _kindsOpen = false; break;
        }
    }

    private void Sorted()
    {
        _first = 0;
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    private void RowMenu(int index)
    {
        uint id = _shown[index];
        if (_contacts.Find(id) is not { } contact) return;
        bool isCorpse = contact.Type == EnbOwnContact.Corpse;
        var items = new List<EnbModernMenuItem> { new("Target", () => _errand.Target(id)) };
        if (isCorpse) items.Add(new("Open loot", () => _errand.Begin(id, false)));
        items.Add(new(isCorpse ? "Approach and open loot" : "Approach", () => _errand.Begin(id, true)));
        Desk.Menu.Show("mlocal/menu", contact.Name, items, Desk.Pointer);
    }

    private void WindowMenu()
    {
        int level = Array.FindIndex(s_opacities, o => o <= _opacity + 1e-6), last = s_opacities.Length - 1;
        if (level < 0) level = last;
        void Set(int to)
        {
            _opacity = s_opacities[Math.Clamp(to, 0, last)];
            OpacityChanged?.Invoke(_opacity);
            Dirty();
        }

        var items = new List<EnbModernMenuItem>
        {
            EnbModernMenuItem.Heading("Background " + Math.Round(s_opacities[level] * 100).ToString(CultureInfo.InvariantCulture) + "%"),
            new("More see-through", () => Set(level + 1), Enabled: level < last), new("Less see-through", () => Set(level - 1), Enabled: level > 0), new("Solid", () => Set(0), Enabled: level != 0),
        };
        if (!_inStation)
        {
            items.Add(EnbModernMenuItem.Heading("Columns"));
            for (int n = 0; n < Columns.Length; n++)
            {
                int column = n;
                items.Add(new((IsShown(n) ? "Hide " : "Show ") + Columns[n].Menu, () => ToggleColumn(column)));
            }
        }
        Desk.Menu.Show("mlocal/window", "Local", items, Desk.Pointer);
    }

    private void ToggleColumn(int column)
    {
        _columns ^= 1 << column;
        if (!IsShown(column) && _column == column) (_column, _byName, _descending) = (-1, false, false);
        ColumnsChanged?.Invoke(_columns);
        Dirty();
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is not (Kinds or Kind or KindsGround)) _first = Math.Clamp(_first - 3 * by, 0, Bars.Count == 0 ? 0 : Bars[0].Total - Bars[0].Visible);
    }

    protected override void Scroll(int bar, int first) => _first = first;

    // The corner: as wide as the mouse goes, and as high in whole rows.
    protected override void Down(int part, int index, bool right)
    {
        _pressed = part == Row && !_inStation ? _shown[index] : 0;
        _pressedThing = part == Row && _inStation ? _shownThings[index] : null;
        _sizes = part == Sizing && !right;
        if (!_sizes) return;
        _sizeFrom = new(SizeNow.Width, SizeNow.Rows);
        // The upper left corner stays, where without a place of its own the right edge would.
        KeepPlace();
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (!_sizes) return;
        double u = Unit, height = RowHeight, width = _sizeFrom.X + (to.X - from.X) / u;
        int rows = (int)Math.Round(_sizeFrom.Y + (to.Y - from.Y) / height);
        // Not beyond the screen from where it stands.
        double mostWidth = (Desk.Size.Width - Bounds.X) / u - 20, mostRows = (Desk.Size.Height - Bounds.Y - (Bounds.Height - SizeNow.Rows * height)) / height;
        KeptSize = new(Math.Clamp(width, LeastWidth, Math.Max(LeastWidth, Math.Min(MostWidth, mostWidth))), Math.Clamp(rows, LeastRows, Math.Max(LeastRows, Math.Min(MostRows, (int)mostRows))));
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!_sizes) return false;
        if (KeptSize is { } size) Desk.Places?.Resized(Name, size);
        return true;
    }
}
