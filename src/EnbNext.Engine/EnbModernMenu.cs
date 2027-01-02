using EnbNext.Assets;
using System.Collections.Immutable;
using EnbNext.Presentation;
using EnbNext.Rendering;
using Rect = EnbNext.Presentation.EnbUiRect;
using Point = EnbNext.Presentation.EnbUiPoint;

namespace EnbNext.Engine;

/// <summary>One entry of a Next Modern UI menu: an action, a further menu that opens beside it, or (Section) a label
/// over the entries after it, which groups them without a menu of their own.</summary>
internal sealed record EnbModernMenuItem(string Label, Action? Run = null, IReadOnlyList<EnbModernMenuItem>? Children = null, bool Enabled = true, bool Section = false)
{
    /// <summary>A tick box: the entry toggles in place and the menu stays open.</summary>
    public bool? Checked { get; init; }
    public bool Opens => Children is { Count: > 0 };
    /// <summary>A slider from 0 to 100 %, with its value behind it. What the mouse is at is seen at once and kept when it lets go; the menu stays open.</summary>
    public EnbModernMenuSlider? Slider { get; init; }
    /// <summary>What is said about it while the mouse rests on it.</summary>
    public string? Tip { get; init; }
    public static EnbModernMenuItem Heading(string label) => new(label, Enabled: false, Section: true);
}

/// <summary>What a slider of a menu stands at, 0 to 1; what shows another value, in whole per cent; what keeps the one that is shown.</summary>
internal sealed record EnbModernMenuSlider(Func<double> Now, Action<double> Set, Action Keep);

/// <summary>
/// Next Modern UI pop-up menu (the help button's menu, the player portrait's menu): a dark panel with a title and its
/// entries; an entry with an arrow opens its own menu beside it when the pointer rests on it. A click on an entry runs
/// it and closes the menu; a click elsewhere or Escape closes it. It lies above every window.
/// </summary>
internal sealed partial class EnbModernMenu
{
    // The menu's text elements' storage, by the order a rebuild shows them.
    // The open entry of each level, and each level's row boxes, kept between rebuilds.
    private readonly List<int> opened = [];
    private readonly List<List<Rect>> rowLists = [];
    private readonly List<(Rect Box, IReadOnlyList<EnbModernMenuItem> Items, List<Rect> Rows, int Open)> levels = [];
    private IReadOnlyList<EnbModernMenuItem> items = [];
    // Rebuilds the entries after a tick box changed (their ticks and labels follow the owner's state).
    private Func<IReadOnlyList<EnbModernMenuItem>>? source;
    private string? title;
    private Point anchor;
    private bool above;
    private Point pointer = new(-100000, -100000);
    private bool written;
    private EnbUiSize cachedSize;
    private double cachedScale;

    public bool Open { get; private set; }
    /// <summary>What opened the menu (a button's key, or "portrait"), so pressing that button again closes it.</summary>
    public string? Owner { get; private set; }
    /// <summary>The button the menu belongs to (screen space); a press there is the button's own.</summary>
    public Rect? Button { get; private set; }
    public event Action? Changed;
    public event Action<string>? SoundRequested;

    /// <summary>Opens the menu at <paramref name="at"/>: growing up from it when <paramref name="upward"/>, down otherwise.</summary>
    public void Show(string owner, string? heading, IReadOnlyList<EnbModernMenuItem> entries, Point at, bool upward, Rect? button = null,
        Func<IReadOnlyList<EnbModernMenuItem>>? refresh = null)
    {
        KeepSlid();
        Owner = owner; title = heading; items = entries; anchor = at; above = upward; Button = button; source = refresh;
        Open = entries.Count > 0; levels.Clear(); written = false; Changed?.Invoke();
    }
    public void Close()
    {
        if (!Open) return;
        KeepSlid();
        Open = false; Owner = null; Button = null; levels.Clear(); written = false; Changed?.Invoke();
    }
    /// <summary>All of it that is open, in one.</summary>
    internal Rect Box
    {
        get
        {
            if (levels.Count == 0) return default;
            var all = levels[0].Box;
            for (int i = 1; i < levels.Count; i++)
            {
                var one = levels[i].Box;
                double x = Math.Min(all.X, one.X), y = Math.Min(all.Y, one.Y);
                all = new(x, y, Math.Max(all.Right, one.Right) - x, Math.Max(all.Bottom, one.Bottom) - y);
            }

            return all;
        }
    }

