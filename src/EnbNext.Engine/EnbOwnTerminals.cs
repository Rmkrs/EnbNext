using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the terminals of a station in the Modern UI, over the client's windows (<see cref="EnbStationView.Window64"/>). The room stays in sight (<see cref="EnbStationView.KeepRoom"/>). The chat asks in each frame.</summary>
internal sealed class EnbOwnTerminals(EnbOwnDesk desk, EnbSClient client)
{
    internal readonly EnbOwnJobs Jobs = new(desk, client);
    internal readonly EnbOwnNet Net = new(desk, client);
    internal readonly EnbOwnRefining Refining = new(desk, client);
    internal readonly EnbOwnAnalysing Analysing = new(desk, client);
    internal readonly EnbOwnMaking Making = new(desk, client);

    public void Follow()
    {
        (client.CockpitView135C as EnbStationView)?.KeepRoom(true);
        Jobs.Follow();
        Net.Follow();
        Refining.Follow();
        Analysing.Follow();
        Making.Follow();
    }

    public void Leave()
    {
        Jobs.Leave();
        Net.Leave();
        Refining.Leave();
        Analysing.Leave();
        Making.Leave();
        (client.CockpitView135C as EnbStationView)?.KeepRoom(false);
    }
}

/// <summary>What the windows of the terminals have in common: one place for all, the frame with the terminal's name, the cross. The three of the laboratory have slots with items (<see cref="EnbOwnLaboratory"/>), the others none.</summary>
internal abstract class EnbOwnTerminal(EnbOwnDesk desk, EnbSClient client) : EnbOwnItemWindow(desk)
{
    public override string Name => "Terminal";

    protected EnbSClient SClient => client;
    protected override int Inventories => 0;

    /// <summary>The station's view while its window counts as open: not any more once the player asked to leave.</summary>
    protected EnbStationView? Station => client.CockpitView135C is EnbStationView { HasWindow: true } station ? station : null;

    /// <summary>The client's window.</summary>
    protected abstract EnbInterfaceWindow? Window { get; }
    protected override bool Stands => Window is not null;
    protected override object? About => Window;
    public override bool Replaces(nuint window) => Window?.Key == window;

    /// <summary>The window in the middle, or where it was left; what it returns is for its content, in units of the Modern UI.</summary>
    protected EnbUiRect Frame(uint terminal, double wide, double high)
    {
        double u = Unit, pad = 10 * u, head = Head, gap = 6 * u;
        double pageWidth = Math.Max(320 * u, Math.Min(Math.Round(wide * u), Desk.Size.Width - 40 * u - pad * 2));
        double pageHeight = Math.Max(200 * u, Math.Min(Math.Round(high * u), Desk.Size.Height - 60 * u - pad * 2 - head - gap));
        double width = pad * 2 + pageWidth, height = pad * 2 + head + gap + pageHeight;
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text(EnbStationNames.Terminal(terminal), new(x, y, pageWidth - head, head), Title, 16 * u);
        Cross(new(bounds.X + width - pad - head, y, head, head), MayClose ? 1 : .45f);
        return new(x, y + head + gap, pageWidth, pageHeight);
    }
}

/// <summary>The jobs of a station: the three kinds, a search and two filters (Next's own, nothing is sent for them), the list, and what the chosen job is about with the way to the places it names.</summary>
internal sealed unsafe class EnbOwnJobs : EnbOwnTerminal
{
    /// <summary>Its places: a kind, the head of a column, a row by its place in the window, the button of a filter (1 levels, 2 sponsors), the list below it and a choice there, the way to a place, and Accept.</summary>
    internal const int Kind = 1, Column = 2, Row = 3, Filter = 4, Choices = 5, Choice = 6, Way = 7, Accept = 8;
    private const int Levels = 1, Sponsors = 2, MostPlaces = 3;
    private const uint PlacesAfter = 1000;

    private static readonly string[] s_kinds = ["Combat", "Trade", "Explore"], s_kindTips = ["Combat jobs", "Trade jobs", "Explore jobs"], s_columns = ["Name", "Level", "Sponsor", "Reward"], s_columnTips = ["Sort by name", "Sort by level", "Sort by sponsor", "Sort by reward"];
    private static readonly double[] s_widths = [.42, .10, .23, .25];

