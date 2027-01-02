using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the menu of multibox in both looks: over the button that opens it a box with a switch or a slider for each option. It stays open while the player chooses; a press beside it, Escape and another program in front close it.
/// What is chosen is kept at once, through <see cref="EnbNextOptions.Keep"/> as everything else; the size of the names, while its slider is held, when that is let go.</summary> <param name="options">The options of Next's own; null: there are none.</param> <param name="host">Which interface the player has, and whether these
/// options are one set for all his characters.</param>
internal sealed class EnbOwnMultiboxMenu(EnbOwnDesk desk, Func<EnbNextOptions?> options, EnbOwnThingsHost host) : EnbOwnRetailWindow(desk), IDisposable
{
    internal const int Panel = 1, Switch = 2, Lower = 3, Higher = 4, Track = 5, Plain = 6;
    private const string Opens = "SR_scifielectronic40.wav", Shuts = "SR_scifielectronic42.wav";
    private static readonly EnbRgb s_white = new(1, 1, 1), s_yellow = new(1, 1, .1f), s_green = new(.1f, 1, .1f), s_line = new(.35f, .45f, .75f);

    /// <summary>A heading, a switch (<paramref name="Is"/>, <paramref name="Turn"/>) or a slider over so many values (<paramref name="Value"/>, <paramref name="Set"/>).</summary>
    internal sealed record Row(string Key, Func<EnbMultiboxOptions, string> Says, Func<EnbMultiboxOptions, bool>? Is = null, Func<EnbMultiboxOptions, EnbMultiboxOptions>? Turn = null,
        int Count = 0, Func<EnbMultiboxOptions, int>? Value = null, Func<EnbMultiboxOptions, int, EnbMultiboxOptions>? Set = null)
    {
        public bool IsHeading => Is is null && Count == 0;
    }

    private static Row Heading(string text) => new(text, _ => text);
    private static Row Option(string key, string text, Func<EnbMultiboxOptions, bool> its, Func<EnbMultiboxOptions, EnbMultiboxOptions> turn) => new(key, _ => text, its, turn);

    /// <summary>The one that is not among the options: they are kept for each character, or one set for all.</summary>
    internal const string Scope = "scope";

    /// <summary>Neither is this one: which of his saved groups this client plays with. It starts and ends nobody.</summary>
    internal const string Saved = "group";

    /// <summary>Nor these three: one client large and the others as small pictures, how large their names stand in them, and whether these show no interface in space (<see cref="IEnbOwnFocus"/>).</summary>
    internal const string Focus = "focus", NameSize = "focusname", Hides = "focushides";

