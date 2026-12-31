using System.Collections.Immutable;
using System.Globalization;

namespace EnbNext.Presentation;

/// <summary>Current client 00522860 attribute rows and 007EB4D0 item-type names.</summary>
public static class EnbItemInformation
{
    public static readonly ImmutableArray<string> Filters = ["All", "Beams", "Missile Launchers", "Projectile Launchers", "Ammo", "Shields", "Reactors", "Engines", "Devices", "Components", "Resources", "Trade Goods"];
    public static string TypeName(uint type) => type switch
    { 100 => "Beam Weapon", 101 => "Projectile Weapon", 102 => "Missile Launcher", 103 => "Ammunition", 110 => "Device", 111 => "Drone",
      120 => "Reactor", 121 => "Engine", 122 => "Shield", 130 => "Consumable", 140 => "Software", 141 => "Electronic Item", 142 => "Computer",
      150 => "Power Converter", 151 => "Power Coupling", 152 => "Power Core", 153 => "Power Generator", 160 => "Casing", 161 => "Engine Frame",
      162 => "Drone Frame", 163 => "Mount", 170 => "Firing Mechanism", 171 => "Ammunition Feeder", 172 => "Beam Optic", 173 => "Weapon Barrel",
      180 => "Ammunition Slug", 181 => "Warhead", 182 => "Propellant", 183 => "Shell Casing", 200 => "Optic Gem", 201 => "Metal",
      202 => "Conductor", 203 => "Alloy", 204 => "Radioactive", 205 => "Catalyst", 206 => "Hydrocarbon", 207 => "Silicate", 208 => "Magnetic",
      209 => "Gemstone", 210 => "Gas", 211 => "Core Metal", _ => "Item" };
    /// <summary>The kind filter on an item definition's own values.</summary>
    public static bool Matches(uint itemType, uint flags, uint category, uint subcategory, int filter) => filter switch
    { 0 => true, 1 => itemType == 14, 2 => itemType == 15, 3 => itemType == 16, 4 => itemType == 10,
      5 => itemType == 2, 6 => itemType == 7, 7 => itemType == 6, 8 => itemType == 11,
      9 => itemType == 13 && !Matches(itemType,flags,category,subcategory,10) && !Matches(itemType,flags,category,subcategory,11),
      10 => itemType == 13 && flags == 0x80 && (category == 80 || category == uint.MaxValue && subcategory == uint.MaxValue),
      11 => itemType == 13 && flags == 0x88, _ => false };

    // Next Modern UI comparison: lower is the better value for these attributes.
    private static readonly string[] LowerIsBetter = ["Reload Time", "Energy Use", "Energy Drain", "Shield Use", "Shield Drain", "Signature", "Warp Drain"];

    /// <summary>The same of what is said of both already: their rows and their effects.</summary>
    public static ImmutableArray<(string Name, string Change, bool Better)> Compare(IReadOnlyList<(string Name, string Value)> mineRows, IReadOnlyList<(string Name, string Value)> theirs, IReadOnlyList<EnbItemSpecial> mineEffects, IReadOnlyList<EnbItemSpecial> theirEffects)
    {
        var result = ImmutableArray.CreateBuilder<(string, string, bool)>();
        foreach (var (name, value) in mineRows)
        {
            var match = theirs.FirstOrDefault(t => t.Name == name);
            if (match.Name is null || Numeric(value) is not { } mine || Numeric(match.Value) is not { } other) continue;
            double change = mine.Value - other.Value;
            if (Math.Abs(change) < 1e-6) continue;
            bool k = mine.Thousands || other.Thousands;
            string text = (change > 0 ? "+" : "-") + (k ? (Math.Abs(change) / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "K"
                : Math.Abs(change).ToString("0.#", CultureInfo.InvariantCulture)) + (value.TrimEnd().EndsWith('%') ? "%" : "");
            result.Add((name, text, (change > 0) != LowerIsBetter.Contains(name)));
        }
        // Effects by name (Enhance Beam (Equip)): the first number of each one's explanation, so 30.0% against 19.5% reads
        // +10.5%. An effect only this item has is a gain; one only the equipped item has is a loss.
        static string Effect(EnbItemSpecial e) => e.Text.StartsWith("Effect: ", StringComparison.Ordinal) ? e.Text[8..] : e.Text;
        static string Amount(double value, bool percent) => value.ToString("0.#", CultureInfo.InvariantCulture) + (percent ? "%" : "");
        static (double Value, bool Percent)? EffectValue(EnbItemSpecial e)
        {
            if (Numeric(e.Tooltip) is not { } n) return null;
            int at = e.Tooltip.IndexOfAny("0123456789".ToCharArray());
            while (at >= 0 && at < e.Tooltip.Length && (char.IsAsciiDigit(e.Tooltip[at]) || e.Tooltip[at] is '.' or ',')) at++;
            return (n.Value, at >= 0 && at < e.Tooltip.Length && e.Tooltip[at] == '%');
        }
        var equippedEffects = theirEffects.GroupBy(Effect).ToDictionary(g => g.Key, g => g.First());
        var seen = new List<string>();
        foreach (var effect in mineEffects)
        {
            string name = Effect(effect);
            if (seen.Contains(name)) continue;
            seen.Add(name);
            var mine = EffectValue(effect);
            if (!equippedEffects.TryGetValue(name, out var worn))
            { if (mine is { } gain) result.Add((name, "+" + Amount(gain.Value, gain.Percent), true)); continue; }
            if (mine is not { } a || EffectValue(worn) is not { } b || Math.Abs(a.Value - b.Value) < 1e-6) continue;
            double change = a.Value - b.Value;
            result.Add((name, (change > 0 ? "+" : "-") + Amount(Math.Abs(change), a.Percent || b.Percent), change > 0));
        }
        foreach (var (name, effect) in equippedEffects)
            if (!seen.Contains(name) && EffectValue(effect) is { } loss)
                result.Add((name, "-" + Amount(loss.Value, loss.Percent), false));
        return result.ToImmutable();
    }

    /// <summary>The leading number of an attribute's text, with a K suffix read as thousands.</summary>
    private static (double Value, bool Thousands)? Numeric(string text)
    {
        int start = 0; while (start < text.Length && !(char.IsAsciiDigit(text[start]) || text[start] is '-' or '.')) start++;
        int end = start; while (end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] is '-' or '.' or ',')) end++;
        if (end == start || !double.TryParse(text.AsSpan(start, end - start).ToString().Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return null;
        bool k = end < text.Length && text[end] is 'K' or 'k';
        return (k ? n * 1000 : n, k);
    }
}
