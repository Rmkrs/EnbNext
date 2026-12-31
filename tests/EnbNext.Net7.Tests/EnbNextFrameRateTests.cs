using System.Diagnostics;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

public sealed class EnbNextFrameRateTests
{
    /// <summary>Sixty frames in a second, then thirty: each second has its own number, and none is said before the first is over.</summary>
    [Fact]
    public void EachSecondIsCountedByItself()
    {
        var rate = new EnbNextFrameRate();
        long at = 1000;
        void Second(int frames)
        {
            for (int i = 1; i <= frames; i++) rate.Step(at + i * Stopwatch.Frequency / frames);
            at += Stopwatch.Frequency;
        }

        rate.Step(at);
        rate.Step(at + Stopwatch.Frequency / 2);
        Assert.Null(rate.Now);
        rate = new();
        rate.Step(at);
        Second(60);
        Assert.Equal(60, rate.Now!.Fps, 3);
        var last = rate.Now;
        Second(30);
        Assert.Equal(30, rate.Now!.Fps, 3);
        Assert.Same(last, rate.Now);
        // One picture that took four seconds.
        rate.Step(at + 4 * Stopwatch.Frequency);
        Assert.Equal(0.25, rate.Now.Fps, 3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        at += 4 * Stopwatch.Frequency;
        Second(100);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
