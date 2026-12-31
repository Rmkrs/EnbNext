using EnbNext.Assets;

namespace EnbNext.Engine;

/// <summary>_vsnprintf 00A28477 (the CRT's _output 00A2EA38 into a string stream of the given size) for the conversions
/// the debug overlay formats use: %d, %s and %f with the '-' and '0' flags, a width and a precision, and %%. The caller
/// hands each argument in the format's order (Int / Str / Float), as the cdecl call pushes them; End writes the rest of
/// the format and the terminator when it fits. Bytes past the size are dropped and End returns -1, as _vsnprintf does
/// (a result of exactly the size has no terminator).</summary>
public ref struct EnbCrtSnprintf
{
    private readonly Span<byte> buffer;
    private readonly ReadOnlySpan<byte> format;
    private int f, count, width, precision;
    private bool left, zero;
    private byte conversion;

    public EnbCrtSnprintf(Span<byte> buffer, ReadOnlySpan<byte> format)
    {
        this.buffer = buffer;
        this.format = format;
    }

    private void Put(byte b)
    {
        if (count < buffer.Length) buffer[count] = b;
        count++;
    }

    private void Pad(byte b, int n)
    {
        for (; n > 0; n--) Put(b);
    }

    private byte At(int i) => i < format.Length ? format[i] : (byte)0;

    /// <summary>The literal text up to the next conversion, whose flags, width, precision and letter it reads.</summary>
    private bool Next()
    {
        while (At(f) != 0)
        {
            byte c = format[f++];
            if (c != '%')
            {
                Put(c);
                continue;
            }
            if (At(f) == '%')
            {
                f++;
                Put((byte)'%');
                continue;
            }
            left = zero = false;
            width = 0;
            precision = -1;
            for (; ; f++)
            {
                byte g = At(f);
                if (g == '-') left = true;
                else if (g == '0') zero = true;
                else break;
            }
            while (At(f) >= '0' && At(f) <= '9') width = width * 10 + (format[f++] - '0');
            if (At(f) == '.')
            {
                f++;
                precision = 0;
                while (At(f) >= '0' && At(f) <= '9') precision = precision * 10 + (format[f++] - '0');
            }
            conversion = At(f);
            if (conversion != 0) f++;
            return true;
        }
        return false;
    }

    /// <summary>The padded field: prefix and body, spaces (or zeros with '0' and no '-') to the width.</summary>
    private void Field(scoped ReadOnlySpan<byte> prefix, scoped ReadOnlySpan<byte> body)
    {
        int padding = width - prefix.Length - body.Length;
        if (!left && !zero) Pad((byte)' ', padding);
        for (int i = 0; i < prefix.Length; i++) Put(prefix[i]);
        if (!left && zero) Pad((byte)'0', padding);
        for (int i = 0; i < body.Length; i++) Put(body[i]);
        if (left) Pad((byte)' ', padding);
    }

    /// <summary>A %d argument: the digits of the magnitude (at least the precision, default 1), '-' before a negative.</summary>
    public void Int(int value)
    {
        Next();
        Span<byte> digits = stackalloc byte[16];
        uint magnitude = value < 0 ? (uint)-(long)value : (uint)value;
        int n = 0;
        while (magnitude != 0)
        {
            digits[15 - n++] = (byte)('0' + magnitude % 10);
            magnitude /= 10;
        }
        int minimum = precision < 0 ? 1 : precision;
        while (n < minimum && n < 16) digits[15 - n++] = (byte)'0';
        if (precision >= 0) zero = false;
        Field(value < 0 ? "-"u8 : default, digits[(16 - n)..]);
    }

    /// <summary>A %s argument: the bytes up to the first 0 (at most the precision); a null pointer prints "(null)".</summary>
    public void Str(ReadOnlySpan<byte> text, bool isNull = false)
    {
        Next();
        if (isNull) text = "(null)"u8;
        int n = 0;
        while (n < text.Length && text[n] != 0 && (precision < 0 || n < precision)) n++;
        Field(default, text[..n]);
    }

    /// <summary>A %f argument (a float pushed as a double): the _cftof digits (precision default 6), the sign taken
    /// as the field's prefix.</summary>
    public void Float(float value)
    {
        Next();
        Span<char> chars = stackalloc char[400];
        EnbRetailCrtFormat.TryFormatFixed(value, precision < 0 ? 6 : precision, chars, out int written);
        Span<byte> bytes = stackalloc byte[400];
        for (int i = 0; i < written; i++) bytes[i] = (byte)chars[i];
        bool negative = written > 0 && bytes[0] == '-';
        Field(negative ? "-"u8 : default, bytes[(negative ? 1 : 0)..written]);
    }

    /// <summary>The rest of the format, then the terminator when it fits: the count, or -1 past the size.</summary>
    public int End()
    {
        while (Next())
        {
        }
        if (count < buffer.Length) buffer[count] = 0;
        return count > buffer.Length ? -1 : count;
    }
}
