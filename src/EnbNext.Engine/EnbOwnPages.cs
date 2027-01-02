using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a line of a window of the client's that is typed in, as Next's window over it last saw it; of a password only its stars.</summary>
internal sealed unsafe class EnbOwnTheirLine(int most)
{
    private readonly byte[] _text = new byte[most];
    private int _length;

    public int Caret { get; private set; }
    public bool Active { get; private set; }

    /// <summary>True when it is another one than before. It makes nothing.</summary>
    public bool Read(EnbTextGadget? line)
    {
        bool active = line is { Active3C: true }, changed = active != Active;
        Active = active;
        if (line is null) return changed;
        byte* text = stackalloc byte[_text.Length];
        int caret;
        line.GetText(text, (uint)_text.Length, &caret, null, null, line.AsStars5C);
        changed |= EnbOwnChat.Keep(new(text, EnbStringEditor.StrLen(text)), _text, ref _length) | caret != Caret;
        Caret = caret;
        return changed;
    }

    public ReadOnlySpan<char> Write(Span<char> to) => to[..Encoding.Latin1.GetChars(_text.AsSpan(0, _length), to)];

    /// <summary>With the caret in it as a line, as the earlier client's windows have it.</summary>
    public string WithCaret()
    {
        string text = Encoding.Latin1.GetString(_text, 0, _length);
        return Active ? text.Insert(Math.Clamp(Caret, 0, text.Length), "|") : text;
    }

    /// <summary>All keys are that line's while it is typed in: Enter, Tab and Escape do there what they do in retail. False: it is no key to the client (shift, control and alt alone).</summary>
    public static bool Key(EnbTextGadget line, in EnbInputEvent e)
    {
        if (e.Key is 0x10 or 0x11 or 0x12) return false;
        var key = e;
        line.HandleInput(ref key, e.X, e.Y, 0x100);
        return true;
    }
}

/// <summary>Not in the original client: the words of the client's windows as its files have them (the labels of a layout, the tooltips), read once.</summary>
internal static class EnbOwnWords
{
    // By the file and the section of a tooltip or the StringID of a label.
    private static readonly Dictionary<(string File, string Id, string Key), string> s_words = new(new ById());
    private static readonly HashSet<string> s_files = [];

    // A label is found by its StringID whatever its letters.
    private sealed class ById : IEqualityComparer<(string, string, string)>
    {
        public bool Equals((string, string, string) a, (string, string, string) b) => a.Item1 == b.Item1 && a.Item3 == b.Item3 && a.Item2.Equals(b.Item2, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string, string, string) of) => HashCode.Combine(of.Item1, of.Item3, of.Item2.GetHashCode(StringComparison.OrdinalIgnoreCase));
    }

    private static string Read(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key)
    {
        Span<byte> text = stackalloc byte[0x400];
        text.Clear();
        ini.GetString(section, key, ""u8, text);
        int end = text.IndexOf((byte)0);
        return Encoding.Latin1.GetString(text[..(end < 0 ? text.Length : end)]).Trim();
    }

    /// <summary>The words of a label of a layout (fa_*.ini: String0 of the section with that StringID).</summary>
    public static string Label(string file, string id, string other) => Word(file, id, "", other);

    /// <summary>The first words at that bone.</summary>
    public static string Attached(string file, string bone, string other) => Word(file, bone, "Attach", other);

    private static string Word(string file, string id, string key, string other)
    {
        if (s_files.Add(file))
        {
            using var ini = new EnbIniClass();
            if (EnbGameFiles.Factory is { } files && ini.LoadFile(files, file))
                for (var node = ini.FirstSection; node is { } section; node = section.Next)
                {
                    string words = Read(ini, section.Name, "String0"u8);
                    if (Read(ini, section.Name, "StringID"u8) is { Length: > 0 } name) s_words[(file, name, "")] = words;
                    if (words.Length > 0 && Read(ini, section.Name, "Attach"u8) is { Length: > 0 } bone) s_words.TryAdd((file, bone, "Attach"), words);
                }
        }
        return s_words.TryGetValue((file, id, key), out string? text) && text.Length > 0 ? text : other;
    }

    public static string Tip(string section, string key)
    {
        const string file = "tooltip.ini";
        if (s_words.TryGetValue((file, section, key), out string? known)) return known;
        using var ini = new EnbIniClass();
        return s_words[(file, section, key)] = EnbGameFiles.Factory is { } files && ini.LoadFile(files, file) ? Read(ini, Encoding.ASCII.GetBytes(section), Encoding.ASCII.GetBytes(key)) : "";
    }

    /// <summary>For tests, whose files are gone with them.</summary>
    internal static void Forget()
    {
        s_words.Clear();
        s_files.Clear();
    }
}

