using System.Text;

namespace EnbNext.App;

/// <summary>A change of an ini file put on top of what the file holds now. The port reads such a file, changes some values in memory and writes all of it (009C8BD0); another client may have written its own in between, and what the port's
/// reader leaves out (a comment, a value that is empty) would be lost. So only what differs between what was read and what is written goes into the file, line by line; all else stays as it is.
/// <para>The sections of an options file have a number for a name, and the option's name is a value in them ("OptionName"): such a section is that of its option, whatever number it has in either file, and it is never taken away.</para></summary>
internal static class EnbIniMerge
{
    private sealed class Section(string name)
    {
        public readonly string Name = name;
        /// <summary>What it is found by.</summary>
        public string Id = name;
        /// <summary>The lines behind the head, up to the next one.</summary>
        public readonly List<string> Lines = [];
    }

    /// <param name="from">What the client had read; null: nothing, then every value it writes is a new one and none is taken away.</param>
    /// <param name="to">What it writes.</param>
    /// <param name="now">What the file holds; null: there is none.</param>
    /// <param name="careful">The client could not read the file and had <paramref name="from"/> or its own defaults instead, and it writes those too. So a value that is there gives way only to one that was another one in
    /// <paramref name="from"/>, by more than how it is written, and none is taken away.</param>
    public static byte[] Apply(ReadOnlySpan<byte> from, ReadOnlySpan<byte> to, ReadOnlySpan<byte> now, bool careful = false)
    {
        var (before, _) = Read(from);
        var (after, order) = Read(to);
        Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (var section in Split(to).Sections) names.TryAdd(section.Id, section.Name);
        var (head, file) = Split(now);
        foreach (var ((section, key), _) in before)
            if (!careful && !IsOption(section) && !after.ContainsKey((section, key)) && Find(file, section) is { } place)
                place.Lines.RemoveAll(l => KeyOf(l, out _) is { } k && Same(k, key));
        foreach (var (section, key) in order)
        {
            // The port writes its options in an order of its own over the sections that are there, and leaves what else is in them, which is of another option.
            if (IsOption(section) && !Same(key, "OptionName") && !Same(key, "OptionValue")) continue;
            string value = after[(section, key)];
            bool had = before.TryGetValue((section, key), out string? was);
            if (had && (was == value || careful && SameNumber(was!, value))) continue;
            var place = Find(file, section);
            if (place is null) file.Add(place = new(NewName(file, section, names[section])) { Id = section });
            string line = key + "=" + value;
            int at = place.Lines.FindIndex(l => KeyOf(l, out _) is { } k && Same(k, key));
            if (at >= 0)
            {
                if (careful && !had) continue;
                place.Lines[at] = line;
                continue;
            }
            // Behind the last line with something in it.
            at = place.Lines.Count;
            while (at > 0 && place.Lines[at - 1].AsSpan().Trim().IsEmpty) at--;
            place.Lines.Insert(at, line);
        }
        var text = new StringBuilder();
        foreach (string line in head) text.Append(line).Append("\r\n");
        foreach (var section in file)
        {
            // One the client took everything out of goes with its head; one that never had anything stays.
            if (section.Lines.TrueForAll(l => l.AsSpan().Trim().IsEmpty) && Had(before, section.Id)) continue;
            text.Append('[').Append(section.Name).Append("]\r\n");
            foreach (string line in section.Lines) text.Append(line).Append("\r\n");
            if (section.Lines.Count == 0 || !section.Lines[^1].AsSpan().Trim().IsEmpty) text.Append("\r\n");
        }
        return Encoding.Latin1.GetBytes(text.ToString());
    }

    private static bool SameNumber(string a, string b)
        => double.TryParse(a, System.Globalization.CultureInfo.InvariantCulture, out double x) && double.TryParse(b, System.Globalization.CultureInfo.InvariantCulture, out double y) && x == y;
    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private static Section? Find(List<Section> file, string name) => file.Find(s => Same(s.Id, name));

    private static bool IsOption(string id) => id.Contains('\n');

    // An option's section comes behind the last of its kind: the port reads them by their numbers until one is missing (007F84F0).
    private static string NewName(List<Section> file, string id, string name)
    {
        if (id == name) return name;
        string kind = name[..(name.LastIndexOf('-') + 1)];
        return kind + file.Count(s => s.Name.StartsWith(kind, StringComparison.OrdinalIgnoreCase)).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool Had(Dictionary<(string, string), string> values, string section)
    {
        foreach (var ((name, _), _) in values)
            if (Same(name, section)) return true;
        return false;
    }

    private sealed class Names : IEqualityComparer<(string, string)>
    {
        public bool Equals((string, string) a, (string, string) b) => Same(a.Item1, b.Item1) && Same(a.Item2, b.Item2);
        public int GetHashCode((string, string) name) => HashCode.Combine(name.Item1.GetHashCode(StringComparison.OrdinalIgnoreCase), name.Item2.GetHashCode(StringComparison.OrdinalIgnoreCase));
    }

    // The values as the port's reader has them (009C8380): the first of a name, none that is empty.
    private static (Dictionary<(string Section, string Key), string> Values, List<(string Section, string Key)> Order) Read(ReadOnlySpan<byte> bytes)
    {
        var values = new Dictionary<(string, string), string>(new Names());
        List<(string, string)> order = [];
        foreach (var section in Split(bytes).Sections)
            foreach (string line in section.Lines)
                if (KeyOf(line, out string value) is { } key && value.Length != 0 && values.TryAdd((section.Id, key), value)) order.Add((section.Id, key));
        return (values, order);
    }

    // What stands before the first section, and the sections.
    private static (List<string> Head, List<Section> Sections) Split(ReadOnlySpan<byte> bytes)
    {
        List<string> head = [];
        List<Section> sections = [];
        string text = Encoding.Latin1.GetString(bytes);
        if (text.Length == 0) return (head, sections);
        string[] lines = text.Split('\n');
        int count = lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
        for (int i = 0; i < count; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.StartsWith('[') && line.IndexOf(']') is > 0 and var end) sections.Add(new(line[1..end].Trim()));
            else (sections.Count == 0 ? head : sections[^1].Lines).Add(line);
        }
        foreach (var section in sections)
            foreach (string line in section.Lines)
                if (section.Name.Contains('-') && KeyOf(line, out string option) is { } key && Same(key, "OptionName") && option.Length != 0)
                {
                    section.Id = section.Name[..(section.Name.LastIndexOf('-') + 1)] + "\n" + option;
                    break;
                }
        return (head, sections);
    }

    // As 009C8380 reads a line: a ';' ends it, the first '=' parts it, both sides without the blanks around them.
    private static string? KeyOf(string line, out string value)
    {
        value = "";
        int comment = line.IndexOf(';');
        if (comment >= 0) line = line[..comment];
        int at = line.IndexOf('=');
        if (at <= 0 || line.AsSpan(0, at).Trim().IsEmpty) return null;
        value = line[(at + 1)..].Trim();
        return line[..at].Trim();
    }
}
