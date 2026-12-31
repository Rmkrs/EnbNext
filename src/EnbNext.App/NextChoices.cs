using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Not in the original client: where the options of Next's pages are kept: startup.json for all characters, the file of the character for the route planner and the autopilot, and the multibox options, which their own keeper has. THE ONE WAY to
/// each of them: whoever shows them asks <see cref="EnbNextOptions"/>, which asks here.</summary> <param name="read">startup.json as it is now.</param> <param name="change">A change of it.</param> <param name="character">The file of the character who
/// plays.</param> <param name="multibox">The multibox options of the character who plays.</param> <param name="takeCharacter">The route planner or the autopilot is another: what lives by them takes them anew.</param>
internal sealed class NextChoices(Func<EnbStartupPreferences> read, Action<Func<EnbStartupPreferences, EnbStartupPreferences>> change, NextCharacterFile character, NextMultiboxFile multibox, Action takeCharacter)
    : IEnbNextChoicesKeeper
{
    private static readonly EnbQualityOfLifeOptions s_quality = new();
    private static readonly EnbDiscordPresenceOptions s_discord = new();
    private EnbNextChoices? _kept;

    // Asked in each frame: another object only when something is another.
    public EnbNextChoices Kept
    {
        get
        {
            var preferences = read();
            var (quality, discord, box, own) = (preferences.QualityOfLife ?? s_quality, preferences.DiscordPresence ?? s_discord, multibox.Now, character.Now);
            if (_kept is { } kept && ReferenceEquals(kept.Quality, quality) && ReferenceEquals(kept.Discord, discord) && ReferenceEquals(kept.Multibox, box) && (kept.RoutePlanner, kept.AutoPilot) == (own.RoutePlanner, own.AutoPilot)) return kept;
            return _kept = new(quality, discord, box, own.RoutePlanner, own.AutoPilot);
        }
    }

    public void Keep(EnbNextChoices now)
    {
        var before = Kept;
        if (now.Quality != before.Quality) change(p => p with { QualityOfLife = now.Quality });
        if (now.Discord != before.Discord) change(p => p with { DiscordPresence = now.Discord });
        multibox.Keep(now.Multibox);
        if ((now.RoutePlanner, now.AutoPilot) == (before.RoutePlanner, before.AutoPilot)) return;
        character.Keep(now.RoutePlanner, now.AutoPilot);
        takeCharacter();
    }

    /// <summary>Once a frame: another client may have changed what is the same for all characters.</summary>
    public void Step()
    {
        if (character.Step()) takeCharacter();
        multibox.Step();
    }
}