    /// <summary>In their order.</summary>
    internal static readonly Row[] Rows =
    [
        Heading("General"),
        new(Scope, static _ => "", Count: 2),
        Option("panel", "Show My Characters panel", static o => o.ShowCharacterPanel, static o => o with { ShowCharacterPanel = !o.ShowCharacterPanel }),
        new(Saved, static _ => "", Count: 1),
        Option(Focus, "Focus mode", static _ => false, static o => o),
        new(NameSize, static _ => "", Count: IEnbOwnFocus.BiggestName - IEnbOwnFocus.SmallestName + 1),
        Option(Hides, "Hide interface in thumbnails", static _ => false, static o => o),
        Option("presence", "Combine Discord presence", static o => o.CombinePresence, static o => o with { CombinePresence = !o.CombinePresence }),
        Option("invite", "Invite all after group launch", static o => o.InviteAfterLaunch, static o => o with { InviteAfterLaunch = !o.InviteAfterLaunch }),
        Heading("Space"),
        Option("target", "Follow leader's target", static o => o.FollowLeaderTarget, static o => o with { FollowLeaderTarget = !o.FollowLeaderTarget }),
        Option("fire", "Follow leader's Fire All", static o => o.FollowLeaderFire, static o => o with { FollowLeaderFire = !o.FollowLeaderFire }),
        Option("dock", "Follow leader's dock and land", static o => o.FollowLeaderDock, static o => o with { FollowLeaderDock = !o.FollowLeaderDock }),
        Option("wormhole", "Follow leader's wormholes", static o => o.FollowLeaderWormhole, static o => o with { FollowLeaderWormhole = !o.FollowLeaderWormhole }),
        Option("harvest", "Shared harvesting", static o => o.SharedHarvest, static o => o with { SharedHarvest = !o.SharedHarvest }),
        Option("reactor", "Reactor in group frame", static o => o.SharedReactor, static o => o with { SharedReactor = !o.SharedReactor }),
        new("shortcuts", static o => "Alt shortcut buttons: " + o.ShortcutButtons, Count: 13, Value: static o => o.ShortcutButtons, Set: static (o, value) => o with { ShortcutButtons = value }),
        new("formation", static o => "Formation after launch: " + EnbMultiboxOptions.FormationName(o.AutoFormation), Count: 4, Value: static o => o.AutoFormation, Set: static (o, value) => o with { AutoFormation = value }),
        Heading("Station"),
        Option("launch", "Follow leader's station launch", static o => o.FollowLeaderLaunch, static o => o with { FollowLeaderLaunch = !o.FollowLeaderLaunch }),
        Option("inside", "Follow leader inside stations", static o => o.FollowLeaderStation, static o => o with { FollowLeaderStation = !o.FollowLeaderStation }),
        Option("spawn", "Arrive at leader's spawn point", static o => o.SharedStationSpawn, static o => o with { SharedStationSpawn = !o.SharedStationSpawn }),
        new("distance", static o => "Station follow distance: " + o.StationFollowDistance, Count: 30, Value: static o => o.StationFollowDistance - 1, Set: static (o, value) => o with { StationFollowDistance = value + 1 }),
    ];

    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private (EnbMultiboxOptions? Options, bool IsForAll, bool IsModern, EnbUiRect Button, IReadOnlyList<string>? Groups, int Chosen, bool HasFocus, int NameSize, bool Hides) _state;
    private Func<EnbUiRect>? _button;
    private int _word, _slides = -1;
    // Whose size of the names is another since the slider is held, and not kept yet: each keeping writes a file.
    private IEnbOwnFocus? _unkept;
    private EnbUiRect _track;

    public override string Name => "Multibox";
    protected internal override int Layer => OverAll;
    protected internal override bool IsMenu => true;
    protected override bool EndsWithSector => true;
    protected override double Unit => _state.IsModern ? base.Unit : 1;

    /// <summary>The player has multibox switched on: then there is a button for it, in both interfaces.</summary>
    public bool HasButton => options() is { Kept.Multibox.Enabled: true };

    /// <summary>The button was pressed. <paramref name="button"/>: where it is seen now, in units of the desk; asked in each frame while the menu is open, and one without a width closes it.</summary>
    public void Toggle(Func<EnbUiRect> button)
    {
        if (IsOpen) Shut();
        else if (HasButton)
        {
            _button = button;
            host.Characters.LookForGroups();
            if (Open()) Desk.Sound?.Invoke(Opens);
        }
    }

    /// <summary>The key of "My characters": as the line of this menu that shows the panel or not.</summary>
    public void TogglePanel()
    {
        if (!HasButton || options() is not { } own) return;
        own.Keep(own.Kept with { Multibox = own.Kept.Multibox with { ShowCharacterPanel = !own.Kept.Multibox.ShowCharacterPanel } });
        host.Characters.Claim();
        Desk.Sound?.Invoke(Opens);
    }

    private void Shut()
    {
        Close();
        Desk.Sound?.Invoke(Shuts);
    }

    /// <summary>Once a frame: the player may have switched multibox off, or the button is gone.</summary>
    public void Step()
    {
        if (IsOpen && (!HasButton || _button!().Width <= 0)) Close();
    }

    // On the button it only closes, and that press is not one for the button too.
    internal override bool PressedBeside(EnbUiPoint point)
    {
        bool own = _button!().Contains(point);
        if (own) Shut();
        else Close();
        return own;
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (!base.Key(in e)) return false;
        Desk.Sound?.Invoke(Shuts);
        return true;
    }

    protected override void Closed()
    {
        _slides = -1;
        KeepSize();
    }

    private void KeepSize()
    {
        var focus = _unkept;
        _unkept = null;
        focus?.KeepSize();
    }

    protected override bool HasChanged()
    {
        if (options() is not { } own) return false;
        var focus = host.Focus();
        var now = (own.Kept.Multibox, host.Scopes.IsForAll(IEnbOwnScopes.Multibox) == true, host.Options().ModernUi, _button!(), host.Characters.Groups, host.Characters.Chosen, focus is { IsOn: true }, focus?.NameSize ?? IEnbOwnFocus.SmallestName, focus is { HidesInterface: true });
        if (now == _state) return false;
        _state = now;
        return true;
    }

