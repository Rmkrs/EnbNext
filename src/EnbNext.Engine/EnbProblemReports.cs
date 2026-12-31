namespace EnbNext.Engine;

/// <summary>Where the client reports a problem of the sound or the picture as it happens, from any thread: the log of the
/// program (EnbHostFaults; nobody in tests that do not listen). Nothing is formatted while the game runs normally;
/// a problem that stays reports once, and again only when its detail changes.</summary>
internal static class EnbProblemReports
{
    private static readonly object s_sync = new();
    private static readonly Dictionary<string, string> s_reported = [];
    private static Action<string, string>? s_told;

    /// <summary>Who hears it: what it is of, and the detail.</summary>
    internal static Action<string, string>? Told
    {
        get { lock (s_sync) return s_told; }
        set { lock (s_sync) { s_told = value; s_reported.Clear(); } }
    }

    /// <summary>Reports a problem under <paramref name="key"/>; the same key again replaces its detail.</summary>
    internal static void Report(string key, string detail)
    {
        Action<string, string> told;
        lock (s_sync)
        {
            if (s_told is null || s_reported.TryGetValue(key, out var known) && known == detail) return;
            s_reported[key] = detail; told = s_told;
        }
        told(key, detail);
    }
}
