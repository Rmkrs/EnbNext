using System.Globalization;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the missions in the Modern UI on the ported client: all of them, each in one line with what is to be done now and the time that is left. A click opens the whole text beside the list, with the buttons to follow it, for
/// the wiki, and to give it up, which is asked about, or to take it away when it is over. The words are those of the client's own window (<see cref="EnbMissionWindow"/>).</summary>
internal sealed unsafe class EnbOwnMissions(EnbOwnDesk desk, EnbOwnCharacter all) : EnbOwnCharacterPage(desk, all)
{
    /// <summary>Its places, all by the id of the mission: its line; its text; follow, wiki, give up or take away, and the answers to the question.</summary>
    internal const int Row = 1, Words_ = 2, Track = 3, Wiki = 4, GiveUp = 5, Yes = 6, No = 7;
    private const int Most = EnbMissionWindow.Missions, MostLines = 22;

    private static readonly EnbRgb s_open = new(1, .45f, .38f), s_over = new(.45f, 1, .45f);

    /// <summary>A mission as it is shown.</summary>
    private readonly record struct Mission(int Id, string Name, string Counter, string Step, string Full, bool IsOver, bool CanGiveUp);

    private readonly List<Mission> _missions = [];
    // What the time shows of each line, -1 nothing.
    private readonly int[] _times = new int[Most];
    // Those that are followed, by their line.
    private readonly bool[] _tracked = new bool[Most];
    private (nint Tree, bool Talks, bool Tracks, bool Tracked, bool Wiki) _state;
    private int _count, _chosen = -1, _first;
    private bool _asks;
    private string _details = "";

    public override string Name => "Missions";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernMissions;
    internal override int Trigger => 5;

    /// <summary>The mission that stands beside the list, by its id; -1 none.</summary>
    public int Chosen => _chosen;

    /// <summary>It asks whether to give that one up.</summary>
    public bool Asks => _asks;

    protected override void Forget() => Put(-1);

    // The server hears of the text that is shown, and that it goes, as from the client's window (005C5DB0).
    private void Put(int mission)
    {
        (_asks, _first) = (false, 0);
        if (_chosen == mission) return;
        if (_chosen != -1) Client.SendUiTrigger(9);
        _chosen = mission;
        if (mission != -1) Client.SendUiTrigger(8);
        Dirty();
    }

    internal void Choose(int mission) => Put(mission);

    protected override bool StepBack()
    {
        if (_asks) _asks = false;
        else if (_chosen >= 0) Put(-1);
        else return false;
        return true;
    }

    // ---- what the player has

    private EnbAuxDataObject* Tree => Client.PlayerTree12C0 == null ? null : EnbMissionWindow.MissionsOf(Client.PlayerTree12C0);

    private int List(EnbMissionAuxData** list) => Tree is var tree && tree != null ? EnbMissionWindow.List(tree, list) : 0;

    internal bool Has(int mission) => Find(mission) != null;

    private EnbMissionAuxData* Find(int id)
    {
        var list = stackalloc EnbMissionAuxData*[Most];
        int count = List(list);
        for (int i = 0; i < count; i++) if (list[i]->ID.Value == id) return list[i];
        return null;
    }

    protected override bool HasChanged()
    {
        var tree = Tree;
        var state = ((nint)tree, Client.IsTalkOpen1298, All.Tracked is not null, _chosen >= 0 && All.Tracked?.IsTracked(_chosen) == true, All.OpenWiki is not null);
        bool changed = state != _state || tree != null && tree->Property.State > 1;
        _state = state;
        // Somebody talks to the player: the question goes, as in the client's window (005C6610).
        if (_asks && state.Item2)
        {
            _asks = false;
            changed = true;
        }
        var list = stackalloc EnbMissionAuxData*[Most];
        int count = List(list);
        changed |= count != _count;
        _count = count;
        for (int i = 0; i < count; i++)
        {
            int left = EnbMissionWindow.TimeLeft(list[i], Client.FrameTime10BC), shown = left < 1 ? -1 : EnbPlayerMissions.TimerDisplay(left, 0);
            changed |= shown != _times[i];
            _times[i] = shown;
            bool tracked = CanTrack(list[i]) && All.Tracked!.IsTracked(list[i]->ID.Value);
            changed |= tracked != _tracked[i];
            _tracked[i] = tracked;
        }
        return changed;
    }

    // As the button for it: not without the tracker, and not one that is over.
    private bool CanTrack(EnbMissionAuxData* mission) => All.Tracked is not null && !EnbMissionWindow.IsOver(mission);

