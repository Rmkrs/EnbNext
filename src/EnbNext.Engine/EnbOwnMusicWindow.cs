using System.Globalization;
using EnbNext.Assets;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the music player in a window of the Modern UI on the ported client; retail has none. What plays and how far it is, the piece before, a pause and the next one; whether combat music may take over, whose music plays, the player's own from a
/// folder; and every piece there is, by its race: a click plays it. Left alone the music is retail's (<see cref="EnbMusicPlayer"/>).</summary>
internal sealed class EnbOwnMusicWindow(EnbOwnDesk desk, IEnbInterfaceClient client, Func<EnbMusicPlayer?> music) : EnbOwnPage(desk)
{
    /// <summary>Its places: the bar of the piece; before, play, next; combat music; a race; the line of the own music, its folder, looking there again; a row by its place in the window.</summary>
    internal const int Seek = 1, Before = 2, Play = 3, After = 4, Combat = 5, Race = 6, Mine = 7, Folder = 8, Again = 10, Row = 11;

    private const uint LooksAfter = 250;
    private static readonly EnbRgb s_dim = new(.65f, .7f, .85f), s_words = new(.92f, .94f, 1);

    /// <summary>What it shows of the music: laid out again only when that is another one, the time once a second.</summary>
    private readonly record struct Look(object? Current, bool Paused, int Position, int Duration, int Filled, string Category, object? Library, int Pieces, int Own, string? Error, bool Combat, int Races, int OwnRace);

    private Look _look;
    private uint _lookedAt;
    private bool _wanted, _looked;
    // A heading, or a piece by its place in the library.
    private readonly List<(string? Heading, int Piece)> _rows = [];
    private readonly Dictionary<(string Name, string From, string Kind, string Note), string> _tips = [];
    private EnbUiRect _bar;
    private int _first;
    private object? _pressed;

    public override string Name => "Music";

    /// <summary>The choices of the player (combat music, the races) are others: to be kept.</summary>
    public Action? ChoiceChanged;

    /// <summary>The folder of the own music is to be shown; it is made when it is missing.</summary>
    public Action<string>? OpenFolder;

    internal int First => _first;

    protected override bool Stands => _wanted && client is not EnbSClient { IsLoading: true } && music() is not null;
    protected override void CloseTheirs() => _wanted = false;

    /// <summary>Its button: opened (true) or closed. Without music there is no window.</summary>
    public bool Toggle()
    {
        if (music() is null) return false;
        _wanted = !IsOpen;
        _looked = false;
        Follow();
        Desk.Sound?.Invoke(IsOpen ? "SR_scifielectronic40.wav" : "SR_scifielectronic42.wav");
        return IsOpen;
    }

    /// <summary>In each frame: it does not come back by itself.</summary>
    internal new void Follow()
    {
        if (!Stands) _wanted = false;
        base.Follow();
    }

    internal new void Leave()
    {
        _wanted = false;
        base.Leave();
    }

    protected override void Closed()
    {
        base.Closed();
        _wanted = false;
        _look = default;
    }

    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    // A few times a second.
    protected override bool HasChanged()
    {
        uint now = Desk.Clock();
        if (_looked && now - _lookedAt < LooksAfter || music() is not { } player) return false;
        (_looked, _lookedAt) = (true, now);
        var look = new Look(player.Current, player.Paused, Seconds(player.Position), Seconds(player.Duration), Filled(player), player.Category, player.Library, player.Library.Count, player.OwnCount, player.FolderError, player.CombatMusic, player.Races, player.OwnRace);
        if (look == _look) return false;
        _look = look;
        return true;
    }

