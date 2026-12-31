using System.Collections.Immutable;
using System.Globalization;

namespace EnbNext.Engine;

/// <summary>Times in the texts of effects, and how much of them is left.</summary>
internal static class EnbBuffTexts
{
    // The first "for <number> second|minute|hour" in the text, case-insensitively, as seconds; read in place.
    internal static double? Seconds(string text)
    {
        var span = text.AsSpan();
        for (int start = span.IndexOf("for", StringComparison.OrdinalIgnoreCase); start >= 0;)
        {
            if (DurationAt(span[(start + 3)..]) is { } seconds) return seconds;
            int next = span[(start + 1)..].IndexOf("for", StringComparison.OrdinalIgnoreCase);
            start = next < 0 ? -1 : start + 1 + next;
        }
        return null;
    }
    private static double? DurationAt(ReadOnlySpan<char> rest)
    {
        int i = Spaces(rest, 0);
        if (i == 0) return null;
        int number = i;
        while (i < rest.Length && char.IsAsciiDigit(rest[i])) i++;
        if (i == number) return null;
        if (i + 1 < rest.Length && rest[i] == '.' && char.IsAsciiDigit(rest[i + 1]))
        {
            i += 2;
            while (i < rest.Length && char.IsAsciiDigit(rest[i])) i++;
        }
        var digits = rest[number..i];
        int unit = Spaces(rest, i);
        if (unit == i) return null;
        var word = rest[unit..];
        double scale = word.StartsWith("second", StringComparison.OrdinalIgnoreCase) ? 1
            : word.StartsWith("minute", StringComparison.OrdinalIgnoreCase) ? 60
            : word.StartsWith("hour", StringComparison.OrdinalIgnoreCase) ? 3600 : 0;
        if (scale == 0 || !double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) return null;
        return value * scale;
    }
    private static int Spaces(ReadOnlySpan<char> text, int i)
    {
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        return i;
    }

    internal static string TimeLeft(long milliseconds)
    {
        long seconds = Math.Max(0, (milliseconds + 999) / 1000);
        if (seconds >= 3600) return $"{seconds / 3600}h {seconds % 3600 / 60}m left";
        if (seconds >= 60) return $"{seconds / 60}m {seconds % 60}s left";
        return $"{seconds}s left";
    }

    /// <summary>Time left as shown under a buff: whole hours, minutes or seconds.</summary>
    internal static (int Value, char Unit) Remaining(long milliseconds)
    {
        long seconds = Math.Max(0, (milliseconds + 999) / 1000);
        return seconds >= 3600 ? ((int)(seconds / 3600), 'h') : seconds >= 60 ? ((int)(seconds / 60), 'm') : ((int)seconds, 's');
    }
}
