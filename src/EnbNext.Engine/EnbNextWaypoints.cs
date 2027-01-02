using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a line in one of the fonts of retail's interface among the elements of a window of Next's, as large as the client's own texts are. The texture is retail's (<see cref="EnbFontTextTexture"/>): a long text lies in it in strips.</summary>
internal sealed class EnbOwnRetailText(string font) : IDisposable
{
    private EnbStringClass _font;
    private bool _named;
    private readonly byte[] _letters = new byte[0x200];
    private EnbFontTextTexture? _texture;
    private EnbInterfaceFont? _built;
    private float _scale = 1f;
    private int _wide, _high, _length;

    /// <summary>In pixels of the screen.</summary>
    public double Width => _wide * (double)_scale;
    public double Height => _high * (double)_scale;

    /// <summary>False: there are no fonts yet.</summary>
    public bool Set(ReadOnlySpan<char> text)
    {
        if (!_named)
        {
            _named = true;
            _font.ConstructManaged(font);
        }

        if (EnbTextStyleManager.Instance is not { } styles || styles.FindFont(in _font, out _scale).Font is not { } now) return false;
        if (text.IsEmpty) text = " ";
        if (text.Length > _letters.Length - 1) text = text[..(_letters.Length - 1)];
        int length = Encoding.Latin1.GetBytes(text, _letters);
        _letters[length] = 0;
        (_built, _length) = (now, length);
        (_wide, _high) = (Math.Max(1, now.TextWidth(_letters.AsSpan(0, length + 1))), now.Height());
        return true;
    }

    // Made when the text is shown: one that is only measured sends nothing to the card. The same text stays as it is.
    private EnbFontTextTexture? Drawn
    {
        get
        {
            if (_built is null) return null;
            (_texture ??= new()).Build(_built, _letters.AsSpan(0, _length + 1), 0);
            return _texture;
        }
    }

    /// <summary>How the strips of the texture lie, in its pixels: from x of the text on, so wide, from y of the texture on.</summary>
    internal IEnumerable<(int X, int Y, int Width)> Strips()
    {
        if (Drawn is not { Texture: not null } drawn) yield break;
        for (int x = 0, y = 0; x < _wide; x += drawn.Size, y += _high) yield return (x, y, Math.Min(drawn.Size, _wide - x));
    }

    internal EnbTextureClass? Texture => Drawn?.Texture;
    internal int Side => Drawn?.Size ?? 0;
    internal float Scale => _scale;

    public void Dispose()
    {
        _texture?.Destroy();
        _texture = null;
        _built = null;
        if (_named) _font.Free();
        _named = false;
    }
}

/// <summary>Not in the original client: a window of Next's that writes in the fonts of retail's interface.</summary>
internal abstract class EnbOwnRetailWindow(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    protected double Units(double pixels) => pixels / Desk.Scale;

    /// <summary>From its upper left corner on, on whole pixels: between two of them the letters are blurred.</summary>
    protected EnbUiRect PutText(EnbOwnRetailText text, double x, double y, EnbRgb colour, double fit = 1)
    {
        (x, y) = (Snap(x), Snap(y));
        double scale = text.Scale * fit / Desk.Scale, wide = Units(text.Width) * fit, high = Units(text.Height) * fit;
        if (text.Texture is { } texture)
            foreach (var strip in text.Strips())
            {
                double sx = x + strip.X * scale;
                Icon(texture, new(sx, y - strip.Y * scale, text.Side * scale, text.Side * scale), colour, clip: new(sx, y, strip.Width * scale, high));
            }

        return new(x, y, wide, high);
    }
}

/// <summary>Not in the original client: the markers of the player and his waypoint on the ported client: "/way" sets it and is not sent, the arrow over the picture points to it.</summary>
public sealed unsafe class EnbNextWaypoints : IEnbOwnCommands
{
    private const int Notice = 0x13;
    private readonly EnbSClient client;
    private readonly EnbNextRoutes routes;
    private EnbOwnArrow? _arrow;
    private EnbOwnMarkerDialog? _dialog;

    public EnbNextWaypoints(EnbSClient client, EnbNextRoutes routes, EnbWaypointBook book)
    {
        (this.client, this.routes, Book) = (client, routes, book);
        Marks = new(this, client);
    }

    public EnbWaypointBook Book { get; }

    /// <summary>What of them lies on the star map.</summary>
    internal EnbNextMapMarks Marks { get; }

    /// <summary>The dialog of a marker, once there is a desk.</summary>
    internal EnbOwnMarkerDialog? Dialog => _dialog;

    /// <summary>The player's option "Waypoint arrow"; off at first, and then "/way" goes to the server as any other line.</summary>
    public bool ShowsArrow { get; private set; }
    public double ArrowSize { get; private set; } = 1;
    public bool ShowsDistance { get; private set; } = true;
    public bool ShowsHeight { get; private set; }

