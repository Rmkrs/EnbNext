namespace EnbNext.App;

/// <summary>The last thing the client writes when an exception ends it that nobody caught, on whatever thread: into its own log, which is
/// on the disk before the process goes. It holds nothing back; the process ends as it would have. Like every log it reaches the disk only
/// with --logs (<see cref="DiagnosticFiles"/>); the small file that is always written is <see cref="CrashFile"/>.</summary>
internal static class UnhandledFaults
{
    internal static void Install(Action<string> log, params Action[] flushes)
        => AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject, log, flushes);

    internal static void Write(object fault, Action<string> log, params Action[] flushes) => Write(fault, log, EnbNext.Engine.EnbFileWriteQueue.Flush, flushes);

    /// <summary>With the wait for the write queue, which is told how long it may take: what the tests hand over does not depend on the load of the machine.</summary>
    internal static void Write(object fault, Action<string> log, Func<TimeSpan, bool> waitForWrites, params Action[] flushes)
    {
        Try(() => log("UNHANDLED EXCEPTION, EnbNext ends: " + fault));
        foreach (var flush in flushes) Try(flush);
        // A file that somebody holds open is tried again on the write queue. Half a second for all of them, so that the end is not held up.
        Try(() => waitForWrites(TimeSpan.FromMilliseconds(500)));
    }

    // The next step is still worth trying.
    private static void Try(Action step)
    {
        try { step(); }
        catch (Exception) { }
    }
}
