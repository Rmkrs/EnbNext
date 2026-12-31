using System.Globalization;

namespace EnbNext.Engine;

/// <summary>The band at the edge of the screen where the signs of far objects stand, and their distance as text.</summary>
internal static class EnbGutterMeasures
{
    internal const double GutterIconDesignSize = 12;
    internal const double ReticleDesignLimitX = 308;
    /// <summary>Design units from a screen edge that clamped gutter icons can cover; Next panels start beyond it.</summary>
    internal const double EdgeClearance = 320 - ReticleDesignLimitX + GutterIconDesignSize / 2 + 4;
    /// <summary>Design units of the gutter band itself (the reticle clamp's distance from a screen edge).</summary>
    internal const double Band = 320 - ReticleDesignLimitX;

    /// <summary>The distance as <see cref="FormatDistance"/> writes it, into <paramref name="text"/>; 0 when it shows none
    /// (or does not fit).</summary>
    internal static int WriteDistance(float distance, Span<char> text)
    {
        if (!float.IsFinite(distance) || distance < 1f) return 0;
        if (!(distance / 1_000f).TryFormat(text, out int length, "0.00", CultureInfo.InvariantCulture) || length >= text.Length) return 0;
        text[length++] = 'k';
        return length;
    }
}
