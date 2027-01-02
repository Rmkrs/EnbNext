using System.Text;
using EnbNext.Net7;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>The small buttons of the Modern UI, in the order they stand in.</summary>
internal enum EnbOwnButton { Connection, Inventory, Vault, Equipment, Skills, Missions, Factions, Map, Galaxy, Local, Music, Items, Social, Log, Multibox, Help, Options }

/// <summary>Not in the original client: the row of small buttons in the corner, in space and in a station, for all windows; the menus of two of them; and, when the player wants it, the light of the connection in front.
/// What a button opens is said by who has the windows (<see cref="Chosen"/>).</summary>
internal sealed class EnbOwnButtons(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client) : EnbOwnHud(desk)
{
    internal const int Small = 1;
    internal const string HelpMenu = "next/Help", SocialMenu = "next/Social";
    private const double Side = EnbModernMeasures.Micro;

    // How often the connection is read, and over what time its traffic is counted, milliseconds.
    private const uint ReadEvery = 500, CountOver = 1000;

    private static readonly (string Tip, string Symbol)[] s_buttons =
    [
        ("Connection", "signal"), ("Inventory", "inventory"), ("Vault", "vault"), ("Equipment", "equipment"), ("Skills", "skills"), ("Missions", "missions"), ("Factions", "factions"), ("Sector Map", "map"), ("Galaxy Map", "galaxy"), ("Local", "local"),
        ("Music", "music"), ("Item catalogue", "items"), ("Social", "social"), ("Captain's Log", "log"), ("Multibox", "multibox"), ("Help", "help"), ("Options", "options"),
    ];

    private static readonly string[] s_lines = [.. Enumerable.Range(1, 4).Select(static i => EnbModernMeasures.MicroLinesOption + i)];

    public override string Name => "Buttons";
    protected override EnbUiGroup Part => EnbUiGroup.Utility;

    /// <summary>A button is pressed, which stands there on the screen. Not for the connection, which does nothing, and not for the two with menus.</summary>
    public Action<EnbOwnButton, EnbUiRect>? Chosen { get; set; }

    /// <summary>The entries of the menu Help. The last two are there when somebody takes the reports and keeps the last minutes.</summary>
    public Action? Commands { get; set; }
    public Action? Wiki { get; set; }
    public Action? Database { get; set; }
    public Action? Support { get; set; }
    public Action? Report { get; set; }
    public Action? SaveBox { get; set; }

    /// <summary>The entries of the menu Social.</summary>
    public Action? Friends { get; set; }
    public Action? Guild { get; set; }
    public Action? GroupFinder { get; set; }

    /// <summary>The player's option "Connection indicator"; off at first.</summary>
    public bool ShowsConnection { get; set; }

    /// <summary>The player's option for several clients at once.</summary>
    public bool ShowsMultibox { get; set; }

    /// <summary>What is known of the connection (EnbHostNetwork.Connection); null: there is none.</summary>
    public Func<Net7ConnectionSample?>? Connection { get; set; }

    /// <summary>How fast the client draws.</summary>
    public Func<LivePerformanceSnapshot?>? Performance { get; set; }

    // ---- which there are

    private bool _inStation, _multibox, _connection;
    private int _lit = -1;

    private int Lines
    {
        get
        {
            for (int i = 0; i < s_lines.Length; i++) if (IsChosen(s_lines[i])) return i + 1;
            return 0;
        }
    }

    // The bar and what stands at its right end reach so far.
    private bool IsReached(double left, double top) => !_upright && !IsRaised && Lines == 0 && !Desk.IsAtFirst && !Desk.IsPut(EnbUiGroup.ActionBar) && !Desk.IsPut(EnbUiGroup.TargetButtons) && !Desk.IsPut(Part)
        && (HasOneBank ? BankAt(1) : SlotAt(11)) is var last && (left < last.Right || left < last.Right + EnbOwnTargetButtons.Reach && top < last.Center.Y + EnbOwnTargetButtons.Cell / 2);

    protected override int Arrangement => BarArrangement << 11 | Lines | (IsChosen(EnbModernMeasures.MicroVerticalOption) ? 8 : 0) | (int)Math.Round(100 * GroundSolid) << 4;

