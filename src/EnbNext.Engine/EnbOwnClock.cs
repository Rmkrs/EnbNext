using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a small part on the picture in both looks, on a ground that can be seen through: dragged where the player wants it, moved and scaled by Edit mode while he has it. While the mouse is on it, a gear and a cross stand on its edge and a handle in its corner, by which it is made larger or smaller with all that is in it; its settings are on the gear and the right button.</summary>
internal abstract class EnbOwnPlate(EnbOwnDesk desk, EnbUiGroup part, Action close) : EnbOwnWindow(desk)
{
    /// <summary>The handle.</summary>
    internal const int Sizing = 10;

    /// <summary>How small and how large the player can make it.</summary>
    internal const double Smallest = .7, Largest = 3;

    /// <summary>How solid its ground is as long as the player has not chosen.</summary>
    internal const double SolidAtFirst = .45;

    protected static readonly EnbRgb Bright = new(.95f, .97f, 1), Dim = new(.75f, .8f, .9f);
    private static readonly EnbRgb s_ground = new(.03f, .05f, .12f);

    protected internal override int Layer => OnTheScreen;
    protected override bool ClosesWithEscape => false;
    protected internal override EnbUiGroup AsAWhole => part;
    protected override bool HasGround => true;
    protected override double GroundSolid => Desk.Grounds.Of(Name, SolidAtFirst);
    protected override bool HasSettings => true;
    protected override bool StandsFreely => true;
    protected double Zoom => Desk.Zoom;

    /// <summary>How large the player has made it.</summary>
    internal double Factor => Math.Clamp(KeptSize?.X ?? 1, Smallest, Largest);
    protected override double Unit => Zoom * Factor;

    /// <summary>Once a frame. While the next sector is loaded only Edit mode shows it.</summary>
    public void Follow(bool on, bool loading)
    {
        bool shown = on && (!loading || Desk.Samples(AsAWhole));
        if (shown == IsOpen) return;
        if (shown) Open();
        else Close();
    }

    /// <summary>Its place, at the right edge at first, and its ground.</summary>
    protected void Ground(double width, double height, double down, string tip)
    {
        (width, height) = (Math.Ceiling(width * Desk.Scale) / Desk.Scale, Math.Round(height * Desk.Scale) / Desk.Scale); // whole pixels: it ends where the screen does
        PlaceAt(width, height, Snap(Desk.Size.Width - EnbGutterMeasures.EdgeClearance * Desk.Size.Width / 640) - width, Desk.Size.Height * down);
        if (GroundSolid is > 0 and var solid) Picture(EnbModernIcons.Fill(s_ground, 255), Bounds, (float)solid);
        Place(Body, 0, Bounds, tip);
    }

    // ---- the gear, the cross and the handle

    // Once there they stay as long as the mouse is on it or on them, also behind a click or a menu, when it is on no place until it moves.
    private bool _shown;
    private EnbUiRect _tab;
    private bool IsUnderMouse => Inside(Desk.Pointer) is var at && (Bounds.Contains(at) || _tab.Contains(at));

    /// <summary>They lie over it or beside it, so that nothing of it moves: the two at its upper edge, or under it at the top of the screen. The handle stands in the corner that has room to grow, and stays in it until the mouse has gone or has moved it elsewhere.</summary>
    protected void Handles()
    {
        if (!_shown && ShowsGear) (_shown, _chooses, _isUnder) = (true, true, false);
        if (!_shown) return;
        double z = HandleUnit, side = TabHeight, width = 2 * side + 2 * z;
        var tab = _tab = new EnbUiRect(Bounds.Right - width, _isUnder ? Bounds.Bottom : Bounds.Y - side, width, side);
        Picture(EnbModernIcons.Fill(s_ground, 255), tab, (float)Math.Max(.6, GroundSolid));
        Place(Body, 0, tab);
        GearAt(new(tab.X + z, tab.Y, side, side));
        Cross(Inset(new(tab.X + z + side, tab.Y, side, side), z), tip: "Close\nOptions, Quality of Life shows it again.", gear: false);
        int pixels = (int)Math.Round(9 * z * Desk.Scale);
        double grip = pixels / Desk.Scale;
        var corner = new EnbUiRect(Snap(_atLeft ? Bounds.X + z : Bounds.Right - grip - z), Snap(_atTop ? Bounds.Y + z : Bounds.Bottom - grip - z), grip, grip);
        Picture(EnbModernIcons.Grip(pixels, Hover.Part == Sizing || Held.Part == Sizing, _atLeft, _atTop), corner);
        Place(Sizing, 0, corner, "Drag to resize");
    }

    // The lower right corner, as long as it can become as large as it may be from there, or else the side with more room. One that lies close to the edge of the screen stays there, however large it is already.
    private bool _atLeft, _atTop, _chooses;
    private bool _isUnder;
    private double HandleUnit => Zoom * Math.Clamp(Factor, 1, 1.5);
    private double TabHeight => Math.Round(17 * HandleUnit);