    /// <summary>The entries on screen (every open level), for probes.</summary>
    internal IEnumerable<(string Label, Rect Bounds)> Entries => levels.SelectMany(l => l.Items.Zip(l.Rows, (item, row) => (item.Label, row)));
    // The sliders on screen: the row, and the track in it.
    private readonly List<(EnbModernMenuSlider Slider, string Label, Rect Row, Rect Track)> tracks = [];
    private (EnbModernMenuSlider Slider, Rect Track)? held;
    private EnbModernMenuSlider? unkept;
    internal Rect? TrackOf(string label)
    {
        foreach (var track in tracks) if (track.Label == label) return track.Track;
        return null;
    }

    private void Slide(EnbModernMenuSlider slider, double to)
    {
        to = Math.Round(Math.Clamp(to, 0, 1) * 100) / 100;
        if (to == slider.Now()) return;
        slider.Set(to); unkept = slider;
        written = false; Changed?.Invoke();
    }

    private void SlideTo(Point p)
    {
        if (held is { } at) Slide(at.Slider, (p.X - at.Track.X) / Math.Max(1, at.Track.Width));
    }

    private void KeepSlid()
    {
        held = null;
        if (unkept is not { } slid) return;
        unkept = null;
        slid.Keep();
    }

    /// <summary>The button goes up, wherever the mouse is.</summary>
    public void Release()
    {
        if (held is null) return;
        KeepSlid();
        written = false; Changed?.Invoke();
    }

    /// <summary>The wheel turns a slider under the mouse by one per cent; it is kept when the menu closes.</summary>
    public void Wheel(Point p, int by)
    {
        if (Open && held is null) foreach (var track in tracks) if (track.Row.Contains(p)) { Slide(track.Slider, track.Slider.Now() + Math.Sign(by) * .01); return; }
    }

    public bool Contains(Point p)
    {
        if (!Open) return false;
        foreach (var level in levels) if (level.Box.Contains(p)) return true;
        return false;
    }

    /// <summary>Tracks the pointer: resting on an entry that opens a menu opens it (and closes deeper ones).</summary>
    public bool Pointer(Point p)
    {
        pointer = p;
        if (!Open) return false;
        if (held is not null) { SlideTo(p); return true; }
        bool opened = false;
        for (int level = levels.Count - 1; level >= 0; level--)
        {
            var (box, list, rows, open) = levels[level];
            if (!box.Contains(p)) continue;
            int row = RowAt(rows, p);
            if (row >= 0 && row != open && (list[row].Opens || open >= 0))
            {
                levels[level] = (box, list, rows, list[row].Opens ? row : -1);
                if (levels.Count > level + 1) levels.RemoveRange(level + 1, levels.Count - level - 1);
                opened = true;
            }
            break;
        }
        // The draws show which rows the pointer is on: a move within the same rows changes nothing.
        long hot = HotRows(p);
        if (!opened && levels.Count > 0 && hot == hotRows) return true;
        hotRows = hot;
        written = false; Changed?.Invoke(); return true;
    }
    private long hotRows = -1;
    /// <summary>The entry under the pointer, as a number of its own, and what is said about it; none while a slider is held.</summary>
    internal (int Place, string? Tip) Told
    {
        get
        {
            if (Open && held is null)
                for (int level = levels.Count - 1; level >= 0; level--)
                    if (levels[level].Box.Contains(pointer)) return RowAt(levels[level].Rows, pointer) is >= 0 and var row ? (level * 1000 + row + 1, levels[level].Items[row].Tip) : default;
            return default;
        }
    }

