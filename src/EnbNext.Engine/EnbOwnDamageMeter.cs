using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the damage meter in both looks: in the client's own it has words to click and stands still, in the Modern UI its choices are on the right button and its title moves it. On a row of it lie the kinds of damage beside it.</summary>
internal sealed class EnbOwnDamageMeter(EnbOwnDesk desk, EnbNextDamage own) : EnbOwnRetailWindow(desk), IDisposable
{
    internal const int Panel = 1, Row = 2, Period = 3, Direction = 4, Scope = 5, Reset = 6, Elsewhere = 7;
    private const int Kinds = 7, Emp = 4;

    /// <summary>So wide it is with six rows, in units of <see cref="EnbOwnDesk.Zoom"/>.</summary>
    internal const double WholeWidth = 260;
    private static readonly string[] s_kinds = ["Impact", "Explosive", "Plasma", "Energy", "EMP", "Chemical", "Other"];
    private static readonly EnbRgb s_yellow = new(1, 1, 0), s_white = new(1, 1, 1);

    private readonly record struct State(EnbCombatMeter Meter, long Revision, uint Sector, bool Modern, bool Edited, EnbUiRect? Frame, EnbUiRect? Chat);
    private readonly List<(EnbCombatMeter.Member? Member, string Name, double Value)> _rows = [];
    private readonly List<double> _rates = [];
    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private readonly EnbRgb?[] _colours = new EnbRgb?[Kinds];
    private State _state;
    private long _now, _built = -1;
    private double _total;
    private int _word;
    private bool _incoming, _session, _target, _menu;
    private EnbUiPoint _menuAt;

    public override string Name => "Meter";
    protected override bool HasSettings => own.IsModern;
    protected override bool IsGround(int part) => part == Panel;
    protected internal override int Layer => OnTheScreen;
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.DamageMeter;
    protected override bool ClosesWithEscape => false;

    /// <summary>What it shows: the damage taken and not dealt, since the client began and not of this fight, on the target alone.</summary>
    internal (bool Incoming, bool Session, bool Target) Shows => (_incoming, _session, _target);

    private EnbCombatMeter Meter => own.Meter;

    protected override bool HasChanged()
    {
        _now = own.Now;
        var others = own.IsModern ? Desk.OthersNow : default;
        var now = new State(Meter, Meter.Revision, own.Sector, own.IsModern, Desk.IsEdited, others.Player, others.Chat);
        long time = Meter.Duration(_session, _now);
        if (now == _state && (time == _built || !TimeTells(_built, time))) return false;
        if (now.Modern != _state.Modern) _menu = false;
        _state = now;
        return true;
    }

    // So long that it would cover the player's frame or the chat at its first place, it grows upwards.
    private double ClearOf(EnbUiRect? other, double x, double down, double width, double height, double gap)
        => !Desk.IsAtFirst && !Desk.IsPut(EnbUiGroup.DamageMeter) && other is { } at && at.X < x + width && at.Right > x && at.Y < down + height && at.Bottom > down
            ? Math.Max(EnbModernMeasures.GutterDesign * Desk.Size.Height / 480, at.Y - gap - height) : down;

    // Whether a text that goes by the time is another one.
    private bool TimeTells(long shown, long now)
    {
        if (shown / 1000 != now / 1000) return true;
        double a = shown / 1000d, b = now / 1000d;
        foreach (double value in _rates)
            if (!EnbDamageNumbers.SameNumber(a > 0 ? value / a : 0, a > 0 ? _total / a : 0, b > 0 ? value / b : 0, b > 0 ? _total / b : 0)) return true;
        return false;
    }

    private EnbCombatTotals Values(EnbCombatMeter.Member member) => member.Read(_incoming, _session, _target ? own.Sector : null, _target ? member.TargetLife : null, _target ? member.TargetEpoch : null);

    protected override void Build()
    {
        _word = 0;
        _built = Meter.Duration(_session, _now);
        _rates.Clear();
        _rows.Clear();
        _total = 0;
        foreach (var (_, member) in Meter.Members)
        {
            double value = Values(member).Total;
            _rows.Add((member, member.Name, value));
            _total += value;
        }

        if (_state.Edited) AddSamples();
        if (own.IsModern) BuildModern();
        else BuildClassic();
    }