    // Once it is laid out, for only then is it known where it lies on the screen. True: they stand elsewhere now.
    private bool Arrange()
    {
        var before = (_atLeft, _atTop, _isUnder);
        var lies = LiesAt;
        double high = TabHeight * lies.Height / Bounds.Height;
        _isUnder = lies.Y < high || _isUnder && lies.Bottom + high <= Desk.Size.Height; // it does not change its side in the hand
        if (_chooses) ChooseCorner(lies);
        return before != (_atLeft, _atTop, _isUnder);
    }

    private void ChooseCorner(EnbUiRect lies)
    {
        _chooses = false;
        double more = Largest / Factor - 1;
        _atLeft = !GrowsOn(Desk.Size.Width - lies.Right, lies.X, lies.Width * more);
        _atTop = !GrowsOn(Desk.Size.Height - lies.Bottom, lies.Y, lies.Height * more);
    }

    private static bool GrowsOn(double behind, double before, double more) => behind >= more ? before < more || behind * 10 >= before : behind >= before;

    internal override void Released(ushort button, EnbUiPoint point)
    {
        _chooses = Held.Part == Body;
        base.Released(button, point);
        LookAgain();
    }

    internal override void Draw()
    {
        base.Draw();
        if (!_shown || ShowsGear || IsUnderMouse) return;
        _shown = false;
        Dirty();
    }

    // Closed by the player it is switched off.
    protected override void Crossed()
    {
        Desk.Sound?.Invoke("TextClick03.wav");
        close();
    }

    // At its first place the upper right corner stays by itself, and it stays one that nobody has moved.
    private bool _sizes, _stays;
    private double _from;
    private EnbUiRect _was;

    // While it is sized, the corner that lies across from the handle stays where it is on the screen. How large it is there is known only once it is laid out: the layout of the player counts with its size.
    internal override void LayOut()
    {
        base.LayOut();
        if (_sizes && !_stays)
        {
            var lies = LiesAt;
            StandOn(new(_atLeft ? _was.Right - lies.Width : _was.X, _atTop ? _was.Bottom - lies.Height : _was.Y));
            base.LayOut();
        }

        if (_shown && Arrange()) base.LayOut();
    }

    // A press that ends without a release.
    internal override void Rest(bool first)
    {
        base.Rest(first);
        _sizes = false;
    }

    protected override void Closed()
    {
        base.Closed();
        _sizes = _shown = false;
    }

    protected override void Down(int part, int index, bool right)
    {
        _sizes = part == Sizing && !right;
        if (!_sizes) return;
        (_from, _was, _stays) = (Factor, LiesAt, IsAtFirstPlace && _atLeft && !_atTop);
    }

    // The corner with the handle goes with the mouse, along the line from corner to corner; not beyond the screen.
    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (!_sizes) return;
        double wide = _was.Width, high = _was.Height, across = _atLeft ? from.X - to.X : to.X - from.X, down = _atTop ? from.Y - to.Y : to.Y - from.Y;
        double pixel = wide / Bounds.Width * _from / Factor / Desk.Scale; // its size is whole ones
        double most = _from * Math.Min(((_atLeft ? _was.Right : Desk.Size.Width - _was.X) - pixel) / wide, ((_atTop ? _was.Bottom : Desk.Size.Height - _was.Y) - pixel) / high);
        double now = _from * (1 + (across * wide + down * high) / (wide * wide + high * high));
        now = Math.Round(Math.Clamp(now, Smallest, Math.Max(Smallest, Math.Min(Largest, Math.Floor(most * 100) / 100))), 2);
        if (now != Factor) KeptSize = new(now, now);
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!_sizes) return false;
        LayOut(); // as large as it is now
        _sizes = false;
        if (Factor == _from || KeptSize is not { } size) return true;
        Desk.Places?.Resized(Name, size);
        KeepStand();
        return true;
    }

    // Each digit has the room of a zero, so that nothing moves while the numbers run.
    private double WidthOf(ReadOnlySpan<char> text, int i, double size) => char.IsAsciiDigit(text[i]) ? Measure("0", size) : Measure(text.Slice(i, 1), size);

    /// <summary>How wide a time is, whatever its numbers are.</summary>
    protected double WidthOf(ReadOnlySpan<char> time, double size)
    {
        double wide = 0;
        for (int i = 0; i < time.Length; i++) wide += WidthOf(time, i, size);
        return wide;
    }

    /// <summary>A time, letter by letter.</summary>
    protected void Write(ReadOnlySpan<char> time, double x, double y, double height, EnbRgb colour, double size)
    {
        for (int i = 0; i < time.Length; i++)
        {
            double wide = WidthOf(time, i, size);
            if (time[i] != ' ') Text(time.Slice(i, 1), new(x, y, wide, height), colour, size, 1);
            x += wide;
        }
    }

    /// <summary>Its lower edge at its first place, also while it is elsewhere, so that nobody moves when the player takes it away or switches it off; 0: it was not there.</summary>
    internal abstract double LowAtFirst { get; }

    private bool IsAtFirstPlace => !IsPlaced && !Desk.IsPut(part);
    private double _room = 1;

    /// <summary>What its height is counted with there: made larger at its first place it takes more room, and that is kept for it when it is dragged away.</summary>
    protected double UnitAtFirst
    {
        get
        {
            if (IsAtFirstPlace) _room = Math.Max(1, Factor);
            return Zoom * _room;
        }
    }

    /// <summary>What the gear and the right button open.</summary>
    protected abstract string Title { get; }
    protected abstract IReadOnlyList<EnbModernMenuItem> Choices();
    protected EnbModernMenuItem Background => BackgroundEntry(() => GroundSolid, SetGround, KeepGround);

    protected override void Click(int part, int index, bool right)
    {
        if (right) ShowChoices(null);
    }

    private protected override void OpenSettings(in Hit gear) => ShowChoices(PlacementOf(gear.Group).Apply(gear.Bounds, Desk.Size));

    private void ShowChoices(EnbUiRect? button)
    {
        var at = LiesAt; // under it, so that it is seen what a choice does
        Desk.Menu.Show(Name, Title, Choices(), new(at.X, Math.Max(at.Bottom, button?.Bottom ?? 0) + 2), false, button, Choices);
        if (Desk.Menu.IsOpen) Desk.SettingsOf = this;
        LookAgain();
    }
}

