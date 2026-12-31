using System.Globalization;
using System.Text;

namespace EnbNext.DrawTrace;

/// <summary>A scene's recorded frames, in the text format "enbnext-draw-trace 1": UTF-8, '\n' lines, TAB-separated
/// fields, invariant culture; strings escape '\\', '\t' and '\n'; null is '-'; floats are written with "R". A line
/// starting with "# reason:" after the header is a reason (why a golden was corrected against retail): it is kept
/// with its line, written back unchanged, and not compared. No other comment form.</summary>
public sealed record class DrawTraceFile(string Scene, IReadOnlyList<DrawTraceFrame> Frames)
{
    public const string Header = "enbnext-draw-trace 1";
    public const string ReasonPrefix = "# reason:";

    /// <summary>The file's reason lines, each with its line index (0-based) in the file.</summary>
    public IReadOnlyList<DrawTraceReason> Reasons { get; init; } = [];
    private const int DrawFields = 16 + 16;

    public string Write()
    {
        var text = new StringBuilder();
        text.Append(Header).Append('\n');
        text.Append("scene ").Append(Escape(Scene)).Append('\n');
        foreach (var frame in Frames)
        {
            text.Append("frame ").Append(frame.Number.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var obj in frame.Objects)
                Line(text, "object", Hex(obj.RenderIdentity), Escape(obj.Kind), Bit(obj.Hidden), Int(obj.Lod));
            foreach (var draw in frame.Draws)
            {
                if (draw.World is not { Length: 16 }) throw new InvalidDataException($"draw {draw.Ordinal}: World needs 16 floats.");
                var fields = new List<string>
                {
                    Int(draw.Ordinal), Int(draw.Layer), Escape(draw.Pass), Escape(draw.Blend), Escape(draw.SortDisposition),
                    Int(draw.SortLevel), Hex(draw.RenderIdentity), Escape(draw.MeshName), Escape(draw.RenderObjectName),
                    Escape(draw.HierarchyName), Int(draw.PivotIndex), Escape(draw.InstancePath), Int(draw.MaterialPass),
                    Int(draw.BindingOrdinal), Int(draw.Lod), Bit(draw.Hidden),
                };
                foreach (float value in draw.World) fields.Add(value.ToString("R", CultureInfo.InvariantCulture));
                Line(text, "draw", [.. fields]);
            }
        }
        if (Reasons.Count == 0) return text.ToString();
        // Each reason goes back to its own line; the lines are in ascending order, so inserting in turn restores them.
        var lines = new List<string>(text.ToString().Split('\n'));
        lines.RemoveAt(lines.Count - 1);
        foreach (var reason in Reasons) lines.Insert(Math.Clamp(reason.Line, 1, lines.Count), reason.Text);
        return string.Join('\n', lines) + "\n";
    }