    /// <summary>The sectors a text names, with the jumps from here; and a route to one is asked for: whether it was planned. The host sets them; without them no job shows a place.</summary>
    public Func<string, IReadOnlyList<EnbNamedSector>>? Named;
    public Func<uint, string, bool>? Route;

    private readonly record struct Job(int Id, string Name, string Level, string Sponsor, string Reward);

    private readonly EnbOwnTextBox _search;
    private readonly List<Job> _all = [], _jobs = [];
    private readonly HashSet<int> _seen = [];
    private readonly List<string> _levels = [], _sponsors = [], _choices = [], _lines = [];
    private readonly List<EnbNamedSector> _places = [];
    private EnbJobWindow? _page;
    private int _changes = -1, _first, _top, _drop, _firstChoice, _pressed;
    private bool _anew = true;
    private string _title = "", _text = "", _reward = "";
    private uint _placesAt;
    private (uint Sector, bool Planned)? _route;

    public EnbOwnJobs(EnbOwnDesk desk, EnbSClient client) : base(desk, client)
    {
        _search = MakeLine(32);
        _search.Changed = Anew;
        _search.OtherKey = key =>
        {
            if (key is not (9 or 13 or 0x1B)) return;
            // Escape clears it, Enter and Tab keep it.
            if (key == 0x1B) _search.Editor.Text = "";
            Anew();
            Desk.Type(null);
        };
    }

    protected override EnbInterfaceWindow? Window => Page;
    private EnbJobWindow? Page => Station?.Jobs194 is { Open7C: true } page ? page : null;
    private static bool Waits(EnbJobWindow page) => page.WaitsC4 != EnbJobWindow.ForNothing;
    protected override bool MayClose => Page is not { } page || !Waits(page);
    protected override void CloseTheirs() => Page!.OnAction(EnbJobWindow.ExitId);

    internal int First => _first;

    // Other jobs are shown, from the first one on.
    private void Anew()
    {
        _anew = true;
        _first = 0;
        Dirty();
    }

    protected override bool HasChanged()
    {
        if (Page is not { } page) return false;
        if (page != _page)
        {
            // What he searches for and the filters stay, as long as the client runs.
            (_page, _changes, _first, _drop, _route) = (page, -1, 0, 0, null);
            _seen.Clear();
            if (Desk.Places is not null) PlacesChanged();
        }
        bool changed = page.Changes != _changes;
        if (changed)
        {
            _changes = page.Changes;
            _anew = true;
            bool says = page.Says != EnbJobWindow.SaysNothing && page.WaitsC4 != EnbJobWindow.ForDescription;
            string text = says ? Encoding.Latin1.GetString(page.TextNow) : "";
            (_title, _reward) = says ? (Encoding.Latin1.GetString(page.TitleNow), Encoding.Latin1.GetString(page.RewardNow)) : ("", "");
            if (text != _text)
            {
                (_text, _route) = (text, null);
                ReadPlaces();
            }
            if (page.ChosenCC >= 0) _seen.Add(page.ChosenIdD0);
        }
        // The jumps follow the ship.
        return changed | (_text.Length > 0 && Desk.Clock() - _placesAt > PlacesAfter && ReadPlaces());
    }

    private bool ReadPlaces()
    {
        _placesAt = Desk.Clock();
        var named = string.IsNullOrWhiteSpace(_text) ? null : Named?.Invoke(_text);
        int count = Math.Min(MostPlaces, named?.Count ?? 0);
        bool same = count == _places.Count;
        for (int i = 0; i < count && same; i++) same = named![i] == _places[i];
        if (same) return false;
        _places.Clear();
        for (int i = 0; i < count; i++) _places.Add(named![i]);
        return true;
    }

