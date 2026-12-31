using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>File checks and writes made while playing run off the game thread: the stamp watch and the write queue.
/// Their waits are real time, so they run in the load-sensitive collection.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbBackgroundFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-background-files-" + Guid.NewGuid().ToString("N"));

    public EnbBackgroundFileTests() => Directory.CreateDirectory(_folder);
    public void Dispose() { try { Directory.Delete(_folder, true); } catch (IOException) { } }

    private static bool Eventually(Func<bool> condition)
    {
        long end = Environment.TickCount64 + 5000;
        while (Environment.TickCount64 < end) { if (condition()) return true; Thread.Sleep(10); }
        return false;
    }

    // Unchanged only for the watched array once its files were read and settled; a later write time is always noticed,
    // and a missing file counts as a file (its appearance is a change).
    [Fact]
    public void TheStampWatchAnswersUnchangedOnlyForSettledUnchangedFiles()
    {
        string first = Path.Combine(_folder, "a.json"), second = Path.Combine(_folder, "b.json");
        File.WriteAllText(first, "{}");
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow - TimeSpan.FromHours(1));
        using var watch = new EnbFileStampWatch(20);
        string?[] paths = [first, second, null];
        long seen = 0;
        Assert.False(watch.Unchanged(paths, ref seen));
        watch.Watch(paths);
        Assert.True(Eventually(() => watch.Unchanged(paths, ref seen)));
        Assert.True(watch.Unchanged(paths, ref seen));
        // Another array (even with the same files) is not answered for until it was read itself.
        string?[] other = [first, second, null];
        Assert.False(watch.Unchanged(other, ref seen));

        File.SetLastWriteTimeUtc(first, DateTime.UtcNow - TimeSpan.FromMinutes(30));
        Assert.True(Eventually(() => !watch.Unchanged(paths, ref seen)));
        Assert.True(Eventually(() => watch.Unchanged(paths, ref seen)));

        // A file written just now stays "changed" until it settles.
        File.WriteAllText(second, "{}");
        var written = DateTime.UtcNow;
        Assert.True(Eventually(() => !watch.Unchanged(paths, ref seen)));
        // Still within the watch's settling age (3 s) the file stays changed; a loaded machine may take longer to get here.
        bool unchanged = watch.Unchanged(paths, ref seen);
        if (DateTime.UtcNow - written < TimeSpan.FromSeconds(2)) Assert.False(unchanged);
    }

    [Fact]
    public void QueuedWritesRunInOrderOffTheCallingThread()
    {
        string path = Path.Combine(_folder, "log.txt");
        int caller = Environment.CurrentManagedThreadId, writer = caller;
        for (int i = 0; i < 50; i++)
        {
            string line = i + "\n";
            EnbFileWriteQueue.Post(() => { writer = Environment.CurrentManagedThreadId; File.AppendAllText(path, line); });
        }
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        Assert.Equal(string.Concat(Enumerable.Range(0, 50).Select(i => i + "\n")), File.ReadAllText(path));
        Assert.NotEqual(caller, writer);
    }
}
