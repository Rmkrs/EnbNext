using System.Diagnostics;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A test process that takes too much native memory ends itself, says why, and Windows hears nothing of it.</summary>
public sealed class EnbTestProcessLimitTests
{
    [Theory]
    [InlineData(null, 14)]
    [InlineData("", 14)]
    [InlineData("20", 20)]
    [InlineData("0.5", 0.5)]
    [InlineData("0", 14)]
    [InlineData("-3", 14)]
    [InlineData("much", 14)]
    [InlineData("NaN", 14)]
    [InlineData("1e300", 14)]
    public void The_limit_is_what_is_asked_for_or_fourteen(string? text, double gigabytes)
        => Assert.Equal((long)(gigabytes * (1L << 30)), EnbTestProcessLimit.LimitOf(text));

    [Fact]
    public void Only_more_than_the_limit_is_too_much()
    {
        Assert.Null(EnbTestProcessLimit.Complaint(1L << 30, 1L << 30));
        Assert.Equal("ENB_TEST_MAX_GB: this test process held 1.5 GB of private memory, more than its limit of 1.0 GB, and has ended itself.", EnbTestProcessLimit.Complaint(3L << 29, 1L << 30));
    }

    // Runs in the other process (StartupHook): more native memory than its limit, in steps, touched, and then it waits to be ended by the thread of EnbTestProcessMemory, which runs there too. At most 1 GB, whatever happens.
    internal static unsafe void Take()
    {
        for (int i = 0; i < 16; i++)
        {
            const int Piece = 64 << 20;
            System.Runtime.InteropServices.NativeMemory.Fill(System.Runtime.InteropServices.NativeMemory.Alloc(Piece), Piece, 1);
            Thread.Sleep(20);
        }
        Thread.Sleep(20000);
        Console.WriteLine("still here");
    }

    [Theory]
    [InlineData("0.4", true)]
    [InlineData("8", false)]
    public void A_process_of_its_own_ends_at_its_limit(string limit, bool ends)
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-memory-" + Guid.NewGuid().ToString("N"));
        List<string> lines = [], errors = [];
        var watch = Stopwatch.StartNew();
        var (exit, files) = EnbCrashFileTests.Run("memory", folder, lines.Add, errors.Add, start => start.Environment["ENB_TEST_MAX_GB"] = limit);
        try
        {
            if (!ends)
            {
                Assert.Equal((0, "still here"), (exit, Assert.Single(lines)));
                return;
            }
            Assert.NotEqual(0, exit);
            Assert.True(watch.Elapsed.TotalSeconds < 18, "it waited for its own end");
            foreach (var said in new[] { lines, errors })
            {
                string line = Assert.Single(said);
                Assert.StartsWith("ENB_TEST_MAX_GB: this test process held ", line);
                Assert.Contains("more than its limit of 0.4 GB", line);
            }
            Assert.Empty(files); // no crash file: it is no crash of the client
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
