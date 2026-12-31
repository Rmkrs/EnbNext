using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the factions in the Modern UI on the ported client: each in one line with how it stands to the player, as one bar with the number on it; the one he belongs to stands first. Under the mouse, and after a click, stands
/// beside the list what a kill does to the standings (<see cref="EnbFactionKillReactions"/>) and what the faction is about.</summary>
internal sealed unsafe class EnbOwnFactions(EnbOwnDesk desk, EnbOwnCharacter all) : EnbOwnCharacterPage(desk, all)
{
    /// <summary>Its places: the line of a faction, by its place in the player's tree; the three words over the bars; the text beside the list.</summary>
    internal const int Row = 1, Word = 2, Words_ = 3;
    private const int Orders = 22, MostLines = 24;

    /// <summary>How a faction treats the player: below the first it attacks him, from the second on it is his friend (Net7 Client Manager's bands).</summary>
    private const float HostileBelow = -1000, FriendlyFrom = 2000;

    private static readonly EnbRgb s_own = new(.35f, 1, .35f), s_hated = new(1, .25f, .25f), s_loved = new(.35f, .55f, 1), s_neutral = new(1, .72f, .25f), s_note = new(.7f, .74f, .85f), s_helps = new(.4f, .95f, .55f), s_harms = new(1, .42f, .42f);

    private readonly record struct Faction(int Place, string Key, string Name, float Standing);

    /// <summary>A line of the text beside the list: one text, or two columns, each a name with its value.</summary>
    private readonly record struct Line_(string Left, EnbRgb LeftColour, bool Columns = false, string? LeftValue = null, string Right = "", string? RightValue = null, EnbRgb RightColour = default);

    private readonly List<Faction> _factions = [];
    private readonly List<Line_> _lines = [];
    private readonly Dictionary<string, (string Name, string About)> _names = new(StringComparer.Ordinal);
    // The text was made for this one, so wide.
    private (string Key, double Width, double Size) _linesOf;
    private (nint Tree, bool Stops) _state;
    private int _own = -1, _first;
    private string? _chosen, _preview, _shown, _pressed;

    public override string Name => "Factions";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernFactions;
    internal override int Trigger => 6;

    /// <summary>The faction that stays beside the list, by its key; null none.</summary>
    public string? Chosen => _chosen;

    protected override void Forget() => (_chosen, _preview, _shown, _first) = (null, null, null, 0);

    internal void Choose(string key)
    {
        (_chosen, _first) = (key, 0);
        Dirty();
    }

    protected override bool StepBack()
    {
        if (_chosen is null) return false;
        _chosen = null;
        return true;
    }

    // ---- what the player has

    private EnbReputationAuxData* Reputation
    {
        get
        {
            if (Client.PlayerTree12C0 == null) return null;
            var reputation = &((EnbLocalPlayerAuxData*)Client.PlayerTree12C0)->Reputation;
            return reputation->Object.Property.State != 0 ? reputation : null;
        }
    }

    protected override bool HasChanged()
    {
        var reputation = Reputation;
        var state = ((nint)reputation, Stops is not null);
        bool changed = state != _state || reputation != null && reputation->Object.Property.State > 1;
        _state = state;
        // What is said about the one under the mouse goes as soon as the mouse is on nothing of this window.
        return changed | _preview is not null && Hover.Part == Nothing;
    }