    private int ValueOf(Row row) => row.Key switch { Scope => _state.IsForAll ? 1 : 0, Saved => _state.Chosen, NameSize => _state.NameSize - IEnbOwnFocus.SmallestName, _ => row.Value!(_state.Options!) };
    private bool IsOn(Row row) => row.Key switch { Focus => _state.HasFocus, Hides => _state.Hides, _ => row.Is!(_state.Options!) };
    private int CountOf(Row row) => row.Key == Saved ? 1 + (_state.Groups?.Count ?? 0) : row.Count;
    private string TextOf(Row row) => row.Key switch
    {
        Scope => "Settings for: " + (_state.IsForAll ? "All characters" : "Each character"),
        Saved => "Group: " + (_state.Chosen > 0 && _state.Groups is { } groups && _state.Chosen <= groups.Count ? groups[_state.Chosen - 1] : "None"),
        NameSize => "Thumbnail name size: " + _state.NameSize,
        _ => row.Says(_state.Options!),
    };

    // ---- what is chosen

    protected override void Down(int part, int index, bool right)
    {
        if (right || PressedButton != 1 || part is not (Switch or Lower or Higher or Track)) return;
        var row = Rows[index];
        switch (part)
        {
            case Switch when row.Key == Focus:
                host.Focus()?.Set(!_state.HasFocus);
                Chosen();
                break;
            case Switch when row.Key == Hides:
                host.Focus()?.SetHidesInterface(!_state.Hides);
                Chosen();
                break;
            case Switch:
                Keep(row.Turn!(_state.Options!));
                if (row.Key == "panel") host.Characters.Claim();
                break;
            case Lower: Set(row, ValueOf(row) - 1); break;
            case Higher: Set(row, ValueOf(row) + 1); break;
            default:
                foreach (var hit in Hits) if ((hit.Part, hit.Index) == (Track, index)) _track = hit.Bounds;
                _slides = index;
                Slide(PressPoint);
                break;
        }
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (_slides >= 0) Slide(to);
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        _slides = -1;
        KeepSize();
        return true; // each did what it does when it was pressed
    }

    private static double ThumbLength(double track, int count) => Math.Max(16, track / count);

    private void Slide(EnbUiPoint to)
    {
        var row = Rows[_slides];
        int count = CountOf(row);
        double thumb = ThumbLength(_track.Width, count), way = Math.Max(1, _track.Width - thumb);
        Set(row, (int)Math.Clamp(Math.Round((to.X - _track.X - thumb / 2) / way * (count - 1)), 0, count - 1));
    }

    private void Set(Row row, int value)
    {
        if (value < 0 || value >= CountOf(row) || value == ValueOf(row)) return;
        switch (row.Key)
        {
            case Scope:
                host.Scopes.SetForAll(IEnbOwnScopes.Multibox, value == 1);
                Chosen();
                break;
            case Saved:
                host.Characters.Choose(value);
                Chosen();
                break;
            case NameSize:
                int size = IEnbOwnFocus.SmallestName + value;
                if (_slides < 0) host.Focus()?.SetNameSize(size);
                else (_unkept = host.Focus())?.ShowNameSize(size);
                Chosen();
                break;
            default: Keep(row.Set!(_state.Options!, value)); break;
        }
    }

    private void Keep(EnbMultiboxOptions now)
    {
        if (options() is not { } own) return;
        own.Keep(own.Kept with { Multibox = now });
        Chosen();
    }

    // A slider that goes with the mouse is still. What was chosen counts from here on, not from the next frame.
    private void Chosen()
    {
        if (_slides < 0) Desk.Sound?.Invoke(Opens);
        HasChanged();
        Dirty();
    }

    // ---- what is seen

    // The line the mouse is on, or the one it holds.
    private bool IsLit(int row) => _slides == row || Hover.Part >= Switch && Hover.Index == row || Held.Part >= Switch && Held.Index == row;

    protected override void Build()
    {
        if (_state.Options is null) return;
        Group = EnbUiGroup.None;
        if (_state.IsModern) BuildModern();
        else BuildClassic();
    }

