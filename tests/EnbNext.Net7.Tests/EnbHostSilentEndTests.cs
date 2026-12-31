using System.Diagnostics;
using System.Globalization;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>An end without a word, and a client that stands still, are told in one small file. Everything lies in a folder of the test.</summary>
public sealed class EnbHostSilentEndTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-silent-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private string[] Of(string pattern) => Directory.Exists(_folder) ? Directory.GetFiles(_folder, pattern) : [];

    private string Mark(int id, DateTime started, string version = "9.8.7", int minutes = 0)
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, string.Create(CultureInfo.InvariantCulture, $"running-{id}-{started.ToUniversalTime().Ticks}.txt"));
        File.WriteAllText(path, version);
        File.SetLastWriteTimeUtc(path, started.ToUniversalTime().AddMinutes(minutes));
        return path;
    }

    private static int NoProcess()
    {
        for (int id = 999_996; ; id -= 4)
            try { using var one = Process.GetProcessById(id); }
            catch (ArgumentException) { return id; }
    }

    [Fact]
    public void AnOrderedEndLeavesNothing()
    {
        using (var own = EnbHostSilentEnd.Begin(_folder, watch: false))
        {
            Assert.NotNull(own);
            string mark = Assert.Single(Of("*"));
            Assert.StartsWith(FormattableString.Invariant($"running-{Environment.ProcessId}-"), Path.GetFileName(mark));
            using var self = Process.GetCurrentProcess();
            Assert.True(EnbHostSilentEnd.Lives(self.Id, self.StartTime.ToUniversalTime().Ticks));
        }

        Assert.Empty(Of("*"));
    }

    [Fact]
    public void TheNextStartTellsOfOneThatEndedWithoutAWord()
    {
        var started = new DateTime(2026, 12, 20, 10, 11, 12, DateTimeKind.Utc);
        Mark(NoProcess(), started, "9.8.7", 95);
        // The number is somebody's again: this process has it, but began at another time.
        Mark(Environment.ProcessId, started.AddDays(1), "9.8.6");
        using (EnbHostSilentEnd.Begin(_folder, watch: false))
        {
            Assert.Single(Of("running-*"));
            string[] files = [.. Of("crash-*.txt").Select(File.ReadAllText).Order(StringComparer.Ordinal)];
            Assert.Equal(2, files.Length);
            string text = files.Single(t => t.Contains("9.8.7", StringComparison.Ordinal));
            Assert.Contains("Started: 2026-12-20 10:11:12 UTC", text);
            Assert.Contains("Last sign of life: 2026-12-20 11:46:12 UTC", text);
            Assert.Contains("left no word", text);
            Assert.DoesNotContain(_folder, text);
            foreach (string ofThisProcess in (string[])["Thread: ", "Graphics: "]) Assert.DoesNotContain(ofThisProcess, text);
        }

        using (EnbHostSilentEnd.Begin(_folder, watch: false)) Assert.Equal(2, Of("crash-*.txt").Length); // told once
    }

    /// <summary>An exception nobody caught has its own file, which tells more: the next start writes no second one. Any other file of that number is no word of its end.</summary>
    [Theory]
    [InlineData("System.InvalidOperationException: made up", 0, 60, 0)]
    [InlineData("System.InvalidOperationException: made up", 0, -60, 1)] // of an earlier process with that number
    [InlineData("System.InvalidOperationException: made up", 4, 60, 1)]  // of another one
    [InlineData("nothing yet: it stands still", 0, 60, 1)]               // and then it ended all the same
    [InlineData("something that left no word (found by the next start)", 0, 60, 1)] // it told of the one before it
    public void WhatHasItsWordIsNotToldAgain(string word, int other, int minutes, int more)
    {
        var started = new DateTime(2026, 12, 20, 10, 11, 12, DateTimeKind.Utc);
        int id = NoProcess();
        Mark(id, started, "9.8.7", 95);
        string file = CrashFile.Write(word, new CrashFile.Facts(["made up"]), _folder)!, its = file.Replace("-" + Environment.ProcessId + "-", "-" + (id - other) + "-", StringComparison.Ordinal);
        Assert.NotEqual(file, its); // the number is in the name, as the next start looks for it
        File.Move(file, its);
        File.SetLastWriteTimeUtc(its, started.AddMinutes(minutes));
        using (EnbHostSilentEnd.Begin(_folder, watch: false))
        {
            Assert.Equal(1 + more, Of("crash-*.txt").Length);
            Assert.Single(Of("running-*"));
        }
    }

    [Fact]
    public void AMarkOfALivingProcessAndForeignFilesAreNotTouched()
    {
        using var other = Process.Start(new ProcessStartInfo("dotnet", "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = true })!;
        using var self = Process.GetCurrentProcess();
        string living = Mark(self.Id, self.StartTime), strange = Path.Combine(_folder, "running-abc.txt"), far = Path.Combine(_folder, "running-1-99999999999999999999.txt"), late = Path.Combine(_folder, "running-1-9223372036854775807.txt");
        foreach (string file in (string[])[strange, far, late]) File.WriteAllText(file, "x");
        // The same process is the living one here; its own mark has the same name then, and the client's end takes it.
        using (EnbHostSilentEnd.Begin(_folder, watch: false)) { }
        Assert.False(File.Exists(living));
        Assert.True(File.Exists(strange) && File.Exists(far) && File.Exists(late));
        Assert.Empty(Of("crash-*"));
        other.WaitForExit();
        Assert.False(EnbHostSilentEnd.Lives(other.Id, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks));
    }

    [Fact]
    public void SeveralStartsAtOnceTellItOnce()
    {
        for (int round = 0; round < 10; round++)
        {
            Mark(NoProcess(), new DateTime(2026, 12, 1, 0, 0, round, DateTimeKind.Utc));
            using var together = new Barrier(4);
            var threads = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
            {
                together.SignalAndWait();
                EnbHostSilentEnd.Begin(_folder, watch: false);
            })).ToArray();
            foreach (var thread in threads) thread.Start();
            foreach (var thread in threads) thread.Join();
            Assert.Equal(Math.Min(round + 1, 10), Of("crash-*.txt").Length);
        }
    }

    [Fact]
    public void WithoutAFolderTheGameGoesOn()
    {
        Assert.Null(EnbHostSilentEnd.Begin(null));
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, "a file");
        File.WriteAllText(file, "x");
        Assert.Null(EnbHostSilentEnd.Begin(Path.Combine(file, "below")));
    }

    [Fact]
    public void AClientThatStandsStillIsToldOnce()
    {
        long now = 1000;
        bool excused = false;
        using var own = EnbHostSilentEnd.Begin(_folder, () => excused, () => now, watch: false)!;
        void Pass(int seconds, bool turns = false)
        {
            for (int i = 0; i < seconds; i += 5)
            {
                now += 5000;
                if (turns) own.Turn("EnbGameTask", 0x1B);
                own.Look();
            }
        }

        Pass(300, turns: true);
        Assert.Empty(Of("crash-*"));
        Pass(55);
        excused = true;
        Pass(300);
        excused = false;
        Pass(55);
        now += 3_600_000; // the computer slept
        own.Look();
        Pass(55);
        Assert.Empty(Of("crash-*"));
        Pass(10);
        string text = File.ReadAllText(Assert.Single(Of("crash-*.txt")));
        Assert.Contains("it stands still", text);
        Assert.Contains("The turn is that of: EnbGameTask", text);
        Assert.Contains("Last packet: 0x1B", text);
        Assert.Contains("Turns before: 60", text);
        Pass(300);
        Pass(10, turns: true);
        Pass(300);
        Assert.Single(Of("crash-*.txt"));
    }

    [Fact]
    public void ItsSignOfLifeIsTheTimeOfTheMark()
    {
        long now = 0;
        using var own = EnbHostSilentEnd.Begin(_folder, clock: () => now, watch: false)!;
        string mark = Of("running-*")[0];
        File.SetLastWriteTimeUtc(mark, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        now += EnbHostSilentEnd.SignEach - 1;
        own.Look();
        Assert.Equal(2020, File.GetLastWriteTimeUtc(mark).Year);
        now++;
        own.Look();
        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(mark) < TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void ATurnMakesNothing()
    {
        using var own = EnbHostSilentEnd.Begin(_folder)!;
        own.Turn("a", 1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) own.Turn("a", i);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.False(EnbHostSilentEnd.IsHeldByTheTitle(EnbHostSilentEnd.ThisThread));
    }
}