    // Chosen in Edit mode, and no window's: "Use for all windows" does not reach it.
    protected override bool HasGround => true;
    protected override double GroundSolid => Desk.Layout?.Level(EnbModernMeasures.MicroBackgroundOption) ?? 1;

    protected override bool Read()
    {
        if (ShowsConnection) ReadConnection();
        int lit = Desk.Menu.Owner switch { HelpMenu => (int)EnbOwnButton.Help, SocialMenu => (int)EnbOwnButton.Social, _ => -1 };
        return Keep(ref _inStation, client()?.View1350 is EnbStationView) | Keep(ref _multibox, ShowsMultibox) | Keep(ref _connection, ShowsConnection) | Keep(ref _lit, lit) | (Keep(ref _level, ShowsConnection ? _levelNow : 0) && _connection);
    }

    private bool IsThere(EnbOwnButton button) => button switch { EnbOwnButton.Connection => _connection, EnbOwnButton.Multibox => _multibox, _ => true };

    // ---- how it looks

    private int _count, _columns, _rows;
    private bool _upright;

    // From left to right, or down the columns when upright; the places that are left over are the first ones, so that the block keeps to the corner.
    private EnbUiRect PlaceOf(int i)
    {
        int cell = i + _columns * _rows - _count, column = _upright ? cell / _rows : cell % _columns, row = _upright ? cell % _rows : cell / _columns;
        return new(Room.Width - GutterX - (_columns - column) * Side, Room.Height - GutterY - (_rows - row) * Side, Side, Side);
    }

    private static EnbUiRect Shrink(EnbUiRect r, double by) => new(r.X + r.Width * by, r.Y + r.Height * by, r.Width * (1 - 2 * by), r.Height * (1 - 2 * by));

    /// <summary>Where all of them stand at first.</summary>
    internal EnbUiRect Kept
    {
        get
        {
            Measure();
            return Up(Count());
        }
    }

    private EnbUiRect Count()
    {
        _count = 0;
        for (var button = EnbOwnButton.Connection; button <= EnbOwnButton.Options; button++) if (IsThere(button)) _count++;
        _upright = IsChosen(EnbModernMeasures.MicroVerticalOption);
        int lines = Lines is > 0 and var chosen ? chosen : Room.Width < Narrow ? 2 : 1, along = (_count + lines - 1) / lines;
        while (lines < 4 && IsReached(Room.Width - GutterX - along * Side, Room.Height - GutterY - lines * Side)) along = (_count + ++lines - 1) / lines;
        (_columns, _rows) = _upright ? (lines, along) : (along, lines);
        return new(Room.Width - GutterX - _columns * Side, Room.Height - GutterY - _rows * Side, _columns * Side, _rows * Side);
    }

    protected override void Put()
    {
        var all = Count();
        Bounds = Up(all);
        Box(EnbOwnFrameKind.Info, all);
        int i = 0;
        for (var button = EnbOwnButton.Connection; button <= EnbOwnButton.Options; button++)
        {
            if (!IsThere(button)) continue;
            var r = PlaceOf(i++);
            bool hot = Hover == (Small, (int)button) || _lit == (int)button;
            if (hot) Box(EnbOwnFrameKind.Option, Shrink(r, .06));
            // The picture in its own size of whole pixels, in the middle.
            var inner = Shrink(r, .14);
            double unit = Zoom * Desk.Scale;
            int pixels = Math.Max(8, (int)Math.Round(inner.Width * unit));
            if ((button == EnbOwnButton.Connection ? EnbModernSymbols.Signal(pixels, _level) : EnbModernSymbols.Get(s_buttons[(int)button].Symbol, pixels, hot)) is { } picture)
                Picture(picture, Up(new(inner.Center.X - pixels / unit / 2, inner.Center.Y - pixels / unit / 2, pixels / unit, pixels / unit)));
            Spot(Small, (int)button, r);
        }
    }

    // ---- what is said about them, and done with them

