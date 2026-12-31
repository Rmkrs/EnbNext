using System.Globalization;

namespace EnbNext.Assets;

/// <summary>
/// Small deterministic INI reader for retail Earth &amp; Beyond presentation data.
/// Section and key lookup are case-insensitive, duplicate keys use the last
/// value encountered, and bare keys are preserved with an empty value. That is how Next's own windows read.
/// <see cref="ParseRetail"/> reads as retail does, and everything ported uses it: names by their exact bytes, the first of two equal ones.
/// </summary>
public sealed class EnbRetailIniDocument
{
    // The document is kept as flat tables, as retail keeps its INI text: every distinct key and value text once in one
    // text, each entry as the ids of its key and value texts (sections' entries laid out together, in first-seen key
    // order), and one hash over (section, key). A text becomes a string only when something reads it as one, once,
    // and equal texts share that string. A section is handed out as a small view over those tables, made when it is
    // first asked for.
    private readonly string _text;
    private readonly int[] _textEnds;
    private readonly string?[] _strings;
    private readonly string[] _sectionNames;
    private readonly int[] _sectionStart;
    private readonly int[] _sectionCount;
    private readonly int[] _sectionBuckets;
    private readonly int[] _sectionNext;
    private readonly Entry[] _entries;
    private readonly int[] _keyBuckets;
    private readonly int[] _keyNext;
    private readonly Section?[] _sections;
    private readonly bool _exact;

    // A value of -1 is the empty text.
    private readonly record struct Entry(int Key, int Value);

    private EnbRetailIniDocument(string text, int[] textEnds, string[] sectionNames, int[] sectionStart, int[] sectionCount, Entry[] entries, bool exact)
    {
        _exact = exact;
        _text = text; _textEnds = textEnds; _strings = new string?[textEnds.Length];
        _sectionNames = sectionNames; _sectionStart = sectionStart; _sectionCount = sectionCount;
        _entries = entries;
        _sections = new Section?[sectionNames.Length];
        _sectionBuckets = Buckets(sectionNames.Length);
        _sectionNext = new int[sectionNames.Length];
        for (int section = 0; section < sectionNames.Length; section++)
        {
            ref int head = ref _sectionBuckets[Hash(sectionNames[section]) & (_sectionBuckets.Length - 1)];
            _sectionNext[section] = head; head = section;
        }
        _keyBuckets = Buckets(entries.Length);
        _keyNext = new int[entries.Length];
        for (int section = 0; section < sectionNames.Length; section++)
            for (int entry = sectionStart[section], end = entry + sectionCount[section]; entry < end; entry++)
            {
                ref int head = ref _keyBuckets[KeyHash(section, KeySpan(entry)) & (_keyBuckets.Length - 1)];
                _keyNext[entry] = head; head = entry;
            }
    }