    // Edit mode: a whole group.
    private void AddSamples()
    {
        if (own.IsModern)
        {
            _rows.Clear();
            _total = 0;
        }

        while (_rows.Count < 6)
        {
            int i = _rows.Count + 1;
            double value = own.IsModern ? (7 - i) * 1000 : 0;
            _rows.Add((null, (own.IsModern ? "Character " : "Group member ") + i.ToString(CultureInfo.InvariantCulture), value));
            _total += value;
        }
    }

    // The kinds that did something, without EMP, which takes energy and is no damage; and the row they are of.
    private bool TryKinds(out EnbCombatTotals values, out string name)
    {
        (values, name) = (new(), "Total");
        if (Hover.Part != Row || Hover.Index > _rows.Count || _state.Edited) return false;
        if (Hover.Index < _rows.Count)
        {
            (values, name) = (Values(_rows[Hover.Index].Member!), _rows[Hover.Index].Name);
            return true;
        }

        foreach (var (member, _, _) in _rows)
        {
            var part = Values(member!);
            for (int i = 0; i < Kinds; i++) values.Types[i] += part.Types[i];
        }

        return true;
    }

    private static int CountKinds(EnbCombatTotals values)
    {
        int count = 0;
        for (int i = 0; i < Kinds; i++) if (i != Emp && values.Types[i] > 0) count++;
        return count;
    }

    // Those of the numbers that float over a ship that was hit.
    internal EnbRgb Colour(int kind)
    {
        if (_colours[0] is null)
        {
            // The styles are there while the cockpit is: not in a station.
            var (layouts, files) = (EnbInterfaceLayoutMap.Instance, EnbClientGameObject.Files);
            if (files is not null) layouts?.Load(files, "fc_cpit.ini\0"u8);
            for (int i = 0; i < Kinds; i++) _colours[i] = ColourOf(i);
            if (files is not null) layouts?.Release(files, "fc_cpit.ini\0"u8);
        }

        return _colours[kind]!.Value;
    }

    private static unsafe EnbRgb ColourOf(int kind)
    {
        var name = kind switch { 2 => "VictimDamagePlasma\0"u8, Emp => "VictimDamageEMP\0"u8, 5 => "VictimDamageChemical\0"u8, _ => "VictimDamageNormal\0"u8 };
        if (EnbTextStyleManager.Instance is not { } styles || styles.FindStyle(name) is not { } style) return s_white;
        return styles.FindColour(style.ColourNames[0].Bytes) is { } colour ? new(colour.Red / 255f, colour.Green / 255f, colour.Blue / 255f) : s_white;
    }

    // ---- the client's own look

    private double Width(ReadOnlySpan<char> text) => _ruler.Set(text) ? Units(_ruler.Width) : 0;

    // In the middle of the line, left or right.
    private void Write(ReadOnlySpan<char> text, EnbUiRect area, EnbRgb colour, bool right = false)
    {
        if (text.IsEmpty) return;
        if (_word == _words.Count) _words.Add(new("FONT_SMALL"));
        var word = _words[_word++];
        if (word.Set(text)) PutText(word, Snap(right ? area.Right - Units(word.Width) : area.X), Snap(area.Center.Y - Units(word.Height) / 2), colour);
    }

