using System.Diagnostics;
using System.Diagnostics.Tracing;

namespace EnbNext.RetailRender.Tests;

/// <summary>The exact allocation test: work that is warm takes nothing from the GC heap, not one byte. A failure names what was made:
/// the work is then done again and again under the runtime's own allocation events.</summary>
public static class EnbAllocations
{
    /// <summary>Does the work <paramref name="rounds"/> times and counts what this thread allocates; anything but 0 fails. What is made once per process at the first use (a dictionary's first hit) is the test's to do before. The count is this
    /// thread's own: neither another thread nor a collection changes it (measured with .NET 10: 0 bytes in 3885 measures with a collection each millisecond). It is compiled whole at once (AggressiveOptimization): else .NET compiles it anew in the
    /// middle of its own loop (on-stack replacement), in about the third long call of a process and on this very thread, which was charged with 24 bytes for it (the same body as the third call was red 6 times of 6, and green 4 of 4 with
    /// this).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public static void None(int rounds, Action work)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < rounds; i++) work();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        if (bytes != 0) Assert.Fail($"{bytes} bytes in {rounds} rounds: {Types(work)}");
    }

    private static string Types(Action work)
    {
        using var ticks = new Ticks();
        long start = Stopwatch.GetTimestamp(), before = GC.GetAllocatedBytesForCurrentThread();
        // A tick comes about every 100 KB.
        while (GC.GetAllocatedBytesForCurrentThread() - before < 8 << 20 && Stopwatch.GetElapsedTime(start).TotalSeconds < 3) work();
        if (GC.GetAllocatedBytesForCurrentThread() - before < 1 << 20) return "too little when done again to name it (made once?)";
        SpinWait.SpinUntil(() => ticks.Count > 10, 2000);
        return ticks.ToString();
    }

    private sealed class Ticks : EventListener
    {
        private readonly Dictionary<string, int> _types = [];
        private readonly long _osThread = OperatingSystem.IsWindows() ? GetCurrentThreadId() : 0;

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        public int Count { get { lock (_types) return _types.Values.Sum(); } }

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, EventLevel.Verbose, (EventKeywords)1);
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName is null || !e.EventName.StartsWith("GCAllocationTick", StringComparison.Ordinal) || _types is null) return;
            if (_osThread != 0 && e.OSThreadId != _osThread) return;
            int at = e.PayloadNames!.IndexOf("TypeName");
            if (at < 0 || e.Payload![at] is not string type) return;
            lock (_types) _types[type] = _types.GetValueOrDefault(type) + 1;
        }

        public override string ToString()
        {
            lock (_types) return string.Join(", ", _types.OrderByDescending(t => t.Value).Take(8).Select(t => $"{t.Key} ({t.Value})"));
        }
    }
}
