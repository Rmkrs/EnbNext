using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>A test process that takes too much memory ends itself: the limit of the managed heap does not see native memory, and a deliberate break has taken 30.8 GB of it. ENB_TEST_MAX_GB is the most
/// it may hold in private memory, 14 GB without it (a whole run takes about 6). It is looked at once a second. The process is ended as a task manager ends it, so Windows writes no report about it.</summary>
internal static class EnbTestProcessLimit
{
    internal const double DefaultGigabytes = 14;

    /// <summary>In bytes. What is not a number above 0 is no limit anybody wanted: the usual one then.</summary>
    internal static long LimitOf(string? text)
        => (long)((double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double given) && given > 0 && given < 1e6 ? given : DefaultGigabytes) * (1L << 30));

    private static readonly long s_limit = LimitOf(Environment.GetEnvironmentVariable("ENB_TEST_MAX_GB"));

    /// <summary>What is said when it is too much, else null.</summary>
    internal static string? Complaint(long held, long limit) => held <= limit ? null
        : FormattableString.Invariant($"ENB_TEST_MAX_GB: this test process held {held / (double)(1L << 30):0.0} GB of private memory, more than its limit of {limit / (double)(1L << 30):0.0} GB, and has ended itself.");

    /// <summary>Ends the process when it holds too much. The process is read anew first.</summary>
    internal static void Look(Process own)
    {
        own.Refresh();
        if (Complaint(own.PrivateMemorySize64, s_limit) is not { } line) return;
        // Past whoever has taken Console over: the runner shows the one, and reports the other as the reason of the end.
        byte[] text = System.Text.Encoding.UTF8.GetBytes(line + Environment.NewLine);
        foreach (var open in (Func<Stream>[])[Console.OpenStandardOutput, Console.OpenStandardError])
        {
            try
            {
                using var stream = open();
                stream.Write(text);
                stream.Flush();
            }
            catch (IOException) { }
        }
        own.Kill();
        Thread.Sleep(Timeout.Infinite); // it ends while this thread waits
    }

    /// <summary>A thread of its own, for the project that has no other one that looks.</summary>
    internal static void Watch() => new Thread(static () =>
    {
        using var own = Process.GetCurrentProcess();
        for (; ; Thread.Sleep(1000)) Look(own);
    }) { IsBackground = true, Name = "test memory limit" }.Start();
}
