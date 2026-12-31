using System.Text.RegularExpressions;

namespace EnbNext.Engine;

/// <summary>The sectors that a text names.</summary>
internal static class EnbPlaceNames
{
    /// <summary>A name as the game shows it (GalaxyMap.dat spells some apostrophes as UTF-8 read as Latin-1).</summary>
    internal static string PlaceName(string name) => name.Replace("\u00e2\u0080\u0099", "'").Replace("\u2019", "'");

    /// <summary>The sectors a text names: whole words, any case (a name under four letters only as written); a
    /// leading "The" may be left out ("Valkyrie Twins" is "The Valkyrie Twins"); where names overlap the longest
    /// ("High Earth", not "Earth"); each once, in the order the text first names them. A name that is part of a
    /// station's name ("Mercury Station in Glory's Orbit") counts only when the text names no other sector.</summary>
    internal static IReadOnlyList<(uint Sector, string Name)> FindNamedSectors(string text, IEnumerable<(uint Sector, string Name)> sectors)
    {
        string plain = PlaceName(text);
        var found = new List<(int At, int Length, uint Sector, string Name, bool Station)>();
        foreach (var (id, raw) in sectors)
        {
            string name = PlaceName(raw).Trim();
            if (name.Length == 0) continue;
            // A short name ("Io") only as the game writes it, so a common word is not taken for it.
            var options = RegexOptions.CultureInvariant | (name.Length < 4 ? RegexOptions.None : RegexOptions.IgnoreCase);
            string pattern = name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) && name.Length > 8
                ? @"(?:the\s+)?" + Words(name[4..].TrimStart()) : Words(name);
            if (pattern.StartsWith("(?:the", StringComparison.Ordinal)) options |= RegexOptions.IgnoreCase;
            foreach (Match m in Regex.Matches(plain, @"(?<![\p{L}\p{Nd}])" + pattern + @"(?![\p{L}\p{Nd}])", options, TimeSpan.FromSeconds(1)))
                found.Add((m.Index, m.Length, id, name, StationWord.IsMatch(plain, m.Index + m.Length)));
        }
        var kept = found.OrderBy(f => f.At).Where(f => !found.Any(o => o.Length > f.Length && o.At <= f.At && o.At + o.Length >= f.At + f.Length)).ToList();
        bool other = kept.Exists(f => !f.Station);
        var result = new List<(uint Sector, string Name)>();
        foreach (var f in kept)
        {
            if (other && f.Station && !kept.Exists(o => o.Sector == f.Sector && !o.Station)) continue;
            if (!result.Exists(r => r.Sector == f.Sector)) result.Add((f.Sector, f.Name));
        }
        return result;
    }

    /// <summary>A name's words, any spacing between them.</summary>
    private static string Words(string name) => string.Join(@"\s+", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));

    /// <summary>Right after a name, a word that makes it a station's or base's name.</summary>
    private static readonly Regex StationWord = new(@"\G\s+(?:station|starbase|outpost|platform|spaceport)(?![\p{L}\p{Nd}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