    public static DrawTraceFile Parse(string text)
    {
        var all = text.Split('\n');
        int total = all.Length;
        if (total != 0 && all[total - 1].Length == 0) total--;
        // Reason lines (after the header) are set aside with their line index; the rest is the trace.
        var reasons = new List<DrawTraceReason>();
        var lines = new List<string>(total);
        var numbers = new List<int>(total);
        for (int i = 0; i < total; i++)
        {
            if (i > 0 && all[i].StartsWith(ReasonPrefix, StringComparison.Ordinal)) { reasons.Add(new DrawTraceReason(i, all[i])); continue; }
            lines.Add(all[i]); numbers.Add(i + 1);
        }
        int count = lines.Count;
        if (count < 2 || lines[0] != Header) throw new InvalidDataException($"line 1: expected '{Header}', found '{(count == 0 ? "" : lines[0])}'.");
        if (!lines[1].StartsWith("scene ", StringComparison.Ordinal)) throw new InvalidDataException($"line {numbers[1]}: expected 'scene <name>'.");
        string scene = Unescape(lines[1]["scene ".Length..], numbers[1]) ?? throw new InvalidDataException($"line {numbers[1]}: the scene has no name.");
        var frames = new List<DrawTraceFrame>();
        int number = 0;
        List<DrawTraceObject>? objects = null;
        List<DrawTraceRecord>? draws = null;
        void Close() { if (objects is not null) frames.Add(new DrawTraceFrame(number, objects, draws!)); }
        for (int i = 2; i < count; i++)
        {
            int lineNumber = numbers[i];
            string line = lines[i];
            if (line.StartsWith("frame ", StringComparison.Ordinal))
            {
                Close();
                number = ParseInt(line["frame ".Length..], lineNumber);
                objects = []; draws = [];
                continue;
            }
            var fields = line.Split('\t');
            if (objects is null) throw new InvalidDataException($"line {lineNumber}: '{fields[0]}' before the first frame.");
            switch (fields[0])
            {
                case "object":
                    if (fields.Length != 5) throw new InvalidDataException($"line {lineNumber}: object needs 4 fields, found {fields.Length - 1}.");
                    objects.Add(new DrawTraceObject(ParseHex(fields[1], lineNumber), Unescape(fields[2], lineNumber) ?? "",
                        ParseBit(fields[3], lineNumber), ParseNullableInt(fields[4], lineNumber)));
                    break;
                case "draw":
                    if (fields.Length != DrawFields + 1) throw new InvalidDataException($"line {lineNumber}: draw needs {DrawFields} fields, found {fields.Length - 1}.");
                    var world = new float[16];
                    for (int w = 0; w < 16; w++)
                        if (!float.TryParse(fields[17 + w], NumberStyles.Float, CultureInfo.InvariantCulture, out world[w]))
                            throw new InvalidDataException($"line {lineNumber}: '{fields[17 + w]}' is not a number.");
                    draws!.Add(new DrawTraceRecord(
                        ParseInt(fields[1], lineNumber), ParseInt(fields[2], lineNumber), Unescape(fields[3], lineNumber),
                        Unescape(fields[4], lineNumber), Unescape(fields[5], lineNumber), ParseInt(fields[6], lineNumber),
                        ParseHex(fields[7], lineNumber), Unescape(fields[8], lineNumber), Unescape(fields[9], lineNumber),
                        Unescape(fields[10], lineNumber), ParseNullableInt(fields[11], lineNumber), Unescape(fields[12], lineNumber),
                        ParseInt(fields[13], lineNumber), ParseInt(fields[14], lineNumber), ParseNullableInt(fields[15], lineNumber),
                        ParseBit(fields[16], lineNumber), world));
                    break;
                default:
                    throw new InvalidDataException($"line {lineNumber}: unknown record '{fields[0]}'.");
            }
        }
        Close();
        return new DrawTraceFile(scene, frames) { Reasons = reasons };
    }

    private static void Line(StringBuilder text, string kind, params string[] fields)
    {
        text.Append(kind);
        foreach (string field in fields) text.Append('\t').Append(field);
        text.Append('\n');
    }
    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Int(int? value) => value is { } v ? Int(v) : "-";
    private static string Bit(bool value) => value ? "1" : "0";
    private static string Hex(ulong value) => value.ToString("X", CultureInfo.InvariantCulture);

    // '-' alone is null; a string that is '-' itself is written '\-'.
    private static string Escape(string? value)
    {
        if (value is null) return "-";
        if (value == "-") return "\\-";
        return value.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n");
    }
    private static string? Unescape(string field, int lineNumber)
    {
        if (field == "-") return null;
        var text = new StringBuilder(field.Length);
        for (int i = 0; i < field.Length; i++)
        {
            char c = field[i];
            if (c != '\\') { text.Append(c); continue; }
            if (++i == field.Length) throw new InvalidDataException($"line {lineNumber}: a string ends in '\\'.");
            text.Append(field[i] switch
            {
                '\\' => '\\', 't' => '\t', 'n' => '\n', '-' => '-',
                _ => throw new InvalidDataException($"line {lineNumber}: unknown escape '\\{field[i]}'."),
            });
        }
        return text.ToString();
    }
    private static int ParseInt(string field, int lineNumber)
        => int.TryParse(field, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value
            : throw new InvalidDataException($"line {lineNumber}: '{field}' is not a number.");
    private static int? ParseNullableInt(string field, int lineNumber) => field == "-" ? null : ParseInt(field, lineNumber);
    private static ulong ParseHex(string field, int lineNumber)
        => ulong.TryParse(field, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong value) ? value
            : throw new InvalidDataException($"line {lineNumber}: '{field}' is not a hex identity.");
    private static bool ParseBit(string field, int lineNumber)
        => field switch { "0" => false, "1" => true, _ => throw new InvalidDataException($"line {lineNumber}: '{field}' is not 0 or 1.") };
}