    private static int[] Buckets(int count)
    {
        var buckets = new int[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(8, count))];
        Array.Fill(buckets, -1);
        return buckets;
    }
    private static StringComparison Names(bool exact) => exact ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    private int Hash(ReadOnlySpan<char> text) => string.GetHashCode(text, Names(_exact));
    private int KeyHash(int section, ReadOnlySpan<char> key) => Hash(key) ^ (section * -1640531535);

    private ReadOnlySpan<char> TextSpan(int id)
    {
        int start = id == 0 ? 0 : _textEnds[id - 1];
        return _text.AsSpan(start, _textEnds[id] - start);
    }
    private string Text(int id) => id < 0 ? string.Empty : _strings[id] ??= EnbAssetNames.Of(TextSpan(id));
    private ReadOnlySpan<char> KeySpan(int entry) => TextSpan(_entries[entry].Key);
    private string KeyText(int entry) => Text(_entries[entry].Key);
    private string ValueText(int entry) => Text(_entries[entry].Value);

    public int SectionCount => _sectionNames.Length;

    public IEnumerable<string> SectionNames => _sectionNames;

    public static EnbRetailIniDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string resolved = EnbNext.Installation.EnbPathCase.Resolve(path);
        // The file is read and decoded into pooled buffers (as File.ReadAllText decodes it: UTF-8, its byte order mark
        // skipped); a file marked as another Unicode form is read through File.ReadAllText.
        using var file = new FileStream(resolved, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
        long fileLength = file.Length;
        if (fileLength > int.MaxValue / 4) return Parse(File.ReadAllText(resolved));
        int length = (int)fileLength;
        byte[] bytes = System.Buffers.ArrayPool<byte>.Shared.Rent(Math.Max(1, length));
        char[]? chars = null;
        try
        {
            int read = 0;
            while (read < length)
            {
                int got = file.Read(bytes, read, length - read);
                if (got == 0) break;
                read += got;
            }
            var data = bytes.AsSpan(0, read);
            if (data.Length >= 2 && (data[0] == 0xFE && data[1] == 0xFF || data[0] == 0xFF && data[1] == 0xFE))
                return Parse(File.ReadAllText(resolved));
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) data = data[3..];
            chars = System.Buffers.ArrayPool<char>.Shared.Rent(Math.Max(1, System.Text.Encoding.UTF8.GetMaxCharCount(data.Length)));
            int decoded = System.Text.Encoding.UTF8.GetChars(data, chars);
            return ParseCore(chars.AsSpan(0, decoded));
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(bytes);
            if (chars is not null) System.Buffers.ArrayPool<char>.Shared.Return(chars);
        }
    }

    public static EnbRetailIniDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ParseCore(text);
    }

    /// <summary>The document as 009C8380 makes it. Retail finds sections and keys by the CRC of their bytes (009D4840), so case counts; of two equal keys in a
    /// section the first stays. Of two equal sections retail finds the one its qsort leaves in front; in the files that are read here it is the first (tested). A line ends at LF, a
    /// CR is left out, blanks round it go (009DB030), a ';' cuts it. A line with '[' first and a ']' in it is a header, whatever stands behind; before the first one nothing is
    /// read. An entry has a key, a '=' and a value; a section without entries is none. EnbIniClass is the same reader over retail's own lists.</summary>
    public static EnbRetailIniDocument ParseRetail(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ParseCore(text, true);
    }

    /// <summary>The same over a text that nobody keeps.</summary>
    public static EnbRetailIniDocument ParseRetail(ReadOnlySpan<char> text) => ParseCore(text, true);

    // TrimAsciiWhitespaceInPlace 009DB030 of a text that has some blanks before it already. It moves the text down over the blanks and then looks, before each blank it takes
    // off the end, at the byte where the text began: when that has become 0 it stops, and the blanks before it stay.
    private static ReadOnlySpan<char> RetailTrim(ReadOnlySpan<char> text, int before = 0)
    {
        int from = 0;
        while (from < text.Length && text[from] < 0x21) from++;
        text = text[from..];
        from += before;
        if (text.Length == from) return text;
        int to = text.Length;
        while (to > 0 && text[to - 1] < 0x21)
        {
            to--;
            if (to == from) break;
        }
        return text[..to];
    }

    // A thread's emptied parse tables (a parse made while they are in use gets its own).
    private sealed class ParseScratch
    {
        public readonly List<string> Names = new();
        public readonly Dictionary<string, int> SectionIndex = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> ExactIndex = new(StringComparer.Ordinal);
        public readonly List<int> TextEnds = new();
        public readonly Dictionary<int, int> TextByHash = new();
        public readonly List<int> NextText = new();
        public readonly List<int> EntrySection = new();
        public readonly List<Entry> Entries = new();
        public readonly Dictionary<long, int> FirstByHash = new();
        public readonly List<int> NextByHash = new();
        public bool InUse;
        public void Clear()
        {
            Names.Clear(); SectionIndex.Clear(); ExactIndex.Clear(); TextEnds.Clear(); TextByHash.Clear(); NextText.Clear();
            EntrySection.Clear(); Entries.Clear(); FirstByHash.Clear(); NextByHash.Clear();
        }
    }
    [ThreadStatic] private static ParseScratch? t_parse;

    private static EnbRetailIniDocument ParseCore(ReadOnlySpan<char> text, bool exact = false)
    {
        var scratch = t_parse ??= new ParseScratch();
        if (scratch.InUse) scratch = new ParseScratch();
        scratch.InUse = true;
        scratch.Clear();

        // Entries are first gathered in file order with their section; a repeated key keeps its first position and
        // takes the last value, a repeated section header continues that section. Keys and values are copied into
        // one character buffer that becomes the document's text.
        var names = scratch.Names;
        var sectionIndex = exact ? scratch.ExactIndex : scratch.SectionIndex;
        var sectionLookup = sectionIndex.GetAlternateLookup<ReadOnlySpan<char>>();
        var buffer = System.Buffers.ArrayPool<char>.Shared.Rent(Math.Max(16, text.Length));
        int used = 0;
        // Distinct texts: their ends in the buffer, and (ordinal hash) -> first text with it, further ones chained.
        var textEnds = scratch.TextEnds;
        var textByHash = scratch.TextByHash;
        var nextText = scratch.NextText;
        var entrySection = scratch.EntrySection;
        var entries = scratch.Entries;
        // (section, folded key hash) -> first entry with it; further ones chained.
        var firstByHash = scratch.FirstByHash;
        var nextByHash = scratch.NextByHash;
        int current = -1;
        int first = 0;                                                       // of the section that is read, its first entry
        void Leave()                                                         // a section without entries is none
        {
            if (!exact || current < 0 || entries.Count != first) return;
            sectionIndex.Remove(names[current]);
            names.RemoveAt(current);
        }
        try
        {
            ReadOnlySpan<char> rest = text;
            while (!rest.IsEmpty)
            {
                // StringReader.ReadLine: a line ends at '\r', '\n' or "\r\n".
                int end = exact ? rest.IndexOf('\n') : rest.IndexOfAny('\r', '\n');
                ReadOnlySpan<char> raw = end < 0 ? rest : rest[..end];
                if (end < 0) rest = default;
                else rest = rest[(end + (rest[end] == '\r' && end + 1 < rest.Length && rest[end + 1] == '\n' ? 2 : 1))..];

                if (exact)
                {
                    raw = raw.TrimEnd('\r');
                    if (raw.Contains('\r')) raw = raw.ToString().Replace("\r", "");  // within a line: in no installed file
                }
                var line = exact ? RetailTrim(raw) : raw.Trim();
                if (exact && line.Length > 0 && line[0] == '[' && line.IndexOf(']') is > 0 and var close)
                {
                    Leave();
                    first = entries.Count;
                    var named = RetailTrim(line[1..close], 1);
                    if (sectionLookup.ContainsKey(named)) current = -1;       // a second one
                    else
                    {
                        current = names.Count;
                        string made = EnbAssetNames.Of(named);
                        names.Add(made);
                        sectionIndex.Add(made, current);
                    }
                    continue;
                }

                // Current retail IniDocument parsing strips the first ';' and the
                // remainder of the physical line before it looks for '='. This is
                // not just a whole-line comment rule: authored values such as
                // "SkyEmissive.Red Ambient; comment" become exactly
                // "SkyEmissive.Red Ambient". Keep '#' as the existing EnbNext
                // compatibility comment form, but reproduce retail ';' semantics.
                int semicolon = line.IndexOf(';');
                if (semicolon >= 0)
                    line = exact ? RetailTrim(line[..semicolon]) : line[..semicolon].TrimEnd();

                if (line.Length == 0 || !exact && line[0] == '#')
                    continue;

                if (!exact && TryParseSectionHeader(line, out ReadOnlySpan<char> sectionName))
                {
                    if (!sectionLookup.TryGetValue(sectionName, out current))
                    {
                        current = names.Count;
                        string name = EnbAssetNames.Of(sectionName);
                        names.Add(name);
                        sectionIndex.Add(name, current);
                    }
                    continue;
                }

                if (current < 0)
                    continue;

                ReadOnlySpan<char> key, value;
                int equals = line.IndexOf('=');
                if (equals < 0)
                {
                    if (exact) continue;
                    key = line;
                    value = default;
                }
                else
                {
                    key = exact ? RetailTrim(line[..equals]) : line[..equals].Trim();
                    value = exact ? RetailTrim(line[(equals + 1)..]) : line[(equals + 1)..].Trim();
                    if (key.Length == 0 || exact && value.Length == 0)
                        continue;
                }

                long hashKey = ((long)current << 32) | (uint)string.GetHashCode(key, Names(exact));
                int found = -1;
                if (firstByHash.TryGetValue(hashKey, out int candidate))
                    for (; candidate >= 0; candidate = nextByHash[candidate])
                        if (key.Equals(Span(buffer, textEnds, entries[candidate].Key), Names(exact)))
                        { found = candidate; break; }
                if (exact && found >= 0) continue;
                int valueId = value.IsEmpty ? -1 : Intern(ref buffer, ref used, textEnds, textByHash, nextText, value);
                if (found >= 0)
                {
                    entries[found] = entries[found] with { Value = valueId };
                    continue;
                }
                int keyId = Intern(ref buffer, ref used, textEnds, textByHash, nextText, key);
                int index = entries.Count;
                entries.Add(new Entry(keyId, valueId));
                entrySection.Add(current);
                nextByHash.Add(firstByHash.TryGetValue(hashKey, out int head) ? head : -1);
                firstByHash[hashKey] = index;
            }

            Leave();
            // Lay each section's entries out together, keeping their order.
            var sectionCount = new int[names.Count];
            foreach (int section in entrySection) sectionCount[section]++;
            var sectionStart = new int[names.Count];
            for (int section = 1; section < names.Count; section++)
                sectionStart[section] = sectionStart[section - 1] + sectionCount[section - 1];
            var laidOut = new Entry[entries.Count];
            var fill = (int[])sectionStart.Clone();
            for (int entry = 0; entry < entries.Count; entry++)
                laidOut[fill[entrySection[entry]]++] = entries[entry];

            return new EnbRetailIniDocument(new string(buffer, 0, used), textEnds.ToArray(), names.ToArray(), sectionStart, sectionCount, laidOut, exact);
        }
        finally
        {
            System.Buffers.ArrayPool<char>.Shared.Return(buffer);
            scratch.Clear();
            scratch.InUse = false;
        }

        static ReadOnlySpan<char> Span(char[] buffer, List<int> ends, int id)
        {
            int start = id == 0 ? 0 : ends[id - 1];
            return buffer.AsSpan(start, ends[id] - start);
        }
        // The id of this text, appending it when no equal text is in the buffer yet.
        static int Intern(ref char[] buffer, ref int used, List<int> ends, Dictionary<int, int> byHash, List<int> next, ReadOnlySpan<char> part)
        {
            int hash = string.GetHashCode(part);
            bool known = byHash.TryGetValue(hash, out int head);
            if (known)
                for (int id = head; id >= 0; id = next[id])
                    if (part.SequenceEqual(Span(buffer, ends, id))) return id;
            Append(ref buffer, ref used, part);
            int made = ends.Count;
            ends.Add(used);
            next.Add(known ? head : -1);
            byHash[hash] = made;
            return made;
        }
        static int Append(ref char[] buffer, ref int used, ReadOnlySpan<char> part)
        {
            if (used + part.Length > buffer.Length)
            {
                var larger = System.Buffers.ArrayPool<char>.Shared.Rent(Math.Max(buffer.Length * 2, used + part.Length));
                buffer.AsSpan(0, used).CopyTo(larger);
                System.Buffers.ArrayPool<char>.Shared.Return(buffer);
                buffer = larger;
            }
            part.CopyTo(buffer.AsSpan(used));
            int start = used;
            used += part.Length;
            return start;
        }
    }

    private int FindSection(ReadOnlySpan<char> name)
    {
        for (int section = _sectionBuckets[Hash(name) & (_sectionBuckets.Length - 1)]; section >= 0; section = _sectionNext[section])
            if (name.Equals(_sectionNames[section], Names(_exact))) return section;
        return -1;
    }

    private int FindKey(int section, ReadOnlySpan<char> key)
    {
        for (int entry = _keyBuckets[KeyHash(section, key) & (_keyBuckets.Length - 1)]; entry >= 0; entry = _keyNext[entry])
            if (entry >= _sectionStart[section] && entry < _sectionStart[section] + _sectionCount[section] &&
                key.Equals(KeySpan(entry), Names(_exact)))
                return entry;
        return -1;
    }

    private Section SectionAt(int section)
    {
        var made = Volatile.Read(ref _sections[section]);
        if (made is not null) return made;
        made = new Section(this, section);
        return Interlocked.CompareExchange(ref _sections[section], made, null) ?? made;
    }

    /// <summary>One section: a read-only view over the document's tables, in first-seen key order.</summary>
    private sealed class Section(EnbRetailIniDocument document, int index) : IReadOnlyDictionary<string, string>
    {
        private int Start => document._sectionStart[index];
        public int Count => document._sectionCount[index];
        public string this[string key] => TryGetValue(key, out string? value) ? value : throw new KeyNotFoundException(key);
        public IEnumerable<string> Keys
        {
            get { for (int entry = Start, end = Start + Count; entry < end; entry++) yield return document.KeyText(entry); }
        }
        public IEnumerable<string> Values
        {
            get { for (int entry = Start, end = Start + Count; entry < end; entry++) yield return document.ValueText(entry); }
        }
        public bool ContainsKey(string key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return document.FindKey(index, key) >= 0;
        }
        public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out string value)
        {
            ArgumentNullException.ThrowIfNull(key);
            int entry = document.FindKey(index, key);
            value = entry >= 0 ? document.ValueText(entry) : null;
            return entry >= 0;
        }
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            for (int entry = Start, end = Start + Count; entry < end; entry++)
                yield return new KeyValuePair<string, string>(document.KeyText(entry), document.ValueText(entry));
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static bool TryParseSectionHeader(ReadOnlySpan<char> line, out ReadOnlySpan<char> sectionName)
    {
        sectionName = default;
        if (line.Length < 2 || line[0] != '[')
            return false;

        int close = line.IndexOf(']');
        if (close <= 1)
            return false;

        var trailing = line[(close + 1)..].TrimStart();
        if (trailing.Length != 0 && trailing[0] != ';' && trailing[0] != '#')
            return false;

        sectionName = line[1..close].Trim();
        return sectionName.Length != 0;
    }

    /// <summary>The name, as the document has it, of the section with the prefix and this number ("BASE-12"), or null without one. Nothing is made for the question.</summary>
    public string? NumberedSection(ReadOnlySpan<char> prefix, int number)
    {
        Span<char> name = stackalloc char[prefix.Length + 11];
        prefix.CopyTo(name);
        number.TryFormat(name[prefix.Length..], out int digits, default, CultureInfo.InvariantCulture);
        int section = FindSection(name[..(prefix.Length + digits)]);
        return section < 0 ? null : _sectionNames[section];
    }

    public bool TryGetSection(string name, out IReadOnlyDictionary<string, string> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        int section = FindSection(name);
        if (section >= 0)
        {
            values = SectionAt(section);
            return true;
        }

        values = default!;
        return false;
    }

    public IEnumerable<KeyValuePair<string, IReadOnlyDictionary<string, string>>> EnumerateSections()
    {
        for (int section = 0; section < _sectionNames.Length; section++)
            yield return new KeyValuePair<string, IReadOnlyDictionary<string, string>>(_sectionNames[section], SectionAt(section));
    }

    /// <summary>The walk by index, 0..SectionCount-1 in file order, for a reader that must not go through an enumerator.</summary>
    public string SectionName(int section) => _sectionNames[section];

    /// <summary>The index-th entry of a section, in first-seen key order; false past the last one.</summary>
    public bool TryGetEntry(int section, int index, out string key, out string value)
    {
        if ((uint)index >= (uint)_sectionCount[section])
        {
            key = value = "";
            return false;
        }
        key = KeyText(_sectionStart[section] + index);
        value = ValueText(_sectionStart[section] + index);
        return true;
    }

    /// <summary>The same of the section of this name; false without one.</summary>
    public bool TryGetEntry(string section, int index, out string key, out string value)
    {
        int found = FindSection(section);
        if (found >= 0) return TryGetEntry(found, index, out key, out value);
        key = value = "";
        return false;
    }

    public static bool ReadBool(IReadOnlyDictionary<string, string> values, string key)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!values.TryGetValue(key, out string? raw))
            return false;
        if (raw.Length == 0)
            return true;

        return raw.Trim() switch
        {
            "1" => true,
            "0" => false,
            var value when value.Equals("T", StringComparison.OrdinalIgnoreCase) => true,
            var value when value.Equals("TRUE", StringComparison.OrdinalIgnoreCase) => true,
            var value when value.Equals("YES", StringComparison.OrdinalIgnoreCase) => true,
            var value when value.Equals("ON", StringComparison.OrdinalIgnoreCase) => true,
            _ => false,
        };
    }

    /// <summary>009CA1C0's present-value conversion in the default C locale:
    /// decimal prefixes, $ hexadecimal and trailing h hexadecimal, with DWORD wrap.</summary>
    public static int ReadCurrentRetailInteger(IReadOnlyDictionary<string, string> values, string key, int fallback)
    {
        if (!values.TryGetValue(key, out string? raw)) return fallback;
        int end = raw.IndexOf('\0');
        if (end < 0) end = raw.Length;
        bool dollar = end > 0 && raw[0] == '$';
        bool hex = dollar || end > 0 && raw[end - 1] is 'h' or 'H';
        int index = dollar ? 1 : 0;
        while (index < end && raw[index] is ' ' or '\t' or '\n' or '\r' or '\v' or '\f') index++;
        bool negative = index < end && raw[index] == '-';
        if (index < end && raw[index] is '+' or '-') index++;
        if (hex && index + 1 < end && raw[index] == '0' && raw[index + 1] is 'x' or 'X') index += 2;
        uint result = 0;
        bool any = false;
        for (; index < end; index++)
        {
            char c = raw[index];
            int digit = c is >= '0' and <= '9' ? c - '0' :
                c is >= 'a' and <= 'f' ? c - 'a' + 10 : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;
            if (digit < 0 || digit >= (hex ? 16 : 10)) break;
            result = unchecked(result * (hex ? 16u : 10u) + (uint)digit);
            any = true;
        }
        if (hex && !any) return fallback;
        return unchecked((int)(negative ? 0u - result : result));
    }

    public static bool TryReadFloat(IReadOnlyDictionary<string, string> values, string key, out float value)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        value = 0;
        return values.TryGetValue(key, out string? raw)
            && TryParseFloat(raw, out value);
    }

    public static bool TryParseFloat(string? raw, out float value)
    {
        value = 0;
        return raw is not null
            && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseSectionId(string sectionName, string prefix, out int id)
    {
        ArgumentNullException.ThrowIfNull(sectionName);
        ArgumentNullException.ThrowIfNull(prefix);

        id = 0;
        if (!sectionName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return int.TryParse(
            sectionName.AsSpan(prefix.Length),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out id);
    }
}
