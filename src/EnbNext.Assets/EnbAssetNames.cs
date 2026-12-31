namespace EnbNext.Assets;

/// <summary>
/// One kept string per distinct asset name. Decoders read the same mesh, pivot, box, material and
/// texture names for every model and every reload; each distinct name is made once and kept, so a
/// decode makes no name strings for names it has seen before. Content is exact (ordinal): only the
/// identity of equal names is shared.
/// </summary>
public static class EnbAssetNames
{
    // One table (entries in a single array, no per-name nodes) behind a lock: decode threads only
    // look names up, and a lookup is short.
    private static readonly Lock s_gate = new();
    private static readonly Dictionary<string, string> s_names = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> s_lookup =
        s_names.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>The kept string equal to <paramref name="name"/>.</summary>
    public static string Of(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty) return string.Empty;
        lock (s_gate)
        {
            if (s_lookup.TryGetValue(name, out string? kept)) return kept;
            string made = new(name);
            s_names.Add(made, made);
            return made;
        }
    }
}
