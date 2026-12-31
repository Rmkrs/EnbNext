using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What the window of the options shows and changes: one category at a time, with a draft of its own that is seen at once. Another category or OK keeps it, Cancel puts back what was there.</summary>
internal interface IEnbOwnOptions
{
    bool IsOpen { get; }
    /// <summary>The window of the client's that this one stands for; 0: none.</summary>
    nuint Over { get; }
    string Title { get; }
    IReadOnlyList<(string Key, string Label)> Categories { get; }
    string Category { get; }
    /// <summary>Why something could not be kept.</summary>
    string? Error { get; }
    /// <summary>The window waits for an answer: yes or no, or (a notice) only that it was read.</summary>
    (string Text, bool Notice)? Question { get; }
    /// <summary>The same list as long as each of its rows is the same, for it is asked for in each frame.</summary>
    IReadOnlyList<EnbModernOptionRow> Rows { get; }

    void Select(string category);
    void Toggle(string row);
    void Slide(string row, int value);
    void Choose(string row, int choice);
    /// <summary>A button; one of several in a row has its number behind the name of the row ("row/1").</summary>
    void Press(string button);
    /// <summary>The first or the second key of a control waits for the next key.</summary>
    void WaitForKey(string row, int slot);
    void Answer(bool yes);
    void Ok();
    void Cancel();
    /// <summary>A key nobody types with, before the window has it, and again when it goes up. True: it was for a control that waits, or for the question.</summary>
    bool Take(in EnbInputEvent e);
}

/// <summary>Not in the original client: the options in one window of the Modern UI on the ported client: at the left the categories, at the right what can be chosen in the one that is open (ticks, sliders, lists, buttons, the keys of the controls), OK and Cancel below. It
/// draws and hears the mouse; what the rows are and what a change does is <see cref="IEnbOwnOptions"/>.</summary>
internal sealed class EnbOwnOptions(EnbOwnDesk desk, IEnbOwnOptions options) : EnbOwnPage(desk)
{
    /// <summary>Its places: a category; a row's tick, the second tick of its line, its slider, its list, its buttons, its two keys, each by the place of the row in the window; an open list and what is in it; OK and Cancel; a question over all of it, with its answers.</summary>
    internal const int Category = 1, Check = 2, Side = 3, Slider = 4, Choice = 5, Press = 6, KeyOf = 7, List = 8, Pick = 10, Ok = 11, Cancel = 12, Ask = 13, AskFrame = 14, Yes = 15, No = 16, Read = 17;

    /// <summary>So many buttons a row can have.</summary>
    internal const int Buttons = 16;

    private const int Seen = 14, SeenOfList = 8, Pane = 0, OfList = 1;
    private static readonly EnbRgb s_words = new(.92f, .94f, 1), s_away = new(.5f, .53f, .6f), s_lit = new(1, 1, .6f);

    private IReadOnlyList<EnbModernOptionRow> _rows = [];
    private string _category = "";
    private string? _error, _asked;
    private readonly List<string> _question = [];
    private int _first, _firstOfList;
    // The row whose list is open; the row the button went down on, and its slider's track.
    private string? _list, _pressed;
    private EnbUiRect _track;

    public override string Name => "Options";
    protected override bool Stands => options.IsOpen;
    protected override void CloseTheirs() => options.Cancel();
    public override bool Replaces(nuint window) => window != 0 && options.Over == window;

    internal int First => _first;

    protected override bool HasChanged()
    {
        var rows = options.Rows;
        string? asked = options.Question?.Text;
        if (ReferenceEquals(rows, _rows) && _category == options.Category && ReferenceEquals(_error, options.Error) && ReferenceEquals(_asked, asked)) return false;
        if (_category != options.Category) (_category, _first) = (options.Category, 0); // an open list goes with its row
        (_rows, _error, _asked) = (rows, options.Error, asked);
        return true;
    }

    protected override void Closed()
    {
        base.Closed();
        (_list, _pressed, _category, _rows) = (null, null, "", []);
    }

    // ---- laid out