    private static int RowAt(List<Rect> rows, Point p)
    {
        for (int i = 0; i < rows.Count; i++) if (rows[i].Contains(p)) return i;
        return -1;
    }
    // Which row of each level the pointer is on, folded into one key.
    private long HotRows(Point p)
    {
        long key = levels.Count;
        for (int level = 0; level < levels.Count; level++) key = key * 1_000_003 + RowAt(levels[level].Rows, p) + 1;
        return key;
    }

    /// <summary>A left or right press: an entry runs and the menu closes; anywhere else on the menu does nothing.
    /// Returns false when the press is not on the menu.</summary>
    public bool Press(Point p)
    {
        if (!Contains(p)) return false;
        for (int level = levels.Count - 1; level >= 0; level--)
        {
            var (box, list, rows, _) = levels[level];
            if (!box.Contains(p)) continue;
            int row = RowAt(rows, p);
            if (row < 0) return true;
            var item = list[row];
            if (item.Opens) { Pointer(p); return true; }
            if (item.Slider is { } slider)
            {
                foreach (var track in tracks) if (track.Slider == slider && p.X >= track.Track.X - 4 && p.X <= track.Track.Right + 4) { held = (slider, track.Track); SlideTo(p); written = false; Changed?.Invoke(); break; }
                return true;
            }
            if (!item.Enabled || item.Run is not { } run) return true;
            if (item.Checked is not null)
            {
                SoundRequested?.Invoke("TextClick03.wav");
                run();
                if (source is not null) items = source();
                written = false; Changed?.Invoke();
                return true;
            }
            Close(); SoundRequested?.Invoke("TextClick03.wav");
            run();
            return true;
        }
        return true;
    }

    /// <summary>The elements of the open menu alone, for the ported client; written in place, and only when it changed.</summary>
    internal List<EnbInterfaceTextElement> Elements(EnbUiSize size, double scale, double factor = 1)
    {
        if (!Open || EnbModernText.Renderer is not { } font) { if (!Open) levels.Clear(); menuImages.Clear(); written = false; }
        else if (!written || cachedSize != size || cachedScale != scale || cachedFactor != factor)
        {
            cachedFactor = factor;
            DrawChanged(size, scale, font);
        }
        return menuImages;
    }

    // The menu's images are kept by their place in a rebuild and written in place.
    // The hovered row's highlight is an element of its own, so it moves no other image out of its element.
    private readonly EnbTextElements keptTexts = new(), hoverTexts = new();
    private readonly List<EnbInterfaceTextElement> menuImages = [];

    // The rebuild's closures are made only when the menu's draws change.
    private double cachedFactor = 1;

    // A list that the player's scale makes higher than the screen is as high as has room there.
    private double Unit(EnbUiSize size)
    {
        double unit = EnbOwnDesk.UnitOf(size, cachedFactor);
        return cachedFactor == 1 ? unit : Math.Max(unit / cachedFactor, Math.Min(unit, size.Height / (24 * Longest(items) + 48)));

        static int Longest(IReadOnlyList<EnbModernMenuItem> list)
        {
            int most = list.Count;
            for (int i = 0; i < list.Count; i++) if (list[i].Children is { } children) most = Math.Max(most, Longest(children));
            return most;
        }
    }