    private double Width(string text) => _ruler.Set(text) ? Units(_ruler.Width) : 0;

    private void Write(string text, double x, EnbUiRect line, EnbRgb colour)
    {
        if (_word == _words.Count) _words.Add(new("FONT_SMALL"));
        var word = _words[_word++];
        if (word.Set(text)) PutText(word, x, line.Center.Y - Units(word.Height) / 2, colour);
    }

    private void Part(string file, string? part, string? picture, EnbUiRect bounds, EnbUiRect? design = null, bool lit = false)
    {
        if (Desk.Models[file, part, picture] is { } art) Model(art, bounds, design).Lit = lit;
    }

    // On the art of the options (opt04a.w3d) and of retail's sliders, which are for a screen of 640 x 480.
    private void BuildClassic()
    {
        _word = 0;
        if (!_ruler.Set("H") || Desk.Models["opt04a", "CHECK00"] is not { } box) return;
        double kx = Desk.Size.Width / 640, ky = Desk.Size.Height / 480, text = Units(_ruler.Height), pad = 8 * kx, gap = 6 * kx;
        double checkWide = box.Design.Width * kx, checkHigh = box.Design.Height * ky, arrow = 16 * kx, way = 96 * kx, high = 16 * ky, row = Math.Max(text, Math.Max(checkHigh, high)) + 5 * ky;
        double words = 0, height = pad * 2;
        foreach (var its in Rows) (words, height) = (Math.Max(words, Width(TextOf(its))), height + (its.IsHeading ? row + 2 * ky : row));
        // It never lies over its own button, where a second press on that does not close it: when the lines do not all fit over the button, they come closer together.
        double less = Math.Max(0, height - (_state.Button.Y - 4)) / Rows.Length;
        if (row - less >= text) (row, height) = (row - less, height - less * Rows.Length);
        double slider = arrow * 2 + way, width = pad * 2 + checkWide + gap + words + gap + slider;
        Put(width, height, 4);
        double y = Bounds.Y + pad, left = Bounds.X + pad, textX = left + checkWide + gap, sliderX = Bounds.Right - pad - slider;
        for (int i = 0; i < Rows.Length; i++)
        {
            var its = Rows[i];
            if (its.IsHeading)
            {
                Write(TextOf(its), left, new(left, y + 2 * ky, width - pad * 2, row), s_green);
                y += row + 2 * ky;
                continue;
            }

            var line = new EnbUiRect(Bounds.X + pad / 2, y, width - pad, row);
            y += row;
            bool lit = IsLit(i);
            if (lit) Frame(EnbOwnFrameKind.Option, line);
            Place(its.Is is null ? Plain : Switch, i, line, EnbOptionAbouts.Multibox[its.Key]);
            if (its.Is is not null) Part("opt04a", "CHECK00", IsOn(its) ? "if_check_on.tga" : "if_check_off.tga", new(left, line.Center.Y - checkHigh / 2, checkWide, checkHigh));
            Write(TextOf(its), textX, line, lit ? s_yellow : s_white);
            if (its.Count == 0) continue;
            var (lower, track, higher, thumb) = SliderOf(i, sliderX, line.Center.Y, arrow, high, way, high);
            Part("opt04a", "TRACK04", null, track);
            Part("slider_lt", null, null, lower, new(-1, -8, 16, 16), Hover == (Lower, i));
            Part("slider_rt", null, null, higher, new(-15, -8, 16, 16), Hover == (Higher, i));
            if (Desk.Models.Thumb((int)Math.Round(thumb.Width / kx)) is { } art) Model(art, thumb);
        }
    }

    // An arrow, the track and the other arrow beside each other, and the thumb on the track.
    private (EnbUiRect Lower, EnbUiRect Track, EnbUiRect Higher, EnbUiRect Thumb) SliderOf(int row, double x, double middle, double arrow, double arrowHigh, double way, double high)
    {
        int count = CountOf(Rows[row]);
        var lower = new EnbUiRect(x, middle - arrowHigh / 2, arrow, arrowHigh);
        var track = new EnbUiRect(lower.Right, middle - high / 2, way, high);
        var higher = new EnbUiRect(track.Right, lower.Y, arrow, arrowHigh);
        double length = ThumbLength(way, count);
        string? about = EnbOptionAbouts.Multibox[Rows[row].Key];
        Place(Lower, row, lower, about);
        Place(Higher, row, higher, about);
        Place(Track, row, track, about);
        return (lower, track, higher, new(track.X + (way - length) * ValueOf(Rows[row]) / Math.Max(1, count - 1), track.Y, length, high));
    }

