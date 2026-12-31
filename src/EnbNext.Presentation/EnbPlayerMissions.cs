using System.Globalization;

namespace EnbNext.Presentation;

/// <summary>Reads the player's Missions entries in place, as the journal reads them (005C5500 summary, 005C5DB0
/// detail): name, id, status, current step, details and the timer.</summary>
public static class EnbPlayerMissions
{
    /// <summary>What the timer shows, as a number: -1 for nothing, 0..59 for that many seconds, 60+m for m minutes.
    /// Equal numbers show equal text, so a reader formats only when the number changes.</summary>
    public static int TimerDisplay(long? expirationTime, uint clientTime)
    {
        if (expirationTime is not long expiry) return -1;
        // 005C5C5E uses a signed 32-bit subtraction; positive sub-minute values
        // are seconds, otherwise hours:minutes (seconds are intentionally omitted).
        int remaining = unchecked((int)expiry - (int)clientTime);
        if (remaining <= 0) return -1;
        int seconds = remaining / 1000, minutes = seconds / 60;
        return minutes == 0 ? seconds : 60 + minutes;
    }
    public static string TimerText(int display)
    {
        if (display < 0) return "";
        if (display < 60) return string.Create(CultureInfo.InvariantCulture, $"{display} secs");
        int minutes = display - 60;
        return string.Create(CultureInfo.InvariantCulture, $"{minutes / 60}:{minutes % 60:00}");
    }
}