    /// <summary>His markers stand on the map.</summary>
    public bool ShowsMarkers { get; private set; }

    /// <summary>What lies outside of the sector is dark on the map.</summary>
    public bool ShadesOutside { get; private set; }

    public void Take(EnbQualityOfLifeOptions options)
    {
        (ShowsArrow, ArrowSize, ShowsDistance, ShowsHeight) = (options.WaypointArrow, options.ArrowSizePercent / 100.0, options.WaypointArrowDistance, options.WaypointArrowHeight);
        (ShowsMarkers, ShadesOutside) = (options.MapMarkers, options.MapSectorShading);
    }

    internal EnbNextRoutes Routes => routes;

    /// <summary>The ship as the picture of this frame has it; null in a station, between two sectors and without one.</summary>
    internal EnbPresentedShip? Ship
    {
        get
        {
            if (client.IsInAvatarPresentation || routes.CurrentSector() is not { } sector || client.GetPlayerObject() is not { } ship) return null;
            var m = ship.GetTransform28(false);
            return new(sector, ship.GetPosition(), new(m.M11, m.M21, m.M31));
        }
    }

    /// <summary>The Modern window of the options shows the choices of the navigation: the arrow is seen without a waypoint too. The client's own page (<see cref="EnbOptionNextWindow.Navigation"/>) is looked for here.</summary>
    internal bool WantsSample { get; set; }

    /// <summary>What the arrow points to: his waypoint, or, while its options are chosen and he has none, a sample ahead, to the right and above the ship.</summary>
    internal EnbWaypoint? Target => Book.Active ?? (_sample && Ship is { } ship ? Sample(ship) : null);
    private bool _sample;

    private static EnbWaypoint Sample(in EnbPresentedShip ship)
    {
        var forward = new Vector2(ship.Forward.X, ship.Forward.Y);
        forward = forward.LengthSquared() > 1e-8f ? Vector2.Normalize(forward) : Vector2.UnitX;
        var offset = forward * 10000 + new Vector2(forward.Y, -forward.X) * 5800;
        return new(ship.Sector, "", ship.Position + new Vector3(offset.X, offset.Y, 4000), "Preview");
    }

    /// <summary>The arrow and the dialog of a marker stand on this desk.</summary>
    internal EnbOwnArrow Show(EnbOwnDesk desk)
    {
        _dialog ??= new(desk, Marks.Edit);
        return _arrow ??= new(desk, this);
    }

    /// <summary>Once a frame.</summary>
    internal void Step()
    {
        Marks.Step();
        _dialog?.Follow();
        if (_arrow is not { } arrow) return;
        _sample = WantsSample || (client.ChatPanel as EnbChatPanel)?.Page104 is EnbOptionNextWindow { What: EnbOptionNextWindow.Navigation };
        bool wanted = ShowsArrow && (_sample || Book.Active is not null) && Ship is not null;
        if (wanted == arrow.IsOpen) return;
        if (wanted) arrow.Open();
        else arrow.Close();
    }

    internal void Leave()
    {
        _arrow?.Close();
        _arrow?.Dispose();
        _dialog?.Dispose();
        (_arrow, _dialog) = (null, null);
    }

    public bool Run(ReadOnlySpan<byte> line)
    {
        int end = line.IndexOf((byte)0);
        if (end >= 0) line = line[..end];
        if (!ShowsArrow || line.IsEmpty || line.TrimStart((byte)' ') is not [(byte)'/', ..]) return false;
        string text = Encoding.Latin1.GetString(line);
        if (!EnbWaypointCommand.Matches(text)) return false;
        string answer = EnbWaypointCommand.Execute(text, Book, routes.CurrentSector(), routes.Galaxy?.Sectors.Select(s => (s.Id, s.Name)).ToArray() ?? []);
        // The dash of the help is none of the client's letters: Latin1 makes a - of it.
        byte[] said = Encoding.Latin1.GetBytes(answer + "\0");
        fixed (byte* p = said) client.AddChatMessage(Notice, p, false);
        return true;
    }
}

/// <summary>Not in the original client: the arrow to the waypoint over the picture, in both interfaces: it is dragged where the player wants it, and a right click ends the waypoint.</summary>
internal sealed class EnbOwnArrow(EnbOwnDesk desk, EnbNextWaypoints own) : EnbOwnRetailWindow(desk), IDisposable
{
    internal static readonly EnbUiPoint First = new(.5, .2);
    private const double Size = 56;
    private const int All = 1;

    private readonly EnbOwnRetailText _title = new("FONT_SMALL"), _line = new("FONT_SMALL"), _height = new("FONT_SMALL");
    private readonly record struct State(EnbWaypoint? Target, EnbWaypointBearing Bearing, double Size, bool Distance, bool Height, bool OnMark, EnbUiPoint Center);
    private State _state;
    private EnbUiPoint _center = First, _from;
    private EnbUiRect _mark;
    private bool _read, _moves;