    protected override string? Says(int part, int index) => part != Small ? null
        : (EnbOwnButton)index switch { EnbOwnButton.Connection => ConnectionText(), EnbOwnButton.Map when _inStation => "Station Map", EnbOwnButton.Vault when !_inStation => "Vault (view only)", _ => s_buttons[index].Tip };

    /// <summary>The whole row on the screen; null before it was laid out.</summary>
    internal EnbUiRect? OnScreen => IsOpen && Bounds.Width > 0 ? (Desk.Layout?.Placement(Part) ?? EnbUiPlacement.Identity).Apply(Bounds, Desk.Size) : null;

    // The client's four buttons with the bars of the experience.
    public override bool Replaces(nuint window) => client()?.PlayerWindows1284 is EnbInterfaceWindow theirs && theirs.Key == window;

    /// <summary>Where a button is on the screen; null: it is not there.</summary>
    internal EnbUiRect? PlaceOf(EnbOwnButton button)
    {
        foreach (var hit in Hits) if (hit.Index == (int)button) return (Desk.Layout?.Placement(Part) ?? EnbUiPlacement.Identity).Apply(hit.Bounds, Desk.Size);
        return null;
    }

    // With the press.
    protected override void Down(int part, int index, bool right)
    {
        if (part != Small || PressedButton != 1 || PlaceOf((EnbOwnButton)index) is not { } at) return;
        switch ((EnbOwnButton)index)
        {
            case EnbOwnButton.Connection: break;
            case EnbOwnButton.Help:
                var entries = new List<EnbModernMenuItem> { new("Commands", () => Commands?.Invoke()), new("Net-7 Wiki", () => Wiki?.Invoke()), new("Net-7 Database", () => Database?.Invoke()), new("Contact a GM", () => Support?.Invoke()) };
                if (Report is { } report) entries.Add(new("Send a report to the developer", report));
                if (SaveBox is { } save) entries.Add(new("Save the last minutes (black box)", save));
                Desk.Menu.Show(HelpMenu, "Help", entries, new(at.X, at.Y - 2), true, at);
                break;
            case EnbOwnButton.Social:
                Desk.Menu.Show(SocialMenu, "Social", [new("Friends list", () => Friends?.Invoke()), new("Guild", () => Guild?.Invoke()), new("Group finder", () => GroupFinder?.Invoke())], new(at.X, at.Y - 2), true, at);
                break;
            default: Chosen?.Invoke((EnbOwnButton)index, at); break;
        }
    }

    // ---- the connection

    private int _level, _levelNow;
    private uint _readAt, _countedAt;
    private bool _hasRead;
    private long _received = -1, _sent;
    private double _receives, _sends;
    private Net7ConnectionSample? _sample;
    private LivePerformanceSnapshot? _performance;
    private readonly StringBuilder _text = new(512);
    private string _said = "";

    private void ReadConnection()
    {
        uint now = Desk.Clock();
        if (_hasRead && now - _readAt < ReadEvery) return;
        (_hasRead, _readAt) = (true, now);
        _sample = Connection?.Invoke();
        if (_sample is not { } s) _received = -1; // the next one begins anew
        else if (_received < 0 || s.BytesReceived < _received || s.BytesSent < _sent) (_received, _sent, _countedAt, _receives, _sends) = (s.BytesReceived, s.BytesSent, now, 0, 0);
        else if (now - _countedAt >= CountOver)
        {
            double seconds = (now - _countedAt) / 1000d;
            (_receives, _sends) = ((s.BytesReceived - _received) / seconds, (s.BytesSent - _sent) / seconds);
            (_received, _sent, _countedAt) = (s.BytesReceived, s.BytesSent, now);
        }
        _levelNow = _sample is { } reading ? EnbConnectionTexts.Level(reading) : 0;
        _performance = Performance?.Invoke();
    }

    // Written anew each time somebody reads it, but the same text as long as it says the same.
    private string ConnectionText()
    {
        _text.Clear();
        EnbConnectionTexts.AppendConnectionTip(_text, _sample, _receives, _sends, _performance);
        if (!_text.Equals(_said.AsSpan())) _said = _text.ToString();
        return _said;
    }
}
