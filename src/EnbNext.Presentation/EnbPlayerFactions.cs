namespace EnbNext.Presentation;

/// <summary>Reads the player's Reputation.Faction entries in place: the faction panel (0058DC20) lists the first entry
/// of each order 0..21 that has a name; a gauge reads the entry's reaction (0058E740).</summary>
public static class EnbPlayerFactions
{
    /// <summary>0058E740 raw x87 branches, then 00669990 clamps each gauge independently.</summary>
    public static (float Love, float Hate) Gauges(float reaction)
    {
        float normalized = Math.Clamp(reaction * .0001f, -1f, 1f);
        return MathF.Abs(normalized) < .1f
            ? (Math.Clamp(.05f + normalized, 0, 1), Math.Clamp(.05f - normalized, 0, 1))
            : (Math.Max(normalized, 0), Math.Max(-normalized, 0));
    }
}
