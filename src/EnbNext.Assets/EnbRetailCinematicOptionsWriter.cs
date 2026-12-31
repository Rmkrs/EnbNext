using System.Globalization;
using System.Text;
namespace EnbNext.Assets;

public static class EnbRetailCinematicOptionsWriter
{

    /// <summary>
    /// Next "Same settings for all characters": another character's options file with this character's own options
    /// kept (graphics, sound, its chat channels and its captain's log page). The other character's remaining options
    /// replace or join this character's; this character's other options stay.
    /// </summary>
    public static string ShareOptions(string source, string own)
    {
        var values = new List<(string Kind, string Name, string Value)>();
        foreach (var (section, entries) in EnbRetailIniDocument.Parse(source).EnumerateSections())
        {
            int dash = section.IndexOf('-');
            if (dash <= 0 || !entries.TryGetValue("OptionName", out var name) || !entries.TryGetValue("OptionValue", out var value) || OwnOption(name)) continue;
            string? kind = KnownKind(section.AsSpan(0, dash));
            if (kind is not null && ValidText(name, true) && ValidText(value, false)) values.Add((kind, name, value));
        }
        return UpdateValues(own, [.. values]);
    }
    /// <summary>
    /// Two clients changed options since both had the same (<paramref name="from"/>): those that have another value in
    /// <paramref name="mine"/> than they had go into <paramref name="now"/>, which the other client wrote. An option that
    /// was not in the file before is there because all of them were written, not because somebody chose it.
    /// </summary>
    public static string JoinOptions(string from, string mine, string now)
    {
        var was = Options(from).ToDictionary(static o => o.Name, static o => o.Value, StringComparer.OrdinalIgnoreCase);
        var there = Options(now).Select(static o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return UpdateValues(now, [.. Options(mine).Where(o => was.TryGetValue(o.Name, out var before) ? !Same(o.Kind, before, o.Value) : !there.Contains(o.Name))]);
    }

    // Each once, as it is found last; without those that stay each character's own.
    private static IEnumerable<(string Kind, string Name, string Value)> Options(string text)
    {
        var all = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (section, entries) in EnbRetailIniDocument.Parse(text).EnumerateSections())
        {
            int dash = section.IndexOf('-');
            if (dash > 0 && KnownKind(section.AsSpan(0, dash)) is { } kind && entries.TryGetValue("OptionName", out var name) && entries.TryGetValue("OptionValue", out var value) && !OwnOption(name) && ValidText(name, true) && ValidText(value, false))
                all[name] = (kind, name, value);
        }
        return all.Values;
    }