    protected override void Build()
    {
        double u = Unit, text = Letters, small = Small, title = 16 * u, gap = Gap, pad = 10 * u, head = Head;
        double rowHeight = Math.Round(28 * u), categoryHeight = Math.Round(26 * u), sideWidth = Math.Round(190 * u), paneWidth = Math.Round(540 * u), paneHeight = Seen * rowHeight + 2 * Math.Round(4 * u), wide = sideWidth + gap * 3 + paneWidth;
        double height = pad * 2 + head + gap + head + gap + paneHeight + gap * 3 + head, width = pad * 2 + wide;
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text(options.Title, new(x, y, wide - head, head), Title, title);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;

        var categories = options.Categories;
        var side = new EnbUiRect(x, y, sideWidth, head + gap + paneHeight);
        Frame(EnbOwnFrameKind.Info, side);
        string heading = "";
        for (int i = 0; i < categories.Count; i++)
        {
            var row = new EnbUiRect(side.X + 3 * u, Snap(side.Y + 4 * u + i * categoryHeight), side.Width - 6 * u, categoryHeight);
            bool open = categories[i].Key == _category, hot = Hover == (Category, i);
            if (open) heading = categories[i].Label;
            Place(Category, i, row);
            if (open) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 52), row);
            if (open || hot) Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * Desk.Scale), (int)Math.Round(row.Height * Desk.Scale)), row);
            Text(categories[i].Label, new(row.X + 10 * u, row.Y, row.Width - 20 * u, row.Height), open ? Title : hot ? Hot : Second, text);
        }

        double right = x + sideWidth + gap * 3;
        Text(heading, new(right, y, paneWidth, head), Section, title);
        var pane = new EnbUiRect(right, y + head + gap, paneWidth, paneHeight);
        Frame(EnbOwnFrameKind.Info, pane, ListPart);
        _first = Math.Clamp(_first, 0, Math.Max(0, _rows.Count - Seen));
        double room = _rows.Count > Seen ? BarRoom : 8 * u; // as far from the frame as on the left
        (EnbModernOptionRow Row, EnbUiRect Box)? list = null;
        for (int n = 0; n < Seen && _first + n < _rows.Count; n++)
        {
            var row = _rows[_first + n];
            var box = Row(row, n, new(pane.X + 4 * u, Snap(pane.Y + Math.Round(4 * u) + n * rowHeight), pane.Width - 8 * u - room, rowHeight), text, small);
            if (row.Kind == EnbModernOptionKind.Choice && row.Enabled && row.Id == _list) list = (row, box);
        }

        ScrollBar(Pane, pane, _rows.Count, Seen, _first);

        double below = bounds.Y + height - pad - head, button = Math.Ceiling(Math.Max(Measure("OK", text), Measure("Cancel", text)) + 48 * u);
        Button(Ok, 0, "OK", new(bounds.X + width - pad - button * 2 - gap * 2, below, button, head), text, "Keep the changes and close Options.");
        Button(Cancel, 0, "Cancel", new(bounds.X + width - pad - button, below, button, head), text, "Undo the changes in this category and close Options.");
        if (_error is { } error) Text(Cut(error, wide - button * 2 - gap * 4, small), new(x, below, wide - button * 2 - gap * 4, head), new(1, .5f, .5f), small);

        // Over the rest of the window; one whose row is not seen any more closes.
        if (list is { } open_) OpenList(open_.Row, open_.Box, text);
        else _list = null;
        if (options.Question is { } question) Question(question.Text, question.Notice, pane);
    }

    // One line; the box of its list or slider, for what lies at it.
    private EnbUiRect Row(EnbModernOptionRow row, int n, EnbUiRect r, double text, double small)
    {
        double u = Unit, scale = Desk.Scale, indent = row.Indent * Math.Round(24 * u), left = r.X + 8 * u + indent, names = Math.Round(220 * u) - indent;
        var colour = row.Enabled ? s_words : s_away;
        switch (row.Kind)
        {
            case EnbModernOptionKind.Heading when row.Choices is { Count: 2 } columns:
                for (int slot = 0; slot < 2; slot++) Text(columns[slot], KeyColumn(r, left, names, slot), Section, small, 1);
                break;
            case EnbModernOptionKind.Heading:
                Text(row.Label, new(left, r.Y, r.Right - left, r.Height), Section, small);
                break;
            case EnbModernOptionKind.Keys:
                Text(Cut(row.Label, names - 8 * u, text), new(left, r.Y, names, r.Height), colour, text);
                for (int slot = 0; slot < 2; slot++)
                {
                    var column = KeyColumn(r, left, names, slot);
                    var box = Pixels(column.X, r.Y + 3 * u, column.Width, r.Height - 6 * u);
                    bool waits = row.Value == slot + 1, hot = row.Enabled && (Hover == (KeyOf, n * 2 + slot) || waits);
                    if (row.Enabled) Place(KeyOf, n * 2 + slot, box);
                    Picture(EnbModernIcons.Button((int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale), hot), box, row.Enabled ? 1 : .55f);
                    Text(Cut(row.Choices is { } keys && keys.Count > slot ? keys[slot] : "", box.Width - 12 * u, text), box, waits ? Hot : hot ? s_lit : colour, text, 1);
                }
                break;
            case EnbModernOptionKind.Check:
            {
                double box = (int)Math.Round(16 * u * scale) / scale, second = row.SideId is null ? 0 : Math.Round(Measure(row.SideLabel, text) + box + 24 * u);
                var main = r with { Width = r.Width - second };
                Ticked(Check, n, Cut(row.Label, main.Right - left - box - 10 * u, text), row.On, row.Enabled, main, left, main.Right - left, text);
                if (row.SideId is null) break;
                var beside = new EnbUiRect(main.Right, r.Y, second, r.Height);
                Ticked(Side, n, row.SideLabel, row.SideOn, row.SideEnabled, beside, beside.X + 8 * u, beside.Width - 8 * u, text);
                break;
            }
            case EnbModernOptionKind.Slider:
            {
                double value = Math.Round(64 * u);
                Text(Cut(row.Label, names - 8 * u, text), new(left, r.Y, names, r.Height), colour, text);
                var track = new EnbUiRect(Snap(left + names), Snap(r.Center.Y - 3 * u), Math.Round(r.Right - left - names - value - 12 * u), Math.Round(6 * u));
                double part = Math.Clamp(row.Value / (double)(Math.Max(2, row.Steps) - 1), 0, 1), thumbWidth = Math.Round(12 * u), thumbHeight = Math.Round(18 * u);
                var thumb = new EnbUiRect(Snap(track.X + (track.Width - thumbWidth) * part), Snap(r.Center.Y - thumbHeight / 2), thumbWidth, thumbHeight);
                bool hot = row.Enabled && (Hover == (Slider, n) || Held == (Slider, n));
                int high = (int)Math.Round(track.Height * scale);
                Picture(EnbModernIcons.Pill((int)Math.Round(track.Width * scale), high, new(0, 0, 0), 150), track);
                double filled = Math.Max(track.Height, thumb.Center.X - track.X);
                if (row.Enabled) Picture(EnbModernIcons.Pill((int)Math.Round(filled * scale), high, new(.35f, .55f, .95f), 220), track with { Width = filled });
                Picture(EnbModernIcons.Pill((int)Math.Round(thumbWidth * scale), (int)Math.Round(thumbHeight * scale), hot ? s_lit : row.Enabled ? new(.85f, .9f, 1) : new(.45f, .48f, .55f), 255), thumb);
                Text(row.ValueText, new(r.Right - value, r.Y, value, r.Height), colour, text, 2);
                if (row.Enabled) Place(Slider, n, new(track.X, r.Y, track.Width, r.Height));
                break;
            }
            case EnbModernOptionKind.Choice:
            {
                Text(Cut(row.Label, names - 8 * u, text), new(left, r.Y, names, r.Height), colour, text);
                var box = Pixels(left + names, r.Y + 3 * u, r.Right - left - names, r.Height - 6 * u);
                bool open = _list == row.Id, hot = row.Enabled && (Hover == (Choice, n) || open);
                if (row.Enabled) Place(Choice, n, box);
                Picture(EnbModernIcons.Button((int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale), hot), box, row.Enabled ? 1 : .55f);
                int pixels = (int)Math.Round(10 * u * scale);
                double arrow = pixels / scale;
                Text(Cut(row.ValueText, box.Width - arrow - 26 * u, text), new(box.X + 10 * u, box.Y, box.Width - arrow - 20 * u, box.Height), hot ? Hot : colour, text);
                Picture(EnbModernIcons.Chevron(pixels, hot, open), new(Snap(box.Right - 10 * u - arrow), Snap(box.Center.Y - arrow / 2), arrow, arrow));
                return box;
            }
            case EnbModernOptionKind.Button:
            {
                double at = left;
                int count = Math.Min(Buttons, row.Choices?.Count ?? 1);
                for (int i = 0; i < count; i++)
                {
                    string label = row.Choices?[i] ?? row.Label;
                    double wide = Math.Ceiling(Measure(label, text) + 48 * u);
                    Button(Press, n * Buttons + i, label, new(Snap(at), Snap(r.Y + 3 * u), wide, Math.Round((r.Height - 6 * u) * scale) / scale), text, row.ValueText, row.Enabled);
                    at += wide + 8 * u;
                }
                break;
            }
        }
        return r;
    }

    private EnbUiRect Pixels(double x, double y, double width, double height) => new(Snap(x), Snap(y), Math.Round(width * Desk.Scale) / Desk.Scale, Math.Round(height * Desk.Scale) / Desk.Scale);

    private EnbUiRect KeyColumn(EnbUiRect r, double left, double names, int slot)
    {
        double gap = Math.Round(6 * Unit), width = Math.Floor((r.Right - left - names - gap) / 2);
        return new(left + names + slot * (width + gap), r.Y, width, r.Height);
    }

    private void Ticked(int part, int n, string label, bool on, bool enabled, EnbUiRect place, double left, double room, double text)
    {
        int pixels = (int)Math.Round(16 * Unit * Desk.Scale);
        double box = pixels / Desk.Scale;
        bool hot = enabled && Hover == (part, n);
        if (enabled) Place(part, n, place);
        Picture(EnbModernIcons.Check(pixels, on, hot), new(Snap(left), Snap(place.Center.Y - box / 2), box, box), enabled ? 1 : .5f);
        Text(label, new(left + box + 10 * Unit, place.Y, room, place.Height), hot ? Hot : enabled ? s_words : s_away, text);
    }

    private void OpenList(EnbModernOptionRow row, EnbUiRect box, double text)
    {
        var choices = row.Choices ?? [];
        int seen = Math.Min(choices.Count, SeenOfList);
        if (seen == 0) return;
        double u = Unit, height = Math.Round(26 * u), whole = seen * height + 8 * u;
        // Below the button while it fits in the window, else above it.
        double top = box.Bottom + 2 * u + whole <= Bounds.Bottom - 6 * u ? box.Bottom + 2 * u : Math.Max(Bounds.Y + 6 * u, box.Y - 2 * u - whole);
        var list = new EnbUiRect(box.X, Snap(top), box.Width, whole);
        Frame(EnbOwnFrameKind.Info, list, List);
        _firstOfList = Math.Clamp(_firstOfList, 0, choices.Count - seen);
        double room = choices.Count > seen ? BarRoom : 0;
        for (int n = 0; n < seen; n++)
        {
            int i = _firstOfList + n;
            var r = new EnbUiRect(list.X + 4 * u, Snap(list.Y + 4 * u + n * height), list.Width - 8 * u - room, height);
            bool chosen = i == row.Value;
            Place(Pick, i, r);
            if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 52), r);
            Light(Pick, i, r);
            Text(Cut(choices[i], r.Width - 20 * u, text), new(r.X + 10 * u, r.Y, r.Width - 20 * u, r.Height), chosen ? Title : Hover == (Pick, i) ? Hot : s_words, text);
        }
        ScrollBar(OfList, list, choices.Count, seen, _firstOfList);
    }

    private void Question(string words, bool notice, EnbUiRect pane)
    {
        double u = Unit, size = Letters, pad = Math.Round(16 * u), width = Math.Round(400 * u), line = Math.Round(20 * u), head = Head;
        Place(Ask, 0, Bounds);
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 120), Bounds);
        Wrap(words, width - pad * 2, size, _question);
        double height = Math.Round(pad * 2 + _question.Count * line + 12 * u + head);
        var box = new EnbUiRect(Snap(pane.Center.X - width / 2), Snap(pane.Center.Y - height / 2), width, height);
        Frame(EnbOwnFrameKind.Window, box, AskFrame);
        for (int i = 0; i < _question.Count; i++) Text(_question[i], new(box.X + pad, box.Y + pad + i * line, width - pad * 2, line), s_words, size, 1);
        double y = box.Bottom - pad - head, button = Math.Ceiling(Math.Max(Measure("Yes", size), Measure("No", size)) + 48 * u);
        if (notice)
        {
            Button(Read, 0, "OK", new(box.Center.X - button / 2, y, button, head), size, "Close this message.");
            return;
        }
        Button(Yes, 0, "Yes", new(box.Center.X - button - 4 * u, y, button, head), size, "Yes, go ahead.");
        Button(No, 0, "No", new(box.Center.X + 4 * u, y, button, head), size, "No, leave it as it is.");
    }

    // ---- the mouse and the keys

    private EnbModernOptionRow? RowAt(int n) => _first + n < _rows.Count ? _rows[_first + n] : null;
    private static int RowOf(int part, int index) => part switch { Press => index / Buttons, KeyOf => index / 2, _ => index };

    protected override void Down(int part, int index, bool right)
    {
        _pressed = part is Check or Side or Slider or Choice or Press or KeyOf ? RowAt(RowOf(part, index))?.Id : null;
        if (part != Slider || right) return;
        foreach (var hit in Hits) if ((hit.Part, hit.Index) == (part, index)) _track = hit.Bounds;
        Slide(PressPoint);
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part == Slider && !PressedRight) Slide(to);
    }

    // The thumb always lies on the track, so the place of the mouse on that is the value.
    private void Slide(EnbUiPoint at)
    {
        foreach (var row in _rows)
        {
            if (row.Id != _pressed) continue;
            int value = (int)Math.Round(Math.Clamp((at.X - _track.X) / Math.Max(1, _track.Width), 0, 1) * (Math.Max(2, row.Steps) - 1));
            if (row.Enabled && value != row.Value) options.Slide(row.Id, value);
            return;
        }
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        if (part is Ask or AskFrame) return;
        if (part is Yes or No or Read)
        {
            options.Answer(part != No);
            return;
        }
        if (part == List) return;
        string? open = _list;
        _list = null;
        // Another row lies there by now.
        if (_pressed is { } pressed && RowAt(RowOf(part, index))?.Id != pressed) return;
        switch (part)
        {
            case Pick:
                if (open is null) return;
                options.Choose(open, index);
                break;
            case Choice when RowAt(index) is { } row:
                if (open != row.Id) (_list, _firstOfList) = (row.Id, Math.Max(0, row.Value - 3));
                Desk.Sound?.Invoke("fontclick.wav");
                break;
            case Category: options.Select(options.Categories[index].Key); break;
            case Check: options.Toggle(_pressed!); break;
            case Side when RowAt(index) is { SideId: { } side }: options.Toggle(side); break;
            // A dim one too: his logs are there also after he has switched the Modern UI off here.
            case Press when RowAt(index / Buttons) is { } row: options.Press(row.Choices is null ? row.Id : row.Id + "/" + (index % Buttons).ToString(CultureInfo.InvariantCulture)); break;
            case KeyOf: options.WaitForKey(_pressed!, index % 2 + 1); break;
            case Ok: options.Ok(); break;
            case Cancel: options.Cancel(); break;
        }
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Pick or List || part is ScrollTrack or ScrollThumb && index == OfList) _firstOfList = Math.Max(0, _firstOfList - by);
        else if (part == Slider && RowAt(index) is { Enabled: true } row)
        {
            int value = Math.Clamp(row.Value + Math.Sign(by), 0, Math.Max(0, row.Steps - 1));
            if (value != row.Value) options.Slide(row.Id, value);
        }
        else if (part is not (Nothing or Category or Ask or AskFrame or Yes or No or Read)) _first = Math.Max(0, _first - by);
    }

    protected override void Scroll(int bar, int first)
    {
        if (bar == Pane) _first = first;
        else _firstOfList = first;
    }

    protected internal override bool Key(in EnbInputEvent e) => options.Take(in e) || base.Key(in e);

    // A control takes its key when that is let go, so that it knows what was held with it.
    protected internal override void KeyUp(in EnbInputEvent e) => options.Take(in e);
}
