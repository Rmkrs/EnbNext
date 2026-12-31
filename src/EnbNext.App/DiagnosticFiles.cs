namespace EnbNext.App;

/// <summary> Next: diagnostic files (the session transcript and its presentation, frame and scene receipts, issue
/// reports, the full crash report, wire captures) are written only on request, with --logs on the command line. An
/// ordinary start leaves nothing on disk but settings, saved logins and caches. One thing is written without --logs:
/// when the client crashes, one small file with nothing of the session in it (<see cref="CrashFile"/>). </summary>
internal static class DiagnosticFiles
{
    public const string Option = "--logs";
    public static bool Enabled { get; private set; }
    /// <summary>The directory diagnostic files go to, or null when they are not written.</summary>
    public static string? Directory => Enabled ? DefaultDirectory : null;
    internal static string DefaultDirectory => EnbNext.Installation.EnbOwnPlaces.Of("Logs");

    /// <summary>Takes --logs from the arguments; the rest go on to the login and movie options.</summary>
    public static string[] Take(string[] args, bool force = false)
    {
        Enabled = force || args.Any(a => a.Equals(Option, StringComparison.OrdinalIgnoreCase));
        return [.. args.Where(a => !a.Equals(Option, StringComparison.OrdinalIgnoreCase))];
    }
}