    private static int Seconds(double time) => (int)Math.Max(0, Math.Floor(time));
    private static string Time(double time) => (Seconds(time) / 60).ToString(CultureInfo.InvariantCulture) + ":" + (Seconds(time) % 60).ToString("00", CultureInfo.InvariantCulture);
    private static string KindOf(string category) => category switch { "Combat" => "combat", "Planet" => "planet", "Starbase" => "station", _ => "space" };
    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    // The part of the bar that is played, in whole pixels: it is drawn anew only when that is another one.
    private int Filled(EnbMusicPlayer player)
    {
        if (player.Current is null || player.Duration <= 0) return 0;
        double width = Math.Round(440 * Unit), height = Math.Round(8 * Unit);
        return (int)Math.Round(Math.Max(height, width * Math.Clamp(player.Position / player.Duration, 0, 1)) * Desk.Scale);
    }

    // ---- laid out

    protected override void Build()
    {
        if (music() is not { } player) return;
        double u = Unit, text = Letters, small = Small, title = 16 * u, gap = Gap, pad = 10 * u, head = Head, row = RowHeight, wide = Math.Round(440 * u);
        int visible = Math.Clamp((int)(Desk.Size.Height * .42 / row), 6, 16);
        double height = pad * 2 + head + gap + head + 18 * u + gap + 18 * u + gap + Math.Round(38 * u) + gap * 2 + head * 3 + gap * 3 + head + visible * row, width = pad * 2 + wide;
        var bounds = PlaceAt(width, height, Desk.Size.Width - width - 12 * u, Desk.Size.Height * .12);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text("Music", new(x, y, wide - head, head), Title, title);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;

        // What plays: its name, whose it is, of what kind, and how far it is.
        var current = player.Current;
        string name = current?.Name ?? (player.Category.Length == 0 ? "No music here" : player.Paused ? "Paused" : "Between pieces");
        Text(Cut(name, wide, title), new(x, y, wide, head), current is null ? s_dim : Plain, title);
        y += head;
        if (current is not null)
        {
            Text((current.Own ? "Your music" : current.Group) + " · " + KindOf(current.Theme.Type) + " music", new(x, y, wide, 18 * u), s_dim, small);
            Text(Time(player.Position) + " / " + Time(player.Duration), new(x, y, wide, 18 * u), s_dim, small, 2);
        }
        else if (player.Category.Length > 0) Text("Now: " + KindOf(player.Category) + " music", new(x, y, wide, 18 * u), s_dim, small);
        y += 18 * u + gap;
        _bar = new(x, Snap(y + 5 * u), wide, Math.Round(8 * u));
        Place(Seek, 0, new(x, y, wide, 18 * u), current is null ? "How far the piece is" : "Click to play from there");
        int high = (int)Math.Round(_bar.Height * Desk.Scale);
        Picture(EnbModernIcons.Pill((int)Math.Round(_bar.Width * Desk.Scale), high, new(0, 0, 0), 150), _bar);
        if (current is not null && player.Duration > 0)
        {
            int pixels = Filled(player);
            Picture(EnbModernIcons.Pill(pixels, high, Hover.Part == Seek ? new(1, 1, .6f) : new(.35f, .55f, .95f), 230), _bar with { Width = pixels / Desk.Scale });
        }
        y += 18 * u + gap;

        double button = Math.Round(38 * u), space = Math.Round(12 * u), at = x + (wide - button * 3 - space * 2) / 2;
        Symbol(Before, "previous", new(at, y, button, button), "Previous piece\n(near its start: the piece before)");
        Symbol(Play, player.Paused ? "play" : "pause", new(at + button + space, y, button, button), player.Paused ? "Play" : "Pause");
        Symbol(After, "next", new(at + (button + space) * 2, y, button, button), "Next piece");
        y += button + gap * 2;

        Check(Combat, 0, "Combat music", player.CombatMusic, new(x, y, wide, head), player.CombatMusic
            ? "On: when you are attacked, combat music takes over (as the game always did).\nOff: the music plays on."
            : "Off: combat does not interrupt the music.\nOn: when you are attacked, combat music takes over.");
        y += head + gap;
        double label = Math.Round(90 * u), column = Math.Floor((wide - label) / 3), needed = 0;
        Text("Music of", new(x, y, label, head), s_dim, text);
        // Three columns of one width, while each text fits into its own; else each has what its text needs and a third of the rest. (Today
        // the end of "Jenquai (yours)" lies under the box of the Progen.)
        Span<double> columns = stackalloc double[3];
        for (int race = 0; race < 3; race++) needed += columns[race] = Math.Ceiling(Math.Round(16 * u) + 8 * u + Measure(NameOf(race), text) + gap);
        bool fits = columns[0] <= column && columns[1] <= column && columns[2] <= column;
        double left = x + label, more = Math.Floor((wide - label - needed) / 3);
        for (int race = 0; race < 3; race++)
        {
            string whose = EnbMusicPlayer.RaceNames[race];
            double room3 = fits ? column : columns[race] + more;
            Check(Race, race, NameOf(race), player.RaceChosen(race), new(left, y, room3, head),
                "Whether " + whose + " music plays (music for everyone always does).\nWith only your own race chosen, the music is the game's own choice.");
            left += room3;
        }

        string NameOf(int race) => race == player.OwnRace ? EnbMusicPlayer.RaceNames[race] + " (yours)" : EnbMusicPlayer.RaceNames[race];
        y += head + gap;
        string own = "Your music: " + (player.FolderError is { } error ? error : player.OwnCount == 0 ? "none yet" : Number(player.OwnCount) + (player.OwnCount == 1 ? " piece" : " pieces"));
        double folder = WidthOf("Open folder"), again = WidthOf("Look again"), room = wide - folder - again - gap * 3;
        Text(Cut(own, room, text), new(x, y, room, head), s_dim, text);
        Place(Mine, 0, new(x, y, room, head), player.Folder);
        Button(Folder, 0, "Open folder", new(x + wide - folder - again - gap, y, folder, head), text, "Open the folder for your own music:\n" + player.Folder + "\nmp3 or wav files play as space music; put them in its Combat or Planet folder for those moments.");
        Button(Again, 0, "Look again", new(x + wide - again, y, again, head), text, "Read the folder again after adding or removing music.");
        y += head + gap * 2;

        // Every piece, by race: those the music may choose now are bright, the one that plays is lit.
        var library = player.Library;
        _rows.Clear();
        string? group = null;
        for (int i = 0; i < library.Count; i++)
        {
            if (library[i].Group != group) _rows.Add((group = library[i].Group, -1));
            _rows.Add((null, i));
        }
        var list = new EnbUiRect(x, y + head, wide, visible * row);
        Frame(EnbOwnFrameKind.Info, list);
        Text("All music", new(x, y, wide, head), Section, text);
        Text(Number(library.Count) + " pieces", new(x, y, wide, head), s_dim, small, 2);
        y += head;
        Place(ListPart, 0, list);
        _first = Math.Clamp(_first, 0, Math.Max(0, _rows.Count - visible));
        if (library.Count == 0) Text("The music list appears when the music starts.", new(x + 8 * u, y, wide - 16 * u, row), s_dim, text);
        double names = wide - BarRoom - 16 * u - Math.Round(70 * u);
        for (int n = 0; n < visible && _first + n < _rows.Count; n++)
        {
            var (heading, index) = _rows[_first + n];
            var line = new EnbUiRect(x, Snap(y + n * row), wide - BarRoom, row);
            if (heading is not null)
            {
                Text(heading, new(line.X + 8 * u, line.Y, line.Width - 16 * u, line.Height), Title, small);
                continue;
            }
            var piece = library[index];
            string kind = KindOf(piece.Theme.Type);
            bool plays = current is not null && current.Same(piece.Theme), may = player.InPlaylist(piece);
            Place(Row, n, line, TipOf(piece.Name, piece.Own ? "Your music" : piece.Group, kind, may ? "" : piece.Theme.Sector != -1 ? "\n(plays in its own sector)" : "\n(not in the music chosen now)"));
            if (plays) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 46), new(line.X + 2 * u, line.Y, line.Width - 4 * u, line.Height));
            Light(Row, n, line);
            Text(Cut(piece.Name, names, text), new(line.X + 16 * u, line.Y, names, line.Height), plays ? new(1, 1, .6f) : may ? s_words : new(.6f, .64f, .74f), text);
            Text(kind, new(line.X, line.Y, line.Width - 8 * u, line.Height), s_dim, small, 2);
        }
        ScrollBar(0, list, _rows.Count, visible, _first);
    }

    // The wheel brings another piece under a mouse that rests.
    private string TipOf(string name, string from, string kind, string note)
    {
        if (!_tips.TryGetValue((name, from, kind, note), out string? tip))
        {
            if (_tips.Count >= 1024) _tips.Clear();
            _tips[(name, from, kind, note)] = tip = name + "\n" + from + " · " + kind + " music" + note + "\nClick to play it";
        }
        return tip;
    }

    protected override string? Says(int part, int index)
    {
        if (part is Nothing or ListPart) return null;
        foreach (var hit in Hits) if (hit.Part == part && hit.Index == index) return hit.Tip;
        return null;
    }

    private void Symbol(int part, string symbol, EnbUiRect at, string tip)
    {
        double scale = Desk.Scale;
        var face = new EnbUiRect(Snap(at.X), Snap(at.Y), Math.Round(at.Width * scale) / scale, Math.Round(at.Height * scale) / scale);
        Place(part, 0, face, tip);
        bool hot = Hover.Part == part;
        Picture(EnbModernIcons.Button((int)Math.Round(face.Width * scale), (int)Math.Round(face.Height * scale), hot), face);
        int pixels = (int)Math.Round(face.Height * .62 * scale);
        if (EnbModernSymbols.Get(symbol, pixels, hot) is { } image) Picture(image, new(Snap(face.Center.X - pixels / scale / 2), Snap(face.Center.Y - pixels / scale / 2), pixels / scale, pixels / scale));
    }

    private void Check(int part, int index, string label, bool on, EnbUiRect row, string tip)
    {
        double u = Unit, box = Math.Round(16 * u);
        bool hot = Hover == (part, index);
        Place(part, index, row, tip);
        int pixels = (int)Math.Round(box * Desk.Scale);
        Picture(EnbModernIcons.Check(pixels, on, hot), new(Snap(row.X), Snap(row.Center.Y - box / 2), pixels / Desk.Scale, pixels / Desk.Scale));
        Text(label, new(row.X + box + 8 * u, row.Y, row.Width - box - 8 * u, row.Height), hot ? Hot : s_words, Letters);
    }

    // ---- the mouse

    // The piece itself: the list can be another one when the button goes up.
    private object? PieceAt(int index) => music() is { } player && _first + index < _rows.Count && _rows[_first + index] is { Heading: null, Piece: var piece } && piece < player.Library.Count ? player.Library[piece].Theme : null;

    protected override void Down(int part, int index, bool right) => _pressed = part == Row ? PieceAt(index) : null;

    protected override void Click(int part, int index, bool right)
    {
        if (right || music() is not { } player) return;
        switch (part)
        {
            case Play: player.Paused = !player.Paused; break;
            case Before: player.Previous(); break;
            case After: player.Next(); break;
            case Seek:
                if (player.Current is not null && player.Duration > 0 && _bar.Width > 0) player.SeekTo(Math.Clamp((Desk.Pointer.X - _bar.X) / _bar.Width, 0, 1) * player.Duration);
                break;
            case Combat:
                player.CombatMusic = !player.CombatMusic;
                ChoiceChanged?.Invoke();
                break;
            case Race:
                player.ToggleRace(index);
                ChoiceChanged?.Invoke();
                break;
            case Folder: OpenFolder?.Invoke(player.Folder); break;
            case Again: player.Rescan(); break;
            case Row when _pressed is not null && Equals(PieceAt(index), _pressed): player.Play(player.Library[_rows[_first + index].Piece]); break;
            default: return;
        }
        _looked = false;
        Desk.Sound?.Invoke("fontclick.wav");
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part != Nothing) _first = Math.Max(0, _first - 3 * by);
    }

    protected override void Scroll(int bar, int first) => _first = first;
}
