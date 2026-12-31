using System.Collections.Concurrent;

namespace EnbNext.Engine;

/// <summary>
/// Files the game writes while playing (the Modern UI chat history and chat logs) are written on one background thread,
/// in the order the writes were posted, so a slow disk or a virus scanner holding a file never holds a frame. Writes
/// still waiting when the process ends are written before it exits.
/// </summary>
internal static class EnbFileWriteQueue
{
    private static readonly BlockingCollection<Action> Writes = new();
    private static readonly object Gate = new();
    private static Thread? _thread;
    private static int _pending;

    /// <summary>Runs <paramref name="write"/> on the writer thread after every write posted before it.</summary>
    public static void Post(Action write)
    {
        if (_thread is null)
            lock (Gate)
                if (_thread is null)
                {
                    var thread = new Thread(Run) { IsBackground = true, Name = "EnbNext file writes", Priority = ThreadPriority.BelowNormal };
                    thread.Start();
                    AppDomain.CurrentDomain.ProcessExit += (_, _) => Flush(TimeSpan.FromSeconds(3));
                    _thread = thread;
                }
        Interlocked.Increment(ref _pending);
        Writes.Add(write);
    }

    /// <summary>Waits until every write posted so far has run, or the time is up; true when none is left.</summary>
    public static bool Flush(TimeSpan timeout)
    {
        long end = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (Volatile.Read(ref _pending) != 0)
        {
            if (Environment.TickCount64 >= end) return false;
            Thread.Sleep(1);
        }
        return true;
    }

    private static void Run()
    {
        foreach (var write in Writes.GetConsumingEnumerable())
        {
            // Each write reports its own failures; one that throws anyway does not stop the writes after it.
            try { write(); }
            catch (Exception) { }
            finally { Interlocked.Decrement(ref _pending); }
        }
    }
}