    // Over the button and flush with it, wholly on the screen.
    private void Put(double width, double height, double above)
    {
        var button = _state.Button;
        Bounds = new(Snap(Math.Clamp(button.X, 0, Math.Max(0, Desk.Size.Width - width))), Snap(Math.Clamp(button.Y - height - above, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Panel, -1);
    }

    private void BuildModern()
    {
        double u = Unit, text = 14 * u, pad = Math.Round(10 * u), gap = Math.Round(8 * u), row = Math.Round(24 * u), check = Math.Round(14 * u), arrow = Math.Round(16 * u), way = Math.Round(120 * u), high = Math.Round(12 * u);
        double words = 0, height = pad * 2;
        foreach (var its in Rows) (words, height) = (Math.Max(words, Measure(TextOf(its), text)), height + (its.IsHeading ? row + Math.Round(2 * u) : row));
        double slider = arrow * 2 + way, width = Math.Ceiling(pad * 2 + check + gap + words + gap * 2 + slider);
        Put(width, height, 4 * u);
        double y = Bounds.Y + pad, left = Bounds.X + pad, textX = left + check + gap, sliderX = Bounds.Right - pad - slider;
        for (int i = 0; i < Rows.Length; i++)
        {
            var its = Rows[i];
            if (its.IsHeading)
            {
                y += Math.Round(2 * u);
                Label(TextOf(its), new(left, y, width - pad * 2, row), new(1, .85f, .3f), text);
                y += row;
                continue;
            }

            var line = new EnbUiRect(Bounds.X + pad / 2, y, width - pad, row);
            y += row;
            bool lit = IsLit(i);
            if (lit) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), line);
            Place(its.Is is null ? Plain : Switch, i, line, EnbOptionAbouts.Multibox[its.Key]);
            if (its.Is is not null) Symbol(EnbModernIcons.Check(Pixels(check), IsOn(its), lit), left, line.Center.Y - Units(Pixels(check)) / 2);
            Label(TextOf(its), line with { X = textX }, lit ? new(1, 1, .45f) : new(.9f, .93f, 1), text);
            if (its.Count == 0) continue;
            var (lower, track, higher, thumb) = SliderOf(i, sliderX, line.Center.Y, arrow, arrow, way, high);
            if (EnbModernSymbols.Get("back", Pixels(arrow), Hover == (Lower, i)) is { } back) Symbol(back, lower.X, lower.Y);
            if (EnbModernSymbols.Get("submenu", Pixels(arrow), Hover == (Higher, i)) is { } forward) Symbol(forward, higher.X, higher.Y);
            Picture(EnbModernIcons.Fill(new(.02f, .03f, .08f), 220), track);
            double thin = Math.Max(1, Math.Round(u * Desk.Scale)) / Desk.Scale;
            var edge = EnbModernIcons.Fill(s_line, 255);
            Picture(edge, track with { Height = thin });
            Picture(edge, track with { Y = track.Bottom - thin, Height = thin });
            Picture(edge, track with { Width = thin });
            Picture(edge, track with { X = track.Right - thin, Width = thin });
            Picture(EnbModernIcons.Fill(lit ? new(1, 1, .45f) : new(.55f, .72f, 1), 230), thumb with { X = Snap(thumb.X), Width = Snap(thumb.Width) });
        }
    }

    // In the middle of the line by its picture, and not by its capitals.
    private void Label(string text, EnbUiRect line, EnbRgb colour, double size)
    {
        if (Text(text, line, colour, size) is { } its) its.Show(its.Texture!, its.Bounds with { Y = Snap(line.Center.Y - its.Bounds.Height / 2) });
    }

    private int Pixels(double units) => (int)Math.Round(units * Desk.Scale);
    private void Symbol(EnbTextureImage picture, double x, double y) => Picture(picture, new(Snap(x), Snap(y), Units(picture.Width), Units(picture.Height)));

    public void Dispose()
    {
        KeepSize(); // the game can end while the slider is held
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }
}
