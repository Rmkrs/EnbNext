namespace EnbNext.Client;

// Zero disables only the additional background cap, never the foreground cap.
public static class EnbFrameRatePolicy
{
    /// <summary>More turns a second there are never, whatever the player chooses: the client counts its time in whole milliseconds, as retail does, and that clock is not touched for higher rates. So a turn is never shorter than one of them.</summary>
    public const int Highest = 1000;

    public static int Resolve(bool gameplay, bool focused, int foreground, int background) =>
        !gameplay ? 60 : !focused && background > 0 ? Math.Min(foreground, background) : foreground;
}
