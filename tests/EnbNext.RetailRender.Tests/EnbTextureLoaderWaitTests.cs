using System.Diagnostics;
using System.Runtime.InteropServices;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>Whoever waits for the loader of the textures, or the loader for work, waits as 009DF050 does (a millisecond on an event nobody sets) and does not run round and round; the loader's thread took half a core of a client in which nothing
/// happened.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbTextureLoaderWaitTests(ITestOutputHelper output)
{
    [DllImport("kernel32")] private static extern nint GetCurrentThread();
    [DllImport("kernel32")] private static extern bool GetThreadTimes(nint thread, out long created, out long ended, out long kernel, out long user);
    [DllImport("winmm")] private static extern uint timeBeginPeriod(uint milliseconds);
    [DllImport("winmm")] private static extern uint timeEndPeriod(uint milliseconds);

    // The processor time of a thread that waits for two seconds until something ends it, in milliseconds. One that sleeps a millisecond each time has fifty at most; one that never sleeps half of the time on a PC with nothing to do, and still some hundred on one whose every core is asked for.
    private double Used(Action wait, Action end)
    {
        double used = 0;
        var thread = new Thread(() =>
        {
            wait();
            GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user);
            used = (kernel + user) / 10000.0;
        });
        thread.Start();
        Thread.Sleep(2000);
        end();
        Assert.True(thread.Join(30000));
        output.WriteLine($"{used:0} ms of processor in two seconds");
        return used;
    }

    private const double Limit = 120;

    [Fact]
    public void WithNothingToLoad()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.True(EnbTextureLoader.ToLoader.IsEmpty);
        var loader = new EnbTextureLoaderThread { Running = true };
        Assert.InRange(Used(loader.Run, () => loader.Running = false), 0, Limit);
    }

    [Fact]
    public void ForALock()
    {
        if (!OperatingSystem.IsWindows()) return;
        int held = 1;
        Assert.InRange(Used(() => EnbTextureLoader.Acquire(ref held), () => EnbTextureLoader.Release(ref held)), 0, Limit);
        Assert.Equal(1, held);
    }

    // The loader has work, but somebody else has its lock (00948C70, 009497B0); and the flush while the work cannot go on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForTheOther(bool flush)
    {
        if (!OperatingSystem.IsWindows()) return;
        EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
            EnbTextureLoader.RequestBackground(texture);
            Assert.False(EnbTextureLoader.ToLoader.IsEmpty);
            var loader = new EnbTextureLoaderThread { Running = true };
            double used;
            if (flush)
            {
                EnbTextureLoader.UpdateSuspended = true;
                try
                {
                    used = Used(EnbTextureLoader.FlushPendingLoadTasks, () =>
                    {
                        EnbTextureLoader.ToLoader.PopFront()!.Copy();
                    });
                }
                finally { EnbTextureLoader.UpdateSuspended = false; }
                Assert.InRange(used, 0, Limit);
                return 0;
            }
            EnbTextureLoader.Acquire(ref EnbTextureLoader.LoaderLock);
            used = Used(loader.Run, () => loader.Running = false);
            EnbTextureLoader.Release(ref EnbTextureLoader.LoaderLock);
            Assert.InRange(used, 0, Limit);
            Assert.False(EnbTextureLoader.ToLoader.IsEmpty);
            EnbTextureLoader.Start();
            Assert.True(SpinWait.SpinUntil(() => !EnbTextureLoader.ToDevice.IsEmpty, 30000));
            EnbTextureLoader.Update(null);
            EnbTextureLoader.Stop();
            Assert.True(texture.Loaded);
            return 0;
        });
    }

    // Retail's rule: one texture a round, then the wait. What it costs a frame that the loader is at work: nothing to see.
    [Fact]
    public void AHundredTextures()
    {
        if (!OperatingSystem.IsWindows()) return;
        EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            timeBeginPeriod(1);         // as the start of WW3D (0091769D)
            try
            {
                const int Many = 100;
                var textures = new EnbTextureClass[Many];
                for (int i = 0; i < Many; i++)
                {
                    factory.Files[$"t{i}.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
                    EnbTextureLoader.RequestBackground(textures[i] = new EnbTextureClass(dx8, $"t{i}.tga", 0, 0, false));
                }
                var clock = Stopwatch.StartNew();
                EnbTextureLoader.Start();
                double longest = 0;
                while (textures.Any(static t => !t.Loaded))
                {
                    Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60));
                    long at = Stopwatch.GetTimestamp();
                    EnbTextureLoader.Update(null);
                    longest = Math.Max(longest, Stopwatch.GetElapsedTime(at).TotalMilliseconds);
                    Thread.Sleep(1);
                }
                double took = clock.Elapsed.TotalMilliseconds;
                output.WriteLine($"{Many} textures in {took:0} ms, the longest look of the device thread {longest:0.00} ms");
                Assert.True(took >= 0.9 * (Many - 1), $"{took} ms: there is a wait of a millisecond behind each");
            }
            finally
            {
                EnbTextureLoader.Stop();
                timeEndPeriod(1);
            }
            return 0;
        });
    }
}
