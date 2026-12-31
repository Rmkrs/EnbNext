namespace EnbNext.Engine;

/// <summary>CommandLineIterator (a 0xC stack object): +0 the argument index, +4 the last pattern, +8 the mode (bit 0
/// case-sensitive, bit 1 whole argument), over g_commandLineArguments / g_commandLineArgumentCount (the argument blocks,
/// each 0-terminated; filled by the start-up path, which the port does not hold yet, so empty: 0 arguments). Type:
/// +0xC.</summary>
public struct EnbCommandLineIterator
{
    /// <summary>g_commandLineArguments.</summary>
    public static byte[]?[] Arguments = [];
    /// <summary>g_commandLineArgumentCount.</summary>
    public static int ArgumentCount;

    /// <summary>+0</summary>
    public int Index0;
    /// <summary>+4</summary>
    public byte[]? Pattern4;
    /// <summary>+8</summary>
    public uint Mode8;

    /// <summary>Reset 009CF830(caseSensitive, whole): +0 = -1, +4 = 0, +8 = (whole &amp; 1) &lt;&lt; 1 | caseSensitive &amp; 1.</summary>
    public void Reset(byte caseSensitive, byte whole)
    {
        Index0 = -1;
        Pattern4 = null;
        Mode8 = (uint)((whole & 1) << 1 | caseSensitive & 1);
    }

    /// <summary>NextArgMatch 009CF860(pattern): a null pattern takes +4, else +4 = it; +0 + 1; at or past the count -&gt; 0.
    /// From there each argument until one matches (the index left on it) or the count is reached (0): mode 0 the
    /// pattern's length compared without case (00A3EE70), 2 the whole argument without case (CompareStringsCaseInsensitive
    /// of the argument and the pattern), 1 strncmp of the pattern's length, 3 the bytes up to the 0 (strcmp). The match
    /// returns the argument.</summary>
    public byte[]? NextArgMatch(byte[]? pattern)
    {
        if (pattern is null) pattern = Pattern4;
        else Pattern4 = pattern;
        int i = Index0 + 1;
        Index0 = i;
        if (ArgumentCount <= i) return null;
        bool caseSensitive = (Mode8 & 1) != 0, whole = (Mode8 >> 1 & 1) != 0;
        int n = EnbNlpCrt.StrLen(pattern);
        while (true)
        {
            byte[] argument = Arguments[i]!;
            int d = whole
                ? (caseSensitive ? Compare(pattern!, argument, int.MaxValue, false) : EnbNlpCrt.Stricmp(argument, pattern))
                : Compare(pattern!, argument, n, !caseSensitive);
            if (d == 0) return Arguments[Index0];
            i = Index0 + 1;
            Index0 = i;
            if (ArgumentCount <= i) return null;
        }
    }

    /// <summary>009CFC90(pattern), with 009CFCE0: from the first argument on, the one that begins with the pattern (<see cref="NextArgMatch"/>): what stands behind the pattern in it, from its first visible character on (isgraph
    /// 00A26404); nothing there: the next argument, the same way. Empty: none. The text ends with the 0 of its argument, which is behind the span.</summary>
    public ReadOnlySpan<byte> FindValue(byte[] pattern)
    {
        if (EnbNlpCrt.StrLen(pattern) == 0) return default;
        Index0 = -1;
        if (NextArgMatch(pattern) is not { } argument) return default;
        int length = EnbNlpCrt.StrLen(pattern);
        if (EnbNlpCrt.StrLen(argument) < length) return default;
        var value = Visible(argument, length);
        if (!value.IsEmpty || Index0 + 1 >= ArgumentCount || Arguments[Index0 + 1] is not { } next) return value;
        return Visible(next, 0);
    }

    private static ReadOnlySpan<byte> Visible(byte[] argument, int from)
    {
        int end = EnbNlpCrt.StrLen(argument);
        while (from < end && argument[from] is <= 0x20 or >= 0x7F) from++;
        return argument.AsSpan(from, end - from);
    }

    // strncmp / _strnicmp (C locale) over n bytes: the first difference (folded 'A'..'Z' without case), a 0 ends equal.
    private static int Compare(byte[] a, byte[] b, int n, bool fold)
    {
        for (int k = 0; k < n; k++)
        {
            int x = a[k], y = b[k];
            if (fold)
            {
                if (x is >= 'A' and <= 'Z') x += 0x20;
                if (y is >= 'A' and <= 'Z') y += 0x20;
            }
            if (x != y) return x - y;
            if (x == 0) return 0;
        }
        return 0;
    }
}