    // Those of the kind that is shown, by the columns the client's window has, a reward by its number ("1,500" is more than 20 here; retail reads its 1); then those the player wants to see, each once: the server can list a job twice, and the second one outlives its end.
    private void ReadJobs(EnbJobWindow page)
    {
        if (!_anew) return;
        _anew = false;
        _all.Clear();
        for (int i = 0; i < page.JobCount; i++)
        {
            var from = page.JobAt(i);
            if (from->Category != page.CategoryD4) continue;
            var job = new Job(from->Id, Latin(&from->Type), Latin(&from->Level), Latin(&from->Sponsor), Latin(&from->Reward));
            int at = _all.Count;
            while (at > 0 && Compare(page, _all[at - 1], job) > 0) at--;
            _all.Insert(at, job);
        }
        string wanted = _search.Text.Trim();
        _jobs.Clear();
        foreach (var job in _all)
        {
            if (page.Gone.Contains(job.Id) || _jobs.Exists(j => j.Id == job.Id)) continue;
            if (wanted.Length > 0 && !job.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase) && !job.Sponsor.Contains(wanted, StringComparison.OrdinalIgnoreCase)) continue;
            if (_levels.Count > 0 && !_levels.Contains(job.Level) || _sponsors.Count > 0 && !_sponsors.Contains(job.Sponsor)) continue;
            _jobs.Add(job);
        }
    }

    private static int Compare(EnbJobWindow page, in Job a, in Job b)
    {
        int order = Compare(a, b, page.First1EC);
        if (order == 0) order = Compare(a, b, page.Second1F0);
        if (order == 0) order = Compare(a, b, page.Third1F4);
        return page.DownD8 ? -order : order;
    }

    private static int Compare(in Job a, in Job b, int column) => column switch
    {
        0 => string.CompareOrdinal(a.Name, b.Name),
        1 => a.Level.Length != b.Level.Length ? a.Level.Length.CompareTo(b.Level.Length) : string.CompareOrdinal(a.Level, b.Level),
        2 => string.CompareOrdinal(a.Sponsor, b.Sponsor),
        _ => EnbItemNumbers.RewardNumber(a.Reward).CompareTo(EnbItemNumbers.RewardNumber(b.Reward)),
    };

    // ---- what it looks like

    protected override void Build()
    {
        if (Page is not { } page) return;
        ReadJobs(page);
        double u = Unit, text = Letters, small = Small, head = Head, gap = 8 * u, height = RowHeight;
        bool waits = Waits(page);
        var area = Frame(3, 900, 540);
        double tabs = Math.Round(110 * u);
        for (int i = 0; i < s_kinds.Length; i++)
        {
            var tab = new EnbUiRect(area.X + i * (tabs + 4 * u), area.Y, tabs, head);
            Button(Kind, i, s_kinds[i], tab, text, s_kindTips[i], !waits);
            if (i == page.CategoryD4) Picture(EnbModernIcons.Fill(new(1, .85f, .3f), 200), new(tab.X + 4 * u, tab.Bottom - 2 * u, tab.Width - 8 * u, 2 * u));
        }

        double between = 6 * u, sponsors = Math.Round(190 * u), levels = Math.Round(120 * u), left = area.X + s_kinds.Length * (tabs + 4 * u) + gap;
        var sponsor = new EnbUiRect(area.Right - sponsors, area.Y, sponsors, head);
        var level = new EnbUiRect(sponsor.X - between - levels, area.Y, levels, head);
        BuildSearch(new(left, area.Y, Math.Max(80 * u, level.X - between - left), head));
        Button(Filter, Levels, Chosen(_levels, "All levels", "Level ", " levels"), level, text, "Show only jobs of these levels (several at once)");
        Button(Filter, Sponsors, Cut(Chosen(_sponsors, "All sponsors", "", " sponsors"), sponsor.Width - 16 * u, text), sponsor, text, "Show only jobs from these sponsors (several at once)");

        double top = area.Y + head + gap, lists = Math.Round(area.Width * .58);
        BuildList(page, new(area.X, top, lists, area.Bottom - top), waits);
        BuildAbout(page, new(area.X + lists + gap, top, area.Width - lists - gap, area.Bottom - top), waits);
        if (_drop != 0) BuildChoices(page, _drop == Levels ? level : sponsor);
    }

    private void BuildSearch(EnbUiRect bounds)
    {
        double u = Unit;
        Frame(EnbOwnFrameKind.Info, bounds);
        Place(Line, 0, bounds, "Find jobs by name or sponsor");
        _search.Bounds = bounds;
        var inner = new EnbUiRect(bounds.X + 8 * u, bounds.Y, bounds.Width - 16 * u, bounds.Height);
        string typed = _search.Shown.ToString();
        if (typed.Length == 0) Text("Search", inner, Empty, Letters);
        else Text(Cut(typed, inner.Width, Letters), inner, Plain, Letters);
    }

    private static string Chosen(List<string> chosen, string all, string one, string many) => chosen.Count switch { 0 => all, 1 => one + chosen[0], int n => n.ToString(CultureInfo.InvariantCulture) + many };

    private void BuildList(EnbJobWindow page, EnbUiRect list, bool waits)
    {
        double u = Unit, text = Letters, small = Small, head = Head, height = RowHeight;
        Frame(EnbOwnFrameKind.Info, list);
        double rows = list.Y + 4 * u + head + 2 * u;
        int visible = Math.Max(1, (int)((list.Bottom - 6 * u - rows) / height));
        double inner = list.Width - 16 * u, wide = inner - (_jobs.Count > visible ? BarRoom : 0), x = list.X + 8 * u;
        for (int i = 0; i < s_columns.Length; i++)
        {
            bool sorted = page.First1EC == i;
            var cell = new EnbUiRect(x, list.Y + 4 * u, wide * s_widths[i], head);
            Place(Column, i, cell, !sorted ? s_columnTips[i] : page.DownD8 ? "Sorted high to low. Click to reverse." : "Sorted low to high. Click to reverse.");
            Text(s_columns[i], cell, Hover == (Column, i) ? Hot : sorted ? Title : new(.7f, .75f, .85f), small);
            x += cell.Width;
        }
        // The wheel may have left what the player sees before he clicks.
        _top = _first = Math.Clamp(_first, 0, Math.Max(0, _jobs.Count - visible));
        if (_jobs.Count == 0)
            Text(page.JobCount == 0 ? "Waiting for the job list..." : _all.Count > 0 ? "No jobs match the search and filters." : "No jobs of this kind here.", new(list.X + 8 * u, rows, inner, height), new(.75f, .8f, .92f), text);
        for (int n = 0; n < visible && _first + n < _jobs.Count; n++)
        {
            var job = _jobs[_first + n];
            var row = new EnbUiRect(list.X + 4 * u, rows + n * height, list.Width - 8 * u - (inner - wide), height);
            bool chosen = page.ChosenCC >= 0 && page.ChosenIdD0 == job.Id, seen = !chosen && _seen.Contains(job.Id);
            if (!waits) Place(Row, n, row, job.Name + (seen ? "\nYou have seen this job's details" : "\nClick for the job's details"));
            if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), row);
            else if (n % 2 == 1) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), row);
            Light(Row, n, row);
            x = list.X + 8 * u;
            for (int c = 0; c < s_columns.Length; c++)
            {
                double column = wide * s_widths[c], room = column - 8 * u;
                string words = c switch { 0 => job.Name, 1 => job.Level, 2 => job.Sponsor, _ => job.Reward };
                Text(Cut(words, room, text), new(x, row.Y, room, row.Height), chosen ? Hot : seen ? new(.52f, .56f, .66f) : new(.92f, .94f, 1), text);
                x += column;
            }
        }
        ScrollBar(0, new(list.X, rows, list.Width, visible * height), _jobs.Count, visible, _first);
    }

    private void BuildAbout(EnbJobWindow page, EnbUiRect box, bool waits)
    {
        double u = Unit, text = Letters, small = Small, head = Head, height = RowHeight, gap = 8 * u, button = Math.Round(30 * u);
        Frame(EnbOwnFrameKind.Info, box);
        double x = box.X + 10 * u, wide = box.Width - 20 * u, y = box.Y + 8 * u;
        if (!string.IsNullOrWhiteSpace(_title))
        {
            Wrap(_title, wide, 16 * u, _lines);
            foreach (string line in _lines)
            {
                Text(line, new(x, y, wide, head), Title, 16 * u);
                y += head;
            }
            y += 4 * u;
        }
        bool brings = !string.IsNullOrWhiteSpace(_reward);
        double reward = box.Bottom - 10 * u - button - gap - (brings ? height * 2 : 0);
        double each = height + Math.Round(26 * u) + 6 * u, places = reward - _places.Count * each;
        for (int i = 0; i < _places.Count; i++) BuildPlace(i, x, places + i * each, wide);
        Wrap(_text, wide, text, _lines);
        foreach (string line in _lines)
        {
            if (y + height > places) break;
            Text(line, new(x, y, wide, height), new(.88f, .9f, .96f), text);
            y += height;
        }
        if (brings)
        {
            Text("Reward", new(x, reward, wide, height), new(.65f, .7f, .85f), small);
            Text(Cut(_reward, wide, text), new(x, reward + height, wide, height), new(1, .85f, .45f), text);
        }
        if (page.Says != EnbJobWindow.SaysAbout || page.WaitsC4 == EnbJobWindow.ForDescription) return;
        double accepts = Math.Round(120 * u);
        Button(Accept, 0, "Accept", new(box.Right - 10 * u - accepts, box.Bottom - 10 * u - button, accepts, button), text, "Accept this job", MayAccept(page));
    }

    // Retail lets one ask for a job that is gone; the Modern UI does not.
    private static bool MayAccept(EnbJobWindow page) => page is { Says: EnbJobWindow.SaysAbout, IsThere: true, ChosenCC: >= 0 } && !Waits(page);

    private void BuildPlace(int index, double x, double y, double width)
    {
        double u = Unit, small = Small, button = Math.Round(120 * u), high = Math.Round(26 * u), label = Math.Round(80 * u);
        var place = _places[index];
        Text(index == 0 ? "Destination" : "Also named", new(x, y, label, RowHeight), new(.65f, .7f, .85f), small);
        Text(Cut(place.System.Length > 0 ? place.Name + ", " + place.System + " system" : place.Name, width - label, Letters), new(x + label, y, width - label, RowHeight), new(.75f, .9f, 1), Letters);
        double below = y + RowHeight + 2 * u, room = width - label - button - 6 * u;
        string jumps = place.Jumps switch { null => "", 0 => "You are here", 1 => "1 jump from here", int n => n.ToString(CultureInfo.InvariantCulture) + " jumps from here" };
        if (jumps.Length > 0) Text(Cut(jumps, room, small), new(x + label, below, room, high), new(.65f, .7f, .85f), small);
        bool? planned = _route is { } route && route.Sector == place.Sector ? route.Planned : null;
        Button(Way, index, planned switch { true => "Route planned", false => "No route", _ => "Plan route" }, new(x + width - button, below, button, high), small,
            planned switch { true => $"The route to {place.Name} is planned", false => $"No route to {place.Name} is known", _ => $"Plan the route to {place.Name}" }, place.Jumps != 0);
    }

    // All, and each level or sponsor there is of this kind, with those that are chosen; a tick more or less and the list stays.
    private void BuildChoices(EnbJobWindow page, EnbUiRect button)
    {
        double u = Unit, text = Letters, height = RowHeight, gap = Gap;
        bool levels = _drop == Levels;
        var chosen = levels ? _levels : _sponsors;
        // In the server's order: that of two that differ only in the case of their letters is kept.
        var there = new List<string>();
        for (int i = 0; i < page.JobCount; i++)
        {
            var job = page.JobAt(i);
            if (job->Category != page.CategoryD4) continue;
            string one = Latin(levels ? &job->Level : &job->Sponsor);
            if (one.Length > 0 && !there.Contains(one)) there.Add(one);
        }
        foreach (string one in chosen) if (!there.Contains(one)) there.Add(one);
        _choices.Clear();
        _choices.Add(levels ? "All levels" : "All sponsors");
        _choices.AddRange(levels ? there.OrderBy(static v => v.Length).ThenBy(static v => v, StringComparer.Ordinal) : there.OrderBy(static v => v, StringComparer.CurrentCultureIgnoreCase));
        int visible = Math.Min(14, Math.Min(_choices.Count, Math.Max(1, (int)((Desk.Size.Height - button.Bottom - gap * 4) / height))));
        _firstChoice = Math.Clamp(_firstChoice, 0, Math.Max(0, _choices.Count - visible));
        double widest = 0;
        foreach (string choice in _choices) widest = Math.Max(widest, Measure(choice, text));
        double wide = Math.Min(Math.Max(button.Width, widest + 48 * u + BarRoom), 360 * u);
        var drop = new EnbUiRect(Snap(button.Right - wide), Snap(button.Bottom + gap), wide, visible * height + gap * 2);
        Frame(EnbOwnFrameKind.Window, drop, Choices);
        double room = _choices.Count > visible ? BarRoom : 0, scale = Desk.Scale;
        int box = (int)Math.Round(14 * u * scale);
        for (int n = 0; n < visible; n++)
        {
            int i = _firstChoice + n;
            var row = new EnbUiRect(drop.X + 2 * u, drop.Y + gap + n * height, drop.Width - 4 * u - room, height);
            Place(Choice, i, row);
            bool hot = Hover == (Choice, i), on = i == 0 ? chosen.Count == 0 : chosen.Contains(_choices[i]);
            if (hot) Frame(EnbOwnFrameKind.Option, row);
            Picture(EnbModernIcons.Check(box, on, hot, i == 0), new(Snap(row.X + 6 * u), Snap(row.Y + (row.Height - box / scale) / 2), box / scale, box / scale));
            double x = row.X + 12 * u + box / scale;
            Text(Cut(_choices[i], row.Right - x - 4 * u, text), new(x, row.Y, row.Right - x, row.Height), hot || on ? new(1, 1, .3f) : Plain, text);
        }
        ScrollBar(1, new(drop.X, drop.Y + gap, drop.Width, visible * height), _choices.Count, visible, _firstChoice);
    }

    // ---- what the player does

    protected override void Down(int part, int index, bool right)
    {
        _pressed = part == Row && _top + index < _jobs.Count ? _jobs[_top + index].Id : 0;
        if (part is Line or CloseButton or ScrollThumb or ScrollTrack && index == 0) _drop = 0;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (part is not (Filter or Choices or Choice or Way)) _drop = 0;
        switch (part)
        {
            case Kind when !Waits(page) && page.CategoryD4 != index:
                page.OnAction(EnbJobWindow.FirstCategoryId + index);
                _first = 0;
                break;
            case Column: page.OnAction(EnbJobWindow.FirstOrderId + index); break;
            // The job that was pressed, wherever the client has it now; another one that came to lie there is not meant.
            case Row when !Waits(page) && _top + index < _jobs.Count && _jobs[_top + index].Id == _pressed: page.ChooseJob(_pressed); break;
            case Accept when MayAccept(page): page.OnAction(EnbJobWindow.AcceptId); break;
            case Filter:
                _drop = _drop == index ? 0 : index;
                _firstChoice = 0;
                Desk.Sound?.Invoke("TextClick03.wav");
                break;
            case Choice when index < _choices.Count:
                var chosen = _drop == Levels ? _levels : _sponsors;
                if (index == 0)
                {
                    chosen.Clear();
                    _drop = 0;
                }
                else if (!chosen.Remove(_choices[index])) chosen.Add(_choices[index]);
                Anew();
                Desk.Sound?.Invoke("TextClick03.wav");
                break;
            case Way when index < _places.Count && _places[index].Jumps != 0:
                bool planned = Route?.Invoke(_places[index].Sector, _places[index].Name) == true;
                _route = (_places[index].Sector, planned);
                Desk.Sound?.Invoke(planned ? "TextClick01.wav" : "fontclick.wav");
                break;
        }
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Choices or Choice || part is ScrollTrack or ScrollThumb && index == 1) _firstChoice -= by;
        else if (part is Row or Kind or Accept or CloseButton or ScrollTrack or ScrollThumb) _first -= by;
    }

    protected override void Scroll(int bar, int first)
    {
        if (bar == 1) _firstChoice = first;
        else _first = first;
    }

    protected override void Closed()
    {
        _drop = 0;
        _page = null;
        base.Closed();
    }
}

