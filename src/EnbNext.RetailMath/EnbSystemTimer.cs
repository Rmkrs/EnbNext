using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>The two functions client.exe takes from WINMM.dll: the one declaration of each for the whole client.</summary>
public static class EnbSystemTimer
{
    /// <summary>timeGetTime (import 00C44340): milliseconds, in steps of 1 ms once <see cref="TimeBeginPeriod"/>(1) has run.</summary>
    public static uint TimeGetTime() =>
        OperatingSystem.IsWindows() ? timeGetTime() : (uint)(long)Stopwatch.GetElapsedTime(0).TotalMilliseconds;

    /// <summary>timeBeginPeriod (import 00C44344). Retail calls it at one place, 0091769D in WW3D::Init 00917660, with 1, and never
    /// timeEndPeriod.</summary>
    public static void TimeBeginPeriod(uint period)
    {
        if (OperatingSystem.IsWindows()) _ = timeBeginPeriod(period);
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern uint timeGetTime();

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern uint timeBeginPeriod(uint period);
}