/// <summary>Not in the original client: the time of the player's own clock: 24 or 12 hours and the order of the date as his Windows has them, unless he chose; the seconds and the date when he wants them.</summary>
internal sealed class EnbOwnClock(EnbOwnDesk desk, Func<EnbQualityOfLifeOptions> options, Action<Func<EnbQualityOfLifeOptions, EnbQualityOfLifeOptions>> choose) : EnbOwnPlate(desk, EnbUiGroup.Clock, () => choose(static q => q with { Clock = false }))
{
    private readonly record struct State(long Shown, bool Is24, bool Seconds, bool Date);
    private readonly char[] _time = new char[16], _date = new char[32];
    private int _timeLength, _dateLength;
    private State _state;

    internal Func<DateTime> Now = static () => DateTime.Now;
    internal CultureInfo Culture = CultureInfo.CurrentCulture;

    // Larger than by itself it counts with its date, switched on or not. Else one that was never on takes no room, and one that is switched off keeps what it had.
    private double _high;
    internal override double LowAtFirst
    {
        get
        {
            if (options().Clock) _high = options().ClockDate ? 43 : 26;
            double high = Desk.Factor > 1 ? 43 : _high;
            return high == 0 ? 0 : Desk.Size.Height * .08 + high * UnitAtFirst;
        }
    }

    public override string Name => "Clock";
    protected override string Title => "Clock";

    /// <summary>What stands there.</summary>
    internal ReadOnlySpan<char> Time => _time.AsSpan(0, _timeLength);
    internal ReadOnlySpan<char> Date => _date.AsSpan(0, _dateLength);

    private bool Is24 => options().ClockHours switch { 12 => false, 24 => true, _ => Culture.DateTimeFormat.ShortTimePattern.Contains('H') };

    // The texts are made when what is shown is another second, or another minute.
    protected override bool HasChanged()
    {
        var (now, its) = (Now(), options());
        var state = new State(now.Ticks / (its.ClockSeconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute), Is24, its.ClockSeconds, its.ClockDate);
        if (state == _state) return false;
        _state = state;
        now.TryFormat(_time, out _timeLength, (state.Is24, state.Seconds) switch { (true, true) => "HH:mm:ss", (true, false) => "HH:mm", (false, true) => "h:mm:ss tt", _ => "h:mm tt" }, CultureInfo.InvariantCulture);
        if (!state.Date || !now.TryFormat(_date, out _dateLength, Culture.DateTimeFormat.ShortDatePattern, Culture)) _dateLength = 0;
        return true;
    }

    protected override void Build()
    {
        double z = Unit, large = 17 * z, small = 12.5 * z, line = 24 * z, below = _dateLength > 0 ? 17 * z : 0, time = WidthOf(Time, large);
        Ground(Math.Ceiling(Math.Max(time, Measure(Date, small)) + 16 * z), line + below + 2 * z, .08, "Right-click: settings\nDrag: move the clock");
        Write(Time, Bounds.Center.X - time / 2, Bounds.Y + z, line, Bright, large);
        Text(Date, new(Bounds.X, Bounds.Y + line - z, Bounds.Width, below), Dim, small, 1);
        Handles();
    }

