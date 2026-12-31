using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the list of the missions the player follows, over the picture in both looks: the name with the time that is left, two lines of what is to be done, all of it in the tooltip. It is dragged where the player wants it; a click points the arrow
/// to what the step names or shows the mission in the Modern UI, the right button ends the following.</summary>
internal sealed class EnbOwnMissionTracker(EnbOwnDesk desk, EnbNextMissions own) : EnbOwnRetailWindow(desk), IDisposable
{
    internal const int Mission = 1, Panel = 2;
    internal const double Width = 230, Pad = 6, Gap = 6;
    private const int Lines = 2;
    private static readonly EnbRgb s_name = new(1, .82f, .35f), s_bright = new(1, 1, .3f), s_time = new(1, .93f, 0), s_step = new(.85f, .85f, .85f);

    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private EnbUiPoint? _place;
    private EnbUiPoint _from;
    private (int Version, bool Background, bool Arrow, bool Modern) _state = (-1, false, false, false);
    private int _word;
    private bool _read, _moves;

    public override string Name => "MissionTracker";
    protected internal override int Layer => OnTheScreen;
    protected override bool ClosesWithEscape => false;

    protected override bool HasChanged()
    {
        if (!_read) (_read, _place) = (true, Desk.Places?.PlaceOf(Name));
        var now = (own.Version, own.HasBackground, own.PointsArrow, own.IsModern);
        if (now == _state) return false;
        _state = now;
        return true;
    }

    private double Measure(ReadOnlySpan<char> text) => _ruler.Set(text) ? Units(_ruler.Width) : 0;

    private string Fit(string text, double room)
    {
        if (Measure(text) <= room) return text;
        while (text.Length > 1 && Measure(text + "...") > room) text = text[..^1];
        return text.TrimEnd() + "...";
    }

    private void Write(string text, double x, double y, EnbRgb colour)
    {
        if (text.Length == 0) return;
        if (_word == _words.Count) _words.Add(new("FONT_SMALL"));
        var word = _words[_word++];
        if (word.Set(text)) PutText(word, Snap(x), Snap(y), colour);
    }

    protected override void Build()
    {
        _word = 0;
        Bounds = default;
        if (own.Entries.Count == 0 || !_ruler.Set("H")) return;
        double line = Units(_ruler.Height), wide = Math.Max(Width, 14 * line), inner = wide - 2 * Pad; // the letters grow with the picture, and so does it
        // Below the radar, clear of the buttons at the edge.
        var at = _place is { } p ? new EnbUiPoint(p.X * Desk.Size.Width, p.Y * Desk.Size.Height) : new(Desk.Size.Width - EnbGutterMeasures.EdgeClearance * Desk.Size.Width / 640 - wide, Desk.Size.Height * .3);
        double x = Math.Clamp(at.X, 0, Math.Max(0, Desk.Size.Width - wide)), top = Math.Max(0, at.Y);
        var steps = new string[own.Entries.Count][];
        double height = 2 * Pad - Gap;
        for (int i = 0; i < steps.Length; i++)
        {
            var lines = EnbRetailDialogText.Wrap(own.Entries[i].Step, (float)inner, c => (float)Measure([c]));
            steps[i] = [.. lines.Take(Lines)];
            if (lines.Length > Lines) steps[i][^1] = Fit(steps[i][^1] + " ...", inner);
            height += (1 + steps[i].Length) * line + Gap;
        }

        Bounds = new(x, top, wide, height);
        if (own.HasBackground) Picture(EnbModernIcons.Fade(Bounds.Center.X <= Desk.Size.Width / 2), Bounds);
        Place(Panel, 0, Bounds);
        double y = top + Pad;
        for (int i = 0; i < steps.Length; i++)
        {
            var entry = own.Entries[i];
            double start = y, time = entry.Timer.Length > 0 ? Measure(entry.Timer) : 0;
            Write(Fit(entry.Name, inner - (time > 0 ? time + 6 : 0)), x + Pad, y, Hover == (Mission, entry.Id) ? s_bright : s_name);
            Write(entry.Timer, x + wide - Pad - time, y, s_time);
            y += line;
            foreach (string step in steps[i])
            {
                Write(step, x + Pad, y, s_step);
                y += line;
            }

            Place(Mission, entry.Id, new(x, start - Gap / 2, wide, y - start + Gap), Tells(entry));
            y += Gap;
        }
    }

    private string Tells(EnbMissionTrackerEntry entry)
    {
        string text = entry.Timer.Length > 0 ? entry.Name + " (" + entry.Timer + ")" : entry.Name;
        if (entry.Step.Length > 0) text += "\n\n" + entry.Step;
        text += "\n";
        if (own.IsModern) text += "\nLeft-click: show its details";
        else if (own.PointsArrow) text += "\nLeft-click: point the waypoint arrow at it";
        return text + "\nRight-click: stop tracking\nDrag: move the tracker";
    }

    protected override void Down(int part, int index, bool right) => (_moves, _from) = (false, new(Bounds.X / Math.Max(1, Desk.Size.Width), Bounds.Y / Math.Max(1, Desk.Size.Height)));

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (PressedRight || !_moves && Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) < 3) return;
        _moves = true;
        _place = new(Math.Clamp(_from.X + (to.X - from.X) / Math.Max(1, Desk.Size.Width), 0, 1), Math.Clamp(_from.Y + (to.Y - from.Y) / Math.Max(1, Desk.Size.Height), 0, 1));
        Dirty();
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!_moves) return false;
        _moves = false;
        if (_place is { } place) Desk.Places?.Moved(Name, place);
        return true;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part != Mission) return;
        if (!right) own.Click(index);
        else if (own.IsTracked(index)) own.Toggle(index);
    }

    public void Dispose()
    {
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }
}
