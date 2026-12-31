namespace EnbNext.RetailMath;

/// <summary>GetMillisecondsSinceTimerOrigin 004A3B40 (thunk 0040CC57): the process's one origin of time, for its 48 callers in retail.
/// The first call sets it and answers 0.
/// <para>In retail that first call is RunClient's: 00526FBD calls 00509EF0 ("initializing the asset manager"), which asks at 00509F42
/// behind the byte 00B761D8 (1 in the image; nothing writes it). No static constructor asks before that. The port asks at the
/// same place, first in EnbRetailStaticMeshes, which makes the asset manager. EnbRetailHost makes that object once, before the
/// client's first screen. </para></summary>
public static class EnbTimerOrigin
{
    // Tests give another.
    internal static Func<uint> TimeGetTime = EnbSystemTimer.TimeGetTime;

    private static bool s_first = true;     // 00B72FF8
    private static uint s_origin;           // 00BE3A6C

    /// <summary>004A3B40.</summary>
    public static uint GetMilliseconds()
    {
        if (!s_first) return TimeGetTime() - s_origin;
        s_origin = TimeGetTime();
        s_first = false;
        return 0;
    }

    /// <summary>For tests: the next call is the process's first again.</summary>
    internal static void Reset(Func<uint>? timeGetTime = null)
    {
        TimeGetTime = timeGetTime ?? EnbSystemTimer.TimeGetTime;
        s_first = true;
    }
}