    // "20" and the client's own "20.000000" are one value, and so are "yes" and "1".
    private static bool Same(string kind, string a, string b)
    {
        if (a.Equals(b, StringComparison.Ordinal)) return true;
        if (kind == "BOOL") return IsYes(a) == IsYes(b);
        if (kind == "STRING") return false;
        string[] one = a.Split(','), other = b.Split(',');
        if (one.Length != other.Length) return false;
        for (int i = 0; i < one.Length; i++)
            if (!double.TryParse(one[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) || !double.TryParse(other[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) || Math.Abs(x - y) > 2e-6 * (1 + Math.Abs(x))) return false;
        return true;

        static bool IsYes(string text) => text.TrimStart() is [var first, ..] && char.ToLowerInvariant(first) is 'y' or 't' or '1';
    }

    /// <summary>Options that stay each character's own when settings are shared.</summary>
    public static bool OwnOption(string name) => name.StartsWith("Graphics_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Sound_", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Channel_", StringComparison.OrdinalIgnoreCase) || name.Equals("Current_Log_Page", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] Kinds = ["BOOL", "INT", "FLOAT", "STRING", "VECTOR3"];
    private static string? KnownKind(ReadOnlySpan<char> kind)
    {
        foreach (var known in Kinds) if (kind.Equals(known, StringComparison.OrdinalIgnoreCase)) return known;
        return null;
    }
    private static bool ValidText(string text, bool name)
    {
        foreach (char c in text) if (c is '\r' or '\n' || name && c == '=') return false;
        return true;
    }

    /// <summary>
    /// Writes each option into the document: every section of the option's kind naming it gets its value lines
    /// replaced (or a value line added at the section's end); an option no section names is added as a new section
    /// at the first free number. The document is indexed once and written out once.
    /// </summary>
    public static string UpdateValues(string text, (string Kind, string Name, string Value)[] values)
    {
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        // Line ranges of the document as split on '\n' after "\r\n" became '\n'.
        var starts = new List<int>(); var lengths = new List<int>();
        for (int at = 0; ;)
        {
            int end = text.IndexOf('\n', at);
            if (end < 0) { starts.Add(at); lengths.Add(text.Length - at); break; }
            int length = end - at;
            if (length > 0 && text[end - 1] == '\r') length--;
            starts.Add(at); lengths.Add(length); at = end + 1;
        }
        int count = starts.Count;
        var headers = new List<int>();
        for (int i = 0; i < count; i++) if (Line(text, starts, lengths, i).TrimStart().StartsWith('[')) headers.Add(i);
        string?[] replaced = new string?[count];
        string?[] inserted = new string?[count + 1];
        List<Added>? added = null;
        bool tailAfterAdded = false;

        foreach (var (kind, name, value) in values)
        {
            if (Array.IndexOf(Kinds, kind) < 0 || !ValidText(name, true) || !ValidText(value, false))
                throw new ArgumentException("Invalid retail option.");
            string valueLine = "OptionValue=" + value;
            bool found = false;
            for (int h = 0; h < headers.Count; h++)
            {
                int start = headers[h], end = h + 1 < headers.Count ? headers[h + 1] : count;
                if (!HeaderOfKind(Line(text, starts, lengths, start).Trim(), kind)) continue;
                bool named = false;
                for (int i = start + 1; i < end && !named; i++)
                    named = replaced[i] is null && IsName(Line(text, starts, lengths, i), name);
                if (!named) continue;
                bool wrote = false;
                for (int i = start + 1; i < end; i++)
                    if (replaced[i] is not null || IsValueLine(Line(text, starts, lengths, i))) { replaced[i] = valueLine; wrote = true; }
                if (inserted[end] is not null) { inserted[end] = valueLine; wrote = true; }
                if (!wrote) { inserted[end] = valueLine; if (end == count) tailAfterAdded = added is not null; }
                found = true;
            }
            if (added is not null)
                foreach (var section in added)
                    if (section.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase) && NameMatches(section.Name, name)) { section.Value = value; found = true; }
            if (!found)
            {
                int index = 0;
                while (IndexInUse(text, starts, lengths, headers, added, kind, index)) index++;
                (added ??= []).Add(new Added { Kind = kind, Index = index, Name = name, Value = value });
            }
        }

        var output = new StringBuilder(text.Length + 64);
        bool first = true;
        void Separate() { if (!first) output.Append(newline); first = false; }
        for (int i = 0; i <= count; i++)
        {
            if (inserted[i] is { } extra && !(i == count && tailAfterAdded)) { Separate(); output.Append(extra); }
            if (i == count) break;
            Separate();
            if (replaced[i] is { } line) output.Append(line); else output.Append(text, starts[i], lengths[i]);
        }
        if (added is not null)
            foreach (var section in added)
            {
                Separate(); Separate();
                // A value line added to the document's last section after a new section was appended sits after
                // that section's blank line, as inserting it at the last section's end would place it.
                if (tailAfterAdded && ReferenceEquals(section, added[0])) { output.Append(inserted[count]); Separate(); }
                output.Append('[').Append(section.Kind).Append('-').Append(section.Index.ToString("000", CultureInfo.InvariantCulture)).Append(']');
                Separate(); output.Append("OptionName=").Append(section.Name);
                Separate(); output.Append("OptionValue=").Append(section.Value);
            }
        return output.ToString();
    }

    private sealed class Added { public string Kind = "", Name = "", Value = ""; public int Index; }

    private static ReadOnlySpan<char> Line(string text, List<int> starts, List<int> lengths, int i) => text.AsSpan(starts[i], lengths[i]);

    private static bool HeaderOfKind(ReadOnlySpan<char> trimmed, string kind)
        => trimmed.Length >= kind.Length + 2 && trimmed[0] == '[' && trimmed.Slice(1, kind.Length).Equals(kind, StringComparison.OrdinalIgnoreCase) && trimmed[kind.Length + 1] == '-';

    // "^\s*OptionName\s*=\s*<name>\s*$", case-insensitive.
    private static bool IsName(ReadOnlySpan<char> line, string name)
    {
        var rest = line.TrimStart();
        if (!rest.StartsWith("OptionName", StringComparison.OrdinalIgnoreCase)) return false;
        rest = rest["OptionName".Length..].TrimStart();
        return rest.Length > 0 && rest[0] == '=' && NameMatches(rest[1..], name);
    }
    private static bool NameMatches(ReadOnlySpan<char> afterEquals, string name)
    {
        var rest = afterEquals.TrimStart();
        return rest.StartsWith(name, StringComparison.OrdinalIgnoreCase) && rest[name.Length..].IsWhiteSpace();
    }
    // "^\s*OptionValue\s*=", case-insensitive.
    private static bool IsValueLine(ReadOnlySpan<char> line)
    {
        var rest = line.TrimStart();
        if (!rest.StartsWith("OptionValue", StringComparison.OrdinalIgnoreCase)) return false;
        rest = rest["OptionValue".Length..].TrimStart();
        return rest.Length > 0 && rest[0] == '=';
    }

    // Whether a line reads "[<kind>-<index:000>]" once trimmed.
    private static bool IndexInUse(string text, List<int> starts, List<int> lengths, List<int> headers, List<Added>? added, string kind, int index)
    {
        Span<char> number = stackalloc char[16];
        index.TryFormat(number, out int written, "000", CultureInfo.InvariantCulture);
        var digits = number[..written];
        foreach (int h in headers)
        {
            var trimmed = Line(text, starts, lengths, h).Trim();
            if (trimmed.Length == kind.Length + 3 + written && HeaderOfKind(trimmed, kind) && trimmed[^1] == ']'
                && trimmed.Slice(kind.Length + 2, written).SequenceEqual(digits)) return true;
        }
        if (added is not null)
            foreach (var section in added)
                if (section.Index == index && section.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