    public override string Name => "WaypointArrow";
    protected internal override int Layer => OnTheScreen;
    protected override bool ClosesWithEscape => false;

    /// <summary>The middle of the arrow, a part of the screen.</summary>
    public EnbUiPoint Center => _center;

    protected override bool HasChanged()
    {
        if (!_read) (_read, _center) = (true, Desk.Places?.PlaceOf(Name) ?? First);
        if (own.Target is not { } target || own.Ship is not { } ship) return false;     // it closes with this frame
        bool onMark = !_moves && _mark.Width > 0 && _mark.Contains(Desk.Pointer);
        var now = new State(target, EnbWaypointBearing.Of(target, ship), own.ArrowSize, own.ShowsDistance, own.ShowsHeight, onMark, _center);
        if (now == _state) return false;
        _state = now;
        return true;
    }

    protected override void Build()
    {
        if (_state.Target is not { } target || !_title.Set(target.Label.Length > 0 ? target.Label : "Waypoint")) return;
        var (yaw, distance, height) = (_state.Bearing.Yaw, _state.Bearing.Distance, _state.Bearing.Height);
        double x0 = _center.X * Desk.Size.Width, y0 = _center.Y * Desk.Size.Height, size = Size * _state.Size;
        bool arrived = _state.Bearing.Arrived, pointing = yaw is not null && !arrived;
        var arrow = new EnbUiRect(x0 - size / 2, y0 - size / 2, size, size);
        if (pointing) Picture(EnbWaypointArrowRaster.Get(yaw!.Value, _state.Bearing.Pitch), arrow);
        var title = PutLine(_title, x0, pointing ? arrow.Bottom + 2 : y0 - Units(_title.Height), new(1, 1, 1));
        double left = Math.Min(arrow.X, title.X), right = Math.Max(arrow.Right, title.Right), bottom = title.Bottom;
        void Take(EnbUiRect rect) => (left, right, bottom) = (Math.Min(left, rect.X), Math.Max(right, rect.Right), Math.Max(bottom, rect.Bottom));
        _mark = default;
        // One line: how far it is, then a mark (a line: level, ^ climb, v descend).
        string? line = yaw is null ? "in " + target.SectorName : arrived ? "Arrived" : _state.Distance ? EnbWaypointBearing.Far(distance) : null;
        double high = Units(_title.Height), markHeight = Math.Round(high * .7), markWidth = Math.Round(markHeight * 1.5), gap = pointing && line is not null ? 6 : 0, wide = 0;
        if (line is not null && _line.Set(line)) wide = Units(_line.Width);
        if (pointing) wide += gap + markWidth;
        double x = x0 - wide / 2;
        if (line is not null)
        {
            var place = PutLine(_line, x + Units(_line.Width) / 2, title.Bottom, arrived ? new(.3f, 1, .3f) : new(1, .93f, 0));
            Take(place);
            x += place.Width + gap;
        }

        if (pointing)
        {
            _mark = new(x, title.Bottom + (high - markHeight) / 2, markWidth, markHeight);
            int level = EnbWaypointBearing.Level(height, distance);
            Picture(EnbModernIcons.LevelMark(level), _mark);
            Take(_mark);
            // How much higher or lower: always, as an option, or while the mouse is on the mark.
            if ((_state.Height || _state.OnMark) && _height.Set(level == 0 ? "Level" : EnbWaypointBearing.Far(Math.Abs(height)) + (level > 0 ? " above" : " below"))) Take(PutLine(_height, x0, bottom, new(1, 1, 1)));
        }

        double top = pointing ? arrow.Y : title.Y;
        Bounds = new(left, top, right - left, bottom - top);
        Place(All, 0, Bounds);
    }

    // In the middle over x.
    private EnbUiRect PutLine(EnbOwnRetailText text, double middle, double y, EnbRgb colour) => PutText(text, middle - Units(text.Width) / 2, y, colour);

    protected override void Down(int part, int index, bool right) => (_moves, _from) = (false, _center);

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (!_moves && Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) < 3) return;
        _moves = true;
        _center = new(Math.Clamp(_from.X + (to.X - from.X) / Math.Max(1, Desk.Size.Width), 0, 1), Math.Clamp(_from.Y + (to.Y - from.Y) / Math.Max(1, Desk.Size.Height), 0, 1));
        Dirty();
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!_moves) return false;
        _moves = false;
        Desk.Places?.Moved(Name, _center);
        return true;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) own.Book.SetActive(null);
    }

    public void Dispose()
    {
        _title.Dispose();
        _line.Dispose();
        _height.Dispose();
    }
}