    private void Read()
    {
        _missions.Clear();
        _details = "";
        var list = stackalloc EnbMissionAuxData*[Most];
        int count = List(list);
        EnbHeapString text = default;
        text.Construct();
        for (int i = 0; i < count; i++)
        {
            var mission = list[i];
            EnbMissionWindow.SayStep(mission, ref text);
            string full = Latin(&text);
            var (counter, step) = Split(full);
            int id = mission->ID.Value;
            _missions.Add(new(id, System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(mission->Name.Value)), counter, step, full, EnbMissionWindow.IsOver(mission), EnbMissionWindow.CanGiveUp(mission)));
            if (id != _chosen || _details.Length != 0) continue;
            EnbMissionWindow.SayAll(mission, ref text);
            _details = Latin(&text);
        }
        text.Destruct();
    }

    // "(3/12) Do this." in two; a step without such a number is all text.
    private static (string, string) Split(string step)
    {
        step = step.Trim();
        return step.StartsWith('(') && step.IndexOf(')') is var close and > 1 && step.AsSpan(1, close - 1).IndexOf('/') > 0 ? (step[..(close + 1)], step[(close + 1)..].Trim()) : ("", step);
    }

    // ---- how it looks

    protected override void Build()
    {
        Read();
        double u = Unit, text = 14 * u, gap = 4 * u, pad = 10 * u, head = 24 * u, column = 12 * u, rowHeight = Math.Round(26 * u);
        double numbers = Measure(Math.Max(1, _missions.Count).ToString(CultureInfo.InvariantCulture), text), widest = 0, counters = 0;
        bool timed = false;
        for (int i = 0; i < _missions.Count; i++)
        {
            widest = Math.Max(widest, Measure(_missions[i].Name, text));
            counters = Math.Max(counters, Measure(_missions[i].Counter, text));
            timed |= _times[i] >= 0;
        }
        double names = Math.Min(Math.Round(200 * u), widest), steps = Math.Round(240 * u), times = timed ? Measure("00:00", text) : 0;
        double content = Math.Max(Math.Ceiling(8 * u + numbers + column + names + column + counters + 6 * u + steps + (timed ? column + times : 0) + 8 * u), Math.Round(360 * u));
        int rows = Math.Max(1, _missions.Count);
        double width = pad * 2 + content, height = pad * 2 + head + gap + rows * rowHeight;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, Desk.Size.Height * .2);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text("Missions", new(x, y, content - head, head), Title, 16 * u);
        Cross(new(at.X + width - pad - head, y, head, head));
        y += head + gap;
        Frame(EnbOwnFrameKind.Info, new(x, y, content, rows * rowHeight));
        if (_missions.Count == 0) Text("No missions.", new(x + 8 * u, y, content, rowHeight), Muted, text);
        double numberX = x + 8 * u, nameX = numberX + numbers + column, counterX = nameX + names + column, stepX = counterX + counters + 6 * u, timeX = stepX + steps + column;
        int shown = -1;
        for (int i = 0; i < _missions.Count; i++)
        {
            var mission = _missions[i];
            var row = new EnbUiRect(x, Snap(y + i * rowHeight), content, rowHeight);
            bool chosen = mission.Id == _chosen;
            if (chosen && shown < 0) shown = i;
            Place(Row, mission.Id, row, Tell(mission) + (!_state.Tracks || mission.IsOver ? "" : _tracked[i] ? "\nRight-click to stop tracking" : "\nRight-click to track"));
            Band(Row, mission.Id, row, i % 2 == 1, chosen, true);
            if (_tracked[i]) Picture(EnbModernIcons.Fill(Title, 255), new(Snap(row.X + 2 * u), Snap(row.Y + 4 * u), 3 * u, row.Height - 8 * u));
            Text((i + 1).ToString(CultureInfo.InvariantCulture), new(numberX, row.Y, numbers, row.Height), Title, text, 2);
            Text(Cut(mission.Name, names, text), new(nameX, row.Y, names, row.Height), mission.IsOver ? s_over : s_open, text);
            Text(mission.Counter, new(counterX, row.Y, counters, row.Height), Muted, text);
            Text(Cut(mission.Step, steps, text), new(stepX, row.Y, steps, row.Height), Plain, text);
            Text(EnbPlayerMissions.TimerText(_times[i]), new(timeX, row.Y, times, row.Height), Title, text, 2);
        }
        if (shown >= 0) BuildPane(_missions[shown]);
        else if (_chosen != -1) Put(-1);
    }

    // Its whole step in lines of 40 letters, as the client wraps its tooltips.
    private static string Tell(in Mission mission) => mission.Name + "\n\n" + string.Concat(EnbRetailDialogText.Wrap(mission.Full, 40, _ => 1).Select(line => line + "\n")) + "\nClick for details";

    // As high as its text, up to 22 lines and the larger part of the screen; what is longer has a bar.
    private void BuildPane(in Mission mission)
    {
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, head = 24 * u, line = Math.Round(18 * u), width = Math.Round(420 * u), foot = head + gap * 2, wide = width - pad * 2;
        var lines = Wrapped(_details, wide, text);
        double height = Math.Min(Math.Max(Bounds.Height, pad * 2 + head + gap + Math.Min(MostLines, lines.Count) * line + foot), Math.Max(Bounds.Height, Math.Round(Desk.Size.Height * .6)));
        var pane = new EnbUiRect(Snap(BesideX(width)), Snap(Math.Clamp(Bounds.Y, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Frame(EnbOwnFrameKind.Window, pane, Pane);
        double x = pane.X + pad, y = pane.Y + pad;
        Text(Cut(mission.Name, wide - head - gap, title), new(x, y, wide - head, head), mission.IsOver ? s_over : s_open, title);
        ClosePane(new(pane.Right - pad - head, y, head, head));
        y += head + gap;
        double bottom = pane.Bottom - pad - foot;
        int visible = Math.Max(1, (int)((bottom - y) / line));
        if (lines.Count > visible)
        {
            wide -= BarRoom;
            lines = Wrapped(_details, wide, text);
        }
        _first = Math.Clamp(_first, 0, Math.Max(0, lines.Count - visible));
        Place(Words_, 0, new(x, y, wide, bottom - y));
        for (int i = 0; i < visible && _first + i < lines.Count; i++) Text(lines[_first + i], new(x, y + i * line, wide, line), lines[_first + i] == "Mission Steps:" ? Title : Plain, text);
        ScrollBar(0, new(x, y, wide + BarRoom, visible * line), lines.Count, visible, _first);

        double low = pane.Bottom - pad - head, button = Math.Ceiling(Math.Max(Measure("Untrack", text), Measure("Forfeit", text)) + 40 * u);
        if (_asks && mission.CanGiveUp)
        {
            Text("Forfeit this mission?", new(x, low, wide, head), Refused, text);
            Button(No, mission.Id, "No", new(pane.Right - pad - button, low, button, head), text, "Keep the mission.");
            Button(Yes, mission.Id, "Yes", new(pane.Right - pad - button * 2 - gap * 2, low, button, head), text, "Forfeit " + mission.Name + ".");
            return;
        }
        _asks = false;
        double next = x;
        if (_state.Tracks && !mission.IsOver)
        {
            Button(Track, mission.Id, _state.Tracked ? "Untrack" : "Track", new(x, low, button, head), text, _state.Tracked ? "Stop showing this mission in the mission tracker." : "Show this mission in the mission tracker.");
            next += button + gap * 2;
        }
        if (_state.Wiki) Button(Wiki, mission.Id, "Wiki", new(next, low, button, head), text, "Look this mission up on the Net-7 Wiki.");
        // While somebody talks to the player nothing is given up (005C4C90).
        if (mission.IsOver || mission.CanGiveUp)
            Button(GiveUp, mission.Id, mission.IsOver ? "Clear" : "Forfeit", new(pane.Right - pad - button, low, button, head), text, mission.IsOver ? "Remove this finished mission from the list." : _state.Talks ? "Not while somebody talks to you." : "Give up this mission.", mission.IsOver || !_state.Talks);
    }

    // ---- what a click does

    private void Turn(int mission)
    {
        Desk.Sound?.Invoke("TextClick03.wav");
        All.Tracked!.Toggle(mission);
    }

    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Wheel(int part, int index, int by)
    {
        if (_chosen >= 0 && part is Pane or PaneCross or Words_ or ScrollTrack or ScrollThumb) _first = Math.Max(0, _first - 3 * by);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right)
        {
            if (part == Row && Find(index) is var line && line != null && CanTrack(line)) Turn(index);
            return;
        }
        switch (part)
        {
            case PaneCross:
                Put(-1);
                Desk.Sound?.Invoke("Roll_Select02b.wav");
                return;
            case Row:
                Put(_chosen == index ? -1 : index);
                Desk.Sound?.Invoke("fontclick.wav");
                return;
            case No:
                _asks = false;
                Desk.Sound?.Invoke("Roll_Select02b.wav");
                return;
        }
        // The mission as it is now, and not as it still stands there.
        var mission = Find(index);
        if (mission == null) return;
        switch (part)
        {
            case Track when All.Tracked is not null:
                Turn(index);
                break;
            case Wiki:
                All.OpenWiki?.Invoke(System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(mission->Name.Value)));
                break;
            case GiveUp when EnbMissionWindow.IsOver(mission):
                Desk.Sound?.Invoke("TextClick03.wav");
                Client.SendMissionDismissal(index);
                Put(-1);
                break;
            case GiveUp when EnbMissionWindow.CanGiveUp(mission) && !Client.IsTalkOpen1298:
                Desk.Sound?.Invoke("TextClick03.wav");
                _asks = true;
                break;
            case Yes when EnbMissionWindow.CanGiveUp(mission) && !Client.IsTalkOpen1298:
                Client.SendMissionForfeit(index);
                Desk.Sound?.Invoke("Mission_Forfeited");
                Put(-1);
                break;
        }
    }
}