    // As the client's window lists them (0058DC20): the first for each number of the server's order, those that have a name.
    private void Read()
    {
        _factions.Clear();
        _own = -1;
        var reputation = Reputation;
        if (reputation == null) return;
        var factions = &reputation->Faction;
        int count = (int)(factions->End - factions->Begin);
        for (int order = 0; order < Orders; order++)
            for (int i = 0; i < count; i++)
            {
                var one = (EnbFactionAuxData*)factions->Begin[i];
                if (one->Order.Value != order) continue;
                string key = TextOf(one->Name.Value);
                if (key.Length > 0) _factions.Add(new(i, key, NameOf(key), float.IsFinite(one->Reaction.Value) ? one->Reaction.Value : 0));
                break;
            }
        string own = TextOf(reputation->Affiliation.Value).Trim();
        if (own.Length == 0) return;
        _own = _factions.FindIndex(f => f.Name.Equals(own, StringComparison.OrdinalIgnoreCase));
        if (_own < 0) _own = _factions.FindIndex(f => f.Key.Equals(own, StringComparison.OrdinalIgnoreCase));
    }

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));

    // One that the client does not know is called by its key, and nothing is said about it.
    private (string Name, string About) WordsOf(string key)
    {
        if (_names.TryGetValue(key, out var known)) return known;
        EnbHeapString name = default;
        name.Construct();
        name.AssignManaged(key);
        string shown = Latin(EnbFactionNames.FindName(&name)), about = shown.Length == 0 ? "" : Latin(EnbFactionNames.FindDescription(&name));
        name.Destruct();
        return _names[key] = (shown.Length == 0 ? key : shown, about);
    }

    private string NameOf(string key) => WordsOf(key).Name;

    /// <summary>The faction of the player's list that is meant by a key, as a ship has it; null: it is not in it.</summary>
    internal string? Find(string key)
    {
        if (key.Length == 0) return null;
        Read();
        string name = NameOf(key);
        int found = _factions.FindIndex(f => f.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (found < 0) found = _factions.FindIndex(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        return found < 0 ? null : _factions[found].Key;
    }

    /// <summary>What it is called.</summary>
    internal string Called(string key) => NameOf(key);

    private static string Number(float standing) => Math.Round(standing).ToString("#,0", CultureInfo.InvariantCulture);

    // ---- how it looks

    // The ends of a bar: none before the desk has them.
    private (EnbTextureImage Left, EnbTextureImage Right)? Stops => null;

    /// <summary>Of a bar of that width: how wide its ends are, and each of its halves.</summary>
    private (double Stop, double Half, double Inner) Parts(double width)
    {
        double stop = Stops is null ? 0 : Math.Round(Math.Round(14 * Unit) * 6 / 13 * Desk.Scale) / Desk.Scale, inner = width - 2 * stop;
        return (stop, Math.Round(inner / 2 * Desk.Scale) / Desk.Scale, inner);
    }

    // Where on the bar a faction leaves the player alone.
    private (double Left, double Right) NeutralOf(EnbUiRect bar)
    {
        var (stop, half, inner) = Parts(bar.Width);
        double middle = bar.X + stop + half;
        return (middle - half * (-HostileBelow / 10000), middle + (inner - half) * (FriendlyFrom / 10000));
    }

    protected override void Build()
    {
        Read();
        double u = Unit, text = 14 * u, small = 12 * u, gap = 4 * u, pad = 10 * u, head = 24 * u, column = 14 * u, rowHeight = Math.Round(26 * u), labelHeight = Math.Round(18 * u), section = Math.Round(8 * u);
        double widest = 0;
        foreach (var faction in _factions) widest = Math.Max(widest, Measure(faction.Name, text));
        double names = Math.Min(Math.Round(240 * u), widest), bars = Math.Round(260 * u), content = Math.Max(Math.Ceiling(8 * u + names + column + bars + 8 * u), Math.Round(300 * u));
        int rows = Math.Max(1, _factions.Count - (_own < 0 ? 0 : 1));
        double width = pad * 2 + content, height = pad * 2 + head + labelHeight + (_own < 0 ? 0 : rowHeight + section) + rows * rowHeight;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text("Factions", new(x, y, content - head, head), Title, 16 * u);
        Cross(new(at.X + width - pad - head, y, head, head));
        y += head;
        double nameX = x + 8 * u, barX = x + content - 8 * u - bars;
        var (neutralLeft, neutralRight) = NeutralOf(new(barX, y, bars, labelHeight));
        double hated = Math.Ceiling(Measure("Hated", small) + 4 * u), neutral = Math.Ceiling(Measure("Neutral", small) + 4 * u), loved = Math.Ceiling(Measure("Loved", small) + 4 * u);
        // The first frame under them comes before the words, whose letters may reach over its edge.
        Frame(EnbOwnFrameKind.Info, new(x, y + labelHeight, content, _own >= 0 ? rowHeight : rows * rowHeight));
        void Over(int index, string word, EnbUiRect area, EnbRgb colour, string tip)
        {
            Place(Word, index, area, tip);
            Text(word, area, Hover == (Word, index) ? new(1, 1, .6f) : colour, small, index);
        }

        Over(0, "Hated", new(barX, y, hated, labelHeight), s_hated, "Hostile below -1,000: its ships attack you on sight.");
        Over(1, "Neutral", new(Snap((neutralLeft + neutralRight) / 2 - neutral / 2), y, neutral, labelHeight), s_neutral, "Neutral from -1,000 to 1,999 (the amber zone on the bars): its ships leave you alone.");
        Over(2, "Loved", new(barX + bars - loved, y, loved, labelHeight), s_loved, "Friendly from 2,000.");
        y += labelHeight;
        void Line(in Faction faction, EnbUiRect row, bool second, bool own)
        {
            Place(Row, faction.Place, row);
            Band(Row, faction.Place, row, second, faction.Key == _chosen, true);
            Text(Cut(faction.Name, names, text), new(nameX, row.Y, names, row.Height), own ? s_own : Plain, text);
            double high = Math.Round(14 * u);
            Gauges(new(barX, Snap(row.Center.Y - high / 2), bars, high), faction.Standing, small);
        }

        if (_own >= 0)
        {
            Line(_factions[_own], new(x, Snap(y), content, rowHeight), false, true);
            y += rowHeight + section;
            Frame(EnbOwnFrameKind.Info, new(x, y, content, rows * rowHeight));
        }
        if (_factions.Count == (_own < 0 ? 0 : 1)) Text("No factions.", new(nameX, y, content, rowHeight), Muted, text);
        for (int i = 0, n = 0; i < _factions.Count; i++)
        {
            if (i == _own) continue;
            Line(_factions[i], new(x, Snap(y + n * rowHeight), content, rowHeight), n % 2 == 1, false);
            n++;
        }

        // Beside it: the one under the mouse, as long as the mouse stays on this window, else the one that was clicked.
        if (Hover.Part == Row) _preview = _factions.Find(f => f.Place == Hover.Index).Key;
        else if (Hover.Part == Nothing) _preview = null;
        if (_chosen is not null && !_factions.Exists(f => f.Key == _chosen)) _chosen = null;
        string? shown = _preview ?? _chosen;
        if (shown != _shown) (_shown, _first) = (shown, 0);
        int found = shown is null ? -1 : _factions.FindIndex(f => f.Key == shown);
        if (found >= 0) BuildPane(_factions[found], found == _own);
    }

    // How much he is hated grows to the left, how much he is loved to the right (0058E740); over them the part in which he is left alone, and the number.
    private void Gauges(EnbUiRect bar, float standing, double size)
    {
        var (stop, half, inner) = Parts(bar.Width);
        var (love, hate) = EnbPlayerFactions.Gauges(standing);
        EnbUiRect left = new(bar.X + stop, bar.Y, half, bar.Height), right = new(left.Right, bar.Y, inner - half, bar.Height);
        if (Desk.Models["tsi30a", "HATE_BAR00"] is { } hates) Model(hates, left).Filled = hate;
        if (Desk.Models["tsi30a", "LOVE_BAR00"] is { } loves) Model(loves, right).Filled = love;
        var (from, to) = NeutralOf(bar);
        Picture(EnbModernIcons.Fill(s_neutral, 95), new(Snap(from), bar.Y, Snap(to) - Snap(from), bar.Height));
        if (Stops is { } stops)
        {
            Picture(stops.Left, new(left.X - stop, bar.Y, stop, bar.Height));
            Picture(stops.Right, new(right.Right, bar.Y, stop, bar.Height));
        }
        Text(Number(standing), bar, Plain, size, 1);
    }

    private static (string, EnbRgb) StanceOf(float standing) => standing < HostileBelow ? ("hostile", s_hated) : standing >= FriendlyFrom ? ("friendly", s_own) : ("neutral", s_neutral);

    // As high as its text, up to 24 lines and the larger part of the screen; what is longer has a bar. It touches the window, so that the mouse comes from a line to it without leaving the factions.
    private void BuildPane(in Faction faction, bool own)
    {
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, head = 24 * u, line = Math.Round(18 * u), width = Math.Round(480 * u), wide = width - pad * 2;
        Say(faction.Key, wide, text);
        double wanted = pad * 2 + head + gap + line * (own ? 2 : 1) + gap * 2 + Math.Clamp(_lines.Count, 1, MostLines) * line, height = Math.Min(wanted, Math.Max(head * 4, Math.Round(Desk.Size.Height * .6)));
        var pane = new EnbUiRect(Snap(Bounds.Right <= Desk.Size.Width - width ? Bounds.Right : Math.Max(0, Bounds.X - width)), Snap(Math.Clamp(Bounds.Y, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Frame(EnbOwnFrameKind.Window, pane, Pane);
        double x = pane.X + pad, y = pane.Y + pad;
        Text(Cut(faction.Name, wide - head - gap, title), new(x, y, wide - head, head), own ? s_own : Plain, title);
        ClosePane(new(pane.Right - pad - head, y, head, head));
        y += head + gap;
        if (own)
        {
            Text("You are affiliated with this faction.", new(x, y, wide, line), s_own, text);
            y += line;
        }
        var (stance, colour) = StanceOf(faction.Standing);
        Text("Reaction: " + Number(faction.Standing) + "  (" + stance + ")", new(x, y, wide, line), colour, text);
        y += line + gap * 2;
        double bottom = pane.Bottom - pad;
        int visible = Math.Max(1, (int)Math.Round((bottom - y) / line));
        if (_lines.Count > visible)
        {
            wide -= BarRoom;
            Say(faction.Key, wide, text);
        }
        _first = Math.Clamp(_first, 0, Math.Max(0, _lines.Count - visible));
        Place(Words_, 0, new(x, y, wide, Math.Max(0, bottom - y)));
        double column = Math.Floor((wide - 16 * u) / 2), values = Math.Ceiling(Measure("-100%*", text) + 4 * u);
        void Cell(string label, string? value, EnbRgb of, double left, double top)
        {
            if (label.Length == 0) return;
            if (value is null)
            {
                Text(Cut(label, column, text), new(left, top, column, line), of, text);
                return;
            }
            Text(Cut(label, column - values, text), new(left, top, column - values, line), new(.92f, .94f, 1), text);
            Text(value, new(left, top, column, line), of, text, 2);
        }

        for (int i = 0; i < visible && _first + i < _lines.Count; i++)
        {
            var one = _lines[_first + i];
            double top = y + i * line;
            if (!one.Columns)
            {
                Text(one.Left, new(x, top, wide, line), one.LeftColour, text);
                continue;
            }
            Cell(one.Left, one.LeftValue, one.LeftColour, x, top);
            Cell(one.Right, one.RightValue, one.RightColour, x + column + 16 * u, top);
        }
        ScrollBar(0, new(x, y, wide + BarRoom, visible * line), _lines.Count, visible, _first);
    }

    // ---- what is said about a faction

    private void Say(string key, double width, double size)
    {
        if (_linesOf == (key, width, size)) return;
        _linesOf = (key, width, size);
        _lines.Clear();
        string name = NameOf(key);
        void Words(string words, EnbRgb colour)
        {
            foreach (string line in Wrapped(words, width, size)) _lines.Add(new(line, colour));
        }

        // What the loss of one of its ships does to all, its own standing too; and which other kills change its own.
        List<(EnbFactionKillReaction Kill, string Name)> effects = [], changes = [];
        foreach (var kill in EnbFactionKillReactions.All)
        {
            if (kill.Killed == key) effects.Add((kill, NameOf(kill.Affected)));
            if (kill.Affected == key && kill.Killed != key) changes.Add((kill, NameOf(kill.Killed)));
        }
        bool estimated = false;
        void Pairs(string helps, string harms, IEnumerable<(EnbFactionKillReaction Kill, string Name)> kills)
        {
            var all = kills.ToLookup(k => Math.Sign(k.Kill.Multiplier));
            var (left, right) = (all[1].ToArray(), all[-1].ToArray());
            _lines.Add(new(helps, s_helps, true, null, harms, null, s_harms));
            for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
            {
                var (a, b) = (i < left.Length ? left[i] : default, i < right.Length ? right[i] : default);
                estimated |= a.Kill.Estimated || b.Kill.Estimated;
                _lines.Add(new(a.Name ?? "", s_helps, true, a.Name is null ? null : Percent(a.Kill), b.Name ?? "", b.Name is null ? null : Percent(b.Kill), s_harms));
            }
            if (left.Length + right.Length == 0) Words("None known.", s_note);
        }

        // The larger ones first, then by the name; of two that are equal in both the gain first, for the second list.
        static IOrderedEnumerable<(EnbFactionKillReaction Kill, string Name)> Sorted(List<(EnbFactionKillReaction Kill, string Name)> kills) => kills.OrderByDescending(k => Math.Abs(k.Kill.Multiplier)).ThenBy(k => k.Name);
        if (effects.Count == 0 && changes.Count == 0) Words("No known kill reactions.", s_note);
        else
        {
            if (effects.Count > 0)
            {
                Words("Killing a " + name + " ship", Title);
                Pairs("Raises", "Lowers", Sorted(effects));
                float net = EnbFactionKillReactions.Net(key);
                bool even = Math.Abs(net) < .01f;
                Words("Overall: " + (even ? "even" : Math.Abs(net).ToString("0.#", CultureInfo.InvariantCulture) + "x " + (net > 0 ? "gain" : "loss")), even ? s_note : net > 0 ? s_helps : s_harms);
            }
            if (changes.Count > 0)
            {
                _lines.Add(new("", s_note));
                Words(name + " standing, when you kill another faction's ship", Title);
                Pairs("Raised by killing", "Lowered by killing", Sorted(changes).ThenByDescending(k => k.Kill.Multiplier));
            }
            _lines.Add(new("", s_note));
            Words("Percentages of what the kill costs with the killed ship's own faction (Net-7 Wiki faction chart)." + (estimated ? " * Estimated: no Alliance ships are known." : ""), s_note);
        }
        if (WordsOf(key).About is not { Length: > 0 } about) return;
        _lines.Add(new("", s_note));
        Words(about, Plain);
    }

    private static string Percent(in EnbFactionKillReaction kill) => (kill.Multiplier > 0 ? "+" : "") + (kill.Multiplier * 100).ToString("0", CultureInfo.InvariantCulture) + "%" + (kill.Estimated ? "*" : "");

    // ---- what a click does

    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Pane or PaneCross or Words_ or ScrollTrack or ScrollThumb) _first = Math.Max(0, _first - 3 * by);
    }

    // The faction of a place of the tree can become another one while the button is held.
    protected override void Down(int part, int index, bool right)
    {
        base.Down(part, index, right);
        _pressed = part == Row ? KeyAt(index) : null;
    }

    /// <summary>The faction at that place of the tree, as listed last.</summary>
    internal string? KeyAt(int place) => _factions.Find(f => f.Place == place).Key;

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        switch (part)
        {
            case PaneCross:
                _chosen = null;
                Desk.Sound?.Invoke("Roll_Select02b.wav");
                break;
            case Row when KeyAt(index) is { } key && key == _pressed:
                (_chosen, _first) = (_chosen == key ? null : key, 0);
                Desk.Sound?.Invoke("fontclick.wav");
                break;
        }
    }
}