    private void DrawChanged(EnbUiSize size, double scale, IEnbModernTextRenderer font)
    {
        cachedSize = size; cachedScale = scale;
        double u = Unit(size), text = 14 * u, pad = Math.Round(6 * u), row = Math.Round(24 * u), arrow = Math.Round(14 * u);
        var images = menuImages; images.Clear(); keptTexts.Begin(); hoverTexts.Begin();
        // Level 0 at the anchor; each open entry's menu beside its row (to the right, or the left at the screen edge).
        opened.Clear();
        foreach (var l in levels) opened.Add(l.Open);
        levels.Clear(); tracks.Clear();
        var list = items; Rect? parentRow = null; Rect? parentBox = null;
        for (int level = 0; list.Count > 0; level++)
        {
            string? heading = level == 0 ? title : null;
            double labelWidth = double.MinValue;
            for (int i = 0; i < list.Count; i++)
                labelWidth = Math.Max(labelWidth, font.Measure(list[i].Label, Pixels(text, scale)) / scale + (list[i].Checked is null ? 0 : Math.Round(12 * u) + pad) + (list[i].Slider is null ? 0 : Math.Round(190 * u)));
            if (heading is not null) labelWidth = Math.Max(labelWidth, font.Measure(heading, Pixels(text, scale)) / scale - arrow - pad);
            double width = Math.Ceiling(Math.Max(140 * u, pad * 3 + labelWidth + arrow + pad));
            double headHeight = heading is null ? 0 : row;
            double height = pad * 2 + headHeight + list.Count * row;
            double x, y;
            if (parentRow is { } pr && parentBox is { } pb)
            {
                x = pb.Right + width <= size.Width ? pb.Right - 1 : pb.X - width + 1;
                y = pr.Y - pad - headHeight;
            }
            else { x = anchor.X; y = above ? anchor.Y - height : anchor.Y; }
            // A small margin keeps the menu off the screen edge.
            double margin = Math.Round(4 * u);
            x = Snap(Math.Clamp(x, margin, Math.Max(margin, size.Width - width - margin)), scale); y = Snap(Math.Clamp(y, margin, Math.Max(margin, size.Height - height - margin)), scale);
            var box = new Rect(x, y, width, height);
            // The texts of what it lies over are not to be read through it.
            images.Add(keptTexts.NextText(EnbModernIcons.Fill(new(.03f, .05f, .12f), 255), box));
            Border(box, new(.35f, .45f, .75f));
            if (heading is not null)
            {
                Label(heading, new(box.X + pad * 1.5, box.Y + pad, box.Width - pad * 3, row), new(1, .85f, .3f));
                images.Add(keptTexts.NextText(EnbModernIcons.Fill(new(.35f, .45f, .75f), 160), new(box.X + pad, Snap(box.Y + pad + row - Math.Max(1, u), scale), box.Width - pad * 2, Math.Max(1 / scale, Math.Round(u * scale) / scale))));
            }
            if (rowLists.Count == level) rowLists.Add([]);
            var rows = rowLists[level]; rows.Clear();
            int open = level < opened.Count ? opened[level] : -1;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                var r = new Rect(box.X + pad / 2, Snap(box.Y + pad + headHeight + i * row, scale), box.Width - pad, row);
                rows.Add(r);
                if (item.Section)
                {
                    // A section label: muted, with a thin rule above it (not at the top of the menu).
                    if (i > 0) images.Add(keptTexts.NextText(EnbModernIcons.Fill(new(.35f, .45f, .75f), 130), new(r.X + pad / 2, Snap(r.Y + 2 * u, scale), r.Width - pad, Math.Max(1 / scale, Math.Round(u * scale) / scale))));
                    Label(item.Label, new(r.X + pad, r.Y + 2 * u, r.Width - pad * 2, r.Height), new(.6f, .72f, 1));
                    continue;
                }
                if (item.Slider is { } slider)
                {
                    double percent = Math.Round(44 * u), names = font.Measure(item.Label, Pixels(text, scale)) / scale + pad * 3;
                    var track = new Rect(Snap(r.X + pad + names, scale), Snap(r.Center.Y - 3 * u, scale), Math.Round(r.Width - pad * 2 - names - percent), Math.Round(6 * u));
                    tracks.Add((slider, item.Label, r, track));
                    Label(item.Label, new(r.X + pad, r.Y, names, r.Height), new(.9f, .93f, 1));
                    Slider(track, r, slider.Now(), held is null ? r.Contains(pointer) : held.Value.Slider == slider);
                    string value = Math.Round(slider.Now() * 100).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
                    Label(value, new(r.Right - pad - font.Measure(value, Pixels(text, scale)) / scale, r.Y, percent, r.Height), new(.9f, .93f, 1));
                    continue;
                }

                bool hot = r.Contains(pointer) || i == open;
                if (hot && item.Enabled) images.Add(hoverTexts.NextText(EnbModernIcons.Fill(new(.45f, .65f, 1), 70), r));
                EnbRgb color = !item.Enabled ? new(.45f, .5f, .6f) : hot ? new(1, 1, .45f) : new(.9f, .93f, 1);
                double labelX = r.X + pad;
                if (item.Checked is bool on)
                {
                    // A tick box before the label: its rim, filled when ticked.
                    double mark = Math.Round(12 * u);
                    var tick = new Rect(labelX, Snap(r.Center.Y - mark / 2, scale), mark, mark);
                    images.Add(keptTexts.NextText(EnbModernIcons.Fill(new(.08f, .11f, .22f), 255), tick));
                    Border(tick, new(.35f, .45f, .75f));
                    if (on) images.Add(keptTexts.NextText(EnbModernIcons.Fill(new(.45f, 1, .45f), 255), new(tick.X + mark * .25, tick.Y + mark * .25, mark * .5, mark * .5)));
                    labelX = tick.Right + pad;
                }
                Label(item.Label, new(labelX, r.Y, r.Right - pad - arrow - labelX, r.Height), color);
                if (item.Opens && EnbModernSymbols.Get("submenu", (int)Math.Round(arrow * scale), hot) is { } chevron)
                    images.Add(keptTexts.NextText(chevron, new(r.Right - pad / 2 - arrow, Snap(r.Center.Y - arrow / 2, scale), arrow, arrow)));
            }
            levels.Add((box, list, rows, open));
            if (open < 0 || open >= list.Count || list[open].Children is not { Count: > 0 } children) break;
            parentRow = rows[open]; parentBox = box; list = children;
        }
        written = true;