/// <summary>The Intergalactic Net: the page of the station's news in a window. The client's window asks for the page (<see cref="EnbStationNewsWindow"/>); here it gets its place.</summary>
internal sealed class EnbOwnNet(EnbOwnDesk desk, EnbSClient client) : EnbOwnTerminal(desk, client)
{
    private EnbStationNewsWindow? _page;
    private EnbUiRect _area;
    private readonly List<EnbUiRect> _over = [];

    protected override EnbInterfaceWindow? Window => Page;
    private EnbStationNewsWindow? Page => Station?.Web198 is { Open7C: true } page ? page : null;
    protected override void CloseTheirs() => Page!.OnAction(1);

    protected override bool HasChanged()
    {
        if (Page is not { } page || page == _page) return false;
        _page = page;
        _over.Clear();
        if (Desk.Places is not null) PlacesChanged();
        // The page has a mouse of its own; round it is the game's.
        (SClient.Mouse as EnbInterfaceMouse)?.Restore00515400();
        return true;
    }

    internal override void Draw()
    {
        base.Draw();
        Desk.ShowPage(this, EnbWebLinks.StationNews, _area, _over);
    }

    protected override void Build()
    {
        if (Page is null) return;
        _area = Frame(4, 860, 600);
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 120), _area);
        // The page lies over it as soon as it is there.
        Text("Connecting...", new(_area.X, _area.Y + _area.Height / 2 - Head / 2, _area.Width, Head), new(.75f, .8f, .92f), Letters, 1);
    }

    protected override void Closed()
    {
        _page = null;
        base.Closed();
    }
}
