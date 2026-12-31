using System.Collections.Concurrent;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Transport;

/// <summary>Who waits for what the client writes into a line (<see cref="EnbClientLine"/>, which lies outside the GC heap and holds no reference): in retail the proxy's recv. A line nobody waits for costs one look.</summary>
internal static unsafe class EnbLineWakes
{
    private static readonly ConcurrentDictionary<nint, AutoResetEvent> s_waiting = new();

    public static void Add(EnbClientLine* line, AutoResetEvent written) => s_waiting[(nint)line] = written;

    /// <summary>Before its end is let go of, for then another line can have its place.</summary>
    public static void Remove(EnbClientLine* line) => s_waiting.TryRemove((nint)line, out _);

    /// <summary>For tests.</summary>
    internal static bool Has(EnbClientLine* line) => s_waiting.ContainsKey((nint)line);

    public static void Wake(EnbClientLine* line)
    {
        if (s_waiting.TryGetValue((nint)line, out var written)) written.Set();
    }
}