        void Label(string value, Rect area, EnbRgb color)
        {
            float px = Pixels(text, scale);
            if (font.Render(keptTexts.UpcomingText(), value, px, color) is not { } image) return;
            double pad_ = font.Padding(px) / scale, w = image.Width / scale, h = image.Height / scale;
            images.Add(keptTexts.NextText(image, new(Snap(area.X - pad_, scale), Snap(area.Center.Y - h / 2, scale), w, h)));
        }
        // As in the windows: the track, filled up to the thumb, and the thumb.
        void Slider(Rect track, Rect r, double value, bool lit)
        {
            double wide = Math.Round(12 * u), tall = Math.Round(18 * u);
            var thumb = new Rect(Snap(track.X + (track.Width - wide) * value, scale), Snap(r.Center.Y - tall / 2, scale), wide, tall);
            int high = (int)Math.Round(track.Height * scale);
            images.Add(hoverTexts.NextText(EnbModernIcons.Pill((int)Math.Round(track.Width * scale), high, new(0, 0, 0), 150), track));
            double filled = Math.Max(track.Height, thumb.Center.X - track.X);
            images.Add(hoverTexts.NextText(EnbModernIcons.Pill((int)Math.Round(filled * scale), high, new(.35f, .55f, .95f), 220), track with { Width = filled }));
            images.Add(hoverTexts.NextText(EnbModernIcons.Pill((int)Math.Round(wide * scale), (int)Math.Round(tall * scale), lit ? new(1, 1, .6f) : new(.85f, .9f, 1), 255), thumb));
        }
        void Border(Rect r, EnbRgb color)
        {
            double t = Math.Max(1, Math.Round(u * scale)) / scale;
            var fill = EnbModernIcons.Fill(color, 255);
            images.Add(keptTexts.NextText(fill, new(r.X, r.Y, r.Width, t))); images.Add(keptTexts.NextText(fill, new(r.X, r.Bottom - t, r.Width, t)));
            images.Add(keptTexts.NextText(fill, new(r.X, r.Y, t, r.Height))); images.Add(keptTexts.NextText(fill, new(r.Right - t, r.Y, t, r.Height)));
        }
    }

    private static float Pixels(double size, double scale) => (float)(size * scale);
    private static double Snap(double v, double scale) => Math.Round(v * scale) / scale;
}
