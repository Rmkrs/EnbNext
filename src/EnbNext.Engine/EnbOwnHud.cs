using System.Text;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the parts of the Modern UI that always stand on the screen have in common on the ported client: the frames of the player and his target, the action bar, the group. Their unit is a pixel at 760 lines and grows with
/// the height of the screen; the player may have moved and scaled each part (<see cref="EnbOwnDesk.Layout"/>).</summary>
internal abstract class EnbOwnHud(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    internal const double Slot = 42, SlotGap = 4, ExperienceRow = 12;

    /// <summary>The end stop of a bar.</summary>
    internal const double Stop = 6;

    /// <summary>The options of the action bar: twelve in a row, or two rows of six.</summary>
    internal const string OneRow = "ActionBar/Rows=1", TwoRows = "ActionBar/Rows=2";

    /// <summary>Narrower than 16:9: the bar has two rows when nothing was chosen.</summary>
    protected const double Narrow = 1300;

    /// <summary>Units of the interface for one of its own.</summary>
    protected double Zoom { get; private set; } = 1;

    /// <summary>The screen in its own units.</summary>
    protected EnbUiSize Room { get; private set; }

    protected internal override int Layer => OnTheScreen;
    protected override bool ClosesWithEscape => false;
    protected override double Unit => Zoom;

    /// <summary>What of the layout's options it asks for; it is laid out anew when that is another number.</summary>
    protected virtual int Arrangement => 0;

    /// <summary>Those that say where the action bar stands.</summary>
    protected int BarArrangement => (IsChosen(OneRow) ? 1 : 0) | (IsChosen(TwoRows) ? 2 : 0) | (EnbModernMeasures.EdgeRailHidden ? 4 : 0);
    private int _arrangement = -1;

    /// <summary>The part of the layout it belongs to.</summary>
    protected abstract EnbUiGroup Part { get; }

    protected sealed override bool HasChanged()
    {
        bool changed = Read();
        int arrangement = Arrangement;
        if (arrangement == _arrangement) return changed;
        _arrangement = arrangement;
        return true;
    }

    /// <summary>Once in each frame: true when what it shows is something else.</summary>
    protected abstract bool Read();

    /// <summary>Lays it out, in its own units.</summary>
    protected abstract void Put();

    /// <summary>Its units, for who asks where it stands before it was laid out.</summary>
    protected void Measure()
    {
        Zoom = Math.Max(1, Desk.Size.Height / 760);
        Room = new(Desk.Size.Width / Zoom, Desk.Size.Height / Zoom);
    }

    protected sealed override void Build()
    {
        Measure();
        Group = Part;
        Put();
    }

    // ---- where the parts stand that others go by

    protected bool IsChosen(string option) => Desk.Layout?.Option(option) == true;

    protected double GutterX => EnbModernMeasures.GutterDesign * Room.Width / 640;
    protected double GutterY => EnbModernMeasures.GutterDesign * Room.Height / 480;
    private int Rows => IsChosen(TwoRows) ? 2 : IsChosen(OneRow) ? 1 : Room.Width < Narrow ? 2 : 1;

    /// <summary>One of the twelve slots of the action bar, in the middle at the bottom, over the row of the experience.</summary>
    protected EnbUiRect SlotAt(int i)
    {
        int rows = Rows, columns = 12 / rows, row = i / columns, column = i % columns;
        double width = columns * Slot + (columns - 1) * SlotGap, experience = Room.Height - GutterY - ExperienceRow;
        return new((Room.Width - width) / 2 + column * (Slot + SlotGap), experience - 4 - Slot - (rows - 1 - row) * (Slot + SlotGap), Slot, Slot);
    }

    // ---- what they are laid out of

    protected EnbUiRect Up(EnbUiRect r) => Zoom == 1 ? r : new(r.X * Zoom, r.Y * Zoom, r.Width * Zoom, r.Height * Zoom);

    protected void Spot(int part, int index, EnbUiRect r, string? tip = null) => Place(part, index, Up(r), tip);

    protected void Box(EnbOwnFrameKind kind, EnbUiRect r) => Frame(kind, Up(r));

    private float Pixels(double size) => (float)(size * Zoom * Desk.Scale);

    /// <summary>How wide a text is.</summary>
    protected double Wide(ReadOnlySpan<char> text, double size) => Desk.Font is { } font ? font.Measure(text, Pixels(size)) / (Zoom * Desk.Scale) : 0;

    /// <summary>A line of text. Align 0 left, 1 in the middle, 2 right; its height goes by its box, or by its letters on whole pixels (<paramref name="byLetters"/>), as the numbers on a bar do.</summary>
    protected void Say(ReadOnlySpan<char> text, EnbUiRect r, EnbRgb colour, double size, int align = 0, bool byLetters = false)
    {
        if (text.IsEmpty || Desk.Font is not { } font) return;
        float pixels = Pixels(size);
        var slot = Upcoming().TextStorage;
        if (font.Render(slot, text, pixels, colour) is not { } image) return;
        double unit = Zoom * Desk.Scale, pad = font.Padding(pixels) / unit, width = image.Width / unit, height = image.Height / unit;
        // One that was not cut before never leaves its box.
        double fit = Math.Min(1, r.Width / Math.Max(1e-6, width - 2 * pad));
        width *= fit;
        height *= fit;
        pad *= fit;
        double seen = width - 2 * pad, x = align == 1 ? r.Center.X - seen / 2 : align == 2 ? r.Right - seen : r.X, y = r.Center.Y - height / 2;
        if (byLetters) y = Math.Round((y - slot.Ink / unit * fit) * unit) / unit;
        Next().Show(image, Up(new(x - pad, y, width, height)));
    }

    private char[] _cut = new char[64];

    /// <summary>What does not fit ends with dots.</summary>
    protected ReadOnlySpan<char> Fit(ReadOnlySpan<char> text, double room, double size)
    {
        if (Wide(text, size) <= room) return text;
        if (_cut.Length < text.Length + 3) _cut = new char[text.Length + 3];
        int length = text.Length;
        while (length > 1 && Wide(Short(text, length), size) > room) length--;
        return Short(text, length);
    }

    private ReadOnlySpan<char> Short(ReadOnlySpan<char> text, int length)
    {
        text = text[..length].TrimEnd();
        text.CopyTo(_cut);
        "...".CopyTo(_cut.AsSpan(text.Length));
        return _cut.AsSpan(0, text.Length + 3);
    }

    /// <summary>A part of a model of the interface.</summary>
    protected EnbOwnModel? Piece(string file, string? part, EnbUiRect r) => Desk.Models[file, part] is { } art ? Model(art, Up(r)) : null;

    /// <summary>A gauge, so full.</summary>
    protected void Gauge(string file, string part, EnbUiRect r, float value)
    {
        if (Piece(file, part, r) is not { } gauge) return;
        gauge.Filled = value;
        gauge.Runs = true;
    }

    /// <summary>The stops at both ends of a gauge.</summary>
    protected void Stops(EnbUiRect r)
    {
        if (Desk.Stops.Get() is not { } stops) return;
        Picture(stops.Left, Up(new(r.X - Stop, r.Y, Stop, r.Height)));
        Picture(stops.Right, Up(new(r.Right, r.Y, Stop, r.Height)));
    }

    /// <summary>What part of the hull and the shield is the hull's.</summary>
    protected double HullShare => Desk.Models["tsi01a", "HULL_BAR0"] is { } hull && Desk.Models["tsi01a", "SHIELD_BAR0"] is { } shield ? hull.Design.Width / (hull.Design.Width + shield.Design.Width) : .5;

    private readonly char[] _percent = new char[8];

    /// <summary>How full a bar is, as a number on it.</summary>
    protected void Percent(float value, EnbUiRect r, double size)
    {
        ((int)Math.Floor(Math.Clamp(value, 0, 1) * 100)).TryFormat(_percent, out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        _percent[length++] = '%';
        Say(_percent.AsSpan(0, length), r, new(1, 1, 1), size, 1, true);
    }

    // ---- what the client says, kept as text

    /// <summary>The same text again makes nothing. True: it is another one.</summary>
    internal static bool Keep(ref string kept, ReadOnlySpan<byte> now)
    {
        if (kept.Length == now.Length)
        {
            int i = 0;
            while (i < now.Length && kept[i] == now[i]) i++;
            if (i == now.Length) return false;
        }
        kept = Encoding.Latin1.GetString(now);
        return true;
    }

    internal static bool Keep<T>(ref T kept, T now) where T : IEquatable<T>
    {
        if (kept.Equals(now)) return false;
        kept = now;
        return true;
    }
}

/// <summary>Not in the original client: the stops of a bar, cut out of the bar of the cockpit's reactor (TSI01A "BAR00"): the bright columns at each end.</summary>
internal sealed class EnbOwnStops(EnbOwnModels models)
{
    private (EnbTextureImage Left, EnbTextureImage Right)? _stops;
    private bool _read;

    /// <summary>None when the installation does not have the bar as it is known.</summary>
    public (EnbTextureImage Left, EnbTextureImage Right)? Get()
    {
        if (_read) return _stops;
        _read = true;
        if (models["tsi01a", "BAR00"]?.Model is not EnbMeshClass { Model: { } mesh } || mesh.CurrentMaterial.GetTexture(0, 0, 0) is not { } texture) return null;
        string name = texture.Name;
        var uv = mesh.CurrentMaterial.UVArrays[0];
        if (uv.IsNull) return null;
        byte[]? bytes = EnbOwnFiles.Read(name) ?? EnbOwnFiles.Read(Path.ChangeExtension(name, ".dds"));
        if (bytes is null || !EnbRetailTextureDecoder.TryDecode(bytes, name, out var image)) return null;
        return _stops = EnbBarStops.CutStops(image, uv);
    }
}

/// <summary>Not in the original client: a file of the game as a whole.</summary>
internal static class EnbOwnFiles
{
    public static byte[]? Read(string name)
    {
        if (EnbGameFiles.Factory.GetFile(name) is not { } file) return null;
        try
        {
            if (!file.IsAvailable(0) || file.Open(1) == 0) return null;
            try
            {
                var bytes = new byte[file.Size()];
                return file.Read(bytes) == bytes.Length ? bytes : null;
            }
            finally { file.Close(); }
        }
        finally { EnbGameFiles.Factory.ReturnFile(file); }
    }
}
