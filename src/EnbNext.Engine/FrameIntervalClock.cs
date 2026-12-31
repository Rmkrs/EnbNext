using System.Diagnostics;

namespace EnbNext.Engine;

internal sealed class FrameTitleAverage
{
    private long start;
    private int intervals;
    internal void Reset() { start=0; intervals=0; }
    internal bool Add(long timestamp, out double milliseconds)
    {
        milliseconds=0;
        if(start==0) { start=timestamp; return false; }
        intervals++;
        long elapsed=timestamp-start;
        if(elapsed<Stopwatch.Frequency/2)return false;
        milliseconds=elapsed*1000d/Stopwatch.Frequency/intervals;
        start=timestamp; intervals=0;
        return true;
    }
}