    private void BuildClassic()
    {
        if (!_ruler.Set("H")) return;
        const double Pad = 6;
        double line = Units(_ruler.Height) + 4;
        double width = Math.Max(Width("Encounter   Taken   Target") + Pad * 4, Width("Character       Damage     DPS") + Pad * 2), numbers = Width("  999.99M  999.99M");
        foreach (var row in _rows) width = Math.Max(width, Width(row.Name) + numbers + Pad * 2);
        bool sum = _rows.Count > 1;
        double height = (_rows.Count + 2 + (sum ? 1 : 0)) * line + Pad * 2;
        Bounds = new(Snap(EnbGutterMeasures.EdgeClearance * Desk.Size.Width / 640), Snap(Math.Min(Desk.Size.Height - height - 12, Desk.Size.Height * .26 + 8 * line + Pad * 4)), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Panel);
        double x = Bounds.X + Pad, y = Bounds.Y + Pad, content = width - Pad * 2, seconds = _built / 1000d;
        void Word(int part, string text, EnbUiRect area, bool right = false)
        {
            Place(part, 0, area);
            Write(text, area, Hover.Part == part ? new(0, 1, 0) : s_yellow, right);
        }

        Word(Period, _session ? "Session" : "Encounter", new(x, y, content * .52, line));
        Word(Direction, _incoming ? "Taken" : "Dealt", new(x + content * .52, y, content * .23, line), true);
        Word(Scope, _target ? "Target" : "All", new(x + content * .77, y, content * .23, line), true);
        Span<char> number = stackalloc char[40];
        void Line(int index, string name, double value, Span<char> number)
        {
            var area = new EnbUiRect(x, y + line * (index + 1), content, line);
            if (Hover == (Row, index) && !_menu) Frame(EnbOwnFrameKind.Option, area, shines: true);
            Place(Row, index, area);
            _rates.Add(value);
            Write(name, new(area.X, area.Y, area.Width * .52, line), s_white);
            Write(number[..EnbDamageNumbers.NumberInto(number, value, _total)], new(area.X + area.Width * .52, area.Y, area.Width * .23, line), s_white, true);
            Write(number[..EnbDamageNumbers.NumberInto(number, seconds > 0 ? value / seconds : 0, seconds > 0 ? _total / seconds : 0, "/s")], new(area.X + area.Width * .77, area.Y, area.Width * .23, line), s_white, true);
        }

        for (int i = 0; i < _rows.Count; i++) Line(i, _rows[i].Name, _rows[i].Value, number);
        if (sum) Line(_rows.Count, "Total", _total, number);
        TimeSpan.FromMilliseconds(_built).TryFormat(number, out int written, @"hh\:mm\:ss", CultureInfo.InvariantCulture);
        Write(number[..written], new(x, Bounds.Bottom - Pad - line, content, line), new(.7f, .7f, .7f));
        if (_menu) BuildMenu(line, Pad);
        else if (TryKinds(out var values, out string name)) BuildKinds(values, name, line, Pad, number);
    }

    // With it open a click anywhere is its own.
    private void BuildMenu(double line, double pad)
    {
        double width = Width("Reset") + pad * 4;
        var box = new EnbUiRect(Snap(Math.Clamp(_menuAt.X, 0, Math.Max(0, Desk.Size.Width - width))), Snap(Math.Clamp(_menuAt.Y, 0, Math.Max(0, Desk.Size.Height - line - pad * 2))), width, line + pad * 2);
        Place(Elsewhere, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, box, Elsewhere);
        var action = new EnbUiRect(box.X + pad, box.Y + pad, width - pad * 2, line);
        Frame(EnbOwnFrameKind.Option, action, Reset, shines: Hover.Part == Reset);
        Write("Reset", action, s_yellow);
    }

    private void BuildKinds(EnbCombatTotals values, string name, double line, double pad, Span<char> number)
    {
        bool emp = values.Types[Emp] > 0;
        string title = name + " - " + (_incoming ? "Taken" : "Dealt");
        double width = Math.Max(Width(title), Width("Explosive") + Width("  999.99M  100%")) + pad * 3, height = (CountKinds(values) + 2 + (emp ? 1 : 0)) * line + pad * 2, sum = values.Total;
        double left = Bounds.Right + 2 <= Desk.Size.Width - width ? Bounds.Right + 2 : Bounds.X - width - 2, top = Math.Clamp(Bounds.Y + pad + line * (Hover.Index + 1) - pad - line, 0, Math.Max(0, Desk.Size.Height - height));
        Frame(EnbOwnFrameKind.Window, new(Snap(left), Snap(top), width, height));
        double x = Snap(left) + pad, y = Snap(top) + pad, wide = width - pad * 2;
        Write(title, new(x, y, wide, line), s_yellow);
        for (int i = 0; i < Kinds; i++)
        {
            if (i == Emp || values.Types[i] <= 0) continue;
            y += line;
            Write(s_kinds[i], new(x, y, wide * .5, line), Colour(i));
            Write(number[..EnbDamageNumbers.NumberInto(number, values.Types[i], sum)], new(x + wide * .5, y, wide * .28, line), Colour(i), true);
            Write(number[..EnbDamageNumbers.PercentInto(number, values.Types[i] / sum * 100)], new(x + wide * .78, y, wide * .22, line), Colour(i), true);
        }

        y += line;
        Write("Total", new(x, y, wide * .5, line), s_white);
        Write(number[..EnbDamageNumbers.NumberInto(number, sum, sum)], new(x + wide * .5, y, wide * .28, line), s_white, true);
        if (!emp) return;
        y += line;
        Write(s_kinds[Emp], new(x, y, wide * .5, line), Colour(Emp));
        Write(number[..EnbDamageNumbers.NumberInto(number, values.Types[Emp], Math.Max(sum, values.Types[Emp]))], new(x + wide * .5, y, wide * .28, line), Colour(Emp), true);
    }

