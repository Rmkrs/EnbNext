using System.Diagnostics;

namespace EnbNext.Engine;

/// <summary>Next's own, for a recording and for the line in the log about a picture that took a second or more: what the time of a turn was spent on. Whoever begins a part says so, and the time runs for it until the next one begins; so the parts are the whole turn together. Each is one look at the clock. The client's thread alone.</summary>
public static class EnbTurnParts
{
    /// <summary>The order is that of the file: new ones go to the end, and there is room for sixteen.</summary>
    public enum Part { Rest, Messages, Host, Card, Input, Packets, Objects, Camera, Effects, Simulation, View, World, Interface, Own, Sound, Present }

    public const int Count = 16;
    // Since the program began, and how much of it the recording has had.
    private static readonly long[] s_ticks = new long[Count], s_taken = new long[Count];
    private static long s_since;
    private static Part s_now;

    /// <summary>A recording goes on, which wants the windows too (<see cref="Drew"/>).</summary>
    public static bool On { get; private set; }

    public static void Switch(bool on)
    {
        On = on;
        To(s_now);
        s_ticks.CopyTo(s_taken, 0);
    }

    public static void To(Part part)
    {
        long now = Stopwatch.GetTimestamp();
        if (s_since != 0) s_ticks[(int)s_now] += now - s_since;
        (s_since, s_now) = (now, part);
    }

    private static Type? s_slowest;
    private static long s_most;

    /// <summary>One of Next's own windows was drawn, and this long it took.</summary>
    internal static void Drew(object window, long ticks)
    {
        if (ticks > s_most) (s_slowest, s_most) = (window.GetType(), ticks);
    }

    /// <summary>Which of them took the longest since this was asked last, and how long; null: none was drawn.</summary>
    internal static (Type? Window, long Ticks) TakeSlowest()
    {
        var one = (s_slowest, s_most);
        (s_slowest, s_most) = (null, 0);
        return one;
    }

    /// <summary>What each had since this was asked last, in ticks of <see cref="Stopwatch"/>.</summary>
    internal static void Take(Span<long> to)
    {
        To(s_now);
        for (int i = 0; i < Count; i++) to[i] = s_ticks[i] - s_taken[i];
        s_ticks.CopyTo(s_taken, 0);
    }

    /// <summary>What each had since the program began; the recording loses nothing by it.</summary>
    internal static void Read(Span<long> to)
    {
        To(s_now);
        s_ticks.CopyTo(to);
    }
}
