using System.Globalization;

namespace EnbNext.RetailRender;

/// <summary>The INI document 0092F2A0 builds for one stage from its 0x2E / 0x2F argument bytes ("[Args]\n%s", 00BBAF4C,
/// parsed by 009C8380), and its readers on the section "Args" (00BBAF44). Retail makes a document on its heap for each stage of each
/// material and throws it away a few lines later; here the readers look into the bytes themselves, by the rules of
/// 009C8380, and nothing is made. A key is found by the CRC of its bytes (009D4840), so case counts: "fps" is not "FPS". Of two equal keys the
/// first one stays. An absent chunk is a document without lines, so every read returns
/// its default. The bytes stay the caller's.</summary>
public readonly ref struct EnbMapperArgs
{
    private readonly ReadOnlySpan<byte> _text;

    private EnbMapperArgs(ReadOnlySpan<byte> text) => _text = text;

    /// <summary>No argument chunk.</summary>
    public static EnbMapperArgs Empty => default;

    /// <summary>The chunk's bytes, as formatted after "[Args]\n" up to the first NUL (%s).</summary>
    public static EnbMapperArgs FromChunk(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return new(end < 0 ? bytes : bytes[..end]);
    }

    /// <summary>The arguments of a text (for tests and callers that hold the text).</summary>
    public static EnbMapperArgs FromText(string text) => FromChunk(System.Text.Encoding.Latin1.GetBytes(text));

    /// <summary>009CA770(ini, "Args", key, default): a missing value gives the default; otherwise sscanf "%f"
    /// (00B71A44) into the default's slot (no match leaves the default), then times 0.01f (00AE72F8) when the text holds
    /// '%'.</summary>
    public float GetFloat(ReadOnlySpan<byte> key, float fallback)
    {
        if (!Find(key, out var raw)) return fallback;
        float value = ScanFloat(raw, out float parsed) ? parsed : fallback;
        return raw.Contains((byte)'%') ? value * 0.01f : value;
    }

    /// <summary>ConfigGetInteger 009CA1C0(ini, "Args", key, default): a decimal prefix, a hexadecimal one after '$' or before a last 'h',
    /// with DWORD wrap.</summary>
    public int GetInt(ReadOnlySpan<byte> key, int fallback)
    {
        if (!Find(key, out var raw)) return fallback;
        bool dollar = raw[0] == '$';
        bool hex = dollar || raw[^1] is (byte)'h' or (byte)'H';
        int i = dollar ? 1 : 0;
        while (i < raw.Length && raw[i] is 0x20 or >= 9 and <= 13) i++;
        bool negative = i < raw.Length && raw[i] == '-';
        if (i < raw.Length && raw[i] is (byte)'+' or (byte)'-') i++;
        if (hex && i + 1 < raw.Length && raw[i] == '0' && raw[i + 1] is (byte)'x' or (byte)'X') i += 2;
        uint result = 0;
        bool any = false;
        for (; i < raw.Length; i++)
        {
            int c = raw[i], letter = c | 0x20;
            int digit = c is >= '0' and <= '9' ? c - '0' : letter is >= 'a' and <= 'f' ? letter - 'a' + 10 : -1;
            if (digit < 0 || digit >= (hex ? 16 : 10)) break;
            result = unchecked(result * (hex ? 16u : 10u) + (uint)digit);
            any = true;
        }
        if (hex && !any) return fallback;
        return unchecked((int)(negative ? 0u - result : result));
    }

    /// <summary>009CB860(ini, "Args", key, default): the value's first character upper-cased: '0', 'F', 'N' false, '1',
    /// 'T', 'Y' true, anything else (or no value) the default.</summary>
    public bool GetBool(ReadOnlySpan<byte> key, bool fallback)
    {
        if (!Find(key, out var raw)) return fallback;
        return (raw[0] is >= (byte)'a' and <= (byte)'z' ? raw[0] - 0x20 : raw[0]) switch
        {
            '0' or 'F' or 'N' => false,
            '1' or 'T' or 'Y' => true,
            _ => fallback,
        };
    }

    /// <summary>IniGetString(key, default, 2 bytes) and its first character.</summary>
    public byte GetFirst(ReadOnlySpan<byte> key, byte fallback) => Find(key, out var raw) ? raw[0] : fallback;

    // The value of the first line of the section with this key and a value (009C8380): a line ends at LF, it is trimmed, a ';' cuts it, it holds a
    // '=' that is not its first byte; one without a key or a value is no entry. A line that begins with '[' and has a ']' begins a section; a
    // section without entries is dropped, so another "Args" can stand in its place. (Retail also leaves out a CR within a line.)
    private bool Find(ReadOnlySpan<byte> key, out ReadOnlySpan<byte> value)
    {
        value = default;
        bool inside = true, entries = false;
        var rest = _text;
        while (!rest.IsEmpty)
        {
            int end = rest.IndexOf((byte)'\n');
            var line = Trim((end < 0 ? rest : rest[..end]).TrimEnd((byte)'\r'));
            rest = end < 0 ? default : rest[(end + 1)..];
            if (line.Length > 0 && line[0] == '[' && line.IndexOf((byte)']') is > 0 and var close)
            {
                if (entries) return false;
                inside = Trim(line[1..close]).SequenceEqual("Args"u8);
                continue;
            }
            if (!inside || line.IsEmpty) continue;
            int cut = line.IndexOf((byte)';');
            if (cut >= 0) line = Trim(line[..cut]);
            int equals = line.IndexOf((byte)'=');
            if (equals < 0) continue;
            var its = Trim(line[..equals]);
            var text = Trim(line[(equals + 1)..]);
            if (its.IsEmpty || text.IsEmpty) continue;
            entries = true;
            if (!its.SequenceEqual(key)) continue;
            value = text;
            return true;
        }
        return false;
    }

    // TrimAsciiWhitespaceInPlace 009DB030. It moves the text down over the blanks before it and then looks, before each blank it takes off the end, at the
    // byte where the text began: when that has become 0 it stops, and the blanks before it stay.
    private static ReadOnlySpan<byte> Trim(ReadOnlySpan<byte> text)
    {
        int from = 0;
        while (from < text.Length && text[from] < 0x21) from++;
        text = text[from..];
        if (text.Length == from) return text;
        int to = text.Length;
        while (to > 0 && text[to - 1] < 0x21)
        {
            to--;
            if (to == from) break;
        }
        return text[..to];
    }

    // sscanf "%f": leading white space, then the longest decimal float prefix (sign, digits, '.', exponent); the double
    // the CRT converts is stored as float.
    private static bool ScanFloat(ReadOnlySpan<byte> text, out float value)
    {
        value = 0;
        int i = 0;
        while (i < text.Length && text[i] is 0x20 or >= 9 and <= 13) i++;
        int start = i;
        if (i < text.Length && text[i] is (byte)'+' or (byte)'-') i++;
        int digits = 0;
        while (i < text.Length && char.IsAsciiDigit((char)text[i])) { i++; digits++; }
        if (i < text.Length && text[i] == '.')
        {
            i++;
            while (i < text.Length && char.IsAsciiDigit((char)text[i])) { i++; digits++; }
        }
        if (digits == 0) return false;
        int mantissaEnd = i;
        if (i < text.Length && text[i] is (byte)'e' or (byte)'E')
        {
            int j = i + 1;
            if (j < text.Length && text[j] is (byte)'+' or (byte)'-') j++;
            int exponentDigits = 0;
            while (j < text.Length && char.IsAsciiDigit((char)text[j])) { j++; exponentDigits++; }
            if (exponentDigits > 0) mantissaEnd = j;
        }
        value = (float)double.Parse(text[start..mantissaEnd], NumberStyles.Float, CultureInfo.InvariantCulture);
        return true;
    }
}