/// <summary>Not in the original client: a window of the Modern UI over one of the client's, which stays open behind it and is not seen: it asks the server, hears the answers and knows what can be done; a click here presses its button.</summary>
internal abstract class EnbOwnPage(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    /// <summary>A lying slider in that row: the track, filled up to the thumb, and the thumb at that part of it (0 to 1). The mouse finds it as high as the row.</summary>
    protected void SliderAt(int part, int index, EnbUiRect row, double x, double width, double value, bool enabled = true, string? tip = null)
    {
        double u = Unit, scale = Desk.Scale;
        var track = new EnbUiRect(Snap(x), Snap(row.Center.Y - 3 * u), Math.Round(width), Math.Round(6 * u));
        double thumbWidth = Math.Round(12 * u), thumbHeight = Math.Round(18 * u);
        var thumb = new EnbUiRect(Snap(track.X + (track.Width - thumbWidth) * value), Snap(row.Center.Y - thumbHeight / 2), thumbWidth, thumbHeight);
        bool hot = enabled && (Hover == (part, index) || Held == (part, index));
        int high = (int)Math.Round(track.Height * scale);
        Picture(EnbModernIcons.Pill((int)Math.Round(track.Width * scale), high, new(0, 0, 0), 150), track);
        double filled = Math.Max(track.Height, thumb.Center.X - track.X);
        if (enabled) Picture(EnbModernIcons.Pill((int)Math.Round(filled * scale), high, new(.35f, .55f, .95f), 220), track with { Width = filled });
        Picture(EnbModernIcons.Pill((int)Math.Round(thumbWidth * scale), (int)Math.Round(thumbHeight * scale), hot ? new(1, 1, .6f) : enabled ? new(.85f, .9f, 1) : new(.45f, .48f, .55f), 255), thumb);
        if (enabled) Place(part, index, new(track.X, row.Y, track.Width, row.Height), tip);
    }

    /// <summary>Which part of that track the mouse is at, 0 to 1. The thumb always lies on it, so that is the value.</summary>
    protected static double Along(EnbUiRect track, EnbUiPoint at) => Math.Clamp((at.X - track.X) / Math.Max(1, track.Width), 0, 1);

    protected static readonly EnbRgb Title = new(1, .85f, .3f), Plain = new(1, 1, 1), Words = new(.9f, .93f, 1), Quiet = new(.7f, .75f, .88f), Hot = new(1, 1, .45f), Section = new(.7f, .8f, 1), Second = new(.88f, .91f, .97f),
        Away = new(.55f, .58f, .66f), AwayToo = new(.5f, .53f, .6f), Empty = new(.55f, .6f, .7f);
    /// <summary>The ground of a list: the wheel turns it, and it moves no window.</summary>
    protected internal const int ListPart = 9;
    private bool _leaves;

    /// <summary>The client's window is open.</summary>
    protected abstract bool Stands { get; }
    protected override bool HasSettings => true;
    internal bool IsDue => Stands;

    /// <summary>The player closes this one, so the client's closes as with its own cross.</summary>
    protected abstract void CloseTheirs();

    /// <summary>In each frame: open as long as the client's is.</summary>
    internal void Follow()
    {
        Desk.Following(this, true);
        if (!Stands && !Desk.Samples(AsAWhole)) Close(); // Edit mode shows it without the client's, which nobody has opened
        else if (!IsOpen && Open()) EnbOwnSmallMenus.CloseAll(); // one of Next's own opens no window of the client's
    }

    /// <summary>The Modern UI goes, and the client's own window is seen again.</summary>
    internal void Leave()
    {
        Desk.Following(this, false);
        _leaves = true;
        Close();
        _leaves = false;
    }

    protected override void Closed()
    {
        if (!_leaves && Stands) CloseTheirs();
    }

    // On none of them does the right button do anything there.
    protected override bool OnlyLeft => true;

    // ---- what these windows look like

    protected double Letters => 14 * Unit;
    protected double Small => 12 * Unit;
    protected double Head => 24 * Unit;
    protected double Gap => 4 * Unit;
    protected double RowHeight => Math.Round(22 * Unit);

    /// <summary>A button as wide as its words with so much room on both sides.</summary>
    protected double WidthOf(string label) => Math.Ceiling(Measure(label, Letters) + 24 * Unit);

    protected void Wrap(string text, double width, double size, List<string> lines)
    {
        lines.Clear();
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string whole in paragraph.Replace("\r", "", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string word = whole;
                while (word.Length > 1 && Measure(word, size) > width)
                {
                    if (line.Length > 0) lines.Add(line);
                    int fits = word.Length - 1;
                    while (fits > 1 && Measure(word.AsSpan(0, fits), size) > width) fits--;
                    lines.Add(word[..fits]);
                    (line, word) = ("", word[fits..]);
                }

                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(next, size) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = next;
            }
            lines.Add(line);
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
    }

    /// <summary>The band of a row of a list: every second one darker, the chosen one lit, the light under the mouse.</summary>
    protected void Band(int part, int index, EnbUiRect row, bool second, bool chosen, bool light)
    {
        double u = Unit;
        var band = new EnbUiRect(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height);
        if (second) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), band);
        if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 46), band);
        if (light && (chosen || Hover == (part, index))) Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * Desk.Scale), (int)Math.Round(row.Height * Desk.Scale)), row);
    }

    /// <summary>A box with a tick and its words; round when it is one of several (<paramref name="one"/>).</summary>
    protected void Tick(int part, int index, string label, EnbUiRect row, bool on, bool enabled, bool one)
    {
        double u = Unit, scale = Desk.Scale;
        if (enabled) Place(part, index, row);
        bool hot = enabled && Hover == (part, index);
        int box = (int)Math.Round(14 * u * scale);
        Picture(EnbModernIcons.Check(box, on, hot, one), new(Snap(row.X + 4 * u), Snap(row.Center.Y - box / scale / 2), box / scale, box / scale), enabled ? 1 : .5f);
        Text(label, new(row.X + 4 * u + box / scale + 8 * u, row.Y, row.Width, row.Height), hot ? Hot : enabled ? Words : AwayToo, Letters);
    }

    /// <summary>The words over a column; the one the list is sorted by is gold.</summary>
    protected void Heading(int part, int index, string label, EnbUiRect bounds, bool active, string tip)
    {
        Place(part, index, bounds, tip);
        Text(label, bounds, active ? Title : Hover == (part, index) ? Hot : Quiet, Letters);
    }

    protected static unsafe string Latin(EnbHeapString* text) => Encoding.Latin1.GetString(text->Span);
}
