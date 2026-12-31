using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed class EnbHudTextCacheTests
{
    private static string Expected(long? expiration, uint clientTime)
    {
        if (expiration is not long expiry) return "";
        int remaining = unchecked((int)expiry - (int)clientTime);
        if (remaining <= 0) return "";
        int seconds = remaining / 1000, minutes = seconds / 60;
        return minutes == 0 ? FormattableString.Invariant($"{seconds} secs") : FormattableString.Invariant($"{minutes / 60}:{minutes % 60:00}");
    }

    [Fact]
    public void MissionTimerShowsTheSameTextThroughItsDisplayNumber()
    {
        long? mission = 10_000_000;
        static string Text(long? expiry, uint time) => EnbPlayerMissions.TimerText(EnbPlayerMissions.TimerDisplay(expiry, time));
        foreach (uint time in new uint[] { 0, 6_400_000, 9_000_000, 9_939_999, 9_940_000, 9_940_001, 9_999_000, 9_999_001, 9_999_999, 10_000_000, 10_000_001, uint.MaxValue })
            Assert.Equal(Expected(mission, time), Text(mission, time));
        Assert.Equal(Expected(5_000, uint.MaxValue - 1000), Text(5_000, uint.MaxValue - 1000));
        Assert.Equal("", Text(null, 5));
        // Equal display numbers mean equal text: a minute shows one text for all its seconds.
        Assert.Equal(EnbPlayerMissions.TimerDisplay(mission, 6_430_000), EnbPlayerMissions.TimerDisplay(mission, 6_430_500));
    }
}
