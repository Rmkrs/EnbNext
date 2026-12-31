namespace EnbNext.Engine;

/// <summary>Names of the client's fonts for the player.</summary>
internal static class EnbFontNames
{
    // The retail font files by name and size: font_small11 reads "Small 11".
    internal static string ModernFontName(string? resource)
    {
        string name = Path.GetFileNameWithoutExtension(resource ?? "").Replace("font_", "", StringComparison.Ordinal);
        int digits = name.Length;
        while (digits > 0 && char.IsAsciiDigit(name[digits - 1])) digits--;
        string face = name[..digits] switch { "med" => "Medium", var other => other.Length > 0 ? char.ToUpperInvariant(other[0]) + other[1..] : other };
        return digits < name.Length && digits > 0 ? face + " " + name[digits..] : face.Length > 0 ? face : name;
    }
}