    // ---- the Modern UI

    private void BuildModern()
    {
        // Its sizes go by the height of the screen, from 760 on.
        double z = Desk.Zoom, pad = Math.Round(7 * z), row = Math.Round(19 * z), head = Math.Round(20 * z), sub = Math.Round(15 * z), body = 12.5 * z, title = 13.5 * z, small = 11 * z;
        double largest = 0, names = Measure("Character 6", body), seconds = _built / 1000d;
        foreach (var r in _rows) (largest, names) = (Math.Max(largest, r.Value), Math.Max(names, Measure(r.Name, body)));
        bool sum = _rows.Count > 1;
        double number = Measure("999.9M", body) + 6 * z, rate = Measure("999.9M/s", body) + 6 * z;
        double width = Math.Ceiling(Math.Max(Math.Max(210 * z, Measure("Damage dealt  00:00:00", title) + pad * 2), names + number + rate + pad * 2 + 10 * z)), height = pad + head + sub + 4 * z + _rows.Count * row + (sum ? row + 3 * z : 0) + pad;
        // Under the player's own characters, and clear of the chat.
        double down = Math.Round(Desk.Size.Height * .26 + 175 * z);
        double left0 = EnbModernMeasures.GutterDesign * Desk.Size.Width / 640;
        down = ClearOf(_state.Chat, left0, ClearOf(_state.Frame, left0, down, width, height, 6 * z), width, height, 6 * z);
        Desk.MeterRoom = IsPlaced || Desk.IsPut(EnbUiGroup.DamageMeter) ? 0 : 196 * z;
        PlaceAt(width, height, left0, down);
        Frame(EnbOwnFrameKind.Window, Bounds, Panel);
        double x = Bounds.X + pad, content = width - pad * 2, y = Bounds.Y + pad;
        Span<char> text = stackalloc char[40];
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        span.TryFormat(text, out int written, span.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
        Text(_incoming ? "Damage taken" : "Damage dealt", new(x, y, content, head), new(1, .85f, .3f), title);
        Text(text[..written], new(x, y, content, head), new(.75f, .8f, .9f), body, 2);
        Text((_session, _target) switch { (true, true) => "Session, current target", (true, false) => "Session, all targets", (false, true) => "Encounter, current target", _ => "Encounter, all targets" }, new(x, y + head, content, sub), new(.6f, .68f, .82f), small);
        Place(Body, 0, new(Bounds.X, Bounds.Y, width, pad + head + sub));
        if (ShowsGear) GearAt(new(x + content - row, y + head + (sub - row) / 2, row, row));
        y += head + sub + 4 * z;
        void Line(int index, string name, double value, EnbUiRect area, EnbRgb colour, Span<char> text)
        {
            if (Hover == (Row, index)) Picture(EnbModernIcons.Fill(new(.6f, .75f, 1), 30), area);
            Place(Row, index, area);
            _rates.Add(value);
            var inner = new EnbUiRect(area.X + 4 * z, area.Y, area.Width - 8 * z, area.Height);
            Text(Cut(name, inner.Width - number - rate, body), new(inner.X, inner.Y, inner.Width - number - rate, inner.Height), colour, body);
            Text(text[..EnbDamageNumbers.NumberInto(text, value, _total)], new(inner.Right - rate - number, inner.Y, number, inner.Height), s_white, body, 2);
            Text(text[..EnbDamageNumbers.NumberInto(text, seconds > 0 ? value / seconds : 0, seconds > 0 ? _total / seconds : 0, "/s")], new(inner.Right - rate, inner.Y, rate, inner.Height), new(.72f, .78f, .9f), body, 2);
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var area = new EnbUiRect(x - 2 * z, y + i * row, content + 4 * z, row);
            // His part of the largest number is a bar behind the row.
            if (_rows[i].Value > 0) Picture(EnbModernIcons.Fill(new(.32f, .48f, .95f), 70), new(area.X, area.Y + z, area.Width * _rows[i].Value / largest, area.Height - 2 * z));
            Line(i, _rows[i].Name, _rows[i].Value, area, new(.92f, .94f, 1), text);
        }

        if (sum)
        {
            double top = y + _rows.Count * row + 3 * z;
            Picture(EnbModernIcons.Fill(new(.35f, .45f, .75f), 130), new(x, Snap(top - 2 * z), content, Math.Max(1, Math.Round(z * Desk.Scale)) / Desk.Scale));
            Line(_rows.Count, "Total", _total, new(x - 2 * z, top, content + 4 * z, row), new(1, .93f, .6f), text);
        }

        if (!TryKinds(out var values, out string who)) return;
        bool emp = values.Types[Emp] > 0;
        string heading = who + (_incoming ? ", taken" : ", dealt");
        double share = Measure("100%", body) + 6 * z, all = values.Total;
        double wide = Math.Ceiling(Math.Max(Measure(heading, title), Measure("Explosive", body) + number + share + 8 * z) + pad * 2), high = pad + head + (CountKinds(values) + 1 + (emp ? 1 : 0)) * row + pad;
        double hovered = Hover.Index < _rows.Count ? y + Hover.Index * row : y + _rows.Count * row + 3 * z;
        double left = Bounds.Right + 3 * z + wide <= Desk.Size.Width ? Bounds.Right + 3 * z : Bounds.X - wide - 3 * z, up = Math.Clamp(hovered - pad - head, 0, Math.Max(0, Desk.Size.Height - high));
        Frame(EnbOwnFrameKind.Window, new(left, up, wide, high));
        double cx = left + pad, cw = wide - pad * 2, cy = up + pad;
        Text(heading, new(cx, cy, cw, head), new(1, .85f, .3f), title);
        cy += head;
        for (int i = 0; i < Kinds; i++)
        {
            if (i == Emp || values.Types[i] <= 0) continue;
            Text(s_kinds[i], new(cx, cy, cw - number - share, row), Colour(i), body);
            Text(text[..EnbDamageNumbers.NumberInto(text, values.Types[i], all)], new(cx + cw - number - share, cy, number, row), Colour(i), body, 2);
            Text(text[..EnbDamageNumbers.PercentInto(text, values.Types[i] / all * 100)], new(cx + cw - share, cy, share, row), Colour(i), body, 2);
            cy += row;
        }

        Text("Total", new(cx, cy, cw - number - share, row), new(1, .93f, .6f), body);
        Text(text[..EnbDamageNumbers.NumberInto(text, all, all)], new(cx + cw - number - share, cy, number, row), s_white, body, 2);
        if (!emp) return;
        cy += row;
        Text(s_kinds[Emp], new(cx, cy, cw - number - share, row), Colour(Emp), body);
        Text(text[..EnbDamageNumbers.NumberInto(text, values.Types[Emp], Math.Max(all, values.Types[Emp]))], new(cx + cw - number - share, cy, number, row), Colour(Emp), body, 2);
    }

    // ---- the mouse

    private void StartOver() => Meter.Reset(_now);

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (_menu)
        {
            _menu = false;
            if (part == Reset) StartOver();
            return;
        }

        if (right)
        {
            if (own.IsModern) Desk.Menu.Show(Name, "Damage meter", Choices(), PressPoint, refresh: Choices);
            else (_menu, _menuAt) = (true, PressPoint);
            return;
        }

        switch (part)
        {
            case Direction: _incoming = !_incoming; break;
            case Period: _session = !_session; break;
            case Scope: _target = !_target; break;
        }
    }

    private IReadOnlyList<EnbModernMenuItem> Choices() =>
    [
        new(_incoming ? "Show damage dealt" : "Show damage taken", () => { _incoming = !_incoming; Dirty(); }),
        new(_session ? "Show this encounter" : "Show the whole session", () => { _session = !_session; Dirty(); }),
        new(_target ? "Show all targets" : "Show the current target only", () => { _target = !_target; Dirty(); }),
        EnbModernMenuItem.Heading(""),
        new("Reset", () => { StartOver(); Dirty(); }),
    ];

    // With six rows and the sum.
    protected override EnbUiRect WholeOf(EnbUiGroup part) => own.IsModern ? new(Bounds.X, Bounds.Y, WholeWidth * Desk.Zoom, 196 * Desk.Zoom) : base.WholeOf(part);

    protected override void Closed() => (_menu, Desk.MeterRoom) = (false, 0);

    public void Dispose()
    {
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }
}
