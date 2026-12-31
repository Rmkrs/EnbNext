using System.Diagnostics;

namespace EnbNext.Engine;

/// <summary>Next's own, for a recording alone: what the time of a turn was spent on. Whoever begins a part says so, and the time runs for it until the next one begins; so the parts are the whole turn together. Off, each is one look at a field. The client's thread alone.</summary>
public static class EnbTurnParts
{
    /// <summary>The order is that of the file: new ones go to the end, and there is room for sixteen.</summary>
    public enum Part { Rest, Messages, Host, Card, Input, Packets, Objects, Camera, Effects, Simulation, View, World, Interface, Own, Sound, Present }

    public const int Count = 16;
    private static readonly long[] s_ticks = new long[Count];
    private static long s_since;
    private static Part s_now;

    public static bool On { get; private set; }

    public static void Switch(bool on)
    {
        On = on;
        Array.Clear(s_ticks);
        (s_since, s_now) = (Stopwatch.GetTimestamp(), Part.Host);
    }

    public static void To(Part part)
    {
        if (On) Go(part);
    }

    private static void Go(Part part)
    {
        long now = Stopwatch.GetTimestamp();
        s_ticks[(int)s_now] += now - s_since;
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
        Go(s_now);
        s_ticks.CopyTo(to);
        Array.Clear(s_ticks);
    }
}