    // Worked out before: the choice is made of what is kept and of what a page shows.
    private void TurnHours()
    {
        int hours = Is24 ? 12 : 24;
        choose(q => q with { ClockHours = hours });
    }

    protected override IReadOnlyList<EnbModernMenuItem> Choices() =>
    [
        new("24-hour clock", TurnHours) { Checked = Is24 },
        new("Show seconds", () => choose(static q => q with { ClockSeconds = !q.ClockSeconds })) { Checked = options().ClockSeconds },
        new("Show date", () => choose(static q => q with { ClockDate = !q.ClockDate })) { Checked = options().ClockDate },
        Background,
    ];
}

/// <summary>Not in the original client: a time that is taken. There is one as long as the program runs: it goes on through sectors, stations and a logout.</summary>
internal sealed class EnbOwnTaken
{
    private long _before, _since;

    /// <summary>Milliseconds.</summary>
    internal Func<long> Clock = static () => Environment.TickCount64;

    public bool IsRunning { get; private set; }
    public long Seconds => (_before + (IsRunning ? Clock() - _since : 0)) / 1000;

    public void Toggle()
    {
        long now = Clock();
        if (IsRunning) _before += now - _since;
        (_since, IsRunning) = (now, !IsRunning);
    }

    /// <summary>Back to nothing, and it stands still.</summary>
    public void Reset() => (_before, IsRunning) = (0, false);
}

/// <summary>Not in the original client: the stopwatch, with a button to start and pause it and one to begin anew.</summary>
internal sealed class EnbOwnStopwatch(EnbOwnDesk desk, EnbOwnTaken taken, Action<Func<EnbQualityOfLifeOptions, EnbQualityOfLifeOptions>> choose) : EnbOwnPlate(desk, EnbUiGroup.Stopwatch, () => choose(static q => q with { Stopwatch = false }))
{
    internal const int Run = 1, Reset = 2;
    private readonly char[] _time = new char[24];
    private int _length;
    private (long Seconds, bool Runs) _state = (-1, false);

    public override string Name => "Stopwatch";
    protected override string Title => "Stopwatch";

    internal EnbOwnTaken Taken => taken;

    /// <summary>What stands over it at first.</summary>
    internal EnbOwnPlate? Above { private get; set; }
    private double _above;

    internal override double LowAtFirst => IsOpen ? Desk.Size.Height * Down() + 26 * UnitAtFirst : 0;

    // Where the clock reaches so far it stands under that.
    private double Down() => Math.Max(.142, !Desk.IsAtFirst && _above > Desk.Size.Height * .142 ? (_above + 2 * Desk.Zoom) / Desk.Size.Height : 0);

    /// <summary>What stands there.</summary>
    internal ReadOnlySpan<char> Time => _time.AsSpan(0, _length);

    protected override bool HasChanged()
    {
        var state = (taken.Seconds, taken.IsRunning);
        double above = Above?.LowAtFirst ?? 0;
        bool stands = _above == above;
        _above = above;
        if (state == _state && stands) return false;
        _state = state;
        long seconds = state.Seconds;
        _time.AsSpan().TryWrite(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}", out _length);
        return true;
    }

    protected override void Build()
    {
        double z = Unit, large = 17 * z, high = 24 * z, time = WidthOf(Time, large), button = 22 * z;
        Ground(Math.Ceiling(time + 2 * button + 24 * z), high + 2 * z, Down(), "Right-click: settings\nDrag: move the stopwatch");
        Write(Time, Bounds.X + 8 * z, Bounds.Y + z, high, _state.Runs ? Bright : Dim, large);
        double x = Bounds.Right - 8 * z - 2 * button, y = Bounds.Center.Y - button / 2;
        Symbol(Run, _state.Runs ? "pause" : "play", new(x, y, button, button), _state.Runs ? "Pause" : "Start");
        Symbol(Reset, "reset", new(x + button, y, button, button), "Reset");
        Handles();
    }

    private void Symbol(int part, string name, EnbUiRect face, string tip)
    {
        Place(part, 0, face, tip);
        int pixels = (int)Math.Round(face.Height * .68 * Desk.Scale);
        double side = pixels / Desk.Scale;
        if (EnbModernSymbols.Get(name, pixels, Hover.Part == part) is { } image) Picture(image, new(Snap(face.Center.X - side / 2), Snap(face.Center.Y - side / 2), side, side));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || part is not (Run or Reset))
        {
            base.Click(part, index, right);
            return;
        }

        Desk.Sound?.Invoke("TextClick03.wav");
        if (part == Run) taken.Toggle();
        else taken.Reset();
    }

    protected override IReadOnlyList<EnbModernMenuItem> Choices() => [Background];
}
